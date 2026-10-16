# 캐릭터 앱 사용자 중심 UI C1 — 기반(단계 표·'고급 설정 보기' 값·표지와 거르기·코드 줄 Id·'▸ 자세히'·풍선 도움말·글 모으기·탭 이름) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 캐릭터 앱(`OpenMascotAI_Client`) 덩어리 2의 첫 단계 — 사용자 화면은 바꾸지 않고(씬 무변경, 명령행 `-uiview` 없이는 지금 화면 그대로) 뒤 단계(C2~C9)가 딛고 설 기반을 만든다: 설정 화면 단계의 단일 출처 `Settings/SettingLevels`(+ `AppSettings` 리플렉션 대조 테스트), `settings.json`의 `misc.showAdvanced`(확인·취소 이월, 설정 초기화 뒤 꺼짐), 런타임 표지 `SettingLevelTag`와 거르기 `SettingsViewFilter`(이 단계는 `-uiview simple|advanced`가 있을 때만 거른다), 코드로 만드는 줄의 Id(자비스 구역·내 목소리 판정 줄), 작은 부품 `DetailToggle`('▸ 자세히')·`HoverHint`(풍선 도움말)와 글 검사 표지 `UiTextRole`, 글 모으기 세 갈래 — (가) 순수 모델 글 내보내기 EditMode 테스트, (나) 실빌드 인자 `-uitextdump`·`-uilang`·`-mappingwindow`와 이름을 받는 `-settingstab`, (다) 파이썬 정적 게이트 `scripts/ui/check_client_copy.py`의 기준치 모드 — 그리고 탭 이름·옛 이름 별칭 순수 표 `Settings/SettingsTabNames`(자비스 `open_tab`과 `-settingstab`이 함께 쓴다). 끝에 '전' 캡처와 금지어 기준치를 남긴다(관리 패널 1단계의 기준치처럼 보고용, 정적 게이트의 기준치 파일만 커밋한다).

**Architecture:** 단계는 순수 표 하나(`Settings/SettingLevels.cs` — 줄 = Id·단계·페이지·대상·설정 경로·알림 이름)가 갖고, EditMode `SettingLevelsTests`가 `AppSettings`의 공개 칸(Obsolete 제외)을 리플렉션으로 걸어 표의 설정 경로와 정확히 같은지 본다(새 설정에 분류를 빼먹으면 실패). 씬은 고치지 않는다 — 런타임 `GUI/SettingsUi/SettingsViewFilter`가 기동 끝(`UiRuntimeBootstrap.Install`)에 표의 씬 대상("카드/행", 카드 통째 "카드", 행 안 버튼 "카드/행/버튼")을 `ContentArea/<페이지>/Viewport/Content` 아래에서 찾아 `SettingLevelTag`를 단다. 카드 단계는 안의 행에서 저절로 나오고(가장 잘 보이는 단계), 카드보다 덜 보이는 행·버튼에만 따로 표지를 단다 — 카드와 단계가 같은 행의 켜고 끄기(안티앨리어싱 모드별 세부·최대 프레임)는 원래 코드 몫으로 남는다. 코드로 만드는 줄은 만든 코드가 `SettingsViewFilter.TagCodeRow(줄, Id)`로 표지를 단다(자비스는 구역 단위 `BeginSection`). 표지는 단계로 숨길 때 그 순간의 활성 여부를 '상황'으로 기억했다 돌려주고, 단계로 숨을 수 있는 줄을 코드가 켜고 끄는 곳(대기 모션 간격·다이나믹 해상도 등, 스펙 §4-5)은 `SettingLevelTag.SetContext`로 바꾼다. 보기는 이 단계에서는 명령행 `-uiview`(순수 `Settings/UiDebugArgs`)로만 정하고 저장하지 않는다 — 인자가 없으면 표지만 달고 아무것도 숨기지 않는다. 글 모으기는 같은 형식(`[{"lang","where","text"}]`, 순수 `Layout/UiTextDumpModel`)으로 덩어리 0의 `scripts/ui/check_simple_view.py`에 넣는다. 스펙: `docs/superpowers/specs/2026-10-16-character-app-ui-design.md` §2-4·§4·§10·§11 C1, 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §4·§7.

**Tech Stack:** Unity 6000.3.5f2(C# — 순수 asmdef `OpenMascotAI.Settings`·`OpenMascotAI.Layout` + Assembly-CSharp의 GUI), NUnit EditMode(새 테스트 어셈블리 `OpenMascotAI.UiText.Tests`), Python 3.13(conda `ProjectLucia` — `scripts/i18n` 번역 도구·게이트, `scripts/ui` 금지어 검사기·새 정적 게이트), PIL(캡처, Task 11).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. **HEAD `1a7fcee6`(또는 그 뒤 — 관리 패널 7단계 커밋까지 확인, 클라이언트·`scripts/`는 스펙 커밋 `62db81be`와 같다)에서 시작한다.** 시작 전에 `git status --short`에 `?? result.json`과 이 계획 문서 말고는 없어야 한다(다른 일의 미커밋 변경이 이 계획의 커밋에 섞이지 않게 — 관리 패널 일이 `OpenMascotAI_Server/` 아래를 고치는 중이면 그 일이 끝난 뒤에 시작한다).
- 이 계획의 모든 '바꾸기 전' 글은 HEAD `1a7fcee6`의 복사본에 Task 1부터 차례로 적용하며 그 시점에 파일 안에서 줄 단위로 정확히 한 번 나오는 것을 스크립트로 확인했다(아래 계획 검증 기록). **실행 전에 각 Task의 '바꾸기 전'을 실제 HEAD에서 한 번 더 확인하고, 맞지 않으면 짐작해 고치지 말고 그 자리의 실제 글을 보고 '바꾸기 전'만 실제 글로 맞춘다(바꾼 뒤의 뜻은 그대로) — 판단이 서지 않으면 멈추고 보고한다.** 같은 파일의 편집은 적힌 순서대로(위에서 아래로) 한다 — 뒤 편집의 '바꾸기 전'은 앞 편집이 끝난 글 기준이다. 통째로 다시 쓰는 파일은 없다.
- 표기: "편집 `경로`" = Edit 도구로 '바꾸기 전'을 '바꾼 뒤'로(여러 줄이면 묶음 전체가 한 번에 맞아야 한다), "새 파일 `경로`" = Write 도구로 그 내용 그대로, "덧붙이기 `경로`" = 그 파일 맨 끝에 붙인다(첫 줄의 빈 줄까지 그대로), "채움 `이름`" = 저장소 밖(스크래치 폴더)에 그 이름으로 Write한 뒤 번역 도구 `fill client`에 넘긴다.
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY`) — 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`. **번역 도구(`scripts/i18n/i18n_scan.py`)는 환경 변수 `PYTHONIOENCODING=utf-8`을 주고 돌린다**(이 PC의 cp949 콘솔에서 '−' 출력 때 멈춘다 — PowerShell `$env:PYTHONIOENCODING = "utf-8"`, Git Bash는 명령 앞에 `PYTHONIOENCODING=utf-8 `).
- **번역 표(`OpenMascotAI_Client/Assets/Resources/Localization/en.json`)는 도구로만 바꾼다**(손 편집 금지): 새 키는 `fill client <채움 파일>`이 "없는 항목은 추가"로 넣는다. 이 계획은 지우는 옛 문구가 없어 `sync`를 쓰지 않는다 — `sync`는 웹 표(`OpenMascotAI_Server/Ui/web/i18n/en.json`)까지 다시 쓴다. 확인은 `$PY scripts/i18n/i18n_scan.py missing client`가 `[]`, `$PY -m pytest scripts/i18n -q -p no:cacheprovider`가 `44 passed`. 채움 파일은 `[{"ko", "ctx", "en"}]` 목록 모양, 한국어·기호를 글자 그대로(이스케이프 없이) 쓴다.
- 파일은 Edit·Write 도구로 고친다. **셸 heredoc으로 코드를 쓰지 않는다**(이 환경의 셸은 역슬래시를 바꿔 쓴다). 이 환경의 Write/Edit는 `\uXXXX` 이스케이프를 풀어 저장한 사고가 있었다 — 이 계획의 코드에는 `\u`가 없다(JSON 이스케이프는 `Append('\\').Append('u')`처럼 글자를 나눠 쓴다). C#·파이썬의 `\n`·`\"`·`\\`·정규식 `\s`는 그대로 쓴다.
- 클라이언트 규칙(`OpenMascotAI_Client/CLAUDE.md`): 네임스페이스 = 폴더, 순수 로직은 asmdef(`Settings`·`Layout`·`Intro`·`Server.Protocol`)에 두고 EditMode 테스트, MonoBehaviour는 Assembly-CSharp(`GUI/…`, 런타임 `AddComponent` — 씬에 굽지 않는다). 화면에 보이는 새 한국어는 `Loc.T`/`Loc.F`, 상수로 두는 문구는 선언 줄에 `// loc-key`, 화면에 안 보이는 한국어(로그·오브젝트 이름)는 `Debug.Log*` 안이거나 `// loc-ignore`. `Assets/Tests`는 번역 검사 밖이다.
- **새 `.cs`·`.asmdef`·폴더에는 `.meta`를 계획에 적힌 GUID로 함께 만든다**(Write 도구, 아래 블록 그대로 — 스크립트 `.meta`는 Unity 6 꼴 두 줄). Unity 검사는 스크래치 사본에서 돌리므로 Unity가 만든 `.meta`는 실제 저장소로 오지 않는다 — 실제 저장소에 `.meta`가 없으면 다음에 에디터가 새 GUID로 만들어 사본과 어긋난다. 커밋의 `git add`에 `.meta`를 함께 넣는다.
- **씬·프리팹·베이커는 건드리지 않는다**(스펙 §11 C1 "씬 무변경"). 옛 베이커(`SettingsLayoutBaker`·`SettingTabOrderBaker`·행 베이커·탭 베이커)를 돌리지 않는다. 말풍선 대사(`Live2D/ActionManager.cs`)·트레이 7묶음 순서·말풍선·입력창 머리 기준 배치는 손대지 않는다.
- **Unity는 실제 프로젝트가 아니라 스크래치 사본에서만 돌린다**(에디터가 실제 프로젝트를 열고 있어도 되게, 실제 `Library`를 건드리지 않게). Task 0이 사본·정션·도우미 스크립트를 만든다. 무거운 실행(Unity·빌드·실빌드)은 **한 번에 하나**, CPU를 제한한다(`ProcessorAffinity = 0xFFF`, `PriorityClass = BelowNormal` — 이 PC는 병렬 부하에서 멈춘 이력이 있다, 메모리 노트 'PC 하드웨어 멈춤 이력'). 다른 무거운 작업(다른 에이전트의 빌드·테스트)이 돌고 있으면 기다린다.
- Expected의 EditMode 수는 Task 0에서 잰 기준선(`B`)에 더한 값이다 — 이 계획이 더하는 EditMode 테스트는 68개(Task 1 +3, Task 2 +15, Task 3 +32, Task 4 +3, Task 6 +10, Task 7 +4, Task 8 +1). 기존 실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`(서드파티)는 기준선에 들어 있다(2026-10-16 계획 검증: `B` = 3238 → 이 계획 뒤 3306, 실패는 그 1건뿐). `scripts/i18n`·`scripts/ui`는 HEAD `1a7fcee6`에서 `135 passed, 1 skipped`(번역 게이트 44 포함) → Task 9 뒤 `150 passed, 1 skipped`(새 게이트 테스트 15).
- 추적하지 않는 `result.json`(저장소 루트)은 건드리지 않는다. `git add`는 각 Task에 적은 파일만. 푸시하지 않는다.
- 커밋 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.
- **개인정보**: 이 계획과 커밋에는 실제 주소·장치 이름을 쓰지 않는다(예시 주소는 문서용 `192.0.2.x`). 실빌드 확인(Task 10·11)의 캡처·글 쏟기 파일은 스크래치에만 둔다 — 화면에 사용자의 다른 창·대화가 찍힐 수 있어 커밋하지 않고 보고에도 옮기지 않는다.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs` | `MiscSettings.showAdvanced`(bool, 기본 false — 스키마 버전 그대로) |
| `Assets/Scripts/OpenMascotAI/Settings/SettingsService.cs` | `CarryOverExternalFields`에 `misc.showAdvanced` 한 줄(확인·취소가 덮어쓰지 않게) |
| `Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs` (새) | 단계 표(`SettingLevel`·`SettingLevelEntry`·`SettingLevels` — 줄 113개(씬 91·코드 12·내부 10), 알림 이름 13개, 코드 Id 12개, 페이지 통째 단계, 보기 판정) |
| `Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs` (새) | 탭 이름·옛 이름 별칭(Sound→Voice·Password→Lock·Reset→Etc, 옛 탭이 없어진 뒤에만)·숫자·`-settingstab`의 b/m |
| `Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` (새) | `-uiview`·`-uilang`·`-uitextdump` 읽기(순수) |
| `Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingLevelTag.cs` (새) | 줄 표지(단계 × 상황, `ApplyView`·`SetContext`) |
| `Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs` (새) | 씬 대상에 표지 달기·코드 줄 표지·보기 적용(이 단계는 `-uiview`일 때만)·씬에 없는 대상·표지 없는 줄 |
| `Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsLayoutCheck.cs` | 런타임 예약 줄 앞붙이 건너뛰기, 단계 표 대상 대조 경고 한 줄 |
| `Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` | 기동 끝에 `SettingsViewFilter.Install`, `-mappingwindow` 설치 |
| `Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` | `-settingstab` 이름·별칭, 글 쏟기(설정 페이지·로그 창·표정·모션 창), `-mappingwindow` |
| `Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs` | `open_tab`이 `SettingsTabNames`로 탭을 읽는다 |
| `Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs` | 대기 모션 간격 4줄·글자 크기 줄 `SetContext`, 장치·모니터 드롭다운 사용자 데이터 표지 |
| `Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GraphicsPanelController.cs` | 다이나믹 해상도 `SetContext`(숨김이 이기게) |
| `Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` | 3D 보기 3줄 `SetContext`, 캐릭터 드롭다운 사용자 데이터 표지 |
| `Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` | 다른 기기 경고 `SetContext`, 구역 표지 `BeginSection`(구역 11개) |
| `Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.Lists.cs` | 예약·메모 줄 글 사용자 데이터 표지 |
| `Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs` | 최근 판정 줄 코드 표지(고급) |
| `Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SoundTabController.cs` | 출력 장치 드롭다운 사용자 데이터 표지 |
| `Assets/Scripts/OpenMascotAI/Layout/DetailToggleModel.cs`·`HoverHintPlacement.cs` (새) | '▸ 자세히' 판정·풍선 자리(순수) |
| `Assets/Scripts/OpenMascotAI/GUI/Widgets/DetailToggle.cs`·`HoverHint.cs`·`UiTextRole.cs` (새) | 부품 둘(이 단계는 부르는 곳 없음)·글 검사 표지 |
| `Assets/Scripts/OpenMascotAI/Layout/UiTextDumpModel.cs` (새) | 글 모음 → 검사기 입력 JSON(순수) |
| `Assets/Scripts/OpenMascotAI/GUI/Localize/UiTextDump.cs` (새) | 실빌드 글 쏟기(`-uitextdump`) |
| `Assets/Scripts/OpenMascotAI/GUI/Localize/LocBootstrap.cs` | `-uilang`(그 실행에서만, 저장 안 함) |
| `Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs` | 대화 기록 창 대화 내용·대화 목록 사용자 데이터 표지 |
| `Assets/Tests/EditMode/Settings/SettingsServiceTests.cs` | `showAdvanced` 테스트 3개(끝에) |
| `Assets/Tests/EditMode/Settings/SettingLevelsTests.cs`·`SettingsTabNamesTests.cs`·`UiDebugArgsTests.cs` (새) | 15·32·3개 |
| `Assets/Tests/EditMode/Layout/DetailToggleModelTests.cs`·`UiTextDumpModelTests.cs` (새) | 10·4개 |
| `Assets/Tests/EditMode/UiText/OpenMascotAI.UiText.Tests.asmdef`·`PureUiTextDumpTests.cs` (새) | (가) 순수 모델 글 내보내기 1개 |
| `Assets/Resources/Localization/en.json` | 새 문구 12개 영어(도구가 고친다) |
| `scripts/ui/check_client_copy.py`·`test_check_client_copy.py`·`client_copy_gate.json` (새) | (다) 정적 게이트·테스트 15개·기준치(위반 272건) |

(경로의 `Assets/…`는 `OpenMascotAI_Client/Assets/…`. 새 파일마다 `.meta`가 함께 있다.)

---
### Task 0: 스크래치 Unity 사본·도우미 스크립트·기준선

Unity 검사는 실제 프로젝트가 아니라 스크래치 사본에서 돌린다(작업 환경). 사본은 한 번 만들고, 검사 때마다 실제 저장소의 `Assets`·`Packages`·`ProjectSettings`를 사본에 맞춘 뒤(`/MIR` — 바뀐 파일만 복사) Unity를 배치로 한 번 돌린다. 스크래치패드 경로가 길어 Unity·IL2CPP가 260자를 넘을 수 있으므로 `%TEMP%\omac1` 정션으로 짧게 부른다(메모리 노트 '클라 실빌드 무인 캡처 요령').

**Files:** (저장소 변경 없음 — 스크래치만)

- [ ] **Step 1: 스크래치 폴더와 정션**

`<스크래치>`는 이 세션의 스크래치패드 폴더다(시스템 안내의 Scratchpad directory). PowerShell:

```powershell
$S = "<스크래치>\c1unity"
New-Item -ItemType Directory -Force $S | Out-Null
if (-not (Test-Path "$env:TEMP\omac1")) { cmd /c mklink /J "$env:TEMP\omac1" "$S" }
Get-Item "$env:TEMP\omac1" | Select-Object FullName, LinkType, Target
```

Expected: `LinkType`이 `Junction`이고 `Target`이 `<스크래치>\c1unity`.

- [ ] **Step 2: 도우미 스크립트**

`<스크래치>\c1unity\c1unity.ps1`을 아래 내용으로 만든다(Write 도구 — 저장소 밖이라 커밋하지 않는다).

```powershell
# c1unity.ps1 — 캐릭터 앱 C1 계획의 Unity 검사 도우미(스크래치 전용). 쓰는 법: . "<스크래치>\c1unity\c1unity.ps1"
# 실제 저장소의 클라이언트를 스크래치 사본에 맞추고(Sync-Scratch), Unity를 배치로 한 번 돌리며(Invoke-ScratchUnity — CPU 제한), 결과 XML을 읽는다(Read-TestRun).
$Repo  = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$Live  = "$Repo\OpenMascotAI_Client"
# %TEMP%는 8.3 짧은 이름(사용자 이름이 길면 "…~1" 꼴)일 수 있다 — Unity에 짧은 이름 경로를 주면 에디터의 Resources.Load가 null을 돌려
# GraphicsPresetDesignTests 등 9개가 실패한다(2026-10-16 확인). 그래서 긴 이름으로 바꾼 정션 경로를 Unity에 준다.
$Tmp   = (Get-Item $env:TEMP).FullName
$Proj  = "$Tmp\omac1\OpenMascotAI_Client"     # 정션 경로(긴 이름) — Unity에는 늘 이 경로를 준다
$Unity = "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe"

function Sync-Scratch {
  foreach ($d in "Assets", "Packages", "ProjectSettings") {
    robocopy "$Live\$d" "$Proj\$d" /MIR /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy 실패($d): 종료 코드 $LASTEXITCODE" }
  }
  # ReleaseLayoutTests가 <프로젝트>\..\scripts\package-release.ps1을 읽는다 — 저장소와 같은 자리(사본 옆)에 둔다
  robocopy "$Repo\scripts" "$Tmp\omac1\scripts" package-release.ps1 /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
  if ($LASTEXITCODE -ge 8) { throw "robocopy 실패(scripts): 종료 코드 $LASTEXITCODE" }
  # 사본은 제품 이름을 따로 쓴다 — 회사·제품 이름이 같으면 사본의 Unity가 사용자 앱의 LocalLow 폴더(persistentDataPath — EditMode가 늘
  # TestResults.xml을 쓰고, 확인용 빌드는 도움말 캐시 등을 쓴다)와 PlayerPrefs 레지스트리 키(옛 잠금 키 옮기기가 지우고, Unity가 창 크기·모니터 키를 쓴다)를
  # 사용자 앱과 함께 쓴다. exe 이름·창 고르기(프로세스 id + 창 클래스)·단일 인스턴스 뮤텍스는 제품 이름을 쓰지 않는다.
  $ps = "$Proj\ProjectSettings\ProjectSettings.asset"
  $t = [IO.File]::ReadAllText($ps)
  $u = $t -replace '(?m)^  productName: OpenMascotAI$', '  productName: OpenMascotAI C1 Check'
  if ($u -eq $t) { throw "ProjectSettings.asset의 productName 줄을 찾지 못함" }
  [IO.File]::WriteAllText($ps, $u, (New-Object Text.UTF8Encoding $false))
}

function Invoke-ScratchUnity([string[]]$UnityArgs, [int]$TimeoutMin = 40) {
  if (Test-Path "$Proj\Temp\UnityLockfile") { throw "스크래치 사본을 다른 Unity가 열고 있다 — 끝날 때까지 기다린다" }
  $p = Start-Process -FilePath $Unity -ArgumentList (@("-batchmode", "-projectPath", $Proj) + $UnityArgs) -PassThru
  $p.ProcessorAffinity = 0xFFF
  $p.PriorityClass = "BelowNormal"
  if (-not $p.WaitForExit($TimeoutMin * 60000)) { Stop-Process -Id $p.Id -Force; throw "Unity 시간 초과" }
  return $p.ExitCode
}

function Read-TestRun([string]$Xml) {
  if (-not (Test-Path $Xml)) { return "결과 XML 없음 — 컴파일 실패일 수 있다(로그의 error CS를 본다)" }
  [xml]$x = Get-Content $Xml -Encoding UTF8
  $r = $x.'test-run'
  "total=$($r.total) passed=$($r.passed) failed=$($r.failed) skipped=$($r.skipped)"
  $x.SelectNodes("//test-case[@result='Failed']") | ForEach-Object { "FAILED " + $_.fullname }
}

function Show-CompileErrors([string]$Log) {
  Select-String -Path $Log -Pattern "error CS" | Select-Object -First 20 | ForEach-Object { $_.Line }
}
```

저장한 뒤 BOM을 붙인다 — Windows PowerShell 5.1은 BOM 없는 UTF-8 `.ps1`을 시스템 코드 페이지(cp949)로 읽어 한글 메시지가 깨진다(함수는 돈다):

```powershell
$f = "<스크래치>\c1unity\c1unity.ps1"
Set-Content -Path $f -Value (Get-Content -Raw -Encoding UTF8 $f) -Encoding UTF8 -NoNewline
. $f; Read-TestRun "$Proj\Logs\없음.xml"
```

Expected: `결과 XML 없음 — 컴파일 실패일 수 있다(로그의 error CS를 본다)`(글자가 깨지지 않는다).

- [ ] **Step 3: 첫 복사(한 번만)**

실제 클라이언트 폴더를 통째로(빌드 산출물·임시 폴더 빼고, `Library` 포함 — 처음 가져오기를 줄인다) 사본으로 복사한다. 수 GB라 몇 분 걸린다. 에디터가 실제 프로젝트를 열고 있으면 `Library`의 잠긴 파일 몇 개가 실패로 남을 수 있다(종료 코드 8 이상) — Unity가 다시 만들므로 괜찮다.

```powershell
. "<스크래치>\c1unity\c1unity.ps1"
robocopy $Live $Proj /E /XD Temp Logs Builds Build obj .vs UserSettings /XF *.csproj *.sln *.log /NFL /NDL /NJH /NJS /NP /R:1 /W:1
Test-Path "$Proj\Assets\Scripts\OpenMascotAI\Settings\AppSettings.cs"
```

Expected: `True`. robocopy의 종료 코드는 0~7이 성공이다(1 = 파일을 복사함 — 실행 도구가 "exit code 1"을 실패로 보여도 괜찮다). 2026-10-16 계획 검증 때 약 7 GB가 34초 걸렸다.

- [ ] **Step 4: EditMode 기준선(스크래치 사본, HEAD 그대로)**

```powershell
. "<스크래치>\c1unity\c1unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c1_base.xml", "-logFile", "$Proj\Logs\c1_base.log")
Read-TestRun "$Proj\Logs\c1_base.xml"
Select-String -Path "$Proj\Logs\c1_base.log" -Pattern "Saving results to"
```

Expected: `Saving results to` 두 줄 — 테스트 러너가 늘 남기는 사본(`…\LocalLow\MelissaIndustry\OpenMascotAI C1 Check\TestResults.xml` — 끝이 `\OpenMascotAI\TestResults.xml`이면 사본의 제품 이름이 바뀌지 않은 것이니 멈추고 `Sync-Scratch`를 본다)과 `-testResults`의 `c1_base.xml`. `failed=1`이고 실패 줄은 `FAILED …OrtUnityEnvTest.GetOrtLibPathExists`(서드파티 기존) 하나. `total`을 이 계획의 기준선 `B`로 적어 둔다(2026-10-16 계획 검증 때 HEAD `f297c778`에서 3238 — 2026-10-06 기록은 3127). 실패가 `GraphicsPresetDesignTests`·`FrameLimitMigrationRulesTests`(9개, "GraphicsPresetLibrary.asset이 Resources에 있어야 한다")나 `ReleaseLayoutTests.PackageScript_*`(3개, "패키징 스크립트 없음")로 더 나오면 사본 환경 문제다 — 앞의 것은 Unity에 8.3 짧은 이름 경로를 준 것(`$Proj`가 `~1` 꼴인지 본다), 뒤의 것은 `Sync-Scratch`가 `scripts\package-release.ps1`을 사본 옆에 두지 않은 것. 첫 실행은 사본의 가져오기·컴파일 때문에 오래 걸린다(수십 분일 수 있다 — 시간 초과 40분, 넘으면 `-TimeoutMin 90`으로 한 번 더).

- [ ] **Step 5: 스크립트 게이트 기준선**

Run(저장소 루트): `$PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider`
Expected: `135 passed, 1 skipped`(번역 게이트 44 포함, playwright가 없는 환경이라 1개 건너뜀).

---
### Task 1: '고급 설정 보기' 값 `misc.showAdvanced` — 이월·초기화

스펙 §4-1: `settings.json`의 `misc.showAdvanced`(bool, 기본 false) 한 칸. 키가 없는 옛 파일도 false로 읽혀 스키마 버전(`AppSettings.CurrentVersion` 6)을 올리지 않는다. 메뉴 아래 스위치(다음 단계 C2)가 트레이 토글처럼 Current에 바로 쓰고 바로 저장하므로 `SettingsService.CarryOverExternalFields`에 한 줄 더해 [확인]·[취소]가 덮어쓰지 않게 하고(같은 목록을 쓰는 '저장하지 않은 변경' 판정도 저절로 이 칸을 빼게 된다), 설정 초기화(`ResetToDefaults` — 새 `AppSettings`) 뒤에는 꺼진다. 이 단계는 값과 그 규칙만 — 스위치·저장값으로 거르기는 C2.

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs` (`MiscSettings` 끝)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsService.cs` (`CarryOverExternalFields`)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsServiceTests.cs` (클래스 끝에 3개)

- [ ] **Step 1: 실패하는 테스트 작성**

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsServiceTests.cs` — 클래스 맨 끝에 '고급 설정 보기' 테스트 3개:

바꾸기 전:
```csharp
            Assert.IsTrue(SettingsService.HasUnsavedChanges(cur, draft2), "알림 필터를 바꾸면 미저장 변경");
        }
    }
}
```
바꾼 뒤:
```csharp
            Assert.IsTrue(SettingsService.HasUnsavedChanges(cur, draft2), "알림 필터를 바꾸면 미저장 변경");
        }

        // ── '고급 설정 보기'(misc.showAdvanced, 스펙 2026-10-16 character-app-ui §4-1) ─────────────────

        [Test]
        public void ShowAdvanced_DefaultsOff_AndOldFilesReadAsOff()
        {
            Assert.IsFalse(new AppSettings().misc.showAdvanced, "처음엔 꺼짐(새 설치)");
            File.WriteAllText(_path, "{\"version\":6,\"misc\":{\"uiLanguage\":\"ko\"}}");
            SettingsService.Init(_path, null);
            Assert.IsFalse(SettingsService.Current.misc.showAdvanced, "키가 없는 예전 파일도 꺼짐(기존 설치)");
            Assert.AreEqual(AppSettings.CurrentVersion, SettingsService.Current.version, "스키마 버전은 그대로");
        }

        [Test]
        public void ShowAdvanced_IsCarriedOver_SoConfirmAndUnsavedCheckIgnoreIt()
        {
            // 메뉴 아래 스위치가 Current에 바로 쓰고 바로 저장한다 — 설정 창의 확인이 되돌리거나 '저장하지 않은 변경'으로 세면 안 된다.
            var cur = new AppSettings();
            var draft = SettingsService.Clone(cur);
            cur.misc.showAdvanced = true;
            Assert.IsFalse(SettingsService.HasUnsavedChanges(cur, draft), "스위치는 미저장 변경이 아니다");
            SettingsService.CarryOverExternalFields(cur, draft);
            Assert.IsTrue(draft.misc.showAdvanced);
        }

        [Test]
        public void ShowAdvanced_SurvivesConfirm_AndTurnsOffOnReset()
        {
            SettingsService.Init(_path, null);
            var draft = SettingsService.BeginDraft();
            SettingsService.Current.misc.showAdvanced = true;   // 설정 창이 열린 채 스위치를 켰다(Current에 바로)
            SettingsService.Save();
            SettingsService.CarryOverExternalFields(SettingsService.Current, draft);
            SettingsService.CommitDraft();
            Assert.IsTrue(SettingsService.Current.misc.showAdvanced, "[확인]이 스위치를 되돌리지 않는다");
            Assert.IsTrue(SettingsStore.Load(_path).misc.showAdvanced);
            SettingsService.ResetToDefaults();
            Assert.IsFalse(SettingsService.Current.misc.showAdvanced, "설정 초기화 뒤에는 꺼진다");
            Assert.IsFalse(SettingsStore.Load(_path).misc.showAdvanced);
        }
    }
}
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c1unity\c1unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsServiceTests", "-testResults", "$Proj\Logs\c1_t1_red.xml", "-logFile", "$Proj\Logs\c1_t1_red.log")
Show-CompileErrors "$Proj\Logs\c1_t1_red.log"
```

Expected: 컴파일 실패 — `error CS1061: 'MiscSettings' does not contain a definition for 'showAdvanced'`(줄이 여럿), 결과 XML 없음.

- [ ] **Step 3: 구현**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs` — `MiscSettings` 끝에 칸 하나:

바꾸기 전:
```csharp
        public int windowScalePercent = WindowScaleModel.DefaultPercent;
    }
```
바꾼 뒤:
```csharp
        public int windowScalePercent = WindowScaleModel.DefaultPercent;
        /// <summary>
        /// '고급 설정 보기'(스펙 2026-10-16 character-app-ui §4-1) — 켜면 설정 창·표정·모션 창의 고급 항목이 보인다. 처음엔 꺼짐(새 설치·기존 설치 같음 —
        /// 키가 없는 예전 파일도 false로 읽혀 스키마 버전을 올리지 않는다). 설정 창 메뉴 아래 스위치가 Current에 바로 쓰고 바로 저장하는 표시 설정이라
        /// CarryOverExternalFields가 이월한다(확인·취소가 덮어쓰지 않게). 설정 초기화 뒤에는 꺼진다. 스위치와 이 값으로 거르기는 다음 단계(C2) —
        /// 그 전에는 검사·촬영용 명령행 -uiview만 보기를 정한다(Settings/UiDebugArgs, 저장 안 함).
        /// </summary>
        public bool showAdvanced = false;
    }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsService.cs` — 설정 창 밖 기록 목록에 한 줄:

바꾸기 전:
```csharp
            draft.misc.lastGreetingDate = cur.misc.lastGreetingDate;     // 하루 첫 인사를 마친 날짜 — greeting_result (ServerClient, F22)
```
바꾼 뒤:
```csharp
            draft.misc.lastGreetingDate = cur.misc.lastGreetingDate;     // 하루 첫 인사를 마친 날짜 — greeting_result (ServerClient, F22)
            draft.misc.showAdvanced = cur.misc.showAdvanced;             // '고급 설정 보기' — 설정 창 메뉴 아래 스위치가 Current에 바로 쓴다(스펙 2026-10-16 character-app-ui §4-1)
```

- [ ] **Step 4: 테스트가 통과하는지 확인**

```powershell
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsServiceTests", "-testResults", "$Proj\Logs\c1_t1.xml", "-logFile", "$Proj\Logs\c1_t1.log")
Read-TestRun "$Proj\Logs\c1_t1.xml"
```

Expected: `total=70 passed=70 failed=0`(기존 67 + 새 3).

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsService.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsServiceTests.cs
git commit -m "feat(client): settings.json misc.showAdvanced('고급 설정 보기', 기본 꺼짐 — 키 없는 옛 파일도 꺼짐, 스키마 버전 그대로) + CarryOverExternalFields 이월(확인·취소·미저장 판정이 스위치를 건드리지 않음), 설정 초기화 뒤 꺼짐 — 스펙 2026-10-16 character-app-ui §4-1, 스위치는 C2

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 2: 단계 표 `Settings/SettingLevels` — `AppSettings` 대조 테스트(분류 누락 검사)

스펙 §4-2·§10-2: 단계의 단일 출처(관리 패널 `levels.js`와 같은 몫). 줄 하나 = (Id, 단계, 페이지, 대상, 설정 경로, 알림 이름). 대상 이름은 지금 씬(14탭) 기준이다 — 씬을 파이썬으로 펼쳐(프리팹 인스턴스 포함) 모든 설정 페이지의 카드·행 이름을 확인해 적었다(계획 검증 기록). 단계는 스펙 §3의 표(사용자 결정 3 포함)대로이되, 지금 막으면 동작이 깨지는 것만 그 단계까지 미룬다 — [서버 설정 적용]은 C5(저장 방식)가 [확인]으로 서버 칸을 저장하게 할 때까지 Basic이다(지금은 서버 칸을 저장하는 유일한 길).

EditMode `SettingLevelsTests`가 지키는 것: ① `AppSettings`의 공개 칸(Obsolete 제외, 리플렉션 — 섹션 class는 들어가고 섹션 목록은 `[]`, 구조체 `HotkeyCombo`는 잎, 표에 통째로 적은 `windows`는 그 아래로 들어가지 않는다)이 표의 설정 경로와 정확히 같다(빠진 칸·표에만 있는 오타 모두 실패, 한 칸이 두 줄에 있어도 실패) ② Id가 겹치지 않는다 ③ 알림 이름은 설정 경로가 있는 고급 줄에 모두, 거기에만(스펙 §4-6의 13개) ④ 대상 꼴(1~3조각)·내부 칸 꼴 ⑤ 한 카드를 통째 줄과 행 줄로 섞어 적지 않는다, 자식 줄의 부모 행이 표에 있다 ⑥ 코드 Id 상수 12개가 모두 표의 코드 줄 ⑦ 보기 판정 ⑧ 페이지 통째 단계(개발자 도구 = 고급 전용) ⑨ 결정 3의 분류. 씬에 대상이 실제로 있는지는 런타임이 본다(Task 4 — EditMode는 GUI를 참조할 수 없다).

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs` (+ `.meta`)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs` (+ `.meta`)
- Modify: `OpenMascotAI_Client/Assets/Resources/Localization/en.json` (도구 — 알림 이름 10개)

- [ ] **Step 1: 실패하는 테스트 작성**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/SettingLevelsTests.cs
// 설정 화면 단계 표(SettingLevels, 스펙 2026-10-16 character-app-ui §4-2·§10-2)의 분류 누락 검사 — AppSettings의 모든 공개 칸(Obsolete 제외)이
// 표의 설정 경로와 정확히 같은지(리플렉션 — 새 설정을 넣고 분류를 빼먹거나, 표에 없는 칸 이름을 적으면 실패), Id가 겹치지 않는지, 알림 이름이
// 설정 경로가 있는 고급 줄에 모두(그리고 거기에만) 있는지, 대상 이름 꼴·코드 Id·보기 판정·결정 3의 분류를 본다.
// 씬에 대상이 실제로 있는지는 런타임 기동 자가 점검(SettingsLayoutCheck)과 글 쏟기(-uitextdump)가 본다 — EditMode는 GUI 어셈블리를 참조할 수 없다.
// EN: Classification gate for SettingLevels — reflection over AppSettings must equal the table's paths, ids are unique,
//     notice names sit exactly on advanced rows with paths, plus target shape, code ids, visibility and spot checks.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace OpenMascotAI.Settings.Tests
{
    public class SettingLevelsTests
    {
        /// <summary>AppSettings 공개 칸의 경로 — 섹션 클래스(이 네임스페이스의 class)는 들어가고, 섹션 목록은 "[]"를 붙여 원소로, 값·글·구조체(HotkeyCombo)는 잎.
        /// 표에 경로가 통째로 있으면(windows) 그 아래로 들어가지 않는다.</summary>
        static List<string> LeafPaths(ICollection<string> covered)
        {
            var into = new List<string>();
            Walk(typeof(AppSettings), "", covered, into);
            return into;
        }

        static void Walk(Type type, string prefix, ICollection<string> covered, List<string> into)
        {
            foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.IsDefined(typeof(ObsoleteAttribute), false)) continue;
                var path = prefix + f.Name;
                var t = f.FieldType;
                if (covered.Contains(path)) { into.Add(path); continue; }
                if (IsSection(t)) { Walk(t, path + ".", covered, into); continue; }
                if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>) && IsSection(t.GetGenericArguments()[0]))
                { Walk(t.GetGenericArguments()[0], path + "[].", covered, into); continue; }
                into.Add(path);
            }
        }

        static bool IsSection(Type t) => t.IsClass && t != typeof(string) && t.Namespace == typeof(AppSettings).Namespace;

        static List<string> TablePaths() => SettingLevels.All.SelectMany(e => e.Paths).ToList();

        [Test]
        public void EveryPublicAppSettingsField_HasExactlyOneLevel()
        {
            var table = TablePaths();
            var leaves = LeafPaths(new HashSet<string>(table));
            var missing = leaves.Except(table).ToList();
            var unknown = table.Except(leaves).ToList();
            Assert.That(missing, Is.Empty, "단계 표(SettingLevels)에 없는 설정 칸 — 표에 줄을 더한다: " + string.Join(", ", missing));
            Assert.That(unknown, Is.Empty, "AppSettings에 없는 경로가 표에 있다(오타·지운 칸): " + string.Join(", ", unknown));
            var twice = table.GroupBy(p => p).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Assert.That(twice, Is.Empty, "한 설정 칸이 두 줄에 있다: " + string.Join(", ", twice));
            Assert.That(leaves.Count, Is.GreaterThan(120), "리플렉션이 칸을 거의 못 찾았다 — 걷기 규칙 확인");
        }

        [Test]
        public void Ids_AreUnique_AndSceneIdsArePageSlashTarget()
        {
            var ids = SettingLevels.All.Select(e => e.Id).ToList();
            var twice = ids.GroupBy(i => i).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Assert.That(twice, Is.Empty, "Id가 겹친다: " + string.Join(", ", twice));
            foreach (var e in SettingLevels.All.Where(x => x.IsScene))
                Assert.That(e.Id, Is.EqualTo(e.Page + "/" + e.Target), e.Id);
        }

        [Test]
        public void NoticeNames_SitExactlyOnAdvancedRowsWithSettings()
        {
            foreach (var e in SettingLevels.All)
            {
                bool advancedWithPaths = e.Level == SettingLevel.Advanced && e.Paths.Count > 0;
                if (advancedWithPaths)
                    Assert.That(e.NoticeName, Is.Not.Null.And.Not.Empty, e.Id + " — 고급 설정 줄에는 숨긴 값 알림 이름이 있어야 한다");
                else
                    Assert.That(e.NoticeName, Is.Null, e.Id + " — 알림 이름은 설정 경로가 있는 고급 줄에만");
            }
            var names = SettingLevels.All.Where(e => e.NoticeName != null).Select(e => e.NoticeName).Distinct().ToList();
            Assert.That(names, Is.EquivalentTo(new[]
            {
                "대기 모션 간격", "최대 프레임", "화면 품질 세부", "한 번 더 묻기 세부", "도구 허용", "실행 기록 남기기", "한도",
                "파일 색인", "캐릭터 말투(LoRA)", "포트 번호", "리얼톡 세부", "알림 거르기", "감정 상태 함께 보내기",
            }), "스펙 §4-6의 알림 이름 13개");
        }

        [Test]
        public void Rows_HaveWellFormedTargets()
        {
            foreach (var e in SettingLevels.All)
            {
                if (e.Level == SettingLevel.Internal)
                {
                    Assert.That(e.Page, Is.Empty, e.Id + " — 내부 칸은 페이지가 없다");
                    Assert.That(e.Target, Is.Empty, e.Id);
                    Assert.That(e.Paths, Is.Not.Empty, e.Id + " — 내부 칸은 설정 경로가 있어야 한다");
                    continue;
                }
                Assert.That(e.Page, Is.Not.Empty, e.Id + " — 화면 줄은 페이지가 있다");
                if (!e.IsScene) continue;
                var parts = e.TargetParts;
                Assert.That(parts.Length, Is.InRange(1, 3), e.Id + " — 대상은 카드·카드/행·카드/행/자식");
                Assert.That(parts.All(p => p.Trim().Length > 0 && p == p.Trim()), e.Id + " — 빈 조각·앞뒤 공백");
            }
        }

        [Test]
        public void ACard_IsEitherWholeOrListedByRows()
        {
            // 카드 통째 줄("카드")과 행 줄("카드/행")을 같은 카드에 섞지 않는다 — 카드 단계를 어느 쪽에서 정하는지 하나로.
            var whole = SettingLevels.All.Where(e => e.IsScene && e.TargetParts.Length == 1).Select(e => e.Page + "/" + e.TargetParts[0]).ToList();
            var rowCards = SettingLevels.All.Where(e => e.IsScene && e.TargetParts.Length >= 2).Select(e => e.Page + "/" + e.TargetParts[0]).Distinct();
            Assert.That(whole.Intersect(rowCards), Is.Empty);
            // 자식 줄("카드/행/자식")은 그 행이 표에 있어야 한다(행 단계가 먼저 정해진다).
            foreach (var e in SettingLevels.All.Where(x => x.IsScene && x.TargetParts.Length == 3))
            {
                var row = e.Page + "/" + e.TargetParts[0] + "/" + e.TargetParts[1];
                Assert.That(SettingLevels.Find(row), Is.Not.Null, e.Id + " — 부모 행 " + row + "이 표에 없다");
            }
        }

        [Test]
        public void CodeIds_AreAllCodeRowsInTheTable()
        {
            var consts = typeof(SettingLevels.Ids).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()).ToList();
            Assert.That(consts.Count, Is.EqualTo(12));
            foreach (var id in consts)
            {
                var e = SettingLevels.Find(id);
                Assert.That(e, Is.Not.Null, id + " — 표에 코드 줄이 없다");
                Assert.That(e.IsCode, Is.True, id + " — 코드 줄이어야 한다(대상 없음)");
            }
            var codeRows = SettingLevels.All.Where(e => e.IsCode).Select(e => e.Id).ToList();
            Assert.That(codeRows, Is.EquivalentTo(consts), "표의 코드 줄은 모두 Ids 상수로 부른다");
        }

        [TestCase(SettingLevel.Basic, false, true)]
        [TestCase(SettingLevel.Basic, true, true)]
        [TestCase(SettingLevel.Advanced, false, false)]
        [TestCase(SettingLevel.Advanced, true, true)]
        [TestCase(SettingLevel.Hidden, false, false)]
        [TestCase(SettingLevel.Hidden, true, false)]
        [TestCase(SettingLevel.Internal, true, false)]
        public void IsShown_FollowsTheLevel(SettingLevel level, bool advanced, bool shown)
        {
            Assert.That(SettingLevels.IsShown(level, advanced), Is.EqualTo(shown));
        }

        [Test]
        public void PageLevels_DebugIsAdvancedOnly_AndNotSplitIntoRows()
        {
            Assert.That(SettingLevels.TryGetPageLevel("Debug", out var debug), Is.True);
            Assert.That(debug, Is.EqualTo(SettingLevel.Advanced));
            Assert.That(SettingLevels.TryGetPageLevel("Guide", out var guide) && guide == SettingLevel.Basic, Is.True);
            Assert.That(SettingLevels.TryGetPageLevel("About", out var about) && about == SettingLevel.Basic, Is.True);
            Assert.That(SettingLevels.TryGetPageLevel("Menu", out _), Is.False);
            Assert.That(SettingLevels.RowPages, Is.EqualTo(new[]
                { "Menu", "Graphic", "Jarvis", "Voice", "Sound", "Monitoring", "Etc", "Lock", "Password", "Update", "Reset" }));
        }

        [Test]
        public void SpecDecisions_AreEncoded()
        {
            // 사용자 결정 3(2026-10-16): 감정 이미지 = 고급, 단축키 = 기본, [표정·모션 설정] = 기본, MyIP·다이나믹 해상도 = 숨김.
            Assert.That(SettingLevels.Find("Menu/EmotionImageCard").Level, Is.EqualTo(SettingLevel.Advanced));
            Assert.That(SettingLevels.Find("Etc/HotkeyCard").Level, Is.EqualTo(SettingLevel.Basic));
            Assert.That(SettingLevels.Find("Menu/CharacterCard/CharacterButtons2").Level, Is.EqualTo(SettingLevel.Basic));
            Assert.That(SettingLevels.Find("Menu/CharacterCard/CharacterButtons2/OpenFolderButton").Level, Is.EqualTo(SettingLevel.Advanced));
            Assert.That(SettingLevels.Find("Monitoring/ConnectionCard/IP/MyIPViewButton").Level, Is.EqualTo(SettingLevel.Hidden));
            Assert.That(SettingLevels.LevelOfPath("graphics.custom.dynamicResolution"), Is.EqualTo(SettingLevel.Hidden));
            // 서버 연결: 주소·접속 코드는 기본, 포트는 고급(스펙 §3-5). '고급 설정 보기' 값 자체는 내부 칸.
            Assert.That(SettingLevels.LevelOfPath("server.ip"), Is.EqualTo(SettingLevel.Basic));
            Assert.That(SettingLevels.LevelOfPath("server.port"), Is.EqualTo(SettingLevel.Advanced));
            Assert.That(SettingLevels.LevelOfPath("misc.showAdvanced"), Is.EqualTo(SettingLevel.Internal));
            Assert.That(SettingLevels.LevelOfPath("nope.nothing"), Is.Null);
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs.meta`

```text
fileFormatVersion: 2
guid: 8ac49deba4154a2082102765af8651fe
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c1unity\c1unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingLevelsTests", "-testResults", "$Proj\Logs\c1_t2_red.xml", "-logFile", "$Proj\Logs\c1_t2_red.log")
Show-CompileErrors "$Proj\Logs\c1_t2_red.log"
```

Expected: 컴파일 실패 — `error CS0103: The name 'SettingLevels' does not exist in the current context`·`error CS0246: … 'SettingLevel' could not be found`, 결과 XML 없음.

- [ ] **Step 3: 단계 표 작성**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Settings/SettingLevels.cs
// 설정 화면 단계의 단일 출처(스펙 2026-10-16 character-app-ui §4-2) — 줄 하나 = (Id, 단계, 페이지, 대상, 설정 경로, 알림 이름).
// 단계: Basic(고급을 꺼도 보임)·Advanced('고급 설정 보기'를 켜야 보임)·Hidden(어느 보기에서도 숨김 — 값·코드·씬은 그대로)·Internal(설정 창에 줄이 없는 칸).
// 대상: 씬에 구운 줄은 "카드/행"(카드 통째는 "카드", 행 안의 버튼 하나만 다르면 "카드/행/버튼"), 코드로 만드는 줄은 대상 없이 Id만 —
// 그 줄을 만드는 코드가 Id를 GUI/SettingsUi/SettingsViewFilter.TagCodeRow에 넘긴다(Ids). 페이지 통째로 나누는 탭은 PageLevelOf.
// AppSettings의 공개 칸(Obsolete 제외)은 모두 어느 줄의 설정 경로에 있어야 한다 — EditMode SettingLevelsTests가 리플렉션으로 대조한다(새 설정에 분류를
// 빼먹으면 실패). 순서·구조는 SettingsLayoutSpec, 단계는 이 표다 — 단계만 바꿀 때는 베이커를 돌리지 않는다(런타임 SettingsViewFilter가 읽는다).
// 대상 이름은 지금 씬(14탭) 기준이다 — 탭을 합치는 단계(C2)가 페이지·카드를 옮길 때 이 표도 함께 고친다. 알림 이름(Notice*)은 숨긴 값 알림
// (같은 스펙 §4-6)이 쓰는 쉬운 말이라 번역 키다(// loc-key).
// EN: Single source of truth for the display level of every settings row (Id, level, page, scene target, settings paths, notice
//     name). Scene rows are addressed as "Card/Row" (whole card "Card", one child "Card/Row/Child"); code-built rows pass an Id.
//     Every public AppSettings field must appear in some row's paths (reflection test). Read at runtime by SettingsViewFilter.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Settings
{
    /// <summary>설정 줄의 화면 단계(스펙 2026-10-16 character-app-ui §4-2).</summary>
    public enum SettingLevel
    {
        /// <summary>고급을 꺼도 보인다.</summary>
        Basic = 0,
        /// <summary>'고급 설정 보기'를 켜야 보인다.</summary>
        Advanced = 1,
        /// <summary>어느 보기에서도 숨긴다 — 값·코드·씬은 그대로(효과 없는 칸·틀린 값을 넣는 버튼).</summary>
        Hidden = 2,
        /// <summary>설정 창에 줄이 없는 칸 — 상태 기록과 창 밖 토글.</summary>
        Internal = 3,
    }

    /// <summary>단계 표 한 줄. 씬 줄(Target 있음)·코드 줄(Page만)·내부 칸(Page·Target 없음) 셋 중 하나다.</summary>
    public sealed class SettingLevelEntry
    {
        /// <summary>줄 Id — 씬 줄은 "페이지/대상", 코드 줄은 그 코드가 넘기는 Id(SettingLevels.Ids), 내부 칸은 "internal.…".</summary>
        public readonly string Id;
        /// <summary>단계.</summary>
        public readonly SettingLevel Level;
        /// <summary>ContentArea 아래 페이지 오브젝트 이름(Menu·Graphic·Jarvis…). 내부 칸은 "".</summary>
        public readonly string Page;
        /// <summary>씬 대상 "카드"·"카드/행"·"카드/행/자식". 코드 줄·내부 칸은 "".</summary>
        public readonly string Target;
        /// <summary>이 줄이 고치는 AppSettings 경로("section.field", 목록 원소는 "characters.states[].field", 통째로는 "windows").</summary>
        public readonly IReadOnlyList<string> Paths;
        /// <summary>숨긴 값 알림의 쉬운 이름(번역 전 원문) — 설정 경로가 있는 Advanced 줄에만. 없으면 null.</summary>
        public readonly string NoticeName;

        /// <summary>필드를 그대로 채운다(표는 SettingLevels의 도우미로 만든다).</summary>
        public SettingLevelEntry(string id, SettingLevel level, string page, string target, string[] paths, string noticeName)
        {
            Id = id;
            Level = level;
            Page = page ?? "";
            Target = target ?? "";
            Paths = paths ?? Array.Empty<string>();
            NoticeName = noticeName;
        }

        /// <summary>씬에 구운 줄인가(대상 이름이 있다).</summary>
        public bool IsScene => Target.Length > 0;
        /// <summary>코드로 만드는 줄인가(페이지는 있고 대상이 없다).</summary>
        public bool IsCode => Target.Length == 0 && Page.Length > 0;
        /// <summary>대상 이름 조각(카드 / 행 / 자식). 대상이 없으면 빈 배열.</summary>
        public string[] TargetParts => Target.Length == 0 ? Array.Empty<string>() : Target.Split('/');
    }

    /// <summary>설정 화면 단계 표와 조회·판정(순수 — EditMode SettingLevelsTests).</summary>
    public static class SettingLevels
    {
        /// <summary>
        /// 런타임이 카드 안에 끼우는 줄(다음 단계의 "고급" 소제목·숨긴 값 알림·안내 줄)의 예약 이름 앞붙이(스펙 §4-3) — 기동 자가 점검
        /// (SettingsLayoutCheck)의 행 순서 비교와 표지 없는 줄 찾기가 건너뛴다.
        /// </summary>
        public const string RuntimeRowPrefix = "ViewRow_";

        // ── 숨긴 값 알림 이름(스펙 §4-6) — 화면에 나오는 쉬운 말, 같은 이름은 한 번만 센다 ──
        /// <summary>대기 모션 간격(무작위·가장 길게·가장 짧게·간격).</summary>
        public const string NoticeIdleInterval = "대기 모션 간격";   // loc-key
        /// <summary>최대 프레임.</summary>
        public const string NoticeMaxFrame = "최대 프레임";   // loc-key
        /// <summary>화면 품질 세부(직접 설정 값).</summary>
        public const string NoticeGraphicsDetail = "화면 품질 세부";   // loc-key
        /// <summary>자비스 — 한 번 더 묻기 세부.</summary>
        public const string NoticeConfirmDetail = "한 번 더 묻기 세부";   // loc-key
        /// <summary>자비스 — 도구 허용.</summary>
        public const string NoticeTools = "도구 허용";   // loc-key
        /// <summary>자비스 — 실행 기록 남기기.</summary>
        public const string NoticeRunLog = "실행 기록 남기기";   // loc-key
        /// <summary>자비스 — 한도.</summary>
        public const string NoticeLimits = "한도";   // loc-key
        /// <summary>자비스 — 파일 색인.</summary>
        public const string NoticeFileIndex = "파일 색인";   // loc-key
        /// <summary>자비스 — 캐릭터 말투(LoRA).</summary>
        public const string NoticeStyle = "캐릭터 말투(LoRA)";   // loc-key
        /// <summary>서버 연결 — 포트 번호.</summary>
        public const string NoticePort = "포트 번호";   // loc-key
        /// <summary>리얼톡 세부.</summary>
        public const string NoticeRealTalk = "리얼톡 세부";   // loc-key
        /// <summary>알림 거르기.</summary>
        public const string NoticeNotificationFilter = "알림 거르기";   // loc-key
        /// <summary>감정 상태 함께 보내기.</summary>
        public const string NoticeEmotion = "감정 상태 함께 보내기";   // loc-key

        /// <summary>코드로 만드는 줄의 Id — 그 줄을 만드는 코드가 SettingsViewFilter.TagCodeRow에 넘긴다(표에 같은 Id의 코드 줄이 있어야 한다).</summary>
        public static class Ids
        {
            /// <summary>자비스 — 모드(켜기·안내·다른 기기 경고).</summary>
            public const string JarvisMode = "jarvis.mode";
            /// <summary>자비스 — 이런 말을 할 수 있어요.</summary>
            public const string JarvisExamples = "jarvis.examples";
            /// <summary>자비스 — 한 번 더 묻기(머리·켜기).</summary>
            public const string JarvisConfirm = "jarvis.confirm";
            /// <summary>자비스 — 한 번 더 묻기 세부(그룹별·따로 켜고 끄기·확인 방식).</summary>
            public const string JarvisConfirmDetail = "jarvis.confirmDetail";
            /// <summary>자비스 — 도구 허용.</summary>
            public const string JarvisTools = "jarvis.tools";
            /// <summary>자비스 — 예약·메모 목록.</summary>
            public const string JarvisLists = "jarvis.lists";
            /// <summary>자비스 — 기록(실행 기록·기억한 허용).</summary>
            public const string JarvisHistory = "jarvis.history";
            /// <summary>자비스 — 사용자 별칭.</summary>
            public const string JarvisAlias = "jarvis.alias";
            /// <summary>자비스 — 한도.</summary>
            public const string JarvisLimits = "jarvis.limits";
            /// <summary>자비스 — 파일 색인.</summary>
            public const string JarvisFileIndex = "jarvis.fileIndex";
            /// <summary>자비스 — 캐릭터 말투(지금 머리 '고급').</summary>
            public const string JarvisStyle = "jarvis.style";
            /// <summary>음성 — 내 목소리만 듣기 카드의 최근 판정 줄(숫자).</summary>
            public const string VoiceVerdict = "voice.speakerVerdict";
        }

        // 페이지 통째 단계 — 줄 단위로 나누지 않는 탭(개발자 도구 = 고급 전용, 도움말·정보 = 설정 줄 없음). 탭 버튼 숨기기는 다음 단계(C2).
        static readonly Dictionary<string, SettingLevel> PageLevels = new Dictionary<string, SettingLevel>
        {
            ["Debug"] = SettingLevel.Advanced,
            ["Guide"] = SettingLevel.Basic,
            ["About"] = SettingLevel.Basic,
        };

        static readonly SettingLevelEntry[] Table =
        {
            // ── 캐릭터(Menu) ──
            Row("Menu", "CharacterCard/CharacterSelect", SettingLevel.Basic, "characters.currentId"),
            Row("Menu", "CharacterCard/CharacterButtons", SettingLevel.Basic),
            Row("Menu", "CharacterCard/CharacterButtons2", SettingLevel.Basic),                 // [매핑 편집] = 표정·모션 설정(결정 3 — 기본)
            Row("Menu", "CharacterCard/CharacterButtons2/OpenFolderButton", SettingLevel.Advanced),
            Row("Menu", "CharacterCard/TextureQuality", SettingLevel.Advanced),                // 캐릭터 파일 값(AppSettings 아님)
            Row("Menu", "CharacterCard/LightIntensity", SettingLevel.Basic, "characters.states[].lightIntensity"),   // 3D일 때만(상황)
            Row("Menu", "CharacterCard/CameraPitch", SettingLevel.Basic, "characters.states[].cameraPitch"),
            Row("Menu", "CharacterCard/CameraYaw", SettingLevel.Basic, "characters.states[].cameraYaw"),
            Row("Menu", "CharacterCard/CharacterConfirm", SettingLevel.Basic),
            Row("Menu", "CharacterCard/CharacterStatus", SettingLevel.Basic),
            Row("Menu", "SizeCard/L2dSize", SettingLevel.Basic, "characters.states[].scaleFactor"),
            Row("Menu", "BubbleInputCard/BubbleText", SettingLevel.Basic, "chat.bubbleText"),
            Row("Menu", "BubbleInputCard/IconFade", SettingLevel.Basic, "chat.iconFade"),
            Row("Menu", "BubbleInputCard/FontSize", SettingLevel.Basic, "chat.talkingFontSize"),
            Row("Menu", "ReactionCard/IsMouseChaser", SettingLevel.Basic, "character.lookTarget"),
            Row("Menu", "ReactionCard/IsIdleMotion", SettingLevel.Basic, "character.idleMotion"),
            AdvRow("Menu", "ReactionCard/IdleMotionRandom", NoticeIdleInterval, "character.idleMotionRandom"),
            AdvRow("Menu", "ReactionCard/IdleMotionRandomMax", NoticeIdleInterval, "character.idleRandomMax"),
            AdvRow("Menu", "ReactionCard/IdleMotionRandomMin", NoticeIdleInterval, "character.idleRandomMin"),
            AdvRow("Menu", "ReactionCard/IdleMotionFixed", NoticeIdleInterval, "character.idleFixed"),
            Row("Menu", "ReactionCard/IsTouchMotion", SettingLevel.Basic, "character.touchMotion"),
            Row("Menu", "ReactionCard/IsThinkBalloon", SettingLevel.Basic, "character.thinkBalloon"),
            Row("Menu", "EmotionImageCard", SettingLevel.Advanced),                            // 감정 이미지(결정 3 — 캐릭터 파일 값)

            // ── 그래픽(Graphic) ──
            Row("Graphic", "TargetMonitorCard/TargetMonitor", SettingLevel.Basic, "desktop.targetMonitor"),
            Row("Graphic", "PresetCard/Preset", SettingLevel.Basic, "graphics.presetId"),
            AdvRow("Graphic", "FrameRateCard/Vsync", NoticeGraphicsDetail, "graphics.custom.vsync"),
            AdvRow("Graphic", "FrameRateCard/FrameLimit", NoticeMaxFrame, "graphics.frameLimit"),
            AdvRow("Graphic", "AntiAliasingCard/Anti", NoticeGraphicsDetail, "graphics.custom.antiMode"),
            AdvRow("Graphic", "AntiAliasingCard/MSAA", NoticeGraphicsDetail, "graphics.custom.msaaQuality"),
            AdvRow("Graphic", "AntiAliasingCard/FXAA", NoticeGraphicsDetail, "graphics.custom.fxaaFastMode", "graphics.custom.fxaaKeepAlpha"),
            AdvRow("Graphic", "AntiAliasingCard/SMAA", NoticeGraphicsDetail, "graphics.custom.smaaQuality"),
            AdvRow("Graphic", "AntiAliasingCard/TAA", NoticeGraphicsDetail, "graphics.custom.taaJitterSpread", "graphics.custom.taaStationaryBlending",
                "graphics.custom.taaMotionBlending", "graphics.custom.taaSharpness"),
            AdvRow("Graphic", "GraphicsEtcCard/AnisotropicFiltering", NoticeGraphicsDetail, "graphics.custom.anisotropic"),
            AdvRow("Graphic", "GraphicsEtcCard/MipMap", NoticeGraphicsDetail, "graphics.custom.mipmapLimit"),
            Row("Graphic", "GraphicsEtcCard/DynamicResolution", SettingLevel.Hidden, "graphics.custom.dynamicResolution"),   // 효과 없는 칸(결정 3)
            AdvRow("Graphic", "GraphicsEtcCard/RenderingPath", NoticeGraphicsDetail, "graphics.custom.renderingPath"),

            // ── 자비스(Jarvis) — 코드가 구역마다 Id를 넘긴다(JarvisTabController.BeginSection) ──
            CodeRow(Ids.JarvisMode, "Jarvis", SettingLevel.Basic, "jarvis.enabled"),
            CodeRow(Ids.JarvisExamples, "Jarvis", SettingLevel.Basic),
            CodeRow(Ids.JarvisConfirm, "Jarvis", SettingLevel.Basic, "jarvis.confirmMaster"),
            AdvCodeRow(Ids.JarvisConfirmDetail, "Jarvis", NoticeConfirmDetail, "jarvis.confirmPower", "jarvis.confirmRecycle", "jarvis.confirmForceKill",
                "jarvis.confirmFileOverwrite", "jarvis.confirmInput", "jarvis.confirmMascotMode", "jarvis.confirmPowershell", "jarvis.confirmAppExit",
                "jarvis.confirmWaitSec", "jarvis.textConfirm", "jarvis.confirmRemember"),
            AdvCodeRow(Ids.JarvisTools, "Jarvis", NoticeTools, "jarvis.allowApp", "jarvis.allowWindow", "jarvis.allowSystem", "jarvis.allowDisplay",
                "jarvis.allowFile", "jarvis.allowWeb", "jarvis.allowShell", "jarvis.allowMedia", "jarvis.allowInput", "jarvis.allowTimer",
                "jarvis.allowClipboard", "jarvis.allowNotes", "jarvis.allowScreen", "jarvis.allowSelf", "jarvis.allowNetwork", "jarvis.allowMemory"),
            CodeRow(Ids.JarvisLists, "Jarvis", SettingLevel.Basic),
            AdvCodeRow(Ids.JarvisHistory, "Jarvis", NoticeRunLog, "jarvis.showInLog"),
            CodeRow(Ids.JarvisAlias, "Jarvis", SettingLevel.Advanced),
            AdvCodeRow(Ids.JarvisLimits, "Jarvis", NoticeLimits, "jarvis.maxCalls", "jarvis.toolTimeoutSec"),
            AdvCodeRow(Ids.JarvisFileIndex, "Jarvis", NoticeFileIndex, "jarvis.fileIndexOn", "jarvis.fileIndexAllDrives", "jarvis.fileIndexWatch"),
            AdvCodeRow(Ids.JarvisStyle, "Jarvis", NoticeStyle, "jarvis.useLora"),

            // ── 음성(Voice) — 첫 두 카드는 이름이 같은 "Card"라 행으로 가리킨다 ──
            Row("Voice", "Card/VadDownLoad", SettingLevel.Basic),                               // 말 시작·끝 감지 파일(없을 때만 — 상황)
            Row("Voice", "Card/CallNow", SettingLevel.Basic, "voice.callNow"),
            Row("Voice", "Card/CallNameHint", SettingLevel.Basic),                              // 런타임 안내 줄(CallNameHintLine)
            Row("Voice", "SpeakerCard", SettingLevel.Basic, "voice.speakerThreshold"),          // 줄은 코드가 만든다(VoiceTabController)
            CodeRow(Ids.VoiceVerdict, "Voice", SettingLevel.Advanced),                          // 최근 판정(숫자)

            // ── 사운드(Sound) ──
            Row("Sound", "OutputCard", SettingLevel.Basic, "sound.outputDeviceId", "sound.volume"),   // 줄은 코드가 만든다(SoundTabController)
            Row("Sound", "MicCard/Mic", SettingLevel.Basic, "voice.micDevice"),

            // ── 서버(Monitoring) ──
            Row("Monitoring", "ConnectionCard/IP", SettingLevel.Basic, "server.ip"),
            Row("Monitoring", "ConnectionCard/IP/MyIPViewButton", SettingLevel.Hidden),          // 공인 IP를 넣어 같은 네트워크에선 틀린 주소(결정 3)
            AdvRow("Monitoring", "ConnectionCard/ServerPort", NoticePort, "server.port"),
            Row("Monitoring", "ConnectionCard/AccessToken", SettingLevel.Basic, "server.accessToken"),
            Row("Monitoring", "ConnectionCard/AccessTokenHint", SettingLevel.Basic),
            Row("Monitoring", "ConnectionCard/ServerApply", SettingLevel.Basic),                // 저장 방식 단계(C5)에서 Hidden — 그때까지는 서버 칸을 저장하는 유일한 길
            Row("Monitoring", "StatusCard/Status", SettingLevel.Basic),
            Row("Monitoring", "GpuCard", SettingLevel.Advanced),
            Row("Monitoring", "RebootCard", SettingLevel.Advanced),
            Row("Monitoring", "RebootConfirmCard", SettingLevel.Advanced),                     // 런타임 확인 카드(WireServerRebootButton)

            // ── 기타(Etc) ──
            Row("Etc", "LanguageCard/UiLanguage", SettingLevel.Basic, "misc.uiLanguage"),
            Row("Etc", "WindowScaleCard/WindowScale", SettingLevel.Basic, "misc.windowScalePercent"),
            Row("Etc", "StartupCard/IsLaunchOnStartup", SettingLevel.Basic, "misc.launchOnStartup"),
            Row("Etc", "StartupCard/IsRestoreLastState", SettingLevel.Basic, "misc.restoreLastState"),
            Row("Etc", "StartupCard/IsDailyGreeting", SettingLevel.Basic, "misc.dailyGreeting"),
            AdvRow("Etc", "RealTalkCard/RealtimePixel", NoticeRealTalk, "desktop.realTalkPixel"),
            AdvRow("Etc", "RealTalkCard/minSendInterval", NoticeRealTalk, "desktop.minSendInterval"),
            AdvRow("Etc", "RealTalkCard/CaptureMonitor", NoticeRealTalk, "desktop.captureMonitor"),
            Row("Etc", "RealTalkCard/SpeakLevel", SettingLevel.Basic, "desktop.speakLevel"),
            AdvRow("Etc", "RealTalkCard/IsRealTalkLookup", NoticeRealTalk, "desktop.realTalkLookup"),
            AdvRow("Etc", "RealTalkCard/IsCaptureVisible", NoticeRealTalk, "desktop.captureVisible"),
            Row("Etc", "NotificationFilterCard/AlertNotification", SettingLevel.Basic, "misc.alertNotification"),
            AdvRow("Etc", "NotificationFilterCard/NotiAllowRow", NoticeNotificationFilter, "notificationFilter.allowApps"),
            AdvRow("Etc", "NotificationFilterCard/NotiBlockRow", NoticeNotificationFilter, "notificationFilter.blockApps"),
            AdvRow("Etc", "NotificationFilterCard/NotiIntervalRow", NoticeNotificationFilter, "notificationFilter.minIntervalSec"),
            AdvRow("Etc", "NotificationFilterCard/NotiCollectToggle", NoticeNotificationFilter, "notificationFilter.collectWhenBusy"),
            Row("Etc", "NotificationFilterCard/NotiHint", SettingLevel.Advanced),
            Row("Etc", "DoNotDisturbCard/DndScheduleToggle", SettingLevel.Basic, "doNotDisturb.scheduleOn"),
            Row("Etc", "DoNotDisturbCard/DndTimeRow", SettingLevel.Basic, "doNotDisturb.startMinute", "doNotDisturb.endMinute"),
            Row("Etc", "DoNotDisturbCard/DndAppsRow", SettingLevel.Basic, "doNotDisturb.apps"),
            Row("Etc", "DoNotDisturbCard/DndHint", SettingLevel.Basic),
            AdvRow("Etc", "EmotionAnalysisCard/Emotion", NoticeEmotion, "misc.emotion"),
            Row("Etc", "HotkeyCard", SettingLevel.Basic, "hotkeys.screenCapture", "hotkeys.regionCapture", "hotkeys.micToggle",   // 단축키(결정 3 — 기본),
                "hotkeys.stopSpeaking", "hotkeys.openInput"),                                                                     // 줄은 코드(HotkeyRowsController)

            // ── 잠금·비밀번호·업데이트·초기화 ──
            Row("Lock", "Card/LockOnRow", SettingLevel.Basic),
            Row("Lock", "Card/BootingLockSwitch", SettingLevel.Basic, "locking.bootingLocked"),
            Row("Lock", "ConfirmCard", SettingLevel.Basic),
            Row("Password", "Card/NowPasswordPanel", SettingLevel.Basic),
            Row("Password", "Card/NewPasswordPanel", SettingLevel.Basic),
            Row("Password", "Card/RePasswordPanel", SettingLevel.Basic),
            Row("Password", "Card/PasswordAnnounce", SettingLevel.Basic),
            Row("Password", "Card/PasswordApplyRow", SettingLevel.Basic),
            Row("Update", "Card/CurrentVersionRow", SettingLevel.Basic),
            Row("Update", "Card/LatestVersionRow", SettingLevel.Basic),
            Row("Update", "Card/CheckRow", SettingLevel.Basic),
            Row("Update", "Card/ReleaseNotesRow", SettingLevel.Basic),
            Row("Update", "Card/IsUpdateCheckOnStartup", SettingLevel.Basic, "update.checkOnStartup"),
            Row("Update", "Card/UpdateNowRow", SettingLevel.Basic),
            Row("Reset", "Card/ResetRow", SettingLevel.Basic),
            Row("Reset", "ConfirmCard", SettingLevel.Basic),

            // ── 설정 창에 줄이 없는 칸(스펙 §4-2) — 상태 기록·창 밖 토글·서버가 주는 값 ──
            NoRow("internal.version", "version"),
            NoRow("internal.graphics", "graphics.custom.qualityLevel", "graphics.frameLimitMigrated"),
            NoRow("internal.voice", "voice.callName"),
            NoRow("internal.sound", "sound.outputDeviceName", "sound.routeAdopted"),
            NoRow("internal.locking", "locking.lockingOn", "locking.pwHash", "locking.pwSalt"),
            NoRow("internal.windows", "windows"),
            NoRow("internal.misc", "misc.statusDockLeft", "misc.logConversationOnly", "misc.lastMicOn", "misc.lastRealTalkOn",
                "misc.firstRunHintShown", "misc.quietMode", "misc.lastGreetingDate", "misc.showAdvanced"),
            NoRow("internal.characters", "characters.states[].id", "characters.states[].hasPosition", "characters.states[].posX",
                "characters.states[].posY", "characters.states[].posZ"),
            NoRow("internal.update", "update.skippedVersion", "update.feedUrlOverride", "update.pendingTag"),
            NoRow("internal.doNotDisturb", "doNotDisturb.snoozeUntilUtcTicks", "doNotDisturb.snoozeMinutes"),
        };

        static Dictionary<string, SettingLevelEntry> s_byId;      // Id → 줄(처음 찾을 때 만든다)
        static Dictionary<string, SettingLevelEntry> s_byPath;    // 설정 경로 → 줄
        static List<string> s_rowPages;                          // 줄 단위로 나누는 페이지(표 순서)

        /// <summary>표 전체(표 순서).</summary>
        public static IReadOnlyList<SettingLevelEntry> All => Table;

        /// <summary>Id의 줄. 없으면 null.</summary>
        public static SettingLevelEntry Find(string id)
        {
            if (s_byId == null)
            {
                var map = new Dictionary<string, SettingLevelEntry>(StringComparer.Ordinal);
                foreach (var e in Table) map[e.Id] = e;
                s_byId = map;
            }
            return id != null && s_byId.TryGetValue(id, out var found) ? found : null;
        }

        /// <summary>설정 경로가 든 줄의 단계. 표에 없는 경로면 null.</summary>
        public static SettingLevel? LevelOfPath(string path)
        {
            if (s_byPath == null)
            {
                var map = new Dictionary<string, SettingLevelEntry>(StringComparer.Ordinal);
                foreach (var e in Table)
                    foreach (var p in e.Paths) map[p] = e;
                s_byPath = map;
            }
            return path != null && s_byPath.TryGetValue(path, out var found) ? found.Level : (SettingLevel?)null;
        }

        /// <summary>줄 단위로 나누는 페이지(씬 줄이나 코드 줄이 있는 페이지, 표 순서).</summary>
        public static IReadOnlyList<string> RowPages
        {
            get
            {
                if (s_rowPages == null)
                {
                    var list = new List<string>();
                    foreach (var e in Table)
                        if (e.Page.Length > 0 && !list.Contains(e.Page)) list.Add(e.Page);
                    s_rowPages = list;
                }
                return s_rowPages;
            }
        }

        /// <summary>그 페이지의 씬 줄(표 순서).</summary>
        public static IEnumerable<SettingLevelEntry> SceneEntries(string page)
        {
            foreach (var e in Table)
                if (e.IsScene && e.Page == page) yield return e;
        }

        /// <summary>페이지 통째 단계가 있으면 true(개발자 도구·도움말·정보) — 그 페이지는 줄 단위로 나누지 않는다.</summary>
        public static bool TryGetPageLevel(string page, out SettingLevel level)
            => PageLevels.TryGetValue(page ?? "", out level);

        /// <summary>그 단계의 줄이 지금 보기에서 보이는가 — Basic은 늘, Advanced는 고급을 켰을 때만, Hidden·Internal은 늘 숨김.</summary>
        public static bool IsShown(SettingLevel level, bool advanced)
            => level == SettingLevel.Basic || (level == SettingLevel.Advanced && advanced);

        // ── 표 도우미 ──
        /// <summary>씬 줄(알림 이름 없음) — Id는 "페이지/대상".</summary>
        static SettingLevelEntry Row(string page, string target, SettingLevel level, params string[] paths)
            => new SettingLevelEntry(page + "/" + target, level, page, target, paths, null);

        /// <summary>설정 경로가 있는 고급 씬 줄 — 숨긴 값 알림 이름을 함께 단다.</summary>
        static SettingLevelEntry AdvRow(string page, string target, string notice, params string[] paths)
            => new SettingLevelEntry(page + "/" + target, SettingLevel.Advanced, page, target, paths, notice);

        /// <summary>코드 줄(알림 이름 없음).</summary>
        static SettingLevelEntry CodeRow(string id, string page, SettingLevel level, params string[] paths)
            => new SettingLevelEntry(id, level, page, "", paths, null);

        /// <summary>설정 경로가 있는 고급 코드 줄.</summary>
        static SettingLevelEntry AdvCodeRow(string id, string page, string notice, params string[] paths)
            => new SettingLevelEntry(id, SettingLevel.Advanced, page, "", paths, notice);

        /// <summary>설정 창에 줄이 없는 칸(Internal).</summary>
        static SettingLevelEntry NoRow(string id, params string[] paths)
            => new SettingLevelEntry(id, SettingLevel.Internal, "", "", paths, null);
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs.meta`

```text
fileFormatVersion: 2
guid: b68ac289d55940918d347b069b2d337f
```

- [ ] **Step 4: 테스트가 통과하는지 확인**

```powershell
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingLevelsTests", "-testResults", "$Proj\Logs\c1_t2.xml", "-logFile", "$Proj\Logs\c1_t2.log")
Read-TestRun "$Proj\Logs\c1_t2.xml"
```

Expected: `total=15 passed=15 failed=0`. 실패하면 메시지가 빠진 칸·오타 경로·겹친 Id를 이름으로 보인다 — 표를 고친다(테스트를 고치지 않는다).

- [ ] **Step 5: 번역 표에 알림 이름 영어 넣기**

알림 이름 13개 가운데 3개(도구 허용·한도·파일 색인)는 자비스 탭 머리라 이미 표에 있다. 나머지 10개를 넣는다.

Run(저장소 루트, `PYTHONIOENCODING=utf-8`): `$PY scripts/i18n/i18n_scan.py missing client`
Expected: 아래 채움 파일의 `ko` 10개가 `"en": ""`로 나온다(그 밖의 줄이 있으면 멈추고 보고 — 이 Task와 상관없는 누락이다).

채움 `fill_c1_t2.json`

```json
[
  {"ko": "대기 모션 간격", "ctx": "", "en": "Idle motion interval"},
  {"ko": "최대 프레임", "ctx": "", "en": "Max frame rate"},
  {"ko": "화면 품질 세부", "ctx": "", "en": "Display quality details"},
  {"ko": "한 번 더 묻기 세부", "ctx": "", "en": "Ask-again details"},
  {"ko": "실행 기록 남기기", "ctx": "", "en": "Keep the run log"},
  {"ko": "캐릭터 말투(LoRA)", "ctx": "", "en": "Character style (LoRA)"},
  {"ko": "포트 번호", "ctx": "", "en": "Port"},
  {"ko": "리얼톡 세부", "ctx": "", "en": "RealTalk details"},
  {"ko": "알림 거르기", "ctx": "", "en": "Notification filters"},
  {"ko": "감정 상태 함께 보내기", "ctx": "", "en": "Send emotional state"}
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c1_t2.json` → Expected: `client: 10개 채움`
Run: `$PY scripts/i18n/i18n_scan.py missing client` → Expected: `[]`
Run: `$PY -m pytest scripts/i18n -q -p no:cacheprovider` → Expected: `44 passed`

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs.meta OpenMascotAI_Client/Assets/Resources/Localization/en.json
git commit -m "feat(client): 설정 화면 단계 표 Settings/SettingLevels — 줄마다 Id·단계(기본·고급·숨김·내부)·페이지·씬 대상(카드/행/버튼)·설정 경로·숨긴 값 알림 이름, 코드 줄 Id 12개·페이지 통째 단계(개발자 도구 = 고급 전용)·보기 판정, EditMode 분류 누락 검사(AppSettings 공개 칸 리플렉션 대조·Id 중복·알림 이름 13개·대상 꼴·결정 3), 알림 이름 영어 — 스펙 2026-10-16 character-app-ui §4-2·§10-2

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 3: 탭 이름·옛 이름 별칭 표 `Settings/SettingsTabNames` — `-settingstab` 이름, 자비스 `open_tab`

스펙 §2-4: 자비스 `mascot open_tab`(지금 `TryParseTab` — `TabsEnum` 이름을 그대로 읽는다)과 무인 촬영 인자 `-settingstab`(지금 숫자만)이 같은 순수 표를 쓴다. 탭을 합치는 단계(C2)가 `TabsEnum`에서 `Sound`·`Password`·`Reset`을 빼면 옛 이름이 별칭으로 `Voice`·`Lock`·`Etc`를 연다 — **별칭은 그 이름이 지금 탭 목록에 없을 때만 쓴다**. 그래서 이 단계(14탭)에서는 `Sound`가 그대로 사운드 탭을 열고 동작이 바뀌지 않는다. `-settingstab`은 숫자(지금 값)와 이름을 함께 받아 탭 번호가 바뀌어도 촬영 스크립트가 깨지지 않게 한다("6b"·"Etcb" — 끝의 b·m은 맨 아래·가운데 스크롤). `TabsEnum`은 GUI(Assembly-CSharp)라 순수 표는 이름 목록을 받는다(`Enum.GetNames` — 값 순서이고 `GetValues`와 자리가 같다). 숨은 개발자 도구 탭 규칙(고급이 꺼져 있으면 열지 않음)과 `Reset`→초기화 카드 스크롤은 C2.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs` (+ `.meta`)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsTabNamesTests.cs` (+ `.meta`)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` (머리 주석·using·탭 이름 표·`WalkSettingsTabs`)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs` (`TryParseTab`)

- [ ] **Step 1: 실패하는 테스트 작성**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsTabNamesTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/SettingsTabNamesTests.cs
// 설정 창 탭 이름 규칙(SettingsTabNames, 스펙 2026-10-16 character-app-ui §2-4) — 지금 이름·옛 이름 별칭·숫자·-settingstab의 b/m 지시.
// 탭 목록은 지금(14탭)과 합친 뒤(11탭)의 TabsEnum 이름을 그대로 적어 두 시점의 동작을 함께 고정한다.
// EN: Settings tab-name resolver — current names, old-name aliases (only once the old tab is gone), numbers, and b/m scroll hints.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;

namespace OpenMascotAI.Settings.Tests
{
    public class SettingsTabNamesTests
    {
        // 지금 TabsEnum(값 = 메뉴 자리) — GUI/UISettingEnums.cs
        static readonly string[] Now =
            { "Live2D", "Graphic", "Jarvis", "Voice", "Sound", "Server", "Etc", "Lock", "Password", "Update", "Reset", "Debug", "Guide", "About" };
        // 탭을 합친 뒤(스펙 §2-1 — Sound·Password·Reset이 빠지고 값을 다시 매긴다)
        static readonly string[] Merged =
            { "Live2D", "Graphic", "Jarvis", "Voice", "Server", "Etc", "Lock", "Update", "Guide", "About", "Debug" };

        [TestCase("Jarvis", 2)]
        [TestCase("jarvis", 2)]
        [TestCase("  Etc ", 6)]
        [TestCase("Sound", 4)]       // 지금은 사운드 탭이 따로 있다 — 별칭을 쓰지 않는다
        [TestCase("Password", 8)]
        [TestCase("Reset", 10)]
        [TestCase("13", 13)]
        [TestCase("0", 0)]
        public void Now_NamesAndNumbersOpenTheirOwnTab(string entry, int expected)
        {
            Assert.That(SettingsTabNames.TryResolve(entry, Now, out var index), Is.True, entry);
            Assert.That(index, Is.EqualTo(expected), entry);
        }

        [TestCase("Sound", 3)]       // → Voice(소리·마이크)
        [TestCase("password", 6)]    // → Lock
        [TestCase("RESET", 5)]       // → Etc(일반 탭 맨 아래 '설정 초기화')
        [TestCase("Debug", 10)]
        [TestCase("4", 4)]
        public void Merged_OldNamesFollowTheAliases(string entry, int expected)
        {
            Assert.That(SettingsTabNames.TryResolve(entry, Merged, out var index), Is.True, entry);
            Assert.That(index, Is.EqualTo(expected), entry);
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase("Nope")]
        [TestCase("14")]
        [TestCase("-1")]
        [TestCase("+3")]
        [TestCase("Live2D, Graphic")]
        public void Unknown_IsRejected(string entry)
        {
            Assert.That(SettingsTabNames.TryResolve(entry, Now, out var index), Is.False, entry ?? "(null)");
            Assert.That(index, Is.EqualTo(-1));
        }

        [Test]
        public void NullTabList_IsRejected()
        {
            Assert.That(SettingsTabNames.TryResolve("Jarvis", null, out _), Is.False);
        }

        [TestCase("6", 6, SettingsTabScroll.None)]
        [TestCase("6b", 6, SettingsTabScroll.Bottom)]
        [TestCase("6M", 6, SettingsTabScroll.Middle)]
        [TestCase("Etcb", 6, SettingsTabScroll.Bottom)]
        [TestCase("Jarvism", 2, SettingsTabScroll.Middle)]
        [TestCase("Debug", 11, SettingsTabScroll.None)]
        [TestCase(" Soundb ", 4, SettingsTabScroll.Bottom)]
        public void WalkEntry_ReadsTabAndScrollHint(string raw, int expected, SettingsTabScroll scroll)
        {
            Assert.That(SettingsTabNames.TryParseWalkEntry(raw, Now, out var index, out var got), Is.True, raw);
            Assert.That(index, Is.EqualTo(expected), raw);
            Assert.That(got, Is.EqualTo(scroll), raw);
        }

        [TestCase("b")]
        [TestCase("Nopeb")]
        [TestCase("6x")]
        [TestCase("")]
        public void WalkEntry_RejectsUnknown(string raw)
        {
            Assert.That(SettingsTabNames.TryParseWalkEntry(raw, Now, out _, out var scroll), Is.False, raw);
            Assert.That(scroll, Is.EqualTo(SettingsTabScroll.None));
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsTabNamesTests.cs.meta`

```text
fileFormatVersion: 2
guid: e27c613355654b31ace2cc6a512a4e66
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c1unity\c1unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsTabNamesTests", "-testResults", "$Proj\Logs\c1_t3_red.xml", "-logFile", "$Proj\Logs\c1_t3_red.log")
Show-CompileErrors "$Proj\Logs\c1_t3_red.log"
```

Expected: 컴파일 실패 — `error CS0103: The name 'SettingsTabNames' does not exist`·`'SettingsTabScroll' could not be found`, 결과 XML 없음.

- [ ] **Step 3: 순수 표 작성**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Settings/SettingsTabNames.cs
// 설정 창 탭을 이름으로 찾는 순수 규칙(스펙 2026-10-16 character-app-ui §2-4) — 자비스 'mascot open_tab'과 무인 촬영 인자 -settingstab이 함께 쓴다.
// 탭 이름은 GUI/UISettingEnums.TabsEnum의 이름(값 = 메뉴 자리)이고, 부르는 쪽(Assembly-CSharp)이 Enum.GetNames로 넘긴다 — 이 어셈블리는 GUI를 모른다.
// 옛 이름 별칭(Sound→Voice, Password→Lock, Reset→Etc)은 그 이름이 지금 탭 목록에 없을 때만 쓴다 — 탭을 합치는 단계(C2)가 TabsEnum에서
// Sound·Password·Reset을 빼면 그때부터 별칭이 동작하고, 그 전에는 같은 이름의 탭이 그대로 열린다. 숫자는 지금 값(메뉴 자리)이다.
// EN: Pure resolver for settings tab names shared by Jarvis open_tab and the -settingstab debug flag. Old-name aliases apply only
//     when the name is not a current tab (they become active once the tab merge removes Sound/Password/Reset from TabsEnum).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpenMascotAI.Settings
{
    /// <summary>-settingstab 항목의 스크롤 지시 — 그대로·맨 아래·가운데.</summary>
    public enum SettingsTabScroll { None, Bottom, Middle }

    /// <summary>설정 창 탭 이름·옛 이름 별칭·숫자를 탭 자리로 바꾸는 순수 규칙(EditMode SettingsTabNamesTests).</summary>
    public static class SettingsTabNames
    {
        /// <summary>옛 탭 이름 → 합친 뒤의 탭 이름(스펙 §2-2·§2-4). 지금 탭 목록에 옛 이름이 있으면 쓰지 않는다.</summary>
        public static readonly IReadOnlyDictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Sound"] = "Voice",
            ["Password"] = "Lock",
            ["Reset"] = "Etc",
        };

        /// <summary>
        /// 항목(탭 이름·옛 이름·숫자, 앞뒤 공백 무시, 대소문자 무시) → 탭 자리. tabNames는 자리 순서의 지금 탭 이름(TabsEnum 이름).
        /// 지금 이름이 먼저, 그다음 별칭(지금 목록에 없는 옛 이름만), 그다음 0 이상 탭 수 미만의 숫자. 못 읽으면 false(index -1).
        /// </summary>
        public static bool TryResolve(string entry, IReadOnlyList<string> tabNames, out int index)
        {
            index = -1;
            var v = (entry ?? "").Trim();
            if (v.Length == 0 || tabNames == null) return false;
            int found = IndexOfName(tabNames, v);
            if (found < 0 && Aliases.TryGetValue(v, out var target)) found = IndexOfName(tabNames, target);
            if (found < 0 && int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 0 && n < tabNames.Count) found = n;
            index = found;
            return found >= 0;
        }

        /// <summary>
        /// -settingstab 항목 하나 — 탭(TryResolve) 뒤에 b(맨 아래로)·m(가운데로)를 붙일 수 있다("6b"·"Etcb"). 항목 그대로 탭으로 읽히면
        /// 끝 글자를 지시로 보지 않는다(이름이 b·m으로 끝나는 탭이 생겨도 깨지지 않게). 못 읽으면 false.
        /// </summary>
        public static bool TryParseWalkEntry(string raw, IReadOnlyList<string> tabNames, out int index, out SettingsTabScroll scroll)
        {
            scroll = SettingsTabScroll.None;
            var v = (raw ?? "").Trim();
            if (TryResolve(v, tabNames, out index)) return true;
            if (v.Length < 2) return false;
            char last = char.ToLowerInvariant(v[v.Length - 1]);
            var want = last == 'b' ? SettingsTabScroll.Bottom : last == 'm' ? SettingsTabScroll.Middle : SettingsTabScroll.None;
            if (want == SettingsTabScroll.None || !TryResolve(v.Substring(0, v.Length - 1), tabNames, out index)) return false;
            scroll = want;
            return true;
        }

        /// <summary>대소문자를 무시하고 같은 이름의 자리. 없으면 -1.</summary>
        static int IndexOfName(IReadOnlyList<string> names, string name)
        {
            for (int i = 0; i < names.Count; i++)
                if (string.Equals(names[i], name, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs.meta`

```text
fileFormatVersion: 2
guid: e3f26b6eea1b445b84490716961c067d
```

- [ ] **Step 4: `-settingstab`이 이름을 받게**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — 머리 주석:

바꾸기 전:
```csharp
// 간격으로 차례로 보여 준다. 항목 = UISettingEnums.TabsEnum 값, 뒤에 b를 붙이면 그 탭을 맨 아래로, m이면 가운데로 스크롤("6b"·"6m"). 항목마다 로그 한 줄
```
바꾼 뒤:
```csharp
// 간격으로 차례로 보여 준다. 항목 = UISettingEnums.TabsEnum 값이나 이름(옛 이름 별칭 포함 — Settings/SettingsTabNames, 스펙 2026-10-16 character-app-ui §2-4),
// 뒤에 b를 붙이면 그 탭을 맨 아래로, m이면 가운데로 스크롤("6b"·"6m"·"Etcb"). 항목마다 로그 한 줄
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — using:

바꾸기 전:
```csharp
using OpenMascotAI.GUI.SettingsUi;
using UnityEngine;
```
바꾼 뒤:
```csharp
using OpenMascotAI.GUI.SettingsUi;
using OpenMascotAI.Settings;
using UnityEngine;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — 탭 이름 표(값 순서):

바꾸기 전:
```csharp
        /// <summary>명령행에 -settingstab이 있으면 지연 뒤 설정 창을 열어 항목을 차례로 보여 준다. 없으면 아무것도 하지 않는다.</summary>
        static void InstallDebugSettingsTab(GameManager gm, InstallContext ctx)
```
바꾼 뒤:
```csharp
        /// <summary>설정 창 탭 이름(TabsEnum, 값 순서 — GetValues와 자리가 같다) — -settingstab 항목을 이름·옛 이름으로도 읽는다(SettingsTabNames).</summary>
        static readonly string[] TabNames = Enum.GetNames(typeof(UISettingEnums.TabsEnum));
        /// <summary>TabNames와 같은 자리의 탭 값.</summary>
        static readonly UISettingEnums.TabsEnum[] TabValues = (UISettingEnums.TabsEnum[])Enum.GetValues(typeof(UISettingEnums.TabsEnum));

        /// <summary>명령행에 -settingstab이 있으면 지연 뒤 설정 창을 열어 항목을 차례로 보여 준다. 없으면 아무것도 하지 않는다.</summary>
        static void InstallDebugSettingsTab(GameManager gm, InstallContext ctx)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — 항목 읽기:

바꾸기 전:
```csharp
        /// <summary>delay초 뒤 설정 창을 열고 항목(탭 번호, b 접미 = 맨 아래로·m = 가운데로 스크롤)을 step초 간격으로 보여 주며 창 사각형을 로그로 남긴다.</summary>
        static IEnumerator WalkSettingsTabs(SettingController settingCtrl, RectTransform settingRt, string[] entries, float delay, float step)
        {
            yield return new WaitForSecondsRealtime(delay);
            foreach (var raw in entries)
            {
                var entry = raw.Trim();
                bool bottom = entry.EndsWith("b", StringComparison.OrdinalIgnoreCase), middle = entry.EndsWith("m", StringComparison.OrdinalIgnoreCase);
                if (!int.TryParse(bottom || middle ? entry.Substring(0, entry.Length - 1) : entry, NumberStyles.Integer, CultureInfo.InvariantCulture, out var tab))
                { Debug.LogWarning("[DebugArgs] -settingstab 항목을 읽지 못함: " + raw); continue; }
                if (settingCtrl == null) yield break;
                settingCtrl.OpenAtTab(tab);
                yield return null; yield return null;   // 레이아웃·페이지 전환이 반영될 두 프레임
                if (bottom || middle)
                {
                    var scroll = ActivePageScroll(settingRt);
                    if (scroll != null) { Canvas.ForceUpdateCanvases(); scroll.verticalNormalizedPosition = bottom ? 0f : 0.5f; }
                    yield return null; yield return null;
                }
```
바꾼 뒤:
```csharp
        /// <summary>delay초 뒤 설정 창을 열고 항목(탭 번호·이름, b 접미 = 맨 아래로·m = 가운데로 스크롤)을 step초 간격으로 보여 주며 창 사각형을 로그로 남긴다.</summary>
        static IEnumerator WalkSettingsTabs(SettingController settingCtrl, RectTransform settingRt, string[] entries, float delay, float step)
        {
            yield return new WaitForSecondsRealtime(delay);
            foreach (var raw in entries)
            {
                var entry = raw.Trim();
                // 탭 번호·TabsEnum 이름·옛 이름 별칭 + 끝의 b·m — 탭 번호가 바뀌어도 촬영 스크립트가 깨지지 않게 이름으로도 받는다(SettingsTabNames)
                if (!SettingsTabNames.TryParseWalkEntry(entry, TabNames, out var index, out var scrollTo))
                { Debug.LogWarning("[DebugArgs] -settingstab 항목을 읽지 못함: " + raw); continue; }
                if (settingCtrl == null) yield break;
                settingCtrl.OpenAtTab((int)TabValues[index]);
                yield return null; yield return null;   // 레이아웃·페이지 전환이 반영될 두 프레임
                if (scrollTo != SettingsTabScroll.None)
                {
                    var scroll = ActivePageScroll(settingRt);
                    if (scroll != null) { Canvas.ForceUpdateCanvases(); scroll.verticalNormalizedPosition = scrollTo == SettingsTabScroll.Bottom ? 0f : 0.5f; }
                    yield return null; yield return null;
                }
```

- [ ] **Step 5: 자비스 `open_tab`이 같은 표를 쓰게**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs`

바꾸기 전:
```csharp
        /// <summary>open_tab의 value를 설정 탭 enum으로(이름 대소문자 무시). 빈 값·미정의 값은 false.</summary>
        static bool TryParseTab(string value, out UISettingEnums.TabsEnum tab)
        {
            tab = default;
            var v = (value ?? "").Trim();
            if (v.Length == 0) return false;
            if (!Enum.TryParse(v, true, out tab)) return false;
            return Enum.IsDefined(typeof(UISettingEnums.TabsEnum), tab);   // 범위 밖 숫자 거부
        }
```
바꾼 뒤:
```csharp
        /// <summary>
        /// open_tab의 value를 설정 탭 enum으로 — 이름(대소문자 무시)·숫자, 탭을 합친 뒤에는 옛 이름 별칭(Sound→Voice·Password→Lock·Reset→Etc)까지.
        /// -settingstab과 같은 표(Settings/SettingsTabNames, 스펙 2026-10-16 character-app-ui §2-4). 빈 값·모르는 값·범위 밖 숫자는 false.
        /// 숨은 개발자 도구 탭은 열지 않는다는 규칙은 탭을 합치는 단계(C2)에서 더한다.
        /// </summary>
        static bool TryParseTab(string value, out UISettingEnums.TabsEnum tab)
        {
            tab = default;
            if (!SettingsTabNames.TryResolve(value, Enum.GetNames(typeof(UISettingEnums.TabsEnum)), out var index)) return false;
            tab = ((UISettingEnums.TabsEnum[])Enum.GetValues(typeof(UISettingEnums.TabsEnum)))[index];   // GetNames와 같은 값 순서
            return true;
        }
```

- [ ] **Step 6: 테스트가 통과하는지 확인(컴파일 포함)**

```powershell
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsTabNamesTests", "-testResults", "$Proj\Logs\c1_t3.xml", "-logFile", "$Proj\Logs\c1_t3.log")
Read-TestRun "$Proj\Logs\c1_t3.xml"
Show-CompileErrors "$Proj\Logs\c1_t3.log"
```

Expected: `total=32 passed=32 failed=0`, `error CS` 없음(Assembly-CSharp의 DebugArgs·JarvisHost도 컴파일된다).

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsTabNamesTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsTabNamesTests.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs
git commit -m "feat(client): 설정 탭 이름 표 Settings/SettingsTabNames(이름·숫자·옛 이름 별칭 Sound→Voice·Password→Lock·Reset→Etc — 옛 탭이 없어진 뒤에만) — 무인 촬영 -settingstab이 이름도 받고(끝의 b·m 스크롤 그대로) 자비스 open_tab이 같은 표를 쓴다 — 스펙 2026-10-16 character-app-ui §2-4

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 4: 표지 `SettingLevelTag`·거르기 `SettingsViewFilter`·`-uiview` — 씬 대상 대조, 상황 줄 `SetContext`

스펙 §4-3·§4-5: 런타임이 설치 때 한 번 단계 표의 씬 대상을 `ContentArea/<페이지>/Viewport/Content` 아래에서 찾아 표지를 단다(씬은 그대로). 카드 단계는 안의 행에서 저절로 나오고(모두 고급이면 고급 카드 — 카드 통째 줄이면 그 단계), 카드보다 덜 보이는 행·버튼에만 따로 표지를 단다. 보임 = 단계로 보임 && 상황으로 보임 — 단계로 숨길 때 그 순간의 활성 여부를 기억했다 돌려주고, 단계가 숨기지 않은 동안에는 `SetActive`를 건드리지 않는다. 단계로 숨을 수 있는 줄을 코드가 켜고 끄는 곳은 `SetContext`로 바꾼다 — 스펙 §4-5의 줄: 대기 모션 간격 4줄(고급 — 필수), 다이나믹 해상도(숨김 — MSAA면 `GraphicsPanelController`가 되살린다, 필수), 글자 크기·3D 보기 3줄·자비스 다른 기기 경고(기본 — 지금은 아무것도 바뀌지 않지만 단계가 바뀌어도 맞게). 말 시작·끝 감지 파일 카드의 두 화면(`VadDownloadScreen`·`VadDownloadStatus` — 행 안의 오브젝트, 지금 기본)은 그 카드를 다시 짜는 C4b에서 바꾼다.

이 단계는 **명령행 `-uiview simple|advanced`가 있을 때만 거른다**(그 실행에서만, 저장하지 않는다 — 관리 패널 `?view=`와 같은 몫, 스펙 §4-1). 인자가 없으면 표지만 달고 아무것도 숨기지 않아 사용자 화면은 그대로다. 저장값(`misc.showAdvanced`)과 메뉴 아래 스위치로 거르는 것은 C2. 기동 자가 점검(`SettingsLayoutCheck`)에 "표에 있는데 씬에 없는 대상" 경고 한 줄을 덧붙이고(씬 드리프트·표의 오타를 실빌드 로그에서 잡는다), 런타임이 카드 안에 끼울 줄(C2의 "고급" 소제목·숨긴 값 알림)의 예약 앞붙이 `ViewRow_`를 행 순서 비교에서 건너뛴다. 개발 빌드(에디터 포함)는 표지 없는 설정 줄을 경고 한 줄로 남긴다.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` (+ `.meta`)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs` (+ `.meta`)
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingLevelTag.cs` (+ `.meta`)
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs` (+ `.meta`)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsLayoutCheck.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs` (`UpdateIdleWidgets`·말풍선 미리보기)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GraphicsPanelController.cs` (`UpdateDependentUi`)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` (3D 행)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` (다른 기기 경고)

- [ ] **Step 1: 실패하는 테스트 작성**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/UiDebugArgsTests.cs
// 검사·촬영용 인자 읽기(UiDebugArgs, 스펙 2026-10-16 character-app-ui §4-1·§10-1 나) — -uiview·-uilang·-uitextdump.
// EN: Readers for the -uiview, -uilang and -uitextdump debug flags.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;

namespace OpenMascotAI.Settings.Tests
{
    public class UiDebugArgsTests
    {
        static string[] Args(params string[] a) => a;

        [Test]
        public void View_SimpleAdvancedOrNothing()
        {
            Assert.That(UiDebugArgs.View(Args("OpenMascotAI.exe", "-uiview", "simple")), Is.False);
            Assert.That(UiDebugArgs.View(Args("x", "-UIVIEW", "Advanced")), Is.True);
            Assert.That(UiDebugArgs.View(Args("x", "-uiview", "expert")), Is.Null);
            Assert.That(UiDebugArgs.View(Args("x", "-uiview")), Is.Null, "값 없음");
            Assert.That(UiDebugArgs.View(Args("x", "-uiview", "-uilang", "en")), Is.Null, "다음 인자는 값이 아니다");
            Assert.That(UiDebugArgs.View(Args("x")), Is.Null);
            Assert.That(UiDebugArgs.View(null), Is.Null);
        }

        [Test]
        public void Language_KoEnOrNothing()
        {
            Assert.That(UiDebugArgs.Language(Args("x", "-uilang", "en")), Is.EqualTo("en"));
            Assert.That(UiDebugArgs.Language(Args("x", "-uilang", "KO")), Is.EqualTo("ko"));
            Assert.That(UiDebugArgs.Language(Args("x", "-uilang", "ja")), Is.Null);
            Assert.That(UiDebugArgs.Language(Args("x", "-uiview", "simple")), Is.Null);
        }

        [Test]
        public void TextDumpPath_TakesTheNextArgument()
        {
            Assert.That(UiDebugArgs.TextDumpPath(Args("x", "-uitextdump", @"C:\tmp\dump ko.json")), Is.EqualTo(@"C:\tmp\dump ko.json"));
            Assert.That(UiDebugArgs.TextDumpPath(Args("x", "-uitextdump", "  ")), Is.Null);
            Assert.That(UiDebugArgs.TextDumpPath(Args("x", "-uitextdump", "-logFile", "a.log")), Is.Null);
            Assert.That(UiDebugArgs.TextDumpPath(Args("x", "-uitextdump")), Is.Null);
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs.meta`

```text
fileFormatVersion: 2
guid: 03b9d3a6b1b048b7b7828b18b4aa88e4
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c1unity\c1unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.UiDebugArgsTests", "-testResults", "$Proj\Logs\c1_t4_red.xml", "-logFile", "$Proj\Logs\c1_t4_red.log")
Show-CompileErrors "$Proj\Logs\c1_t4_red.log"
```

Expected: 컴파일 실패 — `error CS0103: The name 'UiDebugArgs' does not exist in the current context`, 결과 XML 없음.

- [ ] **Step 3: 인자 읽기(순수)**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Settings/UiDebugArgs.cs
// 검사·촬영용 명령행 인자 읽기(순수, 스펙 2026-10-16 character-app-ui §4-1·§10-1 나) — -uiview simple|advanced(그 실행에서만 고급 보기를 정한다),
// -uilang ko|en(그 실행에서만 화면 언어), -uitextdump <파일>(보이는 글을 모아 쓸 곳). 셋 다 저장하지 않는다(관리 패널 주소창 ?view=·?lang=과 같은 역할).
// 읽는 곳: GUI/SettingsUi/SettingsViewFilter(-uiview)·GUI/Localize/LocBootstrap(-uilang)·GUI/Localize/UiTextDump(-uitextdump).
// EN: Pure readers for the test/screenshot flags -uiview, -uilang and -uitextdump (never persisted).
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Settings
{
    /// <summary>검사·촬영용 인자(-uiview·-uilang·-uitextdump) 읽기 — 값이 틀리거나 없으면 '지정 없음'.</summary>
    public static class UiDebugArgs
    {
        /// <summary>그 실행의 보기 — simple·advanced.</summary>
        public const string ViewFlag = "-uiview";
        /// <summary>그 실행의 화면 언어 — ko·en.</summary>
        public const string LangFlag = "-uilang";
        /// <summary>보이는 글을 모아 쓸 파일.</summary>
        public const string TextDumpFlag = "-uitextdump";

        /// <summary>-uiview 값 — simple이면 false(고급 끔), advanced면 true, 없거나 모르는 값이면 null(지정 없음). 대소문자 무시.</summary>
        public static bool? View(string[] args)
        {
            var v = ValueOf(args, ViewFlag);
            if (string.Equals(v, "simple", StringComparison.OrdinalIgnoreCase)) return false;
            if (string.Equals(v, "advanced", StringComparison.OrdinalIgnoreCase)) return true;
            return null;
        }

        /// <summary>-uilang 값 — "ko"·"en"(UiLanguageModel 값), 없거나 모르는 값이면 null. 대소문자 무시.</summary>
        public static string Language(string[] args)
        {
            var v = ValueOf(args, LangFlag);
            if (string.Equals(v, UiLanguageModel.Korean, StringComparison.OrdinalIgnoreCase)) return UiLanguageModel.Korean;
            if (string.Equals(v, UiLanguageModel.English, StringComparison.OrdinalIgnoreCase)) return UiLanguageModel.English;
            return null;
        }

        /// <summary>-uitextdump 파일 경로 — 없거나 비었으면 null.</summary>
        public static string TextDumpPath(string[] args)
        {
            var v = ValueOf(args, TextDumpFlag);
            return string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        }

        /// <summary>"-이름 값" 꼴의 값 — 이름 바로 뒤 인자가 없거나 다른 인자("-"로 시작)면 null. 이름은 대소문자 무시.</summary>
        static string ValueOf(string[] args, string flag)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (!string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) continue;
                var v = args[i + 1];
                return v != null && v.StartsWith("-", StringComparison.Ordinal) ? null : v;
            }
            return null;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs.meta`

```text
fileFormatVersion: 2
guid: 2d8ad8c0ce9d4f6485a7fc6d3e55801f
```

- [ ] **Step 4: 표지와 거르기**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingLevelTag.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/SettingLevelTag.cs
// 설정 줄 표지(스펙 2026-10-16 character-app-ui §4-3·§4-5) — SettingLevels의 단계를 단 카드·행·코드 행. 보임 = 단계로 보임 && 상황으로 보임.
// 단계로 숨길 때는 그 순간의 활성 여부를 '상황'으로 기억해 두었다가 단계가 풀리면 그대로 돌려준다 — 단계가 숨기지 않은 동안에는 SetActive를
// 건드리지 않는다(원래 코드의 켜고 끄기를 덮지 않게). 단계로 숨을 수 있는 줄을 코드가 켜고 끌 때는 SetActive 대신 SetContext를 부른다
// (예: 다이나믹 해상도 — MSAA면 GraphicsPanelController가 되살린다). 보이고 숨기는 것은 SetActive로만(투명 창 알파 0 프레임 금지 — 2026-08-22 교훈).
// 붙이는 곳: SettingsViewFilter(씬 줄 Install·코드 줄 TagCodeRow). 씬에 굽지 않는다 — 런타임 AddComponent.
// EN: Marker for a settings card/row with a SettingLevels level. Visible = level-visible && context-visible; while the level
//     hides it, the row's own on/off state is remembered and restored. Code that toggles a row the level may hide calls SetContext.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>설정 줄 표지 — 단계와 상황을 한곳에서 합친다(SetActive만 쓴다).</summary>
    public sealed class SettingLevelTag : MonoBehaviour
    {
        /// <summary>SettingLevels 줄 Id(씬 줄은 "페이지/대상", 카드에서 나온 단계는 "페이지/카드").</summary>
        public string Id { get; private set; }
        /// <summary>단계.</summary>
        public SettingLevel Level { get; private set; }

        bool _hiddenByLevel;          // 지금 비활성이 이 표지(단계) 때문인가
        bool _contextVisible = true;  // 단계로 숨긴 동안 상황이 원하는 보임 — 단계가 풀리면 이 값으로 돌린다

        /// <summary>go에 표지를 달거나(이미 있으면 그 표지) Id·단계를 바꾼다. go가 없으면 null.</summary>
        public static SettingLevelTag Attach(GameObject go, string id, SettingLevel level)
        {
            if (go == null) return null;
            var t = go.GetComponent<SettingLevelTag>();
            if (t == null) t = go.AddComponent<SettingLevelTag>();
            t.Id = id;
            t.Level = level;
            return t;
        }

        /// <summary>
        /// 보기를 적용한다 — levelVisible이 false면 지금 활성 여부를 상황으로 기억하고 끈다. true면 이 표지가 껐던 경우에만 기억한 상황으로 돌린다
        /// (표지가 끄지 않은 줄의 활성은 건드리지 않는다).
        /// </summary>
        public void ApplyView(bool levelVisible)
        {
            if (!levelVisible)
            {
                if (!_hiddenByLevel) { _contextVisible = gameObject.activeSelf; _hiddenByLevel = true; }
                if (gameObject.activeSelf) gameObject.SetActive(false);
                return;
            }
            if (!_hiddenByLevel) return;
            _hiddenByLevel = false;
            if (gameObject.activeSelf != _contextVisible) gameObject.SetActive(_contextVisible);
        }

        /// <summary>
        /// 상황으로 켜고 끈다 — 표지가 없거나 단계가 숨기지 않은 줄이면 바로 SetActive, 단계가 숨긴 줄이면 기억만 하고 단계가 풀릴 때 반영한다.
        /// 단계로 숨을 수 있는 줄을 켜고 끄는 코드는 SetActive 대신 이것을 부른다(스펙 §4-5).
        /// </summary>
        public static void SetContext(GameObject go, bool visible)
        {
            if (go == null) return;
            var t = go.GetComponent<SettingLevelTag>();
            if (t != null)
            {
                t._contextVisible = visible;
                if (t._hiddenByLevel) return;
            }
            if (go.activeSelf != visible) go.SetActive(visible);
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingLevelTag.cs.meta`

```text
fileFormatVersion: 2
guid: 93e905c234c6409b9ea0b4197941f35c
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/SettingsViewFilter.cs
// 설정 창 기본·고급 보기 거르기(스펙 2026-10-16 character-app-ui §4-3·§4-4) — 단계 표(Settings/SettingLevels)의 씬 대상을 ContentArea/<페이지>/
// Viewport/Content 아래에서 찾아 표지(SettingLevelTag)를 런타임에 달고(씬은 그대로), 코드로 만드는 줄은 만든 코드가 TagCodeRow로 Id를 넘긴다.
// 카드의 단계는 안의 줄들에서 저절로 나온다 — 카드 통째 줄("카드")이면 그 단계, 아니면 표에 적힌 행 단계 가운데 가장 잘 보이는 것(모두 고급이면
// 고급 카드). 카드와 단계가 같은 행에는 표지를 달지 않는다(그 행의 켜고 끄기는 원래 코드 몫 — 안티앨리어싱 모드별 세부·최대 프레임 줄).
// 이 단계(C1)는 명령행 -uiview simple|advanced가 있을 때만 거른다(그 실행에서만, 저장 안 함) — 없으면 표지만 달고 화면은 지금 그대로다.
// '고급 설정 보기' 스위치와 저장값(misc.showAdvanced)으로 거르는 것은 다음 단계(C2). 기동 자가 점검(SettingsLayoutCheck)이 MissingTargets를,
// 글 쏟기(-uitextdump, GUI/Localize/UiTextDump)가 UnclassifiedRows를 쓴다. 메인스레드 전용.
// EN: Settings view filter — tags scene targets from SettingLevels at runtime (scene untouched) and code rows via TagCodeRow; a
//     card's level comes from its rows. In this phase it only filters when -uiview is given; the switch arrives in the next phase.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>설정 창 기본·고급 보기 — 표지 달기·적용·대조(스펙 §4-3·§4-4).</summary>
    public static class SettingsViewFilter
    {
        const string HeaderName = "CardHeader";

        /// <summary>이번 실행의 보기 지정(-uiview) — simple이면 false, advanced면 true, 없으면 null. 저장하지 않는다.</summary>
        public static readonly bool? ViewOverride = UiDebugArgs.View(Environment.GetCommandLineArgs());

        /// <summary>거르는 중인가 — 이 단계는 -uiview가 있을 때만(없으면 지금 화면 그대로).</summary>
        public static bool Active => ViewOverride.HasValue;

        /// <summary>고급 항목을 보이는가(거르지 않을 때는 의미 없음).</summary>
        public static bool Advanced => ViewOverride ?? false;

        static Transform s_root;     // 설정 창 루트(SettingPanel) — Install이 정한다
        static bool s_installed;     // 이 씬에서 Install을 마쳤는가 — 뒤에 만든 코드 줄은 바로 적용한다

        /// <summary>
        /// 기동 때 한 번(UiRuntimeBootstrap.Install 끝) — 씬 줄에 표지를 달고, 거르는 중이면 보기를 적용한다. 개발 빌드는 표지 없는 줄을 경고 한 줄로.
        /// 코드 줄은 이보다 먼저(탭 컨트롤러 Bind) TagCodeRow로 표지가 달려 있다.
        /// </summary>
        public static void Install(Transform settingRt)
        {
            s_root = settingRt;
            s_installed = settingRt != null;
            if (settingRt == null) return;
            foreach (var page in SettingLevels.RowPages)
            {
                var content = ContentOf(settingRt, page);
                if (content != null) TagPage(page, content);
            }
            if (Active) Apply();
            if (Debug.isDebugBuild)
            {
                var loose = UnclassifiedRows(settingRt, null);
                if (loose.Count > 0)
                    Debug.LogWarning("[SettingsView] 단계 표지가 없는 설정 줄 " + loose.Count + "개 — Settings/SettingLevels에 더한다: " + string.Join(", ", loose));
            }
            Debug.Log("[SettingsView] 설치 — " + (Active ? (Advanced ? "-uiview advanced" : "-uiview simple") : "거르지 않음(-uiview 없음)"));
        }

        /// <summary>
        /// 코드로 만든 줄에 표지를 단다(만든 코드가 SettingLevels.Ids의 Id로 부른다). 표에 없는 Id면 표지를 달지 않고 개발 빌드에서 경고한다 —
        /// 표지 없는 줄로 남아 글 쏟기에서 실패로 센다. Install 뒤에 만든 줄이면 거르는 중일 때 바로 적용한다.
        /// </summary>
        public static void TagCodeRow(GameObject row, string id)
        {
            if (row == null) return;
            var entry = SettingLevels.Find(id);
            if (entry == null || !entry.IsCode)
            {
                if (Debug.isDebugBuild) Debug.LogWarning("[SettingsView] 단계 표에 없는 코드 줄 Id — " + id + " (" + row.name + ")");
                return;
            }
            var tag = SettingLevelTag.Attach(row, entry.Id, entry.Level);
            if (s_installed && Active) tag.ApplyView(SettingLevels.IsShown(entry.Level, Advanced));
        }

        /// <summary>지금 보기를 모든 표지에 적용한다(거르는 중일 때만 — 아니면 아무것도 하지 않는다).</summary>
        public static void Apply()
        {
            if (!Active || s_root == null) return;
            foreach (var tag in s_root.GetComponentsInChildren<SettingLevelTag>(true))
                tag.ApplyView(SettingLevels.IsShown(tag.Level, Advanced));
        }

        /// <summary>표에 있는데 씬에서 찾지 못한 씬 대상("페이지/대상") — 기동 자가 점검이 경고 한 줄로 남긴다(씬 드리프트).</summary>
        public static List<string> MissingTargets(Transform settingRt)
        {
            var missing = new List<string>();
            if (settingRt == null) { missing.Add("(설정 창 루트 없음)"); return missing; }   // loc-ignore — 로그용
            foreach (var page in SettingLevels.RowPages)
            {
                var content = ContentOf(settingRt, page);
                foreach (var e in SettingLevels.SceneEntries(page))
                    if (content == null || Resolve(content, e.TargetParts) == null) missing.Add(e.Id);
            }
            return missing;
        }

        /// <summary>
        /// 표지도 표의 행 줄도 없는 설정 줄("페이지/카드/행") — 카드 통째 줄이 없는 카드의 직계 자식 가운데 CardHeader·템플릿(*Template)·
        /// 런타임 예약 줄(SettingLevels.RuntimeRowPrefix)을 뺀 것. onlyPage가 있으면 그 페이지만. 페이지 통째 단계(개발자 도구·도움말·정보)는 보지 않는다.
        /// </summary>
        public static List<string> UnclassifiedRows(Transform settingRt, string onlyPage)
        {
            var loose = new List<string>();
            var area = settingRt != null ? settingRt.Find("ContentArea") : null;
            if (area == null) return loose;
            foreach (Transform pageTr in area)
            {
                var page = pageTr.name;
                if (onlyPage != null && page != onlyPage) continue;
                if (SettingLevels.TryGetPageLevel(page, out _)) continue;
                var content = pageTr.Find("Viewport/Content");
                if (content == null) continue;
                foreach (Transform card in content)
                {
                    if (!IsCard(card) || WholeCard(page, card.name) != null) continue;
                    foreach (Transform row in card)
                    {
                        if (!IsRow(row)) continue;
                        if (row.GetComponent<SettingLevelTag>() != null) continue;
                        if (SettingLevels.Find(page + "/" + card.name + "/" + row.name) != null) continue;
                        loose.Add(page + "/" + card.name + "/" + row.name);
                    }
                }
            }
            return loose;
        }

        // ── 표지 달기 ──
        /// <summary>한 페이지의 카드마다 카드 단계를 정해 표지를 달고, 카드보다 덜 보이는 행·자식에 따로 단다.</summary>
        static void TagPage(string page, Transform content)
        {
            foreach (Transform card in content)
            {
                if (!IsCard(card)) continue;
                var whole = WholeCard(page, card.name);
                SettingLevel cardLevel;
                if (whole != null) cardLevel = whole.Level;
                else if (!RowLevel(page, card, out cardLevel)) continue;   // 표에 행이 하나도 없는 카드(코드 줄만 — 자비스) — 카드 표지 없음
                if (cardLevel != SettingLevel.Basic) SettingLevelTag.Attach(card.gameObject, page + "/" + card.name, cardLevel);
                foreach (var e in SettingLevels.SceneEntries(page))
                {
                    var parts = e.TargetParts;
                    if (parts.Length < 2 || parts[0] != card.name) continue;
                    var target = Resolve(card, parts, 1);
                    if (target == null) continue;
                    // 행은 카드보다 덜 보일 때만(카드와 같으면 원래 코드의 켜고 끄기에 맡긴다), 자식은 단계가 Basic이 아닐 때만
                    bool own = parts.Length == 2 ? e.Level > cardLevel : e.Level != SettingLevel.Basic;
                    if (own) SettingLevelTag.Attach(target.gameObject, e.Id, e.Level);
                }
            }
        }

        /// <summary>카드 안에 실제로 있는 표의 행 줄 가운데 가장 잘 보이는 단계(Basic &lt; Advanced &lt; Hidden). 하나도 없으면 false.</summary>
        static bool RowLevel(string page, Transform card, out SettingLevel level)
        {
            level = SettingLevel.Hidden;
            bool any = false;
            foreach (var e in SettingLevels.SceneEntries(page))
            {
                var parts = e.TargetParts;
                if (parts.Length != 2 || parts[0] != card.name || card.Find(parts[1]) == null) continue;
                if (!any || e.Level < level) level = e.Level;
                any = true;
            }
            return any;
        }

        /// <summary>카드 통째 줄(대상 "카드")이 있으면 그 줄. 없으면 null.</summary>
        static SettingLevelEntry WholeCard(string page, string card)
        {
            var e = SettingLevels.Find(page + "/" + card);
            return e != null && e.IsScene && e.TargetParts.Length == 1 ? e : null;
        }

        // ── 찾기 ──
        static Transform ContentOf(Transform settingRt, string page) => settingRt.Find("ContentArea/" + page + "/Viewport/Content");

        /// <summary>대상 조각을 Content 아래에서 찾는다 — 같은 이름의 카드가 여럿이면(음성 탭 "Card") 나머지 조각이 있는 카드를 고른다.</summary>
        static Transform Resolve(Transform content, string[] parts)
        {
            if (parts.Length == 0) return null;
            foreach (Transform card in content)
            {
                if (card.name != parts[0] || !IsCard(card)) continue;
                var found = Resolve(card, parts, 1);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>from 아래로 parts[start..]를 차례로 찾는다(조각이 더 없으면 from).</summary>
        static Transform Resolve(Transform from, string[] parts, int start)
        {
            var cur = from;
            for (int i = start; i < parts.Length && cur != null; i++) cur = cur.Find(parts[i]);
            return cur;
        }

        /// <summary>카드 = CardHeader를 자식으로 가진 Content 직계 자식(옛 제목 오브젝트·빈 자리는 카드가 아니다).</summary>
        static bool IsCard(Transform t) => t.Find(HeaderName) != null;

        /// <summary>설정 줄 = 카드 직계 자식 가운데 머리·템플릿·런타임 예약 줄이 아닌 것.</summary>
        static bool IsRow(Transform t)
            => t.name != HeaderName
               && !t.name.EndsWith("Template", StringComparison.Ordinal)
               && !t.name.StartsWith(SettingLevels.RuntimeRowPrefix, StringComparison.Ordinal);
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs.meta`

```text
fileFormatVersion: 2
guid: 7b20e4611a594c5f85054c9cd2f00664
```

- [ ] **Step 5: 기동 자가 점검 — 예약 줄 건너뛰기·씬에 없는 대상 경고**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsLayoutCheck.cs` — 머리 주석:

바꾸기 전:
```csharp
// 경고 로그 1줄을 남긴다(씬 드리프트·베이커 미실행을 실빌드 로그에서 잡는다). 고치지는 않는다 — 순서는 Editor/SettingsLayoutBaker가 굽는다.
```
바꾼 뒤:
```csharp
// 경고 로그 1줄을 남긴다(씬 드리프트·베이커 미실행을 실빌드 로그에서 잡는다). 고치지는 않는다 — 순서는 Editor/SettingsLayoutBaker가 굽는다.
// 단계 표(Settings/SettingLevels)의 씬 대상이 모두 있는지도 본다(없으면 경고 1줄 — 스펙 2026-10-16 character-app-ui §4-3). 런타임이 카드 안에 끼우는
// 줄(예약 앞붙이 SettingLevels.RuntimeRowPrefix — "고급" 소제목·숨긴 값 알림)은 행 순서 비교에서 건너뛴다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsLayoutCheck.cs` — 행 순서 비교:

바꾸기 전:
```csharp
                    var rows = card.Cast<Transform>().Where(t => t.name != HeaderName).Select(t => t.name).ToArray();
```
바꾼 뒤:
```csharp
                    var rows = card.Cast<Transform>()
                        .Where(t => t.name != HeaderName && !t.name.StartsWith(SettingLevels.RuntimeRowPrefix, System.StringComparison.Ordinal))
                        .Select(t => t.name).ToArray();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsLayoutCheck.cs` — `Run`:

바꾸기 전:
```csharp
        /// <summary>대조 결과를 로그로 — 일치면 Verbose 1줄, 어긋나면 경고 1줄(베이커 재실행 안내).</summary>
        public static void Run(Transform settingRt)
        {
            var problems = Compare(settingRt);
            if (problems.Count == 0) { Debug.Log("[SettingsLayout] 설정 카드 순서 — 스펙과 일치"); return; }
            Debug.LogWarning("[SettingsLayout] 설정 카드 순서가 스펙(SettingsLayoutSpec)과 다름 — SettingsLayoutBaker 재실행 필요: "
                             + string.Join(" / ", problems));
        }
```
바꾼 뒤:
```csharp
        /// <summary>대조 결과를 로그로 — 카드 순서와 단계 표 대상 각각, 일치면 1줄, 어긋나면 경고 1줄.</summary>
        public static void Run(Transform settingRt)
        {
            var problems = Compare(settingRt);
            if (problems.Count == 0) Debug.Log("[SettingsLayout] 설정 카드 순서 — 스펙과 일치");
            else Debug.LogWarning("[SettingsLayout] 설정 카드 순서가 스펙(SettingsLayoutSpec)과 다름 — SettingsLayoutBaker 재실행 필요: "
                                  + string.Join(" / ", problems));
            var missing = SettingsViewFilter.MissingTargets(settingRt);
            if (missing.Count == 0) Debug.Log("[SettingsLayout] 단계 표 대상 — 씬과 일치");
            else Debug.LogWarning("[SettingsLayout] 단계 표(SettingLevels)에 있는데 씬에 없는 줄 " + missing.Count + "개: " + string.Join(", ", missing));
        }
```

- [ ] **Step 6: 기동 끝에 거르기 설치**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs`

바꾸기 전:
```csharp
            InstallEditorHotkeys(ctx);
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
```
바꾼 뒤:
```csharp
            InstallEditorHotkeys(ctx);
            // 설정 줄 단계 표지(스펙 2026-10-16 character-app-ui §4-3) — 모든 설정 줄이 만들어진 뒤. 이 단계는 -uiview가 있을 때만 거른다(없으면 화면 그대로)
            SettingsUi.SettingsViewFilter.Install(ctx.SettingRt);
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
```

- [ ] **Step 7: 단계로 숨을 수 있는 줄의 켜고 끄기 → `SetContext`**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs` — 말풍선이 '끔'이면 글자 크기 줄을 숨기는 미리보기:

바꾸기 전:
```csharp
                        settingController.FontSizeObject.SetActive(v > 0);
```
바꾼 뒤:
```csharp
                        SettingLevelTag.SetContext(settingController.FontSizeObject, v > 0);   // 상황 줄 — 단계 표지와 합친다(스펙 2026-10-16 §4-5)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs` — 대기 모션 간격 4줄(고급):

바꾸기 전:
```csharp
            if (am.IsIdleMotionRandom != null) am.IsIdleMotionRandom.SetActive(isIdle);
            if (am.IdleMotionRandomMax != null) am.IdleMotionRandomMax.SetActive(isIdle && isRandom);
            if (am.IdleMotionRandomMin != null) am.IdleMotionRandomMin.SetActive(isIdle && isRandom);
            if (am.IdleMotionFixed != null) am.IdleMotionFixed.SetActive(isIdle && !isRandom);
```
바꾼 뒤:
```csharp
            // 고급 줄이라 단계 표지가 숨길 수 있다 — SetActive 대신 SetContext(단계와 상황을 표지가 합친다, 스펙 2026-10-16 §4-5). 줄이 없으면 아무것도 안 한다
            SettingLevelTag.SetContext(am.IsIdleMotionRandom, isIdle);
            SettingLevelTag.SetContext(am.IdleMotionRandomMax, isIdle && isRandom);
            SettingLevelTag.SetContext(am.IdleMotionRandomMin, isIdle && isRandom);
            SettingLevelTag.SetContext(am.IdleMotionFixed, isIdle && !isRandom);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GraphicsPanelController.cs` — 다이나믹 해상도(숨김 줄):

바꾸기 전:
```csharp
            if (dynRes != null) dynRes.gameObject.SetActive(GraphicsRules.IsMsaa(c.antiMode));
```
바꾼 뒤:
```csharp
            // 숨김 줄(SettingLevels — 효과 없는 칸, 결정 3) — MSAA여도 단계 표지가 이기게 SetContext로(스펙 2026-10-16 §4-5)
            if (dynRes != null) SettingLevelTag.SetContext(dynRes.gameObject, GraphicsRules.IsMsaa(c.antiMode));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — 3D 보기 3줄:

바꾸기 전:
```csharp
            if (_lightRow != null) _lightRow.gameObject.SetActive(is3d);
            if (_pitchRow != null) _pitchRow.gameObject.SetActive(is3d);
            if (_yawRow != null) _yawRow.gameObject.SetActive(is3d);
```
바꾼 뒤:
```csharp
            // 상황 줄(3D일 때만) — 단계 표지와 합친다(SettingsUi.SettingLevelTag, 스펙 2026-10-16 §4-5)
            if (_lightRow != null) SettingsUi.SettingLevelTag.SetContext(_lightRow.gameObject, is3d);
            if (_pitchRow != null) SettingsUi.SettingLevelTag.SetContext(_pitchRow.gameObject, is3d);
            if (_yawRow != null) SettingsUi.SettingLevelTag.SetContext(_yawRow.gameObject, is3d);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — 다른 기기 경고(상황 줄):

바꾸기 전:
```csharp
            if (_remoteWarnRow != null) _remoteWarnRow.SetActive(remote);
```
바꾼 뒤:
```csharp
            if (_remoteWarnRow != null) SettingLevelTag.SetContext(_remoteWarnRow, remote);   // 상황 줄 — 단계 표지와 합친다(스펙 2026-10-16 §4-5)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — 동의 실패 안내:

바꾸기 전:
```csharp
                if (_remoteWarnRow != null) _remoteWarnRow.SetActive(true);
```
바꾼 뒤:
```csharp
                if (_remoteWarnRow != null) SettingLevelTag.SetContext(_remoteWarnRow, true);
```

- [ ] **Step 8: 테스트가 통과하는지 확인(컴파일 포함)**

```powershell
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.UiDebugArgsTests|OpenMascotAI.Settings.Tests.SettingLevelsTests", "-testResults", "$Proj\Logs\c1_t4.xml", "-logFile", "$Proj\Logs\c1_t4.log")
Read-TestRun "$Proj\Logs\c1_t4.xml"
Show-CompileErrors "$Proj\Logs\c1_t4.log"
```

Expected: `total=18 passed=18 failed=0`(UiDebugArgs 3 + 단계 표 15), `error CS` 없음. 화면 동작(표지·`-uiview`)은 Task 10 실빌드에서 본다.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingLevelTag.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingLevelTag.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsLayoutCheck.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GraphicsPanelController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs
git commit -m "feat(client): 설정 줄 표지 SettingLevelTag(단계 × 상황 — 단계로 숨긴 동안 활성 여부를 기억했다 돌려줌, SetActive만)와 SettingsViewFilter(단계 표의 씬 대상에 런타임 표지 — 카드 단계는 행에서, 카드보다 덜 보이는 행·버튼만 따로, 코드 줄 TagCodeRow) — 이 단계는 명령행 -uiview simple|advanced일 때만 거른다(Settings/UiDebugArgs, 저장 안 함), 기동 자가 점검에 씬에 없는 대상 경고·예약 줄 ViewRow_ 건너뛰기, 대기 모션 간격·다이나믹 해상도·글자 크기·3D 보기·자비스 다른 기기 경고는 SetContext — 스펙 2026-10-16 character-app-ui §4-3·§4-5, 씬 무변경

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 5: 코드로 만드는 줄의 Id — 자비스 구역 11개·내 목소리 판정 줄

스펙 §4-4: 코드로 만드는 줄은 이미 한 깔때기를 지난다 — 자비스는 `JarvisTabController.CloneRow`(Header·SubHeader·ToggleRow·Cycle·Row·NoteText 모두)와 목록 상자(`List_*`, 같은 카드 직계 자식), 소리·음성은 `TemplateRowFactory`, 단축키는 `HotkeyRowsController`. 구역 단위로 Id를 주면 구역 머리·안내 글도 같은 단계가 된다. 자비스는 `BuildRows`가 구역마다 `BeginSection(Id)`를 부르고, 구역을 닫을 때 그 사이 카드에 생긴 직계 자식 모두에 `SettingsViewFilter.TagCodeRow`로 표지를 단다(만든 방법과 상관없이 같은 표지 — 목록 상자 포함). '한 번 더 묻기'는 머리·켜기(기본)와 세부(고급)로, '모드'와 '예시'는 둘로 나눈다(스펙 §3-3). 소리·마이크의 출력 카드·내 목소리 카드·단축키 카드는 카드 통째 줄(기본)이라 줄마다 Id가 필요 없고(카드가 덮는다), 내 목소리 카드의 최근 판정 줄(숫자 — 고급, 스펙 §3-4)만 코드 표지를 단다.

EditMode는 GUI 어셈블리를 참조할 수 없어 이 Task는 실패하는 테스트를 먼저 쓸 수 없다 — 코드 Id가 표에 있는지는 Task 2의 `CodeIds_AreAllCodeRowsInTheTable`이, 줄마다 표지가 달렸는지는 Task 10 실빌드의 "표지 없는 줄 0"(개발 빌드 경고·글 쏟기)이 본다.

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` (필드·`BuildRows`·`BeginSection`·예시·묻기 세부)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs` (최근 판정 줄)

- [ ] **Step 1: 자비스 구역 표지**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — 구역 필드:

바꾸기 전:
```csharp
        readonly List<Toggle> _confirmChildren = new List<Toggle>();
        readonly List<TMP_Text> _confirmChildLabels = new List<TMP_Text>();
```
바꾼 뒤:
```csharp
        readonly List<Toggle> _confirmChildren = new List<Toggle>();
        readonly List<TMP_Text> _confirmChildLabels = new List<TMP_Text>();
        // 단계 표지 구역(BeginSection, 스펙 2026-10-16 character-app-ui §4-4) — 지금 쌓는 구역의 SettingLevels Id와 그 구역 첫 줄의 자리(카드 직계 자식 번호)
        string _sectionId;
        int _sectionStart;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — `BuildRows`:

바꾸기 전:
```csharp
        void BuildRows()
        {
            BuildModeAndExamples();
            BuildConfirmRows();
            BuildToolPermissionRows();
            BuildListRows();   // 예약·메모 목록(F15, JarvisTabController.Lists) — 내용은 BindLists 뒤에 채운다
            BuildHistoryRows();
            BuildAliasRows();
            BuildLimitRows();
            BuildFileIndexRows();
            BuildAdvancedRows();
        }
```
바꾼 뒤:
```csharp
        void BuildRows()
        {
            // 구역마다 단계 표지 Id(Settings/SettingLevels.Ids, 스펙 2026-10-16 character-app-ui §4-4) — 구역 머리·안내 글도 같은 단계가 된다.
            // 모드·예시·한 번 더 묻기(머리·켜기)·예약·메모 목록은 기본, 나머지는 고급. 한 구역 안의 고급 줄은 그 메서드 안에서 구역을 바꾼다(묻기 세부).
            BeginSection(SettingLevels.Ids.JarvisMode); BuildModeAndExamples();
            BeginSection(SettingLevels.Ids.JarvisConfirm); BuildConfirmRows();
            BeginSection(SettingLevels.Ids.JarvisTools); BuildToolPermissionRows();
            BeginSection(SettingLevels.Ids.JarvisLists); BuildListRows();   // 예약·메모 목록(F15, JarvisTabController.Lists) — 내용은 BindLists 뒤에 채운다
            BeginSection(SettingLevels.Ids.JarvisHistory); BuildHistoryRows();
            BeginSection(SettingLevels.Ids.JarvisAlias); BuildAliasRows();
            BeginSection(SettingLevels.Ids.JarvisLimits); BuildLimitRows();
            BeginSection(SettingLevels.Ids.JarvisFileIndex); BuildFileIndexRows();
            BeginSection(SettingLevels.Ids.JarvisStyle); BuildAdvancedRows();
            BeginSection(null);   // 마지막 구역 닫기
        }

        /// <summary>
        /// 지금 구역을 닫고(구역을 연 뒤 카드에 생긴 직계 자식 모두에 그 Id로 표지 — SettingsViewFilter.TagCodeRow) 새 구역을 연다. id가 null이면 닫기만.
        /// 행·안내 글·목록 상자(List_*)가 모두 카드 직계 자식이라 만든 방법과 상관없이 같은 표지를 받는다.
        /// </summary>
        void BeginSection(string id)
        {
            if (_sectionId != null)
                for (int i = _sectionStart; i < _card.childCount; i++)
                    SettingsViewFilter.TagCodeRow(_card.GetChild(i).gameObject, _sectionId);
            _sectionId = id;
            _sectionStart = _card.childCount;
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — '예시'는 따로(모드 구역에서 나눈다):

바꾸기 전:
```csharp
            // 2) 예시 — 기능 소개를 겸한다(모드 스위치 바로 아래, 스크롤 없이 보이는 자리)
            Header(Loc.T("이런 말을 할 수 있어요"));
```
바꾼 뒤:
```csharp
            // 2) 예시 — 기능 소개를 겸한다(모드 스위치 바로 아래, 스크롤 없이 보이는 자리)
            BeginSection(SettingLevels.Ids.JarvisExamples);
            Header(Loc.T("이런 말을 할 수 있어요"));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — '한 번 더 묻기' 켜기 다음부터는 세부(고급):

바꾸기 전:
```csharp
                onChanged: SetConfirmChildrenEnabled);
            AddConfirmChild(Loc.T("  ├ 전원·네트워크 토글 (잠금·절전·Wi-Fi 끄기 등)"),
```
바꾼 뒤:
```csharp
                onChanged: SetConfirmChildrenEnabled);
            BeginSection(SettingLevels.Ids.JarvisConfirmDetail);   // 여기부터 묻기 세부 — 고급(스펙 §3-3)
            AddConfirmChild(Loc.T("  ├ 전원·네트워크 토글 (잠금·절전·Wi-Fi 끄기 등)"),
```

- [ ] **Step 2: 내 목소리 최근 판정 줄**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs`

바꾸기 전:
```csharp
            _verdict = TemplateRowFactory.Note(_rowTemplate, _card, Loc.T("최근 판정: —"));
```
바꾼 뒤:
```csharp
            _verdict = TemplateRowFactory.Note(_rowTemplate, _card, Loc.T("최근 판정: —"));
            // 판정 숫자 줄은 고급(스펙 2026-10-16 character-app-ui §3-4) — 카드의 다른 줄은 카드 통째 줄(기본)을 따른다(SettingLevels "Voice/SpeakerCard")
            if (_verdict != null) SettingsViewFilter.TagCodeRow(_verdict.transform.parent.gameObject, SettingLevels.Ids.VoiceVerdict);
```

- [ ] **Step 3: 컴파일과 단계 표 테스트 확인**

```powershell
. "<스크래치>\c1unity\c1unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingLevelsTests", "-testResults", "$Proj\Logs\c1_t5.xml", "-logFile", "$Proj\Logs\c1_t5.log")
Read-TestRun "$Proj\Logs\c1_t5.xml"
Show-CompileErrors "$Proj\Logs\c1_t5.log"
```

Expected: `total=15 passed=15 failed=0`, `error CS` 없음.

- [ ] **Step 4: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs
git commit -m "feat(client): 코드로 만드는 설정 줄의 단계 표지 — 자비스 탭은 구역 11개(모드·예시·한 번 더 묻기·묻기 세부·도구 허용·예약·메모 목록·기록·별칭·한도·파일 색인·캐릭터 말투)마다 BeginSection이 카드 직계 자식에 TagCodeRow, 내 목소리 카드는 최근 판정 줄만 고급 — 스펙 2026-10-16 character-app-ui §4-4

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 6: 작은 부품 — `DetailToggle`('▸ 자세히')·`HoverHint`(풍선 도움말)·글 검사 표지 `UiTextRole`

스펙 §5-1: 오류는 "무슨 일인지. 무엇을 하면 되는지." + 바로 가기 + '▸ 자세히'(원문·코드·경로는 여기에만, [복사]). '▸ 자세히'는 강조색 한 줄을 누르면 아래에 회색 글과 [복사]가 펼쳐진다(관리 패널 `js/details.js`와 같은 "자세히"·"Details", 펼침 표시 ▸/▾). 풍선 도움말은 상태등 풍선과 같은 지연 규칙(`Layout/HoverDelay`)·`SetActive`만 쓰는 방식. 둘 다 이 단계에서는 부르는 곳이 없다(첫 사용: 풍선은 C2의 '고급 설정 보기' 스위치, '▸ 자세히'는 C3의 시작 화면) — 판정·자리 계산은 순수(`Layout`)로 두고 EditMode로 고정하며, 화면 부품은 컴파일로 확인하고 화면은 첫 사용 단계의 캡처에서 본다. `UiTextRole`(사용자 데이터·자세히·풍선 표지)은 기본 화면 글 검사(Task 7의 글 쏟기)가 건너뛸 글을 가린다 — 부품 둘은 만들 때 스스로 단다.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/DetailToggleModel.cs`·`HoverHintPlacement.cs` (+ `.meta`)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/DetailToggleModelTests.cs` (+ `.meta`)
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/UiTextRole.cs`·`DetailToggle.cs`·`HoverHint.cs` (+ `.meta`)
- Modify: `OpenMascotAI_Client/Assets/Resources/Localization/en.json` (도구 — 2개)

- [ ] **Step 1: 실패하는 테스트 작성**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/DetailToggleModelTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Layout/DetailToggleModelTests.cs
// '▸ 자세히' 접힘 줄 판정(DetailToggleModel, 스펙 2026-10-16 character-app-ui §5-1)과 풍선 도움말 자리(HoverHintPlacement) — 화면 부품
// (GUI/Widgets/DetailToggle·HoverHint)은 EditMode가 참조할 수 없어 순수 판정만 고정한다.
// EN: Pure rules behind the Details fold and the hover hint placement.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;
using OpenMascotAI.Localization;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    public class DetailToggleModelTests
    {
        [TearDown]
        public void TearDown() => Loc.ResetForTests();

        [Test]
        public void HeaderText_ShowsTheFoldGlyph()
        {
            Assert.That(DetailToggleModel.HeaderText(false), Is.EqualTo("▸ 자세히"));
            Assert.That(DetailToggleModel.HeaderText(true), Is.EqualTo("▾ 자세히"));
        }

        [Test]
        public void HeaderAndCopy_AreTranslated()
        {
            const string table = "{\"entries\":[{\"ko\":\"자세히\",\"en\":\"Details\",\"ctx\":\"\"},{\"ko\":\"복사\",\"en\":\"Copy\",\"ctx\":\"\"},"
                                 + "{\"ko\":\"복사했어요\",\"en\":\"Copied\",\"ctx\":\"\"}]}";
            Assert.That(Loc.Init("en", table), Is.True);
            Assert.That(DetailToggleModel.HeaderText(false), Is.EqualTo("▸ Details"));
            Assert.That(DetailToggleModel.CopyLabel(false), Is.EqualTo("Copy"));
            Assert.That(DetailToggleModel.CopyLabel(true), Is.EqualTo("Copied"));
        }

        [Test]
        public void JustCopied_LastsCopiedLabelSec()
        {
            Assert.That(DetailToggleModel.JustCopied(10f, -1f), Is.False, "누르지 않았다");
            Assert.That(DetailToggleModel.JustCopied(10f, 10f), Is.True);
            Assert.That(DetailToggleModel.JustCopied(10f + DetailToggleModel.CopiedLabelSec - 0.01f, 10f), Is.True);
            Assert.That(DetailToggleModel.JustCopied(10f + DetailToggleModel.CopiedLabelSec, 10f), Is.False);
        }

        [TestCase(null, false)]
        [TestCase("", false)]
        [TestCase("  \n ", false)]
        [TestCase("HTTP 404", true)]
        public void HasDetail_OnlyWithText(string detail, bool expected)
        {
            Assert.That(DetailToggleModel.HasDetail(detail), Is.EqualTo(expected));
        }

        // ── 풍선 도움말 자리 ──
        static readonly Rect Layer = new Rect(0f, 0f, 800f, 600f);   // 판(창) — 왼쪽 아래 (0,0), y 위가 큼

        [Test]
        public void Hint_GoesBelowTheTarget()
        {
            var target = new Rect(100f, 300f, 120f, 30f);   // y 300~330
            var pos = HoverHintPlacement.Place(target, new Vector2(200f, 40f), Layer);
            Assert.That(pos, Is.EqualTo(new Vector2(100f, 300f - HoverHintPlacement.Gap - 40f)));
        }

        [Test]
        public void Hint_FlipsAboveWhenNoRoomBelow()
        {
            var target = new Rect(100f, 20f, 120f, 30f);    // 아래 자리 20px뿐
            var pos = HoverHintPlacement.Place(target, new Vector2(200f, 40f), Layer);
            Assert.That(pos.y, Is.EqualTo(50f + HoverHintPlacement.Gap));
        }

        [Test]
        public void Hint_IsPushedLeftAtTheRightEdge_AndClampedWhenTooBig()
        {
            var target = new Rect(700f, 300f, 80f, 30f);
            Assert.That(HoverHintPlacement.Place(target, new Vector2(200f, 40f), Layer).x, Is.EqualTo(600f));
            var huge = HoverHintPlacement.Place(target, new Vector2(900f, 700f), Layer);
            Assert.That(huge, Is.EqualTo(new Vector2(0f, 0f)), "판보다 크면 왼쪽·아래에 붙인다");
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/DetailToggleModelTests.cs.meta`

```text
fileFormatVersion: 2
guid: 0e4ff7fbcb994e2a93d0faade8b7525c
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c1unity\c1unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.DetailToggleModelTests", "-testResults", "$Proj\Logs\c1_t6_red.xml", "-logFile", "$Proj\Logs\c1_t6_red.log")
Show-CompileErrors "$Proj\Logs\c1_t6_red.log"
```

Expected: 컴파일 실패 — `error CS0103: The name 'DetailToggleModel' does not exist`·`'HoverHintPlacement' does not exist`, 결과 XML 없음.

- [ ] **Step 3: 순수 판정 둘**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/DetailToggleModel.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Layout/DetailToggleModel.cs
// '▸ 자세히' 접힘 줄의 순수 규칙(스펙 2026-10-16 character-app-ui §5-1, 공통 설계 §5-4) — 머리 글(펼침 표시 ▸/▾ + "자세히"), [복사] 버튼 글
// (누른 뒤 잠깐 "복사했어요"), 줄을 보일지(글이 있을 때만). 화면 부품은 GUI/Widgets/DetailToggle(EditMode는 GUI를 참조할 수 없어 판정만 여기에).
// EN: Pure rules for the "Details" fold — header text with the open/closed glyph, the Copy button label (briefly "Copied"),
//     and whether the fold shows at all. The component is GUI/Widgets/DetailToggle.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout
{
    /// <summary>'▸ 자세히' 접힘 줄 판정(순수, EditMode DetailToggleModelTests).</summary>
    public static class DetailToggleModel
    {
        /// <summary>[복사]를 누른 뒤 "복사했어요"를 보이는 시간(초).</summary>
        public const float CopiedLabelSec = 1.5f;
        /// <summary>접혀 있을 때의 표시(관리 패널 '▸ 자세히'와 같은 글자 — 번역하지 않는다).</summary>
        public const string ClosedGlyph = "▸";
        /// <summary>펼쳤을 때의 표시.</summary>
        public const string OpenGlyph = "▾";

        /// <summary>머리 글 — "▸ 자세히"(접힘) / "▾ 자세히"(펼침), 영어 "▸ Details".</summary>
        public static string HeaderText(bool expanded) => (expanded ? OpenGlyph : ClosedGlyph) + " " + Loc.T("자세히");

        /// <summary>[복사] 버튼 글 — 방금 복사했으면 "복사했어요".</summary>
        public static string CopyLabel(bool justCopied) => justCopied ? Loc.T("복사했어요") : Loc.T("복사");

        /// <summary>방금 복사했는가 — copiedAt(누른 시각, 음수 = 누르지 않음)에서 CopiedLabelSec이 지나지 않았다.</summary>
        public static bool JustCopied(float now, float copiedAt) => copiedAt >= 0f && now - copiedAt < CopiedLabelSec;

        /// <summary>줄을 보일지 — 펼칠 글(원문·코드·경로)이 있을 때만.</summary>
        public static bool HasDetail(string detail) => !string.IsNullOrWhiteSpace(detail);
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/DetailToggleModel.cs.meta`

```text
fileFormatVersion: 2
guid: 5d30396cb11c45bea42cddd48c33cc60
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/HoverHintPlacement.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Layout/HoverHintPlacement.cs
// 풍선 도움말 자리(순수, 스펙 2026-10-16 character-app-ui §5-1) — 대상 바로 아래(자리가 없으면 위)에, 판(풍선을 그리는 창) 안에 머물게 둔다.
// 좌표는 판의 로컬 좌표(y가 위로 커지는 UI 좌표)의 사각형이다. 화면 부품은 GUI/Widgets/HoverHint, 지연은 Layout/HoverDelay(상태등 풍선과 같다).
// EN: Pure placement for the hover hint: below the target (above when there is no room), clamped inside the layer rect.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>풍선 도움말 자리 계산(순수, EditMode HoverHintPlacementTests).</summary>
    public static class HoverHintPlacement
    {
        /// <summary>대상과 풍선 사이 간격(px).</summary>
        public const float Gap = 6f;

        /// <summary>
        /// 풍선의 왼쪽 아래 모서리(판 로컬 좌표). target·layer는 같은 좌표계의 사각형(y 위가 큼), tipSize는 풍선 크기.
        /// 왼쪽 끝은 대상 왼쪽에 맞추고 판 오른쪽을 넘으면 왼쪽으로 민다. 세로는 대상 아래 → 자리가 없으면 대상 위 → 그래도 넘치면 판 안으로 자른다.
        /// 풍선이 판보다 크면 판의 왼쪽·아래에 붙인다.
        /// </summary>
        public static Vector2 Place(Rect target, Vector2 tipSize, Rect layer, float gap = Gap)
        {
            float x = target.xMin;
            if (x + tipSize.x > layer.xMax) x = layer.xMax - tipSize.x;
            if (x < layer.xMin) x = layer.xMin;
            float below = target.yMin - gap - tipSize.y;
            float y = below >= layer.yMin ? below : target.yMax + gap;
            if (y + tipSize.y > layer.yMax) y = layer.yMax - tipSize.y;
            if (y < layer.yMin) y = layer.yMin;
            return new Vector2(x, y);
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/HoverHintPlacement.cs.meta`

```text
fileFormatVersion: 2
guid: e0da343b951e4ebb8b9ce012a679bff3
```

- [ ] **Step 4: 화면 부품 셋**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/UiTextRole.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/UiTextRole.cs
// 기본 화면 글 검사에서 뺄 글의 표지(스펙 2026-10-16 character-app-ui §10-1) — 사용자 데이터(캐릭터·장치·모니터 이름, 대화 내용·제목, 예약·메모)·
// '▸ 자세히' 안(원문·코드·경로)·풍선 도움말(사람이 검토). 표지가 달린 오브젝트와 그 아래 글은 글 쏟기(-uitextdump, GUI/Localize/UiTextDump)가 모으지 않는다.
// 화면 동작은 바꾸지 않는다 — 표지일 뿐이다. 다는 곳: 표지가 필요한 글을 만들거나 찾는 코드(Mark).
// EN: Marker for text the simple-view text check skips (user data, Details fold, hover tips); it changes nothing on screen.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>글 검사에서 뺄 글의 표지 — 사용자 데이터·자세히·풍선 도움말.</summary>
    public sealed class UiTextRole : MonoBehaviour
    {
        /// <summary>뺄 까닭.</summary>
        public enum Kind
        {
            /// <summary>사용자 데이터 — 캐릭터·장치·모니터 이름, 대화 내용·제목, 예약·메모 내용.</summary>
            UserData,
            /// <summary>'▸ 자세히' 안 — 원문·코드·경로.</summary>
            Detail,
            /// <summary>풍선 도움말 — 사람이 검토한다.</summary>
            Tip,
        }

        /// <summary>표지의 까닭.</summary>
        public Kind Role { get; private set; }

        /// <summary>go에 표지를 단다(이미 있으면 까닭만 바꾼다). go가 없으면 null.</summary>
        public static UiTextRole Mark(GameObject go, Kind role)
        {
            if (go == null) return null;
            var mark = go.GetComponent<UiTextRole>();
            if (mark == null) mark = go.AddComponent<UiTextRole>();
            mark.Role = role;
            return mark;
        }

        /// <summary>t부터 stopAt(포함)까지 올라가며 표지가 있는지 — 글 쏟기가 글마다 묻는다. stopAt 밖으로는 올라가지 않는다(null이면 맨 위까지).</summary>
        public static bool IsMarked(Transform t, Transform stopAt)
        {
            for (var cur = t; cur != null; cur = cur.parent)
            {
                if (cur.GetComponent<UiTextRole>() != null) return true;
                if (cur == stopAt) break;
            }
            return false;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/UiTextRole.cs.meta`

```text
fileFormatVersion: 2
guid: 433bb7ba4f104776bf0ed2253193c03b
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DetailToggle.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/DetailToggle.cs
// '▸ 자세히' 접힘 줄(스펙 2026-10-16 character-app-ui §5-1, 공통 설계 §5-4 — 오류의 원문·코드·경로는 여기에만) — 강조색 한 줄 "▸ 자세히"를 누르면
// 아래에 회색 글과 [복사]가 펼쳐진다. 글이 비면 줄째 숨는다. 펼친 글은 기본 화면 글 검사가 건너뛴다(UiTextRole.Detail).
// 판정(머리 글·복사 글·보일지)은 Layout/DetailToggleModel. 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// 만드는 법: DetailToggle.Create(부모, 글꼴 빌릴 TMP, 이름) — 세로 레이아웃 안에 넣으면 제 높이를 알린다(ContentSizeFitter).
// 쓰는 곳(다음 단계 — 이 단계에서는 부르는 곳이 없다): 시작 화면 실패(C3)·서버 연결 상태 줄·업데이트 오류·내 목소리 실패 코드·캐릭터 가져오기 실패 창·
// 표정·모션 창 오류·정보 탭 사용한 라이브러리.
// EN: The "Details" fold — an accent "▸ Details" line that expands grey raw text plus a Copy button; hidden when empty; the
//     expanded text is skipped by the simple-view text check. Built at runtime via Create; no callers in this phase yet.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>'▸ 자세히' 접힘 줄 — 원문·코드·경로를 펼쳐 보이고 복사한다.</summary>
    public sealed class DetailToggle : MonoBehaviour
    {
        /// <summary>머리 줄 높이(px).</summary>
        const float LineHeight = 24f;

        /// <summary>펼침이 바뀌면(사용자가 눌렀을 때 포함) — 시작 화면이 자동 진행을 멈추는 데 쓴다(스펙 §8-3).</summary>
        public event Action<bool> ExpandedChanged;
        /// <summary>펼쳐 있는가.</summary>
        public bool Expanded { get; private set; }
        /// <summary>펼칠 글(원문·코드·경로).</summary>
        public string Detail { get; private set; } = "";

        TMP_Text _header, _body, _copyLabel;
        GameObject _bodyGo;
        float _copiedAt = -1f;   // [복사]를 누른 시각(unscaledTime) — 음수면 누르지 않음

        /// <summary>
        /// parent 아래에 접힘 줄을 만든다(처음엔 접힘·글 없음이라 숨어 있다 — SetDetail로 글을 넣으면 보인다). 글꼴은 fontSource에서 빌린다(런타임 TMP 기본
        /// 글꼴에는 한글이 없다). parent·fontSource가 없으면 null.
        /// </summary>
        public static DetailToggle Create(Transform parent, TMP_Text fontSource, string name = "DetailToggle")
        {
            if (parent == null || fontSource == null) return null;
            var root = NewRect(name, parent);
            var rootLayout = root.gameObject.AddComponent<VerticalLayoutGroup>();
            rootLayout.childControlWidth = true; rootLayout.childControlHeight = true;
            rootLayout.childForceExpandWidth = true; rootLayout.childForceExpandHeight = false;
            rootLayout.spacing = 2f;
            root.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var toggle = root.gameObject.AddComponent<DetailToggle>();
            var headerBtn = NewButton("Header", root, fontSource, UiTheme.Accent, out toggle._header);
            headerBtn.onClick.AddListener(() => toggle.SetExpanded(!toggle.Expanded));

            var body = NewRect("Body", root);
            var bodyLayout = body.gameObject.AddComponent<VerticalLayoutGroup>();
            bodyLayout.childControlWidth = true; bodyLayout.childControlHeight = true;
            bodyLayout.childForceExpandWidth = true; bodyLayout.childForceExpandHeight = false;
            bodyLayout.spacing = 2f;
            toggle._bodyGo = body.gameObject;
            UiTextRole.Mark(toggle._bodyGo, UiTextRole.Kind.Detail);   // 펼친 글·[복사]는 기본 화면 글 검사 밖

            var textRt = NewRect("Text", body);
            toggle._body = textRt.gameObject.AddComponent<TextMeshProUGUI>();
            Style(toggle._body, fontSource, UiTheme.TextSecondary);
            toggle._body.textWrappingMode = TextWrappingModes.Normal;
            toggle._body.richText = false;   // 원문의 <…>가 서식으로 바뀌지 않게

            var copyBtn = NewButton("CopyButton", body, fontSource, UiTheme.Accent, out toggle._copyLabel);
            copyBtn.onClick.AddListener(toggle.OnCopyClicked);

            toggle.Refresh();
            toggle._bodyGo.SetActive(false);
            root.gameObject.SetActive(false);   // 글이 생기면(SetDetail) 보인다
            return toggle;
        }

        /// <summary>펼칠 글을 바꾼다 — 비면 접고 줄째 숨긴다, 있으면 보인다(펼침은 그대로).</summary>
        public void SetDetail(string detail)
        {
            Detail = detail ?? "";
            if (_body != null) _body.text = Detail;
            bool has = DetailToggleModel.HasDetail(Detail);
            if (!has) SetExpanded(false);
            if (gameObject.activeSelf != has) gameObject.SetActive(has);
        }

        /// <summary>펼치거나 접는다. 바뀌었으면 ExpandedChanged.</summary>
        public void SetExpanded(bool on)
        {
            bool changed = Expanded != on;
            Expanded = on;
            if (_bodyGo != null && _bodyGo.activeSelf != on) _bodyGo.SetActive(on);
            Refresh();
            if (changed) ExpandedChanged?.Invoke(on);
        }

        /// <summary>[복사] — 펼친 글을 클립보드로, 잠깐 "복사했어요".</summary>
        void OnCopyClicked()
        {
            GUIUtility.systemCopyBuffer = Detail;
            _copiedAt = Time.unscaledTime;
            Refresh();
        }

        /// <summary>"복사했어요"가 지나면 "복사"로 되돌린다.</summary>
        void Update()
        {
            if (_copiedAt >= 0f && !DetailToggleModel.JustCopied(Time.unscaledTime, _copiedAt))
            {
                _copiedAt = -1f;
                Refresh();
            }
        }

        /// <summary>머리 글(▸/▾)과 [복사] 글을 지금 상태로.</summary>
        void Refresh()
        {
            if (_header != null) _header.text = DetailToggleModel.HeaderText(Expanded);
            if (_copyLabel != null) _copyLabel.text = DetailToggleModel.CopyLabel(DetailToggleModel.JustCopied(Time.unscaledTime, _copiedAt));
        }

        // ── 만들기 도우미 ──
        /// <summary>RectTransform 하나 달린 빈 오브젝트(왼쪽 위 기준).</summary>
        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            return rt;
        }

        /// <summary>글자 버튼 한 줄 — 투명 판(누르는 자리) + 글자. 높이는 LineHeight.</summary>
        static Button NewButton(string name, Transform parent, TMP_Text fontSource, Color color, out TMP_Text label)
        {
            var rt = NewRect(name, parent);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = LineHeight;
            le.preferredHeight = LineHeight;
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = Color.clear;   // 누르는 자리만 — 보이지 않는다
            var btn = rt.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = hit;
            var textRt = NewRect("Label", rt);
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;
            label = textRt.gameObject.AddComponent<TextMeshProUGUI>();
            Style(label, fontSource, color);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return btn;
        }

        /// <summary>글자 꼴 — 빌린 글꼴·작은 글자·클릭 통과.</summary>
        static void Style(TMP_Text t, TMP_Text fontSource, Color color)
        {
            t.font = fontSource.font;
            t.fontSharedMaterial = fontSource.fontSharedMaterial;
            t.fontSize = UiTheme.FontSmall;
            t.color = color;
            t.raycastTarget = false;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DetailToggle.cs.meta`

```text
fileFormatVersion: 2
guid: 076ea8a589ff4f97add5323370ffe2a2
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/HoverHint.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/HoverHint.cs
// 풍선 도움말(스펙 2026-10-16 character-app-ui §5-1) — 대상 위에 커서가 잠깐 머물면 대상 아래(자리가 없으면 위)에 짧은 글 카드를 띄운다.
// 상태등 풍선(StatusLights)과 같은 지연 규칙(Layout/HoverDelay)·SetActive만 쓰는 방식이고, 레이캐스트 대상은 만들지 않는다(투명 창 클릭 통과 보존).
// 커서 위치는 Legacy Input(클릭 투과 중에도 갱신 — StatusLights와 같은 출처). 자리 계산은 Layout/HoverHintPlacement.
// 풍선 글은 사람이 검토하는 보조 설명이라 기본 화면 글 검사가 건너뛴다(UiTextRole.Tip).
// 쓰는 곳(다음 단계 — 이 단계에서는 부르는 곳이 없다): '바로 저장' 표시·'고급 설정 보기' 스위치(C2)·표정·모션 창의 원래 파일 경로(C8).
// EN: Hover hint — after the usual hover delay, shows a small text card below (or above) the target inside a layer; SetActive only,
//     no raycast targets; skipped by the simple-view text check. No callers in this phase yet.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>풍선 도움말 — 대상에 붙여 두면 커서가 머물 때 글 카드를 띄운다.</summary>
    public sealed class HoverHint : MonoBehaviour
    {
        const float PadX = 10f, PadY = 5f;
        /// <summary>풍선 글의 최대 폭(px) — 넘으면 줄을 바꾼다.</summary>
        const float MaxTextWidth = 340f;
        const string TipName = "HoverHintTip";

        static readonly Vector3[] s_corners = new Vector3[4];
        readonly HoverDelay _hover = new HoverDelay();
        RectTransform _target, _layer, _tipRt;
        TMP_Text _tipText;
        string _text = "";
        bool _shown;
        bool _buildFailed;

        /// <summary>
        /// target에 풍선을 단다(이미 있으면 그 풍선의 판·글만 바꾼다). layer = 풍선을 그릴 판(대상이 든 창의 루트 — 창 위에 그려지고 창을 벗어나지 않는다).
        /// text는 번역된 글(부르는 쪽이 Loc.T). target·layer가 없으면 null.
        /// </summary>
        public static HoverHint Attach(RectTransform target, RectTransform layer, string text)
        {
            if (target == null || layer == null) return null;
            var hint = target.GetComponent<HoverHint>();
            if (hint == null) hint = target.gameObject.AddComponent<HoverHint>();
            hint._target = target;
            hint._layer = layer;
            hint.SetText(text);
            return hint;
        }

        /// <summary>풍선 글을 바꾼다 — 비우면 띄우지 않는다.</summary>
        public void SetText(string text)
        {
            _text = text ?? "";
            if (_tipText != null) _tipText.text = _text;
            if (_shown) Place();
        }

        /// <summary>커서가 대상 위에 머무는지 보고 띄우거나 숨긴다(상태등 풍선과 같은 지연).</summary>
        void LateUpdate()
        {
            int hovered = -1;
            if (_target != null && _layer != null && _text.Length > 0)
            {
                var canvas = _target.GetComponentInParent<Canvas>();
                var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                if (RectTransformUtility.RectangleContainsScreenPoint(_target, Input.mousePosition, cam)) hovered = 0;
            }
            bool show = _hover.Update(hovered, Time.unscaledTime) == 0;
            if (show == _shown) return;
            if (show && !EnsureTip()) return;
            _shown = show;
            if (!show) { _tipRt.gameObject.SetActive(false); return; }
            _tipText.text = _text;
            _tipRt.gameObject.SetActive(true);   // 켜고 나서 크기·자리를 맞춘다(같은 LateUpdate 안 — 빈 카드가 그려지는 프레임은 없다)
            Place();
        }

        /// <summary>대상이 꺼지면 풍선도 내린다.</summary>
        void OnDisable()
        {
            _shown = false;
            if (_tipRt != null) _tipRt.gameObject.SetActive(false);
        }

        /// <summary>풍선은 이 컴포넌트가 만든 런타임 오브젝트라 함께 치운다.</summary>
        void OnDestroy()
        {
            if (_tipRt != null) Destroy(_tipRt.gameObject);
        }

        /// <summary>글 크기에 맞춰 카드 크기를 정하고, 대상 아래(자리가 없으면 위)에 판 안으로 둔다.</summary>
        void Place()
        {
            if (_tipRt == null || _tipText == null || _layer == null || _target == null) return;
            var pref = _tipText.GetPreferredValues(_text, MaxTextWidth, 0f);
            var size = new Vector2(Mathf.Ceil(Mathf.Min(pref.x, MaxTextWidth)) + PadX * 2f, Mathf.Ceil(pref.y) + PadY * 2f);
            _tipRt.sizeDelta = size;
            _target.GetWorldCorners(s_corners);   // 0 = 왼쪽 아래, 2 = 오른쪽 위
            Vector2 a = _layer.InverseTransformPoint(s_corners[0]);
            Vector2 b = _layer.InverseTransformPoint(s_corners[2]);
            var target = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            var layerRect = _layer.rect;
            var pos = HoverHintPlacement.Place(target, size, layerRect);
            _tipRt.anchoredPosition = pos - layerRect.min;   // 기준점 = 판의 왼쪽 아래
            _tipRt.SetAsLastSibling();
        }

        /// <summary>
        /// 풍선 카드를 처음 쓸 때 판 아래에 만든다 — 상태등 풍선과 같은 둥근 카드·Surface 색, 글자는 작은 글씨·본문 색, 레이캐스트 대상 없음.
        /// 한글 글꼴은 대상 안의 글에서(없으면 판 안의 글에서) 빌린다. 못 만들면 false(다시 시도하지 않는다).
        /// </summary>
        bool EnsureTip()
        {
            if (_tipRt != null) return true;
            if (_buildFailed) return false;
            var source = _target.GetComponentInChildren<TMP_Text>(true) ?? _layer.GetComponentInChildren<TMP_Text>(true);
            if (source == null || source.font == null) { _buildFailed = true; return false; }

            var go = new GameObject(TipName, typeof(RectTransform));
            go.SetActive(false);
            _tipRt = (RectTransform)go.transform;
            _tipRt.SetParent(_layer, false);
            _tipRt.anchorMin = _tipRt.anchorMax = Vector2.zero;
            _tipRt.pivot = Vector2.zero;
            _tipRt.localScale = Vector3.one;
            var bg = go.AddComponent<Image>();
            bg.sprite = UiSprites.RoundedControl;
            bg.type = Image.Type.Sliced;
            bg.color = UiTheme.Surface;
            bg.raycastTarget = false;
            UiTextRole.Mark(go, UiTextRole.Kind.Tip);   // 풍선 글은 기본 화면 글 검사 밖(사람이 검토)

            var textGo = new GameObject("Label", typeof(RectTransform));
            var textRt = (RectTransform)textGo.transform;
            textRt.SetParent(_tipRt, false);
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(PadX, PadY);
            textRt.offsetMax = new Vector2(-PadX, -PadY);
            _tipText = textGo.AddComponent<TextMeshProUGUI>();
            _tipText.font = source.font;
            _tipText.fontSharedMaterial = source.fontSharedMaterial;
            _tipText.fontSize = UiTheme.FontSmall;
            _tipText.color = UiTheme.TextPrimary;
            _tipText.alignment = TextAlignmentOptions.TopLeft;
            _tipText.textWrappingMode = TextWrappingModes.Normal;
            _tipText.overflowMode = TextOverflowModes.Overflow;
            _tipText.raycastTarget = false;
            return true;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/HoverHint.cs.meta`

```text
fileFormatVersion: 2
guid: df0e1257bd494c4c90511f2d4113f57d
```

- [ ] **Step 5: 테스트가 통과하는지 확인(컴파일 포함)**

```powershell
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.DetailToggleModelTests", "-testResults", "$Proj\Logs\c1_t6.xml", "-logFile", "$Proj\Logs\c1_t6.log")
Read-TestRun "$Proj\Logs\c1_t6.xml"
Show-CompileErrors "$Proj\Logs\c1_t6.log"
```

Expected: `total=10 passed=10 failed=0`, `error CS` 없음.

- [ ] **Step 6: 번역 표에 새 문구 영어 넣기**

새 문구는 둘 — "자세히"(관리 패널과 같은 "Details")와 "복사했어요". "복사"는 이미 표에 있다("Copy").

Run(저장소 루트, `PYTHONIOENCODING=utf-8`): `$PY scripts/i18n/i18n_scan.py missing client`
Expected: 아래 두 줄만 `"en": ""`로 나온다.

채움 `fill_c1_t6.json`

```json
[
  {"ko": "자세히", "ctx": "", "en": "Details"},
  {"ko": "복사했어요", "ctx": "", "en": "Copied"}
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c1_t6.json` → Expected: `client: 2개 채움`
Run: `$PY scripts/i18n/i18n_scan.py missing client` → Expected: `[]`
Run: `$PY -m pytest scripts/i18n -q -p no:cacheprovider` → Expected: `44 passed`

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/DetailToggleModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/DetailToggleModel.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/HoverHintPlacement.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/HoverHintPlacement.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Layout/DetailToggleModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/DetailToggleModelTests.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/UiTextRole.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/UiTextRole.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DetailToggle.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DetailToggle.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/HoverHint.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/HoverHint.cs.meta OpenMascotAI_Client/Assets/Resources/Localization/en.json
git commit -m "feat(client): 작은 부품 DetailToggle('▸ 자세히' — 강조색 한 줄을 누르면 회색 원문과 [복사], 글이 비면 숨김, 펼침 이벤트)·HoverHint(풍선 도움말 — 상태등 풍선과 같은 지연, 대상 아래 또는 위, SetActive만·레이캐스트 없음)와 글 검사 표지 UiTextRole(사용자 데이터·자세히·풍선) — 판정은 Layout DetailToggleModel·HoverHintPlacement(EditMode), 이 단계는 부르는 곳 없음(C2·C3에서 첫 사용) — 스펙 2026-10-16 character-app-ui §5-1

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 7: (나) 실빌드 글 쏟기 — `-uitextdump`·`-uilang`·`-mappingwindow`, 사용자 데이터 표지

스펙 §10-1 (나): 무인 촬영 인자 계열을 넓혀 화면에 실제로 보이는 글을 모은다. `-uitextdump <파일>`이면 `-settingstab`·`-logwindow`·`-mappingwindow`가 항목을 보여 줄 때마다 그 창 아래 켜져 있는 글(TMP — 서식 태그를 걷은 원문 통째, 말줄임으로 잘린 글도 끝까지), 드롭다운의 모든 선택지, 입력칸 빈칸 안내 글을 금지어 검사기 입력 꼴(`Layout/UiTextDumpModel`)로 모아 파일에 다시 쓴다. `where` = `settings/<페이지>`(지금 페이지만)·`settings/chrome`(메뉴·아래 줄·제목 — 페이지마다 한 번 모아 같은 자리로 합친다)·`log`·`mapping`. 설정 페이지는 단계 표지가 없는 줄도 `"unclassified"` 칸으로 함께 적는다(검사기는 빈 글을 건너뛰고, 수집 실행이 그 칸으로 분류 누락을 센다 — "새 줄을 넣으며 분류를 빼먹으면 실패", 공통 §7-2). 고급을 끈 보기(`-uiview simple`)에서는 고급 전용 탭(개발자 도구)을 모으지 않는다. `-uilang ko|en`은 그 실행에서만 화면 언어를 정한다(`LocBootstrap.Sync` — 첫 실행의 언어 저장은 OS 언어 그대로라 덮지 않는다). `-mappingwindow`는 `-logwindow`와 같은 꼴로 매핑 창을 [매핑 편집] 버튼과 같은 길로 연다. 인트로의 원인별 화면 모으기(`intro/<원인>`)는 그 화면을 만드는 C3에서 더한다.

빼는 것(스펙 §10-1 — 관리 패널 §9-1과 같다): 입력칸에 든 글(사용자 입력), `UiTextRole` 표지 아래 — 이 Task가 사용자 데이터 표지를 단다: 캐릭터 고르기 드롭다운(캐릭터 이름), 마이크·출력 장치 드롭다운(장치 이름), 표시 모니터 드롭다운(모니터 이름), 자비스 예약·메모 줄 글, 대화 기록 창의 대화 내용·대화 목록. 고급에만 보이는 사용자 데이터(리얼톡 캡처 디스플레이·자비스 실행 기록·기억한 허용·서버 그래픽카드 이름)는 기본 보기 검사에 나오지 않아 이 단계에서 표지를 달지 않는다.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTextDumpModel.cs` (+ `.meta`)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/UiTextDumpModelTests.cs` (+ `.meta`)
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Localize/UiTextDump.cs` (+ `.meta`)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Localize/LocBootstrap.cs` (`-uilang`)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` (머리 주석·글 쏟기·`-mappingwindow`)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` (`-mappingwindow` 설치)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs`·`SoundTabController.cs`·`JarvisTabController.Lists.cs`, `GUI/CharacterUi/CharacterCardController.cs`, `GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs` (사용자 데이터 표지)

- [ ] **Step 1: 실패하는 테스트 작성**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/UiTextDumpModelTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Layout/UiTextDumpModelTests.cs
// 화면 글 모음(UiTextDumpModel, 스펙 2026-10-16 character-app-ui §10-1) — 검사기 입력 꼴, 같은 글 한 번, 빈 글·서식 태그 걷기, 분류 누락 줄, JSON 이스케이프.
// EN: The on-screen text collector — checker input shape, dedupe, tag stripping, unclassified rows and JSON escaping.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;

namespace OpenMascotAI.Layout.Tests
{
    public class UiTextDumpModelTests
    {
        [Test]
        public void Add_DedupesPerLangAndPlace_AndDropsBlanks()
        {
            var m = new UiTextDumpModel();
            Assert.That(m.Add("ko", "settings/Menu", "캐릭터"), Is.True);
            Assert.That(m.Add("ko", "settings/Menu", " 캐릭터 "), Is.False, "앞뒤 공백만 다르면 같은 글");
            Assert.That(m.Add("en", "settings/Menu", "캐릭터"), Is.True, "언어가 다르면 따로");
            Assert.That(m.Add("ko", "log", "캐릭터"), Is.True, "자리가 다르면 따로");
            Assert.That(m.Add("ko", "log", "   "), Is.False);
            Assert.That(m.Add("ko", "log", null), Is.False);
            Assert.That(m.Count, Is.EqualTo(3));
        }

        [Test]
        public void StripTags_RemovesRichText()
        {
            Assert.That(UiTextDumpModel.StripTags("<b>서버가 꺼져 있어요</b>\n<color=#888>할 일</color>"), Is.EqualTo("서버가 꺼져 있어요\n할 일"));
            Assert.That(UiTextDumpModel.StripTags(null), Is.EqualTo(""));
        }

        [Test]
        public void ToJson_IsTheCheckerInputShape()
        {
            var m = new UiTextDumpModel();
            m.Add("ko", "tray", "설정");
            m.AddUnclassified("ko", "settings/Jarvis", "Card/Toggle_새 줄");
            m.AddUnclassified("ko", "settings/Jarvis", "Card/Toggle_새 줄");   // 같은 줄은 한 번
            Assert.That(m.ToJson(), Is.EqualTo(
                "[\n" +
                "  {\"lang\": \"ko\", \"where\": \"tray\", \"text\": \"설정\"},\n" +
                "  {\"lang\": \"ko\", \"where\": \"settings/Jarvis\", \"text\": \"\", \"unclassified\": \"Card/Toggle_새 줄\"}\n" +
                "]\n"));
        }

        [Test]
        public void ToJson_EscapesQuotesBackslashesAndControls()
        {
            var m = new UiTextDumpModel();
            m.Add("en", "x", "say \"hi\"\\path\nnext\ttab" + (char)1);
            var json = m.ToJson();
            StringAssert.Contains("say \\\"hi\\\"\\\\path\\nnext\\ttab", json);
            StringAssert.Contains("\\" + "u0001", json);
            Assert.That(new UiTextDumpModel().ToJson(), Is.EqualTo("[\n]\n"), "빈 모음");
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/UiTextDumpModelTests.cs.meta`

```text
fileFormatVersion: 2
guid: 9b956745575148e6b87d61b71c1649f3
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c1unity\c1unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.UiTextDumpModelTests", "-testResults", "$Proj\Logs\c1_t7_red.xml", "-logFile", "$Proj\Logs\c1_t7_red.log")
Show-CompileErrors "$Proj\Logs\c1_t7_red.log"
```

Expected: 컴파일 실패 — `error CS0246: The type or namespace name 'UiTextDumpModel' could not be found`, 결과 XML 없음.

- [ ] **Step 3: 글 모음(순수)과 글 쏟기**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTextDumpModel.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Layout/UiTextDumpModel.cs
// 화면 글 모음(순수, 스펙 2026-10-16 character-app-ui §10-1) — 금지어 검사기 scripts/ui/check_simple_view.py의 입력 형식
// [{"lang", "where", "text"}]로 모은다(같은 언어·자리·글은 한 번만, 빈 글은 뺀다). 단계 표지가 없는 설정 줄은 text를 비우고
// "unclassified"에 "카드/행"을 적는다(검사기는 빈 글을 건너뛰고, 수집 실행은 그 칸으로 분류 누락을 센다). 서식 태그(<b>·<color>…)는 걷는다.
// 쓰는 곳: GUI/Localize/UiTextDump(실빌드 -uitextdump, 나)·Tests/EditMode/UiText(순수 모델 글 내보내기, 가).
// EN: Pure collector of on-screen text in the checker's [{lang, where, text}] format (deduplicated, blanks dropped, rich-text tags
//     stripped); unclassified settings rows go in as empty text with an "unclassified" field. Used by the -uitextdump runtime dump
//     and the pure-model EditMode dump.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenMascotAI.Layout
{
    /// <summary>화면 글 모음 — 검사기 입력 JSON을 만든다(순수, EditMode UiTextDumpModelTests).</summary>
    public sealed class UiTextDumpModel
    {
        /// <summary>항목 하나.</summary>
        public readonly struct Item
        {
            /// <summary>"ko"·"en".</summary>
            public readonly string Lang;
            /// <summary>어디서(예: "settings/Menu", "log", "tray").</summary>
            public readonly string Where;
            /// <summary>화면 글(분류 누락 항목은 "").</summary>
            public readonly string Text;
            /// <summary>단계 표지가 없는 설정 줄 "카드/행"(그 밖에는 null).</summary>
            public readonly string Unclassified;

            /// <summary>필드를 그대로 채운다.</summary>
            public Item(string lang, string where, string text, string unclassified)
            {
                Lang = lang; Where = where; Text = text; Unclassified = unclassified;
            }
        }

        static readonly Regex RichTextTag = new Regex("<[^>]+>");
        readonly List<Item> _items = new List<Item>();
        readonly HashSet<string> _seen = new HashSet<string>();

        /// <summary>모은 항목 수.</summary>
        public int Count => _items.Count;
        /// <summary>모은 항목(넣은 순서).</summary>
        public IReadOnlyList<Item> Items => _items;

        /// <summary>글 하나를 넣는다 — 서식 태그를 걷고 앞뒤 공백을 지운 뒤 비었으면 버리고, 같은 언어·자리·글이 이미 있으면 버린다. 넣었으면 true.</summary>
        public bool Add(string lang, string where, string text)
        {
            var clean = StripTags(text);
            if (clean.Length == 0) return false;
            if (!_seen.Add("t|" + lang + "|" + where + "|" + clean)) return false;
            _items.Add(new Item(lang ?? "", where ?? "", clean, null));
            return true;
        }

        /// <summary>단계 표지가 없는 설정 줄을 넣는다(text "", unclassified = row). 같은 줄은 한 번만. 넣었으면 true.</summary>
        public bool AddUnclassified(string lang, string where, string row)
        {
            if (string.IsNullOrEmpty(row)) return false;
            if (!_seen.Add("u|" + lang + "|" + where + "|" + row)) return false;
            _items.Add(new Item(lang ?? "", where ?? "", "", row));
            return true;
        }

        /// <summary>서식 태그(&lt;b&gt;·&lt;color=…&gt;·&lt;link&gt; 등)를 걷고 앞뒤 공백을 지운다. null이면 "".</summary>
        public static string StripTags(string text)
            => string.IsNullOrEmpty(text) ? "" : RichTextTag.Replace(text, "").Trim();

        /// <summary>검사기 입력 JSON(UTF-8로 쓴다) — 항목마다 한 줄, 넣은 순서.</summary>
        public string ToJson()
        {
            var sb = new StringBuilder();
            sb.Append("[\n");
            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                sb.Append("  {\"lang\": ");
                AppendString(sb, it.Lang);
                sb.Append(", \"where\": ");
                AppendString(sb, it.Where);
                sb.Append(", \"text\": ");
                AppendString(sb, it.Text);
                if (it.Unclassified != null)
                {
                    sb.Append(", \"unclassified\": ");
                    AppendString(sb, it.Unclassified);
                }
                sb.Append(i + 1 < _items.Count ? "},\n" : "}\n");
            }
            sb.Append("]\n");
            return sb.ToString();
        }

        /// <summary>JSON 글자열 — 따옴표·역슬래시·줄바꿈·탭·제어 문자를 이스케이프한다(한국어 등은 그대로).</summary>
        static void AppendString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s ?? "")
            {
                switch (c)
                {
                    case '"': sb.Append('\\').Append('"'); break;
                    case '\\': sb.Append('\\').Append('\\'); break;
                    case '\n': sb.Append('\\').Append('n'); break;
                    case '\r': sb.Append('\\').Append('r'); break;
                    case '\t': sb.Append('\\').Append('t'); break;
                    default:
                        if (c < ' ') sb.Append('\\').Append('u').Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTextDumpModel.cs.meta`

```text
fileFormatVersion: 2
guid: 494cda791a9e4420afb1302dc686497e
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Localize/UiTextDump.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/Localize/UiTextDump.cs
// 실빌드 글 쏟기(스펙 2026-10-16 character-app-ui §10-1 나, 명령행 -uitextdump <파일> 전용) — 무인 촬영 인자(-settingstab·-logwindow·-mappingwindow)가 항목을
// 보여 줄 때마다 그 창 아래 지금 켜진 글(TMP — 서식 태그를 걷은 원문 통째, 말줄임으로 잘린 글도 끝까지)·드롭다운의 모든 선택지·입력칸 빈칸 안내 글을 모아
// 금지어 검사기 입력([{"lang","where","text"}], Layout/UiTextDumpModel)으로 파일에 다시 쓴다. 입력칸에 든 글(사용자 입력)과 표지(UiTextRole — 사용자 데이터·
// '▸ 자세히'·풍선 도움말) 아래 글은 모으지 않는다. 설정 페이지는 단계 표지가 없는 줄도 함께 적는다(SettingsViewFilter.UnclassifiedRows).
// 인자가 없으면 아무것도 하지 않는다 — 평소 비용 0. 쏟은 파일은 스크래치에만 둔다(커밋하지 않는다). 메인스레드 전용.
// EN: -uitextdump runtime dump of visible text (rich-text stripped), dropdown options and placeholders under a shown window, in the
//     simple-view checker format; skips typed input and UiTextRole-marked subtrees; settings pages also record unclassified rows.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;

namespace OpenMascotAI.GUI.Localize
{
    /// <summary>-uitextdump 글 쏟기 — 보이는 글을 모아 검사기 입력 파일로 쓴다(인자가 없으면 무동작).</summary>
    public static class UiTextDump
    {
        /// <summary>쓸 파일(-uitextdump 값). 인자가 없으면 null.</summary>
        public static readonly string FilePath = UiDebugArgs.TextDumpPath(Environment.GetCommandLineArgs());

        /// <summary>글 쏟기를 하는가.</summary>
        public static bool Enabled => FilePath != null;

        static readonly UiTextDumpModel s_model = new UiTextDumpModel();

        /// <summary>root 아래 지금 켜진 글·드롭다운 선택지·빈칸 안내 글을 where로 모으고 파일을 다시 쓴다. 무동작이면(인자 없음·root 없음) 그냥 돌아간다.</summary>
        public static void Collect(string where, Transform root)
        {
            if (!Enabled || root == null) return;
            string lang = Loc.Language;
            var typed = new HashSet<TMP_Text>();   // 입력칸에 든 글 — 사용자 입력이라 모으지 않는다
            foreach (var input in root.GetComponentsInChildren<TMP_InputField>(true))
            {
                if (input.textComponent != null) typed.Add(input.textComponent);
                if (!input.gameObject.activeInHierarchy || UiTextRole.IsMarked(input.transform, root)) continue;
                if (input.placeholder is TMP_Text placeholder) s_model.Add(lang, where, placeholder.text);   // 칸이 차 있어도 빈칸 안내 글은 센다
            }
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(false))
            {
                if (!t.enabled || typed.Contains(t) || UiTextRole.IsMarked(t.transform, root)) continue;
                s_model.Add(lang, where, t.text);
            }
            foreach (var dd in root.GetComponentsInChildren<TMP_Dropdown>(false))
            {
                if (UiTextRole.IsMarked(dd.transform, root)) continue;
                foreach (var option in dd.options) s_model.Add(lang, where, option.text);
            }
            Write();
        }

        /// <summary>단계 표지가 없는 설정 줄("페이지/카드/행")을 where에 적고 파일을 다시 쓴다 — 수집 실행이 분류 누락으로 센다.</summary>
        public static void AddUnclassified(string where, IEnumerable<string> rows)
        {
            if (!Enabled || rows == null) return;
            foreach (var row in rows) s_model.AddUnclassified(Loc.Language, where, row);
            Write();
        }

        /// <summary>모은 것 전부를 파일에 다시 쓴다(UTF-8, BOM 없음) — 중간에 앱이 죽어도 그때까지 모은 것이 남는다.</summary>
        static void Write()
        {
            try
            {
                var dir = Path.GetDirectoryName(Path.GetFullPath(FilePath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(FilePath, s_model.ToJson(), new UTF8Encoding(false));
                Debug.Log("[UiTextDump] " + s_model.Count + "개 → " + FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[UiTextDump] 쓰기 실패: " + e.GetType().Name + ": " + e.Message);
            }
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Localize/UiTextDump.cs.meta`

```text
fileFormatVersion: 2
guid: 525786fe4a4c47cf9b9c23be0c15f029
```

- [ ] **Step 4: `-uilang`**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Localize/LocBootstrap.cs` — 머리 주석:

바꾸기 전:
```csharp
// (SaveController)에서 Sync를 부른다. 영어면 Resources/Localization/en.json을 읽어 Loc.Init에 넘긴다.
```
바꾼 뒤:
```csharp
// (SaveController)에서 Sync를 부른다. 영어면 Resources/Localization/en.json을 읽어 Loc.Init에 넘긴다.
// 명령행 -uilang ko|en이 있으면 그 실행에서만 그 언어로 보인다(저장 안 함 — 검사·촬영용, Settings/UiDebugArgs, 스펙 2026-10-16 character-app-ui §10-1).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Localize/LocBootstrap.cs` — 저장한 뒤 그 실행의 언어만 바꾼다:

바꾸기 전:
```csharp
            if (lang != s_failedLanguage) s_failedLanguage = null;   // 저장 언어가 바뀌었으면 실패 기억을 버리고 다시 시도
```
바꾼 뒤:
```csharp
            // 검사·촬영용 -uilang ko|en — 그 실행에서만(위의 첫 실행 저장은 OS 언어 그대로라 이 값이 저장되지 않는다)
            var forced = UiDebugArgs.Language(System.Environment.GetCommandLineArgs());
            if (forced != null) lang = forced;
            if (lang != s_failedLanguage) s_failedLanguage = null;   // 저장 언어가 바뀌었으면 실패 기억을 버리고 다시 시도
```

- [ ] **Step 5: 무인 촬영 인자에 글 쏟기·`-mappingwindow`**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — 머리 주석:

바꾸기 전:
```csharp
// 같은 계열: -locdebug(LocDebugProbe)·-uianimdebug.
// EN: Opt-in command-line flags that open the settings window and walk through the listed tabs (optionally scrolled to
//     the bottom), or open the log window (-logwindow), logging the window's screen rect — for unattended manual screenshots.
```
바꾼 뒤:
```csharp
// -mappingwindow [-mappingwindowdelay <초>] [-mappingwindowsettle <초>]: 같은 꼴로 캐릭터 매핑(표정·모션) 창을 [매핑 편집] 버튼과 같은 길로 열고 사각형을 남긴다.
// -uitextdump <파일>(스펙 2026-10-16 character-app-ui §10-1 나): 위 항목을 보여 줄 때마다 그 창의 보이는 글을 모아 파일에 다시 쓴다(GUI/Localize/UiTextDump —
// "settings/<페이지>"·"settings/chrome"·"log"·"mapping", 설정 페이지는 단계 표지 없는 줄도). 보기는 -uiview simple|advanced, 언어는 -uilang ko|en(둘 다 그 실행에서만).
// 같은 계열: -locdebug(LocDebugProbe)·-uianimdebug.
// EN: Opt-in command-line flags that open the settings window and walk through the listed tabs (by number or name, optionally
//     scrolled), or open the log (-logwindow) or mapping (-mappingwindow) window, logging the window's screen rect for unattended
//     screenshots — and, with -uitextdump, writing the visible text of each shown window for the simple-view check.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — 조각 설명:

바꾸기 전:
```csharp
    /// <summary>UiRuntimeBootstrap의 진단 인자 부분(partial) — -settingstab·-logwindow.</summary>
```
바꾼 뒤:
```csharp
    /// <summary>UiRuntimeBootstrap의 진단 인자 부분(partial) — -settingstab·-logwindow·-mappingwindow·-uitextdump.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — 로그 창 글:

바꾸기 전:
```csharp
            Debug.Log($"[DebugArgs] -logwindow shown rect={ScreenRectOf(logRt)}");
        }
```
바꾼 뒤:
```csharp
            Debug.Log($"[DebugArgs] -logwindow shown rect={ScreenRectOf(logRt)}");
            Localize.UiTextDump.Collect("log", logRt);   // -uitextdump가 있을 때만(대화 내용·대화 목록은 사용자 데이터 표지로 빠진다)
        }

        /// <summary>
        /// 명령행에 -mappingwindow가 있으면 지연 뒤 캐릭터 매핑(표정·모션) 창을 [매핑 편집] 버튼과 같은 길(CharacterCardController.OnOpenMapping — 첫 열기면
        /// 설정 창 옆)로 열고 창 사각형을 로그로 남긴다(-logwindow와 같은 꼴, 스펙 2026-10-16 character-app-ui §10-1 나). 없으면 아무것도 하지 않는다.
        /// </summary>
        static void InstallDebugMappingWindow(GameManager gm, InstallContext ctx)
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-mappingwindow") < 0) return;
            float delay = ArgFloat(args, "-mappingwindowdelay", 8f), settle = ArgFloat(args, "-mappingwindowsettle", 4f);
            var card = ctx.SettingRt != null ? ctx.SettingRt.Find("ContentArea/Menu/Viewport/Content/CharacterCard") : null;
            var buttonTr = card != null ? FindByName(card, "MappingButton") : null;
            var button = buttonTr != null ? buttonTr.GetComponent<Button>() : null;
            if (gm == null || button == null || ctx.MappingRt == null)
            { Debug.LogWarning("[DebugArgs] -mappingwindow — [매핑 편집] 버튼 또는 매핑 창 없음"); return; }
            gm.StartCoroutine(ShowMappingWindow(button, ctx.MappingRt, delay, settle));
        }

        /// <summary>delay초 뒤 [매핑 편집]을 누른 것처럼 창을 열고 settle초 뒤 화면 사각형을 로그로 남긴다(-uitextdump면 창 글도 모은다).</summary>
        static IEnumerator ShowMappingWindow(Button button, RectTransform mappingRt, float delay, float settle)
        {
            yield return new WaitForSecondsRealtime(delay);
            if (button == null) yield break;
            button.onClick.Invoke();
            yield return new WaitForSecondsRealtime(settle);
            Debug.Log($"[DebugArgs] -mappingwindow shown rect={ScreenRectOf(mappingRt)}");
            Localize.UiTextDump.Collect("mapping", mappingRt);   // -uitextdump가 있을 때만
        }

        /// <summary>
        /// -uitextdump — 지금 보이는 설정 페이지의 글을 "settings/&lt;페이지&gt;"로, 창 틀(메뉴·아래 줄·제목)의 글을 "settings/chrome"으로 모으고 단계 표지가 없는 줄을
        /// 함께 적는다(스펙 2026-10-16 character-app-ui §10-1 나). 고급을 끈 보기(-uiview simple)에서는 고급 전용 탭(개발자 도구)을 모으지 않는다 — 기본 화면에 없는
        /// 탭이다(탭 버튼 숨기기는 다음 단계). 인자가 없으면 아무것도 하지 않는다.
        /// </summary>
        static void DumpSettingsPage(RectTransform settingRt)
        {
            if (!Localize.UiTextDump.Enabled || settingRt == null) return;
            var page = ActivePageName(settingRt);
            if (page == null) return;
            bool simple = SettingsViewFilter.Active && !SettingsViewFilter.Advanced;
            if (simple && SettingLevels.TryGetPageLevel(page, out var level) && level != SettingLevel.Basic)
            { Debug.Log("[DebugArgs] -uitextdump — 고급 전용 탭은 기본 보기에서 모으지 않는다: " + page); return; }
            Localize.UiTextDump.Collect("settings/" + page, settingRt.Find("ContentArea/" + page));
            foreach (var chrome in new[] { "NavRail", "BottomBar", "ChromeTitleBar" })
                Localize.UiTextDump.Collect("settings/chrome", settingRt.Find(chrome));
            Localize.UiTextDump.AddUnclassified("settings/" + page, SettingsViewFilter.UnclassifiedRows(settingRt, page));
        }

        /// <summary>지금 보이는 설정 페이지 이름(ContentArea 아래 활성 자식). 없으면 null.</summary>
        static string ActivePageName(RectTransform settingRt)
        {
            var area = settingRt.Find("ContentArea");
            if (area == null) return null;
            foreach (Transform page in area)
                if (page.gameObject.activeInHierarchy) return page.name;
            return null;
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — 설정 탭을 보일 때마다:

바꾸기 전:
```csharp
                Debug.Log($"[DebugArgs] -settingstab {entry} shown rect={ScreenRectOf(settingRt)}");
                yield return new WaitForSecondsRealtime(step);
```
바꾼 뒤:
```csharp
                Debug.Log($"[DebugArgs] -settingstab {entry} shown rect={ScreenRectOf(settingRt)}");
                DumpSettingsPage(settingRt);   // -uitextdump가 있을 때만
                yield return new WaitForSecondsRealtime(step);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — 창을 막 열었으면 여는 애니메이션이 끝난 뒤에 찍는다(계획 검증 때 첫 장만 반쯤 투명해 뒤의 다른 창이 비쳐 찍혔다):

바꾸기 전:
```csharp
                if (settingCtrl == null) yield break;
                settingCtrl.OpenAtTab((int)TabValues[index]);
                yield return null; yield return null;   // 레이아웃·페이지 전환이 반영될 두 프레임
```
바꾼 뒤:
```csharp
                if (settingCtrl == null) yield break;
                bool opening = !settingCtrl.SettingsOpen;
                settingCtrl.OpenAtTab((int)TabValues[index]);
                yield return null; yield return null;   // 레이아웃·페이지 전환이 반영될 두 프레임
                // 창을 막 열었으면 여는 애니메이션(알파·크기 — UiTheme.WindowShowDuration)이 끝난 뒤에 사각형을 남긴다 — 반쯤 투명한 첫 장에
                // 뒤의 다른 창이 비쳐 찍히고 사각형도 작게 나오지 않게(2026-10-16 계획 검증)
                if (opening) yield return new WaitForSecondsRealtime(Layout.UiTheme.WindowShowDuration + 0.25f);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — `-mappingwindow` 설치:

바꾸기 전:
```csharp
            InstallDebugLogWindow(gm, ctx);   // -logwindow — 로그 창 스크린샷 무인 촬영용(인자 없으면 무동작)
```
바꾼 뒤:
```csharp
            InstallDebugLogWindow(gm, ctx);   // -logwindow — 로그 창 스크린샷 무인 촬영용(인자 없으면 무동작)
            InstallDebugMappingWindow(gm, ctx);   // -mappingwindow — 매핑(표정·모션) 창 무인 촬영·글 쏟기용(인자 없으면 무동작)
```

- [ ] **Step 6: 사용자 데이터 표지**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs` — 마이크 드롭다운:

바꾸기 전:
```csharp
            AddDropdownText(Pick(dd, (int)UISettingEnums.DropDownEnum.MicDevice, "MicDevice"),
                () => S.voice.micDevice, v => { if (!string.IsNullOrEmpty(v)) S.voice.micDevice = v; });
```
바꾼 뒤:
```csharp
            var micDropdown = Pick(dd, (int)UISettingEnums.DropDownEnum.MicDevice, "MicDevice");
            MarkUserData(micDropdown);   // 장치 이름은 사용자 데이터 — 글 쏟기(-uitextdump)가 건너뛴다(스펙 2026-10-16 §10-1)
            AddDropdownText(micDropdown,
                () => S.voice.micDevice, v => { if (!string.IsNullOrEmpty(v)) S.voice.micDevice = v; });
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs` — 표시 모니터 드롭다운:

바꾸기 전:
```csharp
            _monitorDropdown = Pick(dd, (int)UISettingEnums.DropDownEnum.TargetMonitor, "TargetMonitor");
```
바꾼 뒤:
```csharp
            _monitorDropdown = Pick(dd, (int)UISettingEnums.DropDownEnum.TargetMonitor, "TargetMonitor");
            MarkUserData(_monitorDropdown);   // 모니터 이름은 사용자 데이터(장치 이름)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs` — 표지 도우미:

바꾸기 전:
```csharp
        /// <summary>설정창 열기/취소/부팅 공통: 저장 상태 → 위젯·미리보기 전체 동기화.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>사용자 데이터(장치·모니터 이름) 드롭다운 표지 — 기본 화면 글 쏟기(-uitextdump)가 그 선택지를 모으지 않는다(스펙 2026-10-16 §10-1).</summary>
        static void MarkUserData(Component c)
        {
            if (c != null) UiTextRole.Mark(c.gameObject, UiTextRole.Kind.UserData);
        }

        /// <summary>설정창 열기/취소/부팅 공통: 저장 상태 → 위젯·미리보기 전체 동기화.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SoundTabController.cs` — 출력 장치 드롭다운:

바꾸기 전:
```csharp
            _deviceDropdown = ddRow.GetComponentInChildren<TMP_Dropdown>(true);
```
바꾼 뒤:
```csharp
            _deviceDropdown = ddRow.GetComponentInChildren<TMP_Dropdown>(true);
            if (_deviceDropdown != null) Widgets.UiTextRole.Mark(_deviceDropdown.gameObject, Widgets.UiTextRole.Kind.UserData);   // 장치 이름 = 사용자 데이터(글 쏟기가 건너뛴다)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — 캐릭터 고르기 드롭다운:

바꾸기 전:
```csharp
            _select.onValueChanged.AddListener(OnSelect);
```
바꾼 뒤:
```csharp
            _select.onValueChanged.AddListener(OnSelect);
            Widgets.UiTextRole.Mark(_select.gameObject, Widgets.UiTextRole.Kind.UserData);   // 캐릭터 이름 = 사용자 데이터(글 쏟기가 건너뛴다, 스펙 2026-10-16 §10-1)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.Lists.cs` — 예약·메모 줄 글:

바꾸기 전:
```csharp
            var rt = ListRow(section, row.Text);
            var btn = rt.Find(JarvisTabNames.Button)?.GetComponent<Button>();
```
바꾼 뒤:
```csharp
            var rt = ListRow(section, row.Text);
            var label = LabelOf(rt);
            if (label != null) Widgets.UiTextRole.Mark(label.gameObject, Widgets.UiTextRole.Kind.UserData);   // 예약·메모 내용 = 사용자 데이터(글 쏟기가 건너뛴다)
            var btn = rt.Find(JarvisTabNames.Button)?.GetComponent<Button>();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs` — 대화 기록 창:

바꾸기 전:
```csharp
            else Debug.LogWarning("[UiBootstrap] LogPanel/" + LogController.SessionPaneName + " 미발견 (LogSessionPaneBaker 재실행 필요) — 대화 목록 배선 생략");
        }
```
바꾼 뒤:
```csharp
            else Debug.LogWarning("[UiBootstrap] LogPanel/" + LogController.SessionPaneName + " 미발견 (LogSessionPaneBaker 재실행 필요) — 대화 목록 배선 생략");

            // 대화 내용·대화 제목은 사용자 데이터 — 기본 화면 글 쏟기(-uitextdump)가 건너뛴다(스펙 2026-10-16 character-app-ui §10-1)
            if (content != null) Widgets.UiTextRole.Mark(content.gameObject, Widgets.UiTextRole.Kind.UserData);
            var sessionList = paneTr != null ? paneTr.Find("SessionScroll/Viewport") : null;
            if (sessionList != null) Widgets.UiTextRole.Mark(sessionList.gameObject, Widgets.UiTextRole.Kind.UserData);
        }
```

- [ ] **Step 7: 테스트가 통과하는지 확인(컴파일 포함)**

```powershell
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.UiTextDumpModelTests", "-testResults", "$Proj\Logs\c1_t7.xml", "-logFile", "$Proj\Logs\c1_t7.log")
Read-TestRun "$Proj\Logs\c1_t7.xml"
Show-CompileErrors "$Proj\Logs\c1_t7.log"
```

Expected: `total=4 passed=4 failed=0`, `error CS` 없음. 글 쏟기의 실제 결과는 Task 10에서 본다.

- [ ] **Step 8: 번역 게이트(새 화면 문구 없음 확인)**

Run(저장소 루트, `PYTHONIOENCODING=utf-8`): `$PY scripts/i18n/i18n_scan.py missing client` → Expected: `[]`
Run: `$PY -m pytest scripts/i18n -q -p no:cacheprovider` → Expected: `44 passed`(이 Task의 한국어는 로그·주석뿐이다)

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTextDumpModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTextDumpModel.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Layout/UiTextDumpModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/UiTextDumpModelTests.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Localize/UiTextDump.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Localize/UiTextDump.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Localize/LocBootstrap.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SoundTabController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.Lists.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs
git commit -m "feat(client): 실빌드 글 쏟기 -uitextdump(보이는 TMP 글·드롭다운 선택지·빈칸 안내 글을 검사기 입력 꼴로 — settings/<페이지>·settings/chrome·log·mapping, 설정 페이지는 단계 표지 없는 줄도, 기본 보기에서는 고급 전용 탭 뺌)·-uilang(그 실행에서만)·-mappingwindow, 사용자 데이터 표지(캐릭터·장치·모니터 드롭다운, 자비스 예약·메모 줄, 대화 기록 창 대화 내용·목록) — Layout/UiTextDumpModel(EditMode) — 스펙 2026-10-16 character-app-ui §10-1 나

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 8: (가) 순수 모델 글 내보내기 — 새 테스트 어셈블리 `OpenMascotAI.UiText.Tests`

스펙 §10-1 (가): 엔진을 쓰지 않는 모델이 화면에 내는 문구를 빌드 없이 모은다 — 트레이·우클릭 메뉴(`TrayMenuModel.Build`에 빈 동작, 남은 시간 붙은 문구와 켜고 끈 뒤의 안내 포함), 시작 화면(단계·실패 사유별·버튼·대기), 업데이트 창·탭, 하단 줄, 상태등·트레이 풍선, 버전 꼬리, 접속 코드 안내, 대화 실패·새 대화·캡처·단축키 안내, 설정 창 폴백 안내·숨긴 값 알림 이름. 한국어와 영어(`Loc.Init("en", 번역표)`) 두 번. 순수 어셈블리(`Layout`·`Intro`·`Server.Protocol`·`Settings`·`Localization`)만 참조하는 테스트 어셈블리 하나. 이 테스트는 **모으기만** 한다(검사는 파이썬 `scripts/ui/check_simple_view.py` — 이 단계는 기준치를 잰다, Task 11). 쓰는 곳은 환경 변수 `OMA_UITEXT_DIR`(없으면 시스템 임시 폴더의 `OpenMascotAI_UiText`), 파일 `pure.json` — 커밋하지 않는다. 시작 화면의 원인별 11칸(C3)처럼 새 문구 모델이 생기면 그 단계가 여기에 더한다.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Tests/EditMode/UiText.meta` (폴더)
- Create: `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/OpenMascotAI.UiText.Tests.asmdef` (+ `.meta`)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` (+ `.meta`)

- [ ] **Step 1: 테스트 어셈블리**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText.meta`

```text
fileFormatVersion: 2
guid: 1165366dc15c4535aa6077a5e62d7551
folderAsset: yes
DefaultImporter:
  externalObjects: {}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/OpenMascotAI.UiText.Tests.asmdef`

```json
{
    "name": "OpenMascotAI.UiText.Tests",
    "rootNamespace": "OpenMascotAI.UiText.Tests",
    "references": [
        "UnityEngine.TestRunner",
        "UnityEditor.TestRunner",
        "OpenMascotAI.Layout",
        "OpenMascotAI.Intro",
        "OpenMascotAI.Server.Protocol",
        "OpenMascotAI.Settings",
        "OpenMascotAI.Localization"
    ],
    "includePlatforms": [
        "Editor"
    ],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": true,
    "precompiledReferences": [
        "nunit.framework.dll"
    ],
    "autoReferenced": false,
    "defineConstraints": [
        "UNITY_INCLUDE_TESTS"
    ],
    "versionDefines": [],
    "noEngineReferences": false
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/OpenMascotAI.UiText.Tests.asmdef.meta`

```text
fileFormatVersion: 2
guid: 8648190722d044fba03ec66b7e2a4d07
AssemblyDefinitionImporter:
  externalObjects: {}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
```

(`.meta`의 `userData: ` 등 끝의 빈칸 하나는 Unity가 쓰는 그대로다 — 지워도 Unity가 다시 쓴다.)

- [ ] **Step 2: 글 내보내기 테스트**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/UiText/PureUiTextDumpTests.cs
// 순수 모델 글 내보내기(스펙 2026-10-16 character-app-ui §10-1 가) — 빌드 없이, 엔진을 쓰지 않는 모델이 화면에 내는 문구를 한국어·영어(Loc.Init("en", 번역표))로
// 모아 금지어 검사기 입력 파일(pure.json)로 쓴다: 트레이·우클릭 메뉴, 시작 화면(단계·실패·버튼), 업데이트 창·탭, 하단 줄, 상태등·트레이 풍선, 버전 꼬리,
// 접속 코드 안내, 대화 실패·새 대화·캡처·단축키 안내, 설정 창 폴백 안내·숨긴 값 알림 이름. 이 테스트는 모으기만 한다(검사는 파이썬 검사기 —
// 이 단계는 기준치를 잰다). 쓰는 곳: 환경 변수 OMA_UITEXT_DIR(없으면 시스템 임시 폴더의 OpenMascotAI_UiText). 쏟은 파일은 커밋하지 않는다.
//   python scripts/ui/check_simple_view.py <폴더>/pure.json
// 새 화면 문구 모델을 만들면 여기에도 더한다(모델의 문구가 바뀌면 이 파일은 그대로 새 문구를 모은다).
// EN: Pure-model text export for the simple-view checker (ko + en) — tray, intro, update, footer, status lights, version tail,
//     access-code hints, chat/new-conversation/capture/hotkey notices and settings notices; collection only.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Intro;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Server.Protocol;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.UiText.Tests
{
    public class PureUiTextDumpTests
    {
        [TearDown]
        public void TearDown() => Loc.ResetForTests();

        /// <summary>쏟을 폴더 — OMA_UITEXT_DIR, 없으면 시스템 임시 폴더 아래 OpenMascotAI_UiText.</summary>
        static string OutDir()
        {
            var dir = Environment.GetEnvironmentVariable("OMA_UITEXT_DIR");
            return string.IsNullOrEmpty(dir) ? Path.Combine(Path.GetTempPath(), "OpenMascotAI_UiText") : dir;
        }

        [Test]
        public void DumpPureModelTexts_KoreanAndEnglish()
        {
            var model = new UiTextDumpModel();
            Loc.ResetForTests();
            Collect(model, Loc.Korean);
            int korean = model.Count;
            var table = File.ReadAllText(Path.Combine(Application.dataPath, "Resources", "Localization", "en.json"));
            Assert.That(Loc.Init(Loc.English, table), Is.True, "영어 번역표(Resources/Localization/en.json)를 읽지 못했다");
            Collect(model, Loc.English);

            Directory.CreateDirectory(OutDir());
            var path = Path.Combine(OutDir(), "pure.json");
            File.WriteAllText(path, model.ToJson(), new System.Text.UTF8Encoding(false));
            Debug.Log("[UiTextDump] pure " + model.Count + " → " + path);   // 배치 실행의 -logFile에 남는다(TestContext.Progress는 남지 않는다)

            Assert.That(korean, Is.GreaterThan(120), "한국어 문구를 거의 못 모았다 — 모으는 목록 확인");
            Assert.That(model.Count - korean, Is.GreaterThan(120), "영어 문구를 거의 못 모았다");
            var wheres = model.Items.Select(i => i.Where).Distinct().ToList();
            Assert.That(wheres, Is.SupersetOf(new[] { "tray", "intro", "update", "footer", "status", "version", "access", "chat", "hotkey", "settings" }));
        }

        /// <summary>지금 언어(Loc)로 모델 문구를 모은다.</summary>
        static void Collect(UiTextDumpModel m, string lang)
        {
            void Add(string where, string text) => m.Add(lang, where, text);

            // ── 트레이·우클릭 메뉴(같은 표) — 남은 시간이 붙은 문구와 켜고 끈 뒤의 안내 포함 ──
            foreach (var item in TrayMenuModel.Build(DummyTrayActions()))
                if (item.Kind != TrayItemKind.Separator) Add("tray", item.Label);
            foreach (var minutes in TrayMenuModel.SnoozeOptions)
            {
                Add("tray", TrayMenuModel.SnoozeLabel(minutes, 12));
                Add("tray", TrayMenuModel.SnoozeNotice(minutes, true));
                Add("tray", TrayMenuModel.SnoozeNotice(minutes, false));
            }

            // ── 시작 화면 — 단계 문구·실패(사유별)·버튼·대기 ──
            foreach (IntroStep step in Enum.GetValues(typeof(IntroStep))) Add("intro", IntroFlowModel.StatusText(step));
            foreach (IntroFailure failure in Enum.GetValues(typeof(IntroFailure)))
            {
                if (failure == IntroFailure.None) continue;
                Add("intro", IntroFlowModel.FailureText(failure));
                Add("intro", IntroFlowModel.ContinueLabel(failure));
                Add("intro", IntroFlowModel.CountdownLabel(IntroFlowModel.ContinueLabel(failure), 27));
                foreach (DownloadFailureKind kind in Enum.GetValues(typeof(DownloadFailureKind)))
                    Add("intro", IntroFlowModel.FailureText(failure, kind));
            }
            Add("intro", IntroFlowModel.WarmingUpText(27));
            Add("intro", IntroFlowModel.WarmingUpSkipLabel);
            Add("intro", IntroFlowModel.AppFolderNotWritableNotice);

            // ── 업데이트 창(시작 화면)·업데이트 탭 ──
            Add("update", UpdateFlowModel.PromptText("1.2.3", "v1.3.0"));
            Add("update", UpdateFlowModel.UnverifiedPromptText);
            Add("update", UpdateFlowModel.InstallAnywayLabel);
            Add("update", UpdateFlowModel.NotesLabel);
            Add("update", UpdateFlowModel.UpdateNowLabel);
            Add("update", UpdateFlowModel.LaterLabel);
            Add("update", UpdateFlowModel.DownloadLabel);
            Add("update", UpdateFlowModel.DownloadingStatus("v1.3.0"));
            Add("update", UpdateFlowModel.VerifyingStatus);
            Add("update", UpdateFlowModel.ExtractingStatus);
            Add("update", UpdateFlowModel.RestartingStatus);
            Add("update", UpdateTabModel.CheckingText);
            Add("update", UpdateTabModel.Evaluate("1.2.3", "v1.3.0", null).LatestText);
            Add("update", UpdateTabModel.Evaluate("1.3.0", "v1.3.0", null).LatestText);
            Add("update", UpdateTabModel.Evaluate("1.2.3", "v-weird", null).LatestText);
            Add("update", UpdateTabModel.Evaluate("1.2.3", null, null).LatestText);
            // 업데이트 확인기(Intro/UpdateChecker)가 넘기는 실패 사유의 꼴 그대로 — 원문(응답 코드)이 기본 화면에 나오는 지금 모양을 센다
            Add("update", UpdateTabModel.Evaluate("1.2.3", null, Loc.F("API 실패: {0} {1}", 404, "HTTP/1.1 404 Not Found")).LatestText);

            // ── 설정 창 하단 줄 ──
            foreach (SettingsFooterStatus status in Enum.GetValues(typeof(SettingsFooterStatus))) Add("footer", SettingsFooterModel.StatusText(status));

            // ── 상태등 풍선·트레이 아이콘 풍선 ──
            foreach (var on in new[] { true, false })
            {
                Add("status", StatusLightLabels.RealTalk(on));
                Add("status", StatusLightLabels.Think(on));
                Add("status", StatusLightLabels.Jarvis(on));
            }
            foreach (ServerLink link in Enum.GetValues(typeof(ServerLink)))
            {
                Add("status", StatusLightLabels.Server(link));
                Add("status", StatusLightLabels.TrayTooltip(AppInfo.DisplayName, link));
            }
            foreach (VadLightReason reason in Enum.GetValues(typeof(VadLightReason))) Add("status", StatusLightLabels.Vad(reason));
            Add("status", StatusLightLabels.Throttled(30));
            Add("status", StatusLightLabels.QuietLine);
            Add("status", StatusLightLabels.DndLine(true, 12, false, false));
            Add("status", StatusLightLabels.DndLine(false, 0, true, false));
            Add("status", StatusLightLabels.DndLine(false, 0, false, true));
            Add("status", StatusLightLabels.HotkeyFailLine(2));
            var outbound = OutboundStatus.Parse("{\"llm_mode\":\"api\",\"api_preset\":\"openai\",\"web_tools\":true}");
            Add("status", outbound.LightLine());
            Add("status", OutboundStatus.Parse("{\"llm_mode\":\"local\",\"web_tools\":false}").LightLine());
            Add("status", OutboundStatus.BadgeText);
            Add("status", outbound.StatusTail());

            // ── 서버 연결 상태 줄 버전 꼬리·불일치 말풍선 ──
            foreach (VersionCompatLevel level in Enum.GetValues(typeof(VersionCompatLevel)))
            {
                Add("version", VersionCompat.StatusSuffix(level, "1.2.0", "1.3.0"));
                Add("version", VersionCompat.StatusSuffix(level, "1.3.0", "1.2.0"));
            }
            Add("version", VersionCompat.MismatchNotice("1.2.0", "1.3.0"));
            Add("version", VersionCompat.MismatchNotice("1.3.0", "1.2.0"));

            // ── 접속 코드 안내·상태 ──
            Add("access", AccessTokenRules.DefaultHint);
            Add("access", AccessTokenRules.FormatHint);
            foreach (AccessVerdict verdict in Enum.GetValues(typeof(AccessVerdict))) Add("access", AccessProbe.StatusText(verdict));
            Add("access", AccessProbe.Notice);

            // ── 대화 실패·새 대화 ──
            Add("chat", ChatTurnNotices.Thinking);
            Add("chat", ChatTurnNotices.ServerError(""));
            Add("chat", ChatTurnNotices.ServerError("model not loaded"));
            foreach (NewConversationOutcome outcome in Enum.GetValues(typeof(NewConversationOutcome))) Add("chat", NewConversationRequest.Notice(outcome));
            Add("chat", NewConversationRequest.AlreadyPendingNotice);
            Add("chat", Loc.T(NewConversationRequest.ConfirmTitle));
            Add("chat", Loc.T(NewConversationRequest.ConfirmBody));
            Add("chat", Loc.T(NewConversationRequest.ConfirmOk));
            Add("chat", Loc.T(NewConversationRequest.ConfirmCancel));

            // ── 캡처·단축키 안내 ──
            foreach (CaptureHotkeyVerdict verdict in Enum.GetValues(typeof(CaptureHotkeyVerdict))) Add("hotkey", CaptureHotkeyRules.NoticeText(verdict));
            Add("hotkey", CaptureHotkeyRules.RegisterFailedText(new List<(string, int)> { ("Shift+Pause", CaptureHotkeyRules.ErrorHotkeyAlreadyRegistered) }));
            Add("hotkey", CaptureHotkeyRules.RegisterFailedText(new List<(string, int)> { ("Ctrl+Alt+M", 5) }));

            // ── 설정 창 — 폴백 안내·숨긴 값 알림 이름(SettingLevels) ──
            Add("settings", Loc.T(SettingsService.FallbackSessionNotice));
            foreach (var e in SettingLevels.All)
                if (e.NoticeName != null) Add("settings", Loc.T(e.NoticeName));
        }

        /// <summary>트레이 표를 만들 빈 동작 — 모든 칸을 채워야 Build가 받는다(Layout TrayMenuModelTests.DummyActions와 같다).</summary>
        static TrayMenuActions DummyTrayActions() => new TrayMenuActions
        {
            OpenSettings = () => { }, OpenLogs = () => { }, ToggleMascot = () => { }, CenterMascot = () => { },
            ResetPlacement = () => { },
            StartNewConversation = () => { },
            ToggleQuiet = () => { }, QuietOn = () => false,
            CaptureScreen = () => { },
            ToggleSnooze = _ => { }, SnoozeRemaining = _ => 0,
            ToggleMic = () => { }, ToggleRealTalk = () => { }, ToggleThink = () => { },
            ToggleJarvis = () => { },
            ToggleDockLeft = () => { },
            OpenLock = () => { },
            OpenGuide = () => { }, OpenAbout = () => { }, OpenPassword = () => { },
            ResetSettings = () => { }, OpenUpdate = () => { },
            Restart = () => { }, Quit = () => { },
            MicOn = () => true, RealTalkOn = () => false, ThinkOn = () => false,
            MascotVisible = () => true,
            JarvisOn = () => false,
            DockLeft = () => false,
        };
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs.meta`

```text
fileFormatVersion: 2
guid: 90c73944fc114afaa2d7b576282afd7e
```

- [ ] **Step 3: 돌려서 모으기**

```powershell
. "<스크래치>\c1unity\c1unity.ps1"
Sync-Scratch
$env:OMA_UITEXT_DIR = "<스크래치>\c1dump"
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c1_t8.xml", "-logFile", "$Proj\Logs\c1_t8.log")
Remove-Item Env:OMA_UITEXT_DIR
Read-TestRun "$Proj\Logs\c1_t8.xml"
Show-CompileErrors "$Proj\Logs\c1_t8.log"
Select-String -Path "$Proj\Logs\c1_t8.log" -Pattern "\[UiTextDump\] pure"
```

Expected: `total=1 passed=1 failed=0`, `error CS` 없음, 로그에 `[UiTextDump] pure <N> → <스크래치>\c1dump\pure.json`(N은 300 안팎 — 한국어·영어 각 120개 넘게). (`Start-Process`로 띄운 Unity는 이 셸의 환경 변수를 물려받는다.)

Run(저장소 루트): `$PY scripts/ui/check_simple_view.py "<스크래치>\c1dump\pure.json"`
Expected: 종료 코드 1(위반 있음 — 이 단계는 기준치를 잰다), 마지막 줄 `검사 N개 · 위반 M건`. M과 위반을 `where`·규칙별로 센 표는 Task 11에서 보고한다.

- [ ] **Step 4: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Tests/EditMode/UiText.meta OpenMascotAI_Client/Assets/Tests/EditMode/UiText/OpenMascotAI.UiText.Tests.asmdef OpenMascotAI_Client/Assets/Tests/EditMode/UiText/OpenMascotAI.UiText.Tests.asmdef.meta OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs.meta
git commit -m "test(client): 순수 모델 글 내보내기(가) — 새 EditMode 어셈블리 OpenMascotAI.UiText.Tests가 트레이·시작 화면·업데이트·하단 줄·상태등·버전 꼬리·접속 코드·대화·캡처·단축키·설정 창 문구를 한국어·영어로 모아 금지어 검사기 입력(pure.json, OMA_UITEXT_DIR)으로 쓴다 — 모으기만, 검사는 scripts/ui/check_simple_view.py — 스펙 2026-10-16 character-app-ui §10-1 가

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 9: (다) 정적 게이트 `scripts/ui/check_client_copy.py` — 기준치 모드

스펙 §10-1 (다): 빌드 없이 번역표(`en.json`)와 C# 원문·씬 글자(`scripts/i18n/i18n_scan.py`가 모으는 그대로)를 읽어 ① 금지어(terms.json — 한국어 원문과 영어 번역) ② 옛 화면 이름(기타 탭·사운드 탭·음성 탭·서버 탭·로그 창·로그창·매핑·가이드·About me·서버 관리 창·서버 관리 화면·서버 관리 패널·모니터링 탭·LLM 탭·라이브러리 탭·접속 토큰·조용한 모드·30분 조용히·마스코트 표시·즉시 적용·클라이언트) ③ 해요체('…니다'로 끝나는 문장)를 본다. 화면 문구 = 캐릭터 앱 번역표 키(나온 파일들과 함께)와 그 영어 + 표에 없는 한국어 전용 글 둘(도움말 요약본 `GUI/Guide/GuideViewer.Sections.cs` — 설명서 말투라 ③ 밖, `+`로 이은 리터럴은 하나로 / 자비스 도구 결과 `JarvisHost/JarvisHost.Tools.cs`의 '도구 결과' 주석 줄 — 모델이 사용자에게 옮겨 말하는 글이라 ②만, 스펙 §3-3). 말풍선 대사(`Live2D/ActionManager.cs`에서만 나오는 문구)는 통째로 뺀다(공통 §10). ④(캐릭터 앱이 부르는 관리 패널 화면 이름 상수 표의 영어 대조)는 그 상수 표를 만드는 단계(C3)에서 더한다.

**기준치 모드**(이 단계): 지금 남은 위반을 `scripts/ui/client_copy_gate.json`의 `baseline`에 적어 두고, 그 밖의 새 위반과 고쳐져 더는 없는 항목(기준치·예외에만 남은 것)을 실패로 센다 — 문구를 고친 단계는 `--prune`으로 기준치를 줄인다(새 위반을 기준치에 넣지 않는다 — `--write-baseline`은 이 Task에서 한 번만). 남겨 두는 위반(고급 전용·사용자 데이터 틀)은 `exceptions`에 근거와 함께 적는다(이 단계는 비어 있다). C9에서 `baseline`이 비고 `exceptions`만 남는 것이 스펙의 "(다) 예외 목록 밖 0건"이다. 위반 id = `검사|언어|규칙|문맥|한국어 원문`이라 같은 문구가 다른 파일로 옮겨 가도 기준치가 흔들리지 않는다.

**Files:**
- Create: `scripts/ui/check_client_copy.py`
- Test: `scripts/ui/test_check_client_copy.py`
- Create(도구가 쓴다): `scripts/ui/client_copy_gate.json`

- [ ] **Step 1: 실패하는 테스트 작성**

새 파일 `scripts/ui/test_check_client_copy.py`

```python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/test_check_client_copy.py
# 캐릭터 앱 문구 정적 게이트(check_client_copy.py, 스펙 2026-10-16 character-app-ui §10-1 다) — 판정 함수와 저장소 게이트(기준치 모드).
# 실행: (저장소 루트) C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe -m pytest scripts/ui -q -p no:cacheprovider
# 게이트가 실패하면 메시지의 할 일대로 — 새 위반은 문구를 고치고(고급 전용·사용자 데이터 틀이면 client_copy_gate.json exceptions에 근거와 함께),
# 고쳐진 항목은 python scripts/ui/check_client_copy.py --prune.
# EN: Unit tests for the client copy gate helpers plus the repository gate in baseline mode.
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import check_client_copy as g
import check_simple_view as simple


@pytest.fixture(scope="module")
def terms():
    return simple.load_terms()


def test_old_names_are_found_once_each():
    assert g.old_name_rules("설정의 기타 탭 '단축키'와 로그창, 로그 창") == ["old-etc-tab", "old-log-window"]
    assert g.old_name_rules("서버 관리 창에서 · 서버 관리 화면 · 서버관리패널") == ["old-server-admin"]
    assert g.old_name_rules("30분 조용히 · 1시간 조용히") == ["old-snooze"]
    assert g.old_name_rules("About me / About Me") == ["old-about-me"]
    assert g.old_name_rules("대화 기록 · 일반 탭 · 접속 코드") == []


@pytest.mark.parametrize("text, hit", [
    ("서버에 연결할 수 없습니다.", True),
    ("시작합니다…", True),
    ("확인했습니다\n다음 줄", True),
    ("\"설정을 바꿨습니다\"", True),
    ("서버를 켜는 중이에요…", False),
    ("다니다가 멈췄어요", False),
    ("", False),
])
def test_hamnida_style(text, hit):
    assert g.is_hamnida(text) is hit


def test_balloon_lines_are_exempt_only_when_every_source_is_the_balloon_file():
    balloon = g.CLIENT + "Live2D/ActionManager.cs"
    other = g.CLIENT + "GUI/Log/LogController.cs"
    assert g.is_balloon_only({balloon})
    assert not g.is_balloon_only({balloon, other})
    assert not g.is_balloon_only(set())


def test_check_texts_kinds(terms):
    texts = [
        g.Text("VAD 모델이 없습니다.", "", "No VAD model.", frozenset({g.CLIENT + "Intro/Model/IntroFlowModel.cs"})),
        g.Text("VAD 켜짐! 멜리사님", "", "VAD on!", frozenset({g.CLIENT + "Live2D/ActionManager.cs"})),   # 말풍선 — 통째로 빠진다
        g.Text("서버 관리 패널의 모니터링 탭에서 '시작'을 누릅니다.", "", "", frozenset({g.GUIDE_FILE}), "guide"),
        g.Text("로그 창을 열었어요", "", "", frozenset({g.JARVIS_TOOLS_FILE}), "jarvis"),
    ]
    got = [(f.check, f.lang, f.rule, f.ko[:8]) for f in g.check_texts(texts, terms)]
    assert ("banned", "ko", "acronym", "VAD 모델이 ") in got
    assert ("banned", "en", "acronym", "VAD 모델이 ") in got
    assert ("haeyo", "ko", "hamnida", "VAD 모델이 ") in got
    assert not [x for x in got if x[3].startswith("VAD 켜짐")], "말풍선 대사는 검사 밖"
    assert ("old-name", "ko", "old-server-admin", "서버 관리 패널") in got
    assert ("old-name", "ko", "old-monitoring-tab", "서버 관리 패널") in got
    assert not [x for x in got if x[0] == "haeyo" and x[3].startswith("서버 관리")], "도움말 요약본은 설명서 말투(③ 밖)"
    assert ("old-name", "ko", "old-log-window", "로그 창을 열었") in got
    assert not [x for x in got if x[0] == "banned" and x[3].startswith("로그 창")], "자비스 도구 결과는 ②만"


def test_joined_literals_glue_plus_chains():
    src = 'var a = "앞 문장 " +\n    "뒷 문장";   // 주석\nvar b = "따로";\n'
    values = [v for v, _line, _c in g.joined_literals("x.cs", src)]
    assert values == ["앞 문장 뒷 문장", "따로"]


def test_finding_id_is_stable():
    f = g.Finding("banned", "en", "acronym", "", "음성 입력: 음성 감지 모델 없음")
    assert f.id == "banned|en|acronym||음성 입력: 음성 감지 모델 없음"


def test_compare_reports_new_and_fixed():
    found = [g.Finding("haeyo", "ko", "hamnida", "", "a"), g.Finding("haeyo", "ko", "hamnida", "", "b")]
    gate = {"baseline": ["haeyo|ko|hamnida||a", "haeyo|ko|hamnida||gone"], "exceptions": [{"id": "x|y|z||old", "reason": "r"}]}
    assert g.compare(found, gate) == (["haeyo|ko|hamnida||b"], ["haeyo|ko|hamnida||gone"], ["x|y|z||old"])


def test_gate_file_is_sorted_and_unique():
    data = g.load_gate()
    assert data["baseline"] == sorted(set(data["baseline"])), "기준치는 정렬·중복 없이(save_gate로 쓴다)"
    ids = [e["id"] for e in data["exceptions"]]
    assert ids == sorted(set(ids))
    assert all(e.get("reason") for e in data["exceptions"]), "예외에는 근거가 있어야 한다"


def test_repository_matches_the_baseline(terms):
    """저장소 게이트(기준치 모드) — 새 위반 0, 고쳐졌는데 기준치에 남은 항목 0."""
    texts = g.collect_texts()
    assert len(texts) > 800, "화면 문구를 거의 못 모았다 — 번역표·원문 경로 확인"
    findings = g.check_texts(texts, terms)
    new, gone_base, gone_exc = g.compare(findings, g.load_gate())
    assert not new, ("새 위반 — 문구를 고치거나(용어 사전 terms.json glossary) 근거와 함께 예외로:\n" + "\n".join(new[:40]))
    assert not gone_base and not gone_exc, ("고쳐진 항목이 기준치·예외에 남았다 — python scripts/ui/check_client_copy.py --prune:\n"
                                            + "\n".join((gone_base + gone_exc)[:40]))
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(저장소 루트): `$PY -m pytest scripts/ui/test_check_client_copy.py -q -p no:cacheprovider`
Expected: FAIL — `ModuleNotFoundError: No module named 'check_client_copy'`(수집 오류 1).

- [ ] **Step 3: 게이트 작성**

새 파일 `scripts/ui/check_client_copy.py`

```python
#!/usr/bin/env python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/check_client_copy.py
# 캐릭터 앱 문구 정적 게이트(스펙 docs/superpowers/specs/2026-10-16-character-app-ui-design.md §10-1 다) — 빌드 없이 번역표·C# 원문·씬 글자로 본다.
#   ① 금지어 — terms.json 규칙(check_simple_view.py)을 화면 문구의 한국어 원문과 영어 번역에 건다.
#   ② 옛 화면 이름 — 기타 탭·사운드 탭·로그 창·매핑·가이드·접속 토큰·조용한 모드·즉시 적용·클라이언트 등(OLD_NAMES, 한국어).
#   ③ 해요체 — 화면 문구가 '…니다'로 끝나는 문장이 없어야 한다(캐릭터 앱 말투, 공통 설계 §5-4).
# 화면 문구 = 캐릭터 앱 번역표 키(scripts/i18n/i18n_scan.py가 C# Loc.T/F·// loc-key·씬·프리팹에서 모은 한국어 원문)와 그 영어. 표에 없는 한국어 전용
# 글 둘도 본다: 도움말 요약본(GUI/Guide/GuideViewer.Sections.cs — 설명서 말투라 ③은 빼고)·자비스 도구 결과(JarvisHost/JarvisHost.Tools.cs의
# '도구 결과' 주석 줄 — 모델이 사용자에게 옮겨 말하는 글이라 ②만).
# 빼는 것: 말풍선 대사(Live2D/ActionManager.cs에서만 나오는 문구 — 공통 설계 §10, 최종 배포 때 따로). 그 밖의 예외(고급 전용·사용자 데이터 틀)는
# client_copy_gate.json의 exceptions에 근거와 함께 적는다.
# 기준치 모드(1단계 C1): 지금 남은 위반을 client_copy_gate.json의 baseline에 적어 두고 그 밖의 새 위반과, 고쳐져 더는 없는 항목(기준치·예외에만 남은 것)을
# 실패로 센다 — 문구를 고친 단계는 --prune으로 기준치를 줄인다(새 위반을 기준치에 넣지 않는다). 마지막 단계(C9)에서 baseline은 비고 exceptions만 남는다.
#
#   python scripts/ui/check_client_copy.py             # 검사(새 위반·없어진 항목이 있으면 1)
#   python scripts/ui/check_client_copy.py --list      # 지금 위반 전부를 규칙별로
#   python scripts/ui/check_client_copy.py --prune     # 고쳐진 항목을 기준치·예외에서 지운다(새 위반이 있으면 지우지 않고 1)
#   python scripts/ui/check_client_copy.py --write-baseline   # 기준치를 지금 위반으로 다시 쓴다(C1에서 한 번 — 그 뒤로는 쓰지 않는다)
# EN: Static copy gate for the character app — banned terms (ko+en), old screen names and the polite '-yo' style over the client
#     translation table plus two Korean-only sources; balloon lines are exempt. Baseline mode: new findings and stale baseline
#     entries fail; phases that fix strings run --prune.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import json
import re
import sys
from dataclasses import dataclass
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parent / "i18n"))
import check_simple_view as simple  # noqa: E402  같은 폴더 — 금지어 규칙(terms.json)
import i18n_scan  # noqa: E402  scripts/i18n — 번역표·C# 원문·씬 글자 추출

GATE_PATH = HERE / "client_copy_gate.json"
CLIENT = "OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/"
BALLOON_FILES = frozenset({CLIENT + "Live2D/ActionManager.cs"})   # 말풍선 대사 — 공통 설계 §10
GUIDE_FILE = CLIENT + "GUI/Guide/GuideViewer.Sections.cs"         # 도움말 요약본(한국어 전용·설명서 말투)
JARVIS_TOOLS_FILE = CLIENT + "JarvisHost/JarvisHost.Tools.cs"     # 자비스 도구 결과(모델이 옮겨 말한다)
JARVIS_RESULT_MARK = "도구 결과"                                   # 도구 결과 줄의 주석 표시(// loc-ignore 도구 결과(LLM 전용))

# ② 옛 화면 이름(스펙 §10-1 다) — (규칙 id, 정규식). 말풍선 대사 밖에 남으면 안 된다.
OLD_NAMES = (
    ("old-etc-tab", r"기타\s*탭"),
    ("old-sound-tab", r"사운드\s*탭"),
    ("old-voice-tab", r"음성\s*탭"),
    ("old-server-tab", r"서버\s*탭"),
    ("old-log-window", r"로그\s*창"),
    ("old-mapping", r"매핑"),
    ("old-guide", r"가이드"),
    ("old-about-me", r"About\s+[Mm]e(?![A-Za-z])"),
    ("old-server-admin", r"서버\s*관리\s*(?:창|화면|패널)"),
    ("old-monitoring-tab", r"모니터링\s*탭"),
    ("old-llm-tab", r"LLM\s*탭"),
    ("old-library-tab", r"라이브러리\s*탭"),
    ("old-access-token", r"접속\s*토큰"),
    ("old-quiet-mode", r"조용한\s*모드"),
    ("old-snooze", r"(?:30분|1시간)\s*조용히"),
    ("old-mascot-visible", r"마스코트\s*표시"),
    ("old-instant-apply", r"즉시\s*적용"),
    ("old-client", r"클라이언트"),
)
_OLD = tuple((rid, re.compile(p)) for rid, p in OLD_NAMES)
# ③ 합니다체 — '니다'로 끝나는 문장(끝·문장부호·닫는 따옴표·괄호·줄바꿈 앞)
_HAMNIDA = re.compile(r"니다(?=$|[\s.!?…,\"'”’」』)\]])")
_HANGUL = re.compile(r"[가-힣]")


@dataclass(frozen=True)
class Text:
    """검사할 글 하나 — 한국어 원문(번역 키)·문맥·영어(없으면 "")·나온 파일들·어떤 글인지(table·guide·jarvis)."""
    ko: str
    ctx: str
    en: str
    sources: frozenset
    kind: str = "table"


@dataclass(frozen=True, order=True)
class Finding:
    """위반 하나 — 검사(banned·old-name·haeyo)·언어·규칙·문맥·한국어 원문. id가 기준치·예외의 열쇠다."""
    check: str
    lang: str
    rule: str
    ctx: str
    ko: str

    @property
    def id(self) -> str:
        return f"{self.check}|{self.lang}|{self.rule}|{self.ctx}|{self.ko}"


def joined_literals(rel: str, src: str) -> list:
    """C# 원문의 글자열 리터럴 — '+'로만 이어진 이웃 리터럴은 하나로 잇는다(도움말 본문처럼 여러 줄로 나눈 글). (값, 첫 줄 번호, 그 줄들의 주석) 목록."""
    toks = i18n_scan._CsScanner(src).tokens()
    out = []
    for lit in toks.lits:
        if out and re.fullmatch(r"\s*\+\s*", src[out[-1][3]:lit.start]):
            value, line, comment, _ = out[-1]
            out[-1] = (value + lit.value, line, comment + toks.comments.get(lit.line, ""), lit.end)
        else:
            out.append((lit.value, lit.line, toks.comments.get(lit.line, ""), lit.end))
    return [(v, line, comment) for v, line, comment, _ in out]


def collect_texts(root: Path = Path(i18n_scan.ROOT)) -> list:
    """화면 문구 — 번역표 키(나온 파일들과 영어 함께) + 도움말 요약본 + 자비스 도구 결과(표에 없는 한국어만)."""
    rs = i18n_scan.scan_repo()
    table = i18n_scan.load_table(i18n_scan.TABLE_PATHS["client"])
    sources: dict = {}
    for path, by_table in rs.files.items():
        for key in by_table.get("client", ()):
            sources.setdefault(key, set()).add(path)
    texts = [Text(k.ko, k.ctx, table.get(k, ""), frozenset(paths)) for k, paths in sources.items()]
    known = {k.ko for k in sources}
    for rel, kind in ((GUIDE_FILE, "guide"), (JARVIS_TOOLS_FILE, "jarvis")):
        path = root / rel
        if not path.is_file():
            continue
        for value, _line, comment in joined_literals(rel, path.read_text(encoding="utf-8")):
            if not _HANGUL.search(value) or value in known:
                continue
            if kind == "jarvis" and JARVIS_RESULT_MARK not in comment:
                continue
            texts.append(Text(value, "", "", frozenset({rel}), kind))
    return texts


def is_balloon_only(sources) -> bool:
    """말풍선 대사 파일에서만 나온 글인가(공통 설계 §10 — 검사 밖)."""
    return bool(sources) and set(sources) <= BALLOON_FILES


def old_name_rules(text: str) -> list:
    """글에 든 옛 화면 이름 규칙 id(정의 순서, 겹치지 않게 한 번씩)."""
    return [rid for rid, rx in _OLD if rx.search(text or "")]


def is_hamnida(text: str) -> bool:
    """'…니다'로 끝나는 문장이 있는가(③)."""
    return bool(_HAMNIDA.search(text or ""))


def check_texts(texts, terms) -> list:
    """글 묶음의 위반(정렬) — 말풍선 대사는 빼고, 도움말은 ③을, 자비스 도구 결과는 ②만 본다."""
    found = set()
    for t in texts:
        if is_balloon_only(t.sources):
            continue
        if t.kind != "jarvis":
            for v in simple.find_violations(t.ko, "ko", terms):
                found.add(Finding("banned", "ko", v.rule_id, t.ctx, t.ko))
            if t.en:
                for v in simple.find_violations(t.en, "en", terms):
                    found.add(Finding("banned", "en", v.rule_id, t.ctx, t.ko))
        for rid in old_name_rules(t.ko):
            found.add(Finding("old-name", "ko", rid, t.ctx, t.ko))
        if t.kind == "table" and is_hamnida(t.ko):
            found.add(Finding("haeyo", "ko", "hamnida", t.ctx, t.ko))
    return sorted(found)


def load_gate(path: Path = GATE_PATH) -> dict:
    """기준치·예외 파일 — {"baseline": [id…], "exceptions": [{"id", "reason"}…]}. 없으면 빈 것."""
    if not path.is_file():
        return {"baseline": [], "exceptions": []}
    data = json.loads(path.read_text(encoding="utf-8"))
    data.setdefault("baseline", [])
    data.setdefault("exceptions", [])
    return data


def save_gate(data: dict, path: Path = GATE_PATH) -> None:
    """정렬해 쓴다(한 줄에 하나 — 단계마다 줄어드는 것이 diff로 보이게)."""
    out = {
        "_doc": "캐릭터 앱 문구 정적 게이트(scripts/ui/check_client_copy.py, 스펙 2026-10-16 character-app-ui §10-1 다)의 기준치와 예외. "
                "baseline = 아직 고치지 않은 위반(단계마다 --prune으로 줄인다, 늘리지 않는다), exceptions = 남겨 두는 위반과 근거"
                "(고급 전용·사용자 데이터 틀). id = 검사|언어|규칙|문맥|한국어 원문.",
        "exceptions": sorted(data.get("exceptions", []), key=lambda e: e["id"]),
        "baseline": sorted(set(data.get("baseline", []))),
    }
    path.write_text(json.dumps(out, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")


def compare(findings, gate: dict) -> tuple:
    """(새 위반 id, 고쳐져 없어진 기준치 id, 없어진 예외 id) — 셋 다 비어야 통과."""
    now = {f.id for f in findings}
    base = set(gate.get("baseline", []))
    exc = {e["id"] for e in gate.get("exceptions", [])}
    return sorted(now - base - exc), sorted(base - now), sorted(exc - now)


def _utf8_stdout() -> None:
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    except (AttributeError, ValueError, OSError):
        pass


def main(argv=None) -> int:
    """명령줄 — 통과 0, 새 위반·없어진 항목 1, 용어 파일 오류 2."""
    _utf8_stdout()
    parser = argparse.ArgumentParser(description="캐릭터 앱 문구 정적 게이트 — 스펙 2026-10-16 character-app-ui §10-1 다")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--list", action="store_true", help="지금 위반 전부를 규칙별로 보인다")
    mode.add_argument("--prune", action="store_true", help="고쳐진 항목을 기준치·예외에서 지운다(새 위반이 있으면 지우지 않는다)")
    mode.add_argument("--write-baseline", action="store_true", help="기준치를 지금 위반으로 다시 쓴다(C1에서 한 번)")
    args = parser.parse_args(argv)
    try:
        terms = simple.load_terms()
    except (ValueError, OSError) as e:
        print(e)
        return 2
    findings = check_texts(collect_texts(), terms)
    gate = load_gate()
    if args.list:
        counts: dict = {}
        for f in findings:
            counts[(f.check, f.lang, f.rule)] = counts.get((f.check, f.lang, f.rule), 0) + 1
        for (check, lang, rule), n in sorted(counts.items()):
            print(f"{check} [{lang}] {rule}: {n}")
        print(f"위반 {len(findings)}건")
        return 0
    if args.write_baseline:
        exc = {e["id"] for e in gate.get("exceptions", [])}
        gate["baseline"] = [f.id for f in findings if f.id not in exc]
        save_gate(gate)
        print(f"기준치 {len(gate['baseline'])}건 → {GATE_PATH.name}")
        return 0
    new, gone_base, gone_exc = compare(findings, gate)
    if args.prune:
        if new:
            print("새 위반이 있어 기준치를 줄이지 않는다 — 문구를 고치거나 예외(근거와 함께)로:")
            for i in new:
                print("  + " + i)
            return 1
        gate["baseline"] = [i for i in gate["baseline"] if i not in set(gone_base)]
        gate["exceptions"] = [e for e in gate["exceptions"] if e["id"] not in set(gone_exc)]
        save_gate(gate)
        print(f"기준치 −{len(gone_base)} · 예외 −{len(gone_exc)} → 기준치 {len(gate['baseline'])}건")
        return 0
    for i in new:
        print("새 위반: " + i)
    for i in gone_base:
        print("고쳐짐(기준치에서 지운다 — --prune): " + i)
    for i in gone_exc:
        print("없어진 예외(지운다 — --prune): " + i)
    print(f"위반 {len(findings)}건 · 기준치 {len(gate['baseline'])}건 · 예외 {len(gate['exceptions'])}건 · "
          f"새 위반 {len(new)} · 고쳐짐 {len(gone_base) + len(gone_exc)}")
    return 1 if (new or gone_base or gone_exc) else 0


if __name__ == "__main__":
    sys.exit(main())
```

- [ ] **Step 4: 기준치가 없을 때의 실패 확인**

Run(저장소 루트): `$PY -m pytest scripts/ui/test_check_client_copy.py -q -p no:cacheprovider`
Expected: FAIL — `1 failed, 14 passed` — `test_repository_matches_the_baseline`만(기준치 파일이 없어 지금 위반이 모두 "새 위반").

- [ ] **Step 5: 기준치 쓰기(이 Task에서 한 번)**

Run(저장소 루트): `$PY scripts/ui/check_client_copy.py --list`
Expected: 규칙별 줄들과 마지막 줄 `위반 272건`(HEAD `1a7fcee6` + Task 1~8 기준 — 한국어 금지어 59·영어 금지어 41·옛 화면 이름 60·합니다체 112). 이 계획이 더한 문구(알림 이름 13개·"자세히"·"복사했어요")는 하나도 들지 않는다 — 들어 있으면 멈추고 보고한다.

Run: `$PY scripts/ui/check_client_copy.py --write-baseline`
Expected: `기준치 272건 → client_copy_gate.json`

Run: `$PY scripts/ui/check_client_copy.py`
Expected: 종료 코드 0, 마지막 줄 `위반 272건 · 기준치 272건 · 예외 0건 · 새 위반 0 · 고쳐짐 0`

- [ ] **Step 6: 테스트 전체**

Run(저장소 루트): `$PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider`
Expected: PASS — `150 passed, 1 skipped`(기준선 135 + 이 Task 15).

- [ ] **Step 7: 커밋**

```bash
git add scripts/ui/check_client_copy.py scripts/ui/test_check_client_copy.py scripts/ui/client_copy_gate.json
git commit -m "test(ui-gate): 캐릭터 앱 문구 정적 게이트 check_client_copy.py(다) — 번역표·C# 원문·씬 글자에서 금지어(한국어·영어)·옛 화면 이름·합니다체, 도움말 요약본(③ 밖)·자비스 도구 결과(②만)도, 말풍선 대사는 뺀다 — 기준치 모드(client_copy_gate.json 272건, 새 위반·고쳐진 항목이 남으면 실패, 단계마다 --prune) — 스펙 2026-10-16 character-app-ui §10-1 다

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 10: 전체 확인 — EditMode 전체·Win64 빌드·실빌드에서 표지·거르기·글 쏟기

**Files:** (코드 변경 없음 — 실패가 나오면 고친 커밋을 그 Task의 꼴로 더하고 이 Task를 다시 돈다. 결과 파일·캡처는 스크래치에만)

- [ ] **Step 1: EditMode 전체(스크래치 사본)**

```powershell
. "<스크래치>\c1unity\c1unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c1_full.xml", "-logFile", "$Proj\Logs\c1_full.log")
Read-TestRun "$Proj\Logs\c1_full.xml"
Show-CompileErrors "$Proj\Logs\c1_full.log"
```

Expected: `total=B+68`, `failed=1`(Task 0과 같은 `OrtUnityEnvTest.GetOrtLibPathExists`만), `error CS` 없음. (`SettingsLayoutSpecTests`의 씬 검사도 그대로 통과 — 씬을 바꾸지 않았다.)

- [ ] **Step 2: 스크립트 게이트**

Run(저장소 루트): `$PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider` → Expected: `150 passed, 1 skipped`
Run(`PYTHONIOENCODING=utf-8`): `$PY scripts/i18n/i18n_scan.py missing client` → Expected: `[]`

- [ ] **Step 3: Win64 빌드(스크래치 사본 → 스크래치 빌드 폴더)**

빌드 출력도 짧은 정션으로(IL2CPP 산출물 경로 260자). 확인용 빌드의 제품 이름은 `Sync-Scratch`가 사본에서만 `OpenMascotAI C1 Check`로 바꿔 둔다(Task 0 Step 2 — PlayerPrefs·LocalLow를 사용자 앱과 함께 쓰지 않게, exe 이름은 그대로 `OpenMascotAI.exe`).

```powershell
. "<스크래치>\c1unity\c1unity.ps1"
New-Item -ItemType Directory -Force "<스크래치>\c1build" | Out-Null
if (-not (Test-Path "$env:TEMP\omac1b")) { cmd /c mklink /J "$env:TEMP\omac1b" "<스크래치>\c1build" }
Sync-Scratch
Select-String -Path "$Proj\ProjectSettings\ProjectSettings.asset" -Pattern "^  productName:"
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$Tmp\omac1b", "-logFile", "$Proj\Logs\c1_build.log") -TimeoutMin 60
Select-String -Path "$Proj\Logs\c1_build.log" -Pattern "\[PlayerBuild\]"
Show-CompileErrors "$Proj\Logs\c1_build.log"
```

Expected: `productName: OpenMascotAI C1 Check`, `[PlayerBuild] Succeeded errors=0 …`, `error CS` 없음. 빌드 폴더 `<스크래치>\c1build`에 `OpenMascotAI.exe`가 있다(사용자 `Builds/`와 따로 — 사용자 설정·자비스 메모를 건드리지 않는다).

- [ ] **Step 4: 확인 도구(스크래치)**

`<스크래치>\c1run.py`를 아래 내용으로 만든다(Write — 커밋하지 않는다). 빌드 폴더 exe 옆에 확인용 `settings.json`(서버 주소 비움 — 서버가 꺼져 있으면 시작 화면이 30초 뒤 스스로 넘어간다, 자비스·업데이트 확인 끔)을 쓰고 인자를 주어 띄운 뒤, 로그의 `shown rect=` 줄마다 그 사각형을 캡처하고(`--shots`), 기대한 줄 수를 보면 끈다. 화면을 누르거나 글을 치지 않는다.

```python
# c1run.py — 캐릭터 앱 C1 실빌드 확인·'전' 캡처(스크래치 전용, 커밋하지 않는다).
# 스크래치 빌드 폴더의 exe 옆에 확인용 settings.json을 쓰고(서버 주소 비움·자비스·업데이트 확인 끔 — 사용자 설정은 건드리지 않는다), 인자를 주어 띄운 뒤
# 로그의 "[DebugArgs] … shown rect=x0,y0,x1,y1" 줄마다 그 사각형을 캡처한다(--shots). --intro-at N이면 띄운 지 N초에 화면 전체를 한 장(시작 화면).
# 끝나는 조건: 기대한 "shown" 줄 수(--expect)를 다 보거나 --seconds가 지나면 프로세스를 끈다. 마지막에 확인할 로그 줄을 요약한다.
# 사용: python c1run.py <빌드 폴더> <출력 폴더> <이름> [--lang ko|en] [--expect N] [--seconds S] [--shots] [--intro-at N] -- <앱 인자…>
import argparse
import json
import os
import re
import subprocess
import sys
import time

SHOWN = re.compile(r"\[DebugArgs\] (-\w+)(?: (\S+))? shown rect=(-?\d+),(-?\d+),(-?\d+),(-?\d+)")
WATCH = ("[SettingsView]", "[SettingsLayout]", "[UiTextDump]", "[DebugArgs]", "error", "Exception")


def write_settings(build, lang):
    """확인용 settings.json — 서버 주소 비움(이 컴퓨터·꺼짐 → 시작 화면이 실패 뒤 30초에 넘어간다), 자비스·파일 색인·업데이트 확인 끔."""
    data = {
        "version": 6,
        "server": {"ip": "", "port": "", "accessToken": ""},
        "misc": {"uiLanguage": lang, "firstRunHintShown": True},
        "update": {"checkOnStartup": False},
        "jarvis": {"enabled": False, "fileIndexOn": False},
    }
    with open(os.path.join(build, "settings.json"), "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)


def main():
    argv = sys.argv[1:]
    app_args = []
    if "--" in argv:
        k = argv.index("--")
        argv, app_args = argv[:k], argv[k + 1:]
    p = argparse.ArgumentParser()
    p.add_argument("build")
    p.add_argument("out")
    p.add_argument("name")
    p.add_argument("--lang", default="ko")
    p.add_argument("--expect", type=int, default=0)
    p.add_argument("--seconds", type=float, default=150)
    p.add_argument("--shots", action="store_true")
    p.add_argument("--intro-at", type=float, default=0)
    a = p.parse_args(argv)
    os.makedirs(a.out, exist_ok=True)
    exe = os.path.join(a.build, "OpenMascotAI.exe")
    log = os.path.join(a.out, a.name + ".log")
    if os.path.exists(log):
        os.remove(log)
    write_settings(a.build, a.lang)
    grab = None
    if a.shots or a.intro_at:
        from PIL import ImageGrab
        grab = ImageGrab
    proc = subprocess.Popen([exe, "-logFile", log] + app_args, cwd=a.build)
    start = time.time()
    seen = 0
    pos = 0
    intro_done = not a.intro_at
    try:
        while time.time() - start < a.seconds:
            time.sleep(0.25)
            if not intro_done and time.time() - start >= a.intro_at:
                grab.grab().save(os.path.join(a.out, a.name + "_intro.png"))
                intro_done = True
            if not os.path.exists(log):
                continue
            with open(log, encoding="utf-8", errors="replace") as f:
                f.seek(pos)
                chunk = f.read()
                pos = f.tell()
            for m in SHOWN.finditer(chunk):
                seen += 1
                flag, item = m.group(1), m.group(2) or ""
                x0, y0, x1, y1 = (int(m.group(i)) for i in range(3, 7))
                if a.shots and x1 > x0 and y1 > y0:
                    tag = (flag.strip("-") + ("_" + item if item else "")).replace("/", "_")
                    grab.grab(bbox=(x0, y0, x1, y1)).save(os.path.join(a.out, f"{a.name}_{seen:02d}_{tag}.png"))
            if a.expect and seen >= a.expect:
                time.sleep(1.0)   # 마지막 항목의 글 쏟기가 파일에 쓰일 시간
                break
            if proc.poll() is not None:
                break
    finally:
        if proc.poll() is None:
            proc.terminate()
            try:
                proc.wait(10)
            except subprocess.TimeoutExpired:
                proc.kill()
    print(f"{a.name}: shown {seen}개 · {time.time() - start:.0f}초")
    if os.path.exists(log):
        last_dump = None
        exceptions = 0
        with open(log, encoding="utf-8", errors="replace") as f:
            for line in f:
                if "[UiTextDump]" in line:
                    last_dump = line.rstrip()            # 글 쏟기는 매번 다시 쓰므로 마지막 줄만
                elif "Exception" in line:
                    exceptions += 1
                    if exceptions <= 10:
                        print("  " + line.rstrip()[:240])
                elif any(w in line for w in WATCH[:4]):
                    print("  " + line.rstrip()[:240])
        if last_dump:
            print("  " + last_dump[:240])
        print(f"  Exception 줄 {exceptions}개")
    return 0 if (not a.expect or seen >= a.expect) else 1


if __name__ == "__main__":
    sys.exit(main())
```

`<스크래치>\c1check.py`를 아래 내용으로 만든다(Write — 커밋하지 않는다). 글 쏟기 파일의 자리별 수·표지 없는 줄·있어야 할 글·없어야 할 글·금지어 위반(기준치, 실패로 세지 않는다)을 센다.

```python
# c1check.py — 캐릭터 앱 C1 글 쏟기 파일 확인(스크래치 전용, 커밋하지 않는다).
# 글 쏟기(-uitextdump·pure.json) 파일을 읽어 자리별 글 수, 단계 표지 없는 줄("unclassified"), 있어야 할 글·없어야 할 글, 금지어 검사(scripts/ui/check_simple_view.py)
# 결과를 자리·규칙별로 센다. 실패(표지 없는 줄이 있거나, 있어야 할 글이 없거나, 없어야 할 글이 있으면) 종료 코드 1 — 금지어 위반 수는 기준치라 실패로 세지 않는다.
# 사용: python c1check.py <저장소 루트> <파일> [--present 글 …] [--absent 글 …]
import argparse
import collections
import json
import sys
from pathlib import Path


def main():
    p = argparse.ArgumentParser()
    p.add_argument("repo")
    p.add_argument("dump")
    p.add_argument("--present", nargs="*", default=[])
    p.add_argument("--absent", nargs="*", default=[])
    a = p.parse_args()
    sys.path.insert(0, str(Path(a.repo) / "scripts" / "ui"))
    import check_simple_view as c
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    except (AttributeError, ValueError):
        pass
    items = json.loads(Path(a.dump).read_text(encoding="utf-8"))
    texts = {i["text"] for i in items if i.get("text")}
    loose = [i["unclassified"] for i in items if i.get("unclassified")]
    print(f"항목 {len(items)}개 · 글 {len(texts)}종 · 표지 없는 줄 {len(loose)}개")
    print("자리별:", dict(collections.Counter(i["where"] for i in items).most_common()))
    bad = False
    for row in loose:
        print("  표지 없는 줄:", row)
        bad = True
    for t in a.present:
        if t not in texts:
            print("  있어야 할 글이 없다:", t)
            bad = True
    for t in a.absent:
        if t in texts:
            print("  없어야 할 글이 있다:", t)
            bad = True
    vs = c.check_items([i for i in items if i.get("text")], c.load_terms())
    print(f"금지어 위반 {len(vs)}건(기준치)")
    print("  자리별:", collections.Counter(v.where for v in vs).most_common())
    print("  규칙별:", collections.Counter(f"{v.lang}:{v.rule_id}" for v in vs).most_common(20))
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
```

- [ ] **Step 5: 실빌드 — 거르지 않음(지금 화면 그대로)**

먼저 확인한다: ① 사용자의 캐릭터 앱이 켜져 있지 않아야 한다 — 앱은 단일 인스턴스 가드(`Intro/Model/SingleInstanceModel`, 로그인 세션마다 뮤텍스 하나)가 있어, 켜져 있으면 확인용 빌드가 그 창을 앞으로 가져오고 바로 끝난다. `Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Select-Object Id, Path`에 `c1build`가 아닌 경로가 보이면 멈추고 사용자에게 잠시 꺼 달라고 보고한다(사용자 앱을 대신 끄지 않는다). ② 이 컴퓨터의 서버(관리 패널)가 꺼져 있으면 시작 화면이 30초 뒤 스스로 넘어간다 — 켜져 있어도 되지만 그러면 서버 연결 탭의 상태 글이 달라진다. 앱은 바탕화면 위에 1~3분 뜬다(누르지 않는다). PowerShell(`$B` = `<스크래치>\c1build`, `$O` = `<스크래치>\c1out`):

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $B = "<스크래치>\c1build"; $O = "<스크래치>\c1out"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
& $PY "<스크래치>\c1run.py" $B $O plain_ko --lang ko --expect 18 --seconds 200 -- -uitextdump "$O\plain_ko.json" -settingstab "0,1,2,3,4,5,6,7,8,9,10,11,12,13,Etcb,Jarvism,Sound,Debug" -settingstabdelay 10 -settingstabstep 2.5
& $PY "<스크래치>\c1check.py" $R "$O\plain_ko.json" --present "MyIP" "서버 포트 번호" "텍스처 품질" "폴더 열기" "매핑 편집"
```

Expected(c1run): `plain_ko: shown 18개`, 로그 요약에 `[SettingsView] 설치 — 거르지 않음(-uiview 없음)`·`[SettingsLayout] 설정 카드 순서 — 스펙과 일치`·`[SettingsLayout] 단계 표 대상 — 씬과 일치`, `-settingstab Etcb shown`·`-settingstab Jarvism shown`·`-settingstab Sound shown`(이름·별칭 없이 지금 이름 그대로 — 이 단계에서 `Sound`는 사운드 탭), `Exception 줄 0개`.
Expected(c1check): 종료 코드 0 — `표지 없는 줄 0개`(모든 설정 줄이 표에 있거나 코드 표지가 달렸다), 있어야 할 글이 모두 있다(거르지 않으니 고급·숨김 줄도 보인다). 표지 없는 줄이 나오면 그 이름을 단계 표(Task 2의 `SettingLevels.cs`)에 더하는 수정 커밋을 만들고(스펙 §3의 단계로) Task 10을 처음부터 다시 돈다.

- [ ] **Step 6: 실빌드 — 기본 보기(-uiview simple), 한국어·영어**

```powershell
& $PY "<스크래치>\c1run.py" $B $O simple_ko --lang ko --expect 14 --seconds 200 -- -uiview simple -uitextdump "$O\simple_ko.json" -settingstab "0,1,2,3,4,5,6,7,8,9,10,11,12,13" -settingstabdelay 10 -settingstabstep 2.5
& $PY "<스크래치>\c1check.py" $R "$O\simple_ko.json" --present "매핑 편집" "되돌리기 어려운 일은 한 번 더 묻기" "이런 말을 할 수 있어요" --absent "MyIP" "서버 포트 번호" "포트 번호 입력" "텍스처 품질" "폴더 열기" "도구 허용" "최근 판정: —" "서버 재부팅" "분석 해상도" "이방성텍스쳐" "측정 시작"
& $PY "<스크래치>\c1run.py" $B $O simple_en --lang ko --expect 14 --seconds 200 -- -uilang en -uiview simple -uitextdump "$O\simple_en.json" -settingstab "0,1,2,3,4,5,6,7,8,9,10,11,12,13" -settingstabdelay 10 -settingstabstep 2.5
& $PY "<스크래치>\c1check.py" $R "$O\simple_en.json" --present "Edit mapping" --absent "MyIP" "Server port" "Enter port number" "Texture quality" "Open folder" "Allowed tools" "Last result: -" "Reboot server" "Analysis resolution" "Anisotropic filtering"
```

Expected: 둘 다 `shown 14개`, 로그에 `[SettingsView] 설치 — -uiview simple`, c1check 종료 코드 0(표지 없는 줄 0, 있어야 할 글 있음, 고급·숨김 줄의 글 없음 — 개발자 도구 탭은 `[DebugArgs] -uitextdump — 고급 전용 탭은 기본 보기에서 모으지 않는다: Debug`로 빠진다). 영어 실행은 저장값이 `ko`인데 `-uilang en`으로 영어가 보인다(저장하지 않는다 — 끝난 뒤 빌드 폴더 `settings.json`의 `misc.uiLanguage`가 그대로 `ko`).

- [ ] **Step 7: 실빌드 — 고급 보기(-uiview advanced)**

```powershell
& $PY "<스크래치>\c1run.py" $B $O advanced_ko --lang ko --expect 14 --seconds 200 -- -uiview advanced -uitextdump "$O\advanced_ko.json" -settingstab "0,1,2,3,4,5,6,7,8,9,10,11,12,13" -settingstabdelay 10 -settingstabstep 2.5
& $PY "<스크래치>\c1check.py" $R "$O\advanced_ko.json" --present "서버 포트 번호" "텍스처 품질" "폴더 열기" "도구 허용" "최근 판정: —" "서버 재부팅" --absent "MyIP"
```

Expected: `shown 14개`, 로그에 `[SettingsView] 설치 — -uiview advanced`, c1check 종료 코드 0(고급 줄은 보이고 숨김 줄 MyIP는 어느 보기에서도 안 보인다).

- [ ] **Step 8: 실빌드 — 대화 기록 창·매핑 창**

```powershell
& $PY "<스크래치>\c1run.py" $B $O windows_ko --lang ko --expect 2 --seconds 120 -- -uitextdump "$O\windows_ko.json" -logwindow -logwindowdelay 8 -mappingwindow -mappingwindowdelay 14
& $PY "<스크래치>\c1check.py" $R "$O\windows_ko.json"
```

Expected: `shown 2개`(`-logwindow shown`·`-mappingwindow shown`), c1check의 자리별에 `log`·`mapping`이 있다, 표지 없는 줄 0.

- [ ] **Step 9: 정리**

빌드 폴더 `<스크래치>\c1build`의 `settings.json`·`Jarvis/`·로그는 스크래치라 그대로 둬도 된다(Task 11이 다시 쓴다). 사용자 `Builds/`와 사용자 앱의 PlayerPrefs·LocalLow는 건드리지 않았다(`-logFile`, 확인용 제품 이름 — 그 이름의 PlayerPrefs 키·LocalLow 폴더는 Task 11 Step 4가 지운다). 앱 창이 남아 있으면(트레이 아이콘) 작업 관리자가 아니라 `Get-Process OpenMascotAI | Where-Object { $_.Path -like "*c1build*" } | Stop-Process` — 경로로 골라 스크래치 빌드만 끈다(사용자가 쓰는 앱을 끄지 않게).

---
### Task 11: '전' 캡처와 금지어 기준치(보고용)

스펙 §10-5·§11 C1: 지금 빌드(이 단계의 빌드 — `-uiview` 없이는 화면이 바뀌지 않았다)로 '전' 세트를 찍고 금지어 기준치를 잰다(관리 패널 1단계의 기준치처럼 — 숫자는 보고에, 캡처·글 쏟기 파일은 스크래치에만. 커밋하는 기준치는 Task 9의 정적 게이트 파일 하나다). '후' 세트(11탭 × 고급 끔·켬 × 한국어·영어 + 대화 기록 창·표정·모션 창 + 시작 화면 원인 셋)는 화면이 바뀌는 단계(C2~C9)에서 찍는다.

**Files:** (코드 변경 없음 — 결과는 보고만)

- [ ] **Step 1: '전' 캡처 — 설정 창 14탭(긴 탭은 맨 아래·가운데까지)과 시작 화면 실패 1장**

Task 10 Step 5의 확인 ①(사용자 앱 꺼짐)을 다시 본다. 서버(관리 패널)는 꺼 둔다(시작 화면 실패 장면). PowerShell(`$PY`·`$B`·`$O`·`$R`는 Task 10과 같다):

```powershell
& $PY "<스크래치>\c1run.py" $B "$O\before" before_ko --lang ko --shots --intro-at 12 --expect 24 --seconds 240 -- -settingstab "0,0m,0b,1,1b,2,2m,2b,3,3b,4,5,5b,6,6m,6b,7,8,9,10,11,11b,12,13" -settingstabdelay 10 -settingstabstep 2.5
```

Expected: `before_ko: shown 24개`, `<스크래치>\c1out\before\`에 `before_ko_intro.png`(시작 화면 — "서버에 연결할 수 없습니다…"와 [재시도]·[그래도 시작 (n초)])와 `before_ko_01_settingstab_0.png`…`before_ko_24_settingstab_13.png`. 그림을 열어 설정 창이 잘리지 않았는지 본다(사각형이 화면 밖이면 그 장은 비거나 검다 — 표시 모니터 배율이 바뀐 것이니 다시 찍는다). 첫 장(`_01_settingstab_0`)도 나머지와 크기가 같아야 한다 — 작고 뒤가 비치면 여는 애니메이션 중에 찍힌 것이니 Task 7 Step 5의 기다림(`opening`)을 본다. 시작 화면 한 장(`_intro`)은 화면 전체라 뒤의 다른 창도 함께 찍힌다 — 스크래치에만 두고, 누구에게 보이기 전에는 시작 화면 창만 잘라 낸다.

- [ ] **Step 2: '전' 캡처 — 대화 기록 창·매핑 창**

```powershell
& $PY "<스크래치>\c1run.py" $B "$O\before" before_windows --lang ko --shots --expect 2 --seconds 120 -- -logwindow -logwindowdelay 8 -mappingwindow -mappingwindowdelay 14
```

Expected: `before_windows: shown 2개`, `before_windows_01_logwindow.png`·`before_windows_02_mappingwindow.png`. 대화 기록 창은 서버가 꺼져 있어 대화가 비어 있다(실제 대화가 찍혔으면 그 그림은 보고에 쓰지 않는다 — 스펙 §10-5).

- [ ] **Step 3: 금지어 기준치 — 한국어·영어, 지금 화면과 기본 보기**

글 쏟기 네 벌(지금 화면 = `plain`, 기본 보기 = `simple` — Task 10의 `plain_ko`·`simple_ko`·`simple_en`이 있으면 다시 돌리지 않는다)과 영어 지금 화면 하나를 더 모은다:

```powershell
& $PY "<스크래치>\c1run.py" $B $O plain_en --lang ko --expect 14 --seconds 200 -- -uilang en -uitextdump "$O\plain_en.json" -settingstab "0,1,2,3,4,5,6,7,8,9,10,11,12,13" -settingstabdelay 10 -settingstabstep 2.5
foreach ($n in "plain_ko", "plain_en", "simple_ko", "simple_en", "windows_ko") { & $PY "<스크래치>\c1check.py" $R "$O\$n.json" }
& $PY "<스크래치>\c1check.py" $R "<스크래치>\c1dump\pure.json"
& $PY scripts/ui/check_client_copy.py --list
```

Expected: 다섯 c1check 모두 종료 코드 0(표지 없는 줄 0). 금지어 위반 수(기준치)를 아래 꼴의 표로 보고에 적는다 — 자리별·규칙별 상위:

| 모음 | 글 | 위반 | 많은 자리 | 많은 규칙 |
|---|---|---|---|---|
| (가) pure.json(한국어+영어) | … | … | … | … |
| (나) plain_ko · plain_en(지금 화면) | … | … | … | … |
| (나) simple_ko · simple_en(분류만 적용한 기본 보기) | … | … | … | … |
| (나) windows_ko(대화 기록·매핑 창) | … | … | … | … |
| (다) 정적 게이트 기준치 | — | 272 | — | (--list) |

plain과 simple의 차이가 이 단계의 분류만으로 줄어든 몫이고, 남은 simple 위반이 C2~C8이 고칠 문구다(C9 목표 0건).

- [ ] **Step 4: 정리**

스크래치 빌드만 끈다(Task 10 Step 9와 같다). 사본의 제품 이름(Task 0 Step 2의 `Sync-Scratch` — EditMode의 `TestResults.xml`, 확인용 빌드의 PlayerPrefs·캐시)으로 생긴 PlayerPrefs 키와 LocalLow 폴더를 지운다 — 경로 끝이 `OpenMascotAI C1 Check`인 것만(사용자 앱의 `…\OpenMascotAI`는 건드리지 않는다):

```powershell
Remove-Item "HKCU:\Software\MelissaIndustry\OpenMascotAI C1 Check" -Recurse -ErrorAction SilentlyContinue
Remove-Item "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI C1 Check" -Recurse -ErrorAction SilentlyContinue
Test-Path "HKCU:\Software\MelissaIndustry\OpenMascotAI C1 Check", "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI C1 Check"
```

Expected: `False`·`False`. 정션 `%TEMP%\omac1`·`%TEMP%\omac1b`는 다음 단계(C2)도 쓰므로 그대로 둔다(지울 때는 `cmd /c rmdir "%TEMP%\omac1"` — 정션만 지워지고 스크래치 사본은 남는다). 캡처·글 쏟기 파일은 커밋하지 않는다.

---
## 이 계획에서 정한 것(스펙이 정하지 않은 부분)

- **Task 나눔(0 + 11개)**: 스크래치 Unity 사본(Task 0) → 값(1) → 표(2) → 탭 이름(3) → 표지·거르기(4) → 코드 줄 Id(5) → 부품(6) → 글 쏟기(7) → 순수 글 내보내기(8) → 정적 게이트(9) → 전체 확인(10) → '전' 캡처·기준치(11). 표(2)가 표지(4)·코드 Id(5)·게이트 문구(9)보다 먼저라 뒤 Task는 표를 읽기만 한다.
- **단계 표의 꼴**: 줄 = (Id, 단계, 페이지, 대상, 설정 경로 여럿, 알림 이름). 한 줄이 여러 칸을 고친다(TAA 4칸·FXAA 2칸·단축키 5칸·시간대 2칸). 스펙 §4-2의 '비교 규칙(선택)' 칸은 그것을 쓰는 숨긴 값 알림을 만드는 단계로 미룬다 — 이 단계는 분류 누락 검사(§10-2)가 보는 알림 이름까지만. 내부 칸은 섹션별로 묶어 10줄(`internal.*`). 표는 113줄(씬 91·코드 12·내부 10).
- **대상 표기**: 1조각 = 카드 통째, 2조각 = 행, 3조각 = 행 안 자식(버튼 하나만 다를 때 — [폴더 열기]·MyIP). 같은 카드를 통째 줄과 행 줄로 섞어 적지 않는다(테스트). 카드 통째로 적은 것: 감정 이미지·서버 그래픽카드·서버 재부팅과 그 확인 카드(런타임)·잠금·초기화 확인 카드·출력 카드·내 목소리 카드·단축키 카드 — 안의 줄을 코드가 만들거나(이름이 고정되지 않는다) 줄마다 나눌 까닭이 없는 카드. 음성 탭의 두 "Card"는 이름이 같아 행으로만 가리킨다.
- **카드 단계와 따로 다는 표지**: 카드 단계 = 카드 통째 줄이면 그 단계, 아니면 씬에 실제로 있는 표의 행 가운데 가장 잘 보이는 단계(Basic < Advanced < Hidden). 카드보다 덜 보이는 행과 Basic이 아닌 자식에만 표지를 따로 단다 — 카드와 같은 단계의 행(안티앨리어싱 모드별 세부·VSync에 따른 최대 프레임)은 원래 코드가 켜고 끄도록 남긴다(스펙 §4-5 "손대지 않는다"). 지금 따로 다는 것: 캐릭터 카드의 텍스처 품질·[폴더 열기], 반응 카드의 대기 모션 간격 4줄, 그래픽 기타 카드의 다이나믹 해상도(숨김), 연결 카드의 포트(고급)·MyIP(숨김), 리얼톡 카드의 세부 5줄, 알림 카드의 거르기 5줄.
- **표지 동작**: 단계로 숨길 때 그 순간의 활성 여부를 '상황'으로 기억하고 단계가 풀리면 돌려준다. 단계가 숨기지 않은 동안에는 `SetActive`를 건드리지 않는다 — 그래서 반드시 `SetContext`로 바꿔야 하는 곳은 단계로 숨을 수 있는 줄(고급·숨김)을 켜고 끄는 코드뿐이다(대기 모션 간격·다이나믹 해상도). 스펙 §4-5의 나머지 행(글자 크기·3D 보기·자비스 다른 기기 경고)도 단계가 바뀌어도 맞게 함께 바꿨고, 말 시작·끝 감지 파일 카드의 두 화면은 행 안 오브젝트라 그 카드를 다시 짜는 C4b로 넘긴다.
- **[서버 설정 적용]은 이 단계에서 Basic**: 스펙 §3-5는 숨김이지만 지금은 서버 칸을 저장하는 유일한 길이다(`SettingsFooterModel`이 서버 탭에서 [확인]을 잠근다). [확인]이 서버 칸을 저장하게 되는 C5에서 Hidden으로 바꾼다 — C2가 저장값으로 거르기 시작해도 사용자가 서버 주소를 저장할 수 있게.
- **코드 줄 Id**: 자비스 구역 11개(모드와 예시를 나누고, '한 번 더 묻기'는 머리·켜기(기본)와 세부(고급)로 나눈다 — 스펙 §3-3), 내 목소리 카드의 최근 판정 줄 하나. 출력 카드·내 목소리 카드·단축키 카드는 카드 통째 줄(기본)이 덮어 줄마다 Id가 필요 없다 — 스펙 §4-4가 든 `TemplateRowFactory`·`HotkeyRowsController` 깔때기는 지금 고급 줄이 없어 손대지 않았다(고급 줄이 생기는 단계가 `TagCodeRow`를 부른다). 자비스는 행 만들기 함수마다가 아니라 구역을 닫을 때 카드 직계 자식 전부에 표지를 단다 — 목록 상자(`List_*`)처럼 `CloneRow`를 지나지 않는 줄도 빠지지 않게.
- **페이지 통째 단계**: 개발자 도구(고급 전용)·도움말·정보는 줄 단위로 나누지 않는다(표지 없는 줄 찾기도 보지 않는다). 탭 버튼 숨기기는 C2, 이 단계의 글 쏟기는 기본 보기에서 개발자 도구 탭을 건너뛴다.
- **거르기 시점과 표지 목록**: `UiRuntimeBootstrap.Install` 끝(편집기 단축키 뒤·무인 인자 앞) — 모든 설정 줄이 생긴 뒤. 코드 줄은 그 전(탭 Bind)에 `TagCodeRow`로 표지가 달려 있고 `Install`이 함께 적용한다. 표지 목록을 정적으로 들고 있지 않고 적용할 때 설정 창 아래를 훑는다(재시작·초기화의 씬 다시 읽기에 파괴된 표지가 남지 않게). 기동 자가 점검의 "씬에 없는 대상"은 `SettingsLayoutCheck.Run`(설정 바인딩 직후)에서 같은 찾기로 센다.
- **인자 없는 동안(이 단계 기본)**: 표지만 달고 보기를 적용하지 않는다 — 숨김 줄(MyIP·다이나믹 해상도)도 지금처럼 보인다(사용자 화면 변화 없음). 개발 빌드(에디터 포함)는 표지 없는 줄을 경고 한 줄로 남긴다(배포 빌드는 `BuildOptions.None`이라 조용하고, 글 쏟기가 센다).
- **검사·촬영 인자 읽기**: `-uiview`·`-uilang`·`-uitextdump`는 순수 `Settings/UiDebugArgs` 하나에서 — 이름은 대소문자 무시, 값이 틀리면 '지정 없음', 이름 바로 뒤 인자가 '-'로 시작하면 값이 없는 것. `-uilang`은 첫 실행의 언어 저장(OS 언어) 뒤에 덮어 저장되지 않는다.
- **런타임 예약 줄 앞붙이 `ViewRow_`**: C2가 카드 안에 끼울 "고급" 소제목·숨긴 값 알림 줄의 이름. 기동 자가 점검의 행 순서 비교와 표지 없는 줄 찾기가 지금부터 건너뛴다.
- **탭 이름 별칭은 옛 탭이 없어진 뒤에만**: 지금(14탭)은 `Sound`가 사운드 탭을 그대로 연다 — 이 단계에서 자비스·촬영 스크립트의 동작이 바뀌지 않는다. `-settingstab` 항목은 그대로 탭으로 읽히면 끝 글자를 b·m 지시로 보지 않는다. 자비스 `open_tab`은 예전(`Enum.TryParse`)처럼 숫자도 받고, 범위 밖·음수·부호 붙은 숫자는 거절한다. `TabsEnum`은 GUI라 순수 표는 `Enum.GetNames`(값 순서)를 받고 같은 자리의 `GetValues`로 값을 꺼낸다.
- **글 쏟기의 글**: `GetParsedText()` 대신 서식 태그를 걷은 `t.text` — 말줄임으로 잘린 글도 통째로 본다(금지어가 잘린 쪽에 숨지 않게). 드롭다운은 모든 선택지(관리 패널 수집기는 고른 값 하나지만 캐릭터 앱 드롭다운의 선택지는 대부분 고정 문구라 모두 본다 — 사용자 데이터 드롭다운은 표지로 뺀다), 입력칸 빈칸 안내 글은 칸이 차 있어도 센다. 설정 창은 페이지 내용(`settings/<페이지>`)과 창 틀(`settings/chrome` — 메뉴·아래 줄·제목)로 나눠 같은 메뉴 글이 탭마다 겹쳐 세지지 않게 한다. 표지 없는 줄은 같은 파일에 `"text": ""` + `"unclassified"`로(검사기 형식 그대로 — 빈 글은 위반이 없다).
- **사용자 데이터 표지 범위**: 기본 보기에 나오는 것만 — 캐릭터·마이크·출력 장치·표시 모니터 드롭다운, 자비스 예약·메모 줄 글, 대화 기록 창 대화 내용·목록. 고급에만 나오는 것(캡처 디스플레이·실행 기록·기억한 허용·그래픽카드 이름)은 기본 보기 검사에 나오지 않아 달지 않았다. 호출 이름 안내 줄(서버가 준 캐릭터 이름이 든다)은 틀이 앱 글이라 달지 않는다.
- **(가) 순수 글 내보내기**: 모으기만 하고 통과한다(검사는 파이썬 검사기 — 이 단계는 기준치). 트레이 표의 빈 동작은 Layout `TrayMenuModelTests.DummyActions`와 같은 꼴 — 트레이 동작 칸이 바뀌면(C2·C7) 컴파일 오류로 알 수 있다.
- **(다) 정적 게이트 범위**: 번역표 키와 영어 + 도움말 요약본(설명서 말투라 ③ 밖, `+`로 이은 리터럴은 하나로) + 자비스 도구 결과(`도구 결과` 주석 줄 — 모델이 옮겨 말하는 글이라 ②만, 스펙 §3-3). 말풍선 대사 = `Live2D/ActionManager.cs`에서만 나온 키. 위반 id = `검사|언어|규칙|문맥|한국어 원문`. 기준치 파일에 `exceptions`(근거 필수) 칸을 미리 둔다. 고쳐진 항목이 기준치에 남아도 실패로 센다 — 기준치는 줄기만 한다(`--prune`). ④(관리 패널 화면 이름 상수 표)는 그 표를 만드는 C3에서.
- **새 `.meta`는 계획에 GUID로**: Unity 검사를 스크래치 사본에서 돌리므로 실제 저장소에는 Unity가 `.meta`를 만들어 주지 않는다. GUID는 저장소의 다른 `.meta`와 겹치지 않는 것을 골랐다(20개).
- **Unity 검사 방식**: 스크래치 사본(`Library` 포함 첫 복사 한 번) + `%TEMP%\omac1` 정션 + 검사마다 `Assets`·`Packages`·`ProjectSettings` `/MIR`, `ProcessorAffinity 0xFFF`·`BelowNormal`, 한 번에 하나. 빨간 단계는 컴파일 실패(`error CS…`, 결과 XML 없음)로 확인한다 — C#은 정의가 없으면 테스트가 돌기 전에 컴파일이 멈춘다. 계획 검증에서 사본 환경 문제 셋을 찾아 도우미가 맡는다: Unity에는 정션의 **긴 이름 경로**를 준다(8.3 짧은 이름 경로면 에디터의 `Resources.Load`가 null — 테스트 9개 실패), `scripts\package-release.ps1`을 사본 옆에 둔다(`ReleaseLayoutTests` 3개), **사본의 제품 이름을 `OpenMascotAI C1 Check`로 바꾼다**(같은 이름이면 EditMode의 `TestResults.xml`과 확인용 빌드의 PlayerPrefs·LocalLow가 사용자 앱 것과 겹친다 — 확인용 빌드는 실제로 Unity 창 위치·모니터 키를 썼다). 도우미 `.ps1`은 BOM을 붙여 저장한다(Windows PowerShell 5.1).
- **무인 촬영의 첫 장**: `-settingstab`은 창을 막 열었으면 여는 애니메이션(`UiTheme.WindowShowDuration`)이 끝난 뒤에 사각형을 남긴다(Task 7) — 계획 검증에서 첫 장만 작고 반쯤 투명해 뒤의 다른 창이 비쳐 찍혔다.
- **'전' 캡처 목록**: 14탭 + 긴 탭의 가운데·맨 아래(캐릭터·그래픽·자비스·음성·서버·기타·개발자 도구) + 시작 화면 실패(띄운 지 12초) + 대화 기록 창·매핑 창, 서버 꺼진 상태·사용자 앱 꺼진 상태.
- **영어**: Idle motion interval · Max frame rate · Display quality details · Ask-again details · Keep the run log · Character style (LoRA)(관리 패널과 같음) · Port(스펙 §5-3) · RealTalk details · Notification filters · Send emotional state · Details(관리 패널과 같음) · Copied. 펼침 표시 ▸·▾는 번역하지 않는다.

## 이 단계가 하지 않는 것(다음 단계·후속)

- **C2(탭 구조)**: '고급 설정 보기' 스위치(메뉴 아래, 풍선 도움말은 `HoverHint`)와 저장값(`misc.showAdvanced` — 바로 저장하는 도우미 포함)으로 거르기, 고급 전용 탭 버튼 숨기기·끄면 캐릭터 탭으로, 11탭·`TabsEnum` 다시 매기기·씬 베이크(`SettingsLayoutSpec` 넓히기 — 이 표의 대상 이름(`Sound`·`Password`·`Reset` 페이지, 옮기는 카드, 새 `CharacterViewCard`)도 같은 커밋에서 고친다), 자비스 `Debug` 규칙과 `Reset` 별칭의 초기화 카드 스크롤, 기본 카드 안 고급 줄 모으기(베이크)와 "고급" 소제목(`ViewRow_`) 끼우기. **숨긴 값 알림(스펙 §4-6 — 비교 규칙·알림 줄·[보기])은 스펙 §11의 단계 목록에 자리가 없다** — 스위치가 생기는 C2 계획에서 넣을지 정한다(이 표의 알림 이름 13개가 그 재료다).
- **C3(시작 화면·연결)**: 원인 판정·패널 찾기, 시작 화면 원인별 글 쏟기(`intro/<원인>`)와 (가)의 원인별 11칸, `DetailToggle` 첫 사용(시작 화면 실패 — 자동 진행 멈춤에 `ExpandedChanged`), 캐릭터 앱이 부르는 관리 패널 화면 이름 상수 표와 (다)의 ④.
- **C4(탭별 기본 화면)**: 분류 확정(이 표의 단계를 스펙 §3대로 다시 보고 고친다)·문구·씬 글자 표, 말 시작·끝 감지 파일 카드의 `SetContext`(C4b), 표에 없는 새 줄의 단계.
- **C5(저장 방식)**: [서버 설정 적용] Hidden·하단 줄 규칙, '바로 저장' 표시(`HoverHint` 풍선).
- **C8(표정·모션 설정 창)**: 같은 '고급 설정 보기'를 그 창에 넓히기('진단'·'부위별 터치 반응' 카드), 파일 이름 표시 이름과 그 사용자 데이터 표지, 원래 파일 경로 풍선(`HoverHint`).
- **C9(마무리)**: 금지어 0건 게이트 — (가)·(나) 위반 0, (다) 기준치 비고 예외만, 용어 사전(`terms.json` glossary)에 새 이름, '후' 캡처 검토, 실측 점검표.
- 이 단계는 사용자 화면이 바뀌지 않아 사용자 실측 점검표 항목이 없다. 확인용 실빌드(Task 10·11)는 사용자 앱이 꺼져 있어야 돈다(단일 인스턴스 가드).
- `OpenMascotAI_Client/CLAUDE.md` 6번의 "디버그 탭 측정 모드" 문구는 탭 이름이 바뀌는 C2에서 사용자 확인을 받아 고친다(스펙 §13).
- 설명서(덩어리 3).

## 계획 검증 기록(2026-10-16)

- 시작 상태: HEAD `13dd19f4`, 마지막에 `1a7fcee6`(관리 패널 7단계 커밋 — 클라이언트·`scripts/`는 그대로, 둘 다 스펙 커밋 `62db81be`와 같다)의 복사본(`git archive` — `scripts`, 클라이언트 `Assets/Scripts`·`Scenes`·`Prefabs`·`Resources/Localization`·`Tests`, 서버 `Ui`·`Core`·`openmascotai.py`): `scripts/i18n`·`scripts/ui` `135 passed, 1 skipped`. 캐릭터 앱 번역표 899쌍을 덩어리 0 검사기로 통째로 돌리면 위반 131건·금지어가 든 한국어 60개(스펙 §5-4와 같다).
- 씬 구조: `MainScene.unity`를 파이썬으로 펼쳐(프리팹 인스턴스·중첩 프리팹·이름과 활성 덮어쓰기·추가 오브젝트) 설정 페이지 14개의 카드·행·버튼 이름을 확인해 표의 대상을 적었다. 표 113줄 가운데 씬 대상 91개가 모두 있고, 기동 때 런타임이 더하는 줄(음성 `CallNameHint`·서버 `RebootConfirmCard`·잠금 확인 카드의 `DefaultPasswordHint`)을 넣어 셌을 때 표지 없는 설정 줄 0(자비스 카드는 코드 표지라 뺐다). `ActionManager`의 대기 모션 간격 4줄·`SettingController.FontSizeObject`가 가리키는 오브젝트가 표의 행(`ReactionCard/IdleMotion*`·`BubbleInputCard/FontSize`) 자체임도 씬 참조로 확인했다.
- `AppSettings` 칸: C# 원문을 파이썬으로 걸어(리플렉션 테스트와 같은 규칙 — Obsolete 제외, 섹션 class는 들어가고 섹션 목록은 `[]`, `windows`는 통째) 133칸 = 표의 설정 경로 133(빠짐·모름·겹침 0).
- 재생(`replay.py`, HEAD 복사본에 Task 0부터 차례로 — `13dd19f4`와 `1a7fcee6` 두 번): 편집 38곳·새 파일 41개(`.meta` 20 포함)·채움 2번 — 모든 '바꾸기 전'이 그 시점에 줄 단위로 정확히 한 번 나왔고, `\u`가 든 블록은 없다. 끝 상태에서 `i18n_scan.py missing client` = `[]`(채움 10 + 2), 정적 게이트 `--list` 위반 272건(한국어 금지어 59·영어 금지어 41·옛 화면 이름 60·합니다체 112 — HEAD와 같다, 이 계획이 더한 문구는 하나도 들지 않는다), `--write-baseline` 뒤 `pytest scripts/i18n scripts/ui` `150 passed, 1 skipped`.
- **Unity 확인(2026-10-16, 사용자 앱·서버 꺼짐, 한 번에 하나·CPU 제한)**: Task 0을 이 계획 그대로 돌리고(스크래치 사본·정션·도우미), 커밋 대신 재생 결과(`trial/`)에서 HEAD와 다른 클라이언트 파일 56개(바뀜 17·새 39)를 사본에 덮어 Task 1~8 끝 상태를 만들었다.
  - 기준선(HEAD `f297c778`, 클라이언트는 위와 같다): 처음엔 `failed=13` — 사본 환경 문제 둘(8.3 짧은 이름 경로 → `GraphicsPresetDesignTests`·`FrameLimitMigrationRulesTests` 9개, 사본 옆에 `scripts\package-release.ps1`이 없음 → `ReleaseLayoutTests` 3개)을 도우미에서 고친 뒤 `total=3238 passed=3235 failed=1 skipped=2`(실패는 `OrtUnityEnvTest.GetOrtLibPathExists`뿐) — `B` = 3238.
  - 이 계획 뒤 EditMode 전체: `total=3306 passed=3303 failed=1 skipped=2`(= `B`+68, 실패는 같은 1건), `error CS` 0, 새로 쓰거나 고친 파일의 `warning CS` 0. 결과 XML에서 각 Task의 `-testFilter`가 고르는 수가 계획의 Expected와 같다(70·15·32·18·10·4·1, 모두 통과). (가) `pure.json` 300개(한국어 150·영어 150) — 로그에 `[UiTextDump] pure 300 → …`, `check_simple_view.py` 종료 코드 1 `검사 300개 · 위반 47건`.
  - Win64 빌드(사본의 제품 이름 `OpenMascotAI C1 Check`): `[PlayerBuild] Succeeded errors=0`(경고는 기존 셰이더·`CS4014`뿐).
  - 실빌드(Task 10 Step 5~8): `plain_ko` 18장 · 글 363 · 표지 없는 줄 0 · `Etcb`·`Jarvism`·`Sound`·`Debug` 이름 항목 모두 · 기동 자가 점검 두 줄 "스펙과 일치"·"씬과 일치"; `simple_ko` 14 · 190 · 0(개발자 도구 탭 건너뜀, 고급·숨김 글 없음); `simple_en` 14 · 189 · 0(저장 언어는 그대로 `ko`); `advanced_ko` 14 · 360 · 0(고급 글 있음, MyIP 없음); `windows_ko` 2 · 51(매핑 45·로그 6) · 0. 모든 실행 `Exception 줄 0개`, c1check 종료 코드 0.
  - Task 11: 설정 창 24장·대화 기록 창·매핑 창 캡처(시작 화면 한 장 `--intro-at`은 화면 전체를 찍어 사용자의 다른 창이 함께 찍히므로 이 확인에서는 빼고 구현 때 찍는다). 기준치 미리 보기 — (가) 300글·위반 47(시작 화면 15·접속 코드 10·대화 8), (나) `plain_ko`·`plain_en` 363·359글·위반 155·77(개발자 도구 123·56 — 파일 이름), `simple_ko`·`simple_en` 190·189글·위반 18·12(그래픽 프리셋 이름 7·2가 가장 많다), `windows_ko` 51글·위반 30(매핑 창 파일 이름 28), (다) 정적 게이트 272.
  - 이 확인으로 고친 곳: 도우미(`.ps1` BOM, 긴 이름 경로, `scripts\package-release.ps1` 복사, 사본 제품 이름 — Task 0, 빌드 단계 글 — Task 10 Step 3, 정리 — Task 11 Step 4), `PureUiTextDumpTests`의 기록 줄(`TestContext.Progress`는 `-logFile`에 남지 않아 `Debug.Log`로 — Task 8 Step 3의 Expected 그대로), `-settingstab` 첫 장의 기다림(Task 7 Step 5 편집 하나 더 — 고친 뒤 24장 모두 같은 크기·불투명 확인), robocopy 종료 코드 안내. 제품 이름을 나누기 전의 EditMode 다섯 번은 테스트 러너의 사본 `TestResults.xml`을 사용자 앱의 LocalLow 폴더에 덮어썼다(이 프로젝트의 EditMode가 늘 쓰는 파일 — 그 폴더의 다른 파일과 PlayerPrefs는 건드리지 않았다).
- 다시 돌려 보는 도구(검토용, 저장소 밖): 스크래치 `c1plan/` — `repo/`(HEAD 복사본)·`new/`(새 파일 원본)·`tmpl/`(계획 조각)·`guids.txt`·`numbers.json`·`build.py`(→ `plan.md`)·`replay.py <plan.md> [--upto N] [--tests]`(→ `trial/`, Task별 `snap/tN/`)·`scene_tree.py`(씬 펼치기)·`settings_paths.py`·`verify_levels.py`(표 ↔ 씬·`AppSettings`)·`overlay.py <사본 Assets>`(재생 결과에서 HEAD와 다른 클라이언트 파일만 Unity 사본에 덮기)·`filter_counts.py <결과 XML>`(Task별 `-testFilter` 수 대조)·`tools/c1run.py`·`tools/c1check.py`(Task 10·11 도구 원본).
