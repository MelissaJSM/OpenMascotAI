# 캐릭터 앱 사용자 중심 UI C3 — 시작 화면·연결(원인 판정·관리 패널 찾기·원인 화면·넘겨주기·서버 연결 탭 상태 줄) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 캐릭터 앱(`OpenMascotAI_Client`) 덩어리 2의 세 번째 단계(스펙 §11의 3) — 서버에 붙지 못했을 때 "서버에 연결할 수 없습니다" 한 줄 대신 **원인을 가려**(서버 주소가 이 컴퓨터인가 × `/health` 한 번의 결과 × 이 컴퓨터면 켜진 관리 패널의 상태 — 스펙 §8의 11칸) 시작 화면에 제목·할 일·원인별 버튼 하나([서버 주소 바꾸기]·[관리 패널 열기]·[접속 코드 넣기])·설명서 링크·'▸ 자세히'·맨 아래 안내를 보이고, 원인별 버튼·'▸ 자세히'를 누르면 30초 자동 진행을 멈춘다. [관리 패널 열기]는 서버 런처와 같은 규칙(창 제목 → 포트 3990~4009 → 기본 브라우저, **아무것도 실행하지 않는다**)으로 켜진 관리 패널을 앞으로 가져오고, [서버 주소 바꾸기]·[접속 코드 넣기]는 서버 없이 시작한 뒤 설정 창 '서버 연결' 탭의 그 칸에 커서를 둔다. 연결된 뒤에는 서버 연결 탭 상태 줄과 상태등 풍선이 같은 원인 한 줄("연결 끊김 — 서버가 꺼져 있어요")을 쓰고, 상태 카드에 [관리 패널 열기](이 컴퓨터일 때)·'▸ 자세히'가 붙는다. 시작 화면·상태 줄·하단 줄의 옛 말투·옛 이름(합니다체, '서버 탭', '접속 토큰', '정상', 'API 모드', '클라')을 고친다. 그 앞에 **Task 0**에서 C1·C2 코드 검토의 후속(정적 게이트의 의문형 합니다체·기준치 덮어쓰기 막기·확인 대화 상자 프리팹 기본 글, 설정 줄 보임 판정을 순수 어셈블리로, 숨긴 값 알림의 옛 기본값 오탐·강조색 남음, 확인 카드가 안 보이던 것 등)을 따로 커밋하고 확인한다.

**Architecture:** 판정은 순수 `Intro` 어셈블리(엔진 비의존 — EditMode): `/health` 결과 갈래 넓히기(`IntroFlowModel.ClassifyHealth`·`ClassifyTransport` — 전송 오류 글로 연결 거절·시간 초과·주소 못 찾음, 401·429·그 밖의 응답), 관리 패널 계약과 상태 읽기(`Intro/Model/ControlPanelState` — 서버 `find_running_panel`·`verify_manager`와 같은 창 제목·포트·5초, 관리 패널 홈 `service_state.js`와 같은 판정), 원인 판정과 모든 문구(`Intro/Model/ServerCause` — 11칸·버튼·링크·자세히·상태 줄 말, 관리 패널 화면 이름은 `PanelScreens` 한 곳 — 정적 게이트 ④가 관리 패널 번역 표와 대조). 런타임은 Assembly-CSharp: 찾기·열기 서비스 하나(`Server/ControlPanelFinder` — 빈 포트는 바인드 시험으로 건너뛰고 쓰는 포트만 `GET /api/state`, 창은 `Win32.ListWindows`·`Win32.Focus`, 브라우저는 `Application.OpenURL`), 시작 화면(`Intro/IntroView`·`IntroFlowController` — 씬은 그대로, 상태 글 칸에 제목·본문 두 줄 리치 텍스트, 런타임 묶음 `CauseStack`), 넘겨받기(`UiRuntimeBootstrap.Handoff` — `Settings/RuntimeState.PendingSettingsHandoff`), 연결 원인(`Server/ServerClient.Cause` — 접속 실패 뒤의 `/health` 확인 결과와 서버 연결 탭이 찾은 관리 패널 상태로 같은 순수 판정), 서버 연결 탭 상태 카드(`GUI/SettingsUi/ServerStatusExtras`). 실빌드 확인은 사용자의 서버·관리 패널을 건드리지 않게 스크래치 포트(47545·47990~47993)의 가짜 서버(`c3fake.py`)와 검사 인자(`-panelports`·`-introaction`·`-uitextdump`)로 11칸을 하나씩 만들어 본다. 스펙: `docs/superpowers/specs/2026-10-16-character-app-ui-design.md` §3-5·§5·§8·§11 C3·§14·§15, 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §3·§5.

**Tech Stack:** Unity 6000.3.5f2(C# — 순수 asmdef `OpenMascotAI.Intro`·`OpenMascotAI.Settings`·`OpenMascotAI.Layout`·`OpenMascotAI.Server.Protocol` + Assembly-CSharp의 Intro·Server·GUI, IL2CPP Win64), NUnit EditMode, Python 3.13(conda `ProjectLucia` — `scripts/i18n` 번역 도구·게이트, `scripts/ui` 정적 게이트·계약 테스트, 확인 도구 `c3run.py`·`c3check.py`·`c3fake.py`), PIL(캡처).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. **C2 계획(`docs/superpowers/plans/2026-10-16-character-app-c2-tabs.md`)을 끝까지 구현한 커밋(HEAD `32624a91` 또는 그 뒤)에서 시작한다** — 확인: `Test-Path OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs, OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AdvancedViewSwitch.cs, OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/NavRailMetrics.cs`가 모두 `True`. 시작 전에 `git status --short`에 이 문서(아직 커밋하지 않았다면 `?? docs/superpowers/plans/2026-10-16-character-app-c3-start-screen.md`)와 추적하지 않는 `result.json`(있다면) 말고는 없어야 한다(다른 일의 미커밋 변경이 이 계획의 커밋에 섞이지 않게 — 관리 패널 8단계(`docs/superpowers/plans/2026-10-16-control-panel-8-finishing.md`)를 구현하는 중이면 그 Task의 커밋이 끝날 때까지 기다린다). 관리 패널 8단계는 `scripts/i18n/i18n_scan.py`(Task 1 — `4045392d`, 출력만)·`scripts/ui/terms.json`(Task 6 — `10960086`, '관리 서버' 금지, 캐릭터 앱 글에는 없다)과 `scripts/ui`의 테스트, 관리 패널 번역 표를 고친다 — 이 계획은 그 파일들을 고치지 않고 '바꾸기 전'도 그 파일들에 없다. 그래서 그 일과 차례가 섞여도 편집은 그대로 맞고, 달라지는 것은 수뿐이다: scripts 테스트 수는 아래처럼 시작 때 잰 수에 더한 값으로 읽고, 정적 게이트는 `새 위반 0`·`고쳐짐`의 항목이 같으면 된다(기준치 수가 그 일의 커밋만큼 다르면 그 차이를 보고에 적는다).
- 이 계획의 모든 '바꾸기 전' 글은 HEAD `32624a91`(그리고 이 계획을 쓰는 동안 나아간 `4045392d`·`10960086`)의 `git archive`에 Task 0부터 차례로 적용하며 그 시점에 파일 안에서 줄 단위로도 글 조각으로도 정확히 한 번 나오는 것을 스크립트로 확인했다(아래 계획 검증 기록). **실행 전에 각 Task의 '바꾸기 전'을 실제 글에서 한 번 더 확인하고, 맞지 않으면 짐작해 고치지 말고 그 자리의 실제 글을 보고 '바꾸기 전'만 실제 글로 맞춘다(바꾼 뒤의 뜻은 그대로) — 판단이 서지 않으면 멈추고 보고한다.** 같은 파일의 편집은 적힌 순서대로(위에서 아래로) 한다 — 뒤 편집의 '바꾸기 전'은 앞 편집이 끝난 글 기준이다. 새 파일은 처음부터 끝까지 블록 그대로 쓴다(고친 파일을 통째로 다시 쓰지 않는다).
- 표기: "편집 `경로`" = Edit 도구로 '바꾸기 전'을 '바꾼 뒤'로(여러 줄이면 묶음 전체가 한 번에 맞아야 한다), "새 파일 `경로`" = Write 도구로 그 내용 그대로, "채움 `이름`" = 저장소 밖(스크래치 폴더)에 그 이름으로 Write한 뒤 번역 도구 `fill client`에 넘긴다.
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY` — PowerShell `$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"`) — 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`. **번역 도구(`scripts/i18n/i18n_scan.py`)·정적 게이트(`scripts/ui/check_client_copy.py`)는 환경 변수 `PYTHONIOENCODING=utf-8`을 주고 돌린다**(이 PC의 cp949 콘솔에서 '−' 출력 때 멈춘다 — PowerShell `$env:PYTHONIOENCODING = "utf-8"`를 한 번 해 둔다). 관리 패널 테스트는 `OpenMascotAI_Server` 폴더에서 돈다(그 폴더의 `pytest.ini`).
- **번역 표(`OpenMascotAI_Client/Assets/Resources/Localization/en.json`)는 도구로만 바꾼다**(손 편집 금지). 옛 글이 코드·프리팹에서 사라지는 Task(0a·3·5·7)는 `sync`를 한 번 돈다(남은 옛 항목을 지우고 새 키를 빈 영어로 넣는다) — 그다음 새 키가 있으면 `fill client`로 영어를 채운다. 확인은 `$PY scripts/i18n/i18n_scan.py missing client`가 `[]`, `report`가 `OK`. 채움 파일은 `[{"ko", "ctx", "en"}]` 목록 모양, 한국어·기호를 글자 그대로(이스케이프 없이) 쓴다. 관리 패널 번역 표(`OpenMascotAI_Server/Ui/web/i18n/en.json`)는 이 계획이 바꾸지 않는다(`missing web`이 늘 `[]`).
- 파일은 Edit·Write 도구로 고친다. **셸 heredoc으로 코드를 쓰지 않는다**(이 환경의 셸은 역슬래시를 바꿔 쓴다). 이 환경의 Write/Edit는 역슬래시-u 이스케이프(`\` 뒤 `u`와 16진 넷)를 풀어 저장한 사고가 있었다 — 이 계획의 코드 블록에는 그 꼴이 없다(테스트의 그 글자는 `U("C624")` 같은 도우미로 만든다). C#·파이썬의 `\n`·`\"`·`\\`·정규식 `\s`는 그대로 쓴다.
- 클라이언트 규칙(`OpenMascotAI_Client/CLAUDE.md`): 네임스페이스 = 폴더, 순수 로직은 asmdef에 두고 EditMode 테스트, MonoBehaviour·런타임 UI는 Assembly-CSharp(런타임 생성 — 씬에 굽지 않는다). 화면에 보이는 새 한국어는 `Loc.T`/`Loc.F`, 상수로 두는 문구는 선언 줄에 `// loc-key`, 화면에 안 보이는 한국어(로그·오브젝트 이름·비교용 상수)는 `Debug.Log*` 안이거나 `// loc-ignore`. `Assets/Tests`는 번역 검사 밖이다. **IL2CPP**: 브라우저는 `Application.OpenURL`(또는 `GUI/Widgets/ExternalLinks.OpenUrl`) — `Process.Start`(UseShellExecute)는 없다. 런타임 리플렉션을 쓰지 않는다(리플렉션은 EditMode 테스트에서만). 창 찾기·앞으로는 이미 있는 `Native/Win32.ListWindows`·`Win32.Focus`만(새 P/Invoke 없음).
- **새 `.cs`에는 `.meta`를 계획에 적힌 GUID로 함께 만든다**(Write 도구, 아래 블록 그대로 — 스크립트 `.meta`는 Unity 6 꼴 두 줄, 끝 줄바꿈 없음). Unity 검사는 스크래치 사본에서 돌리므로 Unity가 만든 `.meta`는 실제 저장소로 오지 않는다. 커밋의 `git add`에 `.meta`를 함께 넣는다.
- **씬은 바꾸지 않는다**(스펙 §8-3 — 시작 화면의 새 줄은 런타임에 만든다). 프리팹 하나(`Assets/Prefabs/AlartDimmer Variant.prefab` — Task 0a)는 **베이커로만** 바꾼다: 새 진입점 `SettingsLayoutBaker.BakePrefabTexts`(글자 표 `SettingsLayoutSpec.PrefabTexts`)를 스크래치 사본에서 돌리고 바뀐 프리팹 하나만 실제 저장소로 옮긴다. 옛 행 베이커·탭 베이커(재실행 금지 목록)는 돌리지 않는다. **투명 창: 보이고 숨기는 것은 `SetActive`만**(알파 0 프레임 금지 — 원인 화면 묶음·관리 패널 줄·자세히 모두). 말풍선 대사(`Live2D/ActionManager.cs` — 끊김·전송 실패 대사는 공통 §10대로 그대로), 말풍선·입력창 머리 기준 배치, 대화 중 모션 쉬기는 손대지 않는다.
- **Unity는 실제 프로젝트가 아니라 스크래치 사본에서만 돌린다**(에디터가 실제 프로젝트를 열고 있어도 되게, 실제 `Library`를 건드리지 않게). Task 0이 사본(`%TEMP%\omac3` 정션)·빌드 폴더(`%TEMP%\omac3b` 정션)·도우미 스크립트를 만든다. 무거운 실행(Unity·빌드·실빌드)은 **한 번에 하나**, CPU를 제한한다(`ProcessorAffinity = 0xFFF`, `PriorityClass = BelowNormal` — 이 PC는 병렬 부하에서 멈춘 이력이 있다). 다른 무거운 작업(다른 에이전트의 빌드·테스트·브라우저 확인)이 돌고 있으면 기다린다.
- **사용자의 실제 서버·관리 패널·데이터는 건드리지 않는다.** 실빌드 확인은 확인용 빌드(제품 이름 `OpenMascotAI C3 Check` — PlayerPrefs·LocalLow를 사용자 앱과 따로 쓴다)의 `settings.json`에 스크래치 포트 47545를 쓰고, 관리 패널은 검사 인자 `-panelports 47990-47993`로 가짜 패널(`c3fake.py`, 127.0.0.1에서만 듣고 3545·3546·3990~4009는 받지 않는다)만 보게 한다. 무인 확인은 [관리 패널 열기]를 누르지 않는다(창 제목 찾기가 사용자의 관리 패널 창을 앞으로 가져올 수 있다 — 사용자 실측 점검표로). 사용자의 캐릭터 앱이 켜져 있으면 확인용 빌드가 단일 인스턴스 가드로 끝나므로 멈추고 사용자에게 잠시 꺼 달라고 보고한다(대신 끄지 않는다).
- Expected의 EditMode 수는 Task 0에서 잰 기준선(`B` — C2 끝 상태, C2 계획 검증 기록에서 3354)에 더한 값이다 — 이 계획이 더하는 EditMode 테스트는 125개(Task 0 +23 — 0a +2·0b +17·0c +3·0d +1, Task 1 +16, Task 2 +21, Task 3 +44, Task 4 +11, Task 5 +9, Task 6 0, Task 7 +1). 기존 실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`(서드파티)는 기준선에 들어 있다. `scripts/i18n`·`scripts/ui` 테스트 수는 Task 0 Step 5에서 잰 수(`P passed, S skipped` — HEAD `32624a91`에서 `150 passed, 1 skipped`, 관리 패널 8단계 Task 1 뒤 `4045392d`에서 `151 passed, 1 skipped`)에 더한다: Task 0 `P+5` → Task 2 `P+8` → Task 3 `P+11`(건너뜀 `S`는 그대로). 정적 게이트 기준치 267 → 267(Task 0) → 236(Task 3) → 227(Task 5) → 206(Task 7). 관리 패널 `tests/manager/test_web_ui_static.py`는 Task 0에서 잰 수 그대로(이 계획은 관리 패널을 고치지 않는다).
- 추적하지 않는 `result.json`(저장소 루트 — 있다면)과 다른 일의 파일은 건드리지 않는다. `git add`는 각 Task에 적은 파일만. 푸시하지 않는다.
- 커밋 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.
- **개인정보**: 이 계획과 커밋에는 실제 주소·장치 이름·이 PC의 사설 주소를 쓰지 않는다(예시 주소는 문서용 `192.0.2.x`). 실빌드 확인(Task 0·8·9)의 R1 칸은 이 PC의 사설 주소를 그 자리에서 읽어 쓰고 어디에도 적지 않는다. 캡처·글 쏟기·로그 파일은 스크래치에만 둔다 — 화면에 사용자의 다른 창·주소가 찍힐 수 있어 커밋하지 않고 보고에도 옮기지 않는다.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `scripts/ui/check_client_copy.py`·`test_check_client_copy.py` | ③ 합니다체 규칙이 의문 "…니까"도(연결어 "…니까 "는 빼고), 기준치가 있으면 `--write-baseline`은 `--force`가 있어야(Task 0a) · ④ 캐릭터 앱이 부르는 관리 패널 화면 이름(`PanelScreens`)이 관리 패널 번역 표와 같은지(Task 3) |
| `Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs`·`Editor/SettingsLayoutBaker.cs` | 프리팹 글자 표 `PrefabTexts`와 굽는 길 `BakePrefabTexts`(확인 대화 상자 본문 기본 글 — Task 0a) |
| `Assets/Prefabs/AlartDimmer Variant.prefab` | 위 베이커가 굽는다(손 편집 없음) |
| `Assets/Scripts/OpenMascotAI/Settings/LevelVisibility.cs` (새) | 설정 줄 하나의 단계 × 상황 보임(순수 — 숨길 때 기억·풀 때 되돌림·상황 바꾸기·지금 상황) |
| `Assets/Scripts/OpenMascotAI/Settings/SettingsViewRules.cs` (새) | 숨은 탭·메뉴 칸 보임·끈 뒤 옮겨 갈 탭·"고급" 소제목 보임(순수) |
| `Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs` | `CardLevel`·`NeedsOwnTag`(Task 0b), `PageLevelPages`(Task 0c) |
| `Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingLevelTag.cs`·`SettingsViewFilter.cs`·`AdvancedViewSwitch.cs`·`GUI/Widgets/HoverHint.cs`·`GUI/Bootstrap/UiRuntimeBootstrap.cs` | 순수 판정을 쓰게, 새 씬 읽기 전 정적 상태 비우기, 스위치 구독 다시 달기, 풍선 층(Task 0b) |
| `GUI/SettingsUi/SettingsBindingInstaller.cs`·`SettingController.Tabs.cs`·`SettingsLayoutCheck.cs`·`Settings/SettingsTabNames.cs` | 캡처 모니터 사용자 데이터 표지, 말 감지 파일 카드 `SetContext`, 기동 자가 점검의 탭 별칭·페이지 단계 대조(Task 0c) |
| `GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs`·`Settings/HiddenValues.cs`·`GUI/SettingsUi/HiddenValuesNotice.cs` | 확인 카드 `InlineConfirmCard.Show`, 옛 기본값은 바꾼 값이 아님, [보기] 강조 되돌리기·보이는 첫 칸(Task 0d) |
| `Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs` | `/health` 갈래 넓히기·`HealthProbe`(Task 1), 해요체 단계 문구·버튼 이름(Task 3), 옛 실패 종류 `ServerNotReady`·`AccessDenied`와 옛 서버 실패 글 지우기(Task 5) |
| `Assets/Scripts/OpenMascotAI/Intro/Model/ServerWarmupWait.cs` | 관리 패널이 '켜는 중'이면 연결 실패를 세지 않는다(Task 1) |
| `Assets/Scripts/OpenMascotAI/Intro/Model/ControlPanelState.cs` (새) | 관리 패널 계약(창 제목·포트·5초·`/api/state`)과 상태 판정(순수) |
| `scripts/ui/test_client_panel_contract.py` (새) | 위 상수가 서버 런처·감독자 값과 같은지(Task 2) |
| `Assets/Scripts/OpenMascotAI/Intro/Model/PanelScreens.cs`·`ServerCause.cs` (새) | 관리 패널 화면 이름 표, 원인 판정 11칸과 모든 문구(제목·본문·버튼·링크·자세히·상태 줄 말) |
| `Assets/Scripts/OpenMascotAI/Server/ControlPanelFinder.cs` (새) | 켜진 관리 패널 찾기(포트 — 바인드 시험으로 빈 포트 건너뜀)·열기(창 제목 → 포트 → 브라우저) |
| `Assets/Scripts/OpenMascotAI/Layout/GuideSource.cs` | 설명서 한 페이지 주소 `DocPageUrl`(Task 4) |
| `Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` | 검사 인자 `-panelports`·`-introaction`(Task 4) |
| `Assets/Scripts/OpenMascotAI/Intro/IntroView.cs`·`IntroFlowController.cs` | 원인 화면(제목·본문·버튼·묶음·자세히·안내)·원인 판정 흐름·켜는 중 기다리기·자동 진행 멈춤·넘겨주기·검사 인자(Task 5) |
| `GUI/Widgets/DetailToggle.cs`·`Settings/RuntimeState.cs`·`Intro/Model/IntroTopmostRule.cs` | 글자 크기 인자(시작 화면), 넘겨줄 칸, 주석(Task 5) |
| `GUI/Bootstrap/UiRuntimeBootstrap.Handoff.cs` (새)·`GUI/SettingsUi/SettingController.Tabs.cs` | 넘겨받기 — 설정 창 '서버 연결' 탭의 칸에 커서(Task 6) |
| `Assets/Scripts/OpenMascotAI/Server/ServerClient.Cause.cs` (새)·`ServerClient.Access.cs`·`ServerClient.Transport.cs`·`ServerClient.cs` | 연결 원인·상태 줄 말(Task 7) |
| `GUI/SettingsUi/ServerStatusExtras.cs` (새) | 서버 연결 탭 상태 카드의 관리 패널 줄·꺼져 있음 줄·'▸ 자세히'(Task 7) |
| `Server/Protocol/AccessToken.cs`·`OutboundStatus.cs`·`Intro/Model/VersionCompat.cs`·`Layout/StatusLightLabels.cs`·`Layout/SettingsFooterModel.cs`·`GUI/Widgets/StatusLights.cs` | 접속 코드·외부 서비스·버전 꼬리·상태등 원인 줄·하단 줄 탭 이름(Task 7) |
| `Assets/Tests/EditMode/…` | 새 `LevelVisibilityTests`·`SettingsViewRulesTests`·`ControlPanelStateTests`·`ServerCauseTests`, 고친 `SettingsLayoutSpecTests`·`SettingLevelsTests`·`SettingsTabNamesTests`·`HiddenValuesTests`·`IntroFlowModelTests`·`ServerWarmupWaitTests`·`GuideSourceTests`·`UiDebugArgsTests`·`AccessTokenTests`·`OutboundStatusTests`·`VersionCompatTests`·`StatusLightLabelsTests`·`PureUiTextDumpTests` |
| `Assets/Resources/Localization/en.json` | 도구가 고친다(Task 0a·3·5·7) |
| `scripts/ui/client_copy_gate.json` | 기준치 267 → 236 → 227 → 206(`--prune`) |

(경로의 `Assets/…`·`GUI/…`·`Server/…`·`Settings/…`·`Layout/…`·`Intro/…`는 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/…` 아래. 새 `.cs`마다 `.meta`가 함께 있다. 씬은 바꾸지 않는다.)

---

### Task 0: 준비(스크래치 Unity 사본·도우미·기준선)와 C1·C2 검토 후속(커밋 넷 — 이 Task만 따로 커밋하고 확인할 수 있다)

C1·C2 코드 검토가 남긴 것을 C3의 다른 일보다 먼저 고친다. 0a(정적 게이트 ③·기준치 덮어쓰기·확인 대화 상자 프리팹 본문) → 0b(설정 줄 보임 판정을 순수 어셈블리로 — C1 I2·M2·M4·M5와 C2 M2·M5, 탭 숨기기·옮기기 판정 포함) → 0c(C1 M3·M6·M7) → 0d(C2 I1·I2·M1·M2) 순으로 하나씩 커밋하고, 끝(Step 31~34)에 EditMode 전체·게이트·Win64 빌드·실빌드로 이 Task만 확인한다 — 여기서 멈춰 검토를 받아도 된다. 검토 항목마다 C2 끝 상태(HEAD `32624a91`)에서 그대로인지 먼저 보았다(계획 검증 기록).

Unity 검사와 베이크는 실제 프로젝트가 아니라 스크래치 사본에서 돌린다(작업 환경). 사본은 한 번 만들고, 검사 때마다 실제 저장소의 `Assets`·`Packages`·`ProjectSettings`를 사본에 맞춘 뒤(`/MIR` — 바뀐 파일만 복사) Unity를 배치로 한 번 돌린다. 스크래치패드 경로가 길어 Unity·IL2CPP가 260자를 넘을 수 있으므로 `%TEMP%\omac3`(사본)·`%TEMP%\omac3b`(빌드) 정션으로 짧게 부른다. C2의 사본(`omac2`)은 그 세션의 스크래치에 있어 쓰지 않는다 — 첫 복사가 실제 `Library`까지 가져오므로 다시 만드는 데 1분이 안 걸린다.

**Files:** Step 1~5는 저장소 변경 없음(스크래치만). 0a·0b·0c·0d의 파일은 각 커밋 Step에 적었다.

- [ ] **Step 1: 스크래치 폴더와 정션**

`<스크래치>`는 이 세션의 스크래치패드 폴더다(시스템 안내의 Scratchpad directory). PowerShell:

```powershell
$S = "<스크래치>\c3unity"; $SB = "<스크래치>\c3build"
New-Item -ItemType Directory -Force $S, $SB | Out-Null
if (-not (Test-Path "$env:TEMP\omac3")) { cmd /c mklink /J "$env:TEMP\omac3" "$S" }
if (-not (Test-Path "$env:TEMP\omac3b")) { cmd /c mklink /J "$env:TEMP\omac3b" "$SB" }
Get-Item "$env:TEMP\omac3", "$env:TEMP\omac3b" | Select-Object FullName, LinkType, Target
```

Expected: 둘 다 `LinkType`이 `Junction`이고 `Target`이 `<스크래치>\c3unity`·`<스크래치>\c3build`. (이미 다른 곳을 가리키면 `cmd /c rmdir "%TEMP%\omac3"`로 정션만 지우고 다시 만든다.)

- [ ] **Step 2: 도우미 스크립트**

`<스크래치>\c3unity\c3unity.ps1`을 아래 내용으로 만든다(Write 도구 — 저장소 밖이라 커밋하지 않는다). C2 도우미와 같은 꼴(사본 맞추기·Unity 한 번·결과 XML·컴파일 오류·베이크 로그·바뀐 파일 보기)에, 베이크한 파일 하나를 옮기고 멱등을 보는 함수 둘(`Copy-BakedFile`·`Test-FileSame` — 이 계획은 씬이 아니라 프리팹을 굽는다)을 두었다. 제품 이름은 사본에서만 `OpenMascotAI C3 Check`.

```powershell
# c3unity.ps1 — 캐릭터 앱 C3 계획의 Unity 검사 도우미(스크래치 전용). 쓰는 법: . "<스크래치>\c3unity\c3unity.ps1"
# 실제 저장소의 클라이언트를 스크래치 사본에 맞추고(Sync-Scratch), Unity를 배치로 한 번 돌리며(Invoke-ScratchUnity — CPU 제한), 결과 XML을 읽는다(Read-TestRun).
# 프리팹 글자 베이크(Task 0 — SettingsLayoutBaker.BakePrefabTexts)는 사본에서 돌리고, 바뀐 파일을 보고(Show-BakeChanges) 그 프리팹 하나만 실제 저장소로 옮긴다(Copy-BakedFile).
$Repo   = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$Live   = "$Repo\OpenMascotAI_Client"
# %TEMP%는 8.3 짧은 이름(사용자 이름이 길면 "…~1" 꼴)일 수 있다 — Unity에 짧은 이름 경로를 주면 에디터의 Resources.Load가 null을 돌려
# GraphicsPresetDesignTests 등 9개가 실패한다(2026-10-16 확인). 그래서 긴 이름으로 바꾼 정션 경로를 Unity에 준다.
$Tmp    = (Get-Item $env:TEMP).FullName
$Proj   = "$Tmp\omac3\OpenMascotAI_Client"     # 정션 경로(긴 이름) — Unity에는 늘 이 경로를 준다
$Unity  = "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe"
$Prefab = "Assets\Prefabs\AlartDimmer Variant.prefab"

function Sync-Scratch {
  foreach ($d in "Assets", "Packages", "ProjectSettings") {
    robocopy "$Live\$d" "$Proj\$d" /MIR /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy 실패($d): 종료 코드 $LASTEXITCODE" }
  }
  # ReleaseLayoutTests가 <프로젝트>\..\scripts\package-release.ps1을 읽는다 — 저장소와 같은 자리(사본 옆)에 둔다
  robocopy "$Repo\scripts" "$Tmp\omac3\scripts" package-release.ps1 /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
  if ($LASTEXITCODE -ge 8) { throw "robocopy 실패(scripts): 종료 코드 $LASTEXITCODE" }
  # 사본은 제품 이름을 따로 쓴다 — 같으면 사본의 Unity(EditMode의 TestResults.xml)와 확인용 빌드가 사용자 앱의 LocalLow 폴더(persistentDataPath)와
  # PlayerPrefs 레지스트리 키를 함께 쓴다. exe 이름·창 고르기·단일 인스턴스 뮤텍스는 제품 이름을 쓰지 않는다.
  $ps = "$Proj\ProjectSettings\ProjectSettings.asset"
  $t = [IO.File]::ReadAllText($ps)
  $u = $t -replace '(?m)^  productName: OpenMascotAI$', '  productName: OpenMascotAI C3 Check'
  if ($u -eq $t) { throw "ProjectSettings.asset의 productName 줄을 찾지 못함" }
  [IO.File]::WriteAllText($ps, $u, (New-Object Text.UTF8Encoding $false))
}

function Invoke-ScratchUnity([string[]]$UnityArgs, [int]$TimeoutMin = 40) {
  $lock = "$Proj\Temp\UnityLockfile"
  if (Test-Path $lock) {
    # 컴파일 실패로 끝난 배치 실행(빨강 단계)은 잠금 파일을 남긴다 — 아무도 쥐고 있지 않으면(배타적으로 열리면) 지우고 간다
    try { [IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Close(); Remove-Item $lock -Force }
    catch { throw "스크래치 사본을 다른 Unity가 열고 있다 — 끝날 때까지 기다린다" }
  }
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

function Show-BakeLog([string]$Log, [string]$Tag) {
  # 베이커 로그 줄과 예외 줄만(베이커는 실패하면 SelfCheck 예외로 멈추고 저장하지 않는다)
  Select-String -Path $Log -Encoding UTF8 -Pattern ("\[" + $Tag + "\]|Exception") | ForEach-Object { $_.Line }
}

function Show-BakeChanges {
  # 사본 Assets에서 실제 저장소와 내용이 다른 파일 — robocopy /L로 후보(시각·크기가 다른 파일)를 고른 뒤 내용(해시)으로 거른다.
  # Sync-Scratch 바로 뒤에 베이크했으면 베이크가 바꾼 파일뿐이다. Fonts\ 아래(동적 글꼴 아틀라스 — git 제외 사용자 파일)는 빼고 본다.
  $cands = robocopy "$Proj\Assets" "$Live\Assets" /MIR /L /NJH /NJS /NDL /NP /NS /NC /FP /XD "$Proj\Assets\Fonts" "$Live\Assets\Fonts" |
    ForEach-Object { $_.Trim() } | Where-Object { $_ }
  foreach ($c in $cands) {
    if ($c.StartsWith($Proj)) {
      $rel = $c.Substring($Proj.Length + 1)
      $other = Join-Path $Live $rel
      if (-not (Test-Path -LiteralPath $other)) { "사본에만: $rel" }
      elseif ((Get-FileHash -LiteralPath $c).Hash -ne (Get-FileHash -LiteralPath $other).Hash) { "바뀜: $rel" }
    } else { "실제에만: $c" }
  }
}

function Test-FileSame([string]$Rel) {
  # 사본과 실제 저장소의 그 파일이 같은 내용인가(해시) — 베이크를 한 번 더 돌린 뒤 멱등 확인에 쓴다.
  (Get-FileHash -LiteralPath "$Proj\$Rel").Hash -eq (Get-FileHash -LiteralPath "$Live\$Rel").Hash
}

function Copy-BakedFile([string]$Rel) {
  # 베이크한 파일 하나만 실제 저장소로 — 다른 파일은 옮기지 않는다. 옮긴 뒤 두 파일이 같으면 True.
  Copy-Item -LiteralPath "$Proj\$Rel" -Destination "$Live\$Rel" -Force
  Test-FileSame $Rel
}
```

저장한 뒤 BOM을 붙인다 — Windows PowerShell 5.1은 BOM 없는 UTF-8 `.ps1`을 시스템 코드 페이지(cp949)로 읽어 한글 메시지가 깨진다(함수는 돈다):

```powershell
$f = "<스크래치>\c3unity\c3unity.ps1"
Set-Content -Path $f -Value (Get-Content -Raw -Encoding UTF8 $f) -Encoding UTF8 -NoNewline
. $f; Read-TestRun "$Proj\Logs\없음.xml"
```

Expected: `결과 XML 없음 — 컴파일 실패일 수 있다(로그의 error CS를 본다)`(글자가 깨지지 않는다).

확인 도구 셋도 지금 만든다(Write — 커밋하지 않는다, 이 Task 끝과 Task 8·9가 쓴다). `<스크래치>\c3run.py` — 빌드 폴더 exe 옆에 확인용 `settings.json`(서버 주소 비움·포트 47545 — 아무도 듣지 않는 스크래치 포트, 자비스·업데이트 확인 끔, 칸 하나씩 `--set`)을 쓰고 인자를 주어 띄운 뒤 로그의 `shown rect=` 줄(`[DebugArgs]`·`[IntroDump]`·`[Handoff]`)마다 그 사각형만 캡처하고(`--shots`), 기대한 줄 수를 보면 끈다. 로그에 있어야 할 글·없어야 할 글(`--log-has`·`--log-lacks`)도 본다. 화면을 누르거나 글을 치지 않는다:

```python
# c3run.py — 캐릭터 앱 C3 실빌드 확인·'후' 캡처(스크래치 전용, 커밋하지 않는다).
# 스크래치 빌드 폴더의 exe 옆에 확인용 settings.json을 쓰고(서버 주소 비움·포트 47545(스크래치 포트 — 사용자의 서버 3545가 아니다)·자비스·업데이트 확인 끔,
# '고급 설정 보기' 저장값은 --advanced, 칸 하나씩 --set — 사용자 설정은 건드리지 않는다), 인자를 주어 띄운 뒤 로그의
# "[DebugArgs]·[IntroDump]·[Handoff] … shown rect=x0,y0,x1,y1" 줄마다 그 사각형만 캡처한다(--shots — 창 밖 바탕화면은 찍지 않는다).
# 끝나는 조건: 기대한 "shown" 줄 수(--expect)를 다 보거나 --seconds가 지나면 프로세스를 끈다. 로그에 있어야 할 글(--log-has)·없어야 할 글(--log-lacks)을 보고,
# 마지막에 확인할 로그 줄을 요약한다(주소가 든 줄은 옮기지 않는다 — 요약은 표식 줄만).
# 사용: python c3run.py <빌드 폴더> <출력 폴더> <이름> [--lang ko|en] [--advanced] [--set 경로=JSON값 …] [--expect N] [--seconds S] [--shots]
#                       [--log-has 글 …] [--log-lacks 글 …] -- <앱 인자…>
#   예: --set server.ip=s:192.0.2.1 --set server.port=s:47545   (값은 JSON, 글은 앞에 s: — PowerShell이 따옴표를 먹지 않게)
import argparse
import json
import os
import re
import subprocess
import sys
import time

SHOWN = re.compile(r"\[(DebugArgs|IntroDump|Handoff)\] (\S+)(?: (\S+))? shown rect=(-?\d+),(-?\d+),(-?\d+),(-?\d+)")
WATCH = ("[Intro] 원인 화면", "[Intro] -introaction", "[Intro] 서버 없이 시작", "[ControlPanel]", "[Handoff]", "[SettingsView]", "[SettingsLayout]",
         "[UiTextDump]", "[DebugArgs]")


def write_settings(build, lang, advanced, sets):
    """확인용 settings.json — 서버 주소 비움(이 컴퓨터)·포트 47545(아무도 듣지 않는 스크래치 포트), 자비스·파일 색인·업데이트 확인 끔."""
    data = {
        "version": 6,
        "server": {"ip": "", "port": "47545", "accessToken": ""},
        "misc": {"uiLanguage": lang, "firstRunHintShown": True, "showAdvanced": advanced},
        "update": {"checkOnStartup": False},
        "jarvis": {"enabled": False, "fileIndexOn": False},
    }
    for item in sets:
        path, _, raw = item.partition("=")
        node = data
        keys = path.split(".")
        for k in keys[:-1]:
            node = node.setdefault(k, {})
        node[keys[-1]] = raw[2:] if raw.startswith("s:") else json.loads(raw)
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
    p.add_argument("--advanced", action="store_true")
    p.add_argument("--set", action="append", default=[])
    p.add_argument("--expect", type=int, default=0)
    p.add_argument("--seconds", type=float, default=150)
    p.add_argument("--shots", action="store_true")
    p.add_argument("--log-has", nargs="*", default=[])
    p.add_argument("--log-lacks", nargs="*", default=[])
    a = p.parse_args(argv)
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    except (AttributeError, ValueError):
        pass
    os.makedirs(a.out, exist_ok=True)
    exe = os.path.join(a.build, "OpenMascotAI.exe")
    log = os.path.join(a.out, a.name + ".log")
    if os.path.exists(log):
        os.remove(log)
    write_settings(a.build, a.lang, a.advanced, a.set)
    grab = None
    if a.shots:
        from PIL import ImageGrab
        grab = ImageGrab
    proc = subprocess.Popen([exe, "-logFile", log] + app_args, cwd=a.build)
    start = time.time()
    seen = 0
    pos = 0
    try:
        while time.time() - start < a.seconds:
            time.sleep(0.25)
            if not os.path.exists(log):
                continue
            with open(log, encoding="utf-8", errors="replace") as f:
                f.seek(pos)
                chunk = f.read()
                pos = f.tell()
            for m in SHOWN.finditer(chunk):
                seen += 1
                tag = m.group(2).strip("-").replace("/", "_").replace("+", "_")
                x0, y0, x1, y1 = (int(m.group(i)) for i in range(4, 8))
                if a.shots and x1 > x0 and y1 > y0:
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
    bad = False
    text = ""
    if os.path.exists(log):
        with open(log, encoding="utf-8", errors="replace") as f:
            text = f.read()
        exceptions = 0
        last_dump = None
        for line in text.split("\n"):
            if "[UiTextDump]" in line:
                last_dump = line.rstrip()            # 글 쏟기는 매번 다시 쓰므로 마지막 줄만
            elif "Exception" in line:
                exceptions += 1
                if exceptions <= 10:
                    print("  " + line.rstrip()[:240])
            elif any(w in line for w in WATCH):
                print("  " + line.rstrip()[:240])
        if last_dump:
            print("  " + last_dump[:240])
        print(f"  Exception 줄 {exceptions}개")
    for s in a.log_has:
        if s not in text:
            print("  로그에 있어야 할 글이 없다:", s)
            bad = True
    for s in a.log_lacks:
        if s in text:
            print("  로그에 없어야 할 글이 있다:", s)
            bad = True
    if a.expect and seen < a.expect:
        bad = True
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
```

`<스크래치>\c3check.py` — 글 쏟기 파일의 자리별 수·표지 없는 줄·있어야 할/없어야 할 글·자리, 자리별로 있어야 할 글(`--where-has 자리=글`), 금지어 위반(기준치, 실패로 세지 않는다):

```python
# c3check.py — 캐릭터 앱 C3 글 쏟기 파일 확인(스크래치 전용, 커밋하지 않는다).
# 글 쏟기(-uitextdump) 파일을 읽어 자리별 글 수, 단계 표지 없는 줄("unclassified"), 있어야 할 글·없어야 할 글, 있어야 할 자리·없어야 할 자리,
# 금지어 검사(scripts/ui/check_simple_view.py) 결과를 자리·규칙별로 센다. 실패(표지 없는 줄이 있거나, 있어야 할 글·자리가 없거나, 없어야 할 글·자리가
# 있으면) 종료 코드 1 — 금지어 위반 수는 기준치라 실패로 세지 않는다. --where-has 자리=글 은 그 자리(예: intro/LocalOff)의 글 가운데 하나가 그 글을
# 품어야 한다(시작 화면의 제목·본문은 한 글 칸이라 "제목\n본문" 한 덩이로 모인다 — 부분 일치로 본다).
# 사용: python c3check.py <저장소 루트> <파일> [--present 글 …] [--absent 글 …] [--where 자리 …] [--no-where 자리 …] [--where-has 자리=글 …]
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
    p.add_argument("--where", nargs="*", default=[])
    p.add_argument("--no-where", nargs="*", default=[])
    p.add_argument("--where-has", nargs="*", default=[])
    a = p.parse_args()
    sys.path.insert(0, str(Path(a.repo) / "scripts" / "ui"))
    import check_simple_view as c
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    except (AttributeError, ValueError):
        pass
    items = json.loads(Path(a.dump).read_text(encoding="utf-8"))
    texts = {i["text"] for i in items if i.get("text")}
    wheres = collections.Counter(i["where"] for i in items)
    by_where = collections.defaultdict(set)
    for i in items:
        if i.get("text"):
            by_where[i["where"]].add(i["text"])
    loose = [i["unclassified"] for i in items if i.get("unclassified")]
    print(f"항목 {len(items)}개 · 글 {len(texts)}종 · 표지 없는 줄 {len(loose)}개")
    print("자리별:", dict(wheres.most_common()))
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
    for w in a.where:
        if w not in wheres:
            print("  있어야 할 자리가 없다:", w)
            bad = True
    for w in a.no_where:
        if w in wheres:
            print("  없어야 할 자리가 있다:", w)
            bad = True
    for pair in a.where_has:
        w, _, t = pair.partition("=")
        if not any(t in have for have in by_where.get(w, set())):
            print(f"  {w}에 있어야 할 글이 없다: {t}")
            bad = True
    vs = c.check_items([i for i in items if i.get("text")], c.load_terms())
    print(f"금지어 위반 {len(vs)}건(기준치)")
    print("  자리별:", collections.Counter(v.where for v in vs).most_common())
    print("  규칙별:", collections.Counter(f"{v.lang}:{v.rule_id}" for v in vs).most_common(20))
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
```

`<스크래치>\c3fake.py` — 가짜 서버(`/health`)·가짜 관리 패널(`/api/state`). 127.0.0.1에서만 듣고 사용자의 실제 서버·관리 패널 포트(3545·3546·3990~4009)는 받지 않는다. 상태 견본 다섯은 관리 패널 홈과 같은 판정(Task 2의 `ControlPanelState.Classify`)으로 각각 멈춤·켜는 중·켜지 못함·준비됨·모름이 된다:

```python
# c3fake.py — 캐릭터 앱 C3 실빌드 확인용 가짜 서버·가짜 관리 패널(스크래치 전용, 커밋하지 않는다). 127.0.0.1에서만 듣는다.
#   --health-port P --health MODE : GET /health에 MODE로 답한다 — ok(200), warming(503 {"status":"warming_up"}), 401, 429, 404, 500, none(이 포트를 열지 않는다)
#   --panel-port Q --panel STATE  : GET /api/state에 관리 패널 계약(최상위 status·downloads)으로 답한다 — stopped·starting·failed·ready·unknown·notpanel(계약 밖 JSON)·none
# 사용자의 실제 서버·관리 패널 포트(3545·3546·3990~4009)는 받지 않는다(그 포트를 주면 멈춘다). --seconds가 지나면 끝난다(기본 600초).
# 상태 견본은 관리 패널 홈과 같은 판정(Intro/Model/ControlPanelState.Classify)으로 각각 멈춤·켜는 중·켜지 못함·준비됨·모름이 된다(계획 검증 기록 — 파이썬 옮김으로 확인).
# 사용: python c3fake.py --health-port 47545 --health warming --panel-port 47990 --panel stopped
import argparse
import json
import sys
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

FORBIDDEN = {3545, 3546} | set(range(3990, 4010))

PANEL = {
    "stopped": {"overall": "stopped", "in": "stopped", "llm": "stopped", "tts": "stopped", "asr": "stopped",
                "running": False, "error_hint": False, "diagnosis": None},
    "starting": {"overall": "running(booting)", "in": "running(booting)", "llm": "booting", "tts": "booting", "asr": "stopped",
                 "running": False, "error_hint": False, "diagnosis": None},
    "failed": {"overall": "오류 발생", "in": "stopped", "llm": "error", "tts": "stopped", "asr": "stopped",
               "running": False, "error_hint": True, "diagnosis": {"title": "fake"}},
    "ready": {"overall": "running(process)", "in": "running(ready)", "llm": "running", "tts": "running", "asr": "running",
              "running": True, "error_hint": False, "diagnosis": None},
    "unknown": {"overall": "brand-new-state", "in": "stopped", "llm": "stopped", "tts": "stopped", "asr": "stopped",
                "running": False, "error_hint": False, "diagnosis": None},
}


def panel_body(state):
    if state == "notpanel":
        return {"hello": "world"}
    return {"status": PANEL[state], "downloads": {"items": []}, "gpu": {"llm": "x"}}


def health_reply(mode):
    if mode == "ok":
        return 200, {"status": "ok", "model_name": "fake", "character_name": "fake", "version": "0.0.0"}
    if mode == "warming":
        return 503, {"status": "warming_up"}
    return int(mode), {"detail": "fake " + mode}


def serve(port, handler_factory):
    srv = ThreadingHTTPServer(("127.0.0.1", port), handler_factory)
    threading.Thread(target=srv.serve_forever, daemon=True).start()
    return srv


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--health-port", type=int, default=0)
    p.add_argument("--health", default="none", choices=["ok", "warming", "401", "429", "404", "500", "none"])
    p.add_argument("--panel-port", type=int, default=0)
    p.add_argument("--panel", default="none", choices=["stopped", "starting", "failed", "ready", "unknown", "notpanel", "none"])
    p.add_argument("--seconds", type=float, default=600)
    a = p.parse_args()
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
        sys.stderr.reconfigure(encoding="utf-8", errors="replace")
    except (AttributeError, ValueError):
        pass
    for port in (a.health_port, a.panel_port):
        if port in FORBIDDEN:
            raise SystemExit(f"포트 {port}는 사용자의 실제 서버·관리 패널 자리 — 쓰지 않는다")
    servers = []
    if a.health != "none" and a.health_port:
        code, body = health_reply(a.health)

        class Health(BaseHTTPRequestHandler):
            def do_GET(self):
                data = json.dumps(body).encode("utf-8")
                self.send_response(code if self.path.startswith("/health") else 404)
                if code == 429:
                    self.send_header("Retry-After", "60")
                self.send_header("Content-Type", "application/json")
                self.send_header("Content-Length", str(len(data)))
                self.end_headers()
                self.wfile.write(data)

            def log_message(self, *args):
                pass

        servers.append(serve(a.health_port, Health))
    if a.panel != "none" and a.panel_port:
        body2 = panel_body(a.panel)

        class Panel(BaseHTTPRequestHandler):
            def do_GET(self):
                data = json.dumps(body2, ensure_ascii=False).encode("utf-8")
                self.send_response(200 if self.path.startswith("/api/state") else 404)
                self.send_header("Content-Type", "application/json; charset=utf-8")
                self.send_header("Content-Length", str(len(data)))
                self.end_headers()
                self.wfile.write(data)

            def log_message(self, *args):
                pass

        servers.append(serve(a.panel_port, Panel))
    print(f"c3fake: health {a.health}@{a.health_port or '-'} · panel {a.panel}@{a.panel_port or '-'} · {a.seconds:.0f}초", flush=True)
    try:
        time.sleep(a.seconds)
    except KeyboardInterrupt:
        pass
    for s in servers:
        s.shutdown()


if __name__ == "__main__":
    main()
```

- [ ] **Step 3: 첫 복사(한 번만)**

실제 클라이언트 폴더를 통째로(빌드 산출물·임시 폴더 빼고, `Library` 포함 — 처음 가져오기를 줄인다) 사본으로 복사한다. 수 GB라 몇십 초 걸린다. 에디터가 실제 프로젝트를 열고 있으면 `Library`의 잠긴 파일 몇 개가 실패로 남을 수 있다(종료 코드 8 이상) — Unity가 다시 만들므로 괜찮다.

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
robocopy $Live $Proj /E /XD Temp Logs Builds Build obj .vs UserSettings /XF *.csproj *.sln *.log /NFL /NDL /NJH /NJS /NP /R:1 /W:1
Test-Path "$Proj\Assets\Scripts\OpenMascotAI\GUI\SettingsUi\HiddenValuesNotice.cs"
```

Expected: `True`. robocopy의 종료 코드는 0~7이 성공이다(1 = 파일을 복사함 — 실행 도구가 "exit code 1"을 실패로 보여도 괜찮다).

- [ ] **Step 4: EditMode 기준선(스크래치 사본, 시작 커밋 그대로)**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c3_base.xml", "-logFile", "$Proj\Logs\c3_base.log")
Read-TestRun "$Proj\Logs\c3_base.xml"
Select-String -Path "$Proj\Logs\c3_base.log" -Pattern "Saving results to"
```

Expected: `Saving results to` 두 줄 — 테스트 러너가 늘 남기는 사본(`…\LocalLow\MelissaIndustry\OpenMascotAI C3 Check\TestResults.xml` — 끝이 `\OpenMascotAI\TestResults.xml`이면 사본의 제품 이름이 바뀌지 않은 것이니 멈추고 `Sync-Scratch`를 본다)과 `-testResults`의 `c3_base.xml`. `failed=1`이고 실패 줄은 `FAILED …OrtUnityEnvTest.GetOrtLibPathExists`(서드파티 기존) 하나. `total`을 이 계획의 기준선 `B`로 적어 둔다(C2 구현 끝 HEAD `32624a91`에서 3354). 실패가 `GraphicsPresetDesignTests`·`FrameLimitMigrationRulesTests`(9개)나 `ReleaseLayoutTests.PackageScript_*`(3개)로 더 나오면 사본 환경 문제다 — 앞의 것은 Unity에 8.3 짧은 이름 경로를 준 것(`$Proj`가 `~1` 꼴인지 본다), 뒤의 것은 `Sync-Scratch`가 `scripts\package-release.ps1`을 사본 옆에 두지 않은 것. 첫 실행은 사본의 가져오기·컴파일 때문에 오래 걸린다(시간 초과 40분, 넘으면 `-TimeoutMin 90`으로 한 번 더).

- [ ] **Step 5: 스크립트 게이트·관리 패널 테스트 기준선**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
& $PY scripts/ui/check_client_copy.py
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
```

Expected: 모두 통과 — 수를 `P passed, S skipped`로 적어 둔다(뒤 Task의 Expected가 이 수에 더한다 — HEAD `32624a91`에서 `150 passed, 1 skipped`, `4045392d`에서 `151 passed, 1 skipped`, `10960086`에서 `154 passed, 1 skipped`; playwright가 없는 환경이라 건너뜀이 있다); 정적 게이트 `위반 267건 · 기준치 267건 · 예외 0건 · 새 위반 0 · 고쳐짐 0`(C2 Task 4의 기준치); 관리 패널 정적 테스트 모두 통과(`N passed` — 수를 적어 둔다, HEAD `32624a91`에서 201개, `10960086`에서 203개). 관리 패널 테스트가 실패하면 그쪽 일(관리 패널 8단계)이 끝나지 않은 것이니 이 계획을 시작하지 않는다.

#### 0a — 정적 게이트 ③ 의문형 합니다체·기준치 덮어쓰기 막기·확인 대화 상자 프리팹 본문(C1 검토 후속 I1·M1)

C1 정적 게이트의 합니다체 규칙(`'니다'` 끝)이 의문형 "…니까"를 놓쳐 확인 대화 상자 프리팹(`Prefabs/AlartDimmer Variant.prefab`)의 본문 기본 글 "종료 하시겠습니까?"가 기준치에 없이 지나갔다. 규칙을 넓히되 이어지는 말의 "…니까 "(까닭 — "꺼져 있으니까 켜 주세요")는 물음이 아니니 빼고(띄어쓰기·쉼표가 뒤따르면 물음이 아니다), 그 글은 손으로 고치지 않고 설정 베이커의 글자 표로 굽는다(새 진입점 `BakePrefabTexts` — 씬을 열지 않는다). 기본 글은 씬의 인스턴스가 모두 덮어쓰거나 지워 화면에 나오지 않지만 번역 표·게이트에 남는다 — 해요체 "종료할까요?"로. 기준치가 있는데 `--write-baseline`을 다시 돌리면 그사이 생긴 새 위반이 기준치에 묻히므로 `--force` 없이는 거절한다.

- [ ] **Step 6: 실패하는 테스트 작성(파이썬)**

편집 `scripts/ui/test_check_client_copy.py` — «("서버를 켜는 중이에요…", False),»:

바꾸기 전:
```python
    ("서버를 켜는 중이에요…", False),
    ("다니다가 멈췄어요", False),
    ("", False),
])
def test_hamnida_style(text, hit):
    assert g.is_hamnida(text) is hit
```
바꾼 뒤:
```python
    ("종료 하시겠습니까?", True),       # C1 검토 후속 I1 — 합니다체 물음
    ("확인했습니까", True),
    ("서버를 켜는 중이에요…", False),
    ("다니다가 멈췄어요", False),
    ("서버가 꺼져 있으니까 켜 주세요", False),   # 이어지는 말의 '…니까'(까닭)는 물음이 아니다
    ("켜 두었으니까, 기다려 주세요", False),
    ("", False),
])
def test_hamnida_style(text, hit):
    assert g.is_hamnida(text) is hit


def test_write_baseline_needs_force_once_a_baseline_exists():
    """C1 검토 후속 M1 — 기준치가 있으면 --write-baseline만으로는 덮어쓰지 않는다(그사이 생긴 새 위반이 기준치에 묻힌다)."""
    assert g.baseline_writable({"baseline": [], "exceptions": []}, force=False)
    assert g.baseline_writable({}, force=False)
    assert not g.baseline_writable({"baseline": ["haeyo|ko|hamnida||a"], "exceptions": []}, force=False)
    assert g.baseline_writable({"baseline": ["haeyo|ko|hamnida||a"], "exceptions": []}, force=True)
```

- [ ] **Step 7: 테스트가 실패하는지 확인**

```powershell
& $PY -m pytest scripts/ui/test_check_client_copy.py -q -p no:cacheprovider
```

Expected: `3 failed, 17 passed` — `test_hamnida_style`의 물음 두 줄(`…-True` 둘 — 지금 규칙은 '니까'를 모른다)과 `test_write_baseline_needs_force_once_a_baseline_exists`(`AttributeError: … 'baseline_writable'`). 이어지는 말의 두 줄(`…-False`)은 지금도 통과한다.

- [ ] **Step 8: 규칙·`--force` 구현**

편집 `scripts/ui/check_client_copy.py` — «#   ③ 해요체 — 화면 문구가 '…니다'로 끝나는 문장이 없어야 한다»:

바꾸기 전:
```python
#   ③ 해요체 — 화면 문구가 '…니다'로 끝나는 문장이 없어야 한다(캐릭터 앱 말투, 공통 설계 §5-4).
```
바꾼 뒤:
```python
#   ③ 해요체 — 화면 문구에 '…니다'로 끝나는 문장과 '…니까'로 끝나는 물음이 없어야 한다(캐릭터 앱 말투, 공통 설계 §5-4).
```

편집 `scripts/ui/check_client_copy.py` — «#   python scripts/ui/check_client_copy.»:

바꾸기 전:
```python
#   python scripts/ui/check_client_copy.py --write-baseline   # 기준치를 지금 위반으로 다시 쓴다(C1에서 한 번 — 그 뒤로는 쓰지 않는다)
```
바꾼 뒤:
```python
#   python scripts/ui/check_client_copy.py --write-baseline   # 기준치를 지금 위반으로 다시 쓴다(C1에서 한 번 — 기준치가 비어 있지 않으면 --force가 있어야 한다)
```

편집 `scripts/ui/check_client_copy.py` — «# ③ 합니다체 — '니다'로 끝나는 문장(끝·문장부호·닫는 따옴표·괄호»:

바꾸기 전:
```python
# ③ 합니다체 — '니다'로 끝나는 문장(끝·문장부호·닫는 따옴표·괄호·줄바꿈 앞)
_HAMNIDA = re.compile(r"니다(?=$|[\s.!?…,\"'”’」』)\]])")
```
바꾼 뒤:
```python
# ③ 합니다체 — '니다'로 끝나는 문장(끝·문장부호·닫는 따옴표·괄호·줄바꿈 앞)과 '니까'로 끝나는 물음(C1 검토 후속 I1 — "종료 하시겠습니까?"를 놓쳤다).
#    '니까'는 띄어쓰기·쉼표 앞을 보지 않는다 — "…있으니까 켜 주세요"처럼 이어지는 말(해요체 안의 까닭)은 물음이 아니다.
_HAMNIDA = re.compile(r"니다(?=$|[\s.!?…,\"'”’」』)\]])|니까(?=$|[\n.!?…\"'”’」』)\]])")
```

편집 `scripts/ui/check_client_copy.py` — «"""'…니다'로 끝나는 문장이 있는가(③)."""»:

바꾸기 전:
```python
    """'…니다'로 끝나는 문장이 있는가(③)."""
```
바꾼 뒤:
```python
    """'…니다'로 끝나는 문장이나 '…니까'로 끝나는 물음이 있는가(③)."""
```

편집 `scripts/ui/check_client_copy.py` — «path.write_text(json.dumps(out, ensure_a»:

바꾸기 전:
```python
    path.write_text(json.dumps(out, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")


def compare(findings, gate: dict) -> tuple:
    """(새 위반 id, 고쳐져 없어진 기준치 id, 없어진 예외 id) — 셋 다 비어야 통과."""
    now = {f.id for f in findings}
```
바꾼 뒤:
```python
    path.write_text(json.dumps(out, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")


def baseline_writable(gate: dict, force: bool) -> bool:
    """--write-baseline을 받아들이는가 — 기준치가 비어 있거나 --force일 때만(C1 검토 후속 M1: 기준치를 새로 쓰면 그사이 생긴 새 위반까지 묻힌다)."""
    return force or not gate.get("baseline")


def compare(findings, gate: dict) -> tuple:
    """(새 위반 id, 고쳐져 없어진 기준치 id, 없어진 예외 id) — 셋 다 비어야 통과."""
    now = {f.id for f in findings}
```

편집 `scripts/ui/check_client_copy.py` — «mode.add_argument("--write-baseline", ac»:

바꾸기 전:
```python
    mode.add_argument("--write-baseline", action="store_true", help="기준치를 지금 위반으로 다시 쓴다(C1에서 한 번)")
```
바꾼 뒤:
```python
    mode.add_argument("--write-baseline", action="store_true", help="기준치를 지금 위반으로 다시 쓴다(C1에서 한 번 — 기준치가 있으면 --force와 함께)")
    parser.add_argument("--force", action="store_true", help="--write-baseline이 비어 있지 않은 기준치를 덮어쓰게 한다")
```

편집 `scripts/ui/check_client_copy.py` — «if args.write_baseline:»:

바꾸기 전:
```python
    if args.write_baseline:
        exc = {e["id"] for e in gate.get("exceptions", [])}
```
바꾼 뒤:
```python
    if args.write_baseline:
        if not baseline_writable(gate, args.force):
            print(f"기준치가 이미 {len(gate['baseline'])}건 있다 — 고친 단계는 --prune으로 줄인다(다시 쓰면 그사이 생긴 새 위반까지 묻힌다). "
                  "정말 다시 쓰려면 --force를 붙인다")
            return 1
        exc = {e["id"] for e in gate.get("exceptions", [])}
```

```powershell
& $PY -m pytest scripts/ui/test_check_client_copy.py -q -p no:cacheprovider
& $PY scripts/ui/check_client_copy.py
```

Expected: `1 failed, 19 passed` — 남은 실패는 `test_repository_matches_the_baseline` 하나, 게이트 종료 코드 1 `새 위반: haeyo|ko|hamnida||종료 하시겠습니까?`·`위반 268건 · 기준치 267건 · 예외 0건 · 새 위반 1 · 고쳐짐 0`(넓힌 규칙이 이 글 하나만 새로 잡는다 — 계획 검증 기록). 다른 새 위반이 보이면 멈추고 보고한다. 이 실패는 Step 13~15가 프리팹 글을 바꾸면 없어진다.

- [ ] **Step 9: 실패하는 테스트 작성(EditMode — 프리팹 글자 표)**

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — `SceneTexts` 근처:

바꾸기 전:
```csharp
        static List<string> SceneTexts()
        {
            var raw = File.ReadAllText(Path.Combine(Application.dataPath, "Scenes", "MainScene.unity"));
```
바꾼 뒤:
```csharp
        static List<string> SceneTexts() => AssetTexts(Path.Combine("Scenes", "MainScene.unity"));

        /// <summary>Assets 아래 씬·프리팹 파일(relativePath — Assets 기준)의 TMP 본문 글 모두(이스케이프를 푼 것).</summary>
        static List<string> AssetTexts(string relativePath)
        {
            var raw = File.ReadAllText(Path.Combine(Application.dataPath, relativePath));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — `PrefabTexts_PointAtPrefabAssets_AndChangeTheText` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        // ── 프리팹 글자(캐릭터 앱 C3 — C1 검토 후속 I1) ──────────────────────────
        [Test]
        public void PrefabTexts_PointAtPrefabAssets_AndChangeTheText()
        {
            Assert.That(SettingsLayoutSpec.PrefabTexts, Is.Not.Empty);
            foreach (var (prefab, path, from, to) in SettingsLayoutSpec.PrefabTexts)
            {
                Assert.That(prefab, Does.StartWith("Assets/Prefabs/").And.EndWith(".prefab"), prefab);
                Assert.That(path, Is.Not.Empty, prefab);
                Assert.That(to, Is.Not.Empty.And.Not.EqualTo(from), prefab + " " + path);
            }
            Assert.That(SettingsLayoutSpec.AlertDefaultBody, Is.EqualTo("종료할까요?"), "해요체(합니다체 물음 '…하시겠습니까?'는 문구 게이트 ③이 막는다)");
        }

        [Test]
        public void Prefabs_CarryTheNewTexts()
        {
            // SettingsLayoutBaker(Bake·BakePrefabTexts)가 굽는다 — 프리팹 TMP 본문도 씬처럼 유니코드 이스케이프로 저장된다(AssetTexts가 푼다)
            foreach (var (prefab, path, from, to) in SettingsLayoutSpec.PrefabTexts)
            {
                var texts = AssetTexts(prefab.Substring("Assets/".Length));
                Assert.That(texts, Has.Member(to), prefab + " " + path + " — SettingsLayoutBaker.BakePrefabTexts 실행");
                Assert.That(texts, Has.No.Member(from), prefab + " — 옛 글자가 남아 있다");
            }
        }
    }
```

- [ ] **Step 10: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests", "-testResults", "$Proj\Logs\c3_t0a_red.xml", "-logFile", "$Proj\Logs\c3_t0a_red.log")
Show-CompileErrors "$Proj\Logs\c3_t0a_red.log"
```

Expected: 컴파일 실패 — `error CS0117: 'SettingsLayoutSpec'에는 'PrefabTexts'에 대한 정의가 포함되어 있지 않습니다.`와 `… 'AlertDefaultBody' …`(영어 환경이면 `… does not contain a definition for …`), 그 뒤를 따르는 `CS8130`(`암시적으로 형식화된 분해 변수 'prefab'의 형식을 유추할 수 없습니다.` — `path`·`from`·`to`도), 결과 XML 없음. 로그에는 같은 오류가 두 벌 있다 — `Show-CompileErrors`(Select-String 기본 인코딩)가 앞 벌을 깨진 글자로 보여 준다; 뒤 벌을 읽는다. 컴파일러는 형식·이름을 못 찾는 첫 오류 묶음에서 멈출 수 있어 아래에 없는 새 이름의 오류는 나오지 않을 수 있다(무거운 확인에서 본 그대로 적었다). 실패로 끝난 배치 실행이 남긴 `Temp\UnityLockfile`은 도우미가 다음 실행 때 지운다(아무도 쥐고 있지 않을 때만).

- [ ] **Step 11: 글자 표와 베이커**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «// 씬 글자 바꾸기(SceneTexts·WindowTitles)·'설정»:

바꾸기 전:
```csharp
// 씬 글자 바꾸기(SceneTexts·WindowTitles)·'설정 초기화' 빨간 카드 앞 간격을 갖는다. 자비스는 코드가 행을 만들어 그 코드 순서가 진실이다
```
바꾼 뒤:
```csharp
// 씬·프리팹 글자 바꾸기(SceneTexts·WindowTitles·PrefabTexts)·'설정 초기화' 빨간 카드 앞 간격을 갖는다. 자비스는 코드가 행을 만들어 그 코드 순서가 진실이다
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `BadgePath` 근처:

바꾸기 전:
```csharp
        };

        /// <summary>카드 머리의 '즉시 적용' 배지 글자 경로(GUI/TotalCanvas 기준).</summary>
        static string BadgePath(string page, string card)
```
바꾼 뒤:
```csharp
        };

        /// <summary>
        /// 프리팹 글자 바꾸기(캐릭터 앱 C3 — C1 검토 후속 I1): (프리팹 경로, 프리팹 안 경로, 옛 글자, 새 글자). 씬 글자(SceneTexts)와 같은 규칙 — 베이커는 지금 글이
        /// 옛 글자나 새 글자일 때만 바꾸고(그 밖이면 멈춘다) 프리팹을 다시 저장한다. 알림 팝업 프리팹의 본문 기본 글은 씬의 인스턴스가 모두 덮어쓰거나 지워 화면에
        /// 나오지 않지만 번역 표 키라 문구 게이트(scripts/ui/check_client_copy.py ③ 해요체)를 받는다.
        /// </summary>
        public static readonly IReadOnlyList<(string Prefab, string Path, string From, string To)> PrefabTexts = new[]
        {
            ("Assets/Prefabs/AlartDimmer Variant.prefab", "Alert/Main/Text (TMP)", "종료 하시겠습니까?", AlertDefaultBody),   // loc-ignore — 옛 글자는 비교용 원문
        };

        /// <summary>알림 팝업 프리팹(AlartDimmer Variant)의 본문 기본 글 — 씬의 인스턴스가 덮어써 화면에는 나오지 않는다.</summary>
        public const string AlertDefaultBody = "종료할까요?";   // loc-key

        /// <summary>카드 머리의 '즉시 적용' 배지 글자 경로(GUI/TotalCanvas 기준).</summary>
        static string BadgePath(string page, string card)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — «// '설정 초기화' 빨간 카드(머리·버튼 위험색, 위 간격), 빈 카드»:

바꾸기 전:
```csharp
// '설정 초기화' 빨간 카드(머리·버튼 위험색, 위 간격), 빈 카드 삭제, 머리글 교체, 행·카드 순서 정렬(기본 카드의 고급 줄은 맨 아래), SelfCheck, 저장.
// Content·카드가 VerticalLayoutGroup이라 순서는 형제 순서가 전부다(좌표 계산 없음). 멱등 — 이미 적용된 씬에 다시 돌려도 결과가 같다.
// 실행 순서: 이 베이커 → Editor/SettingTabOrderBaker(없앤 탭의 나브 버튼·11탭 순서·탭 이름). 둘 다 SelfCheck를 통과해야 저장한다.
// ⚠️ 이 베이커 뒤에 옛 행·탭 베이커(RestoreLastStateRowBaker·SpeakLevelRowBaker·RealTalkLookupRowBaker·SoundTabBaker·ResetTabBaker·
//    SettingsSaveUiBaker·CharacterUiBaker 등 — 머리 주석에 '재실행 금지')를 다시 돌리면 합친 카드·없앤 탭·옛 글자가 되살아난다 — 돌렸다면 이 베이커와
//    SettingTabOrderBaker를 한 번 더 돌린다. 외관만 맞추는 베이커(ControlSkinBaker 등)를 돌렸을 때도 빨간 카드 글자색을 되돌리므로 같다.
// 실행: 메뉴 Tools/OpenMascotAI/Bake Settings Layout 또는 배치 -executeMethod OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake
```
바꾼 뒤:
```csharp
// '설정 초기화' 빨간 카드(머리·버튼 위험색, 위 간격), 프리팹 글자 바꾸기(PrefabTexts — 프리팹 에셋을 열어 고친 뒤 저장, 씬을 열지 않는 BakePrefabTexts도 있다),
// 빈 카드 삭제, 머리글 교체, 행·카드 순서 정렬(기본 카드의 고급 줄은 맨 아래), SelfCheck, 저장.
// Content·카드가 VerticalLayoutGroup이라 순서는 형제 순서가 전부다(좌표 계산 없음). 멱등 — 이미 적용된 씬에 다시 돌려도 결과가 같다.
// 실행 순서: 이 베이커 → Editor/SettingTabOrderBaker(없앤 탭의 나브 버튼·11탭 순서·탭 이름). 둘 다 SelfCheck를 통과해야 저장한다.
// ⚠️ 이 베이커 뒤에 옛 행·탭 베이커(RestoreLastStateRowBaker·SpeakLevelRowBaker·RealTalkLookupRowBaker·SoundTabBaker·ResetTabBaker·
//    SettingsSaveUiBaker·CharacterUiBaker 등 — 머리 주석에 '재실행 금지')를 다시 돌리면 합친 카드·없앤 탭·옛 글자가 되살아난다 — 돌렸다면 이 베이커와
//    SettingTabOrderBaker를 한 번 더 돌린다. 외관만 맞추는 베이커(ControlSkinBaker 등)를 돌렸을 때도 빨간 카드 글자색을 되돌리므로 같다.
// 실행: 메뉴 Tools/OpenMascotAI/Bake Settings Layout 또는 배치 -executeMethod OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake
//       (프리팹 글자만: Tools/OpenMascotAI/Bake Prefab Texts 또는 -executeMethod OpenMascotAI.EditorTools.SettingsLayoutBaker.BakePrefabTexts — 씬을 열지 않는다)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — «StyleResetCard(pages[SettingsLayoutSpec.»:

바꾸기 전:
```csharp
            StyleResetCard(pages[SettingsLayoutSpec.ResetPage]);

            // 4) 비워진 카드 삭제 — 머리글만 남은 카드(옮긴 행의 출발지). 머리글 문구가 없어질 목록에 있어야 한다(엉뚱한 카드 삭제 방지).
            foreach (var content in pages.Values)
```
바꾼 뒤:
```csharp
            StyleResetCard(pages[SettingsLayoutSpec.ResetPage]);

            // 3-5) 프리팹 글자(스펙 PrefabTexts — 알림 팝업 프리팹의 본문 기본 글). 프리팹 에셋을 사본으로 열어 고친 뒤 저장한다(씬의 인스턴스는 덮어쓰거나 지운 그대로)
            ApplyPrefabTexts();

            // 4) 비워진 카드 삭제 — 머리글만 남은 카드(옮긴 행의 출발지). 머리글 문구가 없어질 목록에 있어야 한다(엉뚱한 카드 삭제 방지).
            foreach (var content in pages.Values)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — `BakePrefabTexts` 근처:

바꾸기 전:
```csharp
                SettingsLayoutSpec.PageIds.Select(p => p + ": " + string.Join(" → ", Cards(pages[p]).Select(c => c.name)))));
        }
```
바꾼 뒤:
```csharp
                SettingsLayoutSpec.PageIds.Select(p => p + ": " + string.Join(" → ", Cards(pages[p]).Select(c => c.name)))));
        }

        /// <summary>
        /// 프리팹 글자만(스펙 PrefabTexts, 캐릭터 앱 C3) — 씬을 열지 않는다. Bake도 같은 단계(3-5)를 지나므로 표에 줄이 늘면 어느 쪽을 돌려도 된다. 멱등.
        /// 배치: -executeMethod OpenMascotAI.EditorTools.SettingsLayoutBaker.BakePrefabTexts
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Prefab Texts")]
        public static void BakePrefabTexts()
        {
            ApplyPrefabTexts();
            CheckPrefabTexts();
            AssetDatabase.SaveAssets();
            Debug.Log("[SettingsLayoutBaker] 프리팹 글자 " + SettingsLayoutSpec.PrefabTexts.Count + "곳 — OK");
        }

        /// <summary>
        /// 프리팹 글자 바꾸기(스펙 PrefabTexts) — 프리팹 에셋은 사본(LoadPrefabContents)을 열어 고친 뒤 저장한다(CaptureViewBaker와 같은 길). 지금 글이 옛 글자도
        /// 새 글자도 아니면 예외(엉뚱한 글을 덮지 않게), 이미 새 글자면 저장하지 않는다(멱등).
        /// </summary>
        static void ApplyPrefabTexts()
        {
            foreach (var (prefab, path, from, to) in SettingsLayoutSpec.PrefabTexts)
            {
                var root = PrefabUtility.LoadPrefabContents(prefab) ?? throw new Exception("프리팹을 열 수 없다 — " + prefab);
                try
                {
                    var tmp = PrefabText(root, prefab, path, from, to);
                    if (tmp.text.Trim() == to) continue;
                    tmp.text = to;
                    PrefabUtility.SaveAsPrefabAsset(root, prefab, out bool saved);
                    if (!saved) throw new Exception("프리팹 저장 실패 — " + prefab);
                    Debug.Log($"[SettingsLayoutBaker] 프리팹 글자: {prefab} {path} «{from}» → «{to}»");
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }

        /// <summary>프리팹 안 path의 TMP — 지금 글이 from(옛)·to(새, 재실행)가 아니면 예외(드리프트).</summary>
        static TMP_Text PrefabText(GameObject root, string prefab, string path, string from, string to)
        {
            var t = root.transform.Find(path) ?? throw new Exception($"{prefab}: 글자 바꿀 오브젝트 없음 — {path}");
            var tmp = t.GetComponent<TMP_Text>() ?? throw new Exception($"{prefab}: TMP 없음 — {path}");
            var now = tmp.text.Trim();
            if (now != from && now != to) throw new Exception($"{prefab} {path}: 글이 «{now}» — 옛 «{from}»도 새 «{to}»도 아니다(드리프트)");
            return tmp;
        }

        /// <summary>저장된 프리팹 에셋의 글이 새 글자인가 — 다시 열어서 본다(SelfCheck·BakePrefabTexts). 아니면 예외.</summary>
        static void CheckPrefabTexts()
        {
            foreach (var (prefab, path, _, to) in SettingsLayoutSpec.PrefabTexts)
            {
                var root = PrefabUtility.LoadPrefabContents(prefab) ?? throw new Exception("프리팹을 열 수 없다 — " + prefab);
                try
                {
                    if (PrefabText(root, prefab, path, to, to).text.Trim() != to)
                        throw new Exception($"SelfCheck 실패: {prefab} {path} 글 ≠ «{to}»");
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — «Debug.Log("[SettingsLayoutBaker] SelfChe»:

바꾸기 전:
```csharp
            Debug.Log("[SettingsLayoutBaker] SelfCheck 통과 — 탭 합치기·씬 글자 " + SettingsLayoutSpec.SceneTexts.Count + "곳·창 제목 "
                      + SettingsLayoutSpec.WindowTitles.Count + "곳·설정 초기화 카드");
```
바꾼 뒤:
```csharp

            // 프리팹 글자(스펙 PrefabTexts) — 저장된 에셋을 다시 열어 본다
            CheckPrefabTexts();
            Debug.Log("[SettingsLayoutBaker] SelfCheck 통과 — 탭 합치기·씬 글자 " + SettingsLayoutSpec.SceneTexts.Count + "곳·창 제목 "
                      + SettingsLayoutSpec.WindowTitles.Count + "곳·설정 초기화 카드·프리팹 글자 " + SettingsLayoutSpec.PrefabTexts.Count + "곳");
```

- [ ] **Step 12: 굽기 전 테스트**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests", "-testResults", "$Proj\Logs\c3_t0a_pre.xml", "-logFile", "$Proj\Logs\c3_t0a_pre.log")
Read-TestRun "$Proj\Logs\c3_t0a_pre.xml"
Show-CompileErrors "$Proj\Logs\c3_t0a_pre.log"
```

Expected: `total=19 passed=18 failed=1`, 실패는 `Prefabs_CarryTheNewTexts`(아직 굽지 않았다), `error CS` 없음(에디터 베이커도 컴파일된다).

- [ ] **Step 13: 프리팹 글자 굽기(스크래치 사본) — `BakePrefabTexts`**

Step 12의 `Sync-Scratch` 뒤 사본은 실제 저장소와 같다. 새 진입점만 돌린다(씬을 열지 않는다):

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
$code = Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingsLayoutBaker.BakePrefabTexts", "-logFile", "$Proj\Logs\c3_bake_prefab.log")
"exit=$code"; Show-CompileErrors "$Proj\Logs\c3_bake_prefab.log"
Show-BakeLog "$Proj\Logs\c3_bake_prefab.log" "SettingsLayoutBaker"
Show-BakeChanges
```

Expected: `exit=0`, `error CS` 없음, `Exception` 줄 없음, 그리고 `[SettingsLayoutBaker] 프리팹 글자: Assets/Prefabs/AlartDimmer Variant.prefab Alert/Main/Text (TMP) «종료 하시겠습니까?» → «종료할까요?»`·`[SettingsLayoutBaker] 프리팹 글자 1곳 — OK`. `Show-BakeChanges`는 `바뀜: Assets\Prefabs\AlartDimmer Variant.prefab` 한 줄. 다른 파일이 보이면 옮기지 말고 무엇인지 본다(이 진입점은 프리팹 하나만 고친다). 예외 `…: 글이 «…» — 옛 «…»도 새 «…»도 아니다(드리프트)`가 나오면 프리팹이 C2 끝과 다른 것이니 멈추고 보고한다.

- [ ] **Step 14: 구운 프리팹을 실제 저장소로, 멱등 확인**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Copy-BakedFile $Prefab
git diff --stat -- "OpenMascotAI_Client/Assets/Prefabs/AlartDimmer Variant.prefab"
Sync-Scratch
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingsLayoutBaker.BakePrefabTexts", "-logFile", "$Proj\Logs\c3_bake_prefab2.log") | Out-Null
Show-BakeLog "$Proj\Logs\c3_bake_prefab2.log" "SettingsLayoutBaker"
Test-FileSame $Prefab
```

Expected: `Copy-BakedFile`이 `True`; `git diff --stat`에 그 프리팹 한 줄(`1 file changed, 1 insertion(+), 1 deletion(-)` — 본문 `m_text` 한 줄이 `"종료할까요?"`의 유니코드 이스케이프로); 두 번째 굽기에는 `프리팹 글자: …` 줄이 없고 `프리팹 글자 1곳 — OK`만; `Test-FileSame`이 `True`(다시 구워도 같다 — 멱등). 다른 줄까지 바뀌었으면 `git diff`로 본다 — Unity가 프리팹을 다시 쓰며 직렬화 꼴만 맞춘 줄(값이 같은 필드의 순서·기본값 줄)이면 보고서에 적고 진행하고, 다른 오브젝트·값이 바뀌었으면 멈춘다(커밋하지 않는다). `Test-FileSame`이 `False`면 무엇이 매번 바뀌는지 보고 멈춘다.

- [ ] **Step 15: 굽기 뒤 테스트, 번역 표, 게이트**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests", "-testResults", "$Proj\Logs\c3_t0a.xml", "-logFile", "$Proj\Logs\c3_t0a.log")
Read-TestRun "$Proj\Logs\c3_t0a.xml"
```

Expected: `total=19 passed=19 failed=0`.

프리팹의 옛 글이 사라졌으니 번역 표를 맞춘다(`sync` — 옛 키 하나를 지우고 새 키를 빈 영어로 넣는다):

```powershell
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +1 −1 → 915개`, `web: +0 −0 → 1702개`(전체 수는 다른 일이 표를 바꿨으면 그만큼 다르다 — `+1 −1`·`+0 −0`이 맞으면 된다).

채움 `fill_c3_t0_client.json`

```json
[
  {"ko": "종료할까요?", "ctx": "", "en": "Are you sure you want to exit?"}
]
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c3_t0_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: `client: 1개 채움`, `[]`, `OK`, `위반 267건 · 기준치 267건 · 예외 0건 · 새 위반 0 · 고쳐짐 0`, `P+5 passed, S skipped`(C2 끝이면 `155 passed, 1 skipped`).

- [ ] **Step 16: 커밋(0a)**

```bash
git add scripts/ui/check_client_copy.py scripts/ui/test_check_client_copy.py OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs "OpenMascotAI_Client/Assets/Prefabs/AlartDimmer Variant.prefab" OpenMascotAI_Client/Assets/Resources/Localization/en.json
git status --short
git commit -m "fix(ui-gate,client): 합니다체 검사가 의문 '…니까'도 잡는다(이어지는 말 '…니까 '·'…니까,'는 빼고), 기준치가 있으면 --write-baseline은 --force가 있어야 덮어쓴다, 확인 대화 상자 프리팹 본문 기본 글 '종료 하시겠습니까?' → '종료할까요?'를 글자 표(SettingsLayoutSpec.PrefabTexts)와 새 진입점 SettingsLayoutBaker.BakePrefabTexts로 굽는다(씬은 열지 않는다), 번역 표 sync — C1 검토 후속 I1·M1, 캐릭터 앱 C3

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

`git status --short`에 위 파일 말고 바뀐 것이 남으면 커밋 전에 멈추고 본다. `?? result.json`(있다면)과 이 계획 문서는 그대로 둔다.

#### 0b — 설정 줄 보임 판정을 순수 어셈블리로(C1 검토 후속 I2·M2·M4·M5, C2 검토 후속 M2·M5)

C1의 단계 표지(`SettingLevelTag` — 단계 × 상황)와 카드 단계·따로 표지 달기(`SettingsViewFilter.TagPage`), C2의 고급 전용 탭 버튼·그 앞 구분선 숨기기와 '끄는데 그 탭을 보던 중이면 캐릭터 탭으로'가 MonoBehaviour·씬 안에만 있어 EditMode로 못 본다. 판정을 순수 `Settings` 어셈블리로 옮겨 순서(숨겼다 보이기·상황 바꾸기·여러 번 숨기기)와 경우를 테스트로 고정하고, 런타임은 찾고 적용만 한다. 같은 자리에서: "고급" 소제목은 뒤 고급 줄이 상황으로 모두 숨으면(대기 모션을 끄면 반응 카드의 무작위·고정 칸이 다 숨는다) 함께 숨기고(C2 M2), 설정 창 보기 거르기의 정적 상태(옛 씬의 루트·`ViewChanged` 구독·소제목 목록)는 `SettingsViewFilter.Install` 안이 아니라 새 씬을 읽기 시작할 때 `UiRuntimeBootstrap.Install` 첫머리에서 비우고(C1 M4·C2 M5 — 그보다 먼저 단 구독이 사라지거나, 다시 올린 씬의 코드 줄이 옛 씬 기준으로 적용되던 것), 스위치는 이미 있어도 구독을 다시 단다. 반사 대조(`SettingLevelsTests`)는 표가 통째로 덮는 섹션을 `windows` 하나로 고정하고(C1 M2), 풍선 도움말은 다른 판에 다시 달면 카드를 그 판으로 옮긴다(C1 M5).

- [ ] **Step 17: 실패하는 테스트 작성**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/LevelVisibilityTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/LevelVisibilityTests.cs
// 설정 줄의 단계 × 상황 보임 판정(Settings/LevelVisibility, 스펙 2026-10-16 character-app-ui §4-5 — C1 검토 후속 I2)의 순서 — 단계로 숨겼다 보이면 숨기기 전의
// 활성으로 돌아가고, 숨긴 동안 코드가 바꾼 상황은 기억했다 반영하며, 단계가 숨기지 않은 줄의 활성은 건드리지 않는다. 돌려준 값 = 줄에 적용할 SetActive(null = 그대로).
// 줄의 활성은 테스트가 그 값을 적용한 것처럼 따로 든다(Row — GUI의 SettingLevelTag와 같은 쓰임).
// EN: Order tests for LevelVisibility — hide/show restores the pre-hide state, context changes while hidden are remembered,
//     rows the level never hid are left alone. The returned value is the SetActive to apply (null = leave it).
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;

namespace OpenMascotAI.Settings.Tests
{
    public class LevelVisibilityTests
    {
        /// <summary>줄 하나 — 활성(Active)과 판정(V). 돌려받은 값을 그대로 적용한다(SettingLevelTag와 같다).</summary>
        sealed class Row
        {
            public bool Active;
            public LevelVisibility V;
            public Row(bool active) { Active = active; }
            public bool? View(bool levelVisible) { var r = V.ApplyView(levelVisible, Active); if (r.HasValue) Active = r.Value; return r; }
            public bool? Context(bool visible) { var r = V.SetContext(visible, Active); if (r.HasValue) Active = r.Value; return r; }
        }

        [Test]
        public void ZeroValue_IsNotHidden_AndContextVisible()
        {
            var v = default(LevelVisibility);
            Assert.That(v.HiddenByLevel, Is.False);
            Assert.That(v.ContextVisible, Is.True);
        }

        [Test]
        public void Showing_ARowTheLevelNeverHid_LeavesItAlone()
        {
            var shown = new Row(true);
            Assert.That(shown.View(true), Is.Null);
            var off = new Row(false);   // 원래 코드가 꺼 둔 줄(예: 대기 모션이 꺼져 무작위 칸이 없음)
            Assert.That(off.View(true), Is.Null, "단계가 보이라고 해도 원래 코드가 끈 줄을 켜지 않는다");
            Assert.That(off.Active, Is.False);
        }

        [Test]
        public void HideThenShow_RestoresTheRowAsItWas()
        {
            var on = new Row(true);
            Assert.That(on.View(false), Is.False, "켜져 있던 줄을 끈다");
            Assert.That(on.View(false), Is.Null, "이미 꺼졌다");
            Assert.That(on.View(true), Is.True, "숨기기 전처럼 켠다");
            Assert.That(on.V.HiddenByLevel, Is.False);

            var off = new Row(false);
            Assert.That(off.View(false), Is.Null, "꺼져 있던 줄은 할 일이 없다");
            Assert.That(off.View(true), Is.Null, "숨기기 전에 꺼져 있었으니 그대로 둔다");
            Assert.That(off.Active, Is.False);
        }

        [Test]
        public void ContextChange_WhileHidden_IsRememberedAndAppliedOnShow()
        {
            var r = new Row(true);
            r.View(false);
            Assert.That(r.Context(false), Is.Null, "단계가 숨긴 동안에는 기억만");
            Assert.That(r.Active, Is.False);
            Assert.That(r.View(true), Is.Null, "그사이 원래 코드가 껐으니 보여도 꺼진 채");
            Assert.That(r.Active, Is.False);

            var later = new Row(false);
            later.View(false);
            Assert.That(later.Context(true), Is.Null);
            Assert.That(later.View(true), Is.True, "그사이 원래 코드가 켰으니 보일 때 켠다(MSAA일 때 되살리는 다이나믹 해상도 같은 줄)");
        }

        [Test]
        public void ContextChange_WhenNotHidden_AppliesAtOnce()
        {
            var r = new Row(true);
            Assert.That(r.Context(false), Is.False);
            Assert.That(r.Context(false), Is.Null, "이미 꺼졌다");
            Assert.That(r.Context(true), Is.True);
            Assert.That(r.V.ContextVisible, Is.True);
        }

        [Test]
        public void HidingAgain_KeepsTheFirstRemembered_AndRehidesARowSomeoneTurnedOn()
        {
            var r = new Row(true);
            r.View(false);
            r.Active = true;                    // 표지를 모르는 코드가 SetActive(true)로 켰다
            Assert.That(r.View(false), Is.False, "다시 숨긴다");
            Assert.That(r.V.ContextVisible, Is.True, "처음 숨길 때 기억한 상황이 남는다");
            Assert.That(r.View(true), Is.True);
        }

        [Test]
        public void ShowWithoutHide_AfterContextOff_DoesNotTurnItBackOn()
        {
            var r = new Row(true);
            r.Context(false);
            Assert.That(r.View(true), Is.Null, "단계가 숨긴 적 없으면 원래 코드의 끔이 이긴다");
            Assert.That(r.Active, Is.False);
            Assert.That(r.View(false), Is.Null);
            Assert.That(r.View(true), Is.Null, "숨기기 전에도 꺼져 있었다");
        }

        [Test]
        public void ContextVisibleNow_IsTheRememberedContextWhileHidden_ElseTheRowItself()
        {
            // C2 검토 후속 M2 — "고급" 소제목이 뒤 줄의 상황을 본다
            var plain = new Row(false);   // 원래 코드가 꺼 둔 줄 — 단계가 숨긴 적 없다(0값의 ContextVisible은 true지만 줄은 꺼져 있다)
            Assert.That(plain.V.ContextVisibleNow(plain.Active), Is.False);
            var hidden = new Row(true);
            hidden.View(false);
            Assert.That(hidden.V.ContextVisibleNow(hidden.Active), Is.True, "단계가 숨겨도 상황으로는 보인다");
            hidden.Context(false);
            Assert.That(hidden.V.ContextVisibleNow(hidden.Active), Is.False, "숨긴 동안 원래 코드가 껐다");
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/LevelVisibilityTests.cs.meta`

```text
fileFormatVersion: 2
guid: d5991053d68349538c93dbaf6acde8f9
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsViewRulesTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/SettingsViewRulesTests.cs
// 설정 창 보기 규칙(Settings/SettingsViewRules, 스펙 2026-10-16 character-app-ui §2-2·§4-3 — C1 검토 후속 I2·C2 검토 후속 M2) — 고급 전용 탭만 숨고, 숨은 탭
// 버튼과 그 바로 앞 구분선이 함께 숨으며 다른 칸은 그대로, 끄는데 숨은 탭을 보던 중이면 캐릭터 탭으로, "고급" 소제목은 뒤 줄이 하나라도 보일 때만.
// EN: Settings-view rules — only the advanced-only tab hides, its button and the divider right before it hide together, other
//     children are left alone, turning advanced off on a hidden tab moves to the fallback, and the sub-heading needs a visible row.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;

namespace OpenMascotAI.Settings.Tests
{
    public class SettingsViewRulesTests
    {
        const NavChildKind B = NavChildKind.Button, D = NavChildKind.Divider, O = NavChildKind.Other;

        [Test]
        public void IsPageHidden_OnlyTheAdvancedOnlyTab_WithoutAdvanced()
        {
            Assert.That(SettingsViewRules.IsPageHidden("Debug", false), Is.True, "개발자 도구 — 고급 전용");
            Assert.That(SettingsViewRules.IsPageHidden("Debug", true), Is.False);
            Assert.That(SettingsViewRules.IsPageHidden("Guide", false), Is.False, "도움말·정보는 늘 보인다");
            Assert.That(SettingsViewRules.IsPageHidden("About", false), Is.False);
            Assert.That(SettingsViewRules.IsPageHidden("Menu", false), Is.False, "줄 단위로 나누는 페이지는 탭째 숨지 않는다");
            Assert.That(SettingsViewRules.IsPageHidden(null, false), Is.False);
        }

        [Test]
        public void NavChildVisibility_HidesTheHiddenTabButton_AndTheDividerRightBeforeIt()
        {
            // 탭 0 1 | 2 | 3 — 마지막 묶음(구분선 + 탭 3)이 고급 전용
            var kinds = new[] { B, B, D, B, D, B };
            var show = SettingsViewRules.NavChildVisibility(kinds, tab => tab == 3);
            Assert.That(show, Is.EqualTo(new bool?[] { true, true, true, true, false, false }));
            var all = SettingsViewRules.NavChildVisibility(kinds, tab => false);
            Assert.That(all, Is.EqualTo(new bool?[] { true, true, true, true, true, true }), "고급을 켜면 되살린다");
        }

        [Test]
        public void NavChildVisibility_LeavesOtherChildren_AndLooseDividersAlone()
        {
            var kinds = new[] { O, B, D, O, B, D };
            var show = SettingsViewRules.NavChildVisibility(kinds, tab => tab == 1);
            Assert.That(show, Is.EqualTo(new bool?[] { null, true, null, null, false, null }), "버튼 바로 앞이 아닌 구분선·다른 칸은 그대로");
            Assert.That(SettingsViewRules.NavChildVisibility(null, tab => true), Is.Empty);
            Assert.That(SettingsViewRules.NavChildVisibility(new[] { B }, null), Is.EqualTo(new bool?[] { true }), "판정이 없으면 다 보인다");
        }

        [Test]
        public void TabAfterViewChange_MovesOnlyWhenTurningOffOnAHiddenTab()
        {
            const int character = 0, debug = 10;
            System.Func<int, bool> hidden = tab => tab == debug;
            Assert.That(SettingsViewRules.TabAfterViewChange(false, true, debug, hidden, character), Is.EqualTo(character), "끄는데 개발자 도구를 보던 중");
            Assert.That(SettingsViewRules.TabAfterViewChange(false, true, 3, hidden, character), Is.Null, "다른 탭이면 그대로");
            Assert.That(SettingsViewRules.TabAfterViewChange(false, false, debug, hidden, character), Is.Null, "창이 닫혀 있으면 그대로");
            Assert.That(SettingsViewRules.TabAfterViewChange(true, true, debug, hidden, character), Is.Null, "켤 때는 옮기지 않는다");
            Assert.That(SettingsViewRules.TabAfterViewChange(false, true, debug, null, character), Is.Null);
        }

        [Test]
        public void HeaderVisible_NeedsOneContextVisibleRow()
        {
            Assert.That(SettingsViewRules.HeaderVisible(new[] { false, false, false, false }), Is.False, "대기 모션을 끄면 무작위·고정 칸이 다 숨는다 — 머리만 남은 '고급'은 숨긴다");
            Assert.That(SettingsViewRules.HeaderVisible(new[] { true, false, false, false }), Is.True);
            Assert.That(SettingsViewRules.HeaderVisible(new[] { false, false, false, true }), Is.True);
            Assert.That(SettingsViewRules.HeaderVisible(new bool[0]), Is.False);
            Assert.That(SettingsViewRules.HeaderVisible(null), Is.False);
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsViewRulesTests.cs.meta`

```text
fileFormatVersion: 2
guid: 742e27a536174dea96cd381f0a9b7ec7
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs` — `Walk` 근처:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
        /// <summary>coveredSections가 있으면 표가 통째로 덮어 걷지 않은 섹션·섹션 목록 경로를 거기 모은다(OnlyWindows_IsCoveredAsAWhole).</summary>
        static void Walk(Type type, string prefix, ICollection<string> covered, List<string> into, List<string> coveredSections = null)
        {
            foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.IsDefined(typeof(ObsoleteAttribute), false)) continue;
                var path = prefix + f.Name;
                var t = f.FieldType;
                if (covered.Contains(path))
                {
                    into.Add(path);
                    if (coveredSections != null && (IsSection(t) || IsSectionList(t))) coveredSections.Add(path);
                    continue;
                }
                if (IsSection(t)) { Walk(t, path + ".", covered, into, coveredSections); continue; }
                if (IsSectionList(t)) { Walk(t.GetGenericArguments()[0], path + "[].", covered, into, coveredSections); continue; }
                into.Add(path);
            }
        }

        static bool IsSection(Type t) => t.IsClass && t != typeof(string) && t.Namespace == typeof(AppSettings).Namespace;

        static bool IsSectionList(Type t) => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>) && IsSection(t.GetGenericArguments()[0]);
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs` — `OnlyWindows_IsCoveredAsAWhole` 근처:

바꾸기 전:
```csharp
            Assert.That(leaves.Count, Is.GreaterThan(120), "리플렉션이 칸을 거의 못 찾았다 — 걷기 규칙 확인");
        }
```
바꾼 뒤:
```csharp
            Assert.That(leaves.Count, Is.GreaterThan(120), "리플렉션이 칸을 거의 못 찾았다 — 걷기 규칙 확인");
        }

        [Test]
        public void OnlyWindows_IsCoveredAsAWhole()
        {
            // 표가 섹션·섹션 목록을 통째로 덮으면(예: "graphics") 걷기가 그 아래로 들어가지 않아 새 칸의 분류 누락을 잡지 못한다 — 통째로 둘 수 있는 것은
            // 창 배치 목록(windows)뿐이다(C1 검토 후속 M2)
            var sections = new List<string>();
            Walk(typeof(AppSettings), "", new HashSet<string>(TablePaths()), new List<string>(), sections);
            Assert.That(sections, Is.SubsetOf(new[] { "windows" }), "통째로 덮은 섹션: " + string.Join(", ", sections));
        }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs` — `CardLevel_IsTheMostVisibleRowThatExists` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        // ── 카드 단계·따로 다는 표지(C1 검토 후속 I2 — SettingsViewFilter에서 옮긴 판정) ──
        [Test]
        public void CardLevel_IsTheMostVisibleRowThatExists()
        {
            // 캐릭터 카드 — 기본 줄과 고급 줄(그림 품질)이 섞여 있다: 가장 잘 보이는 단계(작은 값)가 카드 단계
            Assert.That(SettingLevels.CardLevel("Menu", "CharacterCard", _ => true, out var mixed), Is.True);
            Assert.That(mixed, Is.EqualTo(SettingLevel.Basic));
            // 씬에 고급 줄만 남아 있으면 고급 카드 — 없는 행은 세지 않는다
            Assert.That(SettingLevels.CardLevel("Menu", "CharacterCard", row => row == "TextureQuality", out var onlyAdvanced), Is.True);
            Assert.That(onlyAdvanced, Is.EqualTo(SettingLevel.Advanced));
            // 줄이 모두 고급인 카드(프레임)
            Assert.That(SettingLevels.CardLevel("Graphic", "FrameRateCard", _ => true, out var frame), Is.True);
            Assert.That(frame, Is.EqualTo(SettingLevel.Advanced));
            // 서버 연결 카드 — 고급(포트)·기본(주소·접속 코드·적용)이면 기본, 포트만 있으면 고급
            Assert.That(SettingLevels.CardLevel("Monitoring", "ConnectionCard", _ => true, out var conn), Is.True);
            Assert.That(conn, Is.EqualTo(SettingLevel.Basic));
            Assert.That(SettingLevels.CardLevel("Monitoring", "ConnectionCard", row => row == "ServerPort", out var portOnly), Is.True);
            Assert.That(portOnly, Is.EqualTo(SettingLevel.Advanced));
        }

        [Test]
        public void CardLevel_WholeCardWins_AndCardsWithoutRowsHaveNone()
        {
            Assert.That(SettingLevels.CardLevel("Menu", "EmotionImageCard", _ => false, out var whole), Is.True, "카드 통째 줄은 행을 보지 않는다");
            Assert.That(whole, Is.EqualTo(SettingLevel.Advanced));
            Assert.That(SettingLevels.CardLevel("Menu", "CharacterCard", _ => false, out _), Is.False, "씬에 표의 행이 하나도 없다");
            Assert.That(SettingLevels.CardLevel("Jarvis", "Card", _ => true, out _), Is.False, "코드 줄만 있는 카드(자비스) — 카드 표지 없음");
            Assert.That(SettingLevels.CardLevel("Menu", "CharacterCard", null, out _), Is.False, "행을 볼 수 없으면 없는 것");
        }

        [Test]
        public void NeedsOwnTag_RowsOnlyWhenLessVisibleThanTheCard_ChildrenWhenNotBasic()
        {
            var idleRandom = SettingLevels.Find("Menu/ReactionCard/IdleMotionRandom");        // 고급 행
            Assert.That(SettingLevels.NeedsOwnTag(idleRandom, SettingLevel.Basic), Is.True, "기본 카드 안의 고급 행");
            Assert.That(SettingLevels.NeedsOwnTag(idleRandom, SettingLevel.Advanced), Is.False, "카드와 같은 단계 — 행의 켜고 끄기는 원래 코드 몫");
            var select = SettingLevels.Find("Menu/CharacterCard/CharacterSelect");           // 기본 행
            Assert.That(SettingLevels.NeedsOwnTag(select, SettingLevel.Basic), Is.False);
            var openFolder = SettingLevels.Find("Menu/CharacterCard/CharacterButtons2/OpenFolderButton");   // 고급 자식
            Assert.That(SettingLevels.NeedsOwnTag(openFolder, SettingLevel.Basic), Is.True);
            Assert.That(SettingLevels.NeedsOwnTag(openFolder, SettingLevel.Advanced), Is.True, "자식은 단계가 기본이 아니면 늘");
            var myIp = SettingLevels.Find("Monitoring/ConnectionCard/IP/MyIPViewButton");    // 숨김 자식
            Assert.That(SettingLevels.NeedsOwnTag(myIp, SettingLevel.Basic), Is.True);
            Assert.That(SettingLevels.NeedsOwnTag(SettingLevels.Find("Menu/EmotionImageCard"), SettingLevel.Basic), Is.False, "카드 통째 줄은 카드 표지가 맡는다");
            Assert.That(SettingLevels.NeedsOwnTag(SettingLevels.Find(SettingLevels.Ids.JarvisTools), SettingLevel.Basic), Is.False, "코드 줄");
            Assert.That(SettingLevels.NeedsOwnTag(null, SettingLevel.Basic), Is.False);
        }
    }
```

- [ ] **Step 18: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.LevelVisibilityTests|OpenMascotAI.Settings.Tests.SettingsViewRulesTests|OpenMascotAI.Settings.Tests.SettingLevelsTests", "-testResults", "$Proj\Logs\c3_t0b_red.xml", "-logFile", "$Proj\Logs\c3_t0b_red.log")
Show-CompileErrors "$Proj\Logs\c3_t0b_red.log"
```

Expected: 컴파일 실패 — `error CS0246: 'LevelVisibility' 형식 또는 네임스페이스 이름을 찾을 수 없습니다.`와 `'NavChildKind'`(CS0246·CS0103 `'NavChildKind' 이름이 현재 컨텍스트에 없습니다.`), 결과 XML 없음(형식 이름 오류에서 멈춰 `SettingsViewRules`·`CardLevel`·`NeedsOwnTag` 줄은 나오지 않는다).

- [ ] **Step 19: 순수 판정**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/LevelVisibility.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Settings/LevelVisibility.cs
// 설정 줄 하나의 보임 판정(순수 — 스펙 2026-10-16 character-app-ui §4-5, 캐릭터 앱 C3 · C1 검토 후속 I2). 보임 = 단계로 보임 && 상황으로 보임.
// 단계로 숨길 때는 그 순간의 활성 여부를 '상황'으로 기억했다가 단계가 풀리면 그대로 돌려주고, 단계가 숨기지 않은 동안에는 활성을 건드리지 않는다
// (원래 코드의 켜고 끄기를 덮지 않게). 단계가 숨긴 동안 코드가 켜고 끄면(SetContext) 기억만 바꾸고 단계가 풀릴 때 반영한다.
// 메서드는 줄에 적용할 SetActive 값을 돌려준다 — null이면 건드리지 않는다. 판정을 부르는 쪽: GUI/SettingsUi/SettingLevelTag(줄에 붙은 표지).
// EditMode LevelVisibilityTests가 숨기고 보이는 순서를 고정한다.
// EN: Pure visibility state for one settings row (level-visible && context-visible). Hiding by level remembers the row's own
//     active state and restores it later; context changes while hidden are remembered. Methods return the SetActive to apply.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Settings
{
    /// <summary>설정 줄 하나의 단계 × 상황 보임 상태. 0값 = 단계가 숨기지 않았고 상황은 보임.</summary>
    public struct LevelVisibility
    {
        bool _hiddenByLevel;   // 지금 비활성이 단계 때문인가
        bool _contextHidden;   // 상황이 원하는 보임의 반대 — 0값이 '보임'이 되게 반대로 든다

        /// <summary>지금 비활성이 단계 때문인가.</summary>
        public bool HiddenByLevel => _hiddenByLevel;

        /// <summary>상황(원래 코드)이 원하는 보임 — 단계가 풀리면 이 값으로 돌린다.</summary>
        public bool ContextVisible => !_contextHidden;

        /// <summary>
        /// 지금 상황으로 보이는가 — 단계가 숨긴 동안이면 기억한 상황, 아니면 줄의 지금 활성(activeNow — 단계가 숨기지 않은 줄의 활성은 원래 코드 몫이라 그것이 상황이다).
        /// "고급" 소제목이 뒤 줄을 볼 때 쓴다(C2 검토 후속 M2).
        /// </summary>
        public bool ContextVisibleNow(bool activeNow) => _hiddenByLevel ? !_contextHidden : activeNow;

        /// <summary>
        /// 보기를 적용한다 — activeNow = 줄의 지금 활성. levelVisible이 false면 처음 숨길 때 지금 활성을 상황으로 기억하고, 켜져 있으면 false를 돌려준다.
        /// true면 이 판정이 숨겼던 경우에만 기억한 상황으로 돌린다(지금과 다를 때만 그 값). 그 밖은 null(건드리지 않는다).
        /// </summary>
        public bool? ApplyView(bool levelVisible, bool activeNow)
        {
            if (!levelVisible)
            {
                if (!_hiddenByLevel) { _contextHidden = !activeNow; _hiddenByLevel = true; }
                return activeNow ? false : (bool?)null;
            }
            if (!_hiddenByLevel) return null;
            _hiddenByLevel = false;
            bool want = !_contextHidden;
            return activeNow != want ? want : (bool?)null;
        }

        /// <summary>
        /// 상황(원래 코드의 켜고 끄기)을 바꾼다 — 단계가 숨긴 동안이면 기억만 하고 null(단계가 풀릴 때 반영), 아니면 지금과 다를 때만 그 값.
        /// </summary>
        public bool? SetContext(bool visible, bool activeNow)
        {
            _contextHidden = !visible;
            if (_hiddenByLevel) return null;
            return activeNow != visible ? visible : (bool?)null;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/LevelVisibility.cs.meta`

```text
fileFormatVersion: 2
guid: 40701cb37d64457aba5b8067100b117f
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsViewRules.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Settings/SettingsViewRules.cs
// 설정 창 보기 규칙(순수 — 스펙 2026-10-16 character-app-ui §2-2·§4-3, C1 검토 후속 I2·C2 검토 후속 M2): 고급 전용 탭이 지금 보기에서 숨는가, 메뉴 칸
// (NavRail/NavButtons의 직계 자식 — 탭 버튼·구분선)마다 보일지, '고급 설정 보기'를 끈 뒤 옮겨 갈 탭, 기본 카드 안 "고급" 소제목이 보일지(뒤 고급 줄이
// 상황으로 모두 숨으면 소제목도 숨는다 — 대기 모션을 끄면 반응 카드의 무작위·고정 칸이 다 숨는다). 씬에서 찾고 SetActive 하는 쪽은
// GUI/SettingsUi/SettingsViewFilter. EditMode SettingsViewRulesTests가 순서와 경우를 고정한다.
// EN: Pure settings-view rules — whether an advanced-only tab is hidden, which nav-rail children (tab buttons and the divider before
//     them) show, which tab to move to after turning advanced off, and whether an "Advanced" sub-heading shows (only while one of its
//     rows is context-visible). Applied by SettingsViewFilter.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Settings
{
    /// <summary>설정 메뉴(NavRail/NavButtons) 직계 자식 한 칸의 종류.</summary>
    public enum NavChildKind
    {
        /// <summary>버튼도 구분선도 아니다 — 건드리지 않는다.</summary>
        Other,
        /// <summary>탭 버튼 — k번째 버튼이 탭 k(SettingTabOrderBaker가 TabsEnum 순서로 굽는다).</summary>
        Button,
        /// <summary>묶음 구분선(이름 앞붙이 "Divider_") — 바로 뒤 버튼과 함께 보이고 숨는다.</summary>
        Divider,
    }

    /// <summary>설정 창 보기 규칙(순수, EditMode SettingsViewRulesTests).</summary>
    public static class SettingsViewRules
    {
        /// <summary>그 페이지(탭의 페이지 오브젝트 이름)가 지금 보기에서 숨는가 — 페이지 통째 단계가 그 보기에서 보이지 않을 때(개발자 도구 = 고급 전용). 이름이 없으면 false.</summary>
        public static bool IsPageHidden(string page, bool advanced)
            => page != null && SettingLevels.TryGetPageLevel(page, out var level) && !SettingLevels.IsShown(level, advanced);

        /// <summary>
        /// 메뉴 칸마다 보일지(kinds와 같은 길이) — 버튼은 숨은 탭이면 false·아니면 true, 버튼 바로 앞 구분선은 그 버튼과 같은 값, 그 밖의 칸(버튼 앞이 아닌 구분선
        /// 포함)은 null(건드리지 않는다). tabHidden(탭 번호)는 숨은 탭인가.
        /// </summary>
        public static bool?[] NavChildVisibility(IReadOnlyList<NavChildKind> kinds, Func<int, bool> tabHidden)
        {
            if (kinds == null) return new bool?[0];
            var result = new bool?[kinds.Count];
            int tab = 0;
            for (int i = 0; i < kinds.Count; i++)
            {
                if (kinds[i] != NavChildKind.Button) continue;
                bool show = tabHidden == null || !tabHidden(tab);
                tab++;
                result[i] = show;
                if (i > 0 && kinds[i - 1] == NavChildKind.Divider) result[i - 1] = show;
            }
            return result;
        }

        /// <summary>
        /// '고급 설정 보기'를 바꾼 뒤 옮겨 갈 탭(스펙 §2-2) — 끄는데(advancedOn false) 설정 창이 열려 있고 지금 탭이 숨으면 fallbackTab(캐릭터), 아니면 null(그대로).
        /// </summary>
        public static int? TabAfterViewChange(bool advancedOn, bool settingsOpen, int currentTab, Func<int, bool> tabHidden, int fallbackTab)
            => !advancedOn && settingsOpen && tabHidden != null && tabHidden(currentTab) ? fallbackTab : (int?)null;

        /// <summary>
        /// 기본 카드 안 "고급" 소제목이 상황으로 보일지(C2 검토 후속 M2) — 뒤따르는 고급 줄 가운데 하나라도 상황으로 보이면 true(단계로 숨는 것은 소제목 자신의
        /// 단계 표지가 따로 맡는다). 뒤 줄이 없거나 모두 숨으면 false — 머리만 남은 "고급"을 보이지 않는다.
        /// </summary>
        public static bool HeaderVisible(IReadOnlyList<bool> tailContextVisible)
        {
            if (tailContextVisible == null) return false;
            for (int i = 0; i < tailContextVisible.Count; i++)
                if (tailContextVisible[i]) return true;
            return false;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsViewRules.cs.meta`

```text
fileFormatVersion: 2
guid: 1a40fcd06d4345ca8b92a4e24e856d15
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs` — `CardLevel` 근처:

바꾸기 전:
```csharp
        /// <summary>
        /// 기본 카드 안 고급 줄의 시작 자리(스펙 2026-10-16 character-app-ui §4-3 — 런타임이 그 앞에 "고급" 소제목 줄을 끼운다). rowLevels = 카드 행의 단계
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 카드의 단계(스펙 §4-3 — 카드 단계는 안의 줄들에서 나온다, C1 검토 후속 I2: GUI/SettingsUi/SettingsViewFilter에서 옮긴 판정). 카드 통째 줄("카드")이 있으면
        /// 그 단계, 아니면 그 카드에서 씬에 실제로 있는 행 줄("카드/행" — hasRow(행 이름)가 참인 것만) 가운데 가장 잘 보이는 단계(Basic &lt; Advanced &lt; Hidden).
        /// 그런 줄이 하나도 없으면 false(표에 행이 없는 카드 — 자비스처럼 코드 줄만 있는 카드는 카드 표지를 달지 않는다).
        /// </summary>
        public static bool CardLevel(string page, string card, Func<string, bool> hasRow, out SettingLevel level)
        {
            var whole = Find(page + "/" + card);
            if (whole != null && whole.IsScene && whole.TargetParts.Length == 1) { level = whole.Level; return true; }
            level = SettingLevel.Hidden;
            bool any = false;
            foreach (var e in SceneEntries(page))
            {
                var parts = e.TargetParts;
                if (parts.Length != 2 || parts[0] != card || hasRow == null || !hasRow(parts[1])) continue;
                if (!any || e.Level < level) level = e.Level;
                any = true;
            }
            return any;
        }

        /// <summary>
        /// 카드 표지와 따로 이 줄에도 표지를 달아야 하는가(C1 검토 후속 I2 — SettingsViewFilter에서 옮긴 판정). 행("카드/행")은 카드보다 덜 보일 때만(카드와 같으면
        /// 그 행의 켜고 끄기는 원래 코드 몫 — 안티앨리어싱 모드별 세부·최대 프레임 줄), 자식("카드/행/자식")은 단계가 Basic이 아닐 때만. 카드 통째 줄·코드 줄·내부 칸은 false.
        /// </summary>
        public static bool NeedsOwnTag(SettingLevelEntry entry, SettingLevel cardLevel)
        {
            if (entry == null || !entry.IsScene) return false;
            var parts = entry.TargetParts;
            if (parts.Length < 2) return false;
            return parts.Length == 2 ? entry.Level > cardLevel : entry.Level != SettingLevel.Basic;
        }

        /// <summary>
        /// 기본 카드 안 고급 줄의 시작 자리(스펙 2026-10-16 character-app-ui §4-3 — 런타임이 그 앞에 "고급" 소제목 줄을 끼운다). rowLevels = 카드 행의 단계
```

- [ ] **Step 20: 런타임이 순수 판정을 쓰게**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingLevelTag.cs` — «// (예: 다이나믹 해상도 — MSAA면 GraphicsPanelCon»:

바꾸기 전:
```csharp
// (예: 다이나믹 해상도 — MSAA면 GraphicsPanelController가 되살린다). 보이고 숨기는 것은 SetActive로만(투명 창 알파 0 프레임 금지 — 2026-08-22 교훈).
// 붙이는 곳: SettingsViewFilter(씬 줄 Install·코드 줄 TagCodeRow). 씬에 굽지 않는다 — 런타임 AddComponent.
```
바꾼 뒤:
```csharp
// (예: 다이나믹 해상도 — MSAA면 GraphicsPanelController가 되살린다). 보이고 숨기는 것은 SetActive로만(투명 창 알파 0 프레임 금지 — 2026-08-22 교훈).
// 판정(숨길 때 기억·풀 때 되돌림·상황 바꾸기)은 순수 Settings/LevelVisibility(EditMode LevelVisibilityTests — C1 검토 후속 I2), 이 표지는 그 값을 줄에 적용만 한다.
// 상황을 바꾸면 SettingsViewFilter에 알린다 — 기본 카드 안 "고급" 소제목이 뒤 고급 줄의 상황을 따라간다(C2 검토 후속 M2).
// 붙이는 곳: SettingsViewFilter(씬 줄 Install·코드 줄 TagCodeRow). 씬에 굽지 않는다 — 런타임 AddComponent.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingLevelTag.cs` — «bool _hiddenByLevel;          // 지금 비활성이»:

바꾸기 전:
```csharp
        bool _hiddenByLevel;          // 지금 비활성이 이 표지(단계) 때문인가
        bool _contextVisible = true;  // 단계로 숨긴 동안 상황이 원하는 보임 — 단계가 풀리면 이 값으로 돌린다
```
바꾼 뒤:
```csharp
        LevelVisibility _visibility;  // 단계 × 상황 보임 판정(순수) — 단계가 숨겼는가·상황이 원하는 보임
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingLevelTag.cs` — `ApplyView` 근처:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
        public void ApplyView(bool levelVisible) => Apply(_visibility.ApplyView(levelVisible, gameObject.activeSelf));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingLevelTag.cs` — `IsContextVisible` 근처:

바꾸기 전:
```csharp
            if (t != null)
            {
                t._contextVisible = visible;
                if (t._hiddenByLevel) return;
            }
            if (go.activeSelf != visible) go.SetActive(visible);
```
바꾼 뒤:
```csharp
            if (t != null) t.Apply(t._visibility.SetContext(visible, go.activeSelf));
            else if (go.activeSelf != visible) go.SetActive(visible);
            SettingsViewFilter.OnRowContextChanged();   // "고급" 소제목이 뒤 줄을 따라간다(C2 검토 후속 M2)
        }

        /// <summary>
        /// 그 줄이 지금 상황으로 보이는가 — 단계가 숨긴 줄이면 기억한 상황, 아니면 줄의 활성(LevelVisibility.ContextVisibleNow). 표지가 없으면 활성. go가 없으면 false.
        /// </summary>
        public static bool IsContextVisible(GameObject go)
        {
            if (go == null) return false;
            var t = go.GetComponent<SettingLevelTag>();
            return t != null ? t._visibility.ContextVisibleNow(go.activeSelf) : go.activeSelf;
        }

        /// <summary>판정이 돌려준 활성을 줄에 적용한다 — null이면 건드리지 않는다(SetActive만 — 투명 창 알파 0 프레임 금지).</summary>
        void Apply(bool? active)
        {
            if (active.HasValue && gameObject.activeSelf != active.Value) gameObject.SetActive(active.Value);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs` — «// 탭으로 옮긴다(스펙 §2-2). 행 순서를 정한 기본 카드(Sett»:

바꾸기 전:
```csharp
// 탭으로 옮긴다(스펙 §2-2). 행 순서를 정한 기본 카드(SettingsLayoutSpec)의 맨 아래 고급 줄 앞에는 "고급" 소제목 줄(AdvancedHeaderName)을 끼운다.
```
바꾼 뒤:
```csharp
// 탭으로 옮긴다(스펙 §2-2). 행 순서를 정한 기본 카드(SettingsLayoutSpec)의 맨 아래 고급 줄 앞에는 "고급" 소제목 줄(AdvancedHeaderName)을 끼우고, 뒤 고급 줄이
// 상황으로 모두 숨으면 소제목도 숨긴다(C2 검토 후속 M2 — 대기 모션을 끈 반응 카드). 판정(숨은 탭·메뉴 칸·옮겨 갈 탭·소제목)은 순수 Settings/SettingsViewRules.
// 정적 상태(루트·구독·소제목 목록)는 새 씬을 읽기 시작할 때 UiRuntimeBootstrap.Install 첫머리가 ResetForScene으로 비운다(C1 검토 후속 M4·C2 검토 후속 M5).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs` — `ResetForScene` 근처:

바꾸기 전:
```csharp
        /// <summary>'고급 설정 보기'가 바뀐 뒤(SetAdvanced) 알린다 — 메뉴 아래 스위치·숨긴 값 알림이 받는다. 씬을 다시 읽으면(Install) 비운다.</summary>
        public static event Action<bool> ViewChanged;

        static Transform s_root;     // 설정 창 루트(SettingPanel) — Install이 정한다
        static SettingController s_ctrl;   // 숨은 탭을 보던 중에 끄면 캐릭터 탭으로 옮길 때 쓴다
        static bool s_installed;     // 이 씬에서 Install을 마쳤는가 — 뒤에 만든 코드 줄은 바로 적용한다
```
바꾼 뒤:
```csharp
        /// <summary>'고급 설정 보기'가 바뀐 뒤(SetAdvanced) 알린다 — 메뉴 아래 스위치·숨긴 값 알림이 받는다. 새 씬을 읽기 시작하면(ResetForScene) 비운다.</summary>
        public static event Action<bool> ViewChanged;

        static Transform s_root;     // 설정 창 루트(SettingPanel) — Install이 정한다
        static SettingController s_ctrl;   // 숨은 탭을 보던 중에 끄면 캐릭터 탭으로 옮길 때 쓴다
        static bool s_installed;     // 이 씬에서 Install을 마쳤는가 — 뒤에 만든 코드 줄은 바로 적용한다
        // "고급" 소제목 줄과 그 뒤 고급 줄들(형제 순서) — 뒤 줄이 상황으로 모두 숨으면 소제목도 숨긴다(C2 검토 후속 M2)
        static readonly List<KeyValuePair<GameObject, Transform[]>> s_headers = new List<KeyValuePair<GameObject, Transform[]>>();
        static bool s_refreshingHeaders;   // 소제목을 맞추는 중(그 SetContext가 다시 부르지 않게)

        /// <summary>
        /// 새 씬을 읽기 시작할 때 한 번(UiRuntimeBootstrap.Install 첫머리 — 재시작·설정 초기화로 씬을 다시 올렸을 때 포함) 옛 씬의 정적 상태를 비운다:
        /// 루트·컨트롤러·설치 표식·"고급" 소제목 목록·ViewChanged 구독(파괴된 옛 스위치·알림 줄). 그 뒤에 만드는 코드 줄·구독은 새 씬 것이다
        /// (C1 검토 후속 M4·C2 검토 후속 M5 — 전에는 Install 안에서 비워, 그보다 먼저 단 구독이 사라질 수 있었다). -uiview 실행에서 스위치로 바꾼 보기는 그대로 둔다.
        /// </summary>
        public static void ResetForScene()
        {
            s_root = null;
            s_ctrl = null;
            s_installed = false;
            s_headers.Clear();
            ViewChanged = null;
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs` — «s_installed = settingRt != null;»:

바꾸기 전:
```csharp
            s_installed = settingRt != null;
            ViewChanged = null;   // 씬을 다시 읽었다(재시작·설정 초기화) — 파괴된 옛 스위치·알림 줄의 구독을 버린다
            if (settingRt == null) return;
```
바꾼 뒤:
```csharp
            s_installed = settingRt != null;
            if (settingRt == null) return;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs` — «if (Debug.isDebugBuild)»:

바꾸기 전:
```csharp
            if (Debug.isDebugBuild)
            {
                var loose = UnclassifiedRows(settingRt, null);
                if (loose.Count > 0)
                    Debug.LogWarning("[SettingsView] 단계 표지가 없는 설정 줄 " + loose.Count + "개 — Settings/SettingLevels에 더한다: " + string.Join(", ", loose));
            }
            Debug.Log("[SettingsView] 설치 — " + ViewSource() + " · \"고급\" 소제목 " + headers + "곳");
```
바꾼 뒤:
```csharp
            int tailHidden = RefreshAdvancedHeaders();
            if (Debug.isDebugBuild)
            {
                var loose = UnclassifiedRows(settingRt, null);
                if (loose.Count > 0)
                    Debug.LogWarning("[SettingsView] 단계 표지가 없는 설정 줄 " + loose.Count + "개 — Settings/SettingLevels에 더한다: " + string.Join(", ", loose));
            }
            Debug.Log("[SettingsView] 설치 — " + ViewSource() + " · \"고급\" 소제목 " + headers + "곳(뒤 줄이 모두 숨어 감춘 곳 " + tailHidden + ")");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs` — `IsTabHidden` 근처:

바꾸기 전:
```csharp
            if (!on && s_ctrl != null && s_ctrl.SettingsOpen && IsTabHidden(s_ctrl.CurrentTab))
                s_ctrl.OpenTab((int)UISettingEnums.TabsEnum.Live2D);
            ViewChanged?.Invoke(on);
        }

        /// <summary>
        /// 그 탭(TabsEnum 값)이 지금 보기에서 숨는가 — 페이지 통째 단계(개발자 도구 = 고급 전용)가 지금 보기에서 보이지 않으면 true.
        /// 자비스 open_tab·-settingstab이 숨은 탭을 열지 않을 때 쓴다(스위치를 대신 켜지 않는다 — 스펙 §2-4).
        /// </summary>
        public static bool IsTabHidden(int tabIndex)
        {
            var page = PageOfTab(tabIndex);
            return page != null && SettingLevels.TryGetPageLevel(page, out var level) && !SettingLevels.IsShown(level, Advanced);
        }
```
바꾼 뒤:
```csharp
            var move = s_ctrl != null
                ? SettingsViewRules.TabAfterViewChange(on, s_ctrl.SettingsOpen, s_ctrl.CurrentTab, IsTabHidden, (int)UISettingEnums.TabsEnum.Live2D)
                : null;
            if (move.HasValue) s_ctrl.OpenTab(move.Value);
            ViewChanged?.Invoke(on);
        }

        /// <summary>
        /// 그 탭(TabsEnum 값)이 지금 보기에서 숨는가 — 페이지 통째 단계(개발자 도구 = 고급 전용)가 지금 보기에서 보이지 않으면 true(SettingsViewRules.IsPageHidden).
        /// 자비스 open_tab·-settingstab이 숨은 탭을 열지 않을 때 쓴다(스위치를 대신 켜지 않는다 — 스펙 §2-4).
        /// </summary>
        public static bool IsTabHidden(int tabIndex) => SettingsViewRules.IsPageHidden(PageOfTab(tabIndex), Advanced);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs` — «if (s_installed) tag.ApplyView(SettingLe»:

바꾸기 전:
```csharp
            if (s_installed) tag.ApplyView(SettingLevels.IsShown(entry.Level, Advanced));
```
바꾼 뒤:
```csharp
            // 씬을 다시 읽으면(재시작·설정 초기화) 새 씬의 코드 줄이 Install보다 먼저 만들어진다 — 그때 정적 s_installed는 옛 씬의 값이고 s_root는 파괴됐다
            // (Unity null). 옛 씬 기준으로 적용하지 않고 새 씬의 Install에 맡긴다(C1 검토 후속 M4).
            if (s_installed && s_root != null) tag.ApplyView(SettingLevels.IsShown(entry.Level, Advanced));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs` — `ApplyTabButtons` 근처:

바꾸기 전:
```csharp
        /// </summary>
        static void ApplyTabButtons()
        {
            var navButtons = s_root != null ? s_root.Find("NavRail/NavButtons") : null;
            if (navButtons == null) return;
            int tab = 0;
            Transform previous = null;
            foreach (Transform child in navButtons)
            {
                if (child.GetComponent<Button>() == null) { previous = child; continue; }
                bool show = !IsTabHidden(tab);
                if (child.gameObject.activeSelf != show) child.gameObject.SetActive(show);
                if (previous != null && previous.name.StartsWith(DividerPrefix, StringComparison.Ordinal) && previous.gameObject.activeSelf != show)
                    previous.gameObject.SetActive(show);
                previous = child;
                tab++;
            }
```
바꾼 뒤:
```csharp
        /// 칸마다 보일지는 순수 SettingsViewRules.NavChildVisibility(C1 검토 후속 I2) — 여기는 칸의 종류를 읽고 적용만 한다.
        /// </summary>
        static void ApplyTabButtons()
        {
            var navButtons = s_root != null ? s_root.Find("NavRail/NavButtons") : null;
            if (navButtons == null) return;
            var children = new List<Transform>();
            var kinds = new List<NavChildKind>();
            foreach (Transform child in navButtons)
            {
                children.Add(child);
                kinds.Add(child.GetComponent<Button>() != null ? NavChildKind.Button
                    : child.name.StartsWith(DividerPrefix, StringComparison.Ordinal) ? NavChildKind.Divider : NavChildKind.Other);
            }
            var show = SettingsViewRules.NavChildVisibility(kinds, IsTabHidden);
            for (int i = 0; i < children.Count; i++)
                if (show[i].HasValue && children[i].gameObject.activeSelf != show[i].Value) children[i].gameObject.SetActive(show[i].Value);
        }

        /// <summary>
        /// 줄의 상황이 바뀌었다(SettingLevelTag.SetContext) — "고급" 소제목을 뒤 줄에 맞춘다(C2 검토 후속 M2). Install 전이거나 소제목을 맞추는 중이면 아무것도 안 한다.
        /// </summary>
        internal static void OnRowContextChanged()
        {
            if (s_installed && s_root != null) RefreshAdvancedHeaders();
        }

        /// <summary>
        /// "고급" 소제목마다 뒤 고급 줄 가운데 하나라도 상황으로 보이면 보이고, 모두 숨으면 숨긴다(SettingsViewRules.HeaderVisible — 단계로 숨는 것은 소제목의 고급
        /// 표지가 맡는다, SetContext로 합친다). 뒤 줄이 모두 숨어 감춘 소제목 수를 돌려준다(설치 로그).
        /// </summary>
        static int RefreshAdvancedHeaders()
        {
            if (s_refreshingHeaders) return 0;
            s_refreshingHeaders = true;
            int hidden = 0;
            try
            {
                foreach (var pair in s_headers)
                {
                    if (pair.Key == null) continue;
                    var tail = pair.Value;
                    var visible = new bool[tail.Length];
                    for (int i = 0; i < tail.Length; i++) visible[i] = tail[i] != null && SettingLevelTag.IsContextVisible(tail[i].gameObject);
                    bool show = SettingsViewRules.HeaderVisible(visible);
                    if (!show) hidden++;
                    SettingLevelTag.SetContext(pair.Key, show);
                }
            }
            finally { s_refreshingHeaders = false; }
            return hidden;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs` — «/// 표지를 달아 고급이 꺼지면 함께 숨는다. 끼운 수를 돌려준다.»:

바꾸기 전:
```csharp
        /// 표지를 달아 고급이 꺼지면 함께 숨는다. 끼운 수를 돌려준다.
```
바꾼 뒤:
```csharp
        /// 표지를 달아 고급이 꺼지면 함께 숨는다. 뒤 고급 줄(스펙 행 순서의 start부터)을 함께 적어 두어 RefreshAdvancedHeaders가 상황을 맞춘다. 끼운 수를 돌려준다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs` — «SettingLevelTag.Attach(header.gameObject»:

바꾸기 전:
```csharp
                    SettingLevelTag.Attach(header.gameObject, page + "/" + spec.Id + "/" + AdvancedHeaderName, SettingLevel.Advanced);
                    inserted++;
```
바꾼 뒤:
```csharp
                    SettingLevelTag.Attach(header.gameObject, page + "/" + spec.Id + "/" + AdvancedHeaderName, SettingLevel.Advanced);
                    var tail = new List<Transform>();
                    for (int i = start; i < spec.Rows.Length; i++)
                    {
                        var row = card.Find(spec.Rows[i]);
                        if (row != null) tail.Add(row);
                    }
                    s_headers.Add(new KeyValuePair<GameObject, Transform[]>(header.gameObject, tail.ToArray()));
                    inserted++;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs` — `TagPage` 근처:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 한 페이지의 카드마다 카드 단계를 정해 표지를 달고, 카드보다 덜 보이는 행·자식에 따로 단다. 판정(카드 단계·따로 달지)은 순수 SettingLevels.CardLevel·
        /// NeedsOwnTag(EditMode SettingLevelsTests — C1 검토 후속 I2), 여기는 씬에서 찾고 붙이기만 한다.
        /// </summary>
        static void TagPage(string page, Transform content)
        {
            foreach (Transform card in content)
            {
                if (!IsCard(card)) continue;
                // 표에 행이 하나도 없는 카드(코드 줄만 — 자비스)는 카드 표지가 없다
                if (!SettingLevels.CardLevel(page, card.name, row => card.Find(row) != null, out var cardLevel)) continue;
                if (cardLevel != SettingLevel.Basic) SettingLevelTag.Attach(card.gameObject, page + "/" + card.name, cardLevel);
                foreach (var e in SettingLevels.SceneEntries(page))
                {
                    var parts = e.TargetParts;
                    if (parts.Length < 2 || parts[0] != card.name || !SettingLevels.NeedsOwnTag(e, cardLevel)) continue;
                    var target = Resolve(card, parts, 1);
                    if (target != null) SettingLevelTag.Attach(target.gameObject, e.Id, e.Level);
                }
            }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — «{»:

바꾸기 전:
```csharp
        {
            var ctx = PrepareShell(gm);
```
바꾼 뒤:
```csharp
        {
            // 새 씬을 읽기 시작한다(재시작·설정 초기화로 다시 올린 씬 포함) — 설정 창 보기 거르기의 정적 상태(옛 씬의 루트·구독·"고급" 소제목 목록)를 맨 먼저 비운다.
            // 이 뒤에 만드는 코드 줄 표지·ViewChanged 구독은 새 씬 것이다(C1 검토 후속 M4·C2 검토 후속 M5 — 전에는 SettingsViewFilter.Install 안에서 비웠다).
            SettingsUi.SettingsViewFilter.ResetForScene();
            var ctx = PrepareShell(gm);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AdvancedViewSwitch.cs` — «/// 스위치 줄을 만들고 배선한다(멱등 — 이미 있으면 그 Toggle»:

바꾸기 전:
```csharp
        /// 스위치 줄을 만들고 배선한다(멱등 — 이미 있으면 그 Toggle). 자비스 탭 템플릿이나 NavRail이 없으면 경고 한 줄과 null(보기는 저장값 그대로).
```
바꾼 뒤:
```csharp
        /// 스위치 줄을 만들고 배선한다(멱등 — 이미 있으면 그 Toggle을 지금 보기에 맞추고 ViewChanged 구독만 다시 단다: 새 씬을 읽기 시작할 때
        /// SettingsViewFilter.ResetForScene이 구독을 비우므로 일찍 돌아가면 스위치가 다른 길로 바뀐 보기를 따라가지 못한다 — C2 검토 후속 M5).
        /// 자비스 탭 템플릿이나 NavRail이 없으면 경고 한 줄과 null(보기는 저장값 그대로).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AdvancedViewSwitch.cs` — «if (existing != null) return existing.Ge»:

바꾸기 전:
```csharp
            if (existing != null) return existing.GetComponent<Toggle>();
```
바꾼 뒤:
```csharp
            if (existing != null)
            {
                var again = existing.GetComponent<Toggle>();
                if (again != null) { again.SetIsOnWithoutNotify(SettingsViewFilter.Advanced); Follow(again); }
                return again;
            }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AdvancedViewSwitch.cs` — `Follow` 근처:

바꾸기 전:
```csharp
            SettingsViewFilter.ViewChanged += on => { if (toggle != null && toggle.isOn != on) toggle.SetIsOnWithoutNotify(on); };
            go.SetActive(true);   // ToggleSwitchVisual이 OnEnable에서 노브를 지금 상태로 맞추고 onValueChanged를 다시 구독한다
            HoverHint.Attach(rt, settingRt, Loc.T(Tip));
            Debug.Log("[SettingsView] '고급 설정 보기' 스위치 설치 — " + (toggle.isOn ? "켜짐" : "꺼짐"));
            return toggle;
        }
```
바꾼 뒤:
```csharp
            Follow(toggle);
            go.SetActive(true);   // ToggleSwitchVisual이 OnEnable에서 노브를 지금 상태로 맞추고 onValueChanged를 다시 구독한다
            HoverHint.Attach(rt, settingRt, Loc.T(Tip));
            Debug.Log("[SettingsView] '고급 설정 보기' 스위치 설치 — " + (toggle.isOn ? "켜짐" : "꺼짐"));
            return toggle;
        }

        /// <summary>다른 길(숨긴 값 알림 [보기])로 보기가 바뀌면 스위치를 맞춘다 — 알림 없이(onValueChanged를 다시 부르지 않게).</summary>
        static void Follow(Toggle toggle)
            => SettingsViewFilter.ViewChanged += on => { if (toggle != null && toggle.isOn != on) toggle.SetIsOnWithoutNotify(on); };
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/HoverHint.cs` — `Attach` 근처:

바꾸기 전:
```csharp
        /// target에 풍선을 단다(이미 있으면 그 풍선의 판·글만 바꾼다). layer = 풍선을 그릴 판(대상이 든 창의 루트 — 창 위에 그려지고 창을 벗어나지 않는다).
        /// text는 번역된 글(부르는 쪽이 Loc.T). target·layer가 없으면 null.
        /// </summary>
        public static HoverHint Attach(RectTransform target, RectTransform layer, string text)
        {
            if (target == null || layer == null) return null;
            var hint = target.GetComponent<HoverHint>();
            if (hint == null) hint = target.gameObject.AddComponent<HoverHint>();
```
바꾼 뒤:
```csharp
        /// target에 풍선을 단다(이미 있으면 그 풍선의 판·글만 바꾼다 — 이미 만든 풍선 카드는 새 판으로 옮긴다). layer = 풍선을 그릴 판(대상이 든 창의 루트 —
        /// 창 위에 그려지고 창을 벗어나지 않는다). text는 번역된 글(부르는 쪽이 Loc.T). target·layer가 없으면 null.
        /// </summary>
        public static HoverHint Attach(RectTransform target, RectTransform layer, string text)
        {
            if (target == null || layer == null) return null;
            var hint = target.GetComponent<HoverHint>();
            if (hint == null) hint = target.gameObject.AddComponent<HoverHint>();
            // 판이 바뀌면 이미 만든 풍선 카드도 새 판 아래로 — 옛 판에 남으면 자리 계산(새 판 기준)과 그리는 곳이 어긋난다(C1 검토 후속 M5)
            if (hint._tipRt != null && hint._layer != layer) hint._tipRt.SetParent(layer, false);
```

- [ ] **Step 21: 테스트 통과 확인(프로젝트 전체가 컴파일된다)**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.LevelVisibilityTests|OpenMascotAI.Settings.Tests.SettingsViewRulesTests|OpenMascotAI.Settings.Tests.SettingLevelsTests", "-testResults", "$Proj\Logs\c3_t0b.xml", "-logFile", "$Proj\Logs\c3_t0b.log")
Read-TestRun "$Proj\Logs\c3_t0b.xml"
Show-CompileErrors "$Proj\Logs\c3_t0b.log"
```

Expected: `total=41 passed=41 failed=0`(LevelVisibility 8 + SettingsViewRules 5 + SettingLevels 28), `error CS` 없음 — 배치 테스트 실행은 GUI(Assembly-CSharp)까지 모두 컴파일하므로 런타임 편집의 컴파일 오류도 여기서 보인다.

- [ ] **Step 22: 커밋(0b)**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/LevelVisibility.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/LevelVisibility.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsViewRules.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsViewRules.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingLevelTag.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AdvancedViewSwitch.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/HoverHint.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/LevelVisibilityTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/LevelVisibilityTests.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsViewRulesTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsViewRulesTests.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs
git status --short
git commit -m "refactor(client): 설정 줄 보임 판정을 순수 어셈블리로 — 단계 × 상황(Settings/LevelVisibility), 카드 단계·따로 표지 달기(SettingLevels.CardLevel·NeedsOwnTag), 숨은 탭·메뉴 칸·끄면 캐릭터 탭으로·'고급' 소제목은 뒤 고급 줄이 하나라도 상황으로 보일 때만(Settings/SettingsViewRules), 런타임은 찾고 적용만, 새 씬을 읽기 시작할 때 보기 거르기 정적 상태·구독 비우기(UiRuntimeBootstrap.Install 첫머리)와 스위치 구독 다시 달기, 반사 대조는 windows만 통째로, 풍선 도움말 판 바꾸기 — C1 검토 후속 I2·M2·M4·M5, C2 검토 후속 M2·M5, 캐릭터 앱 C3

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

#### 0c — 캡처 모니터 사용자 데이터 표지·말 감지 파일 카드·기동 자가 점검(C1 검토 후속 M3·M6·M7)

리얼톡 캡처 모니터 드롭다운의 선택지(모니터 이름)는 사용자 데이터인데 표지가 없어 글 쏟기·금지어 검사에 들어갔다(M3). 소리·마이크 탭의 말 감지 파일 받기 카드를 원래 코드가 `SetActive`로 켜고 꺼 단계 표지를 덮을 수 있었다(M6 — `SetContext`로). 기동 자가 점검에 두 대조를 더한다(M7): 옛 탭 이름 별칭(`SettingsTabNames.Aliases`)의 대상이 모두 `TabsEnum`에 있는가, 페이지 통째 단계(`SettingLevels.PageLevels` — 개발자 도구·도움말·정보)의 페이지가 모두 `ContentArea` 아래 있는가.

- [ ] **Step 23: 실패하는 테스트 작성**

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsTabNamesTests.cs` — `AliasTargets_AllExistInTheMergedTabs` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        // ── 별칭 대상이 지금 탭에 있는가(C1 검토 후속 M7 — 기동 자가 점검) ──
        [Test]
        public void AliasTargets_AllExistInTheMergedTabs()
        {
            Assert.That(SettingsTabNames.MissingAliasTargets(Merged), Is.Empty);
            Assert.That(SettingsTabNames.MissingAliasTargets(new[] { "live2d", "VOICE", "lock", "etc" }), Is.Empty, "대소문자 무시");
        }

        [Test]
        public void AliasTargets_MissingOnesAreListedOnce()
        {
            Assert.That(SettingsTabNames.MissingAliasTargets(new[] { "Live2D", "Voice" }), Is.EquivalentTo(new[] { "Lock", "Etc" }));
            Assert.That(SettingsTabNames.MissingAliasTargets(null), Is.EquivalentTo(new[] { "Voice", "Lock", "Etc" }));
        }
    }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs` — `PageLevelPages_AreTheWholePageTabs` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        [Test]
        public void PageLevelPages_AreTheWholePageTabs()
        {
            // 기동 자가 점검이 ContentArea에 이 페이지들이 있는지 본다(C1 검토 후속 M7)
            Assert.That(SettingLevels.PageLevelPages, Is.EquivalentTo(new[] { "Debug", "Guide", "About" }));
            foreach (var page in SettingLevels.PageLevelPages)
                Assert.That(SettingLevels.TryGetPageLevel(page, out _), Is.True, page);
        }
    }
```

- [ ] **Step 24: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsTabNamesTests|OpenMascotAI.Settings.Tests.SettingLevelsTests", "-testResults", "$Proj\Logs\c3_t0c_red.xml", "-logFile", "$Proj\Logs\c3_t0c_red.log")
Show-CompileErrors "$Proj\Logs\c3_t0c_red.log"
```

Expected: 컴파일 실패 — `'SettingsTabNames'에는 'MissingAliasTargets'에 대한 정의가 …`·`'SettingLevels'에는 'PageLevelPages'에 대한 정의가 …`(CS0117), 결과 XML 없음.

- [ ] **Step 25: 구현**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs` — `IndexOfName` 근처:

바꾸기 전:
```csharp
        }

        /// <summary>대소문자를 무시하고 같은 이름의 자리. 없으면 -1.</summary>
        static int IndexOfName(IReadOnlyList<string> names, string name)
```
바꾼 뒤:
```csharp
        }

        /// <summary>
        /// 별칭이 가리키는 탭 이름 가운데 지금 탭 목록(tabNames — TabsEnum 이름)에 없는 것(C1 검토 후속 M7 — 기동 자가 점검 GUI/SettingsUi/SettingsLayoutCheck가 부른다).
        /// TabsEnum 이름을 바꾸고 별칭을 그대로 두면 옛 이름이 아무 탭도 열지 못한다. 목록이 없으면 별칭 대상 모두.
        /// </summary>
        public static List<string> MissingAliasTargets(IReadOnlyList<string> tabNames)
        {
            var missing = new List<string>();
            foreach (var target in Aliases.Values)
                if ((tabNames == null || IndexOfName(tabNames, target) < 0) && !missing.Contains(target)) missing.Add(target);
            return missing;
        }

        /// <summary>대소문자를 무시하고 같은 이름의 자리. 없으면 -1.</summary>
        static int IndexOfName(IReadOnlyList<string> names, string name)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs` — `IsShown` 근처:

바꾸기 전:
```csharp
            => PageLevels.TryGetValue(page ?? "", out level);

        /// <summary>그 단계의 줄이 지금 보기에서 보이는가 — Basic은 늘, Advanced는 고급을 켰을 때만, Hidden·Internal은 늘 숨김.</summary>
        public static bool IsShown(SettingLevel level, bool advanced)
```
바꾼 뒤:
```csharp
            => PageLevels.TryGetValue(page ?? "", out level);

        /// <summary>페이지 통째 단계를 둔 페이지 이름(ContentArea 아래 — Debug·Guide·About). 기동 자가 점검이 씬에 그 페이지가 있는지 본다(C1 검토 후속 M7).</summary>
        public static IEnumerable<string> PageLevelPages => PageLevels.Keys;

        /// <summary>그 단계의 줄이 지금 보기에서 보이는가 — Basic은 늘, Advanced는 고급을 켰을 때만, Hidden·Internal은 늘 숨김.</summary>
        public static bool IsShown(SettingLevel level, bool advanced)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsLayoutCheck.cs` — «// 줄(예약 앞붙이 SettingLevels.RuntimeRowPref»:

바꾸기 전:
```csharp
// 줄(예약 앞붙이 SettingLevels.RuntimeRowPrefix — "고급" 소제목·숨긴 값 알림)은 행 순서 비교에서 건너뛴다.
// 호출처: UiRuntimeBootstrap.Install(설정 바인딩 설치 뒤).
```
바꾼 뒤:
```csharp
// 줄(예약 앞붙이 SettingLevels.RuntimeRowPrefix — "고급" 소제목·숨긴 값 알림)은 행 순서 비교에서 건너뛴다.
// 탭 이름 별칭(Settings/SettingsTabNames — 자비스 open_tab·-settingstab)이 가리키는 탭이 TabsEnum에 있고 페이지 통째 단계의 페이지가 ContentArea에 있는지도
// 본다(C1 검토 후속 M7 — TabsEnum·페이지 이름을 바꾸고 표를 그대로 두면 조용히 아무것도 열지 않는다).
// 호출처: UiRuntimeBootstrap.Install(설정 바인딩 설치 뒤).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsLayoutCheck.cs` — `TabTableDrift` 근처:

바꾸기 전:
```csharp
            else Debug.LogWarning("[SettingsLayout] 단계 표(SettingLevels)에 있는데 씬에 없는 줄 " + missing.Count + "개: " + string.Join(", ", missing));
        }
```
바꾼 뒤:
```csharp
            else Debug.LogWarning("[SettingsLayout] 단계 표(SettingLevels)에 있는데 씬에 없는 줄 " + missing.Count + "개: " + string.Join(", ", missing));
            var drift = TabTableDrift(settingRt);
            if (drift.Count == 0) Debug.Log("[SettingsLayout] 탭 별칭·페이지 단계 — 탭과 일치");
            else Debug.LogWarning("[SettingsLayout] 탭 표가 지금 탭과 다름(SettingsTabNames.Aliases·SettingLevels 페이지 단계): " + string.Join(" / ", drift));
        }

        /// <summary>별칭 대상이 TabsEnum에 없거나 페이지 통째 단계의 페이지가 ContentArea에 없는 것(빈 목록 = 일치).</summary>
        static List<string> TabTableDrift(Transform settingRt)
        {
            var drift = new List<string>();
            foreach (var target in SettingsTabNames.MissingAliasTargets(System.Enum.GetNames(typeof(UISettingEnums.TabsEnum))))
                drift.Add("별칭 대상 탭 없음 " + target);   // loc-ignore — 로그용
            var area = settingRt != null ? settingRt.Find("ContentArea") : null;
            foreach (var page in SettingLevels.PageLevelPages)
                if (area == null || area.Find(page) == null) drift.Add("페이지 없음 " + page);   // loc-ignore — 로그용
            return drift;
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs` — «_captureMonitorDropdown = Pick(dd, (int)»:

바꾸기 전:
```csharp
            _captureMonitorDropdown = Pick(dd, (int)UISettingEnums.DropDownEnum.CaptureMonitor, "CaptureMonitor");
            RefreshCaptureMonitorOptions();
```
바꾼 뒤:
```csharp
            _captureMonitorDropdown = Pick(dd, (int)UISettingEnums.DropDownEnum.CaptureMonitor, "CaptureMonitor");
            MarkUserData(_captureMonitorDropdown);   // 모니터 이름은 사용자 데이터(장치 이름) — 글 쏟기가 건너뛴다(C1 검토 후속 M3)
            RefreshCaptureMonitorOptions();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Tabs.cs` — «_audioModelDownloader.VadDownloadScreen.»:

바꾸기 전:
```csharp
            _audioModelDownloader.VadDownloadScreen.SetActive(!RuntimeState.IsExistedVad);
            _audioModelDownloader.VadDownloadStatus.SetActive(RuntimeState.IsExistedVad);
```
바꾼 뒤:
```csharp
            // 말 시작·끝 감지 파일 카드는 단계 표지가 붙을 수 있는 줄(스펙 §4-5) — 단계가 숨긴 동안 덮어 켜지 않게 SetContext로(C1 검토 후속 M6)
            SettingLevelTag.SetContext(_audioModelDownloader.VadDownloadScreen, !RuntimeState.IsExistedVad);
            SettingLevelTag.SetContext(_audioModelDownloader.VadDownloadStatus, RuntimeState.IsExistedVad);
```

- [ ] **Step 26: 테스트 통과 확인**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsTabNamesTests|OpenMascotAI.Settings.Tests.SettingLevelsTests", "-testResults", "$Proj\Logs\c3_t0c.xml", "-logFile", "$Proj\Logs\c3_t0c.log")
Read-TestRun "$Proj\Logs\c3_t0c.xml"
Show-CompileErrors "$Proj\Logs\c3_t0c.log"
```

Expected: `total=75 passed=75 failed=0`(SettingsTabNames 46 + SettingLevels 29), `error CS` 없음.

- [ ] **Step 27: 커밋(0c)**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsLayoutCheck.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Tabs.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsTabNamesTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs
git status --short
git commit -m "fix(client): 리얼톡 캡처 모니터 드롭다운에 사용자 데이터 표지, 말 감지 파일 받기 카드는 SetContext로 켜고 끈다(단계 표지를 덮지 않게), 기동 자가 점검이 탭 별칭 대상(SettingsTabNames.MissingAliasTargets)과 페이지 통째 단계의 페이지(SettingLevels.PageLevelPages)도 씬과 대조 — C1 검토 후속 M3·M6·M7, 캐릭터 앱 C3

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

#### 0d — 확인 카드가 보이게·숨긴 값 알림의 옛 기본값·[보기] 강조(C2 검토 후속 I1·I2·M1·M2)

'설정 초기화' 확인 카드는 C2에서 긴 일반 탭의 맨 끝 자식이 되어 켜기만 하면 보이는 곳 아래에 열린다 — 트레이로 와서 [초기화]를 누르면 아무 일도 안 하는 것처럼 보인다(I1). 서버 다시 시작 확인 카드처럼 `InlineConfirmCard.Show`(켜고 보이게 스크롤)로 열고, 잠금 확인 카드도 같게 한다(순수 부분은 이미 테스트된 `ScrollRevealMath`뿐이라 새 테스트 없이 사용자 실측 점검표에 둔다). 숨긴 값 알림이 기본값을 바꾸기 전에 만든 `settings.json`의 옛 기본값을 사용자가 바꾼 값으로 센다(I2 — K4(2026-10-01)가 최대 프레임 기본을 0.3 → 0.111로 바꾸고 K11 이관은 최저·낮음·보통만 옮겨 높음(기본 프리셋 3) 이상은 0.3이 남는다 → 대부분의 기존 사용자에게 "고급 설정에서 바꾼 값이 1개 있어요 (최대 프레임)"; 캐릭터 말투(LoRA)는 2026-08-27에 끔 → 켬). 사용자가 바꾼 적 없는 값이라 세지 않는다(이 판단은 사용자 대신 정했다 — 계획에서 정한 것). [보기]의 강조색은 코루틴이 멈추면(페이지가 숨거나 창이 닫히면) 남았고, 다시 누르면 강조색을 '원래 색'으로 잡았다(M1 — 강조한 글자·원래 색을 필드에 두고 `OnDisable`·다음 [보기] 전에 되돌린다). [보기]는 보기를 적용한 뒤 보이는 첫 바뀐 칸으로 가고, 모두 상황으로 숨었으면 첫 칸의 카드로(M2).

- [ ] **Step 28: 실패하는 테스트 작성**

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/HiddenValuesTests.cs` — `FloatToleranceAndTrimmedText` 근처:

바꾸기 전:
```csharp
        [Test]
        public void FloatToleranceAndTrimmedText()
```
바꾼 뒤:
```csharp
        [Test]
        public void LegacyDefaults_AreNotAChange()
        {
            // C2 검토 후속 I2 — 기본값을 바꾸기 전에 만든 settings.json(사용자가 바꾼 적 없다): 높음(3) 프리셋의 최대 프레임 0.3, 캐릭터 말투 끔
            var s = new AppSettings();
            s.graphics.presetId = 3;
            s.graphics.frameLimit = FrameLimitMigrationRules.LegacyDefaultFrameLimit01;
            Func<int, int> fps = preset => preset == 0 ? 30 : preset == 1 ? 45 : preset == 2 ? 60 : 0;
            Assert.That(Changed("Graphic", s, fps), Is.Empty, "K4 전 기본값 0.3 — K11 이관 밖(높음 이상)이라 그대로 남은 값");
            Assert.That(Changed("Graphic", s), Is.Empty, "권장 fps를 몰라도");
            s.jarvis.useLora = false;
            Assert.That(Changed("Jarvis", s), Is.Empty, "2026-08-27 전 기본값(끔)");
            s.graphics.frameLimit = 0.5f;
            Assert.That(Names("Graphic", s, fps), Is.EqualTo(new[] { "최대 프레임" }), "옛 기본값이 아닌 값은 그대로 센다");
            Assert.That(HiddenValues.IsLegacyDefault("graphics.frameLimit", 0.3f), Is.True);
            Assert.That(HiddenValues.IsLegacyDefault("jarvis.useLora", false), Is.True);
            Assert.That(HiddenValues.IsLegacyDefault("jarvis.useLora", true), Is.False);
            Assert.That(HiddenValues.IsLegacyDefault("server.port", ""), Is.False);
        }

        [Test]
        public void FloatToleranceAndTrimmedText()
```

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.HiddenValuesTests", "-testResults", "$Proj\Logs\c3_t0d_red.xml", "-logFile", "$Proj\Logs\c3_t0d_red.log")
Show-CompileErrors "$Proj\Logs\c3_t0d_red.log"
```

Expected: 컴파일 실패 — `'HiddenValues'에는 'IsLegacyDefault'에 대한 정의가 …`(CS0117), 결과 XML 없음.

- [ ] **Step 29: 구현**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/HiddenValues.cs` — «// 않는다), 숨김·내부 칸과 알림 이름이 없는 줄(표에서 고급이 아니»:

바꾸기 전:
```csharp
// 않는다), 숨김·내부 칸과 알림 이름이 없는 줄(표에서 고급이 아니다). 값은 리플렉션 없이 경로 표(Readers)로 읽는다(IL2CPP — EditMode
```
바꾼 뒤:
```csharp
// 않는다), 기본값을 바꾸기 전의 옛 기본값(IsLegacyDefault — 사용자가 바꾼 적 없는 값, C2 검토 후속 I2), 숨김·내부 칸과 알림 이름이 없는 줄(표에서
// 고급이 아니다). 값은 리플렉션 없이 경로 표(Readers)로 읽는다(IL2CPP — EditMode
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/HiddenValues.cs` — `FrameLimitPath` 근처:

바꾸기 전:
```csharp
        const string FrameLimitPath = "graphics.frameLimit";
        const string PortPath = "server.port";

        static readonly AppSettings s_defaults = new AppSettings();
```
바꾼 뒤:
```csharp
        const string FrameLimitPath = "graphics.frameLimit";
        const string PortPath = "server.port";
        const string UseLoraPath = "jarvis.useLora";
        /// <summary>캐릭터 말투(LoRA)의 옛 기본값 — 2026-08-27(99ca8bec)에 끔 → 켬으로 바꿨다. 그 전에 만든 settings.json에는 끔이 그대로 있다.</summary>
        const bool LegacyUseLora = false;

        static readonly AppSettings s_defaults = new AppSettings();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/HiddenValues.cs` — «if (Same(path, now, def)) continue;»:

바꾸기 전:
```csharp
                    if (Same(path, now, def)) continue;
                    if (path == FrameLimitPath && IsPresetFrameLimit(values, suggestedFpsOf)) continue;
```
바꾼 뒤:
```csharp
                    if (Same(path, now, def)) continue;
                    if (IsLegacyDefault(path, now)) continue;
                    if (path == FrameLimitPath && IsPresetFrameLimit(values, suggestedFpsOf)) continue;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/HiddenValues.cs` — `IsPresetFrameLimit` 근처:

바꾸기 전:
```csharp
        }

        /// <summary>최대 프레임이 지금 화면 품질 프리셋의 권장 fps와 같은가(프리셋을 고를 때 GraphicsPanelController가 옮겨 놓은 값).</summary>
        static bool IsPresetFrameLimit(AppSettings values, Func<int, int> suggestedFpsOf)
```
바꾼 뒤:
```csharp
        }

        /// <summary>
        /// 기본값을 바꾸기 전의 옛 기본값인가(C2 검토 후속 I2) — JsonUtility는 모든 칸을 써서 그 전에 만든 settings.json에는 옛 기본값이 남는다. 사용자가 바꾼 값이
        /// 아니라 세지 않는다: 최대 프레임 0.3(K4 2026-10-01이 0.111로 바꿨고 K11 이관은 최저·낮음·보통만 옮겨 높음 이상은 0.3이 남는다 —
        /// FrameLimitMigrationRules.IsLegacyDefault), 캐릭터 말투(LoRA) 끔(2026-08-27에 켬으로).
        /// </summary>
        public static bool IsLegacyDefault(string path, object value)
        {
            if (path == FrameLimitPath) return value is float f && FrameLimitMigrationRules.IsLegacyDefault(f);
            if (path == UseLoraPath) return value is bool b && b == LegacyUseLora;
            return false;
        }

        /// <summary>최대 프레임이 지금 화면 품질 프리셋의 권장 fps와 같은가(프리셋을 고를 때 GraphicsPanelController가 옮겨 놓은 값).</summary>
        static bool IsPresetFrameLimit(AppSettings values, Func<int, int> suggestedFpsOf)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs` — «// [보기]는 스위치를 켜고(바로 저장 — SettingsViewFil»:

바꾸기 전:
```csharp
// [보기]는 스위치를 켜고(바로 저장 — SettingsViewFilter.SetAdvanced) 첫 칸으로 스크롤한 뒤 잠깐 강조한다. 판정은 순수 Settings/HiddenValues(비교 대상 =
```
바꾼 뒤:
```csharp
// [보기]는 스위치를 켜고(바로 저장 — SettingsViewFilter.SetAdvanced) 보기가 바뀐 뒤 보이는 첫 바뀐 칸(상황으로 숨은 칸 — 대기 모션을 끈 무작위 칸 — 은
// 건너뛰고, 다 숨었으면 첫 칸의 카드)으로 스크롤한 뒤 잠깐 강조한다. 강조한 글자와 원래 색은 필드에 두어 페이지가 숨거나 창이 닫히면(OnDisable)·다시
// 누르기 전에 되돌린다(C2 검토 후속 M1·M2 — 코루틴이 멈추면 강조색이 남았다). 판정은 순수 Settings/HiddenValues(비교 대상 =
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs` — «Func<int, int> _suggestedFps;»:

바꾸기 전:
```csharp
        Func<int, int> _suggestedFps;
        float _next;

        /// <summary>
```
바꾼 뒤:
```csharp
        Func<int, int> _suggestedFps;
        float _next;
        TMP_Text[] _flashLabels;   // 지금 강조 중인 글자(없으면 null) — 되돌릴 대상
        Color[] _flashOriginal;    // 그 글자들의 원래 색

        /// <summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs` — `OnEnable` 근처:

바꾸기 전:
```csharp
        void OnEnable() => _next = 0f;

        /// <summary>페이지가 보이는 동안 RefreshInterval마다 다시 센다(편집 중인 Draft를 따라간다).</summary>
        void Update()
```
바꾼 뒤:
```csharp
        void OnEnable() => _next = 0f;

        /// <summary>페이지가 숨거나 창이 닫혔다 — 강조 코루틴은 멈췄으니 강조한 글자를 원래 색으로 되돌린다(C2 검토 후속 M1).</summary>
        void OnDisable() => EndFlash();

        /// <summary>페이지가 보이는 동안 RefreshInterval마다 다시 센다(편집 중인 Draft를 따라간다).</summary>
        void Update()
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs` — `OnShow` 근처:

바꾸기 전:
```csharp
        /// <summary>[보기] — '고급 설정 보기'를 켜고(바로 저장) 첫 바뀐 칸으로 스크롤해 잠깐 강조한다.</summary>
        void OnShow()
        {
            var changed = HiddenValues.Changed(_page, SettingsService.Active, _suggestedFps);
            SettingsViewFilter.SetAdvanced(true);
            var target = changed.Count > 0 ? SettingsViewFilter.RowOf(changed[0].Entry) : null;
            if (target != null && isActiveAndEnabled) StartCoroutine(RevealAndFlash(target));
        }

        /// <summary>보기가 바뀐 레이아웃이 반영된 뒤 target이 보이게 스크롤하고(최소한만), 그 안의 글자를 강조색으로 잠깐 바꿨다 되돌린다(알파는 건드리지 않는다).</summary>
        IEnumerator RevealAndFlash(RectTransform target)
        {
            yield return null;
            if (target == null) yield break;
            InlineConfirmCard.Reveal(target);
            var labels = target.GetComponentsInChildren<TMP_Text>(false);
            var original = new Color[labels.Length];
            for (int i = 0; i < labels.Length; i++) { original[i] = labels[i].color; labels[i].color = UiTheme.Accent; }
            yield return new WaitForSecondsRealtime(FlashSeconds);
            for (int i = 0; i < labels.Length; i++)
                if (labels[i] != null) labels[i].color = original[i];
```
바꾼 뒤:
```csharp
        /// <summary>[보기] — '고급 설정 보기'를 켜고(바로 저장) 보이는 첫 바뀐 칸으로 스크롤해 잠깐 강조한다. 앞 강조가 남아 있으면 먼저 되돌린다.</summary>
        void OnShow()
        {
            var changed = HiddenValues.Changed(_page, SettingsService.Active, _suggestedFps);
            EndFlash();
            SettingsViewFilter.SetAdvanced(true);
            if (changed.Count > 0 && isActiveAndEnabled) StartCoroutine(RevealAndFlash(changed));
        }

        /// <summary>
        /// 보기가 바뀐 레이아웃이 반영된 뒤 보이는 첫 바뀐 칸(RevealTarget)이 보이게 스크롤하고(최소한만), 그 안의 글자를 강조색으로 잠깐 바꿨다 되돌린다
        /// (알파는 건드리지 않는다). 강조한 글자·원래 색은 필드에 둔다 — 중간에 멈춰도 OnDisable·다음 [보기]가 되돌린다.
        /// </summary>
        IEnumerator RevealAndFlash(List<HiddenValueChange> changed)
        {
            yield return null;
            var target = RevealTarget(changed);
            if (target == null) yield break;
            InlineConfirmCard.Reveal(target);
            _flashLabels = target.GetComponentsInChildren<TMP_Text>(false);
            _flashOriginal = new Color[_flashLabels.Length];
            for (int i = 0; i < _flashLabels.Length; i++) { _flashOriginal[i] = _flashLabels[i].color; _flashLabels[i].color = UiTheme.Accent; }
            yield return new WaitForSecondsRealtime(FlashSeconds);
            EndFlash();
        }

        /// <summary>
        /// [보기]가 갈 곳(C2 검토 후속 M2) — 바뀐 칸 가운데 보기를 적용한 뒤 지금 보이는(activeInHierarchy) 첫 줄. 모두 상황으로 숨었으면(대기 모션을 끈 무작위·고정 칸)
        /// 첫 칸이 든 카드(CardHeader를 자식으로 가진 가장 가까운 조상). 없으면 null.
        /// </summary>
        static RectTransform RevealTarget(List<HiddenValueChange> changed)
        {
            if (changed == null || changed.Count == 0) return null;
            foreach (var c in changed)
            {
                var row = SettingsViewFilter.RowOf(c.Entry);
                if (row != null && row.gameObject.activeInHierarchy) return row;
            }
            for (Transform t = SettingsViewFilter.RowOf(changed[0].Entry); t != null; t = t.parent)
                if (t.Find("CardHeader") != null) return t.gameObject.activeInHierarchy ? t as RectTransform : null;
            return null;
        }

        /// <summary>강조한 글자를 원래 색으로 되돌리고 비운다(강조 중이 아니면 아무것도 안 한다).</summary>
        void EndFlash()
        {
            if (_flashLabels == null) return;
            for (int i = 0; i < _flashLabels.Length; i++)
                if (_flashLabels[i] != null) _flashLabels[i].color = _flashOriginal[i];
            _flashLabels = null;
            _flashOriginal = null;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — «btn.onClick.AddListener(() => confirmGo.»:

바꾸기 전:
```csharp
            btn.onClick.AddListener(() => confirmGo.SetActive(true));
```
바꾼 뒤:
```csharp
            // 확인 카드는 긴 일반 탭의 맨 끝이라 켜기만 하면 보이는 곳 아래에 열려 [초기화]가 아무 일도 안 하는 것처럼 보였다 — 켜고 보이게 스크롤한다
            // (서버 다시 시작 확인 카드와 같은 InlineConfirmCard.Show, C2 검토 후속 I1)
            btn.onClick.AddListener(() => InlineConfirmCard.Show(confirmGo));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — «lockBtn.onClick.AddListener(() => confir»:

바꾸기 전:
```csharp
            lockBtn.onClick.AddListener(() => confirmGo.SetActive(true));
```
바꾼 뒤:
```csharp
            lockBtn.onClick.AddListener(() => InlineConfirmCard.Show(confirmGo));   // 켜고 보이게 스크롤(C2 검토 후속 I1 — 설정 초기화 확인 카드와 같게)
```

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.HiddenValuesTests", "-testResults", "$Proj\Logs\c3_t0d.xml", "-logFile", "$Proj\Logs\c3_t0d.log")
Read-TestRun "$Proj\Logs\c3_t0d.xml"
Show-CompileErrors "$Proj\Logs\c3_t0d.log"
```

Expected: `total=15 passed=15 failed=0`, `error CS` 없음.

- [ ] **Step 30: 커밋(0d)**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/HiddenValues.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/HiddenValuesTests.cs
git status --short
git commit -m "fix(client): '설정 초기화'·잠금 확인 카드를 켜면 보이게 스크롤(InlineConfirmCard.Show — 긴 일반 탭 끝에서 [초기화]가 안 되는 것처럼 보였다), 숨긴 값 알림이 옛 기본값(최대 프레임 0.3 — K4 전·K11 이관 밖의 높음 이상, 캐릭터 말투 끔 — 2026-08-27 전)을 바꾼 값으로 세지 않는다, [보기] 강조색을 OnDisable·다시 누르기 전에 되돌리고 보이는 첫 바뀐 칸(다 숨었으면 그 카드)으로 — C2 검토 후속 I1·I2·M1·M2, 캐릭터 앱 C3

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

#### Task 0 끝 확인 — 여기서 멈춰 검토를 받아도 된다

- [ ] **Step 31: EditMode 전체·게이트**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c3_t0_full.xml", "-logFile", "$Proj\Logs\c3_t0_full.log")
Read-TestRun "$Proj\Logs\c3_t0_full.xml"
Show-CompileErrors "$Proj\Logs\c3_t0_full.log"
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
& $PY scripts/ui/check_client_copy.py
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
```

Expected: `total=B+23`(C2 끝이 3354면 3377), `failed=1`(Step 4와 같은 `OrtUnityEnvTest.GetOrtLibPathExists`만), `error CS` 없음; `P+5 passed, S skipped`; `위반 267건 · 기준치 267건 · … 새 위반 0 · 고쳐짐 0`; 관리 패널 정적 테스트 Step 5와 같은 수.

- [ ] **Step 32: Win64 빌드(스크래치 사본 → 스크래치 빌드 폴더)**

빌드 출력도 짧은 정션으로(IL2CPP 산출물 경로 260자). 확인용 빌드의 제품 이름은 `Sync-Scratch`가 사본에서만 `OpenMascotAI C3 Check`로 바꿔 둔다(exe 이름은 그대로 `OpenMascotAI.exe`).

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Select-String -Path "$Proj\ProjectSettings\ProjectSettings.asset" -Pattern "^  productName:"
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$Tmp\omac3b", "-logFile", "$Proj\Logs\c3_t0_build.log") -TimeoutMin 60
Select-String -Path "$Proj\Logs\c3_t0_build.log" -Pattern "\[PlayerBuild\]"
Show-CompileErrors "$Proj\Logs\c3_t0_build.log"
```

Expected: `productName: OpenMascotAI C3 Check`, `[PlayerBuild] Succeeded errors=0 …`, `error CS` 없음. 빌드 폴더 `<스크래치>\c3build`에 `OpenMascotAI.exe`가 있다.

- [ ] **Step 33: 실빌드 — C1·C2 검토 후속**

먼저 확인한다: ① 사용자의 캐릭터 앱이 켜져 있지 않아야 한다 — `Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Select-Object Id, Path`에 `c3build`가 아닌 경로가 보이면 멈추고 사용자에게 잠시 꺼 달라고 보고한다(사용자 앱을 대신 끄지 않는다). ② 확인용 설정은 서버 포트 47545(아무도 듣지 않는다)라 시작 화면이 서버 실패 화면에서 30초 뒤 스스로 넘어간다(이 시점의 시작 화면은 아직 C2의 옛 화면이다). 앱은 바탕화면 위에 1~2분 뜬다(누르지 않는다). PowerShell(`$B` = `<스크래치>\c3build`, `$O` = `<스크래치>\c3out`):

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $B = "<스크래치>\c3build"; $O = "<스크래치>\c3out"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
& $PY "<스크래치>\c3run.py" $B $O t0_legacy --lang ko --set graphics.presetId=3 --set graphics.frameLimit=0.3 --set jarvis.useLora=false --expect 2 --seconds 150 -- -uitextdump "$O\t0_legacy.json" -settingstab "Graphic,Jarvis" -settingstabdelay 10 -settingstabstep 2.5
& $PY "<스크래치>\c3check.py" $R "$O\t0_legacy.json" --where settings/Graphic settings/Jarvis --absent "고급 설정에서 바꾼 값이 1개 있어요 (최대 프레임)" "고급 설정에서 바꾼 값이 1개 있어요 (캐릭터 말투(LoRA))"
& $PY "<스크래치>\c3run.py" $B $O t0_idle_off --lang ko --set character.idleMotion=false --expect 1 --seconds 150 --log-has "소제목 4곳(뒤 줄이 모두 숨어 감춘 곳 1)" -- -uiview advanced -settingstab "Live2D" -settingstabdelay 10
& $PY "<스크래치>\c3run.py" $B $O t0_idle_on --lang ko --expect 1 --seconds 150 --log-has "소제목 4곳(뒤 줄이 모두 숨어 감춘 곳 0)" -- -uiview advanced -settingstab "Live2D" -settingstabdelay 10
```

Expected: `t0_legacy: shown 2개`, `Exception 줄 0개`, c3check 종료 코드 0 — 높음 프리셋의 최대 프레임 0.3·캐릭터 말투 끔이 알림 줄을 만들지 않는다(고치기 전에는 "…1개 있어요 (최대 프레임)"이 그래픽 탭 맨 아래에 떴다). `t0_idle_off`·`t0_idle_on`: 각각 `shown 1개`, 종료 코드 0(로그 `[SettingsView] 설치 — -uiview advanced · "고급" 소제목 4곳(뒤 줄이 모두 숨어 감춘 곳 1)` — 대기 모션을 끄면 반응 카드의 "고급"이 숨는다, 켜져 있으면 `…감춘 곳 0)`), 로그에 `[SettingsLayout] 탭 별칭·페이지 단계 — 탭과 일치`(0c의 새 자가 점검)가 보인다.

- [ ] **Step 34: 정리**

스크래치 빌드만 끈다 — 경로로 골라(사용자가 쓰는 앱을 끄지 않게): `Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c3build*" } | Stop-Process`. 손으로 눌러 봐야 하는 것(확인 카드가 보이게 스크롤, [보기] 강조 되돌리기, 소프트 재시작 뒤 스위치 따라가기)은 Task 9 Step 5의 사용자 실측 점검표 1~3에 있다. **여기까지가 Task 0이다** — C1·C2 검토 후속만 따로 내보내려면 이 상태에서 멈춘다.

---

### Task 1: 연결 결과 넓히기 — `/health` 한 번의 결과를 원인 판정이 쓰는 갈래로(순수)

스펙 §8-1: 지금 `IntroFlowModel.ClassifyHealth`는 준비됨·준비 중·접속 거부·실패 넷뿐이라 연결 거절·시간 초과·주소 못 찾음과 401·429·다른 프로그램의 응답을 버린다. 갈래를 넓히고(앞 넷의 자리는 그대로 — 0값은 실패), 전송 오류는 `UnityWebRequest.error` 글로 가른다(`ClassifyTransport` — "Cannot resolve destination host"·"Request timeout"·"Cannot connect to destination host" — 실빌드에서 세 글이 맞는지는 Task 8이 본다, 스펙 §15). '▸ 자세히'에 보일 원문(시도한 주소·응답 코드·오류 글)은 `HealthProbe`에 함께 담는다. 서버를 켜는 동안 관리 패널이 '켜는 중'이라고 하면 포트를 열기 전의 연결 실패는 정상이라 세지 않는다(`ServerWarmupWait.Observe(…, panelStarting)` — §8-2 L3). 이 Task는 순수 쪽과 그 이름을 쓰는 두 줄만 바꾼다 — 화면은 Task 5.

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs`, `…/Intro/Model/ServerWarmupWait.cs`, `…/Intro/IntroFlowController.cs`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs`, `…/Intro/ServerWarmupWaitTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs` — `Health_200은_본문과_관계없이_Ready` 근처:

바꾸기 전:
```csharp
            // K3 검토: 본문 판정은 503에만 — 다른 오류 응답의 본문에 같은 글자가 있어도 준비 중으로 보지 않는다.
            Assert.AreEqual(ServerHealthStatus.Failed, IntroFlowModel.ClassifyHealth(500, false, "{\"status\":\"warming_up\"}"));
            Assert.AreEqual(ServerHealthStatus.Failed, IntroFlowModel.ClassifyHealth(502, false, "{\"status\":\"warming_up\"}"));
        }

        [Test] public void Health_200은_본문과_관계없이_Ready()
            => Assert.AreEqual(ServerHealthStatus.Ready, IntroFlowModel.ClassifyHealth(200, false, "{\"status\":\"warming_up\"}"));

        [Test] public void Health_503이어도_status키_warming_up이_아니면_Failed()
        {
            // 서버의 503은 {"status":"warming_up"} 하나뿐이다 — 프록시의 "Service Unavailable"·다른 키의 부분 문자열은 준비 중이 아니다.
            Assert.AreEqual(ServerHealthStatus.Failed, IntroFlowModel.ClassifyHealth(503, false, null));
            Assert.AreEqual(ServerHealthStatus.Failed, IntroFlowModel.ClassifyHealth(503, false, "Service Unavailable"));
            Assert.AreEqual(ServerHealthStatus.Failed, IntroFlowModel.ClassifyHealth(503, false, "{\"detail\":\"warming_up\"}"));
            Assert.AreEqual(ServerHealthStatus.Failed, IntroFlowModel.ClassifyHealth(503, false, "{\"status\":\"not_warming_up\"}"));
            Assert.AreEqual(ServerHealthStatus.Failed, IntroFlowModel.ClassifyHealth(503, false, "{\"status\":\"warming_up_done\"}"));
        }

        // ── 접속 토큰 거부(보안 S2 2단계) — 서버가 꺼진 것과 따로 알린다 ──

        [Test] public void Health_401과_429는_AccessDenied()
        {
            Assert.AreEqual(ServerHealthStatus.AccessDenied, IntroFlowModel.ClassifyHealth(401, false, "{\"detail\":\"access token required\"}"));
            Assert.AreEqual(ServerHealthStatus.AccessDenied, IntroFlowModel.ClassifyHealth(429, false, "{\"detail\":\"too many failed attempts\"}"));
            Assert.AreEqual(ServerHealthStatus.Failed, IntroFlowModel.ClassifyHealth(401, true, null), "전송 오류면 응답이 없던 것");
            Assert.AreEqual(ServerHealthStatus.Failed, IntroFlowModel.ClassifyHealth(403, false, null), "다른 거부는 기존대로 실패");
```
바꾼 뒤:
```csharp
            // K3 검토: 본문 판정은 503에만 — 다른 오류 응답의 본문에 같은 글자가 있어도 준비 중으로 보지 않는다(그 주소의 다른 응답이다).
            Assert.AreEqual(ServerHealthStatus.OtherResponse, IntroFlowModel.ClassifyHealth(500, false, "{\"status\":\"warming_up\"}"));
            Assert.AreEqual(ServerHealthStatus.OtherResponse, IntroFlowModel.ClassifyHealth(502, false, "{\"status\":\"warming_up\"}"));
        }

        [Test] public void Health_200은_본문과_관계없이_Ready()
            => Assert.AreEqual(ServerHealthStatus.Ready, IntroFlowModel.ClassifyHealth(200, false, "{\"status\":\"warming_up\"}"));

        [Test] public void Health_503이어도_status키_warming_up이_아니면_다른_응답()
        {
            // 서버의 503은 {"status":"warming_up"} 하나뿐이다 — 프록시의 "Service Unavailable"·다른 키의 부분 문자열은 준비 중이 아니다.
            Assert.AreEqual(ServerHealthStatus.OtherResponse, IntroFlowModel.ClassifyHealth(503, false, null));
            Assert.AreEqual(ServerHealthStatus.OtherResponse, IntroFlowModel.ClassifyHealth(503, false, "Service Unavailable"));
            Assert.AreEqual(ServerHealthStatus.OtherResponse, IntroFlowModel.ClassifyHealth(503, false, "{\"detail\":\"warming_up\"}"));
            Assert.AreEqual(ServerHealthStatus.OtherResponse, IntroFlowModel.ClassifyHealth(503, false, "{\"status\":\"not_warming_up\"}"));
            Assert.AreEqual(ServerHealthStatus.OtherResponse, IntroFlowModel.ClassifyHealth(503, false, "{\"status\":\"warming_up_done\"}"));
        }

        // ── 접속 코드 거부(보안 S2 2단계) — 서버가 꺼진 것과 따로, 401(틀림)과 429(잠시 막힘)도 따로 알린다(스펙 2026-10-16 character-app-ui §8-2 A1·A2) ──

        [Test] public void Health_401은_AccessDenied_429는_RateLimited()
        {
            Assert.AreEqual(ServerHealthStatus.AccessDenied, IntroFlowModel.ClassifyHealth(401, false, "{\"detail\":\"access token required\"}"));
            Assert.AreEqual(ServerHealthStatus.RateLimited, IntroFlowModel.ClassifyHealth(429, false, "{\"detail\":\"too many failed attempts\"}"));
            Assert.AreEqual(ServerHealthStatus.Failed, IntroFlowModel.ClassifyHealth(401, true, null), "전송 오류면 응답이 없던 것");
            Assert.AreEqual(ServerHealthStatus.OtherResponse, IntroFlowModel.ClassifyHealth(403, false, null), "다른 거부는 그 주소의 다른 응답");
        }

        [Test] public void Health_IsAccessProblem은_401과_429만()
        {
            Assert.IsTrue(IntroFlowModel.IsAccessProblem(ServerHealthStatus.AccessDenied));
            Assert.IsTrue(IntroFlowModel.IsAccessProblem(ServerHealthStatus.RateLimited));
            Assert.IsFalse(IntroFlowModel.IsAccessProblem(ServerHealthStatus.OtherResponse));
            Assert.IsFalse(IntroFlowModel.IsAccessProblem(ServerHealthStatus.Failed));
        }

        // ── 전송 오류 세 갈래(스펙 §8-1 — UnityWebRequest.error 글) ──

        [TestCase("Cannot connect to destination host", ServerHealthStatus.Refused)]
        [TestCase("Connection refused", ServerHealthStatus.Refused)]
        [TestCase("Request timeout", ServerHealthStatus.TimedOut)]
        [TestCase("Operation timed out", ServerHealthStatus.TimedOut)]
        [TestCase("Cannot resolve destination host", ServerHealthStatus.NameNotResolved)]
        [TestCase("Unknown Error", ServerHealthStatus.Failed)]
        [TestCase("", ServerHealthStatus.Failed)]
        [TestCase(null, ServerHealthStatus.Failed)]
        public void Transport_오류글로_가른다(string error, ServerHealthStatus expected)
        {
            Assert.AreEqual(expected, IntroFlowModel.ClassifyTransport(error));
            Assert.AreEqual(expected, IntroFlowModel.ClassifyHealth(0, true, null, error), "전송 오류면 응답 코드와 상관없이 오류 글로");
        }

        [Test] public void Health_전송오류는_응답코드가_있어도_오류글로()
            => Assert.AreEqual(ServerHealthStatus.TimedOut, IntroFlowModel.ClassifyHealth(200, true, "", "Request timeout"));

        [Test] public void IsTransportFailure_응답을_못_받은_갈래만()
        {
            foreach (var s in new[] { ServerHealthStatus.Failed, ServerHealthStatus.Refused, ServerHealthStatus.TimedOut,
                                      ServerHealthStatus.NameNotResolved, ServerHealthStatus.BadAddress })
                Assert.IsTrue(IntroFlowModel.IsTransportFailure(s), s.ToString());
            foreach (var s in new[] { ServerHealthStatus.Ready, ServerHealthStatus.WarmingUp, ServerHealthStatus.AccessDenied,
                                      ServerHealthStatus.RateLimited, ServerHealthStatus.OtherResponse })
                Assert.IsFalse(IntroFlowModel.IsTransportFailure(s), s.ToString());
        }

        [Test] public void HealthProbe_기본값은_실패이고_글은_빈칸()
        {
            Assert.AreEqual(ServerHealthStatus.Failed, default(HealthProbe).Status);
            var p = new HealthProbe(ServerHealthStatus.Refused, null, 0, null);
            Assert.AreEqual("", p.Url);
            Assert.AreEqual("", p.Error);
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs` — `Health_연결실패는_Failed` 근처:

바꾸기 전:
```csharp
        [Test] public void Health_연결실패는_Failed()
        {
            Assert.AreEqual(ServerHealthStatus.Failed, IntroFlowModel.ClassifyHealth(0, true, null));
            Assert.AreEqual(ServerHealthStatus.Failed, IntroFlowModel.ClassifyHealth(404, false, "not found"));
```
바꾼 뒤:
```csharp
        [Test] public void Health_연결실패는_Failed_다른_응답은_OtherResponse()
        {
            Assert.AreEqual(ServerHealthStatus.Failed, IntroFlowModel.ClassifyHealth(0, true, null));
            Assert.AreEqual(ServerHealthStatus.OtherResponse, IntroFlowModel.ClassifyHealth(404, false, "not found"));
            Assert.AreEqual(ServerHealthStatus.Failed, IntroFlowModel.ClassifyHealth(0, false, null), "응답 코드 없이 끝남(드묾)은 실패");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ServerWarmupWaitTests.cs` — `SecondChange_OnlyWhenWholeSecondMoves` 근처:

바꾸기 전:
```csharp
        }

        [Test]
        public void SecondChange_OnlyWhenWholeSecondMoves()
```
바꾼 뒤:
```csharp
        }

        // ── 관리 패널이 '켜는 중'일 때(스펙 2026-10-16 character-app-ui §8-2 L3) — 포트를 열기 전의 연결 실패는 정상이다 ──

        [Test]
        public void PanelStarting_ConnectionFailures_KeepWaiting_UntilMax()
        {
            var w = new ServerWarmupWait();
            for (int i = 1; i <= 5; i++)
                Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.Refused, i * 5f, panelStarting: true), "연결 거절 " + i + "회째도 기다린다");
            Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.TimedOut, 40f, panelStarting: true));
            Assert.AreEqual(WarmupVerdict.NotReady, w.Observe(ServerHealthStatus.Refused, IntroFlowModel.HealthWarmupMaxSec, panelStarting: true), "180초를 넘기면 L5(가)");
        }

        [Test]
        public void PanelStarting_StillCountsAnswersFromOtherPrograms()
        {
            // 응답이 왔는데 준비 표지가 없다 — 패널이 켜는 중이어도 다른 프로그램의 응답은 일시 실패로 센다
            var w = new ServerWarmupWait();
            Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.OtherResponse, 5f, panelStarting: true));
            Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.OtherResponse, 10f, panelStarting: true));
            Assert.AreEqual(WarmupVerdict.Failed, w.Observe(ServerHealthStatus.OtherResponse, 15f, panelStarting: true));
        }

        [Test]
        public void PanelNotStarting_ConnectionFailuresCount()
        {
            var w = new ServerWarmupWait();
            Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.Refused, 5f, panelStarting: false));
            Assert.AreEqual(WarmupVerdict.KeepWaiting, w.Observe(ServerHealthStatus.Refused, 10f, panelStarting: false));
            Assert.AreEqual(WarmupVerdict.Failed, w.Observe(ServerHealthStatus.Refused, 15f, panelStarting: false));
        }

        [Test]
        public void PanelStarting_ThenReady_IsReady()
            => Assert.AreEqual(WarmupVerdict.Ready, new ServerWarmupWait().Observe(ServerHealthStatus.Ready, 30f, panelStarting: true));

        [Test]
        public void SecondChange_OnlyWhenWholeSecondMoves()
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Intro.Tests.IntroFlowModelTests|OpenMascotAI.Intro.Tests.ServerWarmupWaitTests", "-testResults", "$Proj\Logs\c3_t1_red.xml", "-logFile", "$Proj\Logs\c3_t1_red.log")
Show-CompileErrors "$Proj\Logs\c3_t1_red.log"
```

Expected: 컴파일 실패 — `CS0117`(`'ServerHealthStatus'에는 'Refused'에 대한 정의가 포함되어 있지 않습니다.`·`'TimedOut'`·`'NameNotResolved'`), 결과 XML 없음(첫 오류 묶음에서 멈춰 `RateLimited`·`HealthProbe`·`ClassifyTransport`·`Observe(…, panelStarting)` 줄은 나오지 않는다).

- [ ] **Step 3: 구현**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs` — `ServerHealthStatus` 근처:

바꾸기 전:
```csharp
    /// <summary>/health 한 번의 결과(D21) — 실패(연결 실패·그 밖의 응답) / 준비됨(200) / 준비 중(503 + {"status":"warming_up"}).
    /// 0값은 실패 — 초기화 안 된 값이 준비됨으로 읽히지 않게(K3 검토).
    /// AccessDenied = 서버가 접속 토큰 때문에 거부했다(401·429, 보안 S2 2단계) — 서버가 꺼진 것과 따로 알린다.</summary>
    public enum ServerHealthStatus { Failed, Ready, WarmingUp, AccessDenied }
```
바꾼 뒤:
```csharp
    /// <summary>
    /// /health 한 번의 결과(D21, 스펙 2026-10-16 character-app-ui §8-1) — 응답 코드와 전송 오류를 시작 화면·서버 연결 탭의 원인 판정(ServerCause)이 쓰는 갈래로
    /// 나눈다. 0값은 실패 — 초기화 안 된 값이 준비됨으로 읽히지 않게(K3 검토). 앞 넷의 자리는 그대로 두고 갈래를 뒤에 더했다(캐릭터 앱 C3).
    /// </summary>
    public enum ServerHealthStatus
    {
        /// <summary>그 밖의 전송 오류 — 아래 연결 거절·시간 초과·주소 못 찾음으로 나누지 못한 것(응답 없음).</summary>
        Failed,
        /// <summary>200 — 준비됨.</summary>
        Ready,
        /// <summary>503 + {"status":"warming_up"} — 서버가 모델을 올리는 중.</summary>
        WarmingUp,
        /// <summary>401 — 접속 코드가 없거나 틀렸다(보안 S2 2단계).</summary>
        AccessDenied,
        /// <summary>429 — 틀린 시도가 많아 서버가 이 주소를 잠시 막았다.</summary>
        RateLimited,
        /// <summary>그 밖의 응답 코드(404·500·준비 표지 없는 503 등) — 그 주소에서 다른 프로그램이 대답했다.</summary>
        OtherResponse,
        /// <summary>연결 거절 — 그 주소·포트에서 아무것도 듣고 있지 않다.</summary>
        Refused,
        /// <summary>시간 초과 — 그 주소에 닿지 못했다.</summary>
        TimedOut,
        /// <summary>주소(이름)를 찾지 못했다.</summary>
        NameNotResolved,
        /// <summary>주소 형식이 맞지 않아 요청을 만들지 못했다(주소에서 예외).</summary>
        BadAddress,
    }

    /// <summary>/health 한 번의 결과와 '▸ 자세히'에 보일 원문 — 시도한 주소·응답 코드·전송 오류 글(스펙 §8-2). 0값은 실패.</summary>
    public readonly struct HealthProbe
    {
        /// <summary>결과 갈래.</summary>
        public readonly ServerHealthStatus Status;
        /// <summary>시도한 주소(/health URL — 접속 코드는 머리글이라 들어 있지 않다). 없으면 "".</summary>
        public readonly string Url;
        /// <summary>응답 코드(응답이 없으면 0).</summary>
        public readonly long Code;
        /// <summary>전송 오류·응답 줄의 원문(UnityWebRequest.error 등). 없으면 "".</summary>
        public readonly string Error;

        /// <summary>필드를 그대로 채운다(null 글은 "").</summary>
        public HealthProbe(ServerHealthStatus status, string url, long code, string error)
        {
            Status = status;
            Url = url ?? "";
            Code = code;
            Error = error ?? "";
        }
    }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs` — `ClassifyHealth` 근처:

바꾸기 전:
```csharp
        /// /health 결과 분류. 전송 오류(연결 실패·시간 초과)면 Failed, 200이면 Ready, 503이고 본문에 "status":"warming_up"이 있으면 WarmingUp,
        /// 그 밖의 응답(그 본문이 없는 503·다른 오류 코드)은 Failed. 본문 판정은 503에만 적용한다 — 다른 응답 본문의 같은 글자나
        /// 프록시의 503을 준비 중으로 오인해 180초를 기다리지 않게(K3 검토).
        /// </summary>
        public static ServerHealthStatus ClassifyHealth(long responseCode, bool transportError, string body)
        {
            if (transportError) return ServerHealthStatus.Failed;
            if (responseCode == 200) return ServerHealthStatus.Ready;
            if (responseCode == 401 || responseCode == 429) return ServerHealthStatus.AccessDenied;   // 접속 토큰 거부(보안 S2 2단계)
            if (responseCode == 503 && body != null && WarmingUpBody.IsMatch(body)) return ServerHealthStatus.WarmingUp;
            return ServerHealthStatus.Failed;
        }
```
바꾼 뒤:
```csharp
        /// /health 결과 분류(스펙 §8-1). 전송 오류면 오류 글(error — UnityWebRequest.error)로 연결 거절·시간 초과·주소 못 찾음·그 밖(ClassifyTransport), 200이면 Ready,
        /// 401이면 AccessDenied, 429면 RateLimited, 503이고 본문에 "status":"warming_up"이 있으면 WarmingUp, 그 밖의 응답 코드(그 본문이 없는 503·404 등)는
        /// OtherResponse. 본문 판정은 503에만 적용한다 — 다른 응답 본문의 같은 글자나 프록시의 503을 준비 중으로 오인해 180초를 기다리지 않게(K3 검토).
        /// </summary>
        public static ServerHealthStatus ClassifyHealth(long responseCode, bool transportError, string body, string error = null)
        {
            if (transportError) return ClassifyTransport(error);
            if (responseCode == 200) return ServerHealthStatus.Ready;
            if (responseCode == 401) return ServerHealthStatus.AccessDenied;   // 접속 코드 거부(보안 S2 2단계)
            if (responseCode == 429) return ServerHealthStatus.RateLimited;    // 틀린 시도가 많아 잠시 막힘
            if (responseCode == 503 && body != null && WarmingUpBody.IsMatch(body)) return ServerHealthStatus.WarmingUp;
            return responseCode > 0 ? ServerHealthStatus.OtherResponse : ServerHealthStatus.Failed;
        }

        /// <summary>
        /// 전송 오류 글 → 갈래(스펙 §8-1): "Cannot resolve destination host" → 주소 못 찾음, "Request timeout" → 시간 초과, "Cannot connect to destination host" → 연결 거절,
        /// 그 밖·없음 → Failed. 대소문자는 보지 않는다. 실빌드(IL2CPP)에서 세 경우의 글이 이와 같은지 확인한다(스펙 §15 — 캐릭터 앱 C3 Task 8).
        /// </summary>
        public static ServerHealthStatus ClassifyTransport(string error)
        {
            var e = (error ?? "").ToLowerInvariant();
            if (e.Contains("resolve")) return ServerHealthStatus.NameNotResolved;
            if (e.Contains("timeout") || e.Contains("timed out")) return ServerHealthStatus.TimedOut;
            if (e.Contains("cannot connect") || e.Contains("refused")) return ServerHealthStatus.Refused;
            return ServerHealthStatus.Failed;
        }

        /// <summary>응답을 받지 못한 결과인가(연결 거절·시간 초과·주소 못 찾음·주소 형식·그 밖의 전송 오류) — 이 컴퓨터면 관리 패널을 찾아 원인을 가른다.</summary>
        public static bool IsTransportFailure(ServerHealthStatus status)
            => status == ServerHealthStatus.Failed || status == ServerHealthStatus.Refused || status == ServerHealthStatus.TimedOut
               || status == ServerHealthStatus.NameNotResolved || status == ServerHealthStatus.BadAddress;

        /// <summary>서버가 접속 코드 때문에 받아 주지 않은 결과인가(401·429) — 다시 물어도 실패만 쌓이니 기다리지 않는다.</summary>
        public static bool IsAccessProblem(ServerHealthStatus status)
            => status == ServerHealthStatus.AccessDenied || status == ServerHealthStatus.RateLimited;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerWarmupWait.cs` — `Observe` 근처:

바꾸기 전:
```csharp
        public WarmupVerdict Observe(ServerHealthStatus status, float elapsedSec)
        {
            if (status == ServerHealthStatus.Ready) return WarmupVerdict.Ready;
            if (status == ServerHealthStatus.WarmingUp) _failureStreak = 0;
```
바꾼 뒤:
```csharp
        public WarmupVerdict Observe(ServerHealthStatus status, float elapsedSec) => Observe(status, elapsedSec, panelStarting: false);

        /// <summary>
        /// panelStarting = 이 컴퓨터의 관리 패널이 지금 '켜는 중'이라고 했다(스펙 2026-10-16 character-app-ui §8-2 L3) — 서버가 포트를 열기 전의 연결 실패는
        /// 정상이라 실패로 세지 않고 준비 중처럼 기다린다(응답이 온 다른 실패 — 다른 프로그램의 응답 등 — 는 그대로 센다).
        /// </summary>
        public WarmupVerdict Observe(ServerHealthStatus status, float elapsedSec, bool panelStarting)
        {
            if (status == ServerHealthStatus.Ready) return WarmupVerdict.Ready;
            if (status == ServerHealthStatus.WarmingUp || (panelStarting && IntroFlowModel.IsTransportFailure(status))) _failureStreak = 0;
```

`IntroFlowController`는 옛 `AccessDenied` 한 갈래로 401·429를 함께 보던 두 줄만 `IsAccessProblem`으로 바꾼다(흐름은 Task 5):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «// 접속 토큰 거부(401·429) — 서버가 꺼진 것과 따로 알린다(»:

바꾸기 전:
```csharp
            // 접속 토큰 거부(401·429) — 서버가 꺼진 것과 따로 알린다(보안 S2 2단계). 다시 물어도 실패만 쌓이니 기다리지 않는다.
            if (status == ServerHealthStatus.AccessDenied) { onDone(StepOutcome.Fail(IntroFailure.AccessDenied)); yield break; }
            if (status != ServerHealthStatus.WarmingUp) { onDone(StepOutcome.Fail(IntroFailure.Server)); yield break; }
```
바꾼 뒤:
```csharp
            // 접속 토큰 거부(401·429) — 서버가 꺼진 것과 따로 알린다(보안 S2 2단계). 다시 물어도 실패만 쌓이니 기다리지 않는다.
            if (IntroFlowModel.IsAccessProblem(status)) { onDone(StepOutcome.Fail(IntroFailure.AccessDenied)); yield break; }
            if (status != ServerHealthStatus.WarmingUp) { onDone(StepOutcome.Fail(IntroFailure.Server)); yield break; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «if (status == ServerHealthStatus.AccessD»:

바꾸기 전:
```csharp
                if (status == ServerHealthStatus.AccessDenied) { onDone(StepOutcome.Fail(IntroFailure.AccessDenied)); yield break; }
```
바꾼 뒤:
```csharp
                if (IntroFlowModel.IsAccessProblem(status)) { onDone(StepOutcome.Fail(IntroFailure.AccessDenied)); yield break; }
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Intro.Tests.IntroFlowModelTests|OpenMascotAI.Intro.Tests.ServerWarmupWaitTests", "-testResults", "$Proj\Logs\c3_t1.xml", "-logFile", "$Proj\Logs\c3_t1.log")
Read-TestRun "$Proj\Logs\c3_t1.xml"
Show-CompileErrors "$Proj\Logs\c3_t1.log"
```

Expected: `total=79 passed=79 failed=0`(IntroFlowModel 67 + ServerWarmupWait 12), `error CS` 없음.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerWarmupWait.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ServerWarmupWaitTests.cs
git commit -m "feat(client): /health 한 번의 결과를 원인 판정이 쓰는 갈래로 넓힌다 — 401·429·그 밖의 응답, 전송 오류는 UnityWebRequest.error 글로 연결 거절·시간 초과·주소 못 찾음(ClassifyTransport), 주소 형식, '▸ 자세히'용 원문(HealthProbe), 관리 패널이 '켜는 중'이면 연결 실패를 세지 않는 대기 판정 — 스펙 2026-10-16 character-app-ui §8-1·§8-2 L3, 캐릭터 앱 C3

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 2: 관리 패널 계약과 상태 읽기 `Intro/Model/ControlPanelState`(순수) + 서버 원문 대조

스펙 §8-4(결정 5): 켜진 관리 패널을 찾는 규칙은 서버 런처(`OpenMascotAI_Server/openmascotai.py`의 `find_running_panel`·`verify_manager`·`focus_panel_window`)를 그대로 옮긴다 — 창 제목 둘(줄표 '—' 포함), 127.0.0.1의 3990~4009, 한 포트 5초, `GET /api/state`가 200이고 최상위에 `status`(객체)·`downloads`가 있으면 관리 패널. 원인 구분(L2~L5)은 그 `status`(감독자 스냅샷)를 `overall` 한 칸이 아니라 관리 패널 홈과 같은 규칙(`Ui/web/js/service_state.js`의 `launching`, `tabs/monitoring/status_card.js`의 머리 줄)으로 읽는다 — "오류 발생"은 [다시 시도] 직후 기동 단계에도 잠깐 남고 "running(process)"는 메인이 죽은 뒤에도 진단과 함께 남는다(스펙 §8-4의 정정). 모르는 상태 낱말은 '모름'(틀린 안내 대신 "관리 패널 홈에서 서버 상태를 확인해 주세요"). 엔진 비의존 어셈블리라 JSON은 최상위 칸만 읽는 작은 읽기를 둔다(다른 객체의 같은 이름 칸 — `downloads`의 `running`, `gpu`의 `llm`·`error_hint` — 는 보지 않는다). 상수가 서버와 어긋나지 않게 파이썬 테스트가 서버 원문(읽기만)과 대조한다.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ControlPanelState.cs` (+ `.meta`)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ControlPanelStateTests.cs` (+ `.meta`), `scripts/ui/test_client_panel_contract.py`

- [ ] **Step 1: 실패하는 테스트 작성**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ControlPanelStateTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Intro/ControlPanelStateTests.cs
// 관리 패널 찾기·상태 읽기(Intro/Model/ControlPanelState, 스펙 2026-10-16 character-app-ui §8-4) — 계약 상수(창 제목·포트·시간·경로),
// /api/state 읽기(관리 패널 계약 — status 객체 + downloads, 다른 객체의 같은 이름 칸은 보지 않는다, JSON이 깨지면 패널이 아니다),
// 감독자 스냅샷 → 멈춤·켜는 중·켜지 못함·준비됨·모름(관리 패널 홈 service_state.js·status_card.js와 같은 경계, 모르는 낱말은 모름).
// 서버 원문과의 대조는 scripts/ui/test_client_panel_contract.py.
// EN: Contract constants, /api/state parsing and the supervisor-snapshot classification for the control panel finder.
// ──────────────────────────────────────────────────────────────────────────────
using System.Linq;
using NUnit.Framework;

namespace OpenMascotAI.Intro.Tests
{
    public class ControlPanelStateTests
    {
        const string Failed = "오류 발생";   // 감독자 overall 원문

        /// <summary>판정용 스냅샷 — 이름을 붙인 인자로 필요한 칸만.</summary>
        static PanelStatus S(string overall, bool running = false, string inbound = "stopped", string llm = "stopped",
                             string tts = "stopped", string asr = "stopped", bool errorHint = false, bool diagnosis = false)
            => new PanelStatus(overall, inbound, llm, tts, asr, running, errorHint, diagnosis);

        /// <summary>JSON 글 안의 유니코드 이스케이프(역슬래시 + u + 16진 넷)를 만든다 — 소스에 그 글자를 바로 쓰지 않는다.</summary>
        static string U(string hex) => "\\" + "u" + hex;

        // ── 계약 상수(서버 openmascotai.py·origin_guard.py와 같다 — 파이썬 대조 테스트가 원문을 본다) ──
        [Test]
        public void Contract_MatchesTheServerLauncher()
        {
            Assert.That(ControlPanelState.WindowTitleKo, Is.EqualTo("OpenMascotAI — 관리 패널"));
            Assert.That(ControlPanelState.WindowTitleEn, Is.EqualTo("OpenMascotAI — Control Panel"));
            Assert.That(ControlPanelState.PortStart, Is.EqualTo(3990));
            Assert.That(ControlPanelState.PortCount, Is.EqualTo(20));
            Assert.That(ControlPanelState.ProbeTimeoutSec, Is.EqualTo(5));
            Assert.That(ControlPanelState.StateUrl(3990), Is.EqualTo("http://127.0.0.1:3990/api/state"));
            Assert.That(ControlPanelState.PanelUrl(4009), Is.EqualTo("http://127.0.0.1:4009"));
        }

        [Test]
        public void Ports_GoInOrder_FromTheStart()
        {
            Assert.That(ControlPanelState.Ports(ControlPanelState.PortStart, ControlPanelState.PortCount).ToArray(),
                Is.EqualTo(Enumerable.Range(3990, 20).ToArray()));
            Assert.That(ControlPanelState.Ports(47990, 3).ToArray(), Is.EqualTo(new[] { 47990, 47991, 47992 }));
            Assert.That(ControlPanelState.Ports(3990, 0), Is.Empty);
            Assert.That(ControlPanelState.Ports(3990, -2), Is.Empty);
        }

        [Test]
        public void WindowTitle_MatchesExactly()
        {
            Assert.That(ControlPanelState.IsPanelWindowTitle("OpenMascotAI — 관리 패널"), Is.True);
            Assert.That(ControlPanelState.IsPanelWindowTitle("OpenMascotAI — Control Panel"), Is.True);
            Assert.That(ControlPanelState.IsPanelWindowTitle("OpenMascotAI — 관리 패널 - Chrome"), Is.False, "브라우저 탭은 창 제목이 다르다 — 그때는 포트로 찾는다");
            Assert.That(ControlPanelState.IsPanelWindowTitle("OpenMascotAI - 관리 패널"), Is.False, "줄표(—)까지 같아야 한다");
            Assert.That(ControlPanelState.IsPanelWindowTitle(null), Is.False);
        }

        // ── /api/state 읽기 ──
        [Test]
        public void TryParse_ReadsOnlyTheTopLevelStatus()
        {
            // 서버 routes/system.py get_state의 모양 — downloads 줄의 running·gpu의 llm처럼 다른 객체의 같은 이름 칸이 앞뒤에 있어도 status 칸만 읽는다
            const string json = "{\"status\":{\"overall\":\"running(process)\",\"in\":\"running(ready)\",\"out\":\"running(idle)\",\"llm\":\"running\","
                              + "\"tts\":\"disabled\",\"asr\":\"stopped\",\"audio\":\"running(ready)\",\"error_hint\":false,\"running\":true,"
                              + "\"provider_mode\":\"local\",\"llm_backend\":{\"active\":\"vulkan\",\"label\":\"Vulkan\"},\"diagnosis\":null},"
                              + "\"downloads\":[{\"key\":\"llm\",\"status\":\"idle\",\"running\":false}],\"gpu\":{\"llm\":[0],\"error_hint\":true},\"version\":\"1.2.3\"}";
            Assert.That(ControlPanelState.TryParse(json, out var s), Is.True);
            Assert.That(s.Overall, Is.EqualTo("running(process)"));
            Assert.That(s.In, Is.EqualTo("running(ready)"));
            Assert.That(s.Llm, Is.EqualTo("running"));
            Assert.That(s.Tts, Is.EqualTo("disabled"));
            Assert.That(s.Asr, Is.EqualTo("stopped"));
            Assert.That(s.Running, Is.True);
            Assert.That(s.ErrorHint, Is.False, "gpu 객체의 error_hint는 보지 않는다");
            Assert.That(s.HasDiagnosis, Is.False);
            Assert.That(ControlPanelState.Classify(s), Is.EqualTo(PanelFinding.Ready));
        }

        [Test]
        public void TryParse_DiagnosisObjectAndEscapedWords()
        {
            // 서버는 한글을 그대로 보내지만(ensure_ascii=False) 이스케이프로 와도 읽는다 — "오류 발생"
            var failed = U("C624") + U("B958") + " " + U("BC1C") + U("C0DD");
            var json = "{ \"downloads\" : {} , \"status\" : { \"overall\" : \"" + failed + "\" , \"running\" : false , \"error_hint\" : true ,"
                     + " \"diagnosis\" : { \"code\" : \"llm_crash\", \"summary\": \"x \\\" y\" } } }";
            Assert.That(ControlPanelState.TryParse(json, out var s), Is.True);
            Assert.That(s.Overall, Is.EqualTo(Failed));
            Assert.That(s.ErrorHint, Is.True);
            Assert.That(s.HasDiagnosis, Is.True);
            Assert.That(s.In, Is.Null, "없는 칸은 null");
            Assert.That(ControlPanelState.Classify(s), Is.EqualTo(PanelFinding.Failed));
        }

        [TestCase((string)null)]
        [TestCase("")]
        [TestCase("not json")]
        [TestCase("[1,2]")]
        [TestCase("{\"status\":{\"overall\":\"stopped\"}}")]                       // downloads 없음 — 관리 패널 계약이 아니다
        [TestCase("{\"downloads\":[],\"status\":\"stopped\"}")]                     // status가 객체가 아니다
        [TestCase("{\"downloads\":[],\"status\":{\"overall\":\"stopped\"}")]        // 닫히지 않았다
        [TestCase("{\"downloads\":[],\"status\":{\"overall\":\"stopped}}")]         // 글이 닫히지 않았다
        [TestCase("{\"downloads\":[] \"status\":{}}")]                              // 쉼표 없음
        public void TryParse_RejectsWhatIsNotThePanelContract(string json)
            => Assert.That(ControlPanelState.TryParse(json, out _), Is.False, json ?? "(null)");

        [Test]
        public void TryParse_EmptyStatusObject_IsAPanelWithUnknownState()
        {
            Assert.That(ControlPanelState.TryParse("{\"status\":{},\"downloads\":[]}", out var s), Is.True);
            Assert.That(ControlPanelState.Classify(s), Is.EqualTo(PanelFinding.Unknown), "overall이 없으면 읽지 못한 것");
        }

        // ── 판정(관리 패널 홈과 같은 경계) ──
        [Test]
        public void Stopped_IncludingCleanStopAndLeftovers()
        {
            Assert.That(ControlPanelState.Classify(S("stopped")), Is.EqualTo(PanelFinding.Stopped));
            Assert.That(ControlPanelState.Classify(S("stopped", tts: "disabled", asr: "disabled")), Is.EqualTo(PanelFinding.Stopped), "깨끗이 멈춤(cleanStop)");
            Assert.That(ControlPanelState.Classify(S("stopped", llm: "running")), Is.EqualTo(PanelFinding.Stopped), "메인 없이 남은 보조 서버 — 홈은 꺼짐으로 둔다");
        }

        [Test]
        public void Launching_BeforeTheMainProcess_IsStarting()
        {
            Assert.That(ControlPanelState.Classify(S("running(process)")), Is.EqualTo(PanelFinding.Starting), "메인을 띄우기 직전");
            Assert.That(ControlPanelState.Classify(S(Failed)), Is.EqualTo(PanelFinding.Starting), "[다시 시도] 직후 — overall은 아직 오류 발생, 오류 표시·진단은 지워졌다");
            Assert.That(ControlPanelState.Classify(S("stopped", llm: "booting")), Is.EqualTo(PanelFinding.Starting), "부품 하나라도 booting");
            Assert.That(ControlPanelState.Launching(S("running(process)")), Is.True);
            Assert.That(ControlPanelState.Launching(S("running(process)", diagnosis: true)), Is.False, "진단이 있으면 기동이 아니다 — 메인이 죽은 뒤에도 overall이 남는다");
            Assert.That(ControlPanelState.Launching(S("running(process)", running: true)), Is.False);
        }

        [Test]
        public void RestartingAndBooting_AreStarting()
        {
            Assert.That(ControlPanelState.Classify(S("restarting")), Is.EqualTo(PanelFinding.Starting));
            Assert.That(ControlPanelState.Classify(S("restarting", running: true, inbound: "running(ready)")), Is.EqualTo(PanelFinding.Starting));
            Assert.That(ControlPanelState.Classify(S("running(booting)", running: true, inbound: "running(booting)")), Is.EqualTo(PanelFinding.Starting));
            Assert.That(ControlPanelState.Classify(S("running(process)", running: true, inbound: "running(booting)")), Is.EqualTo(PanelFinding.Starting), "메인은 살았고 받는 쪽 준비 전");
        }

        [Test]
        public void Failed_IsTheErrorHint_OrADiagnosisAfterTheMainWentDown()
        {
            Assert.That(ControlPanelState.Classify(S(Failed, errorHint: true)), Is.EqualTo(PanelFinding.Failed));
            Assert.That(ControlPanelState.Classify(S(Failed, running: true, errorHint: true)), Is.EqualTo(PanelFinding.Failed), "오류 정리 중(메인이 아직 살아 있다)");
            Assert.That(ControlPanelState.Classify(S("running(process)", diagnosis: true)), Is.EqualTo(PanelFinding.Failed), "메인이 죽은 뒤 — overall은 그대로, 진단만 먼저 온다");
            Assert.That(ControlPanelState.Classify(S("running(process)", running: true, inbound: "running(ready)", diagnosis: true)),
                Is.EqualTo(PanelFinding.Ready), "메인이 살아 있으면 진단만으로는 켜지 못함이 아니다(홈과 같다)");
        }

        [Test]
        public void Ready_IsTheMainAliveAndInboundReady()
            => Assert.That(ControlPanelState.Classify(S("running(process)", running: true, inbound: "running(ready)", llm: "running")), Is.EqualTo(PanelFinding.Ready));

        [Test]
        public void UnknownWords_ReadAsUnknown()
        {
            Assert.That(ControlPanelState.Classify(S("paused")), Is.EqualTo(PanelFinding.Unknown), "감독자가 새 낱말을 내면 '모름' — 틀린 안내 대신 홈에서 확인");
            Assert.That(ControlPanelState.Classify(S(null)), Is.EqualTo(PanelFinding.Unknown));
            Assert.That(ControlPanelState.Classify(S("running(process)", running: true, inbound: "error")), Is.EqualTo(PanelFinding.Unknown), "켜졌지만 받는 쪽이 문제");
            Assert.That(ControlPanelState.Classify(default(PanelStatus)), Is.EqualTo(PanelFinding.Unknown));
            Assert.That(default(PanelFinding), Is.EqualTo(PanelFinding.NotSearched), "0값은 찾지 않음");
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ControlPanelStateTests.cs.meta`

```text
fileFormatVersion: 2
guid: fc201817da664d21924dd9f797ae05bb
```

새 파일 `scripts/ui/test_client_panel_contract.py`

```python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/test_client_panel_contract.py
# 캐릭터 앱이 관리 패널을 찾고 읽는 계약(스펙 docs/superpowers/specs/2026-10-16-character-app-ui-design.md §8-4·§13)이 서버 원문과 같은지 — 캐릭터 앱
# Intro/Model/ControlPanelState.cs의 창 제목·주소·포트 대역·확인 시간·상태 경로·아는 overall 낱말을 서버 openmascotai.py(WINDOW_TITLE·WINDOW_TITLE_EN·
# MANAGER_HOST·MANAGER_PORT_START·MANAGER_PORT_COUNT·PANEL_PROBE_TIMEOUT·verify_manager)·Core/runtime/origin_guard.py(PANEL_PORTS)·감독자
# Core/manager/supervisor*.py(overall 값)와 대조한다. 서버 쪽을 바꾸면 이 테스트가 캐릭터 앱도 보게 한다(서버 파일은 읽기만 한다).
# 실행: (저장소 루트, conda ProjectLucia 환경의 파이썬) python -m pytest scripts/ui -q -p no:cacheprovider
# EN: Cross-checks the character app's control-panel finder contract against the server sources (read-only).
# ──────────────────────────────────────────────────────────────────────────────
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CLIENT = ROOT / "OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ControlPanelState.cs"
LAUNCHER = ROOT / "OpenMascotAI_Server/openmascotai.py"
ORIGIN_GUARD = ROOT / "OpenMascotAI_Server/Core/runtime/origin_guard.py"
SUPERVISOR_DIR = ROOT / "OpenMascotAI_Server/Core/manager"


def _cs_const(src: str, name: str) -> str:
    m = re.search(r"\bconst\s+(?:string|int)\s+" + name + r"\s*=\s*(\"[^\"]*\"|\d+)\s*;", src)
    assert m, name + " 상수를 ControlPanelState.cs에서 찾지 못했다"
    return m.group(1).strip('"')


def _py_const(src: str, name: str) -> str:
    m = re.search(r"(?m)^" + name + r"\s*=\s*(\"[^\"]*\"|[\d.]+)", src)
    assert m, name + " 상수를 openmascotai.py에서 찾지 못했다"
    return m.group(1).strip('"')


def test_window_titles_address_ports_and_timeout_match_the_launcher():
    cs = CLIENT.read_text(encoding="utf-8")
    py = LAUNCHER.read_text(encoding="utf-8")
    assert _cs_const(cs, "WindowTitleKo") == _py_const(py, "WINDOW_TITLE")
    assert _cs_const(cs, "WindowTitleEn") == _py_const(py, "WINDOW_TITLE_EN")
    assert _cs_const(cs, "Host") == _py_const(py, "MANAGER_HOST")
    assert int(_cs_const(cs, "PortStart")) == int(_py_const(py, "MANAGER_PORT_START"))
    assert int(_cs_const(cs, "PortCount")) == int(_py_const(py, "MANAGER_PORT_COUNT"))
    assert float(_cs_const(cs, "ProbeTimeoutSec")) == float(_py_const(py, "PANEL_PROBE_TIMEOUT"))
    # 관리 패널 계약(verify_manager) — /api/state 200 + 최상위 status·downloads
    assert _cs_const(cs, "StatePath") == "/api/state" and 'f"{url}/api/state"' in py
    assert re.search(r'\{"status",\s*"downloads"\}\s*<=\s*set\(r\.json\(\)\)', py), \
        "verify_manager의 계약 칸이 바뀌었다 — ControlPanelState.TryParse도 본다"


def test_port_range_matches_the_origin_guard():
    cs = CLIENT.read_text(encoding="utf-8")
    start, count = int(_cs_const(cs, "PortStart")), int(_cs_const(cs, "PortCount"))
    m = re.search(r"(?m)^PANEL_PORTS\s*=\s*range\((\d+),\s*(\d+)\)", ORIGIN_GUARD.read_text(encoding="utf-8"))
    assert m, "origin_guard.PANEL_PORTS 정의를 찾지 못했다"
    assert (int(m.group(1)), int(m.group(2))) == (start, start + count)


def test_known_overall_words_cover_every_supervisor_overall():
    cs = CLIENT.read_text(encoding="utf-8")
    block = re.search(r"KnownOverall\s*=\s*\{([^}]*)\}", cs)
    assert block, "KnownOverall 표를 찾지 못했다"
    words = set(re.findall(r'"([^"]+)"', block.group(1)))
    if "FailedOverall" in block.group(1):
        words.add(_cs_const(cs, "FailedOverall"))
    emitted = set()
    for path in SUPERVISOR_DIR.glob("supervisor*.py"):
        emitted |= set(re.findall(r'_set_overall(?:_quiet)?\((?:ui_str\()?"([^"]+)"', path.read_text(encoding="utf-8")))
    assert emitted, "감독자 소스에서 overall 값을 찾지 못했다"
    assert emitted <= words, ("캐릭터 앱이 모르는 overall 낱말 — ControlPanelState.KnownOverall·Classify를 본다: "
                              + ", ".join(sorted(emitted - words)))
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Intro.Tests.ControlPanelStateTests", "-testResults", "$Proj\Logs\c3_t2_red.xml", "-logFile", "$Proj\Logs\c3_t2_red.log")
Show-CompileErrors "$Proj\Logs\c3_t2_red.log"
& $PY -m pytest scripts/ui/test_client_panel_contract.py -q -p no:cacheprovider
```

Expected: 컴파일 실패 — `CS0246`(`'PanelStatus' 형식 또는 네임스페이스 이름을 찾을 수 없습니다.`), 결과 XML 없음(형식 이름 오류에서 멈춰 `ControlPanelState`·`PanelFinding` 줄은 나오지 않는다); 파이썬 `3 failed`(`FileNotFoundError` — `ControlPanelState.cs`가 아직 없다).

- [ ] **Step 3: 구현**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ControlPanelState.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/ControlPanelState.cs
// 관리 패널 찾기·상태 읽기의 순수 규칙(스펙 2026-10-16 character-app-ui §8-4, 결정 5) — 서버 런처(OpenMascotAI_Server/openmascotai.py의
// find_running_panel·verify_manager·focus_panel_window)와 같은 계약: 창 제목 둘("OpenMascotAI — 관리 패널"·"OpenMascotAI — Control Panel"), 127.0.0.1의
// 포트 3990~4009, 한 포트 확인 5초, GET /api/state가 200이고 최상위에 status(객체)·downloads가 있으면 관리 패널. 그 status(감독자 스냅샷)를 관리 패널 홈과
// 같은 규칙(Ui/web/js/service_state.js launching·tabs/monitoring/status_card.js headline)으로 멈춤·켜는 중·켜지 못함·준비됨·모름으로 읽는다 —
// overall 한 칸만 보면 [다시 시도] 직후의 "오류 발생"·메인이 죽은 뒤의 "running(process)"를 잘못 읽는다(스펙의 정정). 모르는 상태 낱말은 '모름'.
// 엔진을 쓰지 않는 작은 JSON 읽기(최상위 칸만 — 중첩은 건너뛴다)를 둔다. 찾기·열기(창 목록·포트·브라우저)는 Server/ControlPanelFinder, 원인 판정은 ServerCause.
// 서버 쪽 값(창 제목·포트·시간·상태 낱말)이 바뀌면 scripts/ui/test_client_panel_contract.py가 잡는다.
// EN: Pure rules for finding and reading the control panel — same contract as the server launcher (window titles, ports
//     3990-4009, 5 s probe, /api/state with status + downloads) and the panel home's state rules; unknown words read as Unknown.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace OpenMascotAI.Intro
{
    /// <summary>관리 패널 찾기·상태 읽기의 결과(스펙 §8-4) — 원인 판정(ServerCause)의 입력. 0값은 찾지 않음.</summary>
    public enum PanelFinding
    {
        /// <summary>찾지 않았다(다른 PC, 또는 상태등처럼 늘 찾지 않는 곳).</summary>
        NotSearched,
        /// <summary>창도 포트도 없다 — 관리 패널이 꺼져 있다.</summary>
        NotFound,
        /// <summary>관리 패널은 있는데 서버 상태를 읽지 못했다(모르는 상태 낱말 포함).</summary>
        Unknown,
        /// <summary>서버가 멈춰 있다(깨끗이 멈춤·꺼짐).</summary>
        Stopped,
        /// <summary>서버를 켜는 중이다(기동 단계·다시 시작·메인 준비 전).</summary>
        Starting,
        /// <summary>서버를 켜지 못했다(오류 표시, 또는 메인이 내려간 뒤의 진단).</summary>
        Failed,
        /// <summary>서버가 준비됐다(메인이 살아 있고 받는 쪽 램프가 준비됨).</summary>
        Ready,
    }

    /// <summary>/api/state의 status(감독자 스냅샷)에서 판정에 쓰는 칸만 — 없는 글 칸은 null, 없는 참·거짓 칸은 false.</summary>
    public readonly struct PanelStatus
    {
        /// <summary>overall — stopped·running(process)·running(booting)·restarting·"오류 발생".</summary>
        public readonly string Overall;
        /// <summary>in(받는 쪽 — 메인 서버 /health) — running(ready)·running(booting)·stopped.</summary>
        public readonly string In;
        /// <summary>부품 램프 llm·tts·asr — stopped·disabled·booting·running·error.</summary>
        public readonly string Llm, Tts, Asr;
        /// <summary>running — 메인 프로세스가 살아 있다.</summary>
        public readonly bool Running;
        /// <summary>error_hint — 켜지 못함·멈춤 표시.</summary>
        public readonly bool ErrorHint;
        /// <summary>diagnosis가 null이 아니다(홈 '문제' 카드).</summary>
        public readonly bool HasDiagnosis;

        /// <summary>필드를 그대로 채운다.</summary>
        public PanelStatus(string overall, string inbound, string llm, string tts, string asr, bool running, bool errorHint, bool hasDiagnosis)
        {
            Overall = overall;
            In = inbound;
            Llm = llm;
            Tts = tts;
            Asr = asr;
            Running = running;
            ErrorHint = errorHint;
            HasDiagnosis = hasDiagnosis;
        }
    }

    /// <summary>관리 패널 계약 상수와 /api/state 읽기·판정(순수, EditMode ControlPanelStateTests).</summary>
    public static class ControlPanelState
    {
        /// <summary>관리 패널 네이티브 창 제목(한국어) — 서버 openmascotai.py WINDOW_TITLE과 같은 글자(줄표 '—' 포함).</summary>
        public const string WindowTitleKo = "OpenMascotAI — 관리 패널";   // loc-ignore — 다른 프로그램의 창 제목(찾기용 비교)
        /// <summary>관리 패널 네이티브 창 제목(영어) — 서버 WINDOW_TITLE_EN.</summary>
        public const string WindowTitleEn = "OpenMascotAI — Control Panel";
        /// <summary>관리 패널이 듣는 주소(서버 MANAGER_HOST).</summary>
        public const string Host = "127.0.0.1";
        /// <summary>관리 패널 포트 대역 시작(서버 MANAGER_PORT_START·origin_guard.PANEL_PORTS).</summary>
        public const int PortStart = 3990;
        /// <summary>관리 패널 포트 수(서버 MANAGER_PORT_COUNT — 3990~4009).</summary>
        public const int PortCount = 20;
        /// <summary>쓰는 포트 하나를 확인하는 시간 제한(초, 서버 PANEL_PROBE_TIMEOUT) — 추론 중인 패널의 /api/state는 GPU 열거로 늦을 수 있다.</summary>
        public const int ProbeTimeoutSec = 5;
        /// <summary>관리 패널 상태 경로(서버 verify_manager — 읽기만).</summary>
        public const string StatePath = "/api/state";

        /// <summary>감독자 overall의 '오류 발생'(서버 ui_str 원문 그대로 온다).</summary>
        const string FailedOverall = "오류 발생";   // loc-ignore — 서버 상태값(overall) 비교
        /// <summary>판정이 아는 overall 낱말(감독자 Core/manager/supervisor*.py — service_state.js 머리 주석과 같다). 그 밖은 '모름'.</summary>
        static readonly string[] KnownOverall = { "stopped", "running(process)", "running(booting)", "restarting", FailedOverall };

        /// <summary>그 포트의 상태 주소("http://127.0.0.1:3990/api/state").</summary>
        public static string StateUrl(int port) => PanelUrl(port) + StatePath;

        /// <summary>그 포트의 관리 패널 주소(브라우저로 연다 — "http://127.0.0.1:3990").</summary>
        public static string PanelUrl(int port) => "http://" + Host + ":" + port.ToString(CultureInfo.InvariantCulture);

        /// <summary>찾을 포트 차례 — start부터 count개(서버 find_running_panel과 같은 순서, 첫 패널에서 멈춘다). count가 0 이하면 없음.</summary>
        public static IEnumerable<int> Ports(int start, int count)
        {
            for (int i = 0; i < count; i++) yield return start + i;
        }

        /// <summary>창 제목이 관리 패널인가(서버 focus_window의 FindWindowW와 같이 글자 그대로 — 브라우저 탭 제목 "… - Chrome"은 아니다).</summary>
        public static bool IsPanelWindowTitle(string title) => title == WindowTitleKo || title == WindowTitleEn;

        /// <summary>
        /// /api/state 본문 → 판정 칸. 관리 패널 계약(서버 verify_manager — 최상위에 status 객체와 downloads 칸)에 맞지 않거나 JSON이 깨졌으면 false(관리 패널이 아니다).
        /// status의 칸은 최상위 칸만 읽는다(downloads 줄의 running·gpu의 llm 같은 다른 객체의 같은 이름은 보지 않는다).
        /// </summary>
        public static bool TryParse(string json, out PanelStatus status)
        {
            status = default;
            if (!TryMembers(json, out var top)) return false;
            if (!top.TryGetValue("status", out var statusJson) || !top.ContainsKey("downloads")) return false;
            if (!TryMembers(statusJson, out var s)) return false;   // status가 객체가 아니다
            status = new PanelStatus(StringOf(s, "overall"), StringOf(s, "in"), StringOf(s, "llm"), StringOf(s, "tts"), StringOf(s, "asr"),
                BoolOf(s, "running"), BoolOf(s, "error_hint"), s.TryGetValue("diagnosis", out var d) && d != "null");
            return true;
        }

        /// <summary>
        /// 감독자 스냅샷 → 서버 상태(관리 패널 홈과 같은 규칙, 스펙 §8-4): 모르는 overall 낱말 → 모름, 오류 표시이거나 메인이 내려간 뒤의 진단 → 켜지 못함,
        /// 다시 시작하는 중·메인 준비 전(running(booting)) → 켜는 중, 메인이 없으면 기동 단계(Launching)는 켜는 중·아니면 멈춤, 메인이 있는데 받는 쪽이 문제 → 모름,
        /// 받는 쪽이 준비됨 → 준비됨, 그 밖 → 켜는 중.
        /// </summary>
        public static PanelFinding Classify(PanelStatus s)
        {
            if (Array.IndexOf(KnownOverall, s.Overall) < 0) return PanelFinding.Unknown;
            if (s.ErrorHint || (s.HasDiagnosis && !s.Running)) return PanelFinding.Failed;
            if (s.Overall == "restarting" || s.Overall == "running(booting)") return PanelFinding.Starting;
            if (!s.Running) return Launching(s) ? PanelFinding.Starting : PanelFinding.Stopped;
            if (IsProblem(s.In)) return PanelFinding.Unknown;
            return s.In == "running(ready)" ? PanelFinding.Ready : PanelFinding.Starting;
        }

        /// <summary>
        /// 메인 프로세스가 뜨기 전의 기동 단계인가(service_state.js launching과 같다) — 오류 표시·진단 없이 [다시 시도]가 막 시작했거나(overall은 아직 "오류 발생"),
        /// 메인 직전("running(process)")이거나, 부품 하나라도 booting이다. 이때 running(메인 생존)은 아직 거짓이다.
        /// </summary>
        public static bool Launching(PanelStatus s)
            => !s.Running && !s.ErrorHint && !s.HasDiagnosis
               && (s.Overall == FailedOverall || s.Overall == "running(process)" || s.Llm == "booting" || s.Tts == "booting" || s.Asr == "booting");

        /// <summary>램프 값이 '문제 있음'인가(service_state.js plainState의 problem — error·"오류 발생").</summary>
        static bool IsProblem(string lamp) => lamp == "error" || lamp == FailedOverall;

        // ── 작은 JSON 읽기(최상위 칸만) ──
        /// <summary>json이 객체면 최상위 칸(이름 → 값 원문, 앞뒤 공백 없이)을 돌려준다. 깨졌으면 false. 값 안의 문자열·중첩은 건너뛴다.</summary>
        static bool TryMembers(string json, out Dictionary<string, string> members)
        {
            members = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(json)) return false;
            int i = SkipSpace(json, 0);
            if (i >= json.Length || json[i] != '{') return false;
            i = SkipSpace(json, i + 1);
            if (i < json.Length && json[i] == '}') return SkipSpace(json, i + 1) == json.Length;
            while (true)
            {
                if (!ReadString(json, ref i, out var name)) return false;
                i = SkipSpace(json, i);
                if (i >= json.Length || json[i] != ':') return false;
                i = SkipSpace(json, i + 1);
                int start = i;
                if (!SkipValue(json, ref i)) return false;
                members[name] = json.Substring(start, i - start);
                i = SkipSpace(json, i);
                if (i >= json.Length) return false;
                if (json[i] == ',') { i = SkipSpace(json, i + 1); continue; }
                if (json[i] == '}') return SkipSpace(json, i + 1) == json.Length;
                return false;
            }
        }

        /// <summary>칸 값이 JSON 글이면 푼 글, 아니면(null·숫자·없음) null.</summary>
        static string StringOf(Dictionary<string, string> members, string key)
        {
            if (!members.TryGetValue(key, out var raw) || raw.Length == 0 || raw[0] != '"') return null;
            int i = 0;
            return ReadString(raw, ref i, out var value) ? value : null;
        }

        /// <summary>칸 값이 true일 때만 true(없음·다른 값은 false).</summary>
        static bool BoolOf(Dictionary<string, string> members, string key)
            => members.TryGetValue(key, out var raw) && raw == "true";

        /// <summary>공백(스페이스·탭·줄바꿈)을 건너뛴 자리.</summary>
        static int SkipSpace(string s, int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
            return i;
        }

        /// <summary>
        /// s[i]의 JSON 글을 읽어 value에 풀고 i를 닫는 따옴표 뒤로 옮긴다(역슬래시 이스케이프 — 따옴표·역슬래시·빗금·b·f·n·r·t·u+16진 넷). 글이 아니거나 닫히지 않았으면 false.
        /// </summary>
        static bool ReadString(string s, ref int i, out string value)
        {
            value = null;
            if (i >= s.Length || s[i] != '"') return false;
            var sb = new StringBuilder();
            for (int k = i + 1; k < s.Length; k++)
            {
                char c = s[k];
                if (c == '"') { value = sb.ToString(); i = k + 1; return true; }
                if (c != '\\') { sb.Append(c); continue; }
                if (++k >= s.Length) return false;
                switch (s[k])
                {
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (k + 4 >= s.Length || !int.TryParse(s.Substring(k + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code)) return false;
                        sb.Append((char)code);
                        k += 4;
                        break;
                    default: sb.Append(s[k]); break;   // 따옴표·역슬래시·빗금
                }
            }
            return false;
        }

        /// <summary>s[i]에서 시작하는 JSON 값 하나(글·객체·배열·그 밖의 낱말)를 건너뛰고 i를 그 뒤로 옮긴다. 깨졌으면 false.</summary>
        static bool SkipValue(string s, ref int i)
        {
            if (i >= s.Length) return false;
            char first = s[i];
            if (first == '"') return ReadString(s, ref i, out _);
            if (first == '{' || first == '[')
            {
                int depth = 0;
                while (i < s.Length)
                {
                    char c = s[i];
                    if (c == '"') { if (!ReadString(s, ref i, out _)) return false; continue; }
                    if (c == '{' || c == '[') depth++;
                    else if (c == '}' || c == ']')
                    {
                        depth--;
                        if (depth == 0) { i++; return true; }
                    }
                    i++;
                }
                return false;
            }
            int start = i;
            while (i < s.Length && s[i] != ',' && s[i] != '}' && s[i] != ']' && s[i] != ' ' && s[i] != '\t' && s[i] != '\r' && s[i] != '\n') i++;
            return i > start;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ControlPanelState.cs.meta`

```text
fileFormatVersion: 2
guid: 038f8e423b194755b92744182ed6ac55
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Intro.Tests.ControlPanelStateTests", "-testResults", "$Proj\Logs\c3_t2.xml", "-logFile", "$Proj\Logs\c3_t2.log")
Read-TestRun "$Proj\Logs\c3_t2.xml"
& $PY -m pytest scripts/ui/test_client_panel_contract.py -q -p no:cacheprovider
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `total=21 passed=21 failed=0`; `3 passed`; `P+8 passed, S skipped`(C2 끝이면 158); `OK`(새 파일의 한국어는 비교용 상수·주석뿐 — `// loc-ignore`); `위반 267건 · 기준치 267건 · 예외 0건 · 새 위반 0 · 고쳐짐 0`. 파이썬 대조가 실패하면(서버 쪽 값이 바뀌었다) 메시지가 가리키는 서버 원문을 보고 C# 상수·판정을 맞춘다 — 서버 파일은 고치지 않는다.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ControlPanelState.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ControlPanelState.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ControlPanelStateTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ControlPanelStateTests.cs.meta scripts/ui/test_client_panel_contract.py
git commit -m "feat(client): 관리 패널 계약과 상태 읽기(Intro/Model/ControlPanelState) — 서버 런처와 같은 창 제목·127.0.0.1:3990~4009·5초·/api/state(status·downloads), 감독자 스냅샷을 관리 패널 홈과 같은 규칙으로 멈춤·켜는 중·켜지 못함·준비됨·모름, 서버 원문과 대조하는 파이썬 테스트 — 스펙 2026-10-16 character-app-ui §8-4, 캐릭터 앱 C3

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 3: 원인 판정과 문구 `Intro/Model/ServerCause`·관리 패널 화면 이름 `PanelScreens`, 시작 화면 단계 문구 해요체, 정적 게이트 ④

스펙 §8-1·§8-2(결정 4 — 11칸): 원인은 서버 주소가 이 컴퓨터인가 × `/health` 결과 × 이 컴퓨터이고 응답이 없을 때만 관리 패널 찾기 결과로 정한다 — 200 → 없음, 503 준비 중 → 켜는 중, 401 → 접속 코드가 맞지 않음, 429 → 잠시 막힘, 그 밖의 응답 → 다른 프로그램, 주소 형식·이름 → 주소, 응답이 없으면 이 컴퓨터는 관리 패널로(없음 → 꺼짐, 멈춤 → 시작 안 됨, 켜는 중 → 켜는 중, 켜지 못함 → 켜지 못함, 준비됨 → 포트, 모름 → 홈에서 확인), 다른 PC는 거절·닿지 않음. 준비 대기 180초 넘김(L5 가)은 기다리는 흐름이 정한다(Task 5). 모든 문구(제목·본문·원인별 버튼·설명서 링크·맨 아래 안내·관리 패널이 꺼져 있다는 줄·서버 연결 탭의 관리 패널 줄·'▸ 자세히' 원문·서버 연결 탭 상태 줄 말)를 이 한 곳에 둔다 — 시작 화면(Task 5)과 서버 연결 탭·상태등(Task 7)이 같은 말을 쓴다. 관리 패널 화면 이름(홈·[시작]·기기 연결·다른 기기에서 접속 허용 …)은 `PanelScreens` 한 곳(번역 문맥 "관리 패널 화면")에 두고 정적 게이트 ④가 그 영어를 관리 패널 번역 표와 견준다(관리 패널 테스트가 캐릭터 앱 이름을 보는 것의 반대 방향 — 스펙 §10-1 다 ④·§13). 시작 화면의 단계 문구·받기·업데이트 실패 문구·버튼 이름도 해요체로(스펙 §5-2 — "설정을 불러오는 중이에요…", "말 시작·끝 감지 파일 …", [다시 시도]·[서버 없이 시작]·[음성 인식 없이 시작]·[업데이트 없이 시작]). 옛 서버 실패 문구 셋은 그 실패 종류와 함께 Task 5가 지운다.

스펙에서 고친 것 하나: R3 본문 "서버 PC의 주소(예: …)를 넣어 주세요"는 사설 주소 예시 대신 "서버 PC 관리 패널의 '기기 연결'에 나오는 주소를 넣어 주세요"로(공개 문서·화면에 사설 주소를 쓰지 않고, 할 일을 가리킨다 — 계획에서 정한 것).

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/PanelScreens.cs`, `…/Intro/Model/ServerCause.cs` (+ `.meta` 둘)
- Modify: `…/Intro/Model/IntroFlowModel.cs`, `…/Intro/IntroFlowController.cs`, `scripts/ui/check_client_copy.py`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ServerCauseTests.cs` (+ `.meta`), `…/Intro/IntroFlowModelTests.cs`, `…/UiText/PureUiTextDumpTests.cs`, `scripts/ui/test_check_client_copy.py`

- [ ] **Step 1: 실패하는 테스트 작성**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ServerCauseTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Intro/ServerCauseTests.cs
// 서버에 붙지 못한 원인 판정과 문구(Intro/Model/ServerCause, 스펙 2026-10-16 character-app-ui §8-2 — 11칸)·관리 패널 화면 이름(PanelScreens) — /health 결과 ×
// 주소 종류(이 컴퓨터·다른 PC) × 관리 패널 찾기 결과 → 원인, 원인별 버튼·설명서 링크, 제목·본문(해요체, 주소·관리 패널 화면 이름), 상태 줄의 짧은 한 줄.
// EN: Cause decision matrix (health x local/remote x panel finding), per-cause button and manual link, and the shared copy.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace OpenMascotAI.Intro.Tests
{
    public class ServerCauseTests
    {
        // ── 판정 ──
        [TestCase(ServerHealthStatus.Ready, ServerCause.None)]
        [TestCase(ServerHealthStatus.WarmingUp, ServerCause.Starting)]
        [TestCase(ServerHealthStatus.AccessDenied, ServerCause.AccessRejected)]
        [TestCase(ServerHealthStatus.RateLimited, ServerCause.AccessThrottled)]
        [TestCase(ServerHealthStatus.OtherResponse, ServerCause.OtherProgram)]
        [TestCase(ServerHealthStatus.BadAddress, ServerCause.AddressInvalid)]
        [TestCase(ServerHealthStatus.NameNotResolved, ServerCause.AddressNotFound)]
        public void Answers_DecideTheCause_WhereverTheServerIs(ServerHealthStatus health, ServerCause expected)
        {
            Assert.That(ServerCauseModel.Decide(true, health, PanelFinding.Stopped), Is.EqualTo(expected), "이 컴퓨터");
            Assert.That(ServerCauseModel.Decide(false, health, PanelFinding.NotSearched), Is.EqualTo(expected), "다른 PC");
        }

        [TestCase(ServerHealthStatus.Refused, ServerCause.RemoteRefused)]
        [TestCase(ServerHealthStatus.TimedOut, ServerCause.RemoteUnreachable)]
        [TestCase(ServerHealthStatus.Failed, ServerCause.RemoteUnreachable)]
        public void RemoteServer_NoAnswer_IsRefusedOrUnreachable(ServerHealthStatus health, ServerCause expected)
        {
            Assert.That(ServerCauseModel.Decide(false, health, PanelFinding.NotSearched), Is.EqualTo(expected));
            Assert.That(ServerCauseModel.Decide(false, health, PanelFinding.Ready), Is.EqualTo(expected), "다른 PC면 이 컴퓨터의 관리 패널을 보지 않는다");
        }

        [TestCase(PanelFinding.NotFound, ServerCause.LocalOff)]
        [TestCase(PanelFinding.NotSearched, ServerCause.LocalOff)]
        [TestCase(PanelFinding.Stopped, ServerCause.LocalStopped)]
        [TestCase(PanelFinding.Unknown, ServerCause.LocalPanelUnknown)]
        [TestCase(PanelFinding.Starting, ServerCause.Starting)]
        [TestCase(PanelFinding.Failed, ServerCause.LocalFailed)]
        [TestCase(PanelFinding.Ready, ServerCause.LocalReadyUnreachable)]
        public void LocalServer_NoAnswer_FollowsThePanel(PanelFinding panel, ServerCause expected)
        {
            foreach (var health in new[] { ServerHealthStatus.Refused, ServerHealthStatus.TimedOut, ServerHealthStatus.Failed })
                Assert.That(ServerCauseModel.Decide(true, health, panel), Is.EqualTo(expected), health.ToString());
        }

        // ── 원인별 버튼·링크(스펙 §8-2 맨 오른쪽 칸) ──
        [TestCase(ServerCause.LocalOff, CauseAction.ChangeAddress, CauseAction.ChangeAddress)]
        [TestCase(ServerCause.LocalStopped, CauseAction.OpenPanel, CauseAction.None)]
        [TestCase(ServerCause.LocalPanelUnknown, CauseAction.OpenPanel, CauseAction.None)]
        [TestCase(ServerCause.Starting, CauseAction.OpenPanel, CauseAction.None)]
        [TestCase(ServerCause.LocalFailed, CauseAction.OpenPanel, CauseAction.None)]
        [TestCase(ServerCause.NotReadyTooLong, CauseAction.OpenPanel, CauseAction.None)]
        [TestCase(ServerCause.LocalReadyUnreachable, CauseAction.ChangeAddress, CauseAction.ChangeAddress)]
        [TestCase(ServerCause.RemoteRefused, CauseAction.ChangeAddress, CauseAction.ChangeAddress)]
        [TestCase(ServerCause.RemoteUnreachable, CauseAction.ChangeAddress, CauseAction.ChangeAddress)]
        [TestCase(ServerCause.AddressNotFound, CauseAction.ChangeAddress, CauseAction.ChangeAddress)]
        [TestCase(ServerCause.AddressInvalid, CauseAction.ChangeAddress, CauseAction.ChangeAddress)]
        [TestCase(ServerCause.AccessRejected, CauseAction.EnterAccessCode, CauseAction.EnterAccessCode)]
        [TestCase(ServerCause.AccessThrottled, CauseAction.EnterAccessCode, CauseAction.EnterAccessCode)]
        [TestCase(ServerCause.OtherProgram, CauseAction.ChangeAddress, CauseAction.ChangeAddress)]
        [TestCase(ServerCause.None, CauseAction.None, CauseAction.None)]
        public void Action_OpenPanelOnlyOnThisComputer(ServerCause cause, CauseAction local, CauseAction remote)
        {
            Assert.That(ServerCauseModel.ActionOf(cause, true), Is.EqualTo(local));
            Assert.That(ServerCauseModel.ActionOf(cause, false), Is.EqualTo(remote));
        }

        [Test]
        public void Links_InstallForOff_FirewallForUnreachable()
        {
            foreach (ServerCause c in Enum.GetValues(typeof(ServerCause)))
            {
                var want = c == ServerCause.LocalOff ? CauseLink.InstallServer : c == ServerCause.RemoteUnreachable ? CauseLink.Firewall : CauseLink.None;
                Assert.That(ServerCauseModel.LinkOf(c), Is.EqualTo(want), c.ToString());
            }
            Assert.That(ServerCauseModel.LinkPage(CauseLink.InstallServer), Is.EqualTo("getting-started/install-server"));
            Assert.That(ServerCauseModel.LinkPage(CauseLink.Firewall), Is.EqualTo("firewall"));
            Assert.That(ServerCauseModel.LinkPage(CauseLink.None), Is.Empty);
            Assert.That(ServerCauseModel.IsWaiting(ServerCause.Starting), Is.True);
            Assert.That(ServerCauseModel.IsWaiting(ServerCause.NotReadyTooLong), Is.False, "180초를 넘긴 뒤는 실패 화면");
        }

        // ── 문구 ──
        static readonly Regex Hamnida = new Regex("(니다|니까)([.?!…]|$)");

        [Test]
        public void EveryCause_HasATitleAndABody_InTheHaeyoStyle()
        {
            foreach (ServerCause c in Enum.GetValues(typeof(ServerCause)))
            {
                var title = ServerCauseModel.Title(c, "192.0.2.10", 5);
                var body = ServerCauseModel.Body(c);
                if (c == ServerCause.None)
                {
                    Assert.That(title + body, Is.Empty);
                    continue;
                }
                Assert.That(title, Is.Not.Empty, c.ToString());
                Assert.That(body, Is.Not.Empty, c.ToString());
                Assert.That(Hamnida.IsMatch(title) || Hamnida.IsMatch(body), Is.False, c + " — 해요체");
                Assert.That(body, Does.Not.Contain("토큰").And.Not.Contain("서버 탭"), c + " — 새 이름(접속 코드·'서버 연결' 탭)");
            }
        }

        [Test]
        public void Titles_NameTheAddress_ForRemoteAndAddressCauses()
        {
            Assert.That(ServerCauseModel.Title(ServerCause.RemoteRefused, " 192.0.2.10 "), Is.EqualTo("서버 PC(192.0.2.10)가 연결을 받지 않아요"));
            Assert.That(ServerCauseModel.Title(ServerCause.RemoteUnreachable, "192.0.2.10"), Is.EqualTo("서버 PC(192.0.2.10)에 닿지 못했어요"));
            Assert.That(ServerCauseModel.Title(ServerCause.AddressNotFound, "no-such-host.invalid"), Is.EqualTo("'no-such-host.invalid'라는 주소를 찾지 못했어요"));
            Assert.That(ServerCauseModel.Title(ServerCause.AddressInvalid, "bad host"), Is.EqualTo("서버 주소의 형식이 맞지 않아요"));
            Assert.That(ServerCauseModel.Title(ServerCause.LocalOff, ""), Is.EqualTo("서버가 꺼져 있어요"));
            Assert.That(ServerCauseModel.Title(ServerCause.NotReadyTooLong, ""), Is.EqualTo("서버가 3분 넘게 준비 중이에요"));
        }

        [Test]
        public void Starting_CountsSeconds_OnlyOnTheStartScreen()
        {
            Assert.That(ServerCauseModel.Title(ServerCause.Starting, "", 12), Is.EqualTo("서버를 켜는 중이에요… 12초"));
            Assert.That(ServerCauseModel.ShortLine(ServerCause.Starting, ""), Is.EqualTo("서버를 켜는 중이에요"), "상태 줄·상태등에는 초를 붙이지 않는다");
            Assert.That(IntroFlowModel.WarmingUpText(12), Is.EqualTo(ServerCauseModel.Title(ServerCause.Starting, "", 12)), "준비 대기 화면과 같은 말");
        }

        [Test]
        public void Bodies_PointAtThePanelScreensAndTheDefaultPort()
        {
            Assert.That(ServerCauseModel.Body(ServerCause.LocalOff), Does.Contain("홈에서 [시작]을 눌러 주세요"));
            Assert.That(ServerCauseModel.Body(ServerCause.LocalStopped), Is.EqualTo("관리 패널은 켜져 있어요. 관리 패널 홈에서 [시작]을 눌러 주세요."));
            Assert.That(ServerCauseModel.Body(ServerCause.LocalPanelUnknown), Is.EqualTo("관리 패널은 켜져 있어요. 관리 패널 홈에서 서버 상태를 확인해 주세요."));
            Assert.That(ServerCauseModel.Body(ServerCause.LocalFailed), Does.Contain("'문제' 카드"));
            Assert.That(ServerCauseModel.Body(ServerCause.LocalReadyUnreachable), Does.Contain("(기본 3545)"));
            Assert.That(ServerCauseModel.Body(ServerCause.RemoteRefused), Does.Contain("'기기 연결'에서 '다른 기기에서 접속 허용'을 켰는지").And.Contain("(기본 3545)"));
            Assert.That(ServerCauseModel.Body(ServerCause.RemoteUnreachable), Does.Contain("Windows 방화벽"));
            Assert.That(ServerCauseModel.Body(ServerCause.AccessRejected), Does.Contain("접속 코드").And.Contain("'기기 연결'"));
            Assert.That(ServerCauseModel.Body(ServerCause.AddressNotFound), Is.EqualTo(ServerCauseModel.Body(ServerCause.AddressInvalid)));
        }

        [Test]
        public void StatusLine_SaysDisconnectedWithTheCause()
        {
            Assert.That(ServerCauseModel.DisconnectedLine(ServerCause.None, ""), Is.EqualTo("연결 끊김"));
            Assert.That(ServerCauseModel.DisconnectedLine(ServerCause.LocalOff, ""), Is.EqualTo("연결 끊김 — 서버가 꺼져 있어요"));
            Assert.That(ServerCauseModel.DisconnectedLine(ServerCause.RemoteUnreachable, "192.0.2.10"), Is.EqualTo("연결 끊김 — 서버 PC(192.0.2.10)에 닿지 못했어요"));
            Assert.That(ServerCauseModel.ShortLine(ServerCause.None, ""), Is.Empty);
        }

        [Test]
        public void Labels_AndNotes()
        {
            Assert.That(ServerCauseModel.ActionLabel(CauseAction.ChangeAddress), Is.EqualTo("서버 주소 바꾸기"));
            Assert.That(ServerCauseModel.ActionLabel(CauseAction.OpenPanel), Is.EqualTo("관리 패널 열기"));
            Assert.That(ServerCauseModel.ActionLabel(CauseAction.EnterAccessCode), Is.EqualTo("접속 코드 넣기"));
            Assert.That(ServerCauseModel.ActionLabel(CauseAction.None), Is.Empty);
            Assert.That(ServerCauseModel.LinkLabel(CauseLink.InstallServer), Is.EqualTo("켜는 방법 보기 ↗"));
            Assert.That(ServerCauseModel.LinkLabel(CauseLink.Firewall), Is.EqualTo("방화벽 여는 방법 ↗"));
            Assert.That(ServerCauseModel.LinkLabel(CauseLink.None), Is.Empty);
            Assert.That(ServerCauseModel.Footnote, Is.EqualTo("서버 없이 시작해도 돼요. 서버가 켜지면 저절로 연결돼요."));
            Assert.That(ServerCauseModel.PanelNotRunning, Is.EqualTo("관리 패널이 꺼져 있어요. 서버를 켜는 방법은 설명서를 봐 주세요."));
            Assert.That(ServerCauseModel.RemotePanelHint(" 192.0.2.10 "), Is.EqualTo("서버 PC(192.0.2.10)의 관리 패널에서 바꿀 수 있어요."));
            Assert.That(ServerCauseModel.LocalPanelHint, Is.Not.Empty);
        }

        [Test]
        public void Detail_CarriesTheRawFacts_ForTheDetailsFold()
        {
            var probe = new HealthProbe(ServerHealthStatus.Refused, "http://localhost:47545/health", 0, "Cannot connect to destination host");
            var d = ServerCauseModel.Detail(probe, PanelFinding.NotFound, null);
            Assert.That(d, Does.Contain("http://localhost:47545/health").And.Contain("Refused").And.Contain("Cannot connect to destination host").And.Contain("찾지 못함"));
            var answered = ServerCauseModel.Detail(new HealthProbe(ServerHealthStatus.OtherResponse, "http://192.0.2.10:3545/health", 404, "HTTP/1.1 404 Not Found"),
                                                   PanelFinding.NotSearched, null);
            Assert.That(answered, Does.Contain("응답 코드 404"));
            Assert.That(answered, Does.Not.Contain("관리 패널"), "찾지 않았으면 패널 줄이 없다");
            var found = ServerCauseModel.Detail(probe, PanelFinding.Stopped, "http://127.0.0.1:3990");
            Assert.That(found, Does.Contain("http://127.0.0.1:3990").And.Contain("Stopped"));
        }

        [Test]
        public void StatusLines_ForTheServerConnectionTab()
        {
            // 스펙 §3-5 상태 줄 — 확인 중… / 연결됨 / 다시 시작하는 중… / 서버를 다시 시작하지 못했어요 ▸ 자세히(응답 코드)
            Assert.That(ServerCauseModel.CheckingLine, Is.EqualTo("확인 중…"));
            Assert.That(ServerCauseModel.ConnectedLine, Is.EqualTo("연결됨"));
            Assert.That(ServerCauseModel.RestartingLine, Is.EqualTo("다시 시작하는 중…"));
            Assert.That(ServerCauseModel.RestartFailedLine, Is.EqualTo("서버를 다시 시작하지 못했어요"));
            Assert.That(ServerCauseModel.RestartDetail(500, "HTTP/1.1 500 Internal Server Error"),
                Is.EqualTo("결과: 응답 코드 500\n원문: HTTP/1.1 500 Internal Server Error"));
            Assert.That(ServerCauseModel.RestartDetail(0, "Request timeout"), Is.EqualTo("원문: Request timeout"));
            Assert.That(ServerCauseModel.RestartDetail(0, null), Is.Empty);
        }

        [Test]
        public void PanelScreens_AreTheControlPanelNames()
        {
            Assert.That(PanelScreens.Home, Is.EqualTo("홈"));
            Assert.That(PanelScreens.Start, Is.EqualTo("시작"));
            Assert.That(PanelScreens.Devices, Is.EqualTo("기기 연결"));
            Assert.That(PanelScreens.AllowRemote, Is.EqualTo("다른 기기에서 접속 허용"));
            Assert.That(PanelScreens.Downloads, Is.EqualTo("다운로드"));
            Assert.That(PanelScreens.Updates, Is.EqualTo("업데이트"));
            Assert.That(PanelScreens.ChatModel + PanelScreens.PerformanceMemory + PanelScreens.VoiceListening + PanelScreens.Data + PanelScreens.SpeakerModel,
                Is.EqualTo("대화 모델성능·메모리목소리·듣기데이터내 목소리 인식 모델"));
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ServerCauseTests.cs.meta`

```text
fileFormatVersion: 2
guid: b47f7b098a9d45948d85ea7683337265
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs` — `StatusText_설정로드` 근처:

바꾸기 전:
```csharp
        // ── 상태 문구 (승인 목업 단일 출처) ──
        [Test] public void StatusText_설정로드()
            => Assert.AreEqual("사용자 설정을 불러오고 있습니다…", IntroFlowModel.StatusText(IntroStep.LoadSettings));

        [Test] public void StatusText_서버헬스()
            => Assert.AreEqual("서버 상태를 확인하고 있습니다…", IntroFlowModel.StatusText(IntroStep.ServerHealth));

        [Test] public void StatusText_VAD확보()
            => Assert.AreEqual("음성 인식에 필요한 파일을 확인하고 있습니다…", IntroFlowModel.StatusText(IntroStep.VadEnsure));

        [Test] public void StatusText_완료()
            => Assert.AreEqual("시작합니다…", IntroFlowModel.StatusText(IntroStep.Done));
```
바꾼 뒤:
```csharp
        // ── 상태 문구 (스펙 2026-10-16 character-app-ui §5-2 — 해요체) ──
        [Test] public void StatusText_설정로드()
            => Assert.AreEqual("설정을 불러오는 중이에요…", IntroFlowModel.StatusText(IntroStep.LoadSettings));

        [Test] public void StatusText_서버헬스()
            => Assert.AreEqual("서버를 찾는 중이에요…", IntroFlowModel.StatusText(IntroStep.ServerHealth));

        [Test] public void StatusText_VAD확보()
            => Assert.AreEqual("음성 인식에 필요한 파일을 확인하는 중이에요…", IntroFlowModel.StatusText(IntroStep.VadEnsure));

        [Test] public void StatusText_완료()
            => Assert.AreEqual("시작할게요…", IntroFlowModel.StatusText(IntroStep.Done));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs` — `FailureText_서버` 근처:

바꾸기 전:
```csharp
        // ── 실패 문구·버튼 (승인 목업 단일 출처) ──
        [Test] public void FailureText_서버()
            => Assert.AreEqual("서버에 연결할 수 없습니다. 서버가 켜져 있는지 확인해 주세요.",
                IntroFlowModel.FailureText(IntroFailure.Server));

        [Test] public void FailureText_다운로드()
            => Assert.AreEqual("VAD 모델을 내려받지 못했습니다. 네트워크 연결을 확인해 주세요.",
                IntroFlowModel.FailureText(IntroFailure.Download));

        [Test] public void ContinueLabel_서버는_그래도시작()
            => Assert.AreEqual("그래도 시작", IntroFlowModel.ContinueLabel(IntroFailure.Server));

        [Test] public void ContinueLabel_다운로드는_음성꺼짐_경고포함()
            => Assert.AreEqual("그래도 시작 (음성 인식 꺼짐)", IntroFlowModel.ContinueLabel(IntroFailure.Download));
```
바꾼 뒤:
```csharp
        // ── 실패 문구·버튼 (스펙 §5-2·§5-3) ──
        [Test] public void FailureText_서버()
            => Assert.AreEqual("서버에 연결할 수 없습니다. 서버가 켜져 있는지 확인해 주세요.",
                IntroFlowModel.FailureText(IntroFailure.Server));

        [Test] public void FailureText_다운로드()
            => Assert.AreEqual("말 시작·끝 감지 파일을 받지 못했어요. 인터넷 연결을 확인해 주세요.",
                IntroFlowModel.FailureText(IntroFailure.Download));

        [Test] public void ContinueLabel_서버는_서버없이시작()
            => Assert.AreEqual("서버 없이 시작", IntroFlowModel.ContinueLabel(IntroFailure.Server));

        [Test] public void ContinueLabel_다운로드는_음성인식없이시작()
            => Assert.AreEqual("음성 인식 없이 시작", IntroFlowModel.ContinueLabel(IntroFailure.Download));

        [Test] public void RetryLabel_다시시도()
            => Assert.AreEqual("다시 시도", IntroFlowModel.RetryLabel);

        [Test] public void VadDownload_글은_파일이름_대신_말감지파일()
        {
            Assert.AreEqual("말 감지 파일 받는 중", IntroFlowModel.VadDownloadLabel);
            Assert.AreEqual("음성 인식에 필요한 파일을 받는 중이에요…", IntroFlowModel.VadDownloadStatus);
        }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs` — `FailureFor_업데이트확인_실패는_Update` 근처:

바꾸기 전:
```csharp
            => Assert.AreEqual("업데이트를 확인하고 있습니다…", IntroFlowModel.StatusText(IntroStep.UpdateCheck));

        [Test] public void FailureFor_업데이트확인_실패는_Update()
            => Assert.AreEqual(IntroFailure.Update, IntroFlowModel.FailureFor(IntroStep.UpdateCheck));

        [Test] public void FailureText_업데이트()
            => Assert.AreEqual("업데이트에 실패했습니다. 네트워크 연결을 확인해 주세요.",
                IntroFlowModel.FailureText(IntroFailure.Update));

        [Test] public void ContinueLabel_업데이트는_업데이트없이()
            => Assert.AreEqual("그래도 시작 (업데이트 없이)", IntroFlowModel.ContinueLabel(IntroFailure.Update));
```
바꾼 뒤:
```csharp
            => Assert.AreEqual("새 버전을 확인하는 중이에요…", IntroFlowModel.StatusText(IntroStep.UpdateCheck));

        [Test] public void FailureFor_업데이트확인_실패는_Update()
            => Assert.AreEqual(IntroFailure.Update, IntroFlowModel.FailureFor(IntroStep.UpdateCheck));

        [Test] public void FailureText_업데이트()
            => Assert.AreEqual("업데이트하지 못했어요. 인터넷 연결을 확인해 주세요.",
                IntroFlowModel.FailureText(IntroFailure.Update));

        [Test] public void ContinueLabel_업데이트는_업데이트없이시작()
            => Assert.AreEqual("업데이트 없이 시작", IntroFlowModel.ContinueLabel(IntroFailure.Update));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs` — «Assert.AreEqual("그래도 시작", IntroFlowModel»:

바꾸기 전:
```csharp
            Assert.AreEqual("그래도 시작", IntroFlowModel.ContinueLabel(IntroFailure.AccessDenied));
```
바꾼 뒤:
```csharp
            Assert.AreEqual("서버 없이 시작", IntroFlowModel.ContinueLabel(IntroFailure.AccessDenied));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs` — `CountdownLabel_남은초를_붙인다` 근처:

바꾸기 전:
```csharp
            => Assert.AreEqual("서버가 준비 중입니다… 12초", IntroFlowModel.WarmingUpText(12));

        [Test] public void CountdownLabel_남은초를_붙인다()
            => Assert.AreEqual("그래도 시작 (27초)", IntroFlowModel.CountdownLabel("그래도 시작", 27));

        [Test] public void FailureText_서버_준비_시간초과()
            => Assert.AreEqual("서버가 아직 준비 중입니다. 서버 관리 창에서 모델을 불러오고 있는지 확인해 주세요.",
                IntroFlowModel.FailureText(IntroFailure.ServerNotReady));

        [Test] public void ContinueLabel_서버준비_시간초과도_그래도시작()
            => Assert.AreEqual("그래도 시작", IntroFlowModel.ContinueLabel(IntroFailure.ServerNotReady));

        [Test] public void WarmingUpSkipLabel_승인된_그래도시작_재사용()
            // K3 후속: 서버 준비 대기 화면에도 [그래도 시작]을 둔다 — 새 문장 없이 실패 화면의 승인 문구를 그대로 쓴다(G14).
            => Assert.AreEqual(IntroFlowModel.ContinueLabel(IntroFailure.ServerNotReady), IntroFlowModel.WarmingUpSkipLabel);

        // ── 실패 사유별 문구(A8 #17) — 기존 승인 문구는 네트워크 사유로 그대로, 새 사유만 문장을 더한다(G14) ──
```
바꾼 뒤:
```csharp
            => Assert.AreEqual("서버를 켜는 중이에요… 12초", IntroFlowModel.WarmingUpText(12));

        [Test] public void CountdownLabel_남은초를_붙인다()
            => Assert.AreEqual("서버 없이 시작 (27초)", IntroFlowModel.CountdownLabel(IntroFlowModel.ContinueLabel(IntroFailure.Server), 27));

        [Test] public void FailureText_서버_준비_시간초과()
            => Assert.AreEqual("서버가 아직 준비 중입니다. 서버 관리 창에서 모델을 불러오고 있는지 확인해 주세요.",
                IntroFlowModel.FailureText(IntroFailure.ServerNotReady));

        [Test] public void ContinueLabel_서버준비_시간초과도_서버없이시작()
            => Assert.AreEqual("서버 없이 시작", IntroFlowModel.ContinueLabel(IntroFailure.ServerNotReady));

        [Test] public void WarmingUpSkipLabel_실패화면과_같은_서버없이시작()
            // K3 후속: 서버 준비 대기 화면에도 [서버 없이 시작]을 둔다 — 실패 화면과 같은 버튼 이름.
            => Assert.AreEqual(IntroFlowModel.ContinueLabel(IntroFailure.Server), IntroFlowModel.WarmingUpSkipLabel);

        // ── 실패 사유별 문구(A8 #17) — 네트워크 사유·사유 없음은 기본 문구, 그 밖의 사유는 그 사유의 할 일 ──
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs` — `FailureText_다운로드_사유별` 근처:

바꾸기 전:
```csharp
        [TestCase(DownloadFailureKind.WriteDenied, "VAD 모델을 저장할 수 없습니다. 앱 폴더와 사용자 폴더에 쓸 권한이 있는지 확인해 주세요.")]
        [TestCase(DownloadFailureKind.DiskFull, "디스크 공간이 부족해 VAD 모델을 저장하지 못했습니다. 여유 공간을 확보해 주세요.")]
        [TestCase(DownloadFailureKind.Stalled, "VAD 모델 내려받기가 30초 넘게 멈췄습니다. 네트워크 연결을 확인해 주세요.")]
        [TestCase(DownloadFailureKind.Integrity, "내려받은 VAD 모델 파일이 올바르지 않습니다. 다시 시도해 주세요.")]
        [TestCase(DownloadFailureKind.Other, "VAD 모델을 준비하지 못했습니다. 다시 시도해 주세요.")]
        public void FailureText_다운로드_사유별(DownloadFailureKind kind, string expected)
            => Assert.AreEqual(expected, IntroFlowModel.FailureText(IntroFailure.Download, kind));

        [TestCase(DownloadFailureKind.WriteDenied, "앱 폴더에 쓸 수 없어 업데이트하지 못했습니다. 쓰기 가능한 폴더로 옮기거나 권한을 확인해 주세요.")]
        [TestCase(DownloadFailureKind.DiskFull, "디스크 공간이 부족해 업데이트하지 못했습니다. 여유 공간을 확보해 주세요.")]
        [TestCase(DownloadFailureKind.Stalled, "업데이트 내려받기가 30초 넘게 멈췄습니다. 네트워크 연결을 확인해 주세요.")]
        [TestCase(DownloadFailureKind.Integrity, "내려받은 업데이트 파일이 올바르지 않습니다. 다시 시도해 주세요.")]
        [TestCase(DownloadFailureKind.Other, "업데이트를 적용하지 못했습니다. 다시 시도해 주세요.")]
```
바꾼 뒤:
```csharp
        [TestCase(DownloadFailureKind.WriteDenied, "말 시작·끝 감지 파일을 저장하지 못했어요. 앱 폴더와 사용자 폴더에 쓸 권한이 있는지 확인해 주세요.")]
        [TestCase(DownloadFailureKind.DiskFull, "디스크 공간이 모자라 말 시작·끝 감지 파일을 저장하지 못했어요. 공간을 비워 주세요.")]
        [TestCase(DownloadFailureKind.Stalled, "말 시작·끝 감지 파일 받기가 30초 넘게 멈췄어요. 인터넷 연결을 확인해 주세요.")]
        [TestCase(DownloadFailureKind.Integrity, "받은 말 시작·끝 감지 파일이 올바르지 않아요. 다시 시도해 주세요.")]
        [TestCase(DownloadFailureKind.Other, "말 시작·끝 감지 파일을 준비하지 못했어요. 다시 시도해 주세요.")]
        public void FailureText_다운로드_사유별(DownloadFailureKind kind, string expected)
            => Assert.AreEqual(expected, IntroFlowModel.FailureText(IntroFailure.Download, kind));

        [TestCase(DownloadFailureKind.WriteDenied, "앱 폴더에 쓸 수 없어 업데이트하지 못했어요. 쓸 수 있는 폴더로 옮기거나 권한을 확인해 주세요.")]
        [TestCase(DownloadFailureKind.DiskFull, "디스크 공간이 모자라 업데이트하지 못했어요. 공간을 비워 주세요.")]
        [TestCase(DownloadFailureKind.Stalled, "업데이트 받기가 30초 넘게 멈췄어요. 인터넷 연결을 확인해 주세요.")]
        [TestCase(DownloadFailureKind.Integrity, "받은 업데이트 파일이 올바르지 않아요. 다시 시도해 주세요.")]
        [TestCase(DownloadFailureKind.Other, "업데이트를 적용하지 못했어요. 다시 시도해 주세요.")]
```

편집 `scripts/ui/test_check_client_copy.py` — `Home` 근처:

바꾸기 전:
```python
    assert all(e.get("reason") for e in data["exceptions"]), "예외에는 근거가 있어야 한다"


def test_repository_matches_the_baseline(terms):
    """저장소 게이트(기준치 모드) — 새 위반 0, 고쳐졌는데 기준치에 남은 항목 0."""
    texts = g.collect_texts()
```
바꾼 뒤:
```python
    assert all(e.get("reason") for e in data["exceptions"]), "예외에는 근거가 있어야 한다"


def test_panel_screen_names_are_read_with_the_panel_context():
    src = ('public static string Home => Loc.T("홈", ctx: "관리 패널 화면");\n'
           'public static string Downloads => Loc.T("다운로드", ctx: "관리 패널 화면");   // 관리 패널 문맥: 사이드바 탭\n'
           'var other = Loc.T("홈");\n')
    assert g.panel_screen_names(src) == [("홈", ""), ("다운로드", "사이드바 탭")]


def test_panel_screen_findings_compare_with_the_panel_table():
    key = g.i18n_scan.Key
    client = {key("홈", g.PANEL_SCREEN_CTX): "Home", key("다운로드", g.PANEL_SCREEN_CTX): "Download"}
    panel = {key("홈", ""): "Home", key("다운로드", "사이드바 탭"): "Downloads"}
    got = [(f.rule, f.ko) for f in g.panel_screen_findings(client, panel, [("홈", ""), ("다운로드", "사이드바 탭"), ("없는 이름", "")])]
    assert got == [("differs-from-panel", "다운로드"), ("missing-in-panel", "없는 이름")]


def test_repository_panel_screen_names_match_the_panel_table():
    """저장소 ④ — 캐릭터 앱이 부르는 관리 패널 화면 이름(PanelScreens.cs)의 영어가 관리 패널 번역표와 같다."""
    found = g.check_panel_screens()
    assert not found, "관리 패널 화면 이름의 영어가 관리 패널과 다르다 — 캐릭터 앱 번역표(문맥 '관리 패널 화면')를 맞춘다:\n" + "\n".join(f.id for f in found)


def test_repository_matches_the_baseline(terms):
    """저장소 게이트(기준치 모드) — 새 위반 0, 고쳐졌는데 기준치에 남은 항목 0."""
    texts = g.collect_texts()
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Intro.Tests.ServerCauseTests|OpenMascotAI.Intro.Tests.IntroFlowModelTests", "-testResults", "$Proj\Logs\c3_t3_red.xml", "-logFile", "$Proj\Logs\c3_t3_red.log")
Show-CompileErrors "$Proj\Logs\c3_t3_red.log"
& $PY -m pytest scripts/ui/test_check_client_copy.py -q -p no:cacheprovider
```

Expected: 컴파일 실패 — `CS0246`(`'ServerCause'`·`'CauseAction'` 형식 또는 네임스페이스 이름을 찾을 수 없습니다)·`CS0103`(`'ServerCause'`·`'CauseAction'` 이름이 현재 컨텍스트에 없습니다), 결과 XML 없음(형식 이름 오류에서 멈춰 `CauseLink`·`ServerCauseModel`·`PanelScreens`·`RetryLabel` 줄은 나오지 않는다); 파이썬 `3 failed, 20 passed`(④ 세 테스트 — `AttributeError: … 'panel_screen_names'`·`'PANEL_SCREEN_CTX'`·`'check_panel_screens'`).

- [ ] **Step 3: 원인 판정·문구·화면 이름 구현, 시작 화면 문구 해요체**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/PanelScreens.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/PanelScreens.cs
// 캐릭터 앱 문구가 부르는 관리 패널 화면 이름(스펙 2026-10-16 character-app-ui §5-1·§13) — 한 표에 모은다(관리 패널의 Ui/web/js/client_screens.js와 짝 — 그쪽은
// 관리 패널 문구가 부르는 캐릭터 앱 이름). 이름마다 문맥 "관리 패널 화면"으로 번역해 캐릭터 앱의 같은 낱말(자기 '업데이트' 탭·[다운로드] 버튼)과 번역이 섞이지 않게 하고,
// 영어는 관리 패널 번역 표(OpenMascotAI_Server/Ui/web/i18n/en.json)와 같은 말이어야 한다 — 문구 게이트 ④(scripts/ui/check_client_copy.py)가 대조한다(줄 끝
// "// 관리 패널 문맥: …"이 있으면 관리 패널 표의 그 문맥 줄과). 문장에 넣을 때는 '{0}'·[{0}] 자리표시자로. 관리 패널(덩어리 1)이 화면 이름을 바꾸면 여기와 그 번역을 함께.
// 쓰는 곳: Intro/Model/ServerCause(시작 화면·서버 연결 탭의 원인 문구) — 다른 단계의 문구(소리·마이크·자비스·대화 실패 등)도 관리 패널 화면을 부를 때 이 표를 쓴다.
// EN: Control-panel screen names the character app's copy refers to, translated with the "관리 패널 화면" context; the copy gate
//     checks their English against the control panel's own translation table.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Intro
{
    /// <summary>관리 패널 화면 이름(번역됨 — 부를 때마다 지금 언어로).</summary>
    public static class PanelScreens
    {
        /// <summary>홈 탭.</summary>
        public static string Home => Loc.T("홈", ctx: "관리 패널 화면");
        /// <summary>홈의 [시작] 버튼.</summary>
        public static string Start => Loc.T("시작", ctx: "관리 패널 화면");
        /// <summary>대화 모델 탭.</summary>
        public static string ChatModel => Loc.T("대화 모델", ctx: "관리 패널 화면");
        /// <summary>대화 모델 탭 고급의 '성능·메모리'.</summary>
        public static string PerformanceMemory => Loc.T("성능·메모리", ctx: "관리 패널 화면");
        /// <summary>목소리·듣기 탭.</summary>
        public static string VoiceListening => Loc.T("목소리·듣기", ctx: "관리 패널 화면");
        /// <summary>다운로드 탭.</summary>
        public static string Downloads => Loc.T("다운로드", ctx: "관리 패널 화면");   // 관리 패널 문맥: 사이드바 탭
        /// <summary>기기 연결 탭.</summary>
        public static string Devices => Loc.T("기기 연결", ctx: "관리 패널 화면");
        /// <summary>기기 연결 탭의 '다른 기기에서 접속 허용' 스위치.</summary>
        public static string AllowRemote => Loc.T("다른 기기에서 접속 허용", ctx: "관리 패널 화면");
        /// <summary>데이터 탭.</summary>
        public static string Data => Loc.T("데이터", ctx: "관리 패널 화면");
        /// <summary>업데이트 탭.</summary>
        public static string Updates => Loc.T("업데이트", ctx: "관리 패널 화면");
        /// <summary>다운로드 탭의 '내 목소리 인식 모델' 줄.</summary>
        public static string SpeakerModel => Loc.T("내 목소리 인식 모델", ctx: "관리 패널 화면");
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/PanelScreens.cs.meta`

```text
fileFormatVersion: 2
guid: 6f6056d7794a49c7b1d753687abea2e2
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/ServerCause.cs
// 서버에 붙지 못한 원인 판정과 그 문구(스펙 2026-10-16 character-app-ui §8-1·§8-2 — 결정 4, 11칸·§8-6) — 서버 주소가 이 컴퓨터인가(부르는 쪽이
// Server.Protocol.ServerUrls.IsLoopbackHost로 넘긴다) × /health 한 번의 결과(IntroFlowModel.ClassifyHealth) × 이 컴퓨터면 관리 패널 찾기 결과(ControlPanelState)로
// 원인 하나를 고르고, 시작 화면(제목·본문·원인별 버튼·설명서 링크·맨 아래 안내)과 서버 연결 탭 상태 줄·상태등 풍선(짧은 한 줄)이 같은 말을 쓴다.
// 준비 대기 180초 넘김(L5 가)은 판정이 아니라 기다리는 흐름(Intro/IntroFlowController)이 정한다(NotReadyTooLong). 관리 패널 화면 이름은 PanelScreens.
// 문구: 해요체, 무슨 일인지 + 할 일, 대괄호는 화면의 버튼 이름에만, 원문(주소·오류 글·패널 찾은 결과)은 '▸ 자세히'(Detail)에만.
// 부르는 곳: Intro/IntroFlowController·IntroView(시작 화면), Server/ServerClient(상태 줄·상태등 줄), GUI/SettingsUi/ServerStatusExtras(서버 연결 탭). EditMode ServerCauseTests.
// EN: Decides why the app could not reach the server (local/remote x /health result x control-panel finding) and holds the shared
//     copy for the start screen, the Server connection tab status line and the status light (spec section 8).
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Intro
{
    /// <summary>서버에 붙지 못한 원인(스펙 §8-2의 11칸 — L2·L5·R3은 두 갈래). 0값은 원인 없음(연결됨).</summary>
    public enum ServerCause
    {
        /// <summary>원인 없음 — /health 200.</summary>
        None,
        /// <summary>L1 — 이 컴퓨터 · 연결 안 됨 · 관리 패널 없음.</summary>
        LocalOff,
        /// <summary>L2 — 이 컴퓨터 · 관리 패널 있음 · 서버 멈춤.</summary>
        LocalStopped,
        /// <summary>L2 — 관리 패널은 있는데 서버 상태를 읽지 못함.</summary>
        LocalPanelUnknown,
        /// <summary>L3 — 서버를 켜는 중(503 준비 중, 또는 관리 패널이 '켜는 중').</summary>
        Starting,
        /// <summary>L4 — 관리 패널이 '켜지 못함'.</summary>
        LocalFailed,
        /// <summary>L5 가 — 준비 대기 180초를 넘김(기다리는 흐름이 정한다).</summary>
        NotReadyTooLong,
        /// <summary>L5 나 — 관리 패널은 '준비됨'인데 이 앱이 닿지 못함(포트).</summary>
        LocalReadyUnreachable,
        /// <summary>R1 — 다른 PC · 연결 거절.</summary>
        RemoteRefused,
        /// <summary>R2 — 다른 PC · 시간 초과(그 밖의 전송 오류 포함).</summary>
        RemoteUnreachable,
        /// <summary>R3 — 주소를 찾지 못함.</summary>
        AddressNotFound,
        /// <summary>R3 — 주소 형식 오류.</summary>
        AddressInvalid,
        /// <summary>A1 — 401(접속 코드가 맞지 않음).</summary>
        AccessRejected,
        /// <summary>A2 — 429(잠시 막힘).</summary>
        AccessThrottled,
        /// <summary>O1 — 그 밖의 응답(그 주소의 다른 프로그램).</summary>
        OtherProgram,
    }

    /// <summary>원인별 버튼(스펙 §8-2 맨 오른쪽 칸) — 하나만.</summary>
    public enum CauseAction
    {
        /// <summary>버튼 없음.</summary>
        None,
        /// <summary>[서버 주소 바꾸기] — 서버 없이 시작한 뒤 설정 창 '서버 연결' 탭의 서버 주소 칸으로(§8-5).</summary>
        ChangeAddress,
        /// <summary>[관리 패널 열기] — 이 컴퓨터일 때만(§8-4).</summary>
        OpenPanel,
        /// <summary>[접속 코드 넣기] — 서버 없이 시작한 뒤 설정 창 '서버 연결' 탭의 접속 코드 칸으로(§8-5).</summary>
        EnterAccessCode,
    }

    /// <summary>원인별 설명서 링크(스펙 §8-2).</summary>
    public enum CauseLink
    {
        /// <summary>링크 없음.</summary>
        None,
        /// <summary>켜는 방법 보기 ↗ — 설명서 getting-started/install-server('관리 패널 열기'·'서버 켜기').</summary>
        InstallServer,
        /// <summary>방화벽 여는 방법 ↗ — 설명서 firewall(관리 패널 '기기 연결'의 같은 링크).</summary>
        Firewall,
    }

    /// <summary>원인 판정과 문구(순수, EditMode ServerCauseTests).</summary>
    public static class ServerCauseModel
    {
        /// <summary>
        /// 원인 판정(스펙 §8-1·§8-2). health = /health 한 번의 결과, isLocal = 서버 주소가 이 컴퓨터, panel = 이 컴퓨터일 때 관리 패널 찾기 결과(찾지 않았으면 NotSearched).
        /// 200 → 없음, 503 준비 중 → 켜는 중, 401·429 → 접속 코드, 그 밖의 응답 → 다른 프로그램, 주소 형식·이름 → 주소, 그 밖(응답 없음)은 이 컴퓨터면 관리 패널 결과로
        /// (없음 → 꺼짐, 멈춤 → 시작 안 됨, 켜는 중 → 켜는 중, 켜지 못함 → 켜지 못함, 준비됨 → 포트, 모름 → 홈에서 확인, 찾지 않음 → 꺼짐), 다른 PC면 거절·닿지 않음.
        /// </summary>
        public static ServerCause Decide(bool isLocal, ServerHealthStatus health, PanelFinding panel)
        {
            switch (health)
            {
                case ServerHealthStatus.Ready: return ServerCause.None;
                case ServerHealthStatus.WarmingUp: return ServerCause.Starting;
                case ServerHealthStatus.AccessDenied: return ServerCause.AccessRejected;
                case ServerHealthStatus.RateLimited: return ServerCause.AccessThrottled;
                case ServerHealthStatus.OtherResponse: return ServerCause.OtherProgram;
                case ServerHealthStatus.BadAddress: return ServerCause.AddressInvalid;
                case ServerHealthStatus.NameNotResolved: return ServerCause.AddressNotFound;
            }
            if (!isLocal) return health == ServerHealthStatus.Refused ? ServerCause.RemoteRefused : ServerCause.RemoteUnreachable;
            switch (panel)
            {
                case PanelFinding.Stopped: return ServerCause.LocalStopped;
                case PanelFinding.Unknown: return ServerCause.LocalPanelUnknown;
                case PanelFinding.Starting: return ServerCause.Starting;
                case PanelFinding.Failed: return ServerCause.LocalFailed;
                case PanelFinding.Ready: return ServerCause.LocalReadyUnreachable;
                default: return ServerCause.LocalOff;   // 패널 없음·찾지 않음(가장 흔한 원인)
            }
        }

        /// <summary>기다리는 화면인가(L3 — [다시 시도] 없이 [서버 없이 시작]만, 실패로 세지 않는다).</summary>
        public static bool IsWaiting(ServerCause cause) => cause == ServerCause.Starting;

        /// <summary>원인별 버튼 — [관리 패널 열기]는 이 컴퓨터일 때만(다른 PC면 버튼 없음).</summary>
        public static CauseAction ActionOf(ServerCause cause, bool isLocal)
        {
            switch (cause)
            {
                case ServerCause.LocalOff:
                case ServerCause.LocalReadyUnreachable:
                case ServerCause.RemoteRefused:
                case ServerCause.RemoteUnreachable:
                case ServerCause.AddressNotFound:
                case ServerCause.AddressInvalid:
                case ServerCause.OtherProgram:
                    return CauseAction.ChangeAddress;
                case ServerCause.LocalStopped:
                case ServerCause.LocalPanelUnknown:
                case ServerCause.Starting:
                case ServerCause.LocalFailed:
                case ServerCause.NotReadyTooLong:
                    return isLocal ? CauseAction.OpenPanel : CauseAction.None;
                case ServerCause.AccessRejected:
                case ServerCause.AccessThrottled:
                    return CauseAction.EnterAccessCode;
                default:
                    return CauseAction.None;
            }
        }

        /// <summary>원인별 설명서 링크 — 꺼짐(L1)은 켜는 방법, 닿지 않음(R2)은 방화벽.</summary>
        public static CauseLink LinkOf(ServerCause cause)
            => cause == ServerCause.LocalOff ? CauseLink.InstallServer
             : cause == ServerCause.RemoteUnreachable ? CauseLink.Firewall
             : CauseLink.None;

        /// <summary>
        /// 제목(시작 화면 첫 줄 — 굵게). address = 화면에 보일 서버 주소(설정의 ip, 앞뒤 공백 없이), elapsedSec = 켜는 중일 때 지난 초(0 이상이면 "… N초"를 붙인다).
        /// 원인 없음은 "".
        /// </summary>
        public static string Title(ServerCause cause, string address, int elapsedSec = -1)
        {
            string a = (address ?? "").Trim();
            switch (cause)
            {
                case ServerCause.LocalOff: return Loc.T("서버가 꺼져 있어요");
                case ServerCause.LocalStopped:
                case ServerCause.LocalPanelUnknown: return Loc.T("서버가 아직 시작되지 않았어요");
                case ServerCause.Starting: return elapsedSec >= 0 ? Loc.F("서버를 켜는 중이에요… {0}초", elapsedSec) : Loc.T("서버를 켜는 중이에요");
                case ServerCause.LocalFailed: return Loc.T("서버를 켜지 못했어요");
                case ServerCause.NotReadyTooLong: return Loc.F("서버가 {0}분 넘게 준비 중이에요", (int)(IntroFlowModel.HealthWarmupMaxSec / 60f));
                case ServerCause.LocalReadyUnreachable: return Loc.T("서버는 켜져 있는데 연결하지 못했어요");
                case ServerCause.RemoteRefused: return Loc.F("서버 PC({0})가 연결을 받지 않아요", a);
                case ServerCause.RemoteUnreachable: return Loc.F("서버 PC({0})에 닿지 못했어요", a);
                case ServerCause.AddressNotFound: return Loc.F("'{0}'라는 주소를 찾지 못했어요", a);
                case ServerCause.AddressInvalid: return Loc.T("서버 주소의 형식이 맞지 않아요");
                case ServerCause.AccessRejected: return Loc.T("서버가 접속을 거절했어요");
                case ServerCause.AccessThrottled: return Loc.T("잠시 접속이 막혔어요");
                case ServerCause.OtherProgram: return Loc.T("이 주소에서 다른 프로그램이 대답했어요");
                default: return "";
            }
        }

        /// <summary>본문(시작 화면 둘째 줄부터 — 할 일 한두 문장). 원인 없음은 "".</summary>
        public static string Body(ServerCause cause)
        {
            switch (cause)
            {
                case ServerCause.LocalOff:
                    return Loc.F("이 컴퓨터에서 서버가 실행되고 있지 않아요. 서버(관리 패널)를 켜고 {0}에서 [{1}]을 눌러 주세요. 서버를 다른 컴퓨터에 두셨다면 주소를 바꿔 주세요.",
                        PanelScreens.Home, PanelScreens.Start);
                case ServerCause.LocalStopped:
                    return Loc.F("관리 패널은 켜져 있어요. 관리 패널 {0}에서 [{1}]을 눌러 주세요.", PanelScreens.Home, PanelScreens.Start);
                case ServerCause.LocalPanelUnknown:
                    return Loc.F("관리 패널은 켜져 있어요. 관리 패널 {0}에서 서버 상태를 확인해 주세요.", PanelScreens.Home);
                case ServerCause.Starting:
                    return Loc.T("대화 모델을 불러오고 있어요. 모델 크기에 따라 30초에서 몇 분 걸려요.");
                case ServerCause.LocalFailed:
                    return Loc.F("관리 패널 {0}의 '문제' 카드에서 원인과 해결 방법을 확인해 주세요.", PanelScreens.Home);
                case ServerCause.NotReadyTooLong:
                    return Loc.T("관리 패널에서 진행 상황을 확인해 주세요.");
                case ServerCause.LocalReadyUnreachable:
                    return Loc.F("캐릭터 앱의 포트 번호가 서버와 같은지 확인해 주세요(기본 {0}).", IntroFlowModel.DefaultServerPort);
                case ServerCause.RemoteRefused:
                    return Loc.F("서버 PC 관리 패널에서 [{0}]을 눌렀는지, '{1}'에서 '{2}'을 켰는지, 포트 번호가 맞는지(기본 {3}) 확인해 주세요.",
                        PanelScreens.Start, PanelScreens.Devices, PanelScreens.AllowRemote, IntroFlowModel.DefaultServerPort);
                case ServerCause.RemoteUnreachable:
                    return Loc.T("주소가 맞는지, 두 컴퓨터가 같은 공유기(네트워크)에 있는지, 서버 PC의 Windows 방화벽이 막고 있지 않은지 확인해 주세요.");
                case ServerCause.AddressNotFound:
                case ServerCause.AddressInvalid:
                    return Loc.F("서버 PC 관리 패널의 '{0}'에 나오는 주소를 넣어 주세요.", PanelScreens.Devices);
                case ServerCause.AccessRejected:
                    return Loc.F("접속 코드가 맞지 않아요. 서버 PC 관리 패널의 '{0}'에서 코드를 확인해 넣어 주세요.", PanelScreens.Devices);
                case ServerCause.AccessThrottled:
                    return Loc.T("접속 코드가 여러 번 틀렸어요. 1분쯤 뒤에 다시 시도해 주세요.");
                case ServerCause.OtherProgram:
                    return Loc.T("서버 주소와 포트 번호를 확인해 주세요.");
                default:
                    return "";
            }
        }

        /// <summary>서버 연결 탭 상태 줄·상태등 풍선에 붙이는 짧은 원인 한 줄(스펙 §8-6) — 제목에서 초를 뺀 것. 원인 없음은 "".</summary>
        public static string ShortLine(ServerCause cause, string address) => Title(cause, address);

        /// <summary>서버 연결 탭 상태 줄 — "연결 끊김 — {원인}"(원인이 없으면 "연결 끊김").</summary>
        public static string DisconnectedLine(ServerCause cause, string address)
        {
            var line = ShortLine(cause, address);
            return line.Length == 0 ? Loc.T("연결 끊김") : Loc.F("연결 끊김 — {0}", line);
        }

        /// <summary>서버 연결 탭 상태 줄 — 처음 확인하는 동안(스펙 §3-5 — 옛 "확인중..").</summary>
        public static string CheckingLine => Loc.T("확인 중…");

        /// <summary>서버 연결 탭 상태 줄 — 연결됨(뒤에 버전·외부 서비스 꼬리가 붙는다, 옛 "정상").</summary>
        public static string ConnectedLine => Loc.T("연결됨");

        /// <summary>서버 연결 탭 상태 줄 — [서버 다시 시작] 요청이 받아들여졌다(옛 "재시작중..").</summary>
        public static string RestartingLine => Loc.T("다시 시작하는 중…");

        /// <summary>서버 연결 탭 상태 줄 — [서버 다시 시작] 요청이 실패했다(옛 "오류 발생", 응답 코드는 '▸ 자세히' — RestartDetail).</summary>
        public static string RestartFailedLine => Loc.T("서버를 다시 시작하지 못했어요");

        /// <summary>[서버 다시 시작] 실패의 '▸ 자세히' 원문 — 응답 코드(있으면)와 오류 글(있으면). 둘 다 없으면 "".</summary>
        public static string RestartDetail(long code, string error)
        {
            var lines = new List<string>();
            if (code > 0) lines.Add(Loc.F("결과: 응답 코드 {0}", code));
            if (!string.IsNullOrEmpty(error)) lines.Add(Loc.F("원문: {0}", error));
            return string.Join("\n", lines);
        }

        /// <summary>원인별 버튼 글. 없음은 "".</summary>
        public static string ActionLabel(CauseAction action)
        {
            switch (action)
            {
                case CauseAction.ChangeAddress: return Loc.T("서버 주소 바꾸기");
                case CauseAction.OpenPanel: return Loc.T("관리 패널 열기");
                case CauseAction.EnterAccessCode: return Loc.T("접속 코드 넣기");
                default: return "";
            }
        }

        /// <summary>설명서 링크 글(관리 패널과 같이 화살표는 번역 밖). 없음은 "".</summary>
        public static string LinkLabel(CauseLink link)
        {
            switch (link)
            {
                case CauseLink.InstallServer: return Loc.T("켜는 방법 보기") + " ↗";
                case CauseLink.Firewall: return Loc.T("방화벽 여는 방법") + " ↗";
                default: return "";
            }
        }

        /// <summary>설명서 페이지(파일 경로, 확장자 없음 — Layout/GuideSource.DocPageUrl에 넘긴다). 없음은 "".</summary>
        public static string LinkPage(CauseLink link)
            => link == CauseLink.InstallServer ? "getting-started/install-server" : link == CauseLink.Firewall ? "firewall" : "";

        /// <summary>실패 화면 맨 아래 안내(스펙 §8-2) — 메인 화면이 1~20초마다 다시 접속한다.</summary>
        public static string Footnote => Loc.T("서버 없이 시작해도 돼요. 서버가 켜지면 저절로 연결돼요.");

        /// <summary>[관리 패널 열기]가 창도 포트도 찾지 못했을 때 버튼 아래 한 줄(스펙 §8-4 — 아무것도 실행하지 않는다). 뒤에 [켜는 방법 보기 ↗].</summary>
        public static string PanelNotRunning => Loc.T("관리 패널이 꺼져 있어요. 서버를 켜는 방법은 설명서를 봐 주세요.");

        /// <summary>서버 연결 탭 — 서버가 이 컴퓨터일 때 [관리 패널 열기] 줄의 글.</summary>
        public static string LocalPanelHint => Loc.T("서버 켜기·끄기와 서버 설정은 관리 패널에서 해요.");

        /// <summary>서버 연결 탭 — 서버가 다른 PC일 때 버튼 대신(스펙 §8-4 1, 공통 §3).</summary>
        public static string RemotePanelHint(string address) => Loc.F("서버 PC({0})의 관리 패널에서 바꿀 수 있어요.", (address ?? "").Trim());

        /// <summary>
        /// '▸ 자세히'에 펼칠 원문 — 시도한 주소, 결과(응답 코드 또는 갈래 이름), 원문 오류 글, 관리 패널을 찾은 결과(찾았으면 주소와 판정). 화면 글 검사 밖(UiTextRole.Detail).
        /// </summary>
        public static string Detail(HealthProbe probe, PanelFinding panel, string panelUrl)
        {
            var lines = new List<string>();
            if (probe.Url.Length > 0) lines.Add(Loc.F("시도한 주소: {0}", probe.Url));
            lines.Add(probe.Code > 0 ? Loc.F("결과: 응답 코드 {0}", probe.Code) : Loc.F("결과: {0}", probe.Status));
            if (probe.Error.Length > 0) lines.Add(Loc.F("원문: {0}", probe.Error));
            if (panel == PanelFinding.NotFound) lines.Add(Loc.T("관리 패널: 찾지 못함"));
            else if (panel != PanelFinding.NotSearched) lines.Add(Loc.F("관리 패널: {0} — {1}", panelUrl ?? "", panel));
            return string.Join("\n", lines);
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs.meta`

```text
fileFormatVersion: 2
guid: 6d70996496324210956e068e598de95d
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs` — «/// 문구는 승인된 목업이 단일 출처다(임의 수정 금지). 예외: 사용»:

바꾸기 전:
```csharp
    /// 문구는 승인된 목업이 단일 출처다(임의 수정 금지). 예외: 사용자 결정 G14(2026-09-29)로 기존 문구는 그대로 두고 새 상태
    /// (서버 준비 중·자동 진행 카운트다운·실패 사유별 안내)에 필요한 문장만 더했다.</summary>
```
바꾼 뒤:
```csharp
    /// 문구는 캐릭터 앱 사용자 중심 UI 설계(스펙 2026-10-16 character-app-ui §5-2·§8 — 해요체, 무슨 일인지 + 할 일)가 단일 출처다. 2026-09-29 G14("인트로 기존 문구
    /// 유지")는 그 설계로 대체됐다(캐릭터 앱 C3). 서버 실패 화면의 원인별 문구는 ServerCauseModel.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs` — `StatusText` 근처:

바꾸기 전:
```csharp
        /// <summary>단계 진행 중 로딩 문구. Done은 "시작합니다…".</summary>
        public static string StatusText(IntroStep step) => step switch
        {
            IntroStep.LoadSettings => Loc.T("사용자 설정을 불러오고 있습니다…"),
            IntroStep.UpdateCheck  => Loc.T("업데이트를 확인하고 있습니다…"),
            IntroStep.ServerHealth => Loc.T("서버 상태를 확인하고 있습니다…"),
            IntroStep.VadEnsure    => Loc.T("음성 인식에 필요한 파일을 확인하고 있습니다…"),
            _                      => Loc.T("시작합니다…"),
```
바꾼 뒤:
```csharp
        /// <summary>단계 진행 중 로딩 문구(스펙 §5-2). Done은 "시작할게요…".</summary>
        public static string StatusText(IntroStep step) => step switch
        {
            IntroStep.LoadSettings => Loc.T("설정을 불러오는 중이에요…"),
            IntroStep.UpdateCheck  => Loc.T("새 버전을 확인하는 중이에요…"),
            IntroStep.ServerHealth => Loc.T("서버를 찾는 중이에요…"),
            IntroStep.VadEnsure    => Loc.T("음성 인식에 필요한 파일을 확인하는 중이에요…"),
            _                      => Loc.T("시작할게요…"),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs` — «IntroFailure.Download => Loc.T("VAD 모델을 »:

바꾸기 전:
```csharp
            IntroFailure.Download => Loc.T("VAD 모델을 내려받지 못했습니다. 네트워크 연결을 확인해 주세요."),
            IntroFailure.Update   => Loc.T("업데이트에 실패했습니다. 네트워크 연결을 확인해 주세요."),
```
바꾼 뒤:
```csharp
            IntroFailure.Download => Loc.T("말 시작·끝 감지 파일을 받지 못했어요. 인터넷 연결을 확인해 주세요."),
            IntroFailure.Update   => Loc.T("업데이트하지 못했어요. 인터넷 연결을 확인해 주세요."),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs` — «/// 실패 화면 문구 — 사유별(A8 #17). 다운로드·업데이트의 네»:

바꾸기 전:
```csharp
        /// 실패 화면 문구 — 사유별(A8 #17). 다운로드·업데이트의 네트워크 사유(또는 사유 없음)는 위 기존 문구 그대로이고, 쓰기 권한·디스크 공간·멈춤·
        /// 무결성·그 밖의 사유에만 새 문장을 쓴다(G14: 승인 문구는 유지하고 새 상태에 필요한 문장만 추가). 서버 실패는 사유와 무관하다.
```
바꾼 뒤:
```csharp
        /// 실패 화면 문구 — 사유별(A8 #17). 다운로드·업데이트의 네트워크 사유(또는 사유 없음)는 위 기본 문구이고, 쓰기 권한·디스크 공간·멈춤·무결성·그 밖의 사유에는
        /// 그 사유의 할 일을 쓴다(파일 이름 대신 '말 시작·끝 감지 파일' — 스펙 §5-2). 서버 실패는 사유와 무관하다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs` — «case DownloadFailureKind.WriteDenied: re»:

바꾸기 전:
```csharp
                    case DownloadFailureKind.WriteDenied: return Loc.T("VAD 모델을 저장할 수 없습니다. 앱 폴더와 사용자 폴더에 쓸 권한이 있는지 확인해 주세요.");
                    case DownloadFailureKind.DiskFull: return Loc.T("디스크 공간이 부족해 VAD 모델을 저장하지 못했습니다. 여유 공간을 확보해 주세요.");
                    case DownloadFailureKind.Stalled: return Loc.F("VAD 모델 내려받기가 {0}초 넘게 멈췄습니다. 네트워크 연결을 확인해 주세요.", stallSec);
                    case DownloadFailureKind.Integrity: return Loc.T("내려받은 VAD 모델 파일이 올바르지 않습니다. 다시 시도해 주세요.");
                    case DownloadFailureKind.Other: return Loc.T("VAD 모델을 준비하지 못했습니다. 다시 시도해 주세요.");
                }
            }
            else if (failure == IntroFailure.Update)
            {
                switch (kind)
                {
                    case DownloadFailureKind.WriteDenied: return Loc.T("앱 폴더에 쓸 수 없어 업데이트하지 못했습니다. 쓰기 가능한 폴더로 옮기거나 권한을 확인해 주세요.");
                    case DownloadFailureKind.DiskFull: return Loc.T("디스크 공간이 부족해 업데이트하지 못했습니다. 여유 공간을 확보해 주세요.");
                    case DownloadFailureKind.Stalled: return Loc.F("업데이트 내려받기가 {0}초 넘게 멈췄습니다. 네트워크 연결을 확인해 주세요.", stallSec);
                    case DownloadFailureKind.Integrity: return Loc.T("내려받은 업데이트 파일이 올바르지 않습니다. 다시 시도해 주세요.");
                    case DownloadFailureKind.Other: return Loc.T("업데이트를 적용하지 못했습니다. 다시 시도해 주세요.");
                }
            }
            return FailureText(failure);   // 서버 실패, 그리고 네트워크·사유 없음은 기존 문구
```
바꾼 뒤:
```csharp
                    case DownloadFailureKind.WriteDenied: return Loc.T("말 시작·끝 감지 파일을 저장하지 못했어요. 앱 폴더와 사용자 폴더에 쓸 권한이 있는지 확인해 주세요.");
                    case DownloadFailureKind.DiskFull: return Loc.T("디스크 공간이 모자라 말 시작·끝 감지 파일을 저장하지 못했어요. 공간을 비워 주세요.");
                    case DownloadFailureKind.Stalled: return Loc.F("말 시작·끝 감지 파일 받기가 {0}초 넘게 멈췄어요. 인터넷 연결을 확인해 주세요.", stallSec);
                    case DownloadFailureKind.Integrity: return Loc.T("받은 말 시작·끝 감지 파일이 올바르지 않아요. 다시 시도해 주세요.");
                    case DownloadFailureKind.Other: return Loc.T("말 시작·끝 감지 파일을 준비하지 못했어요. 다시 시도해 주세요.");
                }
            }
            else if (failure == IntroFailure.Update)
            {
                switch (kind)
                {
                    case DownloadFailureKind.WriteDenied: return Loc.T("앱 폴더에 쓸 수 없어 업데이트하지 못했어요. 쓸 수 있는 폴더로 옮기거나 권한을 확인해 주세요.");
                    case DownloadFailureKind.DiskFull: return Loc.T("디스크 공간이 모자라 업데이트하지 못했어요. 공간을 비워 주세요.");
                    case DownloadFailureKind.Stalled: return Loc.F("업데이트 받기가 {0}초 넘게 멈췄어요. 인터넷 연결을 확인해 주세요.", stallSec);
                    case DownloadFailureKind.Integrity: return Loc.T("받은 업데이트 파일이 올바르지 않아요. 다시 시도해 주세요.");
                    case DownloadFailureKind.Other: return Loc.T("업데이트를 적용하지 못했어요. 다시 시도해 주세요.");
                }
            }
            return FailureText(failure);   // 서버 실패, 그리고 네트워크·사유 없음은 기본 문구
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs` — `WarmingUpText` 근처:

바꾸기 전:
```csharp
        /// <summary>서버 준비 대기 중 상태 문구 — 경과 초를 붙여 멈춘 것이 아님을 보인다(G14: 새 상태용으로 추가한 문장).</summary>
        public static string WarmingUpText(int elapsedSec) => Loc.F("서버가 준비 중입니다… {0}초", elapsedSec);

        /// <summary>자동 진행 카운트다운 중인 [그래도 시작] 라벨 — "그래도 시작 (27초)"(G14: 새 상태용으로 추가한 문장).</summary>
        public static string CountdownLabel(string continueLabel, int remainingSec) => Loc.F("{0} ({1}초)", continueLabel, remainingSec);

        /// <summary>앱 폴더에 쓸 수 없을 때 기동 뒤 한 번 띄우는 말풍선(A8 #17) — 사람 이름 없이.</summary>
        public static string AppFolderNotWritableNotice => Loc.T("앱 폴더에 쓸 수 없어 자동 업데이트를 할 수 없어요. 쓰기 가능한 폴더(예: 문서)로 옮기면 업데이트할 수 있어요.");

        /// <summary>실패 화면 [그래도 시작] 버튼 라벨 — 무엇을 포기하고 시작하는지 괄호로 덧붙인다.</summary>
        public static string ContinueLabel(IntroFailure failure) => failure switch
        {
            IntroFailure.Download => Loc.T("그래도 시작 (음성 인식 꺼짐)"),
            IntroFailure.Update   => Loc.T("그래도 시작 (업데이트 없이)"),
            _                     => Loc.T("그래도 시작"),
        };

        /// <summary>서버 준비 대기 화면의 건너뛰기 버튼 라벨(K3 후속) — 새 문장 없이 실패 화면의 승인 문구 [그래도 시작]을 그대로 쓴다(G14).
        /// 최대 180초(+실패 화면 30초)를 기다리지 않고 메인 씬으로 — 메인 씬이 서버에 어차피 다시 접속한다.</summary>
        public static string WarmingUpSkipLabel => ContinueLabel(IntroFailure.ServerNotReady);
```
바꾼 뒤:
```csharp
        /// <summary>서버 준비 대기 중 상태 문구 — 경과 초를 붙여 멈춘 것이 아님을 보인다(원인 화면 L3의 제목과 같은 말 — ServerCauseModel.Title).</summary>
        public static string WarmingUpText(int elapsedSec) => ServerCauseModel.Title(ServerCause.Starting, "", elapsedSec);

        /// <summary>자동 진행 카운트다운 중인 [서버 없이 시작] 라벨 — "서버 없이 시작 (27초)".</summary>
        public static string CountdownLabel(string continueLabel, int remainingSec) => Loc.F("{0} ({1}초)", continueLabel, remainingSec);

        /// <summary>앱 폴더에 쓸 수 없을 때 기동 뒤 한 번 띄우는 말풍선(A8 #17) — 사람 이름 없이.</summary>
        public static string AppFolderNotWritableNotice => Loc.T("앱 폴더에 쓸 수 없어 자동 업데이트를 할 수 없어요. 쓰기 가능한 폴더(예: 문서)로 옮기면 업데이트할 수 있어요.");

        /// <summary>실패 화면의 계속 버튼 라벨 — 무엇 없이 시작하는지 말한다(스펙 §5-2·§5-3: 서버 없이 시작·음성 인식 없이 시작·업데이트 없이 시작).</summary>
        public static string ContinueLabel(IntroFailure failure) => failure switch
        {
            IntroFailure.Download => Loc.T("음성 인식 없이 시작"),
            IntroFailure.Update   => Loc.T("업데이트 없이 시작"),
            _                     => Loc.T("서버 없이 시작"),
        };

        /// <summary>서버 준비 대기 화면의 건너뛰기 버튼 라벨(K3 후속) — 실패 화면과 같은 [서버 없이 시작].
        /// 최대 180초(+실패 화면 30초)를 기다리지 않고 메인 씬으로 — 메인 씬이 서버에 어차피 다시 접속한다.</summary>
        public static string WarmingUpSkipLabel => ContinueLabel(IntroFailure.Server);

        /// <summary>실패 화면의 다시 시도 버튼 라벨(스펙 §5-3 — 다시 시도 / Try again).</summary>
        public static string RetryLabel => Loc.T("다시 시도");

        /// <summary>말 시작·끝 감지 파일(VAD 모델)을 받는 동안 진행 바 위 왼쪽 글(스펙 §5-2 — 파일 이름 대신 '말 감지 파일').</summary>
        public static string VadDownloadLabel => Loc.T("말 감지 파일 받는 중");

        /// <summary>말 시작·끝 감지 파일을 받는 동안 상태 글.</summary>
        public static string VadDownloadStatus => Loc.T("음성 인식에 필요한 파일을 받는 중이에요…");
```

받기 화면의 왼쪽 글·상태 글을 모델에서 가져온다(코드에 박혀 있던 "VAD 모델 내려받는 중" 대신):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «view.ShowDownload(Loc.T("VAD 모델 내려받는 중")»:

바꾸기 전:
```csharp
            view.ShowDownload(Loc.T("VAD 모델 내려받는 중"), Loc.T("음성 인식에 필요한 파일을 준비하고 있습니다…"));
```
바꾼 뒤:
```csharp
            view.ShowDownload(IntroFlowModel.VadDownloadLabel, IntroFlowModel.VadDownloadStatus);
```

순수 모델 글 내보내기(스펙 §10-1 가)에 원인 화면 글·서버 연결 탭 상태 줄 말을 더한다:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «Add("intro", IntroFlowModel.WarmingUpSki»:

바꾸기 전:
```csharp
            Add("intro", IntroFlowModel.WarmingUpSkipLabel);
            Add("intro", IntroFlowModel.AppFolderNotWritableNotice);

            // ── 업데이트 창(시작 화면)·업데이트 탭 ──
```
바꾼 뒤:
```csharp
            Add("intro", IntroFlowModel.WarmingUpSkipLabel);
            Add("intro", IntroFlowModel.AppFolderNotWritableNotice);
            Add("intro", IntroFlowModel.RetryLabel);
            Add("intro", IntroFlowModel.VadDownloadLabel);
            Add("intro", IntroFlowModel.VadDownloadStatus);

            // ── 시작 화면 원인별 화면(스펙 §8-2 — 11칸, 이 컴퓨터·다른 PC의 버튼) ──
            foreach (ServerCause cause in Enum.GetValues(typeof(ServerCause)))
            {
                if (cause == ServerCause.None) continue;
                Add("intro", ServerCauseModel.Title(cause, "192.0.2.10", 27));
                Add("intro", ServerCauseModel.Body(cause));
                Add("intro", ServerCauseModel.ActionLabel(ServerCauseModel.ActionOf(cause, true)));
                Add("intro", ServerCauseModel.ActionLabel(ServerCauseModel.ActionOf(cause, false)));
                Add("intro", ServerCauseModel.LinkLabel(ServerCauseModel.LinkOf(cause)));
                Add("settings", ServerCauseModel.DisconnectedLine(cause, "192.0.2.10"));   // 서버 연결 탭 상태 줄(스펙 §8-6)
            }
            Add("intro", ServerCauseModel.Footnote);
            Add("intro", ServerCauseModel.PanelNotRunning);
            // ── 서버 연결 탭 상태 줄·관리 패널 줄(스펙 §3-5·§8-4) ──
            Add("settings", ServerCauseModel.CheckingLine);
            Add("settings", ServerCauseModel.ConnectedLine);
            Add("settings", ServerCauseModel.RestartingLine);
            Add("settings", ServerCauseModel.RestartFailedLine);
            Add("settings", ServerCauseModel.DisconnectedLine(ServerCause.None, ""));
            Add("settings", ServerCauseModel.LocalPanelHint);
            Add("settings", ServerCauseModel.RemotePanelHint("192.0.2.10"));

            // ── 업데이트 창(시작 화면)·업데이트 탭 ──
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Intro.Tests.ServerCauseTests|OpenMascotAI.Intro.Tests.IntroFlowModelTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c3_t3.xml", "-logFile", "$Proj\Logs\c3_t3.log")
Read-TestRun "$Proj\Logs\c3_t3.xml"
Show-CompileErrors "$Proj\Logs\c3_t3.log"
```

Expected: `total=112 passed=112 failed=0`(ServerCause 42 + IntroFlowModel 69 + PureUiTextDump 1), `error CS` 없음.

- [ ] **Step 5: 정적 게이트 ④ — 관리 패널 화면 이름**

편집 `scripts/ui/check_client_copy.py` — «#   ③ 해요체 — 화면 문구에 '…니다'로 끝나는 문장과 '…니까'로»:

바꾸기 전:
```python
#   ③ 해요체 — 화면 문구에 '…니다'로 끝나는 문장과 '…니까'로 끝나는 물음이 없어야 한다(캐릭터 앱 말투, 공통 설계 §5-4).
# 화면 문구 = 캐릭터 앱 번역표 키(scripts/i18n/i18n_scan.py가 C# Loc.T/F·// loc-key·씬·프리팹에서 모은 한국어 원문)와 그 영어. 표에 없는 한국어 전용
```
바꾼 뒤:
```python
#   ③ 해요체 — 화면 문구에 '…니다'로 끝나는 문장과 '…니까'로 끝나는 물음이 없어야 한다(캐릭터 앱 말투, 공통 설계 §5-4).
#   ④ 관리 패널 화면 이름 — 캐릭터 앱 Intro/Model/PanelScreens.cs의 이름(문맥 "관리 패널 화면")의 영어가 관리 패널 번역표(OpenMascotAI_Server/Ui/web/i18n/en.json)의
#      같은 이름과 같아야 한다(관리 패널 테스트가 캐릭터 앱 이름을 보는 것의 반대 방향 — 스펙 §10-1 다 ④·§13).
# 화면 문구 = 캐릭터 앱 번역표 키(scripts/i18n/i18n_scan.py가 C# Loc.T/F·// loc-key·씬·프리팹에서 모은 한국어 원문)와 그 영어. 표에 없는 한국어 전용
```

편집 `scripts/ui/check_client_copy.py` — «JARVIS_TOOLS_FILE = CLIENT + "JarvisHost»:

바꾸기 전:
```python
JARVIS_TOOLS_FILE = CLIENT + "JarvisHost/JarvisHost.Tools.cs"     # 자비스 도구 결과(모델이 옮겨 말한다)
JARVIS_RESULT_MARK = "도구 결과"                                   # 도구 결과 줄의 주석 표시(// loc-ignore 도구 결과(LLM 전용))

# ② 옛 화면 이름(스펙 §10-1 다) — (규칙 id, 정규식). 말풍선 대사 밖에 남으면 안 된다.
```
바꾼 뒤:
```python
JARVIS_TOOLS_FILE = CLIENT + "JarvisHost/JarvisHost.Tools.cs"     # 자비스 도구 결과(모델이 옮겨 말한다)
JARVIS_RESULT_MARK = "도구 결과"                                   # 도구 결과 줄의 주석 표시(// loc-ignore 도구 결과(LLM 전용))
PANEL_SCREENS_FILE = CLIENT + "Intro/Model/PanelScreens.cs"       # ④ 캐릭터 앱이 부르는 관리 패널 화면 이름
PANEL_SCREEN_CTX = "관리 패널 화면"                                 # 그 이름의 캐릭터 앱 번역 문맥
# Loc.T("이름", ctx: "관리 패널 화면") — 줄 끝 "// 관리 패널 문맥: …"이 있으면 관리 패널 번역표의 그 문맥 줄과 견준다(없으면 문맥 없는 줄)
_PANEL_SCREEN = re.compile(r'Loc\.T\("([^"]+)",\s*ctx:\s*"' + PANEL_SCREEN_CTX + r'"\)[^\n]*?(?://\s*관리 패널 문맥:\s*([^\n]+))?$', re.M)

# ② 옛 화면 이름(스펙 §10-1 다) — (규칙 id, 정규식). 말풍선 대사 밖에 남으면 안 된다.
```

편집 `scripts/ui/check_client_copy.py` — «return sorted(found)»:

바꾸기 전:
```python
    return sorted(found)


def load_gate(path: Path = GATE_PATH) -> dict:
    """기준치·예외 파일 — {"baseline": [id…], "exceptions": [{"id", "reason"}…]}. 없으면 빈 것."""
    if not path.is_file():
```
바꾼 뒤:
```python
    return sorted(found)


def panel_screen_names(src: str) -> list:
    """PanelScreens.cs 원문 → [(이름, 관리 패널 문맥)] — 줄 끝 주석 "// 관리 패널 문맥: …"이 없으면 문맥 ""."""
    return [(m.group(1), (m.group(2) or "").strip()) for m in _PANEL_SCREEN.finditer(src)]


def panel_screen_findings(client_table: dict, panel_table: dict, names) -> list:
    """④ — 관리 패널 표에 그 이름이 없거나(missing-in-panel), 캐릭터 앱 영어가 관리 패널 영어와 다르면(differs-from-panel) 위반(정렬)."""
    found = set()
    for ko, panel_ctx in names:
        theirs = panel_table.get(i18n_scan.Key(ko, panel_ctx))
        if theirs is None:
            found.add(Finding("panel-name", "en", "missing-in-panel", PANEL_SCREEN_CTX, ko))
        elif client_table.get(i18n_scan.Key(ko, PANEL_SCREEN_CTX), "") != theirs:
            found.add(Finding("panel-name", "en", "differs-from-panel", PANEL_SCREEN_CTX, ko))
    return sorted(found)


def check_panel_screens(root: Path = Path(i18n_scan.ROOT)) -> list:
    """저장소의 ④ 위반 — PanelScreens.cs가 없으면 빈 목록."""
    path = root / PANEL_SCREENS_FILE
    if not path.is_file():
        return []
    return panel_screen_findings(i18n_scan.load_table(i18n_scan.TABLE_PATHS["client"]), i18n_scan.load_table(i18n_scan.TABLE_PATHS["web"]),
                                 panel_screen_names(path.read_text(encoding="utf-8")))


def load_gate(path: Path = GATE_PATH) -> dict:
    """기준치·예외 파일 — {"baseline": [id…], "exceptions": [{"id", "reason"}…]}. 없으면 빈 것."""
    if not path.is_file():
```

편집 `scripts/ui/check_client_copy.py` — «findings = check_texts(collect_texts(), »:

바꾸기 전:
```python
    findings = check_texts(collect_texts(), terms)
```
바꾼 뒤:
```python
    findings = sorted(set(check_texts(collect_texts(), terms)) | set(check_panel_screens()))
```

- [ ] **Step 6: 번역 표 — `sync` 한 번, 채움 하나**

옛 단계 문구·받기 실패 문구가 코드에서 사라지고 새 문구(원인 화면·화면 이름·상태 줄 말)가 생겼다:

```powershell
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +79 −21 → 973개`, `web: +0 −0 → 1702개`(전체 수는 다른 일이 표를 바꿨으면 그만큼 다르다 — 더하고 지운 수가 맞으면 된다). 지운 것은 옛 단계 문구 다섯("사용자 설정을 불러오고 있습니다…" 등)·옛 받기·업데이트 실패 문구·옛 버튼 이름("그래도 시작" 꼴), 더한 것은 아래 채움의 항목이다. 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c3_t3_client.json`

```json
[
  {"ko": "'{0}'라는 주소를 찾지 못했어요", "ctx": "", "en": "Couldn't find the address '{0}'"},
  {"ko": "결과: {0}", "ctx": "", "en": "Result: {0}"},
  {"ko": "결과: 응답 코드 {0}", "ctx": "", "en": "Result: response code {0}"},
  {"ko": "관리 패널 {0}의 '문제' 카드에서 원인과 해결 방법을 확인해 주세요.", "ctx": "", "en": "Check the cause and how to fix it on the problem card on the control panel {0}."},
  {"ko": "관리 패널 열기", "ctx": "", "en": "Open control panel"},
  {"ko": "관리 패널: {0} — {1}", "ctx": "", "en": "Control panel: {0} - {1}"},
  {"ko": "관리 패널: 찾지 못함", "ctx": "", "en": "Control panel: not found"},
  {"ko": "관리 패널에서 진행 상황을 확인해 주세요.", "ctx": "", "en": "Check the progress in the control panel."},
  {"ko": "관리 패널은 켜져 있어요. 관리 패널 {0}에서 [{1}]을 눌러 주세요.", "ctx": "", "en": "The control panel is open. Press [{1}] on the control panel {0}."},
  {"ko": "관리 패널은 켜져 있어요. 관리 패널 {0}에서 서버 상태를 확인해 주세요.", "ctx": "", "en": "The control panel is open. Check the server status on the control panel {0}."},
  {"ko": "관리 패널이 꺼져 있어요. 서버를 켜는 방법은 설명서를 봐 주세요.", "ctx": "", "en": "The control panel is not running. See the manual for how to turn on the server."},
  {"ko": "기기 연결", "ctx": "관리 패널 화면", "en": "Devices"},
  {"ko": "내 목소리 인식 모델", "ctx": "관리 패널 화면", "en": "My-voice recognition model"},
  {"ko": "다른 기기에서 접속 허용", "ctx": "관리 패널 화면", "en": "Allow other devices"},
  {"ko": "다시 시도", "ctx": "", "en": "Try again"},
  {"ko": "다운로드", "ctx": "관리 패널 화면", "en": "Downloads"},
  {"ko": "대화 모델", "ctx": "관리 패널 화면", "en": "Chat model"},
  {"ko": "대화 모델을 불러오고 있어요. 모델 크기에 따라 30초에서 몇 분 걸려요.", "ctx": "", "en": "Loading the chat model. Depending on its size this takes 30 seconds to a few minutes."},
  {"ko": "데이터", "ctx": "관리 패널 화면", "en": "Data"},
  {"ko": "디스크 공간이 모자라 말 시작·끝 감지 파일을 저장하지 못했어요. 공간을 비워 주세요.", "ctx": "", "en": "Not enough disk space to save the voice detection file. Free up some space."},
  {"ko": "디스크 공간이 모자라 업데이트하지 못했어요. 공간을 비워 주세요.", "ctx": "", "en": "Not enough disk space to update. Free up some space."},
  {"ko": "말 감지 파일 받는 중", "ctx": "", "en": "Downloading the voice detection file"},
  {"ko": "말 시작·끝 감지 파일 받기가 {0}초 넘게 멈췄어요. 인터넷 연결을 확인해 주세요.", "ctx": "", "en": "Downloading the voice detection file stalled for more than {0}s. Check your internet connection."},
  {"ko": "말 시작·끝 감지 파일을 받지 못했어요. 인터넷 연결을 확인해 주세요.", "ctx": "", "en": "Couldn't download the voice detection file. Check your internet connection."},
  {"ko": "말 시작·끝 감지 파일을 저장하지 못했어요. 앱 폴더와 사용자 폴더에 쓸 권한이 있는지 확인해 주세요.", "ctx": "", "en": "Couldn't save the voice detection file. Check that the app folder and your user folder are writable."},
  {"ko": "말 시작·끝 감지 파일을 준비하지 못했어요. 다시 시도해 주세요.", "ctx": "", "en": "Couldn't prepare the voice detection file. Try again."},
  {"ko": "목소리·듣기", "ctx": "관리 패널 화면", "en": "Voice & listening"},
  {"ko": "받은 말 시작·끝 감지 파일이 올바르지 않아요. 다시 시도해 주세요.", "ctx": "", "en": "The downloaded voice detection file is not valid. Try again."},
  {"ko": "받은 업데이트 파일이 올바르지 않아요. 다시 시도해 주세요.", "ctx": "", "en": "The downloaded update file is not valid. Try again."},
  {"ko": "방화벽 여는 방법", "ctx": "", "en": "How to open the firewall"},
  {"ko": "새 버전을 확인하는 중이에요…", "ctx": "", "en": "Checking for a new version..."},
  {"ko": "서버 PC 관리 패널에서 [{0}]을 눌렀는지, '{1}'에서 '{2}'을 켰는지, 포트 번호가 맞는지(기본 {3}) 확인해 주세요.", "ctx": "", "en": "On the server PC's control panel, check that you pressed [{0}], that '{2}' is on in '{1}', and that the port is right (default {3})."},
  {"ko": "서버 PC 관리 패널의 '{0}'에 나오는 주소를 넣어 주세요.", "ctx": "", "en": "Enter the address shown in '{0}' on the server PC's control panel."},
  {"ko": "서버 PC({0})가 연결을 받지 않아요", "ctx": "", "en": "The server PC ({0}) is not accepting connections"},
  {"ko": "서버 PC({0})에 닿지 못했어요", "ctx": "", "en": "Couldn't reach the server PC ({0})"},
  {"ko": "서버 PC({0})의 관리 패널에서 바꿀 수 있어요.", "ctx": "", "en": "You can change it in the control panel on the server PC ({0})."},
  {"ko": "서버 없이 시작", "ctx": "", "en": "Start without server"},
  {"ko": "서버 없이 시작해도 돼요. 서버가 켜지면 저절로 연결돼요.", "ctx": "", "en": "You can start without the server. It connects on its own once the server is on."},
  {"ko": "서버 주소 바꾸기", "ctx": "", "en": "Change server address"},
  {"ko": "서버 주소와 포트 번호를 확인해 주세요.", "ctx": "", "en": "Check the server address and port."},
  {"ko": "서버 주소의 형식이 맞지 않아요", "ctx": "", "en": "The server address isn't in a valid format"},
  {"ko": "서버 켜기·끄기와 서버 설정은 관리 패널에서 해요.", "ctx": "", "en": "Turn the server on or off and change its settings in the control panel."},
  {"ko": "서버가 {0}분 넘게 준비 중이에요", "ctx": "", "en": "The server has been getting ready for over {0} minutes"},
  {"ko": "서버가 꺼져 있어요", "ctx": "", "en": "The server is off"},
  {"ko": "서버가 아직 시작되지 않았어요", "ctx": "", "en": "The server hasn't started yet"},
  {"ko": "서버가 접속을 거절했어요", "ctx": "", "en": "The server refused the connection"},
  {"ko": "서버는 켜져 있는데 연결하지 못했어요", "ctx": "", "en": "The server is on, but the app couldn't connect"},
  {"ko": "서버를 다시 시작하지 못했어요", "ctx": "", "en": "Couldn't restart the server"},
  {"ko": "서버를 찾는 중이에요…", "ctx": "", "en": "Looking for the server..."},
  {"ko": "서버를 켜는 중이에요", "ctx": "", "en": "Starting the server"},
  {"ko": "서버를 켜는 중이에요… {0}초", "ctx": "", "en": "Starting the server... {0}s"},
  {"ko": "서버를 켜지 못했어요", "ctx": "", "en": "The server couldn't start"},
  {"ko": "설정을 불러오는 중이에요…", "ctx": "", "en": "Loading settings..."},
  {"ko": "성능·메모리", "ctx": "관리 패널 화면", "en": "Performance & memory"},
  {"ko": "시도한 주소: {0}", "ctx": "", "en": "Address tried: {0}"},
  {"ko": "시작", "ctx": "관리 패널 화면", "en": "Start"},
  {"ko": "시작할게요…", "ctx": "", "en": "Starting..."},
  {"ko": "앱 폴더에 쓸 수 없어 업데이트하지 못했어요. 쓸 수 있는 폴더로 옮기거나 권한을 확인해 주세요.", "ctx": "", "en": "Couldn't update because the app folder isn't writable. Move the app to a writable folder or check permissions."},
  {"ko": "업데이트", "ctx": "관리 패널 화면", "en": "Updates"},
  {"ko": "업데이트 받기가 {0}초 넘게 멈췄어요. 인터넷 연결을 확인해 주세요.", "ctx": "", "en": "Downloading the update stalled for more than {0}s. Check your internet connection."},
  {"ko": "업데이트 없이 시작", "ctx": "", "en": "Start without updating"},
  {"ko": "업데이트를 적용하지 못했어요. 다시 시도해 주세요.", "ctx": "", "en": "Couldn't apply the update. Try again."},
  {"ko": "업데이트하지 못했어요. 인터넷 연결을 확인해 주세요.", "ctx": "", "en": "Couldn't update. Check your internet connection."},
  {"ko": "연결 끊김 — {0}", "ctx": "", "en": "Disconnected - {0}"},
  {"ko": "연결됨", "ctx": "", "en": "Connected"},
  {"ko": "원문: {0}", "ctx": "", "en": "Raw: {0}"},
  {"ko": "음성 인식 없이 시작", "ctx": "", "en": "Start without speech recognition"},
  {"ko": "음성 인식에 필요한 파일을 받는 중이에요…", "ctx": "", "en": "Downloading a file needed for speech recognition..."},
  {"ko": "음성 인식에 필요한 파일을 확인하는 중이에요…", "ctx": "", "en": "Checking files needed for speech recognition..."},
  {"ko": "이 주소에서 다른 프로그램이 대답했어요", "ctx": "", "en": "Another program answered at this address"},
  {"ko": "이 컴퓨터에서 서버가 실행되고 있지 않아요. 서버(관리 패널)를 켜고 {0}에서 [{1}]을 눌러 주세요. 서버를 다른 컴퓨터에 두셨다면 주소를 바꿔 주세요.", "ctx": "", "en": "The server isn't running on this computer. Turn on the server (control panel) and press [{1}] on {0}. If your server is on another computer, change the address."},
  {"ko": "잠시 접속이 막혔어요", "ctx": "", "en": "Connection is blocked for a moment"},
  {"ko": "접속 코드 넣기", "ctx": "", "en": "Enter access code"},
  {"ko": "접속 코드가 맞지 않아요. 서버 PC 관리 패널의 '{0}'에서 코드를 확인해 넣어 주세요.", "ctx": "", "en": "The access code is wrong. Check the code in '{0}' on the server PC's control panel and enter it."},
  {"ko": "접속 코드가 여러 번 틀렸어요. 1분쯤 뒤에 다시 시도해 주세요.", "ctx": "", "en": "The access code was wrong several times. Try again in about a minute."},
  {"ko": "주소가 맞는지, 두 컴퓨터가 같은 공유기(네트워크)에 있는지, 서버 PC의 Windows 방화벽이 막고 있지 않은지 확인해 주세요.", "ctx": "", "en": "Check that the address is right, that both computers are on the same router (network), and that Windows Firewall on the server PC isn't blocking it."},
  {"ko": "캐릭터 앱의 포트 번호가 서버와 같은지 확인해 주세요(기본 {0}).", "ctx": "", "en": "Check that the character app's port matches the server (default {0})."},
  {"ko": "켜는 방법 보기", "ctx": "", "en": "How to turn it on"},
  {"ko": "홈", "ctx": "관리 패널 화면", "en": "Home"}
]
```

관리 패널 화면 이름(문맥 "관리 패널 화면")의 영어는 관리 패널 번역 표와 글자까지 같다 — 정적 게이트 ④가 본다:

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c3_t3_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py missing web
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `client: 79개 채움`, `[]`, `[]`, `OK`.

- [ ] **Step 7: 정적 게이트 기준치 줄이기, 스크립트 테스트**

옛 시작 화면 문구가 사라져 기준치 31건이 고쳐졌다(합니다체 19 — 단계 문구·받기·업데이트 실패 문구, 약어 'VAD' 한국어·영어 6씩 — 받기 실패 문구):

```powershell
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: 첫 실행 종료 코드 1 — `고쳐짐(기준치에서 지운다 — --prune): …` 31줄, `위반 236건 · 기준치 267건 · 예외 0건 · 새 위반 0 · 고쳐짐 31`; `--prune` → `기준치 −31 · 예외 −0 → 기준치 236건`; 다시 → `위반 236건 · 기준치 236건 · 예외 0건 · 새 위반 0 · 고쳐짐 0`; `P+11 passed, S skipped`(C2 끝이면 161). `새 위반`이 0이 아니면 이 Task가 더한 문구가 금지어·합니다체·④에 걸린 것 — 기준치에 넣지 말고 문구(또는 채움의 영어)를 고친다.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/PanelScreens.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/PanelScreens.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ServerCauseTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ServerCauseTests.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs scripts/ui/check_client_copy.py scripts/ui/test_check_client_copy.py OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client,ui-gate): 서버에 붙지 못한 원인 판정과 문구(Intro/Model/ServerCause — 11칸: 이 컴퓨터인가 × /health 결과 × 관리 패널 상태, 원인별 버튼·설명서 링크·'▸ 자세히' 원문·서버 연결 탭 상태 줄 말), 관리 패널 화면 이름 한 곳(PanelScreens — 문맥 '관리 패널 화면')과 정적 게이트 ④(그 영어가 관리 패널 번역 표와 같은지), 시작 화면 단계·받기·업데이트 실패 문구와 버튼 이름 해요체(다시 시도·서버 없이 시작·음성 인식 없이 시작·업데이트 없이 시작), 번역 표 sync, 정적 게이트 기준치 267 → 236 — 스펙 2026-10-16 character-app-ui §5-2·§8-1·§8-2·§10-1, 캐릭터 앱 C3

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 4: 켜진 관리 패널 찾기·열기 서비스 `Server/ControlPanelFinder`, 설명서 페이지 주소, 검사 인자 `-panelports`·`-introaction`

스펙 §8-4: 찾기·여는 일은 시작 화면·서버 연결 탭 상태 카드·(C4a의) 캐릭터 탭 안내 줄이 함께 쓰는 **서비스 하나**다. 찾기(`Locate`)는 127.0.0.1의 3990~4009를 차례로 보되, 빈 포트는 바인드 시험으로 건너뛴다(서버 `process_utils.is_port_free`와 같다 — Windows에서 닫힌 포트에 연결하면 거절까지 1초쯤 걸려 20개를 다 두드리면 20초가 된다, 계획 검증 기록), 쓰는 포트만 `GET /api/state`(5초)로 관리 패널 계약을 확인하고 첫 패널에서 멈춰 상태를 판정한다(Task 2). 열기(`Open`)는 창 제목(한·영)으로 관리 패널 창을 찾아 앞으로(최소화면 복원 — `Win32.Focus`) → 없으면 포트에서 찾아 기본 브라우저로(`Application.OpenURL`) → 둘 다 없으면 `NotRunning`(부르는 쪽이 "관리 패널이 꺼져 있어요" 줄을 보인다) — **아무것도 실행하지 않는다**(공통 결정 2). 다른 창을 띄우기 직전에 부르는 쪽이 넘긴 일로 우리 창의 최상위를 내린다(메인 화면 `ExternalLinks.BeforeExternalWindow`, 시작 화면 `IntroTopmostRule`). 한 번에 하나만 찾는다(`Busy`). 설명서 링크('켜는 방법 보기 ↗' → `getting-started/install-server`, '방화벽 여는 방법 ↗' → `firewall`)는 `GuideSource`의 사이트 주소에 페이지를 붙이는 도우미 하나로(관리 패널 `js/docs.js` `docUrl`과 같은 꼴). 실빌드 확인(Task 8)이 사용자의 실제 관리 패널 대신 가짜 패널을 보고, 시작 화면의 원인별 버튼을 대신 누를 수 있게 검사 인자 둘을 더한다(그 실행에서만, 저장하지 않는다 — [관리 패널 열기]는 사용자 창·브라우저를 건드리므로 대신 누르지 않는다).

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ControlPanelFinder.cs` (+ `.meta`)
- Modify: `…/Layout/GuideSource.cs`, `…/Settings/UiDebugArgs.cs`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/GuideSourceTests.cs`, `…/Settings/UiDebugArgsTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/GuideSourceTests.cs` — `DocPageUrl_AppendsThePageToTheSite` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        [Test]
        public void DocPageUrl_AppendsThePageToTheSite()
        {
            // 시작 화면 '켜는 방법 보기 ↗'·'방화벽 여는 방법 ↗'(스펙 2026-10-16 character-app-ui §8-2) — 관리 패널 docs.js docUrl과 같은 꼴
            Assert.That(GuideSource.DocPageUrl("firewall", "ko"), Is.EqualTo("https://melissa-industry.gitbook.io/openmascotai/firewall"));
            Assert.That(GuideSource.DocPageUrl("getting-started/install-server", "en"),
                Is.EqualTo("https://melissa-industry.gitbook.io/openmascotai/en/getting-started/install-server"));
            Assert.That(GuideSource.DocPageUrl("/firewall/", "fr"), Is.EqualTo(GuideSource.DocPageUrl("firewall", "ko")), "빗금·모르는 언어");
        }
    }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs` — `PanelPorts_StartDashEnd` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        // ── 캐릭터 앱 C3 — 관리 패널 포트 대역·시작 화면 대신 누르기 ──
        [Test]
        public void PanelPorts_StartDashEnd()
        {
            Assert.That(UiDebugArgs.PanelPorts(Args("x", "-panelports", "47990-47993"), out int start, out int count), Is.True);
            Assert.That((start, count), Is.EqualTo((47990, 4)));
            Assert.That(UiDebugArgs.PanelPorts(Args("x", "-PANELPORTS", " 47990 - 47990 "), out start, out count), Is.True);
            Assert.That((start, count), Is.EqualTo((47990, 1)));
        }

        [TestCase("47993-47990")]   // 끝이 시작보다 작다
        [TestCase("0-10")]          // 0번 포트
        [TestCase("65530-65536")]   // 범위 밖
        [TestCase("3990-4100")]     // 50개 넘게
        [TestCase("3990")]          // 끝이 없다
        [TestCase("a-b")]
        [TestCase("")]
        public void PanelPorts_RejectsBadRanges(string value)
        {
            Assert.That(UiDebugArgs.PanelPorts(Args("x", "-panelports", value), out int start, out int count), Is.False, value);
            Assert.That((start, count), Is.EqualTo((0, 0)));
        }

        [Test]
        public void PanelPorts_AbsentOrFollowedByAFlag()
        {
            Assert.That(UiDebugArgs.PanelPorts(Args("x"), out _, out _), Is.False);
            Assert.That(UiDebugArgs.PanelPorts(Args("x", "-panelports", "-uitextdump", "a.json"), out _, out _), Is.False);
            Assert.That(UiDebugArgs.PanelPorts(null, out _, out _), Is.False);
        }

        [Test]
        public void IntroAction_AddressCodeDetailsOrNone()
        {
            Assert.That(UiDebugArgs.IntroAction(Args("x", "-introaction", "address")), Is.EqualTo(IntroDebugAction.ChangeAddress));
            Assert.That(UiDebugArgs.IntroAction(Args("x", "-introaction", "CODE")), Is.EqualTo(IntroDebugAction.EnterAccessCode));
            Assert.That(UiDebugArgs.IntroAction(Args("x", "-introaction", "details")), Is.EqualTo(IntroDebugAction.ExpandDetails));
            Assert.That(UiDebugArgs.IntroAction(Args("x", "-introaction", "openpanel")), Is.EqualTo(IntroDebugAction.None), "관리 패널 열기는 대신 누르지 않는다(사용자 창·브라우저)");
            Assert.That(UiDebugArgs.IntroAction(Args("x")), Is.EqualTo(IntroDebugAction.None));
        }
    }
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Tests.Layout.GuideSourceTests|OpenMascotAI.Settings.Tests.UiDebugArgsTests", "-testResults", "$Proj\Logs\c3_t4_red.xml", "-logFile", "$Proj\Logs\c3_t4_red.log")
Show-CompileErrors "$Proj\Logs\c3_t4_red.log"
```

Expected: 컴파일 실패 — `'GuideSource'에는 'DocPageUrl'에 대한 정의가 …`·`'UiDebugArgs'에는 'PanelPorts'·'IntroAction'에 대한 정의가 …`(CS0117), `'IntroDebugAction'`(CS0103), 결과 XML 없음.

- [ ] **Step 3: 구현 — 설명서 페이지 주소·검사 인자**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/GuideSource.cs` — «// GUI/Guide/GuideDocument가 언어 설정을 넘겨 묻는»:

바꾸기 전:
```csharp
// GUI/Guide/GuideDocument가 언어 설정을 넘겨 묻는다. 본문 변환은 GuideMarkdown.
```
바꾼 뒤:
```csharp
// GUI/Guide/GuideDocument가 언어 설정을 넘겨 묻는다. 본문 변환은 GuideMarkdown. 설명서 페이지 주소(DocPageUrl — 시작 화면 '켜는 방법 보기 ↗'·
// '방화벽 여는 방법 ↗', 스펙 2026-10-16 character-app-ui §8-2)는 관리 패널 js/docs.js docUrl과 같은 꼴이다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/GuideSource.cs` — `DocPageUrl` 근처:

바꾸기 전:
```csharp
            Normalize(language) == "en" ? SiteBase + "/en" : SiteBase;
    }
```
바꾼 뒤:
```csharp
            Normalize(language) == "en" ? SiteBase + "/en" : SiteBase;

        /// <summary>
        /// 설명서 한 페이지의 발행 주소 — 사이트 주소(언어별)에 페이지 경로(파일 경로, 확장자 없음 — "firewall"·"getting-started/install-server")를 붙인다.
        /// 관리 패널 js/docs.js docUrl과 같은 꼴(폴더 안 페이지는 깃북이 실제 슬러그로 보내고, 루트 페이지는 .gitbook.yaml의 redirects가 보낸다). 앞뒤 빗금은 뗀다.
        /// </summary>
        public static string DocPageUrl(string page, string language) =>
            SiteUrlFor(language) + "/" + (page ?? "").Trim().Trim('/');
    }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — `IntroDebugAction` 근처:

바꾸기 전:
```csharp
// -uilang ko|en(그 실행에서만 화면 언어), -uitextdump <파일>(보이는 글을 모아 쓸 곳). 셋 다 저장하지 않는다(관리 패널 주소창 ?view=·?lang=과 같은 역할).
// 읽는 곳: GUI/SettingsUi/SettingsViewFilter(-uiview)·GUI/Localize/LocBootstrap(-uilang)·GUI/Localize/UiTextDump(-uitextdump).
// EN: Pure readers for the test/screenshot flags -uiview, -uilang and -uitextdump (never persisted).
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Settings
{
    /// <summary>검사·촬영용 인자(-uiview·-uilang·-uitextdump) 읽기 — 값이 틀리거나 없으면 '지정 없음'.</summary>
```
바꾼 뒤:
```csharp
// -uilang ko|en(그 실행에서만 화면 언어), -uitextdump <파일>(보이는 글을 모아 쓸 곳), -panelports 시작-끝(관리 패널을 찾을 포트 — 실빌드 확인이 사용자의
// 실제 관리 패널 대신 가짜 패널을 보게, 캐릭터 앱 C3), -introaction address|code|details(시작 화면 원인별 버튼을 그 실행에서 대신 누른다 — 넘겨주기 확인).
// 모두 저장하지 않는다(관리 패널 주소창 ?view=·?lang=과 같은 역할).
// 읽는 곳: GUI/SettingsUi/SettingsViewFilter(-uiview)·GUI/Localize/LocBootstrap(-uilang)·GUI/Localize/UiTextDump(-uitextdump)·Server/ControlPanelFinder(-panelports)·
// Intro/IntroFlowController(-introaction).
// EN: Pure readers for the test/screenshot flags -uiview, -uilang, -uitextdump, -panelports and -introaction (never persisted).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Globalization;

namespace OpenMascotAI.Settings
{
    /// <summary>-introaction 값 — 시작 화면에서 대신 누를 것(검사용). 0값은 없음.</summary>
    public enum IntroDebugAction
    {
        /// <summary>누르지 않는다.</summary>
        None,
        /// <summary>[서버 주소 바꾸기].</summary>
        ChangeAddress,
        /// <summary>[접속 코드 넣기].</summary>
        EnterAccessCode,
        /// <summary>'▸ 자세히'를 펼친다.</summary>
        ExpandDetails,
    }

    /// <summary>검사·촬영용 인자(-uiview·-uilang·-uitextdump·-panelports·-introaction) 읽기 — 값이 틀리거나 없으면 '지정 없음'.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — `TextDumpFlag` 근처:

바꾸기 전:
```csharp
        /// <summary>보이는 글을 모아 쓸 파일.</summary>
        public const string TextDumpFlag = "-uitextdump";

        /// <summary>-uiview 값 — simple이면 false(고급 끔), advanced면 true, 없거나 모르는 값이면 null(지정 없음). 대소문자 무시.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>보이는 글을 모아 쓸 파일.</summary>
        public const string TextDumpFlag = "-uitextdump";
        /// <summary>그 실행에서 관리 패널을 찾을 포트 대역 — 시작-끝.</summary>
        public const string PanelPortsFlag = "-panelports";
        /// <summary>그 실행에서 시작 화면 원인별 버튼을 대신 누른다 — address·code·details.</summary>
        public const string IntroActionFlag = "-introaction";
        /// <summary>-panelports가 받는 포트 수의 상한(찾기가 오래 걸리지 않게).</summary>
        public const int MaxPanelPorts = 50;

        /// <summary>-uiview 값 — simple이면 false(고급 끔), advanced면 true, 없거나 모르는 값이면 null(지정 없음). 대소문자 무시.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — `ValueOf` 근처:

바꾸기 전:
```csharp
        }

        /// <summary>"-이름 값" 꼴의 값 — 이름 바로 뒤 인자가 없거나 다른 인자("-"로 시작)면 null. 이름은 대소문자 무시.</summary>
        static string ValueOf(string[] args, string flag)
```
바꾼 뒤:
```csharp
        }

        /// <summary>
        /// -panelports 시작-끝(예: 47990-47993 — 둘 다 1~65535, 끝 ≥ 시작, MaxPanelPorts개 이하) — 맞으면 true와 시작·개수, 없거나 틀리면 false(start·count 0).
        /// 실빌드 확인이 사용자의 실제 관리 패널(3990~4009)을 찾지 않고 스크래치 포트의 가짜 패널을 보게 한다.
        /// </summary>
        public static bool PanelPorts(string[] args, out int start, out int count)
        {
            start = 0;
            count = 0;
            var v = ValueOf(args, PanelPortsFlag);
            if (string.IsNullOrWhiteSpace(v)) return false;
            var parts = v.Split('-');
            if (parts.Length != 2
                || !int.TryParse(parts[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int first)
                || !int.TryParse(parts[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int last)) return false;
            if (first < 1 || last > 65535 || last < first || last - first + 1 > MaxPanelPorts) return false;
            start = first;
            count = last - first + 1;
            return true;
        }

        /// <summary>-introaction 값 — address·code·details(대소문자 무시), 없거나 모르는 값이면 None.</summary>
        public static IntroDebugAction IntroAction(string[] args)
        {
            var v = ValueOf(args, IntroActionFlag);
            if (string.Equals(v, "address", StringComparison.OrdinalIgnoreCase)) return IntroDebugAction.ChangeAddress;
            if (string.Equals(v, "code", StringComparison.OrdinalIgnoreCase)) return IntroDebugAction.EnterAccessCode;
            if (string.Equals(v, "details", StringComparison.OrdinalIgnoreCase)) return IntroDebugAction.ExpandDetails;
            return IntroDebugAction.None;
        }

        /// <summary>"-이름 값" 꼴의 값 — 이름 바로 뒤 인자가 없거나 다른 인자("-"로 시작)면 null. 이름은 대소문자 무시.</summary>
        static string ValueOf(string[] args, string flag)
```

- [ ] **Step 4: 찾기·열기 서비스**

순수 판정(Task 2)을 부르는 런타임이라 EditMode 테스트가 없다 — 실빌드 확인(Task 8)이 가짜 패널로 찾기를, 사용자 실측 점검표가 창 앞으로·브라우저 열기를 본다.

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ControlPanelFinder.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Server/ControlPanelFinder.cs
// 켜진 관리 패널 찾기·열기(스펙 2026-10-16 character-app-ui §8-4, 결정 5) — 서버 런처(OpenMascotAI_Server/openmascotai.py find_running_panel·focus_panel_window·
// open_existing_panel)의 규칙을 옮긴 서비스 하나. 시작 화면(Intro/IntroFlowController)·서버 연결 탭 상태 카드(GUI/SettingsUi/ServerStatusExtras)가 함께 쓰고,
// 캐릭터 탭 안내 줄(C4a)도 같은 것을 쓴다.
// · 찾기(Locate): 127.0.0.1의 3990~4009(검사 인자 -panelports가 있으면 그 대역)를 차례로 — 빈 포트는 바인드 시험으로 건너뛰고(서버 is_port_free와 같다 —
//   Windows는 닫힌 포트에 연결하면 거절까지 1초쯤 걸려 20개를 다 두드리면 20초다), 쓰는 포트만 GET /api/state(5초)로 관리 패널 계약(status·downloads)을 확인한다.
//   첫 관리 패널에서 멈추고 그 상태를 판정한다(Intro/Model/ControlPanelState). 마지막으로 찾은 포트를 먼저 본다(다시 확인할 때 한 번에).
// · 열기(Open): 창 제목(한·영)으로 관리 패널 창을 찾아 앞으로(최소화면 복원 — Native/Win32.Focus) → 없으면 찾기로 포트를 찾아 기본 브라우저로(Application.OpenURL —
//   IL2CPP에는 Process.Start(UseShellExecute)가 없다) → 둘 다 없으면 NotRunning. 다른 창을 띄우기 직전에 부르는 쪽이 넘긴 beforeOpen으로 우리 창의 최상위를 내린다.
// 아무것도 실행하지 않는다(관리 패널·서버를 대신 켜지 않는다 — 공통 결정 2). 읽기만 한다(GET /api/state — Origin이 없고 Host가 127.0.0.1이라 패널의 요청 방어 규칙 밖).
// 한 번에 하나만 찾는다(Busy — 겹쳐 부르면 앞의 찾기가 끝나기를 기다렸다가 다시 찾는다). 찾는 중 표시는 시한부다(포트 하나를 묻는 동안만 늘린다) — 찾던 코루틴이
// 오브젝트가 꺼지거나 씬이 바뀌어 중간에 버려져도(Unity는 그때 finally를 돌리지 않는다) 몇 초 뒤 저절로 풀린다. 코루틴이라 부르는 쪽 MonoBehaviour가
// StartCoroutine으로 돌린다. 메인스레드 전용.
// EN: Finds and opens the running control panel like the server launcher does: window title -> ports 3990-4009 (bind test skips free
//     ports, GET /api/state checks the contract) -> default browser; never launches anything. Coroutines, main thread only.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Intro;
using OpenMascotAI.Native;
using OpenMascotAI.Settings;
using UnityEngine;
using UnityEngine.Networking;

namespace OpenMascotAI.Server
{
    /// <summary>[관리 패널 열기]의 결과.</summary>
    public enum PanelOpenOutcome
    {
        /// <summary>관리 패널 창을 앞으로 가져왔다.</summary>
        FocusedWindow,
        /// <summary>창은 없고 포트에서 찾아 기본 브라우저로 열었다.</summary>
        OpenedBrowser,
        /// <summary>창도 포트도 없다 — 관리 패널이 꺼져 있다(아무것도 실행하지 않았다).</summary>
        NotRunning,
    }

    /// <summary>관리 패널 찾기 한 번의 결과.</summary>
    public sealed class PanelLocateResult
    {
        /// <summary>판정 — 없음·모름·멈춤·켜는 중·켜지 못함·준비됨.</summary>
        public PanelFinding Finding = PanelFinding.NotFound;
        /// <summary>찾은 관리 패널 주소("http://127.0.0.1:3990") — 못 찾았으면 null.</summary>
        public string Url;
    }

    /// <summary>켜진 관리 패널 찾기·열기(스펙 §8-4) — 코루틴 둘(Locate·Open).</summary>
    public static class ControlPanelFinder
    {
        /// <summary>찾는 중 표시를 늘릴 여유(초) — 포트 하나를 묻는 시간(ProbeTimeoutSec)에 더한다.</summary>
        const float LeaseSlackSec = 2f;

        static int s_start = -1, s_count;   // 이번 실행의 포트 대역(-panelports 또는 3990~4009)
        static int s_lastPort;              // 마지막으로 찾은 관리 패널 포트(0 = 없음)
        static float s_leaseUntil;          // 찾는 중 표시가 풀리는 시각(realtimeSinceStartup) — 버려진 찾기도 이 시각이 지나면 풀린다

        /// <summary>찾는 중인가 — 한 번에 하나(시한부 표시).</summary>
        public static bool Busy => Time.realtimeSinceStartup < s_leaseUntil;

        /// <summary>
        /// 관리 패널을 찾아 상태까지 읽는다(아무것도 실행하지 않는다). done은 끝까지 돌면 꼭 한 번 불린다 — 못 찾았으면 Finding NotFound·Url null.
        /// 겹쳐 부르면 앞의 찾기가 끝나기를(버려졌으면 표시가 풀리기를) 기다린 뒤 다시 찾는다.
        /// </summary>
        public static IEnumerator Locate(Action<PanelLocateResult> done)
        {
            while (Busy) yield return null;
            Hold();
            var result = new PanelLocateResult();
            EnsureRange();
            foreach (int port in PortOrder())
            {
                if (IsPortFree(port)) continue;   // 아무도 쓰지 않는 포트 — 묻지 않는다
                Hold();                            // 이 포트를 묻는 동안 표시를 늘린다
                bool isPanel = false;
                var status = default(PanelStatus);
                yield return ReadState(port, (ok, st) => { isPanel = ok; status = st; });
                if (!isPanel) continue;            // 남의 서버 — 계약에서 떨어진다
                s_lastPort = port;
                result.Finding = ControlPanelState.Classify(status);
                result.Url = ControlPanelState.PanelUrl(port);
                break;
            }
            s_leaseUntil = 0f;   // 끝 — 표시를 푼다
            Debug.Log(result.Url != null
                ? "[ControlPanel] 찾음 " + result.Url + " — " + result.Finding
                : "[ControlPanel] 못 찾음 — 포트 " + s_start + "~" + (s_start + s_count - 1));
            done?.Invoke(result);
        }

        /// <summary>찾는 중 표시를 지금부터 포트 하나를 묻는 시간만큼 늘린다.</summary>
        static void Hold() => s_leaseUntil = Time.realtimeSinceStartup + ControlPanelState.ProbeTimeoutSec + LeaseSlackSec;

        /// <summary>
        /// [관리 패널 열기] — 창 제목으로 관리 패널 창을 찾아 앞으로 → 없으면 포트에서 찾아 기본 브라우저로 → 둘 다 없으면 NotRunning(부르는 쪽이 "관리 패널이 꺼져 있어요"
        /// 줄을 보인다). beforeOpen = 다른 창을 띄우기 직전에 우리 창의 최상위를 내리는 일(메인 화면 GUI/Widgets/ExternalLinks.BeforeExternalWindow, 시작 화면 IntroTopmostRule).
        /// </summary>
        public static IEnumerator Open(Action beforeOpen, Action<PanelOpenOutcome> done)
        {
            var window = FindPanelWindow();
            if (window != IntPtr.Zero)
            {
                beforeOpen?.Invoke();
                Win32.Focus(window);
                Debug.Log("[ControlPanel] 관리 패널 창을 앞으로");
                done?.Invoke(PanelOpenOutcome.FocusedWindow);
                yield break;
            }
            PanelLocateResult found = null;
            yield return Locate(r => found = r);
            if (found != null && found.Url != null)
            {
                beforeOpen?.Invoke();
                Application.OpenURL(found.Url);
                Debug.Log("[ControlPanel] 창이 없어 기본 브라우저로 — " + found.Url);
                done?.Invoke(PanelOpenOutcome.OpenedBrowser);
                yield break;
            }
            Debug.Log("[ControlPanel] 관리 패널이 꺼져 있다 — 아무것도 실행하지 않는다");
            done?.Invoke(PanelOpenOutcome.NotRunning);
        }

        // ── 안쪽 ──
        /// <summary>이번 실행의 포트 대역을 정한다(-panelports가 있으면 그것 — 실빌드 확인용 가짜 패널, 없으면 3990~4009).</summary>
        static void EnsureRange()
        {
            if (s_start > 0) return;
            if (!UiDebugArgs.PanelPorts(Environment.GetCommandLineArgs(), out s_start, out s_count))
            {
                s_start = ControlPanelState.PortStart;
                s_count = ControlPanelState.PortCount;
            }
        }

        /// <summary>찾을 포트 차례 — 마지막으로 찾은 포트(대역 안일 때)를 먼저, 그다음 대역을 앞에서부터(그 포트는 한 번만).</summary>
        static IEnumerable<int> PortOrder()
        {
            bool lastInRange = s_lastPort >= s_start && s_lastPort < s_start + s_count;
            if (lastInRange) yield return s_lastPort;
            foreach (int port in ControlPanelState.Ports(s_start, s_count))
                if (!lastInRange || port != s_lastPort) yield return port;
        }

        /// <summary>
        /// 127.0.0.1:port에 바인드해 보아 비어 있는지(서버 process_utils.is_port_free와 같다 — 연결하지 않는다). 바인드가 되면 그 포트에서 듣는 것이 없다.
        /// 실패(쓰는 포트·막힌 포트)는 물어볼 후보다.
        /// </summary>
        static bool IsPortFree(int port)
        {
            try
            {
                using (var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
                {
                    socket.Bind(new IPEndPoint(IPAddress.Loopback, port));
                    return true;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>GET http://127.0.0.1:port/api/state(ProbeTimeoutSec) — 200이고 관리 패널 계약이면 (true, 상태). 아니면 (false, 0값).</summary>
        static IEnumerator ReadState(int port, Action<bool, PanelStatus> done)
        {
            UnityWebRequest req;
            try { req = UnityWebRequest.Get(ControlPanelState.StateUrl(port)); }
            catch (Exception) { done(false, default); yield break; }
            using (req)
            {
                req.timeout = ControlPanelState.ProbeTimeoutSec;
                yield return req.SendWebRequest();
                string body = null;
                bool ok = req.result == UnityWebRequest.Result.Success && req.responseCode == 200;
                if (ok)
                {
                    try { body = req.downloadHandler != null ? req.downloadHandler.text : null; }
                    catch (Exception) { body = null; }
                }
                // TryParse를 if 조건 안에서 — 'ok = ok && TryParse(…, out var s)' 뒤에 s를 쓰면 C#이 할당을 따라가지 못한다(CS0165)
                if (ok && ControlPanelState.TryParse(body, out var status)) done(true, status);
                else done(false, default);
            }
        }

        /// <summary>창 제목(한·영 — 서버 WINDOW_TITLE·WINDOW_TITLE_EN과 글자 그대로)이 관리 패널인 창. 없으면 0.</summary>
        static IntPtr FindPanelWindow()
        {
            try
            {
                foreach (var w in Win32.ListWindows(_ => ""))
                    if (ControlPanelState.IsPanelWindowTitle(w.Title)) return w.Handle;
            }
            catch (Exception e)
            {
                DebugLog.Verbose("[ControlPanel] 창 목록을 읽지 못함 — " + e.Message);
            }
            return IntPtr.Zero;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ControlPanelFinder.cs.meta`

```text
fileFormatVersion: 2
guid: c70c47d6153d4bf6bcb4de55e0145282
```

- [ ] **Step 5: 테스트 통과 확인(프로젝트 전체가 컴파일된다)**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Tests.Layout.GuideSourceTests|OpenMascotAI.Settings.Tests.UiDebugArgsTests", "-testResults", "$Proj\Logs\c3_t4.xml", "-logFile", "$Proj\Logs\c3_t4.log")
Read-TestRun "$Proj\Logs\c3_t4.xml"
Show-CompileErrors "$Proj\Logs\c3_t4.log"
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `total=20 passed=20 failed=0`(GuideSource 7 + UiDebugArgs 13), `error CS` 없음(서비스도 컴파일된다); `OK`(새 한국어는 로그·주석뿐); `위반 236건 · 기준치 236건 · … 새 위반 0 · 고쳐짐 0`.

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ControlPanelFinder.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ControlPanelFinder.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/GuideSource.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/GuideSourceTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs
git commit -m "feat(client): 켜진 관리 패널 찾기·열기 서비스 하나(Server/ControlPanelFinder — 서버 런처와 같은 규칙: 창 제목 → 127.0.0.1:3990~4009(빈 포트는 바인드 시험으로 건너뛰고 쓰는 포트만 /api/state 5초) → 기본 브라우저, 아무것도 실행하지 않는다, 한 번에 하나), 설명서 한 페이지 주소(GuideSource.DocPageUrl — 관리 패널 docs.js와 같은 꼴), 검사 인자 -panelports 시작-끝·-introaction address|code|details — 스펙 2026-10-16 character-app-ui §8-2·§8-4, 캐릭터 앱 C3

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 5: 시작 화면 — 원인 화면(제목·본문·버튼·자세히·안내)·켜는 중 기다리기·자동 진행 멈춤·넘겨주기

스펙 §8-2·§8-3(씬 무변경): 서버 실패 화면은 모두 같은 틀이다 — 제목(굵게)/할 일 한두 문장/버튼 줄 [다시 시도] [서버 없이 시작 (30초)](자동 진행 유지)/원인별 버튼 하나/'▸ 자세히'(시도한 주소·원문 오류·관리 패널을 찾은 결과)/맨 아래 "서버 없이 시작해도 돼요. 서버가 켜지면 저절로 연결돼요.". 인트로 씬은 상태 글 하나(`IntroView.statusText`)와 버튼 줄뿐이라, 제목·본문은 같은 글 칸에 두 줄 리치 텍스트로 쓰고(제목 굵게 — 실패면 위험색, 본문 82% 크기; 주소 같은 글은 `<noparse>`로 감싸 서식으로 읽히지 않게), 상태 글을 글 높이만큼 늘린 뒤(위 끝은 씬 자리) 버튼 줄과 런타임 묶음(`CauseStack` — [서버 없이 시작] 고스트 버튼을 복제한 원인별 버튼, 판을 투명하게 한 설명서 링크, 관리 패널이 꺼져 있다는 줄과 그 링크, '▸ 자세히' — 시작 화면 크기 22, 진행 바와 같은 폭, 맨 아래 안내)을 그 아래로 내린다. 묶음은 줄 높이를 직접 정한다(세로 묶음의 childControlHeight — 버튼은 LayoutElement 56, 글·'▸ 자세히'는 글 높이): 줄마다 ContentSizeFitter로 두면 묶음이 옛 높이로 자리를 정해 펼친 자세히가 맨 아래 안내와 겹친다(무거운 확인에서 본 것). 앱 글꼴(Galmuri11)에는 ▸·▾가 없어 빈 네모로 나오므로 '▸ 자세히' 부품이 빌린 글꼴을 보고 ▶·▼로 그린다(`DetailToggleModel.HeaderText(expanded, smallGlyphs)` — 관리 패널과 같은 ▸는 그 글자를 그리는 글꼴에서만). 다른 화면으로 가면 자리를 씬 값으로 되돌린다. 묶음의 버튼·'▸ 자세히'도 클릭 투과 판정에 넣는다.

흐름(`IntroFlowController`): 서버 주소로 요청을 만들 수 없으면(공백·금지 문자 — `IntroFlowModel.IsWellFormedHealthUrl`) 요청하지 않고 '주소 형식' 원인으로 간다(UnityWebRequest의 예외·오류 글에 기대지 않는다). 첫 `/health`가 200이 아니면, 이 컴퓨터이고 응답이 없을 때만 관리 패널을 찾아(읽기만) 원인을 정한다(Task 3). '서버를 켜는 중'(503 준비 중, 또는 관리 패널이 '켜는 중')이면 [다시 시도] 없는 기다림 화면("서버를 켜는 중이에요… N초" + [서버 없이 시작] + 이 컴퓨터면 [관리 패널 열기])에서 2초마다 `/health`, 이 컴퓨터면 5초마다 관리 패널을 다시 보고, 200이면 진행, 180초를 넘기면 L5 가, 그보다 길게 실패하면 그때의 원인 화면(패널이 '켜는 중'이면 연결 실패를 세지 않는다). 그 밖의 원인은 원인 화면 + 30초 자동 진행. 원인별 버튼·설명서 링크·'▸ 자세히'를 누르면 자동 진행을 멈추고 남은 초를 지운다(§8-3). [관리 패널 열기]·링크는 다른 창을 띄우기 직전 최상위를 내리고(`IntroTopmostRule`) 화면을 떠나면 되돌린다. [서버 주소 바꾸기]·[접속 코드 넣기]는 넘겨줄 칸을 `RuntimeState.PendingSettingsHandoff`에 남기고 서버 없이 시작한다(받는 쪽은 Task 6). 옛 실패 종류 `IntroFailure.ServerNotReady`·`AccessDenied`와 옛 서버 실패 문구 셋, 대기 화면 `ShowWaiting`, 옛 '재시도' 상수를 지운다(원인 화면이 대신한다). 검사 인자: `-uitextdump`면 원인 화면마다 잠시 뒤 `[IntroDump] intro/<원인> shown rect=…`와 함께 보이는 글을 모으고, `-introaction address|code|details`면 그 실행의 첫 원인 화면에서 한 번 대신 누른다.

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs`, `…/Intro/IntroView.cs`, `…/Intro/IntroFlowController.cs`, `…/Intro/Model/IntroTopmostRule.cs`, `…/GUI/Widgets/DetailToggle.cs`, `…/Layout/DetailToggleModel.cs`, `…/Settings/RuntimeState.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs`, `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/DetailToggleModelTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

옛 실패 종류 둘의 테스트를 지우고, 서버 실패 문구가 빈 글(원인 화면이 대신한다)·실패 종류 넷·관리 패널 다시 보기 간격·요청을 만들 수 있는 주소 꼴을 고정한다:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs` — `FailureText_서버` 근처:

바꾸기 전:
```csharp
        [Test] public void FailureText_서버()
            => Assert.AreEqual("서버에 연결할 수 없습니다. 서버가 켜져 있는지 확인해 주세요.",
                IntroFlowModel.FailureText(IntroFailure.Server));
```
바꾼 뒤:
```csharp
        [Test] public void FailureText_서버는_원인화면이_대신한다()
            // 캐릭터 앱 C3 — 서버 실패 화면의 글은 원인별(ServerCauseModel.Title·Body, ServerCauseTests)
            => Assert.AreEqual("", IntroFlowModel.FailureText(IntroFailure.Server));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs` — `FailureText_AccessDenied는_서버탭_접속토큰을_가리킨다` 근처:

바꾸기 전:
```csharp
        }

        [Test] public void FailureText_AccessDenied는_서버탭_접속토큰을_가리킨다()
        {
            var text = IntroFlowModel.FailureText(IntroFailure.AccessDenied);
            StringAssert.Contains("접속 토큰", text);
            StringAssert.Contains("서버 탭", text);
            Assert.AreEqual(text, IntroFlowModel.FailureText(IntroFailure.AccessDenied, DownloadFailureKind.None));
            Assert.AreEqual("서버 없이 시작", IntroFlowModel.ContinueLabel(IntroFailure.AccessDenied));
        }

        [Test] public void Health_기본값은_Failed()
            => Assert.AreEqual(ServerHealthStatus.Failed, default(ServerHealthStatus), "초기화 안 된 값이 준비됨으로 읽히면 안 된다(K3 검토)");
```
바꾼 뒤:
```csharp
        }

        [Test] public void Health_기본값은_Failed()
            => Assert.AreEqual(ServerHealthStatus.Failed, default(ServerHealthStatus), "초기화 안 된 값이 준비됨으로 읽히면 안 된다(K3 검토)");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs` — `FailureText_서버_준비_시간초과` 근처:

바꾸기 전:
```csharp
        [Test] public void FailureText_서버_준비_시간초과()
            => Assert.AreEqual("서버가 아직 준비 중입니다. 서버 관리 창에서 모델을 불러오고 있는지 확인해 주세요.",
                IntroFlowModel.FailureText(IntroFailure.ServerNotReady));

        [Test] public void ContinueLabel_서버준비_시간초과도_서버없이시작()
            => Assert.AreEqual("서버 없이 시작", IntroFlowModel.ContinueLabel(IntroFailure.ServerNotReady));
```
바꾼 뒤:
```csharp
        [Test] public void IntroFailure_서버원인은_실패종류가_아니다()
            // 캐릭터 앱 C3 — 옛 ServerNotReady·AccessDenied는 ServerCause(NotReadyTooLong·AccessRejected·AccessThrottled)로 갔다
            => Assert.AreEqual(new[] { "None", "Server", "Download", "Update" }, System.Enum.GetNames(typeof(IntroFailure)));

        [Test] public void PanelRecheckSec_5초()
            => Assert.AreEqual(5f, IntroFlowModel.PanelRecheckSec, "스펙 §8-2 L3 — 5초마다 관리 패널 상태를 다시 읽는다");

        // ── 주소 형식(스펙 §8-1 — 요청을 만들지 못하는 주소는 '주소 형식' 원인, 캐릭터 앱 C3) ──
        [TestCase("http://localhost:3545/health", true)]
        [TestCase("http://192.0.2.10:3545/health", true)]
        [TestCase("http://no-such-host.invalid:47545/health", true)]   // 형식은 맞다 — 이름을 못 찾는 것은 요청이 가린다
        [TestCase("http://bad host:3545/health", false)]
        [TestCase("http://:3545/health", false)]
        [TestCase("http://192.0.2.10:abc/health", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void IsWellFormedHealthUrl_요청을_만들_수_있는_주소만(string url, bool ok)
            => Assert.AreEqual(ok, IntroFlowModel.IsWellFormedHealthUrl(url), url ?? "(null)");

        [Test] public void HealthUrl_공백이_든_주소는_형식_오류()
            => Assert.IsFalse(IntroFlowModel.IsWellFormedHealthUrl(IntroFlowModel.HealthUrl("bad host", "3545")));
```

'▸ 자세히' 머리 표시 — 글꼴에 ▸·▾가 없으면 ▶·▼:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/DetailToggleModelTests.cs` — `HeaderText_UsesWideTriangles_WhenTheFontLacksTheSmallOnes` 근처:

바꾸기 전:
```csharp
            Assert.That(DetailToggleModel.HeaderText(true), Is.EqualTo("▾ 자세히"));
        }
```
바꾼 뒤:
```csharp
            Assert.That(DetailToggleModel.HeaderText(true), Is.EqualTo("▾ 자세히"));
        }

        [Test]
        public void HeaderText_UsesWideTriangles_WhenTheFontLacksTheSmallOnes()
        {
            // 앱 글꼴(Galmuri11)에는 ▸·▾가 없다 — 그대로 쓰면 빈 네모(C3 실빌드). 화면 부품이 글꼴을 보고 smallGlyphs를 정한다.
            Assert.That(DetailToggleModel.HeaderText(false, false), Is.EqualTo("▶ 자세히"));
            Assert.That(DetailToggleModel.HeaderText(true, false), Is.EqualTo("▼ 자세히"));
            Assert.That(DetailToggleModel.HeaderText(false, true), Is.EqualTo(DetailToggleModel.HeaderText(false)));
        }
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Intro.Tests.IntroFlowModelTests|OpenMascotAI.Layout.Tests.DetailToggleModelTests", "-testResults", "$Proj\Logs\c3_t5_red.xml", "-logFile", "$Proj\Logs\c3_t5_red.log")
Show-CompileErrors "$Proj\Logs\c3_t5_red.log"
```

Expected: 컴파일 실패 — `'IntroFlowModel'에는 'PanelRecheckSec'에 대한 정의가 …`·`… 'IsWellFormedHealthUrl' …`(CS0117)와 `인수 2개를 사용하는 'HeaderText' 메서드에 대한 오버로드가 없습니다.`(CS1501), 결과 XML 없음.

- [ ] **Step 3: 모델 — 옛 실패 종류·문구 지우기, 관리 패널 다시 보기 간격**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs` — `IntroFailure` 근처:

바꾸기 전:
```csharp
    /// Update는 '확인' 실패가 아니라 사용자가 [지금 업데이트]를 누른 뒤의 실패만이다(확인 실패는 조용히 통과).</summary>
    public enum IntroFailure
    {
        /// <summary>실패 아님.</summary>
        None,
        /// <summary>서버에 연결하지 못했다.</summary>
        Server,
        /// <summary>VAD 모델을 확보하지 못했다.</summary>
        Download,
        /// <summary>[지금 업데이트] 뒤의 업데이트 실패.</summary>
        Update,
        /// <summary>서버는 응답하지만 HealthWarmupMaxSec 동안 계속 준비 중(503 warming_up)이었다(D21).</summary>
        ServerNotReady,
        /// <summary>서버가 접속 토큰을 받아 주지 않았다(401·실패가 많아 막힘 429, 보안 S2 2단계).</summary>
        AccessDenied,
```
바꾼 뒤:
```csharp
    /// Update는 '확인' 실패가 아니라 사용자가 [지금 업데이트]를 누른 뒤의 실패만이다(확인 실패는 조용히 통과).
    /// 서버 실패의 원인(꺼짐·준비 대기 시간 초과·접속 코드 거절 등 11칸)은 실패 종류가 아니라 ServerCause가 가른다(캐릭터 앱 C3 — 옛 ServerNotReady·AccessDenied).</summary>
    public enum IntroFailure
    {
        /// <summary>실패 아님.</summary>
        None,
        /// <summary>서버에 붙지 못했다 — 원인은 ServerCause.</summary>
        Server,
        /// <summary>VAD 모델을 확보하지 못했다.</summary>
        Download,
        /// <summary>[지금 업데이트] 뒤의 업데이트 실패.</summary>
        Update,
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs` — `FailureText` 근처:

바꾸기 전:
```csharp
        /// <summary>실패 화면의 안내 문구. None은 빈 문자열.</summary>
        public static string FailureText(IntroFailure failure) => failure switch
        {
            IntroFailure.Server   => Loc.T("서버에 연결할 수 없습니다. 서버가 켜져 있는지 확인해 주세요."),
            IntroFailure.Download => Loc.T("말 시작·끝 감지 파일을 받지 못했어요. 인터넷 연결을 확인해 주세요."),
            IntroFailure.Update   => Loc.T("업데이트하지 못했어요. 인터넷 연결을 확인해 주세요."),
            // G14(2026-09-29): 승인 문구는 그대로 두고 새 상태(서버 준비 중 시간 초과)에 필요한 문장만 더한다.
            IntroFailure.ServerNotReady => Loc.T("서버가 아직 준비 중입니다. 서버 관리 창에서 모델을 불러오고 있는지 확인해 주세요."),
            // 보안 S2 2단계: 서버가 접속 토큰을 받아 주지 않았다 — 새 상태라 문장을 더한다(G14). 인트로에는 설정 창이 없어 시작한 뒤 고친다.
            IntroFailure.AccessDenied => Loc.T("서버가 접속을 받아 주지 않았습니다. 그래도 시작한 뒤 설정 창 서버 탭의 접속 토큰을 확인해 주세요."),
```
바꾼 뒤:
```csharp
        /// <summary>실패 화면의 안내 문구(받기·업데이트 실패). 서버 실패는 원인 화면(ServerCauseModel의 제목·본문)이 대신하므로 빈 문자열, None도 빈 문자열.</summary>
        public static string FailureText(IntroFailure failure) => failure switch
        {
            IntroFailure.Download => Loc.T("말 시작·끝 감지 파일을 받지 못했어요. 인터넷 연결을 확인해 주세요."),
            IntroFailure.Update   => Loc.T("업데이트하지 못했어요. 인터넷 연결을 확인해 주세요."),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs` — `HealthRetryIntervalSec` 근처:

바꾸기 전:
```csharp
            return FailureText(failure);   // 서버 실패, 그리고 네트워크·사유 없음은 기본 문구
        }

        /// <summary>/health 재확인 간격(초) — 서버가 준비 중(503)인 동안.</summary>
        public const float HealthRetryIntervalSec = 2f;
        /// <summary>준비 중인 서버를 기다리는 최대 시간(초) — 넘기면 ServerNotReady 실패 화면.</summary>
        public const float HealthWarmupMaxSec = 180f;
        /// <summary>서버 실패 화면에서 자동으로 "그래도 시작"하기까지(초) — 메인 씬이 어차피 다시 접속한다.</summary>
```
바꾼 뒤:
```csharp
            return FailureText(failure);   // 네트워크·사유 없음은 기본 문구(서버 실패는 빈 문자열 — 원인 화면)
        }

        /// <summary>/health 재확인 간격(초) — 서버를 켜는 중(503 또는 관리 패널 '켜는 중')인 동안.</summary>
        public const float HealthRetryIntervalSec = 2f;
        /// <summary>서버를 켜는 동안 관리 패널 상태를 다시 읽는 간격(초, 스펙 §8-2 L3 — 이 컴퓨터일 때만).</summary>
        public const float PanelRecheckSec = 5f;
        /// <summary>켜는 중인 서버를 기다리는 최대 시간(초) — 넘기면 원인 화면 L5 가(ServerCause.NotReadyTooLong).</summary>
        public const float HealthWarmupMaxSec = 180f;
        /// <summary>서버 실패 화면에서 자동으로 [서버 없이 시작]하기까지(초) — 메인 씬이 어차피 다시 접속한다. 원인별 버튼·'▸ 자세히'를 누르면 멈춘다(스펙 §8-3).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs` — «/// <summary>서버 준비 대기 화면의 건너뛰기 버튼 라벨(K3 »:

바꾸기 전:
```csharp
        /// <summary>서버 준비 대기 화면의 건너뛰기 버튼 라벨(K3 후속) — 실패 화면과 같은 [서버 없이 시작].
```
바꾼 뒤:
```csharp
        /// <summary>서버를 켜는 중 화면(원인 화면 L3)의 건너뛰기 버튼 라벨(K3 후속) — 실패 화면과 같은 [서버 없이 시작].
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs` — `VadModelPath` 근처:

바꾸기 전:
```csharp
        }

        /// <summary>구 MicrophoneRecord.IsExistedVadFind와 동일 규칙의 VAD 모델 전체 경로(루트/Vad/파일). 앱 폴더·사용자 폴더 두 후보 모두 이 규칙(VadModelLocation).</summary>
        public static string VadModelPath(string streamingAssetsPath, string fileName) =>
```
바꾼 뒤:
```csharp
        }

        /// <summary>
        /// /health 주소로 요청을 만들 수 있는가(스펙 §8-1 — 주소 형식 오류는 '주소 문제'). 공백·금지 문자가 든 주소("bad host")·빈 호스트·숫자가 아닌 포트는
        /// false — 그때는 요청을 보내지 않고 원인 '주소 형식'으로 간다(UnityWebRequest가 예외를 던지는지·오류 글이 무엇인지에 기대지 않는다, 캐릭터 앱 C3).
        /// 이름을 찾을 수 있는지는 요청이 가린다(주소 못 찾음).
        /// </summary>
        public static bool IsWellFormedHealthUrl(string url)
            => System.Uri.TryCreate(url, System.UriKind.Absolute, out var u) && u.Scheme == System.Uri.UriSchemeHttp && u.Host.Length > 0;

        /// <summary>구 MicrophoneRecord.IsExistedVadFind와 동일 규칙의 VAD 모델 전체 경로(루트/Vad/파일). 앱 폴더·사용자 폴더 두 후보 모두 이 규칙(VadModelLocation).</summary>
        public static string VadModelPath(string streamingAssetsPath, string fileName) =>
```

- [ ] **Step 4: 넘겨줄 칸·'▸ 자세히' 글자 크기와 머리 표시·최상위 규칙 주석**

머리 표시는 순수 판정에 두고(`smallGlyphs`), 부품은 만들 때 빌린 글꼴이 ▸·▾를 그리는지 본다(`TMP_FontAsset.HasCharacter` — 대체 글꼴까지, 동적 글꼴이면 원본에서 더해 본다):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/DetailToggleModel.cs` — «// '▸ 자세히' 접힘 줄의 순수 규칙(스펙 2026-10-16 cha»:

바꾸기 전:
```csharp
// '▸ 자세히' 접힘 줄의 순수 규칙(스펙 2026-10-16 character-app-ui §5-1, 공통 설계 §5-4) — 머리 글(펼침 표시 ▸/▾ + "자세히"), [복사] 버튼 글
```
바꾼 뒤:
```csharp
// '▸ 자세히' 접힘 줄의 순수 규칙(스펙 2026-10-16 character-app-ui §5-1, 공통 설계 §5-4) — 머리 글(펼침 표시 ▸/▾ — 글꼴에 없으면 ▶/▼ — + "자세히"), [복사] 버튼 글
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/DetailToggleModel.cs` — `OpenGlyph` 근처:

바꾸기 전:
```csharp
        /// <summary>펼쳤을 때의 표시.</summary>
        public const string OpenGlyph = "▾";

        /// <summary>머리 글 — "▸ 자세히"(접힘) / "▾ 자세히"(펼침), 영어 "▸ Details".</summary>
        public static string HeaderText(bool expanded) => (expanded ? OpenGlyph : ClosedGlyph) + " " + Loc.T("자세히");

        /// <summary>[복사] 버튼 글 — 방금 복사했으면 "복사했어요".</summary>
```
바꾼 뒤:
```csharp
        /// <summary>펼쳤을 때의 표시.</summary>
        public const string OpenGlyph = "▾";
        /// <summary>글꼴에 ▸·▾가 없을 때의 접힘 표시 — 앱 글꼴(Galmuri11)에는 작은 삼각형이 없어 빈 네모로 나온다(C3 실빌드). 같은 뜻의 큰 삼각형.</summary>
        public const string ClosedGlyphWide = "▶";
        /// <summary>글꼴에 ▸·▾가 없을 때의 펼침 표시.</summary>
        public const string OpenGlyphWide = "▼";

        /// <summary>머리 글 — "▸ 자세히"(접힘) / "▾ 자세히"(펼침), 영어 "▸ Details".</summary>
        public static string HeaderText(bool expanded) => HeaderText(expanded, true);

        /// <summary>머리 글 — 글꼴이 ▸·▾를 그릴 수 있으면(smallGlyphs) 그 글자, 아니면 ▶·▼(화면 부품이 글꼴을 보고 고른다).</summary>
        public static string HeaderText(bool expanded, bool smallGlyphs)
            => (smallGlyphs ? (expanded ? OpenGlyph : ClosedGlyph) : (expanded ? OpenGlyphWide : ClosedGlyphWide)) + " " + Loc.T("자세히");

        /// <summary>[복사] 버튼 글 — 방금 복사했으면 "복사했어요".</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/RuntimeState.cs` — `RuntimeState` 근처:

바꾸기 전:
```csharp
    /// <summary>
    /// 저장되지 않는 세션 상태 — 구 SettingData의 비영속 필드 이관.
    /// 영속 설정은 SettingsService.Current, 여기는 앱 생명주기 동안만 유효한 플래그.
    /// </summary>
    public static class RuntimeState
    {
```
바꾼 뒤:
```csharp
    /// <summary>시작 화면이 메인 화면에 넘겨주는 '설정 창을 열어 커서를 둘 칸'(스펙 2026-10-16 character-app-ui §8-5, 결정 6). 0값은 없음.</summary>
    public enum SettingsHandoff
    {
        /// <summary>넘겨줄 것 없음.</summary>
        None,
        /// <summary>[서버 주소 바꾸기] — '서버 연결' 탭의 서버 주소 칸.</summary>
        ServerAddress,
        /// <summary>[접속 코드 넣기] — '서버 연결' 탭의 접속 코드 칸.</summary>
        AccessCode,
    }

    /// <summary>
    /// 저장되지 않는 세션 상태 — 구 SettingData의 비영속 필드 이관.
    /// 영속 설정은 SettingsService.Current, 여기는 앱 생명주기 동안만 유효한 플래그.
    /// </summary>
    public static class RuntimeState
    {
        // 시작 화면 [서버 주소 바꾸기]·[접속 코드 넣기](캐릭터 앱 C3) — 서버 없이 시작한 뒤 메인 화면 설치가 끝나면 한 번 쓰고 비운다
        // (GUI/Bootstrap/UiRuntimeBootstrap.Handoff). 시작 화면에는 설정 창이 없어 새 화면을 만들지 않는다.
        public static SettingsHandoff PendingSettingsHandoff;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DetailToggle.cs` — «// 판정(머리 글·복사 글·보일지)은 Layout/DetailToggl»:

바꾸기 전:
```csharp
// 판정(머리 글·복사 글·보일지)은 Layout/DetailToggleModel. 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// 만드는 법: DetailToggle.Create(부모, 글꼴 빌릴 TMP, 이름) — 세로 레이아웃 안에 넣으면 제 높이를 알린다(ContentSizeFitter).
// 쓰는 곳(다음 단계 — 이 단계에서는 부르는 곳이 없다): 시작 화면 실패(C3)·서버 연결 상태 줄·업데이트 오류·내 목소리 실패 코드·캐릭터 가져오기 실패 창·
// 표정·모션 창 오류·정보 탭 사용한 라이브러리.
// EN: The "Details" fold — an accent "▸ Details" line that expands grey raw text plus a Copy button; hidden when empty; the
//     expanded text is skipped by the simple-view text check. Built at runtime via Create; no callers in this phase yet.
```
바꾼 뒤:
```csharp
// 판정(머리 글·복사 글·보일지)은 Layout/DetailToggleModel. 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지). 빌린 글꼴에 ▸·▾가 없으면
// (앱 글꼴 Galmuri11 — 빈 네모로 나왔다) 머리 표시를 ▶·▼로 그린다.
// 만드는 법: DetailToggle.Create(부모, 글꼴 빌릴 TMP, 이름, 글자 크기) — 세로 레이아웃 안에 넣으면 제 높이를 알린다(ContentSizeFitter). 글자 크기를 주지 않으면
// UiTheme.FontSmall(설정 창), 시작 화면(1920×1080 기준 캔버스)은 크게 준다(줄 높이도 그에 맞춰 늘어난다).
// 쓰는 곳: 시작 화면 실패(Intro/IntroView — C3)·서버 연결 탭 상태 카드(GUI/SettingsUi/ServerStatusExtras — C3). 다음 단계: 업데이트 오류·내 목소리 실패 코드·
// 캐릭터 가져오기 실패 창·표정·모션 창 오류·정보 탭 사용한 라이브러리.
// EN: The "Details" fold — an accent "▸ Details" line that expands grey raw text plus a Copy button; hidden when empty; the
//     expanded text is skipped by the simple-view text check. Built at runtime via Create (optional font size for the intro canvas).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DetailToggle.cs` — `Create` 근처:

바꾸기 전:
```csharp
        float _copiedAt = -1f;   // [복사]를 누른 시각(unscaledTime) — 음수면 누르지 않음

        /// <summary>
        /// parent 아래에 접힘 줄을 만든다(처음엔 접힘·글 없음이라 숨어 있다 — SetDetail로 글을 넣으면 보인다). 글꼴은 fontSource에서 빌린다(런타임 TMP 기본
        /// 글꼴에는 한글이 없다). parent·fontSource가 없으면 null.
        /// </summary>
        public static DetailToggle Create(Transform parent, TMP_Text fontSource, string name = "DetailToggle")
        {
            if (parent == null || fontSource == null) return null;
```
바꾼 뒤:
```csharp
        bool _smallGlyphs = true;   // 빌린 글꼴이 ▸·▾를 그리는가 — 아니면 ▶·▼(DetailToggleModel.HeaderText)
        float _copiedAt = -1f;   // [복사]를 누른 시각(unscaledTime) — 음수면 누르지 않음

        /// <summary>
        /// parent 아래에 접힘 줄을 만든다(처음엔 접힘·글 없음이라 숨어 있다 — SetDetail로 글을 넣으면 보인다). 글꼴은 fontSource에서 빌린다(런타임 TMP 기본
        /// 글꼴에는 한글이 없다). fontSize가 0 이하면 UiTheme.FontSmall, 줄 높이는 글자 크기의 1.6배(LineHeight보다 작지 않게). parent·fontSource가 없으면 null.
        /// </summary>
        public static DetailToggle Create(Transform parent, TMP_Text fontSource, string name = "DetailToggle", float fontSize = 0f)
        {
            if (parent == null || fontSource == null) return null;
            float size = fontSize > 0f ? fontSize : UiTheme.FontSmall;
            float line = Mathf.Max(LineHeight, size * 1.6f);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DetailToggle.cs` — «var headerBtn = NewButton("Header", root»:

바꾸기 전:
```csharp
            var headerBtn = NewButton("Header", root, fontSource, UiTheme.Accent, out toggle._header);
```
바꾼 뒤:
```csharp
            toggle._smallGlyphs = CanDraw(fontSource.font, DetailToggleModel.ClosedGlyph + DetailToggleModel.OpenGlyph);
            var headerBtn = NewButton("Header", root, fontSource, UiTheme.Accent, size, line, out toggle._header);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DetailToggle.cs` — «Style(toggle._body, fontSource, UiTheme.»:

바꾸기 전:
```csharp
            Style(toggle._body, fontSource, UiTheme.TextSecondary);
            toggle._body.textWrappingMode = TextWrappingModes.Normal;
            toggle._body.richText = false;   // 원문의 <…>가 서식으로 바뀌지 않게

            var copyBtn = NewButton("CopyButton", body, fontSource, UiTheme.Accent, out toggle._copyLabel);
```
바꾼 뒤:
```csharp
            Style(toggle._body, fontSource, UiTheme.TextSecondary, size);
            toggle._body.textWrappingMode = TextWrappingModes.Normal;
            toggle._body.richText = false;   // 원문의 <…>가 서식으로 바뀌지 않게

            var copyBtn = NewButton("CopyButton", body, fontSource, UiTheme.Accent, size, line, out toggle._copyLabel);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DetailToggle.cs` — «if (_header != null) _header.text = Deta»:

바꾸기 전:
```csharp
            if (_header != null) _header.text = DetailToggleModel.HeaderText(Expanded);
```
바꾼 뒤:
```csharp
            if (_header != null) _header.text = DetailToggleModel.HeaderText(Expanded, _smallGlyphs);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DetailToggle.cs` — `NewButton` 근처:

바꾸기 전:
```csharp
        /// <summary>글자 버튼 한 줄 — 투명 판(누르는 자리) + 글자. 높이는 LineHeight.</summary>
        static Button NewButton(string name, Transform parent, TMP_Text fontSource, Color color, out TMP_Text label)
        {
            var rt = NewRect(name, parent);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = LineHeight;
            le.preferredHeight = LineHeight;
```
바꾼 뒤:
```csharp
        /// <summary>글자 버튼 한 줄 — 투명 판(누르는 자리) + 글자. 높이는 line(글자 크기 size).</summary>
        static Button NewButton(string name, Transform parent, TMP_Text fontSource, Color color, float size, float line, out TMP_Text label)
        {
            var rt = NewRect(name, parent);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = line;
            le.preferredHeight = line;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DetailToggle.cs` — `Style` 근처:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
            Style(label, fontSource, color, size);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return btn;
        }

        /// <summary>글꼴(대체 글꼴 포함, 동적 글꼴이면 원본에서 더해 보고)이 glyphs의 글자를 모두 그리는가 — 글꼴을 모르면 그린다고 본다.</summary>
        static bool CanDraw(TMP_FontAsset font, string glyphs)
        {
            if (font == null) return true;
            foreach (char c in glyphs)
                if (!font.HasCharacter(c, true, true)) return false;
            return true;
        }

        /// <summary>글자 꼴 — 빌린 글꼴·글자 크기 size·클릭 통과.</summary>
        static void Style(TMP_Text t, TMP_Text fontSource, Color color, float size)
        {
            t.font = fontSource.font;
            t.fontSharedMaterial = fontSource.fontSharedMaterial;
            t.fontSize = size;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroTopmostRule.cs` — «// IntroFlowController가 IntroView.NotesO»:

바꾸기 전:
```csharp
// IntroFlowController가 IntroView.NotesOpening·질문 결정 때 부르고, 바뀌었을 때만 TransparentApp.SetTopmost로 창에 적용한다(K3 검토).
```
바꾼 뒤:
```csharp
// 서버 실패 화면의 [관리 패널 열기]·설명서 링크(스펙 2026-10-16 character-app-ui §8-3, 캐릭터 앱 C3)도 같은 규칙 — 다른 창을 띄우기 직전에 OnNotesOpened,
// [다시 시도]·[서버 없이 시작]으로 화면을 떠나면 OnPromptAnswered.
// IntroFlowController가 IntroView.ExternalOpening·결정 때 부르고, 바뀌었을 때만 TransparentApp.SetTopmost로 창에 적용한다(K3 검토).
```

- [ ] **Step 5: 화면 — 원인 화면과 묶음(`IntroView`)**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroView.cs` — `IntroCauseScreen` 근처:

바꾸기 전:
```csharp
// 서버 준비 대기 화면은 같은 버튼 행에서 [재시도]만 숨기고 [그래도 시작]을 보인다(ShowWaiting, K3 후속).
// IntroFlowController만 부른다. 참조는 IntroSceneBaker가 결선한다.
// EN: Presentation-only MonoBehaviour for the intro scene (status text, indeterminate/determinate progress bar, buttons,
//     fade, a runtime-cloned "view release notes" link). Driven solely by IntroFlowController; references are wired by IntroSceneBaker.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.Intro
{
```
바꾼 뒤:
```csharp
// 서버 실패 화면(원인 화면 — 스펙 2026-10-16 character-app-ui §8-2·§8-3, 캐릭터 앱 C3)은 같은 상태 글 칸에 제목(굵게)과 본문을 두 줄로 쓰고(TMP 리치 텍스트) 버튼 행을
// 그 아래로 내린 뒤, 런타임에 만든 묶음(CauseStack — 원인별 버튼·설명서 링크·관리 패널이 꺼져 있다는 줄·'▸ 자세히'·맨 아래 안내)을 버튼 행 아래에 둔다(씬은 그대로).
// 서버를 켜는 중(L3)도 같은 원인 화면이고 [다시 시도]만 숨긴다. 다른 화면으로 가면 상태 글·버튼 행 자리를 씬 값으로 되돌리고 묶음을 숨긴다.
// 묶음 안의 버튼·'▸ 자세히'도 누를 수 있는 곳(클릭 투과 판정)에 넣는다. 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// IntroFlowController만 부른다. 참조는 IntroSceneBaker가 결선한다.
// EN: Presentation-only MonoBehaviour for the intro scene (status text, indeterminate/determinate progress bar, buttons,
//     fade, a runtime-cloned "view release notes" link and the runtime cause-screen stack — cause button, manual link, panel note,
//     Details fold and footnote). Driven solely by IntroFlowController; references are wired by IntroSceneBaker.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using System.Collections.Generic;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.Intro
{
    /// <summary>원인 화면 한 장(스펙 §8-2 — 제목/본문/버튼 줄/원인별 버튼 하나/'▸ 자세히'/맨 아래 안내). IntroFlowController가 ServerCauseModel로 채운다.</summary>
    public sealed class IntroCauseScreen
    {
        /// <summary>제목(첫 줄 — 굵게, 실패면 위험색·켜는 중이면 본문색).</summary>
        public string Title = "";
        /// <summary>본문(할 일 한두 문장).</summary>
        public string Body = "";
        /// <summary>켜는 중(L3) — [다시 시도]를 숨기고 바는 불확정(실패가 아니다).</summary>
        public bool Waiting;
        /// <summary>[다시 시도] 글.</summary>
        public string RetryLabel = "";
        /// <summary>[서버 없이 시작] 글.</summary>
        public string ContinueLabel = "";
        /// <summary>원인별 버튼 글(빈 글 = 버튼 없음).</summary>
        public string ActionLabel = "";
        /// <summary>설명서 링크 글(빈 글 = 링크 없음).</summary>
        public string LinkLabel = "";
        /// <summary>그 링크 주소.</summary>
        public string LinkUrl = "";
        /// <summary>'▸ 자세히'에 펼칠 원문(빈 글 = 줄째 숨김).</summary>
        public string Detail = "";
        /// <summary>맨 아래 안내.</summary>
        public string Footnote = "";
    }

```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroView.cs` — «[SerializeField] private TMP_Text downlo»:

바꾸기 전:
```csharp
        [SerializeField] private TMP_Text downloadLabel;   // 좌: "VAD 모델 내려받는 중"
        /// <summary>다운로드 중 오른쪽 진행 메타.</summary>
        [SerializeField] private TMP_Text downloadMeta;    // 우: "47% · 8초 남음"
        /// <summary>버튼 두 개를 담는 행 — 실패/질문 화면에서만 활성.</summary>
        [SerializeField] private GameObject buttonRow;
        /// <summary>왼쪽 버튼(재시도 / 지금 업데이트).</summary>
        [SerializeField] private Button retryButton;
        /// <summary>오른쪽 버튼(그래도 시작 / 나중에).</summary>
```
바꾼 뒤:
```csharp
        [SerializeField] private TMP_Text downloadLabel;   // 좌: "말 감지 파일 받는 중"
        /// <summary>다운로드 중 오른쪽 진행 메타.</summary>
        [SerializeField] private TMP_Text downloadMeta;    // 우: "47% · 8초 남음"
        /// <summary>버튼 두 개를 담는 행 — 실패/질문 화면에서만 활성.</summary>
        [SerializeField] private GameObject buttonRow;
        /// <summary>왼쪽 버튼(다시 시도 / 지금 업데이트).</summary>
        [SerializeField] private Button retryButton;
        /// <summary>오른쪽 버튼(서버 없이 시작 / 나중에).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroView.cs` — `ContinueButton` 근처:

바꾸기 전:
```csharp
        /// <summary>오른쪽 버튼 — 컨트롤러가 onClick을 결선한다.</summary>
        public Button ContinueButton => continueButton;

        private const float FadeDuration = 0.3f;              // 페이드 인/아웃 길이(초)
```
바꾼 뒤:
```csharp
        /// <summary>오른쪽 버튼 — 컨트롤러가 onClick을 결선한다.</summary>
        public Button ContinueButton => continueButton;
        /// <summary>인트로 화면의 뿌리(글 쏟기 -uitextdump가 그 아래 보이는 글을 모은다).</summary>
        public Transform Root => rootGroup != null ? rootGroup.transform : transform;

        private const float FadeDuration = 0.3f;              // 페이드 인/아웃 길이(초)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroView.cs` — `NotesButtonName` 근처:

바꾸기 전:
```csharp
        /// <summary>[변경 내용 보기]로 브라우저를 열기 직전 — IntroFlowController가 창의 최상위를 먼저 내려, 뜬 브라우저가 인트로 위에 보이게 한다(K3 검토).</summary>
        public event System.Action NotesOpening;

        private const string NotesButtonName = "ReleaseNotesButton";   // 런타임 복제 오브젝트 이름
        private const float NotesButtonWidth = 300f, NotesButtonHeight = 48f, NotesButtonGap = 14f;   // 버튼 행 아래 자리

        /// <summary>불확정 바 + 상태 문구. 버튼·다운로드 메타는 숨긴다.</summary>
        public void ShowLoading(string status)
        {
```
바꾼 뒤:
```csharp
        /// <summary>[변경 내용 보기]·설명서 링크로 브라우저를 열기 직전 — IntroFlowController가 창의 최상위를 먼저 내려, 뜬 브라우저가 인트로 위에 보이게 한다(K3 검토).</summary>
        public event System.Action ExternalOpening;
        /// <summary>원인 화면의 원인별 버튼을 눌렀다(무슨 버튼인지는 컨트롤러가 안다).</summary>
        public event System.Action CauseActionPressed;
        /// <summary>사용자가 원인 화면을 읽기 시작했다(원인별 버튼·링크·'▸ 자세히') — 컨트롤러가 30초 자동 진행을 멈춘다(스펙 §8-3).</summary>
        public event System.Action UserReading;

        private const string NotesButtonName = "ReleaseNotesButton";   // 런타임 복제 오브젝트 이름
        private const float NotesButtonWidth = 300f, NotesButtonHeight = 48f, NotesButtonGap = 14f;   // 버튼 행 아래 자리

        // ── 원인 화면(캐릭터 앱 C3) — 1920×1080 기준 캔버스의 px ──
        private const string CauseStackName = "CauseStack";   // 런타임 묶음 오브젝트 이름
        private const float CauseStackWidth = 900f;           // 묶음 폭 — 안의 글은 이 폭에서 줄을 바꾼다
        private const float CauseGap = 26f;                   // 상태 글 아래 ↔ 버튼 행 위
        private const float StackGap = 18f;                   // 버튼 행 아래 ↔ 묶음 위
        private const float StackSpacing = 14f;               // 묶음 안 줄 사이
        private const float CauseSmallFont = 22f;             // 묶음 안 글(안내·'▸ 자세히') 크기
        private const float CauseButtonHeight = 56f;          // 원인별 버튼 높이(씬 버튼과 같다)
        private const float CauseButtonPad = 64f;             // 버튼 글 좌우 여백 합
        private const float CauseButtonMinWidth = 300f;       // 원인별 버튼 최소 폭(링크는 최소 폭 없음)
        private const float LinkPad = 24f;                    // 링크 글 좌우 여백 합
        private const float ContentPad = 24f;                 // 캡처 사각형 여백

        private bool _baseSaved;                              // 씬 자리(상태 글·버튼 행)를 기억했는가
        private Vector2 _statusBasePos, _statusBaseSize, _rowBasePos;
        private RectTransform _stack, _actionRow;             // 원인 화면 묶음과 그 첫 줄(처음 쓸 때 만든다)
        private Button _causeButton, _linkButton, _noteLinkButton;
        private TMP_Text _causeLabel, _linkLabel, _noteText, _noteLinkLabel, _footnote;
        private DetailToggle _detail;
        private readonly List<Button> _stackButtons = new List<Button>();   // 묶음 안 누를 수 있는 곳(클릭 투과 판정)
        private string _linkUrl, _noteLinkUrl;
        private string _causeTitle = "", _causeBody = "";
        private bool _causeWaiting;

        /// <summary>불확정 바 + 상태 문구. 버튼·다운로드 메타는 숨긴다.</summary>
        public void ShowLoading(string status)
        {
            RestoreBaseLayout();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroView.cs` — `ShowDownload` 근처:

바꾸기 전:
```csharp
        public void ShowDownload(string label, string status)
        {
            StopIndeterminate();
            statusText.text = status;
```
바꾼 뒤:
```csharp
        public void ShowDownload(string label, string status)
        {
            RestoreBaseLayout();
            StopIndeterminate();
            statusText.text = status;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroView.cs` — `ShowWaiting` 근처:

바꾸기 전:
```csharp
        /// <summary>
        /// 서버 준비 대기(K3 후속) — 불확정 바 + 상태 문구에 [그래도 시작] 하나를 더한다. 최대 180초(+실패 화면 30초)를 기다리지 않고 건너뛸 수 있게.
        /// 실패 화면의 버튼 행을 그대로 쓰고 [재시도]만 숨긴다(기다리는 중이라 다시 시도할 것이 없다). 라벨은 승인 문구(새 문장 없음, G14).
        /// </summary>
        public void ShowWaiting(string status, string skipLabel)
        {
            ShowLoading(status);
            SetRetryVisible(false);
            continueButtonLabel.text = skipLabel;
            buttonRow.SetActive(true);
        }

        /// <summary>실패 상태 — danger 바 + 에러 문구 + 버튼 행 표시.</summary>
        public void ShowFailure(string message, string continueLabel)
        {
            StopIndeterminate();
            SetFill(1f);
            var dim = UiTheme.Danger; dim.a = 0.55f;
            barFillImage.color = dim;
            statusText.text = message;
            statusText.color = UiTheme.Danger;
            SetDownloadMetaVisible(false);
            SetRetryVisible(true);   // 서버 준비 대기 화면이 숨겼을 수 있다
            SetRetryLabel(Loc.T(DefaultRetryLabel));
            continueButtonLabel.text = continueLabel;
            buttonRow.SetActive(true);
            SetNotesVisible(false);
```
바꾼 뒤:
```csharp
        /// <summary>실패 상태(받기·업데이트 실패) — danger 바 + 에러 문구 + 버튼 행 표시. 서버 실패는 ShowCause.</summary>
        public void ShowFailure(string message, string continueLabel)
        {
            RestoreBaseLayout();
            StopIndeterminate();
            SetFill(1f);
            barFillImage.color = DimDanger();
            statusText.text = message;
            statusText.color = UiTheme.Danger;
            SetDownloadMetaVisible(false);
            SetRetryVisible(true);   // 서버를 켜는 중 화면이 숨겼을 수 있다
            SetRetryLabel(IntroFlowModel.RetryLabel);
            continueButtonLabel.text = continueLabel;
            buttonRow.SetActive(true);
            SetNotesVisible(false);
        }

        /// <summary>
        /// 원인 화면(서버 실패·서버를 켜는 중, 스펙 §8-2·§8-3) — 상태 글 칸에 제목(굵게)과 본문, 그 아래 버튼 행([다시 시도] [서버 없이 시작] — 켜는 중이면 [다시 시도]를 숨긴다),
        /// 그 아래 묶음(원인별 버튼·설명서 링크·'▸ 자세히'·맨 아래 안내). 실패면 바를 위험색으로 채우고, 켜는 중이면 불확정 바. 관리 패널이 꺼져 있다는 줄은 지운다.
        /// </summary>
        public void ShowCause(IntroCauseScreen s)
        {
            if (s == null) return;
            SaveBaseLayout();
            _causeWaiting = s.Waiting;
            _causeTitle = s.Title ?? "";
            _causeBody = s.Body ?? "";
            if (s.Waiting) { barFillImage.color = UiTheme.Accent; StartIndeterminate(); }
            else { StopIndeterminate(); SetFill(1f); barFillImage.color = DimDanger(); }
            statusText.color = UiTheme.TextSecondary;
            statusText.richText = true;
            statusText.textWrappingMode = TextWrappingModes.Normal;
            RenderCauseText();
            SetDownloadMetaVisible(false);
            SetNotesVisible(false);
            SetRetryVisible(!s.Waiting);
            SetRetryLabel(s.RetryLabel);
            continueButtonLabel.text = s.ContinueLabel;
            buttonRow.SetActive(true);
            if (EnsureCauseStack())
            {
                SetButton(_causeButton, _causeLabel, s.ActionLabel, CauseButtonMinWidth, CauseButtonPad);
                _linkUrl = s.LinkUrl;
                SetButton(_linkButton, _linkLabel, string.IsNullOrEmpty(s.LinkUrl) ? "" : s.LinkLabel, 0f, LinkPad);
                SyncActionRow();
                HidePanelNote();
                if (_detail != null) { _detail.SetExpanded(false); _detail.SetDetail(s.Detail); }
                SetText(_footnote, s.Footnote);
                if (!_stack.gameObject.activeSelf) _stack.gameObject.SetActive(true);
            }
            LayoutCause();
        }

        /// <summary>원인 화면의 제목만 바꾼다 — 켜는 중 화면의 지난 초("서버를 켜는 중이에요… 12초").</summary>
        public void SetCauseTitle(string title)
        {
            _causeTitle = title ?? "";
            RenderCauseText();
            LayoutCause();
        }

        /// <summary>원인 화면의 '▸ 자세히' 원문만 바꾼다(다시 확인할 때마다 — 펼침은 그대로).</summary>
        public void SetDetail(string detail)
        {
            if (_detail != null) _detail.SetDetail(detail);
        }

        /// <summary>'▸ 자세히'를 펼친다(검사 인자 -introaction details — 사용자가 누른 것과 같이 자동 진행을 멈춘다). 글이 없으면 아무것도 안 한다.</summary>
        public void ExpandDetails()
        {
            if (_detail != null && _detail.gameObject.activeSelf) _detail.SetExpanded(true);
        }

        /// <summary>[관리 패널 열기]가 창도 포트도 찾지 못했다(스펙 §8-4 4) — 원인별 버튼 아래에 안내 한 줄과 설명서 링크를 보인다(아무것도 실행하지 않는다).</summary>
        public void ShowPanelNote(string note, string linkLabel, string linkUrl)
        {
            if (!EnsureCauseStack()) return;
            SetText(_noteText, note);
            _noteLinkUrl = linkUrl;
            SetButton(_noteLinkButton, _noteLinkLabel, string.IsNullOrEmpty(linkUrl) ? "" : linkLabel, 0f, LinkPad);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroView.cs` — `ShowPrompt` 근처:

바꾸기 전:
```csharp
        public void ShowPrompt(string message, string primaryLabel, string secondaryLabel, string notesUrl = null)
        {
            StopIndeterminate();
            SetFill(0f);
```
바꾼 뒤:
```csharp
        public void ShowPrompt(string message, string primaryLabel, string secondaryLabel, string notesUrl = null)
        {
            RestoreBaseLayout();
            StopIndeterminate();
            SetFill(0f);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroView.cs` — `SetContinueLabel` 근처:

바꾸기 전:
```csharp
        /// <summary>오른쪽 버튼 라벨만 바꾼다 — 실패 화면의 자동 진행 카운트다운("그래도 시작 (27초)", D21).</summary>
        public void SetContinueLabel(string label)
        {
            if (continueButtonLabel != null) continueButtonLabel.text = label;
        }

        /// <summary>
        /// 화면 좌표가 지금 누를 수 있는 곳(버튼 행·[변경 내용 보기]) 위인가 — 인트로의 클릭 투과 판정(D21). 그 밖은 바탕화면으로 클릭이 지나간다.
        /// 인트로 캔버스는 Screen Space Overlay라 카메라는 null.
        /// </summary>
        public bool IsPointerOverInteractive(Vector2 screenPos)
        {
            if (buttonRow != null && buttonRow.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)buttonRow.transform, screenPos, null)) return true;
            return _notesButton != null && _notesButton.gameObject.activeInHierarchy &&
                   RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_notesButton.transform, screenPos, null);
```
바꾼 뒤:
```csharp
        /// <summary>오른쪽 버튼 라벨만 바꾼다 — 실패 화면의 자동 진행 카운트다운("서버 없이 시작 (27초)", D21).</summary>
        public void SetContinueLabel(string label)
        {
            if (continueButtonLabel != null) continueButtonLabel.text = label;
        }

        /// <summary>
        /// 화면 좌표가 지금 누를 수 있는 곳(버튼 행·[변경 내용 보기]·원인 화면 묶음의 버튼과 '▸ 자세히') 위인가 — 인트로의 클릭 투과 판정(D21). 그 밖은 바탕화면으로
        /// 클릭이 지나간다. 인트로 캔버스는 Screen Space Overlay라 카메라는 null.
        /// </summary>
        public bool IsPointerOverInteractive(Vector2 screenPos)
        {
            if (buttonRow != null && buttonRow.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)buttonRow.transform, screenPos, null)) return true;
            if (_notesButton != null && _notesButton.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_notesButton.transform, screenPos, null)) return true;
            for (int i = 0; i < _stackButtons.Count; i++)
            {
                var b = _stackButtons[i];
                if (b != null && b.gameObject.activeInHierarchy &&
                    RectTransformUtility.RectangleContainsScreenPoint((RectTransform)b.transform, screenPos, null)) return true;
            }
            return false;
        }

        /// <summary>
        /// 지금 보이는 내용(진행 바·상태 글·버튼 행·원인 화면 묶음)의 화면 픽셀 사각형 "x0,y0,x1,y1"(왼쪽 위 원점, 여백 ContentPad) — 글 쏟기·무인 캡처 로그용.
        /// 오버레이 캔버스라 월드 좌표가 곧 화면 좌표(왼쪽 아래 원점)다.
        /// </summary>
        public string ContentScreenRect()
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            var corners = new Vector3[4];
            foreach (var rt in new[] { barTrack, statusText.rectTransform, (RectTransform)buttonRow.transform, _stack })
            {
                if (rt == null || !rt.gameObject.activeInHierarchy) continue;
                rt.GetWorldCorners(corners);
                foreach (var c in corners)
                {
                    x0 = Mathf.Min(x0, c.x); x1 = Mathf.Max(x1, c.x);
                    y0 = Mathf.Min(y0, Screen.height - c.y); y1 = Mathf.Max(y1, Screen.height - c.y);
                }
            }
            if (x0 > x1) return "0,0,0,0";
            return Mathf.RoundToInt(x0 - ContentPad) + "," + Mathf.RoundToInt(y0 - ContentPad) + ","
                 + Mathf.RoundToInt(x1 + ContentPad) + "," + Mathf.RoundToInt(y1 + ContentPad);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroView.cs` — `OpenNotes` 근처:

바꾸기 전:
```csharp
        /// 열기 전에 NotesOpening을 알린다 — 브라우저가 뜬 뒤에 최상위를 내리면 HWND_NOTOPMOST가 우리 창을 그 위에 둔다.</summary>
        private void OpenNotes()
        {
            if (!UpdateFlowModel.IsOpenableNotesUrl(_notesUrl)) return;
            NotesOpening?.Invoke();
            Application.OpenURL(_notesUrl.Trim());
```
바꾼 뒤:
```csharp
        /// 열기 전에 ExternalOpening을 알린다 — 브라우저가 뜬 뒤에 최상위를 내리면 HWND_NOTOPMOST가 우리 창을 그 위에 둔다.</summary>
        private void OpenNotes()
        {
            if (!UpdateFlowModel.IsOpenableNotesUrl(_notesUrl)) return;
            ExternalOpening?.Invoke();
            Application.OpenURL(_notesUrl.Trim());
        }

        /// <summary>원인 화면의 설명서 링크 — 읽기 시작을 알리고(자동 진행 멈춤), 최상위를 내린 뒤 기본 브라우저로 연다(IL2CPP — Application.OpenURL).</summary>
        private void OpenLink(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            UserReading?.Invoke();
            ExternalOpening?.Invoke();
            Application.OpenURL(url.Trim());
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroView.cs` — `DefaultRetryLabel` 근처:

바꾸기 전:
```csharp
            statusText.text = status;
        }

        private const string DefaultRetryLabel = "재시도";   // loc-key

        /// <summary>왼쪽 버튼(재시도/지금 업데이트)을 켜고 끈다 — 버튼 행은 가운데 정렬 가로 배치라 숨기면 남은 버튼이 가운데로 온다.</summary>
```
바꾼 뒤:
```csharp
            statusText.text = status;
        }

        /// <summary>왼쪽 버튼(재시도/지금 업데이트)을 켜고 끈다 — 버튼 행은 가운데 정렬 가로 배치라 숨기면 남은 버튼이 가운데로 온다.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroView.cs` — `DimDanger` 근처:

바꾸기 전:
```csharp
            if (t != null) t.text = label;
        }
```
바꾼 뒤:
```csharp
            if (t != null) t.text = label;
        }

        /// <summary>실패 화면 바 색 — 위험색을 반쯤.</summary>
        private static Color DimDanger()
        {
            var dim = UiTheme.Danger;
            dim.a = 0.55f;
            return dim;
        }

        // ── 원인 화면 묶음 ──
        /// <summary>제목(굵게 — 실패면 위험색, 켜는 중이면 본문색)과 본문(82% 크기)을 상태 글 칸에 쓴다. 주소 같은 글은 리치 텍스트로 읽히지 않게 감싼다.</summary>
        private void RenderCauseText()
        {
            string color = ColorUtility.ToHtmlStringRGB(_causeWaiting ? UiTheme.TextPrimary : UiTheme.Danger);
            statusText.text = "<b><color=#" + color + ">" + Plain(_causeTitle) + "</color></b>"
                + (_causeBody.Length > 0 ? "\n<size=82%>" + Plain(_causeBody) + "</size>" : "");
        }

        /// <summary>리치 텍스트로 읽히지 않는 글 — 사용자가 넣은 주소에 꺾쇠가 있어도 그대로 보인다.</summary>
        private static string Plain(string s) => "<noparse>" + (s ?? "").Replace("</noparse>", "</ noparse>") + "</noparse>";

        /// <summary>상태 글을 글 높이만큼 늘리고(위 끝은 씬 자리) 버튼 행과 묶음을 그 아래로 내린다.</summary>
        private void LayoutCause()
        {
            var srt = statusText.rectTransform;
            float width = _statusBaseSize.x;
            float top = _statusBasePos.y + _statusBaseSize.y * 0.5f;
            float h = Mathf.Max(_statusBaseSize.y, Mathf.Ceil(statusText.GetPreferredValues(statusText.text, width, 0f).y) + 4f);
            srt.sizeDelta = new Vector2(width, h);
            srt.anchoredPosition = new Vector2(_statusBasePos.x, top - h * 0.5f);
            var rowRt = (RectTransform)buttonRow.transform;
            float rowTop = top - h - CauseGap;
            rowRt.anchoredPosition = new Vector2(_rowBasePos.x, rowTop - rowRt.sizeDelta.y * 0.5f);
            if (_stack != null) _stack.anchoredPosition = new Vector2(_rowBasePos.x, rowTop - rowRt.sizeDelta.y - StackGap);
        }

        /// <summary>씬 자리(상태 글·버튼 행)를 처음 한 번 기억한다.</summary>
        private void SaveBaseLayout()
        {
            if (_baseSaved) return;
            _baseSaved = true;
            _statusBasePos = statusText.rectTransform.anchoredPosition;
            _statusBaseSize = statusText.rectTransform.sizeDelta;
            _rowBasePos = ((RectTransform)buttonRow.transform).anchoredPosition;
        }

        /// <summary>원인 화면이 바꾼 자리를 씬 값으로 되돌리고 묶음을 숨긴다 — 다른 화면 공통 첫머리.</summary>
        private void RestoreBaseLayout()
        {
            if (_stack != null && _stack.gameObject.activeSelf) _stack.gameObject.SetActive(false);
            if (!_baseSaved) return;
            statusText.rectTransform.anchoredPosition = _statusBasePos;
            statusText.rectTransform.sizeDelta = _statusBaseSize;
            ((RectTransform)buttonRow.transform).anchoredPosition = _rowBasePos;
        }

        /// <summary>
        /// 원인 화면 묶음을 처음 쓸 때 만든다 — 상태 글의 부모(IntroRoot) 아래 위 끝 기준 세로 묶음: [원인별 버튼 · 설명서 링크] 한 줄, 관리 패널이 꺼져 있다는 줄과
        /// 그 링크, '▸ 자세히'(DetailToggle — 진행 바와 같은 폭), 맨 아래 안내. 버튼은 [서버 없이 시작](고스트)을 복제한다(링크는 판을 투명하게, 글을 강조색으로).
        /// 원본 버튼이 없으면 false(원인 화면은 글과 버튼 행만으로도 된다).
        /// </summary>
        private bool EnsureCauseStack()
        {
            if (_stack != null) return true;
            if (continueButton == null || statusText == null) return false;
            var go = new GameObject(CauseStackName, typeof(RectTransform));
            _stack = (RectTransform)go.transform;
            _stack.SetParent(statusText.rectTransform.parent, false);
            _stack.anchorMin = _stack.anchorMax = new Vector2(0.5f, 0.5f);
            _stack.pivot = new Vector2(0.5f, 1f);
            _stack.sizeDelta = new Vector2(CauseStackWidth, 0f);
            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.spacing = StackSpacing;
            layout.childControlWidth = true;    // 폭 = 줄의 원하는 폭(묶음 폭까지) — 글은 그 폭에서 줄을 바꾼다
            layout.childControlHeight = true;   // 높이 = 줄의 원하는 높이(버튼 56 — LayoutElement, 글·'▸ 자세히'는 글 높이) — 펼친 자세히가 아래 안내를 밀어낸다
                                                // (줄마다 ContentSizeFitter로 두면 묶음이 옛 높이로 자리를 정해 펼친 글이 안내 줄과 겹쳤다 — C3 실빌드)
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            go.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _actionRow = NewRow("ActionRow", _stack, CauseButtonHeight);
            _causeButton = CloneButton("CauseActionButton", _actionRow, false, out _causeLabel);
            _causeButton.onClick.AddListener(() => { UserReading?.Invoke(); CauseActionPressed?.Invoke(); });
            _linkButton = CloneButton("CauseLinkButton", _actionRow, true, out _linkLabel);
            _linkButton.onClick.AddListener(() => OpenLink(_linkUrl));

            _noteText = NewText("PanelNote", _stack, CauseSmallFont, UiTheme.TextSecondary);
            _noteLinkButton = CloneButton("PanelNoteLink", _stack, true, out _noteLinkLabel);
            _noteLinkButton.onClick.AddListener(() => OpenLink(_noteLinkUrl));

            _detail = DetailToggle.Create(_stack, statusText, "CauseDetail", CauseSmallFont);
            if (_detail != null)
            {
                var le = _detail.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = barTrack != null ? barTrack.sizeDelta.x : 640f;   // 진행 바와 같은 폭 — 머리 줄이 바의 왼쪽 끝에 맞는다
                le.flexibleWidth = 0f;   // DetailToggle 안쪽 세로 묶음의 늘이기(1)가 새어 묶음 폭(900)으로 늘지 않게
                _detail.ExpandedChanged += on => { if (on) UserReading?.Invoke(); };
                _stackButtons.AddRange(_detail.GetComponentsInChildren<Button>(true));
            }

            _footnote = NewText("Footnote", _stack, CauseSmallFont, UiTheme.TextSecondary);
            _stackButtons.Add(_causeButton);
            _stackButtons.Add(_linkButton);
            _stackButtons.Add(_noteLinkButton);
            go.SetActive(false);
            return true;
        }

        /// <summary>가운데 정렬 가로 줄(높이 height) — 원인별 버튼과 링크를 나란히.</summary>
        private static RectTransform NewRow(string name, Transform parent, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = new Vector2(0f, height);
            var row = go.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleCenter;
            row.spacing = 24f;
            row.childControlWidth = false;
            row.childControlHeight = false;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            return rt;
        }

        /// <summary>[서버 없이 시작]을 복제한 버튼(복제로 딸려 온 onClick은 버린다). link면 판을 투명하게(누르는 자리만)·글을 강조색으로. 처음엔 숨김.</summary>
        private Button CloneButton(string name, Transform parent, bool link, out TMP_Text label)
        {
            var go = Instantiate(continueButton.gameObject, parent, false);
            go.name = name;
            var button = go.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            label = go.GetComponentInChildren<TMP_Text>(true);
            var size = go.AddComponent<LayoutElement>();   // 묶음에 바로 놓인 버튼(관리 패널 꺼짐 줄의 링크)의 크기 — 폭은 SetButton이 글에 맞춘다
            size.preferredHeight = CauseButtonHeight;
            size.flexibleWidth = 0f;
            size.flexibleHeight = 0f;
            if (link)
            {
                var plate = go.GetComponent<Image>();
                if (plate != null) plate.color = Color.clear;
                if (label != null) label.color = UiTheme.Accent;
            }
            go.SetActive(false);
            return button;
        }

        /// <summary>묶음 안 글 한 줄(가운데 정렬, 묶음 폭에서 줄 바꿈, 높이는 묶음이 글 높이로 정한다). 처음엔 숨김.</summary>
        private TMP_Text NewText(string name, Transform parent, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = statusText.font;
            t.fontSharedMaterial = statusText.fontSharedMaterial;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.richText = false;
            t.raycastTarget = false;
            go.SetActive(false);
            return t;
        }

        /// <summary>버튼 글을 쓰고 폭을 글에 맞춘다(최소 minWidth) — 글이 비면 숨긴다.</summary>
        private static void SetButton(Button button, TMP_Text label, string text, float minWidth, float pad)
        {
            if (button == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (show && label != null)
            {
                label.text = text;
                float w = Mathf.Max(minWidth, Mathf.Ceil(label.GetPreferredValues(text).x) + pad);
                ((RectTransform)button.transform).sizeDelta = new Vector2(w, CauseButtonHeight);
                var size = button.GetComponent<LayoutElement>();
                if (size != null) size.preferredWidth = w;   // 묶음(세로)이 폭을 정할 때도 같은 폭
            }
            if (button.gameObject.activeSelf != show) button.gameObject.SetActive(show);
        }

        /// <summary>글을 쓰고 보인다 — 비면 숨긴다.</summary>
        private static void SetText(TMP_Text t, string text)
        {
            if (t == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (show) t.text = text;
            if (t.gameObject.activeSelf != show) t.gameObject.SetActive(show);
        }

        /// <summary>원인별 버튼·링크가 둘 다 없으면 그 줄째 숨긴다(빈 줄이 자리를 차지하지 않게).</summary>
        private void SyncActionRow()
        {
            bool any = (_causeButton != null && _causeButton.gameObject.activeSelf) || (_linkButton != null && _linkButton.gameObject.activeSelf);
            if (_actionRow != null && _actionRow.gameObject.activeSelf != any) _actionRow.gameObject.SetActive(any);
        }

        /// <summary>관리 패널이 꺼져 있다는 줄과 그 링크를 숨긴다.</summary>
        private void HidePanelNote()
        {
            SetText(_noteText, "");
            SetButton(_noteLinkButton, _noteLinkLabel, "", 0f, LinkPad);
        }
```

- [ ] **Step 6: 흐름 — 원인 판정·켜는 중 기다리기·자동 진행 멈춤·원인별 버튼·넘겨주기·검사 인자(`IntroFlowController`)**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «// → VAD 확보 → MainScene 순으로 진행한다. 화면은 In»:

바꾸기 전:
```csharp
// → VAD 확보 → MainScene 순으로 진행한다. 화면은 IntroView, 판정·문구는 IntroFlowModel/UpdateFlowModel,
// 네트워크·파일은 UpdateChecker/FileDownloadService에 위임한다. 인트로 씬에 베이크된 유일한 로직 컴포넌트.
// 서버가 준비 중(503 warming_up)이면 2초 간격으로 최대 180초 기다리고(그 사이 일시 실패는 연속 2회까지 참는다 — 대기 화면의 [그래도 시작]으로
// 건너뛸 수 있다, K3 후속), 서버 실패 화면은 30초 뒤 자동으로 "그래도 시작"한다(D21). 질문 화면의 [변경 내용 보기]를 누르면 답할 때까지 창 최상위를 내린다(브라우저가 위에 보이게).
// 인트로 동안 버튼 밖은 클릭 투과다 — 포인터가 버튼 위일 때만 창이 클릭을 받는다(Update의 클릭 게이트).
// 설정을 읽자마자 그래픽 설정의 프레임 상한(수직 동기·목표 fps)을 적용한다 — 메인 씬 전에는 그래픽 탭 적용이 없다(K4 검토).
// EN: MonoBehaviour that drives the intro scene as one coroutine (settings → update check → server health → VAD → MainScene).
//     Rendering goes through IntroView; decisions live in IntroFlowModel/UpdateFlowModel; I/O in UpdateChecker/FileDownloadService.
//     Waits for a warming-up server, auto-continues the server failure screen, and keeps the window click-through outside the buttons;
//     drops HWND_TOPMOST while the release notes opened from a prompt are being read.
// ──────────────────────────────────────────────────────────────────────────────
```
바꾼 뒤:
```csharp
// → VAD 확보 → MainScene 순으로 진행한다. 화면은 IntroView, 판정·문구는 IntroFlowModel/UpdateFlowModel/ServerCauseModel,
// 네트워크·파일은 UpdateChecker/FileDownloadService, 관리 패널 찾기·열기는 Server/ControlPanelFinder에 위임한다. 인트로 씬에 베이크된 유일한 로직 컴포넌트.
// 서버에 붙지 못하면 원인을 가려(스펙 2026-10-16 character-app-ui §8 — 서버 주소가 이 컴퓨터인가 × /health 결과 × 이 컴퓨터면 관리 패널 상태, 캐릭터 앱 C3)
// 원인 화면을 띄운다: 제목·할 일, [다시 시도] [서버 없이 시작 (30초)], 원인별 버튼 하나, 설명서 링크, '▸ 자세히', 맨 아래 안내. 원인별 버튼·링크·'▸ 자세히'를
// 누르면 30초 자동 진행을 멈춘다(D21의 자동 진행은 유지). [서버 주소 바꾸기]·[접속 코드 넣기]는 서버 없이 시작하고 메인 화면이 설정 창 '서버 연결' 탭의 그 칸을
// 연다(RuntimeState.PendingSettingsHandoff), [관리 패널 열기]는 창 제목 → 포트 → 브라우저로 켜진 관리 패널을 앞으로 가져온다(아무것도 실행하지 않는다).
// 서버를 켜는 중(503 준비 중, 또는 관리 패널이 '켜는 중')이면 2초 간격으로 /health, 이 컴퓨터면 5초 간격으로 관리 패널 상태를 다시 보며 최대 180초 기다린다
// (그 사이 일시 실패는 연속 2회까지 참고, 패널이 '켜는 중'이면 연결 실패를 세지 않는다 — 넘기면 원인 화면 L5 가).
// 질문 화면의 [변경 내용 보기]·원인 화면의 링크·[관리 패널 열기]는 다른 창을 띄우기 전에 창 최상위를 내린다(답하거나 화면을 떠나면 되돌린다).
// 인트로 동안 버튼 밖은 클릭 투과다 — 포인터가 버튼 위일 때만 창이 클릭을 받는다(Update의 클릭 게이트).
// 설정을 읽자마자 그래픽 설정의 프레임 상한(수직 동기·목표 fps)을 적용한다 — 메인 씬 전에는 그래픽 탭 적용이 없다(K4 검토).
// 검사 인자(그 실행에서만): -uitextdump(원인 화면마다 "intro/<원인>"으로 보이는 글을 모은다), -introaction address|code|details(첫 원인 화면에서 대신 누른다),
// -panelports(관리 패널을 찾을 포트 — ControlPanelFinder). 그때 "[IntroDump] intro/<원인> shown rect=x0,y0,x1,y1" 로그를 남긴다(무인 캡처).
// EN: MonoBehaviour that drives the intro scene as one coroutine (settings → update check → server health → VAD → MainScene).
//     Rendering goes through IntroView; decisions live in IntroFlowModel/UpdateFlowModel/ServerCauseModel; I/O in UpdateChecker/
//     FileDownloadService/ControlPanelFinder. A failed server check shows a cause screen (cause button, manual link, Details), the
//     30 s auto-continue pauses while the user reads, and "change address"/"enter access code" hand off to the main scene's settings.
// ──────────────────────────────────────────────────────────────────────────────
using System;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «using OpenMascotAI.GUI.SettingsUi;»:

바꾸기 전:
```csharp
using OpenMascotAI.GUI.SettingsUi;

using OpenMascotAI.Windows.Display;
namespace OpenMascotAI.Intro
{
    /// <summary>인트로 오케스트레이터 — 체크 단계를 순서대로 실행하는 코루틴 1개를 소유한다.
    /// 흐름: 페이드인 → 설정 로드(앱 폴더 쓰기 가능 확인) → 업데이트 확인(새 버전이면 묻고, 동의 시 내려받아 적용 모드로 재기동)
    /// → 서버 /health(준비 중이면 기다림) → VAD 확보(없음/손상 시 자동 다운로드, 앱 폴더에 못 쓰면 사용자 폴더) → 페이드아웃 → MainScene.
    /// 실패 시 멈춰서 [재시도]/[그래도 시작]을 기다린다 — 서버 실패만 30초 뒤 자동으로 [그래도 시작](메인 씬이 어차피 다시 접속한다).
    /// 문구·전이는 IntroFlowModel, 다운로드는 FileDownloadService에 위임.</summary>
    public class IntroFlowController : MonoBehaviour
```
바꾼 뒤:
```csharp
using OpenMascotAI.GUI.SettingsUi;
using OpenMascotAI.GUI.Localize;
using OpenMascotAI.Layout;
using OpenMascotAI.Server.Protocol;

using OpenMascotAI.Windows.Display;
namespace OpenMascotAI.Intro
{
    /// <summary>인트로 오케스트레이터 — 체크 단계를 순서대로 실행하는 코루틴 1개를 소유한다.
    /// 흐름: 페이드인 → 설정 로드(앱 폴더 쓰기 가능 확인) → 업데이트 확인(새 버전이면 묻고, 동의 시 내려받아 적용 모드로 재기동)
    /// → 서버 /health(켜는 중이면 기다림, 붙지 못하면 원인 화면) → VAD 확보(없음/손상 시 자동 다운로드, 앱 폴더에 못 쓰면 사용자 폴더) → 페이드아웃 → MainScene.
    /// 실패 시 멈춰서 [다시 시도]/[… 없이 시작]을 기다린다 — 서버 실패만 30초 뒤 자동으로 [서버 없이 시작](메인 씬이 어차피 다시 접속한다, 읽는 중이면 멈춘다).
    /// 문구·전이는 IntroFlowModel·ServerCauseModel, 다운로드는 FileDownloadService에 위임.</summary>
    public class IntroFlowController : MonoBehaviour
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — `Decision` 근처:

바꾸기 전:
```csharp
        /// <summary>실패/질문 화면에서 사용자가 누른 버튼 — Retry는 왼쪽(재시도/지금 업데이트), Continue는 오른쪽(그래도 시작/나중에).</summary>
        private enum Decision { None, Retry, Continue }
        private Decision _decision;   // 버튼 리스너가 쓰고 Run 코루틴이 WaitUntil로 읽는다

        /// <summary>한 단계의 결과 — 실패면 실패 종류(문구·자동 진행 여부)와 다운로드·업데이트 실패 사유(A8 #17).</summary>
```
바꾼 뒤:
```csharp
        /// <summary>실패/질문 화면에서 사용자가 누른 버튼 — Retry는 왼쪽(다시 시도/지금 업데이트), Continue는 오른쪽(… 없이 시작/나중에).
        /// 원인 화면의 [서버 주소 바꾸기]·[접속 코드 넣기]도 Continue다(넘겨줄 칸을 RuntimeState에 남긴 뒤).</summary>
        private enum Decision { None, Retry, Continue }
        private Decision _decision;   // 버튼 리스너가 쓰고 Run 코루틴이 WaitUntil로 읽는다

        /// <summary>한 단계의 결과 — 실패면 실패 종류(문구·자동 진행 여부)와 다운로드·업데이트 실패 사유(A8 #17), 서버 실패면 원인과 그 근거(스펙 §8).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — `Success` 근처:

바꾸기 전:
```csharp
            /// <summary>성공 결과.</summary>
            public static StepOutcome Success() => new StepOutcome();
            /// <summary>실패 결과.</summary>
            public static StepOutcome Fail(IntroFailure failure, DownloadFailureKind kind = DownloadFailureKind.None)
                => new StepOutcome { Ok = false, Failure = failure, Kind = kind };
        }

        /// <summary>서버 헬스체크 선행 결과 — UpdateCheck 단계 시작 시 함께 띄우고 ServerHealth 단계가 소비한다(서로 독립).
        /// UpdateCheck를 재시도하면 Begin()으로 세대가 바뀌어 이전 검사의 늦은 결과는 버려진다(순차 실행과 같은 '업데이트 뒤의 최신 상태').</summary>
        private readonly PrefetchSlot<ServerHealthStatus> _healthPrefetch = new PrefetchSlot<ServerHealthStatus>();

        /// <summary>클릭 투과 게이트가 동작 중인가 — 페이드인 뒤부터(그 전에는 창 스타일을 건드리지 않는다).</summary>
        private bool _clickGateActive;

        /// <summary>창 최상위 판정 — [변경 내용 보기]를 누르면 내리고, 질문에 답하면 되돌린다(K3 검토).</summary>
        private readonly IntroTopmostRule _topmost = new IntroTopmostRule();

        /// <summary>두 버튼을 _decision 갱신에 결선하고, [변경 내용 보기] 직전 알림을 받는다.</summary>
        private void Awake()
        {
            // 버튼 배선은 코드에서 — 퍼시스턴트 리스너 베이크 금지 (5차 공사 원칙)
            view.RetryButton.onClick.AddListener(() => _decision = Decision.Retry);
            view.ContinueButton.onClick.AddListener(() => _decision = Decision.Continue);
            view.NotesOpening += OnNotesOpening;
        }

        /// <summary>[변경 내용 보기] 알림을 푼다(씬 전환으로 둘 다 사라지지만 짝을 맞춘다).</summary>
        private void OnDestroy()
        {
            if (view != null) view.NotesOpening -= OnNotesOpening;
        }

        /// <summary>[변경 내용 보기]로 브라우저를 열기 직전 — 최상위를 내려 브라우저가 인트로(최상위 전체 화면·어둠막) 위에 보이게 한다.</summary>
        private void OnNotesOpening()
        {
            if (_topmost.OnNotesOpened()) ApplyTopmost();
        }

        /// <summary>질문에 답한 뒤 — 내려 둔 최상위를 되돌린다(내린 적 없으면 아무것도 안 한다).</summary>
```
바꾼 뒤:
```csharp
            /// <summary>서버 실패의 원인(원인 화면 — 서버를 켜는 중 화면이면 Starting).</summary>
            public ServerCause Cause;
            /// <summary>서버 주소가 이 컴퓨터인가.</summary>
            public bool IsLocal;
            /// <summary>마지막 /health 결과(원문은 '▸ 자세히').</summary>
            public HealthProbe Probe;
            /// <summary>관리 패널을 찾은 결과(찾지 않았으면 NotSearched)와 그 주소.</summary>
            public PanelFinding Panel = PanelFinding.NotSearched;
            /// <summary>찾은 관리 패널 주소(못 찾았으면 null).</summary>
            public string PanelUrl;
            /// <summary>성공 결과.</summary>
            public static StepOutcome Success() => new StepOutcome();
            /// <summary>실패 결과.</summary>
            public static StepOutcome Fail(IntroFailure failure, DownloadFailureKind kind = DownloadFailureKind.None)
                => new StepOutcome { Ok = false, Failure = failure, Kind = kind };
            /// <summary>서버 실패 결과 — 원인과 근거.</summary>
            public static StepOutcome ServerFail(ServerCause cause, bool isLocal, HealthProbe probe, PanelLocateResult panel)
                => new StepOutcome
                {
                    Ok = false, Failure = IntroFailure.Server, Cause = cause, IsLocal = isLocal, Probe = probe,
                    Panel = panel != null ? panel.Finding : PanelFinding.NotSearched, PanelUrl = panel?.Url,
                };
        }

        /// <summary>서버 헬스체크 선행 결과 — UpdateCheck 단계 시작 시 함께 띄우고 ServerHealth 단계가 소비한다(서로 독립).
        /// UpdateCheck를 재시도하면 Begin()으로 세대가 바뀌어 이전 검사의 늦은 결과는 버려진다(순차 실행과 같은 '업데이트 뒤의 최신 상태').</summary>
        private readonly PrefetchSlot<HealthProbe> _healthPrefetch = new PrefetchSlot<HealthProbe>();

        /// <summary>클릭 투과 게이트가 동작 중인가 — 페이드인 뒤부터(그 전에는 창 스타일을 건드리지 않는다).</summary>
        private bool _clickGateActive;

        /// <summary>창 최상위 판정 — [변경 내용 보기]·원인 화면의 링크·[관리 패널 열기]를 누르면 내리고, 답하거나 화면을 떠나면 되돌린다(K3 검토).</summary>
        private readonly IntroTopmostRule _topmost = new IntroTopmostRule();

        /// <summary>지금 보이는 원인 화면(없으면 null) — 원인별 버튼이 무엇을 할지 정한다.</summary>
        private StepOutcome _screen;
        /// <summary>원인 화면의 30초 자동 진행을 멈췄는가(원인별 버튼·링크·'▸ 자세히' — 스펙 §8-3). 화면마다 처음엔 false.</summary>
        private bool _autoContinuePaused;
        /// <summary>원인 화면 일련번호 — 늦게 깬 검사용 코루틴이 바뀐 화면을 건드리지 않게.</summary>
        private int _screenSerial;
        /// <summary>검사 인자 -introaction — 그 실행의 첫 원인 화면에서 한 번 대신 누른다.</summary>
        private static readonly IntroDebugAction DebugAction = UiDebugArgs.IntroAction(Environment.GetCommandLineArgs());
        private bool _introActionDone;

        /// <summary>두 버튼을 _decision 갱신에 결선하고, 다른 창을 띄우기 직전 알림·원인 화면 알림을 받는다.</summary>
        private void Awake()
        {
            // 버튼 배선은 코드에서 — 퍼시스턴트 리스너 베이크 금지 (5차 공사 원칙)
            view.RetryButton.onClick.AddListener(() => _decision = Decision.Retry);
            view.ContinueButton.onClick.AddListener(() => _decision = Decision.Continue);
            view.ExternalOpening += OnExternalOpening;
            view.CauseActionPressed += OnCauseAction;
            view.UserReading += PauseAutoContinue;
        }

        /// <summary>화면 알림을 푼다(씬 전환으로 둘 다 사라지지만 짝을 맞춘다).</summary>
        private void OnDestroy()
        {
            if (view == null) return;
            view.ExternalOpening -= OnExternalOpening;
            view.CauseActionPressed -= OnCauseAction;
            view.UserReading -= PauseAutoContinue;
        }

        /// <summary>[변경 내용 보기]·설명서 링크로 브라우저를 열기 직전 — 최상위를 내려 브라우저가 인트로(최상위 전체 화면·어둠막) 위에 보이게 한다.</summary>
        private void OnExternalOpening() => LowerTopmost();

        /// <summary>다른 창(브라우저·관리 패널 창)을 띄우기 직전에 최상위를 내린다(이미 내렸으면 아무것도 안 한다).</summary>
        private void LowerTopmost()
        {
            if (_topmost.OnNotesOpened()) ApplyTopmost();
        }

        /// <summary>질문에 답했거나 원인 화면을 떠난 뒤 — 내려 둔 최상위를 되돌린다(내린 적 없으면 아무것도 안 한다).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «/// 클릭 투과 게이트(D21) — 포인터가 버튼(실패·질문 화면의 버»:

바꾸기 전:
```csharp
        /// 클릭 투과 게이트(D21) — 포인터가 버튼(실패·질문 화면의 버튼 행, [변경 내용 보기]) 위일 때만 창이 클릭을 받고, 그 밖은 바탕화면으로 지나간다.
        /// 전에는 인트로 동안 창이 그 모니터의 클릭을 전부 가로채, 서버를 기다리며 실패 화면에 멈추면 화면 전체가 막혔다. 바뀔 때만 창 스타일을 고친다.
```
바꾼 뒤:
```csharp
        /// 클릭 투과 게이트(D21) — 포인터가 버튼(실패·질문 화면의 버튼 행, [변경 내용 보기], 원인 화면의 버튼과 '▸ 자세히') 위일 때만 창이 클릭을 받고, 그 밖은
        /// 바탕화면으로 지나간다. 전에는 인트로 동안 창이 그 모니터의 클릭을 전부 가로채, 서버를 기다리며 실패 화면에 멈추면 화면 전체가 막혔다. 바뀔 때만 창 스타일을 고친다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «/// <summary>인트로 본 흐름 — 언어 적용·페이드인 뒤 Int»:

바꾸기 전:
```csharp
        /// <summary>인트로 본 흐름 — 언어 적용·페이드인 뒤 IntroStep을 Done까지 돌린다. 단계가 실패하면 사유별 실패 화면을 띄우고
        /// [재시도](같은 단계 재실행) 또는 [그래도 시작](다음 단계로)을 기다린다(서버 실패는 30초 뒤 자동 [그래도 시작]). 끝나면 페이드아웃 후 MainScene을 비동기 로드.
        /// 업데이트를 적용하는 경우 RunUpdateCheck 안에서 프로세스가 종료되므로 여기로 돌아오지 않는다.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>인트로 본 흐름 — 언어 적용·페이드인 뒤 IntroStep을 Done까지 돌린다. 단계가 실패하면 실패 화면(서버는 원인 화면)을 띄우고
        /// [다시 시도](같은 단계 재실행) 또는 [… 없이 시작](다음 단계로)을 기다린다(서버 실패는 30초 뒤 자동 [서버 없이 시작] — 읽는 중이면 멈춘다).
        /// 끝나면 페이드아웃 후 MainScene을 비동기 로드. 업데이트를 적용하는 경우 RunUpdateCheck 안에서 프로세스가 종료되므로 여기로 돌아오지 않는다.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «view.ShowFailure(IntroFlowModel.FailureT»:

바꾸기 전:
```csharp
                    view.ShowFailure(IntroFlowModel.FailureText(failure, outcome.Kind), continueLabel);
                    _decision = Decision.None;
                    // 접속 토큰 거부도 같다 — 토큰은 메인 씬의 설정 창 서버 탭에서 고치므로 실패 화면에 멈춰 있을 이유가 없다(보안 S2 2단계).
                    if (failure == IntroFailure.Server || failure == IntroFailure.ServerNotReady || failure == IntroFailure.AccessDenied)
                        yield return CountdownToContinue(continueLabel);   // D21 — 자동 실행 때 실패 화면에 멈춰 있지 않게
                    else
                        yield return new WaitUntil(() => _decision != Decision.None);
```
바꾼 뒤:
```csharp
                    _decision = Decision.None;
                    if (failure == IntroFailure.Server)
                    {
                        ShowCauseScreen(outcome, continueLabel, waiting: false);
                        yield return CountdownToContinue(continueLabel);   // D21 — 자동 실행 때 실패 화면에 멈춰 있지 않게(읽는 중이면 멈춘다)
                        _screen = null;
                        RestoreTopmostAfterPrompt();   // 링크·[관리 패널 열기]로 내렸으면 되돌린다
                    }
                    else
                    {
                        view.ShowFailure(IntroFlowModel.FailureText(failure, outcome.Kind), continueLabel);
                        yield return new WaitUntil(() => _decision != Decision.None);
                    }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «/// 서버 실패 화면의 자동 진행(D21) — 버튼을 누르지 않으면 A»:

바꾸기 전:
```csharp
        /// 서버 실패 화면의 자동 진행(D21) — 버튼을 누르지 않으면 AutoContinueSec 뒤 [그래도 시작]을 고른다. 남은 초를 [그래도 시작] 라벨에 붙여 보여 준다.
        /// 그 사이 버튼을 누르면 그 선택을 따른다. 메인 씬은 서버에 어차피 다시 접속하므로 기다려 봐야 얻는 것이 없다.
```
바꾼 뒤:
```csharp
        /// 서버 실패 화면의 자동 진행(D21) — 버튼을 누르지 않으면 AutoContinueSec 뒤 [서버 없이 시작]을 고른다. 남은 초를 그 버튼 라벨에 붙여 보여 준다.
        /// 그 사이 버튼을 누르면 그 선택을 따른다. 원인별 버튼·링크·'▸ 자세히'를 누르면 멈추고(스펙 §8-3 — 읽는 중에 넘어가지 않게) 남은 초를 지운다 —
        /// 그 뒤에는 [다시 시도]·[서버 없이 시작]으로 고른다. 메인 씬은 서버에 어차피 다시 접속하므로 기다려 봐야 얻는 것이 없다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «int remaining = Mathf.CeilToInt(until - »:

바꾸기 전:
```csharp
                int remaining = Mathf.CeilToInt(until - Time.realtimeSinceStartup);
                if (remaining <= 0)
                {
                    DebugLog.Verbose("[Intro] 서버 실패 화면 — 자동으로 그래도 시작");
```
바꾼 뒤:
```csharp
                if (_autoContinuePaused)
                {
                    if (shown != 0) { shown = 0; view.SetContinueLabel(continueLabel); }   // 멈췄다 — 남은 초를 지운다(0 = 멈춘 라벨을 보였다)
                    yield return null;
                    continue;
                }
                int remaining = Mathf.CeilToInt(until - Time.realtimeSinceStartup);
                if (remaining <= 0)
                {
                    DebugLog.Verbose("[Intro] 서버 실패 화면 — 자동으로 서버 없이 시작");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — `PauseAutoContinue` 근처:

바꾸기 전:
```csharp
            view.SetContinueLabel(continueLabel);
        }

        /// <summary>
```
바꾼 뒤:
```csharp
            view.SetContinueLabel(continueLabel);
        }

        /// <summary>원인 화면을 읽기 시작했다(원인별 버튼·링크·'▸ 자세히') — 30초 자동 진행을 멈춘다(처음 한 번만 로그).</summary>
        private void PauseAutoContinue()
        {
            if (_screen == null || _autoContinuePaused) return;
            _autoContinuePaused = true;
            DebugLog.Verbose("[Intro] 원인 화면을 읽는 중 — 자동 진행 멈춤");
        }

        /// <summary>
        /// 원인 화면(서버 실패·서버를 켜는 중)을 그린다 — 제목·본문·원인별 버튼·설명서 링크·'▸ 자세히'·맨 아래 안내(ServerCauseModel). 켜는 중이면 [다시 시도] 없이
        /// [서버 없이 시작]만. 검사 인자(-uitextdump·-introaction)가 있으면 잠시 뒤 글을 모으고 대신 누른다(AfterCauseShown).
        /// </summary>
        private void ShowCauseScreen(StepOutcome o, string continueLabel, bool waiting)
        {
            _screen = o;
            _autoContinuePaused = false;
            int serial = ++_screenSerial;
            var action = ServerCauseModel.ActionOf(o.Cause, o.IsLocal);
            var link = ServerCauseModel.LinkOf(o.Cause);
            view.ShowCause(new IntroCauseScreen
            {
                Title = waiting ? IntroFlowModel.WarmingUpText(0) : ServerCauseModel.Title(o.Cause, ServerAddress()),
                Body = ServerCauseModel.Body(o.Cause),
                Waiting = waiting,
                RetryLabel = IntroFlowModel.RetryLabel,
                ContinueLabel = continueLabel,
                ActionLabel = ServerCauseModel.ActionLabel(action),
                LinkLabel = ServerCauseModel.LinkLabel(link),
                LinkUrl = DocUrl(link),
                Detail = ServerCauseModel.Detail(o.Probe, o.Panel, o.PanelUrl),
                Footnote = ServerCauseModel.Footnote,
            });
            Debug.Log("[Intro] 원인 화면 — " + o.Cause + " (" + o.Probe.Status + (o.IsLocal ? ", 이 컴퓨터, 관리 패널 " + o.Panel : ", 다른 PC") + ")");
            if (UiTextDump.Enabled || DebugAction != IntroDebugAction.None) StartCoroutine(AfterCauseShown(serial, o.Cause.ToString(), action));
        }

        /// <summary>
        /// 검사 인자 — 원인 화면이 자리를 잡은 뒤(1초) "[IntroDump] intro/<원인> shown rect=…"를 남기고 -uitextdump면 보이는 글을 모은다. -introaction이 있으면 그 실행의
        /// 첫 원인 화면에서 한 번(그 줄을 남기고 1초 뒤 — 무인 캡처가 먼저 찍게): details는 '▸ 자세히'를 펼쳐(자동 진행이 멈춘다) 다시 남기고, address·code는 그 원인의
        /// 버튼이 같을 때만 대신 누른다(관리 패널 열기는 누르지 않는다).
        /// </summary>
        private IEnumerator AfterCauseShown(int serial, string where, CauseAction action)
        {
            yield return new WaitForSecondsRealtime(1f);
            if (serial != _screenSerial || _screen == null) yield break;
            Debug.Log("[IntroDump] intro/" + where + " shown rect=" + view.ContentScreenRect());
            if (UiTextDump.Enabled) UiTextDump.Collect("intro/" + where, view.Root);
            if (_introActionDone || DebugAction == IntroDebugAction.None) yield break;
            _introActionDone = true;
            yield return new WaitForSecondsRealtime(1f);   // 첫 그림(무인 캡처)이 찍힌 뒤에 누른다 — 바로 누르면 캡처에 다음 화면이 찍힌다
            if (serial != _screenSerial || _screen == null) yield break;
            if (DebugAction == IntroDebugAction.ExpandDetails)
            {
                view.ExpandDetails();
                yield return new WaitForSecondsRealtime(0.5f);
                if (serial != _screenSerial) yield break;
                Debug.Log("[IntroDump] intro/" + where + "+details shown rect=" + view.ContentScreenRect());
                if (UiTextDump.Enabled) UiTextDump.Collect("intro/" + where + "+details", view.Root);
            }
            else if ((DebugAction == IntroDebugAction.ChangeAddress && action == CauseAction.ChangeAddress)
                     || (DebugAction == IntroDebugAction.EnterAccessCode && action == CauseAction.EnterAccessCode))
            {
                Debug.Log("[Intro] -introaction " + DebugAction + " — 원인별 버튼을 대신 누른다");
                OnCauseAction();
            }
            else Debug.Log("[Intro] -introaction " + DebugAction + " — 이 원인 화면에는 그 버튼이 없다(" + where + ")");
        }

        /// <summary>
        /// 원인별 버튼(스펙 §8-2 맨 오른쪽 칸) — [관리 패널 열기]는 켜진 관리 패널을 찾아 앞으로(아무것도 실행하지 않는다, 못 찾으면 안내 줄), [서버 주소 바꾸기]·
        /// [접속 코드 넣기]는 서버 없이 시작하고 메인 화면에 그 칸을 넘긴다(§8-5).
        /// </summary>
        private void OnCauseAction()
        {
            if (_screen == null) return;
            switch (ServerCauseModel.ActionOf(_screen.Cause, _screen.IsLocal))
            {
                case CauseAction.OpenPanel:
                    if (!ControlPanelFinder.Busy) StartCoroutine(OpenPanelFromIntro());
                    break;
                case CauseAction.ChangeAddress:
                    Handoff(SettingsHandoff.ServerAddress);
                    break;
                case CauseAction.EnterAccessCode:
                    Handoff(SettingsHandoff.AccessCode);
                    break;
            }
        }

        /// <summary>[관리 패널 열기] — 다른 창을 띄우기 직전 최상위를 내리고(IntroTopmostRule) 창 제목 → 포트 → 브라우저로 연다. 창도 포트도 없으면 버튼 아래 안내 줄 + 켜는 방법 링크.</summary>
        private IEnumerator OpenPanelFromIntro()
        {
            PauseAutoContinue();
            yield return ControlPanelFinder.Open(LowerTopmost, outcome =>
            {
                if (outcome == PanelOpenOutcome.NotRunning && _screen != null)
                    view.ShowPanelNote(ServerCauseModel.PanelNotRunning, ServerCauseModel.LinkLabel(CauseLink.InstallServer), DocUrl(CauseLink.InstallServer));
            });
        }

        /// <summary>[서버 주소 바꾸기]·[접속 코드 넣기] — 넘겨줄 칸을 남기고 서버 없이 시작한다(메인 화면 설치가 끝나면 설정 창 '서버 연결' 탭의 그 칸을 연다).</summary>
        private void Handoff(SettingsHandoff target)
        {
            RuntimeState.PendingSettingsHandoff = target;
            Debug.Log("[Intro] 서버 없이 시작 — 메인 화면에서 설정 창 '서버 연결' 탭의 칸을 연다: " + target);
            _decision = Decision.Continue;
        }

        /// <summary>화면에 보일 서버 주소(설정 server.ip, 앞뒤 공백 없이 — 비었으면 "").</summary>
        private static string ServerAddress() => (S.Current.server.ip ?? "").Trim();

        /// <summary>서버 주소가 이 컴퓨터인가(빈 값·localhost·127.x·::1·0.0.0.0 — 스펙 §8-1).</summary>
        private static bool IsLocalServer() => ServerUrls.IsLoopbackHost(S.Current.server.ip);

        /// <summary>설명서 링크 주소(Layout/GuideSource.DocPageUrl — 지금 화면 언어). 링크가 없으면 "".</summary>
        private static string DocUrl(CauseLink link)
            => link == CauseLink.None ? "" : GuideSource.DocPageUrl(ServerCauseModel.LinkPage(link), Loc.Language);

        /// <summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «/// 지금 업데이트 뒤의 실패만 사유와 함께 실패 → 사유별 실패 화면»:

바꾸기 전:
```csharp
        /// 지금 업데이트 뒤의 실패만 사유와 함께 실패 → 사유별 실패 화면([재시도]=이 단계 재실행, [그래도 시작]=업데이트 없이 부팅).
```
바꾼 뒤:
```csharp
        /// 지금 업데이트 뒤의 실패만 사유와 함께 실패 → 사유별 실패 화면([다시 시도]=이 단계 재실행, [업데이트 없이 시작]=업데이트 없이 부팅).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — `WaitForServer` 근처:

바꾸기 전:
```csharp
            StartCoroutine(CheckServerHealth(status => _healthPrefetch.Complete(token, status)));
        }

        /// <summary>
        /// ServerHealth 단계(D21) — 첫 결과(선행 검사 또는 직접 검사)가 준비 중(503 warming_up)이면 "서버가 준비 중입니다… N초"를 띄우고
        /// HealthRetryIntervalSec 간격으로 다시 확인한다. 판정은 ServerWarmupWait — 그 사이 200이면 바로 진행, 일시 실패(시간 초과 등)는
        /// 연속 TransientFailureMax회까지 참고 계속 기다리며(K3 검토), 그보다 길게 실패하면 Server 실패, HealthWarmupMaxSec을 넘기면 ServerNotReady 실패
        /// (둘 다 실패 화면의 30초 자동 진행으로 이어진다). 첫 결과가 연결 실패면 서버가 없는 것이라 바로 Server 실패.
        /// 서버는 모델을 올리는 동안 503을 준다(실측 2.9~19.5초). 상태 문구는 보이는 초가 바뀔 때만 다시 만든다.
        /// </summary>
        private IEnumerator WaitForServer(System.Action<StepOutcome> onDone)
        {
            var status = ServerHealthStatus.Failed;
            yield return TakeOrCheckServerHealth(s => status = s);
            if (status == ServerHealthStatus.Ready) { onDone(StepOutcome.Success()); yield break; }
            // 접속 토큰 거부(401·429) — 서버가 꺼진 것과 따로 알린다(보안 S2 2단계). 다시 물어도 실패만 쌓이니 기다리지 않는다.
            if (IntroFlowModel.IsAccessProblem(status)) { onDone(StepOutcome.Fail(IntroFailure.AccessDenied)); yield break; }
            if (status != ServerHealthStatus.WarmingUp) { onDone(StepOutcome.Fail(IntroFailure.Server)); yield break; }

            var wait = new ServerWarmupWait();
            float start = Time.realtimeSinceStartup;
            wait.TakeSecondChange(0f, out _);
            // 대기 화면에 [그래도 시작] — 서버가 모델을 다 올리기를 기다리지 않고 메인 씬으로 간다(K3 후속, 메인 씬이 어차피 다시 접속한다).
            view.ShowWaiting(IntroFlowModel.WarmingUpText(0), IntroFlowModel.WarmingUpSkipLabel);
            _decision = Decision.None;
            while (true)
            {
                float next = Time.realtimeSinceStartup + IntroFlowModel.HealthRetryIntervalSec;
                while (Time.realtimeSinceStartup < next)
                {
                    if (_decision == Decision.Continue) { SkipWarmup(onDone); yield break; }
                    if (wait.TakeSecondChange(Time.realtimeSinceStartup - start, out int sec))
                        view.SetStatus(IntroFlowModel.WarmingUpText(sec));   // 멈춘 것이 아님을 초로 보인다
                    yield return null;
                }
                yield return CheckServerHealth(s => status = s);
                if (_decision == Decision.Continue) { SkipWarmup(onDone); yield break; }   // 확인하는 사이(최대 3초) 누른 것
                if (IntroFlowModel.IsAccessProblem(status)) { onDone(StepOutcome.Fail(IntroFailure.AccessDenied)); yield break; }
                switch (wait.Observe(status, Time.realtimeSinceStartup - start))
                {
                    case WarmupVerdict.Ready:
                        onDone(StepOutcome.Success()); yield break;
                    case WarmupVerdict.KeepWaiting:
                        if (status == ServerHealthStatus.Failed) DebugLog.Verbose("[Intro] 서버 준비 대기 중 일시 실패 — 계속 기다림");
                        break;
                    case WarmupVerdict.NotReady:
                        Debug.LogWarning($"[Intro] 서버가 {IntroFlowModel.HealthWarmupMaxSec:0}초 동안 준비 중 — 실패 화면으로");
                        onDone(StepOutcome.Fail(IntroFailure.ServerNotReady)); yield break;
                    default:
                        Debug.LogWarning($"[Intro] 서버 준비 대기 중 {ServerWarmupWait.TransientFailureMax + 1}회 연속 실패 — 실패 화면으로");
                        onDone(StepOutcome.Fail(IntroFailure.Server)); yield break;
                }
            }
        }

        /// <summary>서버 준비 대기를 사용자가 건너뛰었다([그래도 시작]) — 다음 단계로 간다(실패 화면의 [그래도 시작]과 같은 결과).</summary>
        private static void SkipWarmup(System.Action<StepOutcome> onDone)
        {
            DebugLog.Verbose("[Intro] 서버 준비를 기다리지 않고 시작(사용자 선택)");
            onDone(StepOutcome.Success());
        }

        /// <summary>선행 결과가 있으면(또는 곧 오면) 그것을 쓰고, 없으면(이 단계 [재시도] 등) 직접 검사한다.
        /// 선행 코루틴이 어떤 이유로 죽어 영영 안 오면 요청 타임아웃+여유 뒤 직접 검사로 폴백 — 인트로가 멈추지 않게.</summary>
        private IEnumerator TakeOrCheckServerHealth(System.Action<ServerHealthStatus> onDone)
        {
            if (_healthPrefetch.IsPending)
            {
                float deadline = Time.realtimeSinceStartup + HealthTimeoutSec + 2f;
                while (_healthPrefetch.IsPending && Time.realtimeSinceStartup < deadline) yield return null;
                // 만료 — 선행 검사를 버린다(세대 무효화). 그래야 이 뒤에 늦게 도착한 결과가 슬롯에 남아 다음 [재시도]의 TryTake로 소비되지 않는다.
                if (_healthPrefetch.IsPending) _healthPrefetch.Discard();
            }
            if (_healthPrefetch.TryTake(out var prefetched)) { onDone(prefetched); yield break; }
            yield return CheckServerHealth(onDone);
        }

        /// <summary>서버 /health 1회 — 구 CheckServerHealth+IntroHealthCheck(같은 URL 중복 2회)를 통합. 결과는 준비됨/준비 중(503 warming_up)/실패로 나눈다(D21).</summary>
        private IEnumerator CheckServerHealth(System.Action<ServerHealthStatus> onDone)
        {
            string url = IntroFlowModel.HealthUrl(S.Current.server.ip, S.Current.server.port);
```
바꾼 뒤:
```csharp
            StartCoroutine(CheckServerHealth(probe => _healthPrefetch.Complete(token, probe)));
        }

        /// <summary>
        /// ServerHealth 단계(D21, 스펙 §8) — 첫 결과(선행 검사 또는 직접 검사)가 200이면 진행. 아니면 이 컴퓨터이고 응답이 없을 때만 관리 패널을 찾아(ControlPanelFinder,
        /// 읽기만) 원인을 가른다(ServerCauseModel.Decide). 원인이 '서버를 켜는 중'(503 준비 중, 또는 관리 패널이 '켜는 중')이면 기다리고(WaitWhileStarting),
        /// 그 밖이면 그 원인의 원인 화면으로(실패 화면의 30초 자동 진행으로 이어진다).
        /// </summary>
        private IEnumerator WaitForServer(System.Action<StepOutcome> onDone)
        {
            var probe = default(HealthProbe);
            yield return TakeOrCheckServerHealth(p => probe = p);
            if (probe.Status == ServerHealthStatus.Ready) { onDone(StepOutcome.Success()); yield break; }
            bool local = IsLocalServer();
            PanelLocateResult panel = null;
            if (local && IntroFlowModel.IsTransportFailure(probe.Status)) yield return ControlPanelFinder.Locate(r => panel = r);
            var cause = ServerCauseModel.Decide(local, probe.Status, panel != null ? panel.Finding : PanelFinding.NotSearched);
            if (!ServerCauseModel.IsWaiting(cause)) { onDone(StepOutcome.ServerFail(cause, local, probe, panel)); yield break; }
            yield return WaitWhileStarting(local, probe, panel, onDone);
        }

        /// <summary>
        /// 서버를 켜는 중(원인 화면 L3) — "서버를 켜는 중이에요… N초" + [서버 없이 시작](+ 이 컴퓨터면 [관리 패널 열기])을 띄우고 HealthRetryIntervalSec 간격으로 /health를,
        /// 이 컴퓨터면 PanelRecheckSec 간격으로 관리 패널 상태를 다시 본다. 판정은 ServerWarmupWait — 200이면 바로 진행, 일시 실패는 연속 TransientFailureMax회까지 참고
        /// (패널이 '켜는 중'이면 연결 실패를 세지 않는다 — 서버가 포트를 열기 전), 그보다 길게 실패하면 그때의 원인 화면, HealthWarmupMaxSec을 넘기면 L5 가.
        /// 서버는 모델을 올리는 동안 503을 준다(실측 2.9~19.5초). 제목은 보이는 초가 바뀔 때만 다시 쓴다.
        /// </summary>
        private IEnumerator WaitWhileStarting(bool local, HealthProbe probe, PanelLocateResult panel, System.Action<StepOutcome> onDone)
        {
            var wait = new ServerWarmupWait();
            float start = Time.realtimeSinceStartup;
            float nextPanel = start + IntroFlowModel.PanelRecheckSec;
            wait.TakeSecondChange(0f, out _);
            var screen = StepOutcome.ServerFail(ServerCause.Starting, local, probe, panel);
            _decision = Decision.None;
            ShowCauseScreen(screen, IntroFlowModel.WarmingUpSkipLabel, waiting: true);
            try
            {
                while (true)
                {
                    float next = Time.realtimeSinceStartup + IntroFlowModel.HealthRetryIntervalSec;
                    while (Time.realtimeSinceStartup < next)
                    {
                        if (_decision == Decision.Continue) { SkipWarmup(onDone); yield break; }
                        if (wait.TakeSecondChange(Time.realtimeSinceStartup - start, out int sec))
                            view.SetCauseTitle(IntroFlowModel.WarmingUpText(sec));   // 멈춘 것이 아님을 초로 보인다
                        yield return null;
                    }
                    yield return CheckServerHealth(p => probe = p);
                    if (_decision == Decision.Continue) { SkipWarmup(onDone); yield break; }   // 확인하는 사이(최대 3초) 누른 것
                    if (local && Time.realtimeSinceStartup >= nextPanel)
                    {
                        nextPanel = Time.realtimeSinceStartup + IntroFlowModel.PanelRecheckSec;
                        yield return ControlPanelFinder.Locate(r => panel = r);
                        if (_decision == Decision.Continue) { SkipWarmup(onDone); yield break; }
                    }
                    screen.Probe = probe;
                    screen.Panel = panel != null ? panel.Finding : PanelFinding.NotSearched;
                    screen.PanelUrl = panel?.Url;
                    view.SetDetail(ServerCauseModel.Detail(probe, screen.Panel, screen.PanelUrl));
                    // 접속 코드 거부(401·429) — 기다려도 실패만 쌓인다(보안 S2 2단계)
                    if (IntroFlowModel.IsAccessProblem(probe.Status))
                    {
                        onDone(StepOutcome.ServerFail(ServerCauseModel.Decide(local, probe.Status, screen.Panel), local, probe, panel)); yield break;
                    }
                    bool panelStarting = local && screen.Panel == PanelFinding.Starting;
                    switch (wait.Observe(probe.Status, Time.realtimeSinceStartup - start, panelStarting))
                    {
                        case WarmupVerdict.Ready:
                            onDone(StepOutcome.Success()); yield break;
                        case WarmupVerdict.KeepWaiting:
                            if (IntroFlowModel.IsTransportFailure(probe.Status)) DebugLog.Verbose("[Intro] 서버를 켜는 중 — 연결 실패(" + probe.Status + "), 계속 기다림");
                            break;
                        case WarmupVerdict.NotReady:
                            Debug.LogWarning($"[Intro] 서버를 {IntroFlowModel.HealthWarmupMaxSec:0}초 동안 켜는 중 — 원인 화면으로");
                            onDone(StepOutcome.ServerFail(ServerCause.NotReadyTooLong, local, probe, panel)); yield break;
                        default:
                            Debug.LogWarning($"[Intro] 서버를 켜는 중 {ServerWarmupWait.TransientFailureMax + 1}회 연속 실패 — 원인 화면으로");
                            onDone(StepOutcome.ServerFail(ServerCauseModel.Decide(local, probe.Status, screen.Panel), local, probe, panel)); yield break;
                    }
                }
            }
            finally
            {
                _screen = null;   // 켜는 중 화면을 떠났다 — 원인별 버튼은 다음 원인 화면이 다시 정한다
                RestoreTopmostAfterPrompt();
            }
        }

        /// <summary>서버를 켜는 중 기다리기를 사용자가 건너뛰었다([서버 없이 시작]) — 다음 단계로 간다(실패 화면의 [서버 없이 시작]과 같은 결과).</summary>
        private static void SkipWarmup(System.Action<StepOutcome> onDone)
        {
            DebugLog.Verbose("[Intro] 서버를 기다리지 않고 시작(사용자 선택)");
            onDone(StepOutcome.Success());
        }

        /// <summary>선행 결과가 있으면(또는 곧 오면) 그것을 쓰고, 없으면(이 단계 [다시 시도] 등) 직접 검사한다.
        /// 선행 코루틴이 어떤 이유로 죽어 영영 안 오면 요청 타임아웃+여유 뒤 직접 검사로 폴백 — 인트로가 멈추지 않게.</summary>
        private IEnumerator TakeOrCheckServerHealth(System.Action<HealthProbe> onDone)
        {
            if (_healthPrefetch.IsPending)
            {
                float deadline = Time.realtimeSinceStartup + HealthTimeoutSec + 2f;
                while (_healthPrefetch.IsPending && Time.realtimeSinceStartup < deadline) yield return null;
                // 만료 — 선행 검사를 버린다(세대 무효화). 그래야 이 뒤에 늦게 도착한 결과가 슬롯에 남아 다음 [다시 시도]의 TryTake로 소비되지 않는다.
                if (_healthPrefetch.IsPending) _healthPrefetch.Discard();
            }
            if (_healthPrefetch.TryTake(out var prefetched)) { onDone(prefetched); yield break; }
            yield return CheckServerHealth(onDone);
        }

        /// <summary>서버 /health 1회 — 구 CheckServerHealth+IntroHealthCheck(같은 URL 중복 2회)를 통합. 결과는 갈래(IntroFlowModel.ClassifyHealth — 준비됨·준비 중·
        /// 접속 코드·다른 응답·연결 거절·시간 초과·주소 못 찾음·주소 형식)와 '▸ 자세히'에 보일 원문(시도한 주소·응답 코드·오류 글, D21·스펙 §8-1).</summary>
        private IEnumerator CheckServerHealth(System.Action<HealthProbe> onDone)
        {
            string url = IntroFlowModel.HealthUrl(S.Current.server.ip, S.Current.server.port);
            if (!IntroFlowModel.IsWellFormedHealthUrl(url))
            {
                // 공백·금지 문자가 든 주소 — 요청을 만들지 않고 '주소 형식' 원인으로(UnityWebRequest의 예외·오류 글에 기대지 않는다)
                Debug.LogWarning($"[Intro] 서버 주소 형식이 맞지 않음 — 요청하지 않는다 ({url})");
                onDone(new HealthProbe(ServerHealthStatus.BadAddress, url, 0, ""));
                yield break;
            }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «// 실패 화면(재시도/그래도 시작)조차 뜨지 않았다 — 실패로 귀결시켜»:

바꾸기 전:
```csharp
                // 실패 화면(재시도/그래도 시작)조차 뜨지 않았다 — 실패로 귀결시켜 UI에 맡긴다.
                Debug.LogWarning($"[Intro] 서버 헬스체크 URL 생성 실패 ({url}): {e.Message}");
                onDone(ServerHealthStatus.Failed);
                yield break;
            }
            using (req)
            {
                // 접속 토큰(보안 S2 2단계) — 다른 기기 서버가 토큰을 켰으면 HTTP는 Bearer 머리글만 받는다. 없으면 401로 "서버 없음"처럼 보였다.
                var bearer = OpenMascotAI.Server.Protocol.ServerUrls.BearerHeader(S.Current.server.accessToken);
```
바꾼 뒤:
```csharp
                // 실패 화면조차 뜨지 않았다 — '주소 형식' 원인으로 귀결시켜 UI에 맡긴다.
                Debug.LogWarning($"[Intro] 서버 헬스체크 URL 생성 실패 ({url}): {e.Message}");
                onDone(new HealthProbe(ServerHealthStatus.BadAddress, url, 0, e.Message));
                yield break;
            }
            using (req)
            {
                // 접속 토큰(보안 S2 2단계) — 다른 기기 서버가 토큰을 켰으면 HTTP는 Bearer 머리글만 받는다. 없으면 401로 "서버 없음"처럼 보였다.
                var bearer = ServerUrls.BearerHeader(S.Current.server.accessToken);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «var status = IntroFlowModel.ClassifyHeal»:

바꾸기 전:
```csharp
                var status = IntroFlowModel.ClassifyHealth(req.responseCode, transportError, body);
                DebugLog.Verbose($"[Intro] 서버 헬스체크: {status} ({req.responseCode}, {url})");
                onDone(status);
```
바꾼 뒤:
```csharp
                var status = IntroFlowModel.ClassifyHealth(req.responseCode, transportError, body, req.error);
                DebugLog.Verbose($"[Intro] 서버 헬스체크: {status} ({req.responseCode}, {req.error}, {url})");
                onDone(new HealthProbe(status, url, transportError ? 0 : req.responseCode, req.error));
```

- [ ] **Step 7: 테스트 통과 확인(프로젝트 전체가 컴파일된다)**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Intro.Tests.IntroFlowModelTests|OpenMascotAI.Intro.Tests.ServerCauseTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests|OpenMascotAI.Layout.Tests.DetailToggleModelTests", "-testResults", "$Proj\Logs\c3_t5.xml", "-logFile", "$Proj\Logs\c3_t5.log")
Read-TestRun "$Proj\Logs\c3_t5.xml"
Show-CompileErrors "$Proj\Logs\c3_t5.log"
Select-String -Path "$Proj\Logs\c3_t5.log" -Pattern "warning CS" | Where-Object { $_.Line -match "Intro|DetailToggle|RuntimeState" } | ForEach-Object { $_.Line }
```

Expected: `total=131 passed=131 failed=0`(IntroFlowModel 77 + ServerCause 42 + PureUiTextDump 1 + DetailToggleModel 11), `error CS` 없음, 이 Task가 고친 파일의 `warning CS` 없음. 남은 곳이 없는지 본다:

```powershell
Get-ChildItem OpenMascotAI_Client/Assets/Scripts/OpenMascotAI -Recurse -Filter *.cs | Select-String -Pattern "IntroFailure\.(ServerNotReady|AccessDenied)\b|ShowWaiting\(|NotesOpening" | ForEach-Object { $_.Path + ":" + $_.LineNumber }
```

Expected: 아무 줄도 없다.

- [ ] **Step 8: 번역 표, 정적 게이트, 스크립트 테스트**

옛 서버 실패 문구 셋이 코드에서 사라졌다(새 키는 없다 — 원인 화면 문구는 Task 3에서 넣었다):

```powershell
& $PY scripts/i18n/i18n_scan.py sync
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: `client: +0 −3 → 970개`, `[]`, `OK`; 게이트 첫 실행 종료 코드 1 — 고쳐짐 9(옛 서버 실패 문구 셋의 합니다체 3·'접속 토큰'·'서버 탭'·'서버 관리 창' 등 옛 이름·금지어 6), `위반 227건 · 기준치 236건 · 예외 0건 · 새 위반 0 · 고쳐짐 9`; `--prune` → `기준치 −9 · 예외 −0 → 기준치 227건`; 다시 → `위반 227건 · 기준치 227건 · 예외 0건 · 새 위반 0 · 고쳐짐 0`; `P+11 passed, S skipped`.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroView.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroTopmostRule.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DetailToggle.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/DetailToggleModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/RuntimeState.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/DetailToggleModelTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 시작 화면 원인 화면 — 제목(굵게)·할 일을 상태 글 칸에 두 줄로, [다시 시도] [서버 없이 시작 (30초)] 아래 원인별 버튼 하나([서버 주소 바꾸기]·[관리 패널 열기]·[접속 코드 넣기])·설명서 링크·관리 패널이 꺼져 있다는 줄·'▸ 자세히'·맨 아래 안내(씬 무변경 — 런타임 묶음이 줄 높이를 정해 펼친 자세히가 안내를 밀어낸다, 클릭 투과 판정에 넣는다, 앱 글꼴에 없는 ▸·▾는 ▶·▼로), 이 컴퓨터이고 응답이 없을 때만 관리 패널을 찾아 원인 판정, 서버를 켜는 중이면 2초마다 /health·5초마다 관리 패널을 보며 최대 180초, 원인별 버튼·링크·자세히를 누르면 자동 진행 멈춤, 다른 창을 띄우기 전 최상위 내리기, [서버 주소 바꾸기]·[접속 코드 넣기]는 넘겨줄 칸을 남기고 서버 없이 시작, 옛 실패 종류 ServerNotReady·AccessDenied와 옛 서버 실패 문구 지우기, 검사 인자 -uitextdump·-introaction, 번역 표 sync, 정적 게이트 기준치 236 → 227 — 스펙 2026-10-16 character-app-ui §8-2·§8-3·§8-5, 캐릭터 앱 C3

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 6: 넘겨받기 — 메인 화면이 설정 창 '서버 연결' 탭의 그 칸에 커서를 둔다

스펙 §8-5(결정 6): [서버 주소 바꾸기]·[접속 코드 넣기]를 누르면 '서버 없이 시작'과 같이 메인 화면으로 넘어간 뒤 설정 창을 '서버 연결' 탭으로 열고 그 칸(서버 주소 / 접속 코드)에 커서를 둔다 — 시작 화면에는 설정 창이 없어 새 화면을 만들지 않는다. 메인 화면 설치(`UiRuntimeBootstrap.Install`)가 끝나면 넘겨받은 칸을 한 번 꺼내 비우고(다시 올린 씬에서 또 열지 않게), 부팅 잠금 판정(`GameManager.Start` 끝)이 끝날 만큼 1초 기다린 뒤 잠겨 있지 않으면 연다(잠금 화면 위에 설정 창을 띄우지 않는다). 칸은 보이게 스크롤하고(최소한만 — `InlineConfirmCard.Reveal`) 고른 뒤 입력을 켠다. 저장은 지금 그 탭의 길 그대로다 — 이 단계의 서버 연결 탭은 [서버 설정 적용]으로 저장하고 다시 연결한다([확인]으로 저장하는 것은 C5, 하단 줄이 그렇게 알린다 — Task 7). 검사용 로그 `[Handoff] <칸> shown rect=…`(설정 창 사각형)와 `-uitextdump`면 그 페이지 글.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Handoff.cs` (+ `.meta`)
- Modify: `…/GUI/Bootstrap/UiRuntimeBootstrap.cs`, `…/GUI/SettingsUi/SettingController.Tabs.cs`

- [ ] **Step 1: 칸에 커서를 두며 탭 열기(`SettingController.OpenAtTabFocusing`)**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Tabs.cs` — «// 스크롤 — 합친 탭 안의 옛 탭 자리)·TabInteractable»:

바꾸기 전:
```csharp
// 스크롤 — 합친 탭 안의 옛 탭 자리)·TabInteractable(버튼 잠금+TabSelected 발화).
// 호출처: NavRail 버튼(UiRuntimeBootstrap.Tabs)·트레이 메뉴(UiRuntimeBootstrap.Tray)·자비스 open_tab(JarvisHost.Tools).
```
바꾼 뒤:
```csharp
// 스크롤 — 합친 탭 안의 옛 탭 자리)·OpenAtTabFocusing(창 열고 이동한 뒤 입력칸에 커서 — 시작 화면의 넘겨주기)·TabInteractable(버튼 잠금+TabSelected 발화).
// 호출처: NavRail 버튼(UiRuntimeBootstrap.Tabs)·트레이 메뉴(UiRuntimeBootstrap.Tray)·자비스 open_tab(JarvisHost.Tools)·시작 화면 넘겨받기(UiRuntimeBootstrap.Handoff).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Tabs.cs` — `OpenAtTabFocusing` 근처:

바꾸기 전:
```csharp
        }

        /// <summary>선택된 탭 버튼만 비활성(눌린 표시)으로 두고 TabSelected를 발화한다 — 모든 탭 전환과 OnSettings 초기화가 지나는 공통 경유점.
        /// 하단 줄(확인·취소 표시·잠금 이유·미저장 표시)도 여기서 탭에 맞춘다(C3·C16).</summary>
```
바꾼 뒤:
```csharp
        }

        /// <summary>
        /// OpenAtTab 뒤 그 탭의 입력칸(field)에 커서를 둔다 — 시작 화면 [서버 주소 바꾸기]·[접속 코드 넣기]의 넘겨받기(스펙 2026-10-16 character-app-ui §8-5).
        /// 페이지 전환·레이아웃이 반영된 두 프레임 뒤 칸이 보이게 스크롤하고(최소한만) 고른 뒤 입력을 켠다(그 사이 다른 탭으로 갔거나 칸이 숨었으면 하지 않는다).
        /// field가 없으면 OpenAtTab과 같다.
        /// </summary>
        public void OpenAtTabFocusing(int tabIndex, TMPro.TMP_InputField field)
        {
            OpenAtTab(tabIndex);
            if (field != null && isActiveAndEnabled) StartCoroutine(FocusFieldSoon(tabIndex, field));
        }

        /// <summary>두 프레임 뒤 그 탭이 그대로이고 칸이 보이면 칸을 보이게 스크롤하고 커서를 둔다.</summary>
        IEnumerator FocusFieldSoon(int tabIndex, TMPro.TMP_InputField field)
        {
            yield return null;
            yield return null;
            if (CurrentTab != tabIndex || field == null || !field.gameObject.activeInHierarchy) yield break;
            OpenMascotAI.GUI.Widgets.InlineConfirmCard.Reveal(field.transform as RectTransform);
            field.Select();
            field.ActivateInputField();
        }

        /// <summary>선택된 탭 버튼만 비활성(눌린 표시)으로 두고 TabSelected를 발화한다 — 모든 탭 전환과 OnSettings 초기화가 지나는 공통 경유점.
        /// 하단 줄(확인·취소 표시·잠금 이유·미저장 표시)도 여기서 탭에 맞춘다(C3·C16).</summary>
```

- [ ] **Step 2: 넘겨받기(`UiRuntimeBootstrap.Handoff`)와 설치 끝의 한 줄**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Handoff.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/Bootstrap/UiRuntimeBootstrap.Handoff.cs — 시작 화면이 넘긴 '설정 창을 열어 커서를 둘 칸'(partial)
// 시작 화면 원인 화면의 [서버 주소 바꾸기]·[접속 코드 넣기](스펙 2026-10-16 character-app-ui §8-5, 결정 6 — 캐릭터 앱 C3)는 서버 없이 시작하며
// Settings/RuntimeState.PendingSettingsHandoff에 칸을 남긴다. 메인 화면 설치(Install)가 끝나면 한 번 꺼내 비우고, 부팅 잠금 판정(GameManager.Start 끝)이 끝날 만큼
// 기다린 뒤 잠겨 있지 않으면 설정 창을 '서버 연결' 탭으로 열어 그 칸(서버 주소 IpInput / 접속 코드 AccessTokenInput)에 커서를 둔다(SettingController.OpenAtTabFocusing).
// 잠겨 있으면 열지 않는다(잠금 화면 위에 설정 창을 띄우지 않는다). 검사용 로그 "[Handoff] <칸> shown rect=x0,y0,x1,y1"(설정 창 사각형 — 무인 캡처, -introaction address|code),
// -uitextdump면 그 페이지 글도 모은다. 메인스레드 전용.
// EN: Consumes the intro's settings hand-off once after Install: unless the app booted locked, opens the settings window on the
//     Server connection tab and focuses the server-address or access-code field, then logs the window rect for unattended checks.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using OpenMascotAI.GUI.SettingsUi;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;

namespace OpenMascotAI.GUI.Bootstrap
{
    /// <summary>UiRuntimeBootstrap의 시작 화면 넘겨받기 부분(partial).</summary>
    public static partial class UiRuntimeBootstrap
    {
        /// <summary>부팅 잠금 판정과 첫 레이아웃을 기다리는 시간(초).</summary>
        const float HandoffDelaySec = 1f;

        /// <summary>넘겨받은 칸이 있으면 한 번 꺼내 비우고(다시 올린 씬에서 또 열지 않게) 잠시 뒤 설정 창을 연다 — Install 끝.</summary>
        static void InstallSettingsHandoff(GameManager gm, InstallContext ctx)
        {
            var target = RuntimeState.PendingSettingsHandoff;
            if (target == SettingsHandoff.None) return;
            RuntimeState.PendingSettingsHandoff = SettingsHandoff.None;
            if (gm == null || ctx == null || ctx.SettingCtrl == null)
            { Debug.LogWarning("[Handoff] 설정 창이 없어 넘겨받은 칸을 열지 못함 — " + target); return; }
            gm.StartCoroutine(OpenHandoffSoon(gm, ctx.SettingCtrl, ctx.SettingRt, target));
        }

        /// <summary>HandoffDelaySec 뒤 잠겨 있지 않으면 '서버 연결' 탭의 그 칸에 커서를 두고, 창이 자리를 잡으면 사각형을 남긴다.</summary>
        static IEnumerator OpenHandoffSoon(GameManager gm, SettingController settingCtrl, RectTransform settingRt, SettingsHandoff target)
        {
            yield return new WaitForSecondsRealtime(HandoffDelaySec);
            if (settingCtrl == null) yield break;
            if (SettingsService.Current != null && SettingsService.Current.locking.lockingOn)
            { Debug.Log("[Handoff] 잠긴 채로 시작 — 설정 창을 열지 않는다: " + target); yield break; }
            var field = HandoffField(gm, settingRt, target);
            if (field == null) Debug.LogWarning("[Handoff] 넘겨받은 칸을 찾지 못함 — 탭만 연다: " + target);
            bool opening = !settingCtrl.SettingsOpen;
            settingCtrl.OpenAtTabFocusing((int)UISettingEnums.TabsEnum.Server, field);
            // 창을 막 열었으면 여는 애니메이션(UiTheme.WindowShowDuration)이 끝난 뒤에 사각형을 남긴다(-settingstab과 같은 이유)
            if (opening) yield return new WaitForSecondsRealtime(Layout.UiTheme.WindowShowDuration + 0.25f);
            yield return null;
            yield return null;
            Debug.Log($"[Handoff] {target} shown rect={ScreenRectOf(settingRt)}");
            DumpSettingsPage(settingRt);   // -uitextdump가 있을 때만
        }

        /// <summary>넘겨받은 칸 — 서버 주소는 InputHandler의 ServerIP 칸, 접속 코드는 서버 연결 페이지의 AccessTokenRow 입력칸. 못 찾으면 null.</summary>
        static TMP_InputField HandoffField(GameManager gm, RectTransform settingRt, SettingsHandoff target)
        {
            if (target == SettingsHandoff.ServerAddress)
            {
                var inputs = gm != null && gm.InputHandler != null ? gm.InputHandler.Inputs : null;
                int i = (int)UISettingEnums.InputEnum.ServerIP;
                return inputs != null && i < inputs.Count ? inputs[i] : null;
            }
            var page = settingRt != null ? settingRt.Find("ContentArea/Monitoring") : null;
            var row = page != null ? FindByName(page, AccessTokenRow.RowName) : null;
            var input = row != null ? FindByName(row, AccessTokenRow.InputName) : null;
            return input != null ? input.GetComponent<TMP_InputField>() : null;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Handoff.cs.meta`

```text
fileFormatVersion: 2
guid: 37507876296c450a823759d9ce6e4e55
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — «InstallDebugMappingWindow(gm, ctx);   //»:

바꾸기 전:
```csharp
            InstallDebugMappingWindow(gm, ctx);   // -mappingwindow — 매핑(표정·모션) 창 무인 촬영·글 쏟기용(인자 없으면 무동작)
        }
```
바꾼 뒤:
```csharp
            InstallDebugMappingWindow(gm, ctx);   // -mappingwindow — 매핑(표정·모션) 창 무인 촬영·글 쏟기용(인자 없으면 무동작)
            // 시작 화면 [서버 주소 바꾸기]·[접속 코드 넣기](스펙 2026-10-16 character-app-ui §8-5) — 넘겨받은 칸이 있으면 잠시 뒤 설정 창 '서버 연결' 탭의 그 칸을 연다
            InstallSettingsHandoff(gm, ctx);
        }
```

- [ ] **Step 3: 컴파일 확인**

런타임(Assembly-CSharp)만 바꿔 EditMode 테스트가 늘지 않는다 — 배치 테스트 실행이 프로젝트 전체를 컴파일하는 것으로 본다(동작은 Task 8의 실빌드 `-introaction address|code`가 본다):

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.UiDebugArgsTests", "-testResults", "$Proj\Logs\c3_t6.xml", "-logFile", "$Proj\Logs\c3_t6.log")
Read-TestRun "$Proj\Logs\c3_t6.xml"
Show-CompileErrors "$Proj\Logs\c3_t6.log"
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `total=13 passed=13 failed=0`, `error CS` 없음; `OK`(새 한국어는 로그뿐); `위반 227건 · 기준치 227건 · … 새 위반 0 · 고쳐짐 0`.

- [ ] **Step 4: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Handoff.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Handoff.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Tabs.cs
git commit -m "feat(client): 시작 화면 [서버 주소 바꾸기]·[접속 코드 넣기] 넘겨받기 — 메인 화면 설치 끝에 한 번 꺼내 1초 뒤(부팅 잠금 판정 뒤, 잠겨 있으면 열지 않는다) 설정 창을 '서버 연결' 탭으로 열고 서버 주소·접속 코드 칸이 보이게 스크롤해 커서를 둔다(SettingController.OpenAtTabFocusing), 검사용 [Handoff] 로그 — 스펙 2026-10-16 character-app-ui §8-5, 캐릭터 앱 C3

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 7: 서버 연결 탭 상태 줄·[관리 패널 열기]·'▸ 자세히', 상태등 원인 한 줄, 접속 코드·외부 서비스·버전 꼬리·하단 줄 말

스펙 §8-6·§3-5: 연결된 뒤에도 같은 말을 쓴다 — 끊기면 서버 연결 탭 상태 줄은 "연결 끊김 — {원인 한 줄}"(원인을 모르면 "연결 끊김"), 상태등 풍선은 "서버: 연결 끊김 — {원인}". 원인은 시작 화면과 같은 순수 판정(Task 3)이다: 마지막 접속 시도의 `/health` 결과(웹소켓 접속 예외 대신 — 접속이 실패할 때마다 토큰 거부를 가르던 그 확인 요청이 오류 글·응답 코드를 함께 남긴다; IL2CPP의 웹소켓 예외에서 세 갈래를 얻을 수 있는지는 확인하지 못했다, 스펙 §15)와, 이 컴퓨터면 서버 연결 탭이 보이는 동안 5초마다 찾은 관리 패널 상태. 붙으면 원인을 비운다. 상태 줄 말: 확인 중… / 연결됨(· 외부 서비스(openai) · 웹 검색 켜짐 · 버전 꼬리) / 연결 끊김 — {원인} / 접속 코드가 맞지 않아요 / 다시 시작하는 중… / 서버를 다시 시작하지 못했어요(응답 코드는 '▸ 자세히'). 처음부터 붙지 못한 기동도 "확인중.."(씬 글)에 머물지 않는다. 상태 카드에는 상태 줄 바로 아래 런타임 줄 셋을 붙인다 — 관리 패널 줄(이 컴퓨터면 "서버 켜기·끄기와 서버 설정은 관리 패널에서 해요." + [관리 패널 열기], 다른 PC면 버튼 대신 "서버 PC({주소})의 관리 패널에서 바꿀 수 있어요."), [관리 패널 열기]가 아무것도 찾지 못했을 때의 꺼져 있음 줄 + [켜는 방법 보기 ↗], '▸ 자세히'. 옛 말투·옛 이름: '접속 토큰' → '접속 코드'(상태 줄·상태등·한 번 안내 — 안내는 "설정 창 '서버 연결' 탭"), 'API 모드' → '외부 서비스', '웹 검색 켬' → '웹 검색 켜짐', 버전 꼬리의 '≠ 클라'·'…하세요' → "버전이 달라요(서버 {0} · 캐릭터 앱 {1}) — …해 주세요", 보이지 않는 DB 상태 칸의 '(내장 DB)', 하단 줄의 '서버 탭' → "'서버 연결' 탭은 [서버 설정 적용]으로 저장해요"(줄째 없애는 것은 C5). 말풍선 대사(끊김·전송 실패)는 그대로 둔다(공통 §10).

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Cause.cs`, `…/GUI/SettingsUi/ServerStatusExtras.cs` (+ `.meta` 둘)
- Modify: `…/Server/ServerClient.Access.cs`, `…/Server/ServerClient.Transport.cs`, `…/Server/ServerClient.cs`, `…/Server/Protocol/AccessToken.cs`, `…/Server/Protocol/OutboundStatus.cs`, `…/Intro/Model/VersionCompat.cs`, `…/Layout/StatusLightLabels.cs`, `…/Layout/SettingsFooterModel.cs`, `…/GUI/Widgets/StatusLights.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/StatusLightLabelsTests.cs`, `…/Server/AccessTokenTests.cs`, `…/Server/OutboundStatusTests.cs`, `…/Intro/VersionCompatTests.cs`, `…/UiText/PureUiTextDumpTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/StatusLightLabelsTests.cs` — `ServerDetail_AddsTheCause_OnlyWhenDisconnected` 근처:

바꾸기 전:
```csharp
            Assert.AreEqual("서버: 접속 토큰이 맞지 않아요", StatusLightLabels.Server(ServerLink.AccessDenied));
```
바꾼 뒤:
```csharp
            Assert.AreEqual("서버: 접속 코드가 맞지 않아요", StatusLightLabels.Server(ServerLink.AccessDenied));
        }

        [Test]
        public void ServerDetail_AddsTheCause_OnlyWhenDisconnected()
        {
            // 캐릭터 앱 C3 — 상태등 풍선도 서버 연결 탭 상태 줄과 같은 짧은 원인 한 줄(스펙 2026-10-16 character-app-ui §8-6)
            Assert.AreEqual("서버: 연결 끊김 — 서버가 꺼져 있어요",
                StatusLightLabels.ServerDetail(ServerLink.Disconnected, false, "", causeLine: "서버가 꺼져 있어요"));
            Assert.AreEqual("서버: 연결 끊김 — 서버가 꺼져 있어요\n목소리: 꺼짐(조용한 모드)",
                StatusLightLabels.ServerDetail(ServerLink.Disconnected, true, "외부 전송: 없음", causeLine: "서버가 꺼져 있어요"));
            Assert.AreEqual("서버: 연결 끊김", StatusLightLabels.ServerDetail(ServerLink.Disconnected, false, "", causeLine: ""), "원인을 모르면 그대로");
            Assert.AreEqual("서버: 연결됨", StatusLightLabels.ServerDetail(ServerLink.Connected, false, "", causeLine: "서버가 꺼져 있어요"), "붙어 있으면 원인 줄이 없다");
            Assert.AreEqual("서버: 접속 코드가 맞지 않아요", StatusLightLabels.ServerDetail(ServerLink.AccessDenied, false, "", causeLine: "서버가 접속을 거절했어요"));
            Assert.AreEqual(StatusLightLabels.Server(ServerLink.Disconnected), StatusLightLabels.Disconnected(null));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/StatusLightLabelsTests.cs` — «Assert.AreEqual("서버: 접속 토큰이 맞지 않아요", Sta»:

바꾸기 전:
```csharp
            Assert.AreEqual("서버: 접속 토큰이 맞지 않아요", StatusLightLabels.ServerDetail(ServerLink.AccessDenied, false, "외부 전송: 없음"));
```
바꾼 뒤:
```csharp
            Assert.AreEqual("서버: 접속 코드가 맞지 않아요", StatusLightLabels.ServerDetail(ServerLink.AccessDenied, false, "외부 전송: 없음"));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/StatusLightLabelsTests.cs` — «Assert.AreEqual("서버: 접속 토큰이 맞지 않아요",»:

바꾸기 전:
```csharp
            Assert.AreEqual("서버: 접속 토큰이 맞지 않아요",
```
바꾼 뒤:
```csharp
            Assert.AreEqual("서버: 접속 코드가 맞지 않아요",
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Server/AccessTokenTests.cs` — «Assert.That(AccessProbe.StatusText(Acces»:

바꾸기 전:
```csharp
            Assert.That(AccessProbe.StatusText(AccessVerdict.TokenRejected), Is.EqualTo("접속 토큰이 맞지 않아요"));
            Assert.That(AccessProbe.StatusText(AccessVerdict.RateLimited), Is.Not.Empty);
            Assert.That(AccessProbe.StatusText(AccessVerdict.Reachable), Is.Empty);
            Assert.That(AccessProbe.StatusText(AccessVerdict.Unreachable), Is.Empty);
            StringAssert.Contains("접속 토큰", AccessProbe.Notice);
```
바꾼 뒤:
```csharp
            // 용어 '접속 코드'·탭 이름 '서버 연결'(스펙 2026-10-16 character-app-ui §5-2, 캐릭터 앱 C3)
            Assert.That(AccessProbe.StatusText(AccessVerdict.TokenRejected), Is.EqualTo("접속 코드가 맞지 않아요"));
            Assert.That(AccessProbe.StatusText(AccessVerdict.RateLimited), Is.EqualTo("접속 코드가 여러 번 틀려 잠시 기다리는 중이에요"));
            Assert.That(AccessProbe.StatusText(AccessVerdict.Reachable), Is.Empty);
            Assert.That(AccessProbe.StatusText(AccessVerdict.Unreachable), Is.Empty);
            Assert.That(AccessProbe.Notice, Is.EqualTo("서버가 접속을 거절했어요. 설정 창 '서버 연결' 탭의 접속 코드를 확인해 주세요."));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Server/OutboundStatusTests.cs` — «Assert.That(o.StatusTail(), Is.EqualTo("»:

바꾸기 전:
```csharp
            Assert.That(o.StatusTail(), Is.EqualTo(" · 웹 검색 켬"));
            Assert.That(o.LightLine(), Is.EqualTo("외부 전송: 웹 검색 켬"));
```
바꾼 뒤:
```csharp
            Assert.That(o.StatusTail(), Is.EqualTo(" · 웹 검색 켜짐"));
            Assert.That(o.LightLine(), Is.EqualTo("외부 전송: 웹 검색 켜짐"));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Server/OutboundStatusTests.cs` — «Assert.That(o.Detail(), Is.EqualTo("API »:

바꾸기 전:
```csharp
            Assert.That(o.Detail(), Is.EqualTo("API 모드(openai) · 웹 검색 켬"));
            Assert.That(o.StatusTail(), Is.EqualTo(" · API 모드(openai) · 웹 검색 켬"));
            Assert.That(o.LightLine(), Is.EqualTo("외부 전송: API 모드(openai) · 웹 검색 켬"));
```
바꾼 뒤:
```csharp
            Assert.That(o.Detail(), Is.EqualTo("외부 서비스(openai) · 웹 검색 켜짐"), "스펙 2026-10-16 character-app-ui §3-5");
            Assert.That(o.StatusTail(), Is.EqualTo(" · 외부 서비스(openai) · 웹 검색 켜짐"));
            Assert.That(o.LightLine(), Is.EqualTo("외부 전송: 외부 서비스(openai) · 웹 검색 켜짐"));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Server/OutboundStatusTests.cs` — «Assert.That(o.StatusTail(), Is.EqualTo("»:

바꾸기 전:
```csharp
            Assert.That(o.StatusTail(), Is.EqualTo(" · API 모드"));
```
바꾼 뒤:
```csharp
            Assert.That(o.StatusTail(), Is.EqualTo(" · 외부 서비스"));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/VersionCompatTests.cs` — `StatusSuffix_ClientOlder_AsksToUpdateClient` 근처:

바꾸기 전:
```csharp
            Assert.AreEqual(" · 서버 v1.2.5 ≠ 클라 v1.3.0 — 서버 PC에서 업데이트하세요", VersionCompat.StatusSuffix(VersionCompatLevel.Mismatch, "1.3.0", "1.2.5"));
            Assert.AreEqual(" · 서버 버전 확인 불가(구버전 서버)", VersionCompat.StatusSuffix(VersionCompatLevel.Unknown, "1.3.0", ""));
        }

        // ── 어느 쪽이 낮은지에 따라 안내(A8 #14) — 클라가 낮은데 "서버 PC에서 업데이트하세요"라고 하던 문구 ──

        [Test] public void StatusSuffix_ClientOlder_AsksToUpdateClient()
            => Assert.AreEqual(" · 서버 v1.3.0 ≠ 클라 v1.2.5 — 클라이언트를 업데이트하세요",
```
바꾼 뒤:
```csharp
            // 스펙 2026-10-16 character-app-ui §3-5 — 해요체, '클라' 대신 '캐릭터 앱'(캐릭터 앱 C3)
            Assert.AreEqual(" · 버전이 달라요(서버 v1.2.5 · 캐릭터 앱 v1.3.0) — 서버 PC에서 서버를 업데이트해 주세요", VersionCompat.StatusSuffix(VersionCompatLevel.Mismatch, "1.3.0", "1.2.5"));
            Assert.AreEqual(" · 서버 버전을 알 수 없어요(오래된 서버)", VersionCompat.StatusSuffix(VersionCompatLevel.Unknown, "1.3.0", ""));
        }

        // ── 어느 쪽이 낮은지에 따라 안내(A8 #14) — 클라가 낮은데 "서버 PC에서 업데이트하세요"라고 하던 문구 ──

        [Test] public void StatusSuffix_ClientOlder_AsksToUpdateClient()
            => Assert.AreEqual(" · 버전이 달라요(서버 v1.3.0 · 캐릭터 앱 v1.2.5) — '업데이트' 탭에서 앱을 업데이트해 주세요",
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «foreach (VadLightReason reason in Enum.G»:

바꾸기 전:
```csharp
            foreach (VadLightReason reason in Enum.GetValues(typeof(VadLightReason))) Add("status", StatusLightLabels.Vad(reason));
            Add("status", StatusLightLabels.Throttled(30));
```
바꾼 뒤:
```csharp
            foreach (VadLightReason reason in Enum.GetValues(typeof(VadLightReason))) Add("status", StatusLightLabels.Vad(reason));
            foreach (ServerCause cause in Enum.GetValues(typeof(ServerCause)))   // 끊겼을 때 서버 등 풍선의 원인 한 줄(스펙 §8-6, 캐릭터 앱 C3)
                Add("status", StatusLightLabels.Disconnected(ServerCauseModel.ShortLine(cause, "192.0.2.10")));
            Add("status", StatusLightLabels.Throttled(30));
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.StatusLightLabelsTests|OpenMascotAI.Layout.Tests.SettingsFooterModelTests|OpenMascotAI.Server.Protocol.Tests.AccessTokenTests|OpenMascotAI.Server.Protocol.Tests.OutboundStatusTests|OpenMascotAI.Intro.Tests.VersionCompatTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c3_t7_red.xml", "-logFile", "$Proj\Logs\c3_t7_red.log")
Show-CompileErrors "$Proj\Logs\c3_t7_red.log"
```

Expected: 컴파일 실패 — `'StatusLightLabels'에는 'Disconnected'에 대한 정의가 …`(CS0117)와 `'ServerDetail'`의 `causeLine`(CS1739), 결과 XML 없음.

- [ ] **Step 3: 순수 쪽 말 — 접속 코드·외부 서비스·버전 꼬리·상태등 원인 줄·하단 줄**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/AccessToken.cs` — `StatusText` 근처:

바꾸기 전:
```csharp
        /// <summary>서버 탭 상태 줄 문구 — 거부일 때만, 아니면 빈 문자열.</summary>
        public static string StatusText(AccessVerdict verdict)
        {
            switch (verdict)
            {
                case AccessVerdict.TokenRejected: return Loc.T("접속 토큰이 맞지 않아요");
                case AccessVerdict.RateLimited: return Loc.T("접속 토큰이 여러 번 틀려 잠시 기다리는 중이에요");
                default: return "";
            }
        }

        /// <summary>처음 거부됐을 때 한 번 띄우는 말풍선 안내.</summary>
        public static string Notice => Loc.T("서버가 접속을 받아 주지 않았어요. 설정 창 서버 탭의 접속 토큰을 확인해 주세요.");
```
바꾼 뒤:
```csharp
        /// <summary>서버 연결 탭 상태 줄 문구 — 거부일 때만, 아니면 빈 문자열(용어 '접속 코드' — 스펙 2026-10-16 character-app-ui §5-2).</summary>
        public static string StatusText(AccessVerdict verdict)
        {
            switch (verdict)
            {
                case AccessVerdict.TokenRejected: return Loc.T("접속 코드가 맞지 않아요");
                case AccessVerdict.RateLimited: return Loc.T("접속 코드가 여러 번 틀려 잠시 기다리는 중이에요");
                default: return "";
            }
        }

        /// <summary>처음 거부됐을 때 한 번 띄우는 말풍선 안내(사람 이름 없이 — 무슨 일인지·할 일).</summary>
        public static string Notice => Loc.T("서버가 접속을 거절했어요. 설정 창 '서버 연결' 탭의 접속 코드를 확인해 주세요.");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/OutboundStatus.cs` — `Detail` 근처:

바꾸기 전:
```csharp
        /// <summary>외부로 나가는 것 목록 — "API 모드(openai) · 웹 검색 켬". 모름이거나 나가는 것이 없으면 빈 문자열.</summary>
        public string Detail()
        {
            if (!Known) return "";
            var parts = new System.Collections.Generic.List<string>(2);
            if (ApiMode) parts.Add(Preset.Length > 0 ? Loc.F("API 모드({0})", Preset) : Loc.T("API 모드"));
            if (WebTools) parts.Add(Loc.T("웹 검색 켬"));
            return string.Join(" · ", parts);
        }

        /// <summary>서버 탭 상태 줄 꼬리 — " · " + Detail(). 나가는 것이 없거나 모름이면 빈 문자열.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>외부로 나가는 것 목록 — "외부 서비스(openai) · 웹 검색 켜짐"(스펙 2026-10-16 character-app-ui §3-5 — 옛 "API 모드(openai) · 웹 검색 켬"). 모름이거나 나가는 것이 없으면 빈 문자열.</summary>
        public string Detail()
        {
            if (!Known) return "";
            var parts = new System.Collections.Generic.List<string>(2);
            if (ApiMode) parts.Add(Preset.Length > 0 ? Loc.F("외부 서비스({0})", Preset) : Loc.T("외부 서비스"));
            if (WebTools) parts.Add(Loc.T("웹 검색 켜짐"));
            return string.Join(" · ", parts);
        }

        /// <summary>서버 연결 탭 상태 줄 꼬리 — " · " + Detail(). 나가는 것이 없거나 모름이면 빈 문자열.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/VersionCompat.cs` — `StatusSuffix` 근처:

바꾸기 전:
```csharp
        /// <summary>설정창 서버 상태 줄("정상")에 덧붙일 꼬리 — 경고가 필요할 때만 비어 있지 않다.</summary>
        public static string StatusSuffix(VersionCompatLevel level, string clientVersion, string serverVersion) => level switch
        {
            // 낮은 쪽을 올리라고 한다 — 클라가 낮은데도 서버를 올리라고 하던 문구(A8 #14). 서버가 낮은 경우의 문구는 그대로.
            VersionCompatLevel.Mismatch => " · " + (ServerIsOlder(clientVersion, serverVersion)
                ? Loc.F("서버 {0} ≠ 클라 {1} — 서버 PC에서 업데이트하세요", UpdateFlowModel.Display(serverVersion), UpdateFlowModel.Display(clientVersion))
                : Loc.F("서버 {0} ≠ 클라 {1} — 클라이언트를 업데이트하세요", UpdateFlowModel.Display(serverVersion), UpdateFlowModel.Display(clientVersion))),
            VersionCompatLevel.Unknown  => " · " + Loc.T("서버 버전 확인 불가(구버전 서버)"),
```
바꾼 뒤:
```csharp
        /// <summary>설정창 서버 연결 탭 상태 줄("연결됨")에 덧붙일 꼬리 — 경고가 필요할 때만 비어 있지 않다(스펙 2026-10-16 character-app-ui §3-5 — 해요체, '클라' 대신 '캐릭터 앱').</summary>
        public static string StatusSuffix(VersionCompatLevel level, string clientVersion, string serverVersion) => level switch
        {
            // 낮은 쪽을 올리라고 한다 — 클라가 낮은데도 서버를 올리라고 하던 문구(A8 #14).
            VersionCompatLevel.Mismatch => " · " + (ServerIsOlder(clientVersion, serverVersion)
                ? Loc.F("버전이 달라요(서버 {0} · 캐릭터 앱 {1}) — 서버 PC에서 서버를 업데이트해 주세요", UpdateFlowModel.Display(serverVersion), UpdateFlowModel.Display(clientVersion))
                : Loc.F("버전이 달라요(서버 {0} · 캐릭터 앱 {1}) — '업데이트' 탭에서 앱을 업데이트해 주세요", UpdateFlowModel.Display(serverVersion), UpdateFlowModel.Display(clientVersion))),
            VersionCompatLevel.Unknown  => " · " + Loc.T("서버 버전을 알 수 없어요(오래된 서버)"),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/StatusLightLabels.cs` — «ServerLink.AccessDenied => Loc.T("서버: 접속»:

바꾸기 전:
```csharp
            ServerLink.AccessDenied => Loc.T("서버: 접속 토큰이 맞지 않아요"),
```
바꾼 뒤:
```csharp
            ServerLink.AccessDenied => Loc.T("서버: 접속 코드가 맞지 않아요"),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/StatusLightLabels.cs` — `ServerDetail` 근처:

바꾸기 전:
```csharp
        /// <summary>
        /// 서버 등 호버 라벨 — 연결 상태 줄 아래에 조용한 모드 줄(켰을 때만)과 외부 전송 줄(연결됐고 서버가 알려 줬을 때만,
        /// Server.Protocol.OutboundStatus.LightLine), 단축키 등록 실패 줄(HotkeyFailLine, 실패가 있을 때만 — 앱 상태를 모아 보이는 곳이 이 라벨이다)을
        /// 덧붙인다. 줄마다 통째로 번역된 문장이다. retryInSec은 잠시 막힘(429)일 때 남은 초.
        /// </summary>
        public static string ServerDetail(ServerLink link, bool quietMode, string outboundLine, int retryInSec = 0, string hotkeyLine = null)
        {
            var text = link == ServerLink.AccessThrottled ? Throttled(retryInSec) : Server(link);
```
바꾼 뒤:
```csharp
        /// <summary>끊겼을 때의 서버 등 줄 — 짧은 원인 한 줄(서버 연결 탭 상태 줄과 같은 말, 스펙 2026-10-16 character-app-ui §8-6)이 있으면 "서버: 연결 끊김 — {원인}".</summary>
        public static string Disconnected(string causeLine)
            => string.IsNullOrEmpty(causeLine) ? Server(ServerLink.Disconnected) : Loc.F("서버: 연결 끊김 — {0}", causeLine);

        /// <summary>
        /// 서버 등 호버 라벨 — 연결 상태 줄 아래에 조용한 모드 줄(켰을 때만)과 외부 전송 줄(연결됐고 서버가 알려 줬을 때만,
        /// Server.Protocol.OutboundStatus.LightLine), 단축키 등록 실패 줄(HotkeyFailLine, 실패가 있을 때만 — 앱 상태를 모아 보이는 곳이 이 라벨이다)을
        /// 덧붙인다. 줄마다 통째로 번역된 문장이다. retryInSec은 잠시 막힘(429)일 때 남은 초, causeLine은 끊겼을 때의 짧은 원인(ServerClient.CauseLine — 없으면 "").
        /// </summary>
        public static string ServerDetail(ServerLink link, bool quietMode, string outboundLine, int retryInSec = 0, string hotkeyLine = null, string causeLine = null)
        {
            var text = link == ServerLink.AccessThrottled ? Throttled(retryInSec)
                     : link == ServerLink.Disconnected ? Disconnected(causeLine)
                     : Server(link);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/SettingsFooterModel.cs` — «case SettingsFooterStatus.ServerApplyOnl»:

바꾸기 전:
```csharp
                case SettingsFooterStatus.ServerApplyOnly: return Loc.T("서버 탭은 '서버 설정 적용' 버튼으로 저장해요");
```
바꾼 뒤:
```csharp
                case SettingsFooterStatus.ServerApplyOnly: return Loc.T("'서버 연결' 탭은 [서버 설정 적용]으로 저장해요");   // 탭 이름(C2)·버튼 이름 대괄호 — 줄째 없애는 것은 C5
```

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.StatusLightLabelsTests|OpenMascotAI.Layout.Tests.SettingsFooterModelTests|OpenMascotAI.Server.Protocol.Tests.AccessTokenTests|OpenMascotAI.Server.Protocol.Tests.OutboundStatusTests|OpenMascotAI.Intro.Tests.VersionCompatTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c3_t7_pure.xml", "-logFile", "$Proj\Logs\c3_t7_pure.log")
Read-TestRun "$Proj\Logs\c3_t7_pure.xml"
Show-CompileErrors "$Proj\Logs\c3_t7_pure.log"
```

Expected: `total=68 passed=68 failed=0`(StatusLightLabels 14 + SettingsFooterModel 5 + AccessToken 27 + OutboundStatus 10 + VersionCompat 11 + PureUiTextDump 1), `error CS` 없음.

- [ ] **Step 4: 연결 원인(`ServerClient.Cause`)과 상태 줄 말**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Cause.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Server/ServerClient.Cause.cs
// ServerClient의 연결 원인 조각(스펙 2026-10-16 character-app-ui §8-6, 캐릭터 앱 C3) — 끊겼을 때 서버 연결 탭 상태 줄과 상태등 풍선에 붙일 짧은 원인 한 줄을
// 시작 화면과 같은 순수 판정(Intro/Model/ServerCause — 이 컴퓨터인가 × 마지막 /health 결과 × 이 컴퓨터면 관리 패널 찾기 결과)으로 정한다.
// /health 결과는 접속이 실패할 때마다 Access 조각의 확인(ProbeAccessAsync — 토큰 거부를 가르던 그 요청)이 남기고(NoteProbe), 관리 패널 찾기 결과는 서버 연결 탭이
// 보이는 동안 GUI/SettingsUi/ServerStatusExtras가 넘긴다(NotePanelFinding). 웹소켓 접속 예외 대신 /health 오류 글로 가른다 — IL2CPP의 웹소켓 예외에서 세 갈래를
// 얻을 수 있는지는 확인하지 못했다(스펙 §15). 붙으면 원인을 비운다(다음에 끊기면 새로 확인한다). [서버 다시 시작] 실패의 '▸ 자세히' 원문도 여기 둔다.
// 메인 스레드에서만 읽고 쓴다(ConnectLoop는 _main 큐로 넘긴다).
// EN: Connection-cause partial of ServerClient — keeps the last /health probe (left by the access check after each failed connect)
//     and the control-panel finding (from the Server connection tab) and turns them into the same short cause line as the start
//     screen for the status line and the status-light balloon. Cleared on connect. Main thread only.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Intro;
using OpenMascotAI.Server.Protocol;
using UnityEngine;

namespace OpenMascotAI.Server
{
    /// <summary>ServerClient의 연결 원인(상태 줄·상태등 풍선 한 줄) 부분(partial).</summary>
    public partial class ServerClient
    {
        private HealthProbe _lastProbe;          // 마지막 접속 실패 뒤 /health 확인 결과
        private bool _hasProbe;                  // _lastProbe가 지금 대상의 이번 끊김 것인가(붙거나 설정을 바꾸면 false)
        private PanelFinding _panelFinding;      // 서버 연결 탭이 찾은 관리 패널 상태(찾지 않았으면 NotSearched)
        private string _panelUrl;                // 그 주소(못 찾았으면 null)
        private string _causeLine = "";          // 지금 원인의 짧은 한 줄(없으면 "") — 상태등이 바뀌었는지 참조로 견준다
        private string _restartDetail = "";      // [서버 다시 시작] 실패의 원문(응답 코드) — 다음 연결·재시작 요청 때 비운다

        /// <summary>서버 주소가 이 컴퓨터인가(빈 값·localhost·127.x·::1·0.0.0.0 — 스펙 §8-1). 관리 패널 줄과 [관리 패널 열기]가 본다.</summary>
        public bool IsLocalServer => ServerUrls.IsLoopbackHost(ConnectedHost);

        /// <summary>지금 끊긴 원인(붙어 있거나 아직 확인 전이면 None) — 시작 화면과 같은 판정(ServerCauseModel.Decide).</summary>
        public ServerCause Cause => !_hasProbe || IsOpen ? ServerCause.None : ServerCauseModel.Decide(IsLocalServer, _lastProbe.Status, _panelFinding);

        /// <summary>상태등 풍선에 붙일 짧은 원인 한 줄(원인이 없으면 "") — 바뀔 때만 새 문자열이다.</summary>
        public string CauseLine => _causeLine;

        /// <summary>
        /// 서버 연결 탭 '▸ 자세히' 원문 — [서버 다시 시작]이 실패했으면 그 응답 코드, 끊겨 있으면 시도한 주소·결과·원문·관리 패널 찾은 결과, 그 밖은 "".
        /// </summary>
        public string StatusDetail
        {
            get
            {
                if (_restartDetail.Length > 0) return _restartDetail;
                if (!_hasProbe || IsOpen) return "";
                return ServerCauseModel.Detail(_lastProbe, _panelFinding, _panelUrl);
            }
        }

        /// <summary>
        /// 서버 연결 탭이 관리 패널을 찾았다(이 컴퓨터이고 끊겨 있을 때 5초마다 — ServerStatusExtras). 원인과 상태 줄을 다시 맞춘다.
        /// </summary>
        public void NotePanelFinding(PanelFinding finding, string url)
        {
            if (_panelFinding == finding && _panelUrl == url) return;
            _panelFinding = finding;
            _panelUrl = url;
            RecomputeCause();
            if (!IsIntroScene()) RefreshCauseLine();
        }

        /// <summary>접속 실패 뒤 /health 확인 결과를 남긴다(Access 조각 ApplyProbe — 메인 스레드).</summary>
        private void NoteProbe(HealthProbe probe)
        {
            _lastProbe = probe;
            _hasProbe = true;
            RecomputeCause();
        }

        /// <summary>붙었거나 서버 설정을 바꿨다 — 원인과 패널 찾기 결과·재시작 실패 원문을 비운다(다음에 끊기면 새로 확인한다).</summary>
        private void ForgetCause()
        {
            _hasProbe = false;
            _panelFinding = PanelFinding.NotSearched;
            _panelUrl = null;
            _restartDetail = "";
            RecomputeCause();
        }

        /// <summary>원인 한 줄을 다시 만든다 — 같으면 옛 문자열을 그대로 둔다(상태등 풍선이 참조로 바뀜을 본다).</summary>
        private void RecomputeCause()
        {
            var line = ServerCauseModel.ShortLine(Cause, ConnectedHost);
            if (line != _causeLine) _causeLine = line;
        }

        /// <summary>
        /// 끊겨 있고 접속 코드 거부가 아니면 서버 연결 탭 상태 줄을 "연결 끊김 — {원인}"으로(원인을 모르면 "연결 끊김"). 거부면 Access 조각의 거부 문구가 이긴다.
        /// </summary>
        private void RefreshCauseLine()
        {
            if (IsOpen || _accessDenied) return;
            SetServerStatusText(ServerCauseModel.DisconnectedLine(Cause, ConnectedHost), Color.red);
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Cause.cs.meta`

```text
fileFormatVersion: 2
guid: 5d4250b3fea847d08bb6c458b144e38f
```

접속 실패 뒤 확인 요청이 원인도 남기게(토큰 거부 판정은 그대로):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Access.cs` — «// (Protocol.AccessProbe — 서버의 주소별 1분 10»:

바꾸기 전:
```csharp
// (Protocol.AccessProbe — 서버의 주소별 1분 10회 실패 한도를 넘지 않게, S7 검토 (d)). 서버 설정을 바꾸면 기존 연결을 닫은 뒤 기다리던
```
바꾼 뒤:
```csharp
// (Protocol.AccessProbe — 서버의 주소별 1분 10회 실패 한도를 넘지 않게, S7 검토 (d)). 같은 확인의 결과(갈래·주소·응답 코드·오류 글 — IntroFlowModel.ClassifyHealth)는
// 끊긴 원인으로 남긴다(Cause 조각 — 상태 줄 "연결 끊김 — {원인}", 스펙 2026-10-16 character-app-ui §8-6, 캐릭터 앱 C3). 서버 설정을 바꾸면 기존 연결을 닫은 뒤 기다리던
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Access.cs` — «using OpenMascotAI.Localization;»:

바꾸기 전:
```csharp
using OpenMascotAI.Localization;
```
바꾼 뒤:
```csharp
using OpenMascotAI.Intro;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Access.cs` — `AccessProbeResult` 근처:

바꾸기 전:
```csharp
            public readonly float RetryAfterSec;

            /// <summary>필드를 그대로 채운다.</summary>
            public AccessProbeResult(AccessVerdict verdict, float retryAfterSec)
            {
                Verdict = verdict;
                RetryAfterSec = retryAfterSec;
            }
```
바꾼 뒤:
```csharp
            public readonly float RetryAfterSec;
            /// <summary>같은 /health 확인의 갈래와 원문 — 끊긴 원인(Cause 조각, 캐릭터 앱 C3).</summary>
            public readonly HealthProbe Health;

            /// <summary>필드를 그대로 채운다.</summary>
            public AccessProbeResult(AccessVerdict verdict, float retryAfterSec, HealthProbe health)
            {
                Verdict = verdict;
                RetryAfterSec = retryAfterSec;
                Health = health;
            }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Access.cs` — `ProbeAccessRoutine` 근처:

바꾸기 전:
```csharp
            _main.Enqueue(() =>
            {
                if (!_run || this == null) { tcs.TrySetResult(new AccessProbeResult(AccessVerdict.Unreachable, 0f)); return; }
                StartCoroutine(ProbeAccessRoutine(tcs));
            });
            var done = await Task.WhenAny(tcs.Task, Task.Delay(TimeSpan.FromSeconds(AccessProbeTimeoutSec + 2)));
            return done == tcs.Task ? tcs.Task.Result : new AccessProbeResult(AccessVerdict.Unreachable, 0f);
        }

        /// <summary>ProbeAccessAsync의 코루틴 본체 — GET /health(토큰 머리글 포함, 3초) → AccessProbe.Classify. 어느 경로로 끝나든 tcs를 한 번 채운다.</summary>
        private IEnumerator ProbeAccessRoutine(TaskCompletionSource<AccessProbeResult> tcs)
        {
            UnityWebRequest req;
            try { req = UnityWebRequest.Get(healthUrl); }
            catch (Exception) { tcs.TrySetResult(new AccessProbeResult(AccessVerdict.Unreachable, 0f)); yield break; }
```
바꾼 뒤:
```csharp
            string url = healthUrl;
            _main.Enqueue(() =>
            {
                if (!_run || this == null) { tcs.TrySetResult(NoAnswer(url)); return; }
                StartCoroutine(ProbeAccessRoutine(tcs));
            });
            var done = await Task.WhenAny(tcs.Task, Task.Delay(TimeSpan.FromSeconds(AccessProbeTimeoutSec + 2)));
            return done == tcs.Task ? tcs.Task.Result : NoAnswer(url);
        }

        /// <summary>제때 답이 없거나 확인을 끝까지 하지 못했다 — 토큰과 무관(Unreachable), 원인은 '그 밖의 전송 오류'.</summary>
        private static AccessProbeResult NoAnswer(string url) => new AccessProbeResult(AccessVerdict.Unreachable, 0f, new HealthProbe(ServerHealthStatus.Failed, url, 0, ""));

        /// <summary>
        /// ProbeAccessAsync의 코루틴 본체 — GET /health(토큰 머리글 포함, 3초) → AccessProbe.Classify(토큰 거부)와 IntroFlowModel.ClassifyHealth(끊긴 원인 — 시작 화면과 같은 갈래).
        /// 주소로 요청을 만들지 못하면 '주소 형식'. 어느 경로로 끝나든 tcs를 한 번 채운다.
        /// </summary>
        private IEnumerator ProbeAccessRoutine(TaskCompletionSource<AccessProbeResult> tcs)
        {
            string url = healthUrl;
            if (!IntroFlowModel.IsWellFormedHealthUrl(url))   // 공백·금지 문자가 든 주소 — 요청을 만들지 않는다(시작 화면과 같은 규칙)
            {
                tcs.TrySetResult(new AccessProbeResult(AccessVerdict.Unreachable, 0f, new HealthProbe(ServerHealthStatus.BadAddress, url, 0, "")));
                yield break;
            }
            UnityWebRequest req;
            try { req = UnityWebRequest.Get(url); }
            catch (Exception e)
            {
                tcs.TrySetResult(new AccessProbeResult(AccessVerdict.Unreachable, 0f, new HealthProbe(ServerHealthStatus.BadAddress, url, 0, e.Message)));
                yield break;
            }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Access.cs` — `ApplyAccessVerdict` 근처:

바꾸기 전:
```csharp
                tcs.TrySetResult(new AccessProbeResult(verdict, retry));
            }
            finally
            {
                tcs.TrySetResult(new AccessProbeResult(AccessVerdict.Unreachable, 0f));   // 코루틴이 중간에 멈춘 경우의 안전망(이미 채웠으면 무시)
                req.Dispose();
            }
        }

        /// <summary>
        /// 판정을 메인 스레드 상태에 반영한다 — 거부면 상태 줄(서버 탭)을 "접속 토큰이 맞지 않아요"로, 상태등을 거부로 바꾸고 처음 한 번 말풍선으로 알린다.
        /// 거부가 풀렸으면(서버가 꺼졌거나 토큰이 맞았다) 거부 표식만 지운다 — 상태 줄은 끊김으로 되돌린다.
        /// retryInSec = 다음 재시도까지 기다릴 초(AccessProbe.NextDelay, 429의 Retry-After 반영) — 잠시 막힘 라벨의 남은 초(모르면 0).
        /// </summary>
        private void ApplyAccessVerdict(AccessVerdict verdict, float retryInSec = 0f)
        {
            if (!AccessProbe.IsDenied(verdict))
            {
                if (_accessDenied && !IsIntroScene()) SetServerStatusText(Loc.T("연결 끊김"), Color.red);
                _accessDenied = false;
                _accessRetryAt = 0f;
```
바꾼 뒤:
```csharp
                string body = null;
                try { body = req.downloadHandler != null ? req.downloadHandler.text : null; } catch (Exception) { body = null; }
                var health = new HealthProbe(IntroFlowModel.ClassifyHealth(req.responseCode, transportError, body, req.error), url,
                                             transportError ? 0 : req.responseCode, req.error);
                tcs.TrySetResult(new AccessProbeResult(verdict, retry, health));
            }
            finally
            {
                tcs.TrySetResult(NoAnswer(url));   // 코루틴이 중간에 멈춘 경우의 안전망(이미 채웠으면 무시)
                req.Dispose();
            }
        }

        /// <summary>접속 실패 뒤 확인 결과를 메인 스레드 상태에 반영한다 — 끊긴 원인을 남기고(Cause 조각) 토큰 거부를 판정한다(ApplyAccessVerdict).</summary>
        private void ApplyProbe(AccessProbeResult result, float retryInSec)
        {
            NoteProbe(result.Health);
            ApplyAccessVerdict(result.Verdict, retryInSec);
        }

        /// <summary>
        /// 판정을 메인 스레드 상태에 반영한다 — 거부면 상태 줄(서버 연결 탭)을 "접속 코드가 맞지 않아요"로, 상태등을 거부로 바꾸고 처음 한 번 말풍선으로 알린다.
        /// 거부가 아니면(서버가 꺼졌거나 토큰이 맞았다) 거부 표식을 지우고 상태 줄을 "연결 끊김 — {원인}"으로(Cause 조각 — 처음부터 붙지 못한 기동도 "확인 중…"에
        /// 머물지 않는다, 캐릭터 앱 C3). retryInSec = 다음 재시도까지 기다릴 초(AccessProbe.NextDelay, 429의 Retry-After 반영) — 잠시 막힘 라벨의 남은 초(모르면 0).
        /// </summary>
        private void ApplyAccessVerdict(AccessVerdict verdict, float retryInSec = 0f)
        {
            if (!AccessProbe.IsDenied(verdict))
            {
                _accessDenied = false;
                _accessRetryAt = 0f;
                if (!IsIntroScene()) RefreshCauseLine();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Access.cs` — `DisconnectedStatusText` 근처:

바꾸기 전:
```csharp
        /// <summary>끊겼을 때의 서버 탭 상태 줄 — 토큰 거부 중이면 그 이유, 아니면 "연결 끊김".</summary>
        private string DisconnectedStatusText()
            => _accessDenied ? AccessProbe.StatusText(_lastDeniedVerdict) : Loc.T("연결 끊김");
```
바꾼 뒤:
```csharp
        /// <summary>끊겼을 때의 서버 연결 탭 상태 줄 — 토큰 거부 중이면 그 이유, 아니면 "연결 끊김 — {원인}"(원인을 모르면 "연결 끊김", Cause 조각).</summary>
        private string DisconnectedStatusText()
            => _accessDenied ? AccessProbe.StatusText(_lastDeniedVerdict) : ServerCauseModel.DisconnectedLine(Cause, ConnectedHost);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Access.cs` — «_accessRetryAt = 0f;»:

바꾸기 전:
```csharp
            _accessRetryAt = 0f;
        }
```
바꾼 뒤:
```csharp
            _accessRetryAt = 0f;
            ForgetCause();   // 끊긴 원인·관리 패널 찾은 결과도 옛 대상의 것이다(Cause 조각)
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Transport.cs` — «_main.Enqueue(() => { _linkSettled = tru»:

바꾸기 전:
```csharp
                        _main.Enqueue(() => { _linkSettled = true; ApplyAccessVerdict(pre.Verdict, wait); });
```
바꾼 뒤:
```csharp
                        _main.Enqueue(() => { _linkSettled = true; ApplyProbe(pre, wait); });   // 끊긴 원인도 남긴다(Cause 조각)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Transport.cs` — «_accessDenied = false; // 붙었다 — 토큰이 받아들여»:

바꾸기 전:
```csharp
                        _accessDenied = false; // 붙었다 — 토큰이 받아들여졌다(또는 이 컴퓨터라 면제)
                        // 상태등 색은 StatusLights가 Link(ServerLightRule)로 칠한다.
```
바꾼 뒤:
```csharp
                        _accessDenied = false; // 붙었다 — 토큰이 받아들여졌다(또는 이 컴퓨터라 면제)
                        ForgetCause();         // 끊긴 원인·관리 패널 찾은 결과·재시작 실패 원문을 비운다 — 다음에 끊기면 새로 확인한다(Cause 조각)
                        // 상태등 색은 StatusLights가 Link(ServerLightRule)로 칠한다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Transport.cs` — «_main.Enqueue(() => ApplyAccessVerdict(p»:

바꾸기 전:
```csharp
                            _main.Enqueue(() => ApplyAccessVerdict(probe.Verdict, wait));
```
바꾼 뒤:
```csharp
                            _main.Enqueue(() => ApplyProbe(probe, wait));   // 끊긴 원인 → 상태 줄 "연결 끊김 — {원인}"(Cause 조각, 캐릭터 앱 C3)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Transport.cs` — «/// <summary>새 ClientWebSocket으로 wsUrl에 »:

바꾸기 전:
```csharp
        /// <summary>새 ClientWebSocket으로 wsUrl에 1회 접속(connectTimeout 상한). 실패는 예외로 호출자(ConnectLoop)에 넘긴다. 성공하면 상태 줄을 "정상"으로.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>새 ClientWebSocket으로 wsUrl에 1회 접속(connectTimeout 상한). 실패는 예외로 호출자(ConnectLoop)에 넘긴다. 성공하면 상태 줄을 "연결됨"으로.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Transport.cs` — «SetDbStatusText(Loc.T("서버 연결됨(내장 DB)"), »:

바꾸기 전:
```csharp
                SetDbStatusText(Loc.T("서버 연결됨(내장 DB)"), new Color32(50, 205, 50, 255));
```
바꾼 뒤:
```csharp
                SetDbStatusText(Loc.T("서버 연결됨"), new Color32(50, 205, 50, 255));   // 씬의 칸이 비어 보이지 않는 줄 — 기술 이름(DB)을 뺐다(스펙 §5-4)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.cs` — «// Features(외부 전송 표시·조용한 모드·하루 첫 인사·새 대화»:

바꾸기 전:
```csharp
// Features(외부 전송 표시·조용한 모드·하루 첫 인사·새 대화 시작·선톡 미루기, K8).
```
바꾼 뒤:
```csharp
// Features(외부 전송 표시·조용한 모드·하루 첫 인사·새 대화 시작·선톡 미루기, K8) · Cause(끊긴 원인 — 상태 줄·상태등 풍선 한 줄, 캐릭터 앱 C3).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.cs` — «desktopObserver.OnScreenChanged += Handl»:

바꾸기 전:
```csharp
                desktopObserver.OnScreenChanged += HandleScreenChanged;

            if (IsIntroScene()) return;

            // 캡처 가능 여부는 이 씬의 연결이 헬스 OK를 받은 뒤에 정한다 — 소프트 재시작(씬 재로드) 뒤 정적 값이 남아
            // 연결 전에 캡처가 허용되지 않게(D28). 첫 기동은 원래 false다.
```
바꾼 뒤:
```csharp
                desktopObserver.OnScreenChanged += HandleScreenChanged;

            if (IsIntroScene()) return;

            // 서버 연결 탭 상태 줄 — 첫 시도 결과가 나올 때까지 "확인 중…"(씬에 구운 글은 옛 말투 — 스펙 2026-10-16 character-app-ui §3-5, 캐릭터 앱 C3)
            SetServerStatusText(OpenMascotAI.Intro.ServerCauseModel.CheckingLine, Color.yellow);

            // 캡처 가능 여부는 이 씬의 연결이 헬스 OK를 받은 뒤에 정한다 — 소프트 재시작(씬 재로드) 뒤 정적 값이 남아
            // 연결 전에 캡처가 허용되지 않게(D28). 첫 기동은 원래 false다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.cs` — `PostRestart` 근처:

바꾸기 전:
```csharp
        /// <summary>POST /restart — 성공하면 상태 줄을 "재시작중"으로, 실패하면 응답 코드로 오류 표정을 띄운다.</summary>
        private IEnumerator PostRestart()
        {
            using var req = new UnityWebRequest(httpRestartUrl, UnityWebRequest.kHttpVerbPOST);
            Authorize(req);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.timeout = 60; // 모델 리로드 시간 고려
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
            {
                _actionManager.LoadingCharacterAction(0);
                SetServerStatusText(Loc.T("재시작중.."), Color.yellow);
            }
            else
            {
                _actionManager.ErrorCharacterAction((int)req.responseCode, false);
                SetServerStatusText(Loc.T("오류 발생"), Color.red);
```
바꾼 뒤:
```csharp
        /// <summary>POST /restart — 성공하면 상태 줄을 "다시 시작하는 중…"으로, 실패하면 "서버를 다시 시작하지 못했어요"(응답 코드는 '▸ 자세히' — StatusDetail)와 오류 표정.</summary>
        private IEnumerator PostRestart()
        {
            using var req = new UnityWebRequest(httpRestartUrl, UnityWebRequest.kHttpVerbPOST);
            Authorize(req);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.timeout = 60; // 모델 리로드 시간 고려
            _restartDetail = "";
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
            {
                _actionManager.LoadingCharacterAction(0);
                SetServerStatusText(OpenMascotAI.Intro.ServerCauseModel.RestartingLine, Color.yellow);
            }
            else
            {
                _actionManager.ErrorCharacterAction((int)req.responseCode, false);
                _restartDetail = OpenMascotAI.Intro.ServerCauseModel.RestartDetail(req.responseCode, req.error);   // 서버 연결 탭 '▸ 자세히'(Cause 조각)
                SetServerStatusText(OpenMascotAI.Intro.ServerCauseModel.RestartFailedLine, Color.red);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.cs` — «/// <summary>"정상" 상태 줄 — 서버 버전 불일치면 꼬리를 »:

바꾸기 전:
```csharp
        /// <summary>"정상" 상태 줄 — 서버 버전 불일치면 꼬리를 붙이고 노란색(스펙 서버 업데이트 §4). 서버가 알려 준 외부 전송(API 모드·웹 검색)도
        /// 꼬리로 붙인다(F5, 구 서버는 없음). 헬스체크 전(_healthChecked=false)에는 Unknown이라도 꼬리를 붙이지 않는다 — 연결 직후 "확인 불가"가 잠깐 비치는 것 방지.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>"연결됨" 상태 줄(옛 "정상", 스펙 2026-10-16 character-app-ui §3-5) — 서버 버전 불일치면 꼬리를 붙이고 노란색(스펙 서버 업데이트 §4). 서버가 알려 준
        /// 외부 전송(외부 서비스·웹 검색)도 꼬리로 붙인다(F5, 구 서버는 없음). 헬스체크 전(_healthChecked=false)에는 Unknown이라도 꼬리를 붙이지 않는다 — 연결 직후
        /// "버전을 알 수 없어요"가 잠깐 비치는 것 방지.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.cs` — «SetServerStatusText(Loc.T("정상") + suffix»:

바꾸기 전:
```csharp
            SetServerStatusText(Loc.T("정상") + suffix, warn ? Color.yellow : new Color32(50, 205, 50, 255));
```
바꾼 뒤:
```csharp
            SetServerStatusText(OpenMascotAI.Intro.ServerCauseModel.ConnectedLine + suffix, warn ? Color.yellow : new Color32(50, 205, 50, 255));
```

상태등 풍선이 원인 줄을 붙이게:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/StatusLights.cs` — «// 서버 등 라벨에는 조용한 모드(F10)·외부 전송(F5)·단축키 등»:

바꾸기 전:
```csharp
// 서버 등 라벨에는 조용한 모드(F10)·외부 전송(F5)·단축키 등록 실패(F8/C9) 줄이, 리얼톡 등 라벨에는 방해 금지 줄(F13)이 붙고,
```
바꾼 뒤:
```csharp
// 서버 등 라벨에는 끊긴 원인 한 줄(ServerClient.CauseLine — "서버: 연결 끊김 — 서버가 꺼져 있어요", 캐릭터 앱 C3)과 조용한 모드(F10)·외부 전송(F5)·
// 단축키 등록 실패(F8/C9) 줄이, 리얼톡 등 라벨에는 방해 금지 줄(F13)이 붙고,
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/StatusLights.cs` — «// 서버 등 라벨 캐시 — 커서가 머무는 동안 매 프레임 문자열을 이어»:

바꾸기 전:
```csharp
        // 서버 등 라벨 캐시 — 커서가 머무는 동안 매 프레임 문자열을 이어 붙이지 않게 입력(연결·조용한 모드·외부 전송 줄)이 바뀔 때만 다시 만든다.
        string _serverLabel;
        ServerLink _serverLabelLink;
        bool _serverLabelQuiet;
        string _serverLabelLine;
```
바꾼 뒤:
```csharp
        string _causeLine = "";                   // 끊긴 원인 한 줄(ServerClient가 바뀔 때만 만든다 — 캐릭터 앱 C3)
        // 서버 등 라벨 캐시 — 커서가 머무는 동안 매 프레임 문자열을 이어 붙이지 않게 입력(연결·조용한 모드·외부 전송 줄·원인 줄)이 바뀔 때만 다시 만든다.
        string _serverLabel;
        ServerLink _serverLabelLink;
        bool _serverLabelQuiet;
        string _serverLabelLine;
        string _serverLabelCause;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/StatusLights.cs` — «_outboundLine = _server != null ? _serve»:

바꾸기 전:
```csharp
            _outboundLine = _server != null ? _server.OutboundLightLine : "";
            _retryIn = _serverLink == ServerLink.AccessThrottled && _server != null ? _server.AccessRetryInSec : 0;
```
바꾼 뒤:
```csharp
            _outboundLine = _server != null ? _server.OutboundLightLine : "";
            _causeLine = _server != null ? _server.CauseLine : "";
            _retryIn = _serverLink == ServerLink.AccessThrottled && _server != null ? _server.AccessRetryInSec : 0;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/StatusLights.cs` — «/// <summary>서버 등 라벨 — 연결 상태(잠시 막힘이면 남은 »:

바꾸기 전:
```csharp
        /// <summary>서버 등 라벨 — 연결 상태(잠시 막힘이면 남은 초) + 조용한 모드·외부 전송·단축키 실패 줄(StatusLightLabels.ServerDetail). 입력이 같으면 지난 문자열을 그대로 쓴다.</summary>
        string ServerLabel()
        {
            int hotkeyFails = OpenMascotAI.Capture.GlobalHotkey.FailedCount;
            if (_serverLabel == null || _serverLabelLink != _serverLink || _serverLabelQuiet != _quietOn
                || !ReferenceEquals(_serverLabelLine, _outboundLine) || _serverLabelRetry != _retryIn || _serverLabelHotkeyFails != hotkeyFails)
            {
                _serverLabelLink = _serverLink;
                _serverLabelQuiet = _quietOn;
                _serverLabelLine = _outboundLine;
                _serverLabelRetry = _retryIn;
                _serverLabelHotkeyFails = hotkeyFails;
                _serverLabel = StatusLightLabels.ServerDetail(_serverLink, _quietOn, _outboundLine, _retryIn, StatusLightLabels.HotkeyFailLine(hotkeyFails));
```
바꾼 뒤:
```csharp
        /// <summary>서버 등 라벨 — 연결 상태(잠시 막힘이면 남은 초, 끊겼으면 원인 한 줄) + 조용한 모드·외부 전송·단축키 실패 줄(StatusLightLabels.ServerDetail).
        /// 입력이 같으면 지난 문자열을 그대로 쓴다.</summary>
        string ServerLabel()
        {
            int hotkeyFails = OpenMascotAI.Capture.GlobalHotkey.FailedCount;
            if (_serverLabel == null || _serverLabelLink != _serverLink || _serverLabelQuiet != _quietOn
                || !ReferenceEquals(_serverLabelLine, _outboundLine) || !ReferenceEquals(_serverLabelCause, _causeLine)
                || _serverLabelRetry != _retryIn || _serverLabelHotkeyFails != hotkeyFails)
            {
                _serverLabelLink = _serverLink;
                _serverLabelQuiet = _quietOn;
                _serverLabelLine = _outboundLine;
                _serverLabelCause = _causeLine;
                _serverLabelRetry = _retryIn;
                _serverLabelHotkeyFails = hotkeyFails;
                _serverLabel = StatusLightLabels.ServerDetail(_serverLink, _quietOn, _outboundLine, _retryIn, StatusLightLabels.HotkeyFailLine(hotkeyFails), _causeLine);
```

- [ ] **Step 5: 서버 연결 탭 상태 카드의 덧붙임 줄(`ServerStatusExtras`)**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/ServerStatusExtras.cs
// 서버 연결 탭 상태 카드의 덧붙임 줄(스펙 2026-10-16 character-app-ui §3-5·§8-4·§8-6, 캐릭터 앱 C3) — 상태 줄("연결 끊김 — {원인}" 등, ServerClient가 쓴다) 바로 아래에:
// ① 관리 패널 줄 — 서버가 이 컴퓨터면 "서버 켜기·끄기와 서버 설정은 관리 패널에서 해요." + [관리 패널 열기](창 제목 → 포트 → 브라우저, Server/ControlPanelFinder —
//    아무것도 실행하지 않는다), 다른 PC면 버튼 대신 "서버 PC({주소})의 관리 패널에서 바꿀 수 있어요."(공통 §3).
// ② [관리 패널 열기]가 창도 포트도 찾지 못하면 "관리 패널이 꺼져 있어요. …" + [켜는 방법 보기 ↗](설명서 getting-started/install-server).
// ③ '▸ 자세히'(DetailToggle) — 끊겼을 때 시도한 주소·결과·원문·관리 패널을 찾은 결과, [서버 다시 시작]이 실패했을 때 응답 코드(ServerClient.StatusDetail).
// 컴포넌트는 서버 연결 페이지(ContentArea/Monitoring)에 붙어 그 페이지가 보이는 동안만 돈다: 0.5초마다 줄을 맞추고, 이 컴퓨터이고 끊겨 있으면 5초마다 관리 패널을
// 찾아 ServerClient.NotePanelFinding으로 넘긴다(상태 줄·상태등 풍선의 원인이 L2~L5로 바뀐다 — 늘 돌지 않는다, 스펙 §8-4).
// 줄은 자비스 탭의 비활성 RowTemplate(라벨 + 버튼)을 복제해 상태 카드(StatusCard) 안 상태 줄 바로 아래에 둔다(이름 앞붙이 SettingLevels.RuntimeRowPrefix — 베이커
// 순서 검사·기동 자가 점검·표지 없는 줄 찾기 밖, 카드의 기본 단계를 따른다). 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// 부르는 곳: UiRuntimeBootstrap.Install(숨긴 값 알림 뒤).
// EN: Extra rows under the Server connection tab status line — a control-panel row (open button on this computer, a hint for a remote
//     server), a not-running note with the manual link and a Details fold. While the page is visible it refreshes, and when the
//     server is local and disconnected it looks for the panel every 5 s and hands the finding to ServerClient.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Intro;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>서버 연결 탭 상태 카드의 관리 패널 줄·꺼져 있음 줄·'▸ 자세히' — 서버 연결 페이지 오브젝트에 붙는다.</summary>
    public sealed class ServerStatusExtras : MonoBehaviour
    {
        /// <summary>관리 패널 줄 오브젝트 이름(상태 카드 직계 자식 — 런타임 예약 앞붙이).</summary>
        public const string PanelRowName = SettingLevels.RuntimeRowPrefix + "PanelOpen";
        /// <summary>관리 패널이 꺼져 있다는 줄 이름.</summary>
        public const string NoteRowName = SettingLevels.RuntimeRowPrefix + "PanelNote";
        /// <summary>'▸ 자세히' 오브젝트 이름.</summary>
        public const string DetailName = SettingLevels.RuntimeRowPrefix + "StatusDetail";

        const string StatusRowName = "Status";   // 상태 카드의 상태 줄(서버 상태 · 값)
        const float RefreshInterval = 0.5f;      // 줄을 맞추는 간격(초)
        const float RowHeight = 44f;             // 덧붙임 줄 높이(px) — 글이 두 줄까지

        ServerClient _server;
        RectTransform _noteRow;
        TMP_Text _panelText;
        Button _openButton;
        DetailToggle _detail;
        string _shownDetail;
        float _nextRefresh, _nextLookup;

        /// <summary>
        /// 서버 연결 페이지의 상태 카드에 줄을 만든다(멱등 — 이미 있으면 그 줄을 쓴다). 카드·상태 줄·자비스 RowTemplate·ServerClient 가운데 하나라도 없으면 경고 한 줄과 null.
        /// </summary>
        public static ServerStatusExtras Install(RectTransform settingRt, ServerClient server)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/Monitoring") : null;
            var card = page != null ? page.Find("Viewport/Content/StatusCard") : null;
            var status = card != null ? card.Find(StatusRowName) : null;
            var template = settingRt != null
                ? settingRt.Find("ContentArea/Jarvis/Viewport/Content/Card/" + JarvisTabNames.RowTemplate) as RectTransform
                : null;
            if (status == null || template == null || server == null)
            {
                Debug.LogWarning("[SettingsView] 서버 연결 탭 상태 카드 덧붙임 생략 — 상태 줄 " + (status != null) + ", 자비스 RowTemplate " + (template != null)
                                 + ", ServerClient " + (server != null));
                return null;
            }
            var extras = page.GetComponent<ServerStatusExtras>() ?? page.gameObject.AddComponent<ServerStatusExtras>();
            return extras.Build(card, status, template, server) ? extras : null;
        }

        /// <summary>줄 셋을 상태 줄 바로 아래에 둔다(관리 패널 줄 → 꺼져 있음 줄(처음엔 숨김) → '▸ 자세히'). 템플릿 결손이면 false.</summary>
        bool Build(Transform card, Transform status, RectTransform template, ServerClient server)
        {
            _server = server;
            int at = status.GetSiblingIndex() + 1;
            var panelRow = CloneRow(card, template, PanelRowName, at, out _panelText, out _openButton);
            _noteRow = CloneRow(card, template, NoteRowName, at + 1, out var noteText, out var guideButton);
            if (_panelText == null || _openButton == null || noteText == null || guideButton == null)
            {
                Debug.LogWarning("[SettingsView] 서버 연결 탭 상태 카드 덧붙임 결손(자비스 RowTemplate의 Label·버튼)");
                return false;
            }
            SetButtonLabel(_openButton, ServerCauseModel.ActionLabel(CauseAction.OpenPanel));
            _openButton.onClick.AddListener(OnOpenPanel);
            noteText.text = ServerCauseModel.PanelNotRunning;
            SetButtonLabel(guideButton, ServerCauseModel.LinkLabel(CauseLink.InstallServer));
            guideButton.onClick.AddListener(() => ExternalLinks.OpenUrl(GuideSource.DocPageUrl(ServerCauseModel.LinkPage(CauseLink.InstallServer), Loc.Language)));
            _noteRow.gameObject.SetActive(false);
            var fontSource = status.GetComponentInChildren<TMP_Text>(true);
            var existing = card.Find(DetailName);
            _detail = existing != null ? existing.GetComponent<DetailToggle>() : DetailToggle.Create(card, fontSource, DetailName);
            if (_detail != null) _detail.transform.SetSiblingIndex(_noteRow.GetSiblingIndex() + 1);
            _shownDetail = null;
            Refresh();
            Debug.Log("[SettingsView] 서버 연결 탭 상태 카드 — 관리 패널 줄·'▸ 자세히' 설치(" + panelRow.name + ")");
            return true;
        }

        /// <summary>페이지가 다시 보이면 바로 맞추고 바로 찾는다.</summary>
        void OnEnable()
        {
            _nextRefresh = 0f;
            _nextLookup = 0f;
        }

        /// <summary>
        /// 페이지가 보이는 동안 — RefreshInterval마다 줄을 맞추고, 이 컴퓨터이고 끊겨 있으면 PanelRecheckSec마다 관리 패널을 찾는다(한 번에 하나 — ControlPanelFinder.Busy).
        /// </summary>
        void Update()
        {
            if (_server == null) return;
            float now = Time.unscaledTime;
            if (now >= _nextRefresh)
            {
                _nextRefresh = now + RefreshInterval;
                Refresh();
            }
            if (now >= _nextLookup && _server.IsLocalServer && !_server.IsConnected && !ControlPanelFinder.Busy)
            {
                _nextLookup = now + IntroFlowModel.PanelRecheckSec;
                StartCoroutine(ControlPanelFinder.Locate(r => { if (_server != null) _server.NotePanelFinding(r.Finding, r.Url); }));
            }
        }

        /// <summary>관리 패널 줄(이 컴퓨터 — 안내 + 버튼, 다른 PC — 그 PC의 관리 패널 안내)과 '▸ 자세히' 원문을 지금 상태로.</summary>
        void Refresh()
        {
            bool local = _server.IsLocalServer;
            string text = local ? ServerCauseModel.LocalPanelHint : ServerCauseModel.RemotePanelHint(_server.ConnectedHost);
            if (_panelText != null && _panelText.text != text) _panelText.text = text;
            if (_openButton != null && _openButton.gameObject.activeSelf != local) _openButton.gameObject.SetActive(local);
            if (!local && _noteRow != null && _noteRow.gameObject.activeSelf) _noteRow.gameObject.SetActive(false);
            var detail = _server.StatusDetail;
            if (_detail != null && detail != _shownDetail)
            {
                _shownDetail = detail;
                _detail.SetDetail(detail);
            }
        }

        /// <summary>[관리 패널 열기] — 창 제목 → 포트 → 브라우저(다른 창을 띄우기 직전 메인 창의 최상위를 내린다). 창도 포트도 없으면 꺼져 있음 줄을 보인다.</summary>
        void OnOpenPanel()
        {
            if (ControlPanelFinder.Busy || !isActiveAndEnabled) return;
            StartCoroutine(ControlPanelFinder.Open(ExternalLinks.BeforeExternalWindow, outcome =>
            {
                if (_noteRow != null) _noteRow.gameObject.SetActive(outcome == PanelOpenOutcome.NotRunning);
            }));
        }

        /// <summary>RowTemplate을 복제한 줄(이미 있으면 그 줄) — 높이 RowHeight, 라벨은 회색 보조 글·두 줄까지, 템플릿에 남은 영속 호출은 버린다.</summary>
        static RectTransform CloneRow(Transform card, RectTransform template, string name, int index, out TMP_Text label, out Button button)
        {
            var existing = card.Find(name) as RectTransform;
            var row = existing != null ? existing : (RectTransform)Instantiate(template.gameObject, card, false).transform;   // 템플릿이 비활성이라 복제본도 비활성
            row.name = name;
            row.SetSiblingIndex(Mathf.Min(index, card.childCount - 1));
            var le = row.GetComponent<LayoutElement>() ?? row.gameObject.AddComponent<LayoutElement>();
            le.minHeight = RowHeight;
            le.preferredHeight = RowHeight;
            row.sizeDelta = new Vector2(row.sizeDelta.x, RowHeight);
            label = row.Find(JarvisTabNames.Label)?.GetComponent<TMP_Text>();
            if (label != null)
            {
                label.color = UiTheme.TextSecondary;
                label.fontSize = UiTheme.FontMedium;
                label.textWrappingMode = TextWrappingModes.Normal;
                label.overflowMode = TextOverflowModes.Ellipsis;
                label.raycastTarget = false;
            }
            button = row.Find(JarvisTabNames.Button)?.GetComponent<Button>();
            if (button != null) button.onClick = new Button.ButtonClickedEvent();
            if (!row.gameObject.activeSelf) row.gameObject.SetActive(true);
            return row;
        }

        /// <summary>버튼 글(번역은 부르는 쪽 — ServerCauseModel).</summary>
        static void SetButtonLabel(Button button, string text)
        {
            var t = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
            if (t == null) return;
            t.text = text;
            t.color = UiTheme.TextPrimary;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs.meta`

```text
fileFormatVersion: 2
guid: 783195a943034d80b07586172e00c806
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — «SettingsUi.HiddenValuesNotice.InstallAll»:

바꾸기 전:
```csharp
            SettingsUi.HiddenValuesNotice.InstallAll(ctx.SettingRt);
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
```
바꾼 뒤:
```csharp
            SettingsUi.HiddenValuesNotice.InstallAll(ctx.SettingRt);
            // 서버 연결 탭 상태 카드(스펙 §3-5·§8-4·§8-6) — 관리 패널 줄([관리 패널 열기] 또는 그 PC 안내)·꺼져 있음 줄·'▸ 자세히', 끊겨 있으면 5초마다 관리 패널 찾기
            SettingsUi.ServerStatusExtras.Install(ctx.SettingRt, gm.ServerClient);
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
```

- [ ] **Step 6: 컴파일 확인, 남은 옛 말 찾기**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.StatusLightLabelsTests|OpenMascotAI.Intro.Tests.ServerCauseTests", "-testResults", "$Proj\Logs\c3_t7.xml", "-logFile", "$Proj\Logs\c3_t7.log")
Read-TestRun "$Proj\Logs\c3_t7.xml"
Show-CompileErrors "$Proj\Logs\c3_t7.log"
Get-ChildItem OpenMascotAI_Client/Assets/Scripts/OpenMascotAI -Recurse -Filter *.cs | Select-String -Pattern 'Loc\.T\("(정상|재시작중\.\.|오류 발생|API 모드|웹 검색 켬|접속 토큰이 맞지 않아요|서버 연결됨\(내장 DB\))"\)' | ForEach-Object { $_.Path + ":" + $_.LineNumber }
```

Expected: `total=56 passed=56 failed=0`(StatusLightLabels 14 + ServerCause 42), `error CS` 없음(서버 클라이언트·상태 카드·상태등이 컴파일된다), 옛 말 찾기는 한 줄만 — `…\Server\Downloads\AudioModelDownloader.cs:259`(말 시작·끝 감지 파일 받기 실패의 기본 갈래 '오류 발생' — 서버 상태 줄이 아니라 소리·마이크 탭의 받기 카드라 C4b 몫). 다른 줄이 나오면 그 자리의 옛 상태 말을 위 편집처럼 `ServerCauseModel`의 말로 바꾼다.

- [ ] **Step 7: 번역 표 — `sync` 한 번, 채움 하나**

```powershell
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +13 −14 → 969개`, `web: +0 −0 → 1702개`. 지운 것은 옛 상태 줄 말('정상'·'재시작중..'·'오류 발생'·'API 모드'·'웹 검색 켬'·'서버 연결됨(내장 DB)')·옛 접속 토큰 문구·옛 버전 꼬리·옛 하단 줄, 더한 것은 아래 채움의 항목이다(상태 줄의 '연결됨'·'서버를 다시 시작하지 못했어요'·'확인 중…'·'다시 시작하는 중…'은 Task 3에서 넣었거나 이미 있다).

채움 `fill_c3_t7_client.json`

```json
[
  {"ko": "'서버 연결' 탭은 [서버 설정 적용]으로 저장해요", "ctx": "", "en": "The 'Server connection' tab saves with [Apply]"},
  {"ko": "버전이 달라요(서버 {0} · 캐릭터 앱 {1}) — '업데이트' 탭에서 앱을 업데이트해 주세요", "ctx": "", "en": "Versions differ (server {0} · character app {1}) - update the app on the 'Update' tab"},
  {"ko": "버전이 달라요(서버 {0} · 캐릭터 앱 {1}) — 서버 PC에서 서버를 업데이트해 주세요", "ctx": "", "en": "Versions differ (server {0} · character app {1}) - update the server on the server PC"},
  {"ko": "서버 버전을 알 수 없어요(오래된 서버)", "ctx": "", "en": "Server version unknown (older server)"},
  {"ko": "서버 연결됨", "ctx": "", "en": "Server connected"},
  {"ko": "서버: 연결 끊김 — {0}", "ctx": "", "en": "Server: disconnected - {0}"},
  {"ko": "서버: 접속 코드가 맞지 않아요", "ctx": "", "en": "Server: the access code is wrong"},
  {"ko": "서버가 접속을 거절했어요. 설정 창 '서버 연결' 탭의 접속 코드를 확인해 주세요.", "ctx": "", "en": "The server refused the connection. Check the access code on the 'Server connection' tab of the settings window."},
  {"ko": "외부 서비스", "ctx": "", "en": "external service"},
  {"ko": "외부 서비스({0})", "ctx": "", "en": "external service ({0})"},
  {"ko": "웹 검색 켜짐", "ctx": "", "en": "web search on"},
  {"ko": "접속 코드가 맞지 않아요", "ctx": "", "en": "The access code is wrong"},
  {"ko": "접속 코드가 여러 번 틀려 잠시 기다리는 중이에요", "ctx": "", "en": "The access code was wrong several times - waiting a moment"}
]
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c3_t7_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `client: 13개 채움`, `[]`, `OK`.

- [ ] **Step 8: 정적 게이트 기준치 줄이기, 스크립트 테스트**

```powershell
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: 첫 실행 종료 코드 1 — 고쳐짐 21('접속 토큰' 금지어 한국어·영어 4씩과 옛 이름 4, '클라'·'캐릭터 앱' 이름 규칙 5, '서버 탭' 옛 이름 2, 'DB' 2), `위반 206건 · 기준치 227건 · 예외 0건 · 새 위반 0 · 고쳐짐 21`; `--prune` → `기준치 −21 · 예외 −0 → 기준치 206건`; 다시 → `위반 206건 · 기준치 206건 · 예외 0건 · 새 위반 0 · 고쳐짐 0`; `P+11 passed, S skipped`.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Cause.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Cause.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Access.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Transport.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/AccessToken.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/OutboundStatus.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/VersionCompat.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/StatusLightLabels.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/SettingsFooterModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/StatusLights.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/StatusLightLabelsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Server/AccessTokenTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Server/OutboundStatusTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/VersionCompatTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 서버 연결 탭 상태 줄·상태등 풍선에 끊긴 원인 한 줄(시작 화면과 같은 판정 — 접속 실패 뒤 /health 확인의 갈래와 탭이 보이는 동안 5초마다 찾은 관리 패널 상태, ServerClient.Cause), 상태 줄 말 확인 중…·연결됨·다시 시작하는 중…·서버를 다시 시작하지 못했어요(응답 코드는 '▸ 자세히'), 상태 카드에 관리 패널 줄([관리 패널 열기] — 이 컴퓨터일 때, 다른 PC는 그 PC 안내)·꺼져 있음 줄·'▸ 자세히'(ServerStatusExtras), 접속 코드·외부 서비스·웹 검색 켜짐·버전 꼬리 해요체·하단 줄 '서버 연결' 탭, 번역 표 sync, 정적 게이트 기준치 227 → 206 — 스펙 2026-10-16 character-app-ui §3-5·§5-2·§8-4·§8-6, 캐릭터 앱 C3

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 8: 전체 확인 — EditMode 전체·게이트·Win64 빌드·실빌드에서 원인 11칸·넘겨주기·자동 진행 멈춤·서버 연결 탭 상태 줄

**Files:** (코드 변경 없음 — 실패가 나오면 고친 커밋을 그 Task의 꼴로 더하고 이 Task를 다시 돈다. 결과 파일·캡처는 스크래치에만)

- [ ] **Step 1: EditMode 전체(스크래치 사본)**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c3_full.xml", "-logFile", "$Proj\Logs\c3_full.log")
Read-TestRun "$Proj\Logs\c3_full.xml"
Show-CompileErrors "$Proj\Logs\c3_full.log"
```

Expected: `total=B+125`(C2 끝이 3354면 3479), `failed=1`(Task 0과 같은 `OrtUnityEnvTest.GetOrtLibPathExists`만), `error CS` 없음.

- [ ] **Step 2: 스크립트 게이트·번역 표·관리 패널 테스트**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py missing web
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
```

Expected: `P+11 passed, S skipped`(Task 0 Step 5의 수에 +11 — C2 끝이면 `161 passed, 1 skipped`); `[]`; `[]`; `OK`; `위반 206건 · 기준치 206건 · 예외 0건 · 새 위반 0 · 고쳐짐 0`; 관리 패널 정적 테스트 Task 0과 같은 수 모두 통과.

- [ ] **Step 3: Win64 빌드(스크래치 사본 → 스크래치 빌드 폴더)**

```powershell
. "<스크래치>\c3unity\c3unity.ps1"
Sync-Scratch
Select-String -Path "$Proj\ProjectSettings\ProjectSettings.asset" -Pattern "^  productName:"
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$Tmp\omac3b", "-logFile", "$Proj\Logs\c3_build.log") -TimeoutMin 60
Select-String -Path "$Proj\Logs\c3_build.log" -Pattern "\[PlayerBuild\]"
Show-CompileErrors "$Proj\Logs\c3_build.log"
```

Expected: `productName: OpenMascotAI C3 Check`, `[PlayerBuild] Succeeded errors=0 …`, `error CS` 없음.

- [ ] **Step 4: 실빌드 준비 — 확인, 변수, 가짜 서버**

먼저 확인한다: ① 사용자의 캐릭터 앱이 켜져 있지 않아야 한다(Task 0 Step 33 ①과 같다 — 켜져 있으면 멈추고 보고, 대신 끄지 않는다). ② 스크래치 포트 47545·47990~47993을 다른 프로그램이 쓰지 않는다: `Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue`가 비어 있어야 한다(무엇이 있으면 멈추고 보고한다 — 그 포트의 프로그램을 끄지 않는다). 확인용 빌드는 서버 포트 47545(`c3run.py`의 기본)·관리 패널 포트 47990~47993(`-panelports`)만 본다 — 사용자의 서버(3545)·관리 패널(3990~4009)은 켜져 있어도 건드리지 않는다. 무인 확인은 [관리 패널 열기]를 누르지 않는다(창 제목 찾기가 사용자의 관리 패널 창을 앞으로 가져올 수 있다 — 사용자 실측 점검표 4). 앱은 바탕화면 위에 1~4분씩 뜬다(누르지 않는다).

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $B = "<스크래치>\c3build"; $O = "<스크래치>\c3out"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
function Start-Fake([string[]]$FakeArgs) { Start-Process -FilePath $PY -ArgumentList (@("<스크래치>\c3fake.py") + $FakeArgs) -PassThru -WindowStyle Hidden }
$PP = @("-panelports", "47990-47993")
# R1(다른 PC · 연결 거절)은 이 PC의 사설 주소로 만든다 — 그 자리에서 읽고 어디에도 적지 않는다(계획·보고·로그 요약에 나오지 않는다)
$Lan = (Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue | Where-Object { $_.IPAddress -notlike "127.*" -and $_.IPAddress -notlike "169.254.*" -and $_.PrefixOrigin -ne "WellKnown" } | Select-Object -First 1).IPAddress
if (-not $Lan) { $Lan = $env:COMPUTERNAME }
```

- [ ] **Step 5: 실빌드 — 이 컴퓨터의 원인(L1·L2·L2 모름·L4·L5 나)**

각 실행은 원인 화면이 뜬 지 1초 뒤 `[IntroDump] intro/<원인> shown rect=…` 한 줄과 글 쏟기를 남기면 끝난다.

```powershell
& $PY "<스크래치>\c3run.py" $B $O c_L1 --expect 1 --seconds 90 --log-has "원인 화면 — LocalOff" "[ControlPanel] 못 찾음 — 포트 47990~47993" -- -uitextdump "$O\c_L1.json" @PP
& $PY "<스크래치>\c3check.py" $R "$O\c_L1.json" --where-has "intro/LocalOff=서버가 꺼져 있어요" "intro/LocalOff=이 컴퓨터에서 서버가 실행되고 있지 않아요" "intro/LocalOff=서버 주소 바꾸기" "intro/LocalOff=켜는 방법 보기 ↗" "intro/LocalOff=다시 시도" "intro/LocalOff=서버 없이 시작" "intro/LocalOff=서버 없이 시작해도 돼요" "intro/LocalOff=▶ 자세히" --absent "관리 패널 열기"
$f = Start-Fake @("--panel-port", "47990", "--panel", "stopped")
& $PY "<스크래치>\c3run.py" $B $O c_L2 --expect 1 --seconds 90 --log-has "원인 화면 — LocalStopped" "[ControlPanel] 찾음 http://127.0.0.1:47990 — Stopped" -- -uitextdump "$O\c_L2.json" @PP
Stop-Process -Id $f.Id
& $PY "<스크래치>\c3check.py" $R "$O\c_L2.json" --where-has "intro/LocalStopped=서버가 아직 시작되지 않았어요" "intro/LocalStopped=관리 패널 홈에서 [시작]을 눌러 주세요" "intro/LocalStopped=관리 패널 열기"
$f = Start-Fake @("--panel-port", "47990", "--panel", "unknown")
& $PY "<스크래치>\c3run.py" $B $O c_L2u --expect 1 --seconds 90 --log-has "원인 화면 — LocalPanelUnknown" -- -uitextdump "$O\c_L2u.json" @PP
Stop-Process -Id $f.Id
& $PY "<스크래치>\c3check.py" $R "$O\c_L2u.json" --where-has "intro/LocalPanelUnknown=관리 패널 홈에서 서버 상태를 확인해 주세요"
$f = Start-Fake @("--panel-port", "47990", "--panel", "failed")
& $PY "<스크래치>\c3run.py" $B $O c_L4 --expect 1 --seconds 90 --log-has "원인 화면 — LocalFailed" -- -uitextdump "$O\c_L4.json" @PP
Stop-Process -Id $f.Id
& $PY "<스크래치>\c3check.py" $R "$O\c_L4.json" --where-has "intro/LocalFailed=서버를 켜지 못했어요" "intro/LocalFailed='문제' 카드에서 원인과 해결 방법을 확인해 주세요" "intro/LocalFailed=관리 패널 열기"
$f = Start-Fake @("--panel-port", "47990", "--panel", "ready")
& $PY "<스크래치>\c3run.py" $B $O c_L5b --expect 1 --seconds 90 --log-has "원인 화면 — LocalReadyUnreachable" -- -uitextdump "$O\c_L5b.json" @PP
Stop-Process -Id $f.Id
& $PY "<스크래치>\c3check.py" $R "$O\c_L5b.json" --where-has "intro/LocalReadyUnreachable=서버는 켜져 있는데 연결하지 못했어요" "intro/LocalReadyUnreachable=포트 번호가 서버와 같은지 확인해 주세요(기본 3545)" "intro/LocalReadyUnreachable=서버 주소 바꾸기"
```

Expected: 다섯 실행 모두 `shown 1개`·`Exception 줄 0개`·종료 코드 0, c3check 다섯 모두 종료 코드 0(머리 표시는 `▶ 자세히` — 앱 글꼴 Galmuri11에 ▸가 없어 부품이 ▶로 그린다, Task 5). 로그 요약의 원인 줄(`[Intro] 원인 화면 — LocalOff (Refused, 이 컴퓨터, 관리 패널 NotFound)` 꼴)에서 괄호 안 첫 낱말(닫힌 포트에 연결한 전송 오류의 갈래 — 스펙 §15)을 보고에 적는다(`Refused`를 바란다 — `TimedOut`·`Failed`여도 이 컴퓨터는 관리 패널로 원인을 가르니 결과는 같다). L1에 [관리 패널 열기]가 없고(꺼짐은 [서버 주소 바꾸기]) L2·L4에는 있다.

- [ ] **Step 6: 실빌드 — 켜는 중(L3 — 503과 관리 패널 '켜는 중')과 180초 넘김(L5 가)**

```powershell
$f = Start-Fake @("--health-port", "47545", "--health", "warming", "--seconds", "400")
& $PY "<스크래치>\c3run.py" $B $O c_L3 --expect 2 --seconds 300 --log-has "원인 화면 — Starting (WarmingUp" "원인 화면 — NotReadyTooLong" -- -uitextdump "$O\c_L3.json" @PP
Stop-Process -Id $f.Id
& $PY "<스크래치>\c3check.py" $R "$O\c_L3.json" --where-has "intro/Starting=서버를 켜는 중이에요…" "intro/Starting=대화 모델을 불러오고 있어요" "intro/Starting=서버 없이 시작" "intro/Starting=관리 패널 열기" "intro/NotReadyTooLong=서버가 3분 넘게 준비 중이에요" "intro/NotReadyTooLong=관리 패널에서 진행 상황을 확인해 주세요" "intro/NotReadyTooLong=다시 시도"
$f = Start-Fake @("--panel-port", "47990", "--panel", "starting")
& $PY "<스크래치>\c3run.py" $B $O c_L3p --expect 1 --seconds 90 --log-has "원인 화면 — Starting" "관리 패널 Starting" -- -uitextdump "$O\c_L3p.json" @PP
Stop-Process -Id $f.Id
```

Expected: `c_L3: shown 2개` — 처음 1초 뒤 켜는 중 화면(제목 "서버를 켜는 중이에요… 1초" 꼴 — 초가 올라간다, [다시 시도] 없이 [서버 없이 시작]·[관리 패널 열기]), 약 180초 뒤 L5 가 원인 화면([다시 시도]·[서버 없이 시작 (30초)]·[관리 패널 열기]); c3check 종료 코드 0. `c_L3p: shown 1개`(관리 패널이 '켜는 중'이고 포트가 닫혀 있어도 기다림 화면 — 연결 실패를 실패로 세지 않는다), 종료 코드 0.

- [ ] **Step 7: 실빌드 — 다른 PC·주소·접속 코드·다른 프로그램(R1·R2·R3 둘·A1·A2·O1)**

```powershell
& $PY "<스크래치>\c3run.py" $B $O c_R1 --set "server.ip=s:$Lan" --expect 1 --seconds 90 --log-has "원인 화면 — Remote" -- -uitextdump "$O\c_R1.json" @PP
& $PY "<스크래치>\c3check.py" $R "$O\c_R1.json" --where-has "intro/RemoteRefused=가 연결을 받지 않아요" "intro/RemoteRefused='기기 연결'에서 '다른 기기에서 접속 허용'을 켰는지" "intro/RemoteRefused=서버 주소 바꾸기" --absent "관리 패널 열기"
& $PY "<스크래치>\c3run.py" $B $O c_R2 --set server.ip=s:192.0.2.1 --expect 1 --seconds 90 --log-has "원인 화면 — RemoteUnreachable" -- -uitextdump "$O\c_R2.json" @PP
& $PY "<스크래치>\c3check.py" $R "$O\c_R2.json" --where-has "intro/RemoteUnreachable=서버 PC(192.0.2.1)에 닿지 못했어요" "intro/RemoteUnreachable=Windows 방화벽" "intro/RemoteUnreachable=방화벽 여는 방법 ↗"
& $PY "<스크래치>\c3run.py" $B $O c_R3 --set server.ip=s:no-such-host.invalid --expect 1 --seconds 90 --log-has "원인 화면 — AddressNotFound" -- -uitextdump "$O\c_R3.json" @PP
& $PY "<스크래치>\c3check.py" $R "$O\c_R3.json" --where-has "intro/AddressNotFound='no-such-host.invalid'라는 주소를 찾지 못했어요" "intro/AddressNotFound=서버 PC 관리 패널의 '기기 연결'에 나오는 주소를 넣어 주세요"
& $PY "<스크래치>\c3run.py" $B $O c_R3f --set "server.ip=s:bad host" --expect 1 --seconds 90 --log-has "원인 화면 — AddressInvalid (BadAddress" -- -uitextdump "$O\c_R3f.json" @PP
& $PY "<스크래치>\c3check.py" $R "$O\c_R3f.json" --where-has "intro/AddressInvalid=서버 주소의 형식이 맞지 않아요"
foreach ($c in @(@("401", "AccessRejected", "서버가 접속을 거절했어요", "접속 코드 넣기"), @("429", "AccessThrottled", "잠시 접속이 막혔어요", "접속 코드 넣기"), @("404", "OtherProgram", "이 주소에서 다른 프로그램이 대답했어요", "서버 주소 바꾸기"))) {
  $f = Start-Fake @("--health-port", "47545", "--health", $c[0])
  & $PY "<스크래치>\c3run.py" $B $O "c_$($c[1])" --expect 1 --seconds 90 --log-has "원인 화면 — $($c[1])" -- -uitextdump "$O\c_$($c[1]).json" @PP
  Stop-Process -Id $f.Id
  & $PY "<스크래치>\c3check.py" $R "$O\c_$($c[1]).json" --where-has "intro/$($c[1])=$($c[2])" "intro/$($c[1])=$($c[3])"
}
```

Expected: 일곱 실행 모두 `shown 1개`·`Exception 줄 0개`·종료 코드 0, c3check 모두 종료 코드 0. R1은 `원인 화면 — RemoteRefused (Refused, 다른 PC)`를 바란다 — `RemoteUnreachable (TimedOut, …)`으로 나오면 이 PC의 방화벽이 자기 사설 주소로 가는 연결을 막은 것이니 보고에 적고 진행한다(그때 c3check의 R1 줄은 실패한다 — 그 줄만 R2 문구로 바꿔 다시 본다). R2의 괄호 안 낱말(`TimedOut`을 바란다)과 R3의 `NameNotResolved`가 스펙 §15의 확인이다 — 다르면 보고에 적는다(원인은 같다). R1·R2·R3에는 [관리 패널 열기]가 없다(다른 PC). 접속 코드 둘은 [접속 코드 넣기], 다른 프로그램은 [서버 주소 바꾸기].

- [ ] **Step 8: 실빌드 — 넘겨주기([서버 주소 바꾸기]·[접속 코드 넣기])와 서버 연결 탭 상태 줄**

```powershell
& $PY "<스크래치>\c3run.py" $B $O c_addr --expect 3 --seconds 150 --log-has "-introaction ChangeAddress — 원인별 버튼을 대신 누른다" "[Handoff] ServerAddress shown" "서버 연결 탭 상태 카드 — 관리 패널 줄" -- -uitextdump "$O\c_addr.json" @PP -introaction address -settingstab "Server" -settingstabdelay 14
& $PY "<스크래치>\c3check.py" $R "$O\c_addr.json" --where settings/Monitoring --where-has "settings/Monitoring=연결 끊김 — 서버가 꺼져 있어요" "settings/Monitoring=서버 켜기·끄기와 서버 설정은 관리 패널에서 해요." "settings/Monitoring=관리 패널 열기" "settings/Monitoring=▶ 자세히"
$f = Start-Fake @("--health-port", "47545", "--health", "401", "--seconds", "300")
& $PY "<스크래치>\c3run.py" $B $O c_code --expect 3 --seconds 150 --log-has "-introaction EnterAccessCode — 원인별 버튼을 대신 누른다" "[Handoff] AccessCode shown" -- -uitextdump "$O\c_code.json" @PP -introaction code -settingstab "Server" -settingstabdelay 14
Stop-Process -Id $f.Id
& $PY "<스크래치>\c3check.py" $R "$O\c_code.json" --where-has "settings/Monitoring=접속 코드가 맞지 않아요"
$f = Start-Fake @("--panel-port", "47990", "--panel", "stopped", "--seconds", "300")
& $PY "<스크래치>\c3run.py" $B $O c_tab_L2 --expect 3 --seconds 180 -- -uitextdump "$O\c_tab_L2.json" @PP -settingstab "Server,Server" -settingstabdelay 6 -settingstabstep 8
Stop-Process -Id $f.Id
& $PY "<스크래치>\c3check.py" $R "$O\c_tab_L2.json" --where-has "settings/Monitoring=연결 끊김 — 서버가 아직 시작되지 않았어요"
```

Expected: `c_addr: shown 3개`(`[IntroDump] intro/LocalOff` → 대신 누름 → `[Handoff] ServerAddress shown`(설정 창이 '서버 연결' 탭으로 열리고 서버 주소 칸에 커서 — 캡처로 본다) → `[DebugArgs] -settingstab Server shown`), c3check 종료 코드 0 — 상태 줄 "연결 끊김 — 서버가 꺼져 있어요"(서버 연결 탭이 보이는 동안 관리 패널을 찾아 못 찾음 — L1), 상태 카드의 관리 패널 줄·[관리 패널 열기]·'▸ 자세히'. `c_code: shown 3개`, 종료 코드 0 — 메인 화면도 401을 접속 코드 거부로 보고 상태 줄이 "접속 코드가 맞지 않아요". `c_tab_L2: shown 3개`(시작 화면 L2가 30초 뒤 스스로 넘어간 뒤 서버 연결 탭 두 번), 종료 코드 0 — 탭이 찾은 관리 패널 상태('멈춤')로 상태 줄이 "연결 끊김 — 서버가 아직 시작되지 않았어요"(첫 쏟기는 찾기 전이라 "…서버가 꺼져 있어요"일 수 있다 — 둘째가 본다).

- [ ] **Step 9: 실빌드 — '▸ 자세히'를 펼치면 자동 진행이 멈춘다, 영어**

```powershell
& $PY "<스크래치>\c3run.py" $B $O c_details --seconds 50 --log-has "[IntroDump] intro/LocalOff+details shown" --log-lacks "[SettingsView] 설치" -- -uitextdump "$O\c_details.json" @PP -introaction details
& $PY "<스크래치>\c3run.py" $B $O c_en_L1 --expect 1 --seconds 90 -- -uilang en -uitextdump "$O\c_en_L1.json" @PP
& $PY "<스크래치>\c3check.py" $R "$O\c_en_L1.json" --where-has "intro/LocalOff=The server is off" "intro/LocalOff=Change server address" "intro/LocalOff=How to turn it on ↗" "intro/LocalOff=Try again" "intro/LocalOff=Start without server" "intro/LocalOff=▶ Details"
& $PY "<스크래치>\c3run.py" $B $O c_en_R2 --set server.ip=s:192.0.2.1 --expect 1 --seconds 90 -- -uilang en -uitextdump "$O\c_en_R2.json" @PP
& $PY "<스크래치>\c3check.py" $R "$O\c_en_R2.json" --where-has "intro/RemoteUnreachable=Couldn't reach the server PC (192.0.2.1)" "intro/RemoteUnreachable=How to open the firewall ↗"
```

Expected: `c_details` 종료 코드 0 — 50초 동안 시작 화면에 머문다(펼친 '▸ 자세히'가 30초 자동 진행을 멈춰 메인 화면 설치 줄이 없다). `c_en_L1`·`c_en_R2`: `shown 1개`, c3check 종료 코드 0 — 영어 문구(관리 패널과 같은 말: Start without server · Change server address · Open control panel · Enter access code · Try again — 스펙 §5-3).

- [ ] **Step 10: 정리**

가짜 서버가 남았으면 끄고(명령 줄에 `c3fake.py`가 든 파이썬만 — Windows PowerShell 5.1의 `Get-Process`에는 명령 줄이 없어 CIM으로 본다), 스크래치 빌드만 끈다(경로로 골라 사용자 앱을 끄지 않게):

```powershell
Get-CimInstance Win32_Process -Filter "Name = 'python.exe'" | Where-Object { $_.CommandLine -like "*c3fake.py*" } | ForEach-Object { Stop-Process -Id $_.ProcessId }
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c3build*" } | Stop-Process
Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue
```

Expected: 마지막 줄이 비어 있다(스크래치 포트를 아무도 듣지 않는다). 빌드 폴더의 `settings.json`(R1의 사설 주소가 남는다)·로그는 Task 9 끝에 지운다.

---

### Task 9: '후' 캡처(시작 화면 원인 화면 × 한국어·영어, 넘겨받은 서버 연결 탭), 금지어 수(보고용), 정리, 사용자 실측 점검표

스펙 §10-5·§11: 화면이 바뀌는 단계마다 '후' 세트를 찍는다 — 이 단계는 시작 화면 원인 화면(C2 계획이 C3로 미룬 원인 셋보다 넓게)과 넘겨받은 서버 연결 탭. 캡처는 창 사각형만 찍는다(시작 화면은 내용 사각형 — 진행 바·상태 글·버튼 줄·묶음 + 여백 24px, 설정 창은 창 사각형). 시작 화면은 반투명(바탕 82%)이라 뒤의 바탕화면이 흐리게 비칠 수 있다 — 캡처·글 쏟기 파일은 스크래치에만 두고 커밋하지 않으며 보고에도 옮기지 않는다. R1(이 PC의 사설 주소가 제목에 나온다)은 찍지 않는다. 확인용 `settings.json`은 표시 모니터를 바꾸지 않는다(주 모니터 — 사각형이 화면 좌표와 맞는다, C2와 같은 전제).

**Files:** (코드 변경 없음 — 결과는 보고만)

- [ ] **Step 1: '후' 캡처 — 시작 화면(한국어)**

Task 8 Step 4의 확인·변수를 다시 본다(`$PY`·`$B`·`$O`·`$R`·`Start-Fake`·`$PP`):

```powershell
$A = "$O\after"
$PD = @("-panelports", "47990-47993", "-uitextdump", "$A\cap.json")   # 글 쏟기를 켜야 시작 화면이 [IntroDump] … shown rect= 줄(캡처 사각형)을 남긴다
& $PY "<스크래치>\c3run.py" $B $A s_L1 --shots --expect 1 --seconds 90 -- @PD
& $PY "<스크래치>\c3run.py" $B $A s_details --shots --expect 2 --seconds 90 -- @PD -introaction details
foreach ($p in @(@("stopped", "s_L2"), @("failed", "s_L4"), @("ready", "s_L5b"), @("starting", "s_L3p"))) {
  $f = Start-Fake @("--panel-port", "47990", "--panel", $p[0])
  & $PY "<스크래치>\c3run.py" $B $A $p[1] --shots --expect 1 --seconds 90 -- @PD
  Stop-Process -Id $f.Id
}
foreach ($h in @(@("warming", "s_L3"), @("401", "s_A1"), @("404", "s_O1"))) {
  $f = Start-Fake @("--health-port", "47545", "--health", $h[0])
  & $PY "<스크래치>\c3run.py" $B $A $h[1] --shots --expect 1 --seconds 90 -- @PD
  Stop-Process -Id $f.Id
}
& $PY "<스크래치>\c3run.py" $B $A s_R2 --shots --set server.ip=s:192.0.2.1 --expect 1 --seconds 90 -- @PD
& $PY "<스크래치>\c3run.py" $B $A s_R3 --shots --set server.ip=s:no-such-host.invalid --expect 1 --seconds 90 -- @PD
& $PY "<스크래치>\c3run.py" $B $A s_addr --shots --expect 2 --seconds 120 -- @PD -introaction address
```

Expected: 모두 `shown`이 기대 수(`s_details`·`s_addr` 2, 나머지 1)·`Exception 줄 0개`. `<스크래치>\c3out\after\`의 그림을 열어 본다: 제목이 굵고(실패는 빨강, 켜는 중은 흰색) 본문이 한두 줄로 감기며 버튼 줄과 겹치지 않는다, [다시 시도] [서버 없이 시작 (N초)] 아래 원인별 버튼·링크가 한 줄로 가운데, '▶ 자세히'(빈 네모가 아니다)가 진행 바 왼쪽 끝에 맞고, 맨 아래 안내가 잘리지 않는다; 링크 끝 ↗는 앱 글꼴에 없어 TMP 그림 글자(EmojiOne — 파란 칸)로 그려진다(이 단계는 그대로 둔다 — 이 계획에서 정한 것); 켜는 중(`s_L3`·`s_L3p`)은 [다시 시도]가 없고 바가 흐른다; `s_details` 첫 그림은 접힌 화면(검사 인자는 1초 뒤에 펼친다), 둘째 그림은 펼친 원문(시도한 주소·결과·원문·관리 패널)과 [복사]가 보이고 맨 아래 안내가 그 아래로 밀려나 겹치지 않으며(캡처 사각형도 함께 커진다) [서버 없이 시작]에 남은 초가 없다(멈춤); `s_addr` 첫 그림은 원인 화면(대신 누르기는 1초 뒤), 둘째 그림은 설정 창 '서버 연결' 탭(맨 아래 '고급 설정에서 바꾼 값이 1개 있어요 (포트 번호)'는 확인용 포트 47545 때문이다 — 정상) — 서버 주소 칸에 커서(깜빡임이라 찍히지 않을 수 있다 — 로그 `[Handoff] ServerAddress shown`이 본다), 상태 카드 아래 관리 패널 줄·[관리 패널 열기](첫 확인 전이라 상태 줄 꼬리·'▶ 자세히'는 아직 없을 수 있다 — Task 8 Step 8의 14초 뒤 글 쏟기가 본다). 화면이 1080p가 아니어도(캔버스 기준 1920×1080 크기 맞춤) 묶음이 화면 밖으로 나가지 않는다.

- [ ] **Step 2: '후' 캡처 — 시작 화면(영어)**

Task 8 Step 4의 변수와 Step 1의 `$A`·`$PD`를 쓴다(새 셸이면 Task 8 Step 4의 블록을 다시 돌린다):

```powershell
$A = "$O\after"
$PD = @("-panelports", "47990-47993", "-uitextdump", "$A\cap.json")
& $PY "<스크래치>\c3run.py" $B $A e_L1 --shots --expect 1 --seconds 90 -- -uilang en @PD
$f = Start-Fake @("--panel-port", "47990", "--panel", "stopped")
& $PY "<스크래치>\c3run.py" $B $A e_L2 --shots --expect 1 --seconds 90 -- -uilang en @PD
Stop-Process -Id $f.Id
& $PY "<스크래치>\c3run.py" $B $A e_R2 --shots --set server.ip=s:192.0.2.1 --expect 1 --seconds 90 -- -uilang en @PD
$f = Start-Fake @("--health-port", "47545", "--health", "401")
& $PY "<스크래치>\c3run.py" $B $A e_A1 --shots --expect 1 --seconds 90 -- -uilang en @PD
Stop-Process -Id $f.Id
```

Expected: 넷 다 `shown 1개`. 영어 제목·본문이 감기며 넘치지 않고, 버튼 글(Change server address · Open control panel · Enter access code · Try again · Start without server (N s))이 버튼 안에 들어간다(원인별 버튼은 글에 맞춰 넓어진다).

- [ ] **Step 3: 금지어 수 — 기준치와 견주기(보고용)**

Task 8의 글 쏟기 파일로:

```powershell
foreach ($n in "c_L1", "c_L2", "c_L3", "c_L4", "c_L5b", "c_R2", "c_R3", "c_AccessRejected", "c_OtherProgram", "c_addr", "c_en_L1") { & $PY "<스크래치>\c3check.py" $R "$O\$n.json" }
& $PY scripts/ui/check_client_copy.py --list
```

Expected: 모두 종료 코드 0(표지 없는 줄 0). 원인 화면(`intro/…`)의 금지어 위반은 0건이어야 한다(이 단계가 쓴 문구 — 0이 아니면 무엇인지 보고에 적는다). 정적 게이트는 206(C2 끝 267에서 −61: 시작 화면 합니다체·VAD·옛 서버 실패 문구·접속 토큰·'클라'·'서버 탭'·DB). 보고에 아래 꼴의 표를 적는다:

| 모음 | 위반(C3 뒤) | 비고 |
|---|---|---|
| 시작 화면 원인 화면(`intro/…` 9칸 + 영어) | … | 0을 바란다 |
| 서버 연결 탭(`settings/Monitoring` — `c_addr`) | … | C4c가 행 이름('서버 IP'·'접속 토큰')을 고친다 |
| 정적 게이트 | 206 | 267 → 206 |

- [ ] **Step 4: 정리**

가짜 서버·스크래치 빌드를 끈다(Task 8 Step 10과 같다). 빌드 폴더의 확인용 설정·로그를 지운다 — R1 실행이 이 PC의 사설 주소를 `settings.json`에 남겼다:

```powershell
Remove-Item "$B\settings.json" -ErrorAction SilentlyContinue
Get-ChildItem $O -Filter "c_R1*" | Remove-Item
Remove-Item "HKCU:\Software\MelissaIndustry\OpenMascotAI C3 Check" -Recurse -ErrorAction SilentlyContinue
Remove-Item "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI C3 Check" -Recurse -ErrorAction SilentlyContinue
Test-Path "$B\settings.json", "HKCU:\Software\MelissaIndustry\OpenMascotAI C3 Check", "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI C3 Check"
```

Expected: `False`·`False`·`False`(경로 끝이 `OpenMascotAI C3 Check`인 것만 지운다 — 사용자 앱의 `…\OpenMascotAI`는 건드리지 않는다). 정션 `%TEMP%\omac3`·`%TEMP%\omac3b`는 다음 단계가 쓸 수 있으니 그대로 둔다(지울 때는 `cmd /c rmdir "%TEMP%\omac3"` — 정션만 지워지고 스크래치 사본은 남는다). 캡처·글 쏟기 파일은 커밋하지 않는다. `git status --short`에 이 계획의 커밋 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

- [ ] **Step 5: 사용자 실측 점검표(보고에 그대로 싣는다)**

이 단계는 시작 화면과 서버 연결 탭이 바뀐다. 무인 확인(Task 0·8·9)이 보지 못하는 손 조작을 사용자가 실제 앱(빌드)에서 본다:

1. (C2 검토 후속) 트레이 '설정 초기화…' → 일반 탭 맨 아래 빨간 카드 → [초기화]를 누르면 확인 카드가 화면 안에 보인다(아래로 스크롤된다) → [취소]로 닫힌다(초기화는 하지 않는다). 잠금 탭 [잠그기]의 확인 카드도 보인다 → [취소].
2. (C2 검토 후속) 숨긴 값 알림 [보기]를 누르고 1초 안에 다른 탭으로 갔다 돌아와도 강조색(파랑)이 남지 않는다. [보기]를 두 번 빨리 눌러도 글자가 원래 색으로 돌아온다. 화면 품질 '높음'을 써 온 사용자에게 그래픽 탭 "고급 설정에서 바꾼 값이 1개 있어요 (최대 프레임)"이 뜨지 않는다(최대 프레임을 직접 바꾼 적이 없으면).
3. (C1·C2 검토 후속) 고급을 켠 채 캐릭터 탭 반응 카드에서 '대기 모션'을 끄면 그 아래 "고급" 소제목이 무작위·고정 칸과 함께 사라지고, 켜면 다시 나타난다. 트레이 '앱 다시 시작' 뒤 숨긴 값 알림 [보기]로 고급을 켜면 메뉴 아래 스위치도 켜짐으로 바뀐다.
4. 서버를 끄고(관리 패널 [멈춤]) 캐릭터 앱을 켜면 시작 화면이 "서버가 아직 시작되지 않았어요 / 관리 패널은 켜져 있어요. 관리 패널 홈에서 [시작]을 눌러 주세요." + [관리 패널 열기]를 보인다. [관리 패널 열기] → 관리 패널 창이 시작 화면 위로 온다(최소화돼 있으면 복원). 관리 패널 창을 닫고(브라우저 모드로 돌던 경우) 누르면 기본 브라우저로 관리 패널이 열린다. 관리 패널까지 끄고 누르면 아무것도 켜지지 않고 버튼 아래 "관리 패널이 꺼져 있어요. 서버를 켜는 방법은 설명서를 봐 주세요." + [켜는 방법 보기 ↗].
5. 원인 화면에서 원인별 버튼·링크·'▸ 자세히'를 누르면 [서버 없이 시작 (N초)]의 초가 사라지고 넘어가지 않는다. [다시 시도]·[서버 없이 시작]은 그대로 동작한다. 링크를 누르면 브라우저가 시작 화면 위에 뜬다. '▸ 자세히' → [복사] → 메모장에 붙여 원문(시도한 주소·결과·관리 패널)이 들어간다.
6. 관리 패널 홈에서 [시작]을 누른 직후 캐릭터 앱을 켜면 "서버를 켜는 중이에요… N초"(초가 올라간다, [다시 시도] 없음)를 보이다 서버가 준비되면 저절로 넘어간다.
7. 서버 주소에 다른 PC의 틀린 주소(예: 192.0.2.1)를 넣고 켜면 "서버 PC(192.0.2.1)에 닿지 못했어요" + [서버 주소 바꾸기] + [방화벽 여는 방법 ↗]. [서버 주소 바꾸기] → 메인 화면이 뜨고 설정 창 '서버 연결' 탭의 서버 주소 칸에 커서가 있다 → 고쳐서 [서버 설정 적용] → 다시 연결된다(이 단계의 서버 연결 탭은 [서버 설정 적용]으로 저장 — [확인]은 C5). 다른 PC 서버를 쓰면 상태 카드에 버튼 대신 "서버 PC(주소)의 관리 패널에서 바꿀 수 있어요."
8. 다른 PC 서버에 접속 코드를 틀리게 넣으면 시작 화면 "서버가 접속을 거절했어요" + [접속 코드 넣기] → 접속 코드 칸에 커서. 여러 번 틀리면 "잠시 접속이 막혔어요".
9. 연결된 뒤 서버를 끄면: 서버 연결 탭 상태 줄 "연결 끊김 — 서버가 꺼져 있어요", 상태등(서버) 풍선 "서버: 연결 끊김 — 서버가 꺼져 있어요". 관리 패널만 켜 둔 채 서버를 멈추고 서버 연결 탭을 열면 몇 초 안에 "…서버가 아직 시작되지 않았어요"로 바뀐다. 연결되면 "연결됨 · 외부 서비스(…) · 웹 검색 켜짐"(그 기능을 쓸 때만)과 버전이 다르면 "· 버전이 달라요(서버 … · 캐릭터 앱 …) — …".
10. 서버가 꺼진 상태에서 서버 연결 탭 [서버 다시 시작] → 확인 → "서버를 다시 시작하지 못했어요" + '▸ 자세히'에 원문.
11. 영어(설정 → 언어 English): 시작 화면 문구·버튼이 잘리지 않는다(특히 받기 실패 화면 [Start without speech recognition]).
12. 알고 있는 과도기(다음 단계): 서버 연결 탭의 행 이름('서버 IP'·'접속 토큰'·빈칸 안내 '고유 IP 입력')과 [MyIP]는 C4c, [서버 설정 적용] 숨김과 [확인]으로 저장은 C5, 캐릭터 탭의 [관리 패널 열기] 안내 줄은 C4a. 상태 줄은 처음 몇 초 "확인 중…"(씬에 구운 옛 글 "확인중.."은 C4c가 굽는다).
13. 원인 화면의 설명서 링크 끝 ↗가 파란 칸(그림 글자)으로 보인다 — 앱 글꼴에 ↗가 없어서다(이 계획에서 정한 것). 거슬리면 다음 단계에서 글꼴·글자를 정한다. '▸ 자세히'는 앱 글꼴에서 ▶·▼로 보인다(빈 네모가 아니어야 한다).

---

## 이 계획에서 정한 것(스펙이 정하지 않은 부분)

- **Task 나눔(0 + 9개)**: C1·C2 검토 후속을 Task 0의 커밋 넷(0a 정적 게이트·프리팹 글자, 0b 설정 줄 보임 판정 순수화, 0c 작은 셋, 0d C2 후속)과 그 끝의 독립 확인(EditMode 전체·게이트·Win64 빌드·실빌드 셋)으로 묶어 C3의 다른 일보다 먼저 내보낼 수 있게 했다. 그 뒤 순수 판정(1 연결 결과 → 2 관리 패널 계약 → 3 원인·문구) → 서비스(4 찾기·열기) → 화면(5 시작 화면) → 넘겨받기(6) → 연결된 뒤(7) → 전체 확인(8) → 캡처·정리·점검표(9). 패널 찾기를 화면보다 먼저 둔 것은 시작 화면·서버 연결 탭(그리고 C4a 캐릭터 탭)이 같은 서비스를 쓰기 때문이다(스펙 §11의 3).
- **0a — 합니다체 '…니까'**: 물음만 잡는다 — 뒤가 글 끝·문장부호·닫는 따옴표·괄호·줄바꿈일 때. 띄어쓰기·쉼표가 뒤따르는 '…니까'(까닭 — "꺼져 있으니까 켜 주세요")는 이어지는 말이라 뺀다('니다'는 지금처럼 띄어쓰기·쉼표 앞도 잡는다). 저장소 전체에서 넓힌 규칙이 새로 잡는 글은 "종료 하시겠습니까?" 하나다(계획 검증 기록). 그 글은 확인 대화 상자 프리팹의 본문 기본 글로 화면에 나오지 않지만(씬의 인스턴스가 모두 덮어쓰거나 지운다) 번역 표·게이트에 남아, 손 편집 대신 설정 베이커의 글자 표(`SettingsLayoutSpec.PrefabTexts` — 프리팹·경로·옛 글·새 글)와 새 진입점 `SettingsLayoutBaker.BakePrefabTexts`(씬을 열지 않는다, `Bake`도 같은 단계를 지난다, SelfCheck가 저장된 프리팹을 다시 열어 본다, 옛 글도 새 글도 아니면 드리프트 예외)로 굽는다. 새 글은 사용자 지시의 예 "종료할까요?", 영어는 옛 영어 그대로(Are you sure you want to exit?). `--write-baseline`은 기준치가 비어 있지 않으면 `--force`가 있어야 한다.
- **0b — 순수로 옮긴 판정**: 단계 × 상황(`LevelVisibility` — 단계가 숨길 때 그 순간의 활성을 상황으로 기억, 숨긴 동안 바뀐 상황은 기억만, 단계가 숨기지 않은 줄의 활성은 건드리지 않음, 지금 상황 `ContextVisibleNow`), 카드 단계(씬에 실제로 있는 행 가운데 가장 잘 보이는 단계)·따로 표지 달기(`SettingLevels.CardLevel`·`NeedsOwnTag`), 고급 전용 탭 판정·메뉴 칸 보임(버튼 바로 앞 구분선만 버튼과 함께)·끈 뒤 옮겨 갈 탭·"고급" 소제목 보임(`SettingsViewRules`). 소제목은 뒤 고급 줄이 상황으로 모두 숨으면 숨긴다(C2 검토 M2 — 단계로 숨는 것은 소제목 자신의 고급 표지가 맡고 둘을 `SetContext`로 합친다). 줄의 상황이 바뀌면(`SettingLevelTag.SetContext`) 소제목을 다시 맞춘다. 정적 상태는 `UiRuntimeBootstrap.Install` 첫머리의 `ResetForScene`이 비운다(루트·컨트롤러·설치 표식·소제목 목록·`ViewChanged`) — `-uiview` 실행에서 스위치로 바꾼 보기는 그 실행 동안 남긴다. 설치 로그에 "뒤 줄이 모두 숨어 감춘 곳 N"을 붙여 실빌드가 볼 수 있게 했다.
- **0d — 숨긴 값 알림의 옛 기본값(사용자 대신 정함)**: 최대 프레임 0.3(K4 전 기본값, K11 이관 밖의 높음 이상 프리셋에 남는다)과 캐릭터 말투(LoRA) 끔(2026-08-27 전 기본값)은 그 값이 저장돼 있어도 '바꾼 값'으로 세지 않는다 — 사용자가 바꾼 적 없는 값이 대부분이라 거짓 알림을 없애는 쪽을 골랐다(일부러 그 값으로 바꾼 사용자도 알림을 받지 않는 대가가 있다). 확인 카드가 보이게 스크롤하는 일은 이미 테스트된 `ScrollRevealMath` 위의 런타임이라 새 테스트 없이 실측 점검표 1로. [보기]는 보기를 적용한 다음 프레임에 보이는 첫 바뀐 칸, 모두 상황으로 숨었으면 첫 칸의 카드.
- **판정 순서(스펙 §8-1)**: 관리 패널은 서버 주소가 이 컴퓨터이고 `/health`에 응답이 없을 때만 찾는다 — 503·401·429·다른 응답이면 그 응답이 원인을 말한다. 503으로 시작한 켜는 중 기다림에서도 이 컴퓨터면 5초마다 관리 패널을 본다(서버가 포트를 닫으면 패널 상태로 원인을 가르려고). 관리 패널을 찾지 않은 이 컴퓨터의 무응답은 '꺼짐'(가장 흔한 원인).
- **주소 형식**: 요청을 만들 수 없는 주소(공백·금지 문자·빈 호스트·숫자가 아닌 포트)는 `System.Uri.TryCreate`로 미리 가려 요청하지 않는다(`IntroFlowModel.IsWellFormedHealthUrl`) — UnityWebRequest가 그때 예외를 던지는지, 어떤 오류 글을 주는지에 기대지 않는다. 이름을 찾을 수 있는지는 요청이 가린다(주소 못 찾음).
- **관리 패널 찾기**: 빈 포트는 바인드 시험으로 건너뛴다(서버 `is_port_free`와 같다 — 닫힌 포트에 연결하면 거절까지 1초쯤 걸려 20개면 20초), 마지막으로 찾은 포트를 먼저, 첫 패널에서 멈춘다. 찾는 중 표시(`Busy`)는 시한부다 — 포트 하나를 묻는 동안(5초 + 2초)만 늘려, 찾던 코루틴이 오브젝트 꺼짐·씬 바뀜으로 버려져도(Unity는 그때 `finally`를 돌리지 않는다) 저절로 풀린다. 창 찾기는 보이는 창만 본다(`Win32.ListWindows` — 서버 런처의 `FindWindowW`는 숨은 창도 찾는다; 숨은 창이면 포트로 찾아 브라우저로 연다).
- **시작 화면 배치(씬 무변경)**: 제목·본문은 상태 글 칸 하나에 두 줄 리치 텍스트(제목 굵게 — 실패면 위험색·켜는 중이면 본문색, 본문 82%; 사용자 글은 `<noparse>`), 상태 글은 글 높이만큼 늘리고 위 끝은 씬 자리, 버튼 줄은 그 아래 26px, 묶음은 버튼 줄 아래 18px(폭 900, 줄 사이 14, 글자 22, 원인별 버튼 높이 56·최소 폭 300 — 글에 맞춰 넓어진다). 원인별 버튼은 [서버 없이 시작](고스트)을 복제하고, 링크는 같은 버튼의 판을 투명하게·글을 강조색으로. '▸ 자세히'는 진행 바와 같은 폭(머리 줄이 바 왼쪽 끝에 맞는다) — `DetailToggle.Create`에 글자 크기 인자를 더했다(줄 높이 = 글자 × 1.6, 설정 창은 그대로). 관리 패널이 꺼져 있다는 줄은 원인별 버튼 아래 두 줄(안내 + 링크).
- **자동 진행 멈춤(스펙 §8-3)**: 원인별 버튼([관리 패널 열기] 포함)·설명서 링크·꺼져 있음 줄의 링크·'▸ 자세히' 펼치기에서 멈추고, 멈추면 [서버 없이 시작]의 남은 초를 지운다. [서버 주소 바꾸기]·[접속 코드 넣기]는 바로 서버 없이 시작한다(넘겨주기).
- **최상위**: 다른 창(브라우저·관리 패널 창)을 띄우기 직전에 내리고, 원인 화면을 떠나면(다시 시도·서버 없이 시작·켜는 중 끝) 되돌린다 — `IntroTopmostRule`의 이름(`OnNotesOpened`·`OnPromptAnswered`)은 그대로 두고 뜻을 '다른 창'으로 넓혔다(주석).
- **켜는 중(L3) 화면**: 실패가 아니라 기다림이라 [다시 시도] 없이 [서버 없이 시작](자동 진행 없음)과 이 컴퓨터면 [관리 패널 열기]; '▸ 자세히'는 다시 확인할 때마다 원문을 바꾼다.
- **메인 화면의 원인(스펙 §8-6)**: 웹소켓 접속 예외 대신 접속이 실패할 때마다 이미 하던 `/health` 확인(토큰 거부를 가르던 요청)의 오류 글·응답 코드로 같은 순수 판정을 돌린다 — IL2CPP 웹소켓 예외에서 세 갈래를 얻을 수 있는지(§15)에 기대지 않는다. 붙으면 원인·관리 패널 결과·재시작 실패 원문을 비우고, 서버 설정을 바꿔도 비운다. 상태 줄은 기동 때 "확인 중…"(씬에 구운 옛 글 "확인중.."은 C4c가 굽는다)·처음부터 붙지 못하면 첫 확인 뒤 "연결 끊김 — {원인}"(전에는 "확인중.."에 머물렀다).
- **서버 연결 탭의 [관리 패널 열기]**: 스펙의 '줄 옆' 대신 상태 줄 바로 아래 줄(안내 글 + 버튼) — 상태 줄은 꼬리(외부 서비스·버전)까지 길어 버튼이 한 줄에 들어가지 않는다. 다른 PC면 버튼 없이 안내만. 관리 패널 찾기는 그 탭이 보이고 이 컴퓨터이며 끊겨 있을 때만 5초마다(스펙 §8-4 '늘 돌지 않는다').
- **넘겨받기(스펙 §8-5)**: 메인 화면 설치 끝에 한 번 꺼내고 1초 뒤(부팅 잠금 판정 뒤) 연다, 잠겨 있으면 열지 않는다, 칸은 보이게 스크롤·선택·입력 켜기. 저장은 이 단계의 길 그대로([서버 설정 적용]) — "저장하면([확인]) 바로 다시 연결"은 C5부터 맞다.
- **문구**: R3 본문은 스펙 문구의 사설 주소 예시 대신 "서버 PC 관리 패널의 '기기 연결'에 나오는 주소를 넣어 주세요"(공개 화면·문서에 사설 주소를 쓰지 않고 할 일을 가리킨다). '문제' 카드는 관리 패널에 그 이름표가 없어 화면 이름 표에 넣지 않고 글 그대로 쓴다. 상태 줄 말(확인 중…·연결됨·다시 시작하는 중…·서버를 다시 시작하지 못했어요)도 `ServerCauseModel`에 둬 EditMode·순수 글 내보내기가 본다. 'API 모드' → '외부 서비스'는 상태 줄 꼬리와 상태등의 "외부 전송: …" 줄이 함께 쓴다(같은 `OutboundStatus.Detail`). 버전 꼬리의 탭 이름은 '업데이트'(그 탭은 이름이 그대로다). 보이지 않는 DB 상태 칸의 "서버 연결됨(내장 DB)" → "서버 연결됨". 하단 줄은 이 단계에서 탭 이름만 — "'서버 연결' 탭은 [서버 설정 적용]으로 저장해요"(영어 "The 'Server connection' tab saves with [Apply]" — 그 버튼의 영어 이름 'Apply').
- **영어**: 관리 패널 화면 이름은 관리 패널 번역과 글자까지 같다(Home·Start·Devices·Allow other devices·Downloads·Updates·Chat model·Performance & memory·Voice & listening·Data·My-voice recognition model — 게이트 ④). 시작 화면 버튼은 스펙 §5-3(Try again·Start without server·Change server address·Open control panel·Enter access code), 링크의 화살표는 번역 밖(관리 패널과 같다).
- **검사 인자 둘**: `-panelports 시작-끝`(최대 50개 — 사용자 관리 패널 대신 가짜 패널), `-introaction address|code|details`(그 실행의 첫 원인 화면에서 한 번 — [관리 패널 열기]는 사용자 창·브라우저를 건드리므로 대신 누르지 않는다). 둘 다 저장하지 않는다.
- **실빌드에서 칸 만들기**(Task 8): L1 = 스크래치 포트 47545 닫힘·가짜 패널 없음, L2·L2 모름·L3(패널)·L4·L5 나 = 가짜 패널 견본(`c3fake.py` — 파이썬으로 옮긴 판정으로 다섯 견본을 확인), L3·L5 가 = 가짜 `/health` 503(180초), R1 = 이 PC의 사설 주소(그 자리에서 읽고 적지 않는다)의 닫힌 포트, R2 = 192.0.2.1(문서용 주소 — 닿지 않는다), R3 = `no-such-host.invalid`(예약 이름)·`bad host`(형식), A1·A2·O1 = 가짜 `/health` 401·429·404.
- **앱 글꼴에 없는 글자**(무거운 확인에서 정함): 시작 화면·설정 창 글꼴 Galmuri11에는 ▸·▾·↗가 없다(대체 글꼴 없음). '▸ 자세히'는 부품이 빌린 글꼴을 보고 ▶·▼로 그린다(관리 패널과 같은 ▸는 그 글자를 그리는 글꼴에서만 — 순수 판정 `DetailToggleModel.HeaderText(expanded, smallGlyphs)`). 설명서 링크 끝 ↗는 TMP 그림 글자(EmojiOne)가 대신 그려 파란 칸으로 보인다 — 뜻이 같아 이 단계는 그대로 두고(글꼴 손질은 저장소 밖 글꼴 파일이라 이 계획이 할 수 없다) 사용자 점검표 13에서 본다. 원인 화면 묶음은 줄 높이를 직접 정한다(줄마다 ContentSizeFitter면 펼친 자세히가 안내와 겹친다). `-introaction`은 원인 화면 줄을 남기고 1초 뒤에 누른다(무인 캡처가 그 화면을 먼저 찍게).
- **새 `.meta` GUID 13개**는 저장소(C2 끝 상태와 실제 작업 트리 — 라이브러리 폴더 빼고)의 `.meta`에 있는 GUID 1851개와 겹치지 않는 것을 골랐다(스크래치 `tools/guid_check.py`).

## 이 단계가 하지 않는 것(다음 단계·후속)

- **C4a**: 캐릭터 탭 안내 줄의 [관리 패널 열기](이 계획의 `ControlPanelFinder`를 쓴다).
- **C4b·C4c**: 서버 연결 탭의 행 이름·빈칸 안내('서버 IP' → '서버 주소', '접속 토큰' → '접속 코드', '고유 IP 입력', '서버 포트 번호')와 [MyIP] 숨김, 접속 코드 형식 안내(`AccessTokenRules` — '접속 토큰은 …'), 씬에 구운 상태 줄 첫 글 "확인중..", 서버 다시 시작 확인 카드 문구("…진행 중인 대화가 끊깁니다." — 합니다체), 상태등의 말 감지·내 목소리 줄과 말 감지 파일 받기 실패의 기본 갈래 '오류 발생'(`AudioModelDownloader.FailureLabel` — 소리·마이크 탭의 받기 카드, C4b).
- **C4**: C2가 남긴 옛 탭 이름 가운데 이 단계 몫이 아닌 것 — 단축키 등록 실패의 '기타 탭'(→ 일반), 내 목소리 등록 실패의 '사운드 탭'(→ 소리·마이크).
- **C4d**: 업데이트 창·탭 문구(`UpdateFlowModel`·`UpdateTabModel` — "새 버전이 있습니다…" 등).
- **C5(저장 방식)**: [서버 설정 적용] 숨김과 서버 연결 탭의 [확인] 저장(그때 하단 줄의 "'서버 연결' 탭은 [서버 설정 적용]으로 저장해요"를 없앤다), 넘겨받은 칸을 [확인]으로 저장.
- **C7**: C2 검토가 미룬 것 — 자비스가 숨은 개발자 도구 탭을 열지 않았는데 성공으로 보고하는 것, `Jarvis/Tools/SystemTools.cs`의 '사운드 탭' 글(~146·~302), `open_tab`이 화면 이름도 받는 것, 관리 패널 `client_screens.js` 주석(~39). 조용한 모드 상태등 줄(`QuietLine`).
- **C9**: 인트로 씬에 구운 자리 글('재시도'·'그래도 시작'·'VAD 모델 내려받는 중' — 화면에 나오기 전에 런타임이 덮는다)과 그 베이커 정리, 금지어 0건 게이트. C2 검토가 미룬 `HiddenValuesTests`의 63개 고정 테스트 손질, C1 검토의 작은 지적(선택 항목 — 이 계획의 Task 0에 넣지 않았다). 앱 글꼴에 없는 ↗(지금은 TMP 그림 글자로 파란 칸 — 이 계획에서 정한 것)를 그릴 글꼴·대체 글꼴을 정하는 일.
- 말풍선 대사(끊김 "멜리사님! 최근 서버 설정을…", 전송 실패 "…네트워크 문제일까요?")는 공통 §10대로 그대로 둔다 — 원인은 상태 줄·상태등이 맡는다.
- 관리 패널(덩어리 1)은 고치지 않는다 — 계약 대조는 캐릭터 앱 쪽 파이썬 테스트(`scripts/ui/test_client_panel_contract.py`)가 서버 원문을 읽기만 한다.
- 설명서(덩어리 3) — 시작 화면 그림·문구.

## 계획 검증 기록(2026-10-16 — 가벼운 검증과 무거운 확인)

- **시작 상태**: HEAD `32624a91`(C2 구현 끝)의 `git archive` 전체. C2 계획 재생 결과(C2 계획자의 마지막 스냅샷)와 견주면 씬(`MainScene.unity` — 실제 베이크 결과)과 `client_copy_gate.json`의 줄바꿈 말고 같다. 이 계획을 쓰는 동안 HEAD가 `60960010`(관리 패널 8단계 계획 문서)·`4045392d`(그 Task 1 — `scripts/i18n/i18n_scan.py`의 출력과 그 테스트, `scripts/ui` 테스트 두 개의 머리 주석)로 나아갔다 — 이 계획이 고치거나 만드는 파일 77개와 겹치지 않는다(`git diff --name-only 32624a91 4045392d`와 작업 트리의 미커밋 변경 — 관리 패널 8단계 진행 중 — 과 대조). `4045392d`의 `git archive`에서 scripts pytest `151 passed, 1 skipped`, 정적 게이트 `위반 267건 · 기준치 267건 · … 새 위반 0`, 관리 패널 정적 테스트 `201 passed` — 그래서 scripts 테스트 수는 시작 때 잰 `P`에 더하는 꼴로 적었다. 검토 항목은 C2 끝 상태에서 그대로인 것을 먼저 보았다: C1 I1(`check_client_copy.py`의 합니다체 정규식 — '니다'만), M1(`--write-baseline`이 덮어씀), I2(`SettingsViewFilter.TagPage`·`SettingLevelTag` 판정이 런타임에만), M2(`SettingLevelsTests` 반사 걷기가 섹션 목록을 덮은 것으로 셈), M3(캡처 모니터 드롭다운 표지 없음), M4(`TagCodeRow`가 옛 씬 정적 상태로 적용), M5(`HoverHint.Attach`가 판을 바꾸지 않음), M6(말 감지 파일 카드 `SetActive`), M7(자가 점검에 별칭·페이지 단계 대조 없음); C2 I1(`WireResetTab`·`WireLockTab`의 `confirmGo.SetActive(true)`), I2(`HiddenValues.Changed`에 옛 기본값 규칙 없음 — 높음 프리셋 0.3 → 거짓 알림), M1(`RevealAndFlash`가 색을 지역 변수에), M2(반응 카드 소제목·[보기] 첫 칸), M5(`SettingsViewFilter.Install`의 `ViewChanged = null`, `AdvancedViewSwitch.Install`의 이른 반환).
- **넓힌 합니다체 규칙 탐색**: 저장소의 번역 표·C# 원문·씬·프리팹 글 전체에서 새로 잡는 글은 "종료 하시겠습니까?" 하나(규칙만 바꾼 상태에서 게이트 `새 위반 1`, 파이썬 테스트 `1 failed, 19 passed` — Task 0 Step 8의 Expected).
- **재생**(`replay.py`, 위 시작 상태에 Task 0부터 차례로): 편집 177곳·새 파일 27개(`.meta` 13 포함)·채움 3번·프리팹 베이크 흉내 1번 — 모든 '바꾸기 전'이 그 시점에 줄 단위로도 글 조각으로도 정확히 한 번 나왔고(앞뒤 빈 줄로 시작·끝나는 블록 없음) 역슬래시-u가 든 블록은 없다. Task 끝마다 `report` `OK`·정적 게이트 통과, scripts pytest `150 → 155 → 158 → 161 passed, 1 skipped`, 정적 게이트 기준치 267 → 236 → 227 → 206, Task 5 끝에 옛 실패 종류·대기 화면 이름이 코드에 없고, Task 7 끝에 옛 상태 글이 서버 상태 쪽 코드에 없다(남는 한 줄은 말 감지 파일 받기 실패의 '오류 발생' — Task 7 Step 6의 Expected; 첫 재생이 이 줄을 잡아 Expected를 고쳤다). 관리 패널 정적 테스트 `201 passed`(시작과 끝 같다). 번역 표: Task 0a `+1 −1 → 915개`, Task 3 `+79 −21 → 973개`, Task 5 `+0 −3 → 970개`, Task 7 `+13 −14 → 969개`(관리 패널 표는 늘 `+0 −0 → 1702개`). 같은 재생을 `4045392d`의 `git archive`에서도 돌렸다 — 편집·번역 표·게이트 결과가 같고 scripts pytest만 `151`에서 시작한다(`151 → 156 → 159 → 162 passed, 1 skipped`). 계획을 다 쓴 뒤 HEAD가 `10960086`(관리 패널 8단계 Task 2~6 — 감독자의 `restarting` 유지·`terms.json`의 '관리 서버' 금지·관리 패널 번역 표)까지 나아가 그 `git archive`에서도 돌렸다 — 이 계획의 파일과 겹치지 않고(`git diff --name-only 32624a91 10960086`), 편집·클라이언트 번역 표·정적 게이트(267 → 236 → 227 → 206)·계약 대조(`3 passed`)가 같다. 다른 것은 그 일이 바꾼 수뿐이다: scripts pytest `154 → 159 → 162 → 165 passed, 1 skipped`, 관리 패널 정적 테스트 `203 passed`, 관리 패널 번역 표 `+0 −0 → 1697개`. 무거운 확인을 끝낼 때 HEAD `a0d6ce0c`(관리 패널 8단계 Task 7~13과 그 검토 수정)의 `git archive`에서 편집 자리만 다시 돌렸다(`replay.py … --no-tests`) — 편집 177곳·새 파일 27개·프리팹 흉내 1번이 모두 그대로 맞는다(움직인 '바꾸기 전' 없음). 그때 작업 트리에는 그 일의 미커밋 변경이 있었고 이 계획의 파일 가운데 `scripts/ui/test_check_client_copy.py`의 머리 주석 한 줄(실행 줄의 로컬 경로 빼기)만 겹쳤다 — 이 계획의 '바꾸기 전'은 그 줄을 쓰지 않는다(같은 까닭으로 새 `test_client_panel_contract.py`의 실행 줄에서도 로컬 경로를 뺐다).
- **끝 상태 대조**(컴파일 대신이 아니다): 재생 끝 상태가 계획을 쓸 때의 무대 원본(새 파일·고친 파일 64개 — `.meta` 빼고)과 파일 단위로 같다(`tools/final_cmp.py`). 이 계획이 만들거나 고치거나 부르는 형식 42개의 '형식.멤버' 참조가 끝 상태에서 모두 선언을 찾는다(`tools/xref.py` — 지우거나 이름을 바꾼 멤버를 다른 파일이 아직 부르는지 찾는 느슨한 대조, 시작 상태에서도 0건).
- **파이썬으로 옮긴 판정**(`ControlPanelState`의 JSON 읽기·`Classify` — 스크래치 `tools/port_panel_state.py`): 관리 패널 홈의 판정 경계 벡터와 가짜 패널 견본 다섯(멈춤·켜는 중·켜지 못함·준비됨·모름, 계약 밖 JSON은 패널 아님)을 날글·이스케이프 글 둘 다로 확인. `c3fake.py`를 스크래치 포트에서 띄워 `/health` 503·`/api/state` 견본 응답과 금지 포트(3545) 거절을 확인. 계약 대조 테스트(`test_client_panel_contract.py`)는 시작 상태의 서버 원문으로 `3 passed`.
- **.NET `Uri.TryCreate`**(PowerShell 5.1의 .NET Framework로): `http://localhost:3545/health`·`http://192.0.2.10:3545/health`·`http://no-such-host.invalid:47545/health`는 참, `http://bad host:3545/health`·`http://:3545/health`·`http://192.0.2.10:abc/health`·빈 글은 거짓 — EditMode(Mono)에서 같은지는 Task 5 Step 7이 본다.
- **테스트 수**(파일에서 센 것): `SettingsLayoutSpecTests` 17 → 19, `LevelVisibilityTests` 8, `SettingsViewRulesTests` 5, `SettingLevelsTests` 24 → 28 → 29, `SettingsTabNamesTests` 44 → 46, `HiddenValuesTests` 14 → 15, `IntroFlowModelTests` 55 → 67 → 69 → 77, `DetailToggleModelTests` 10 → 11, `ServerWarmupWaitTests` 8 → 12, `ControlPanelStateTests` 21, `ServerCauseTests` 42, `GuideSourceTests` 6 → 7, `UiDebugArgsTests` 3 → 13, `StatusLightLabelsTests` 13 → 14(합계 +125).
- **무거운 확인**(2026-10-16, 스크래치 Unity 사본 `omac3`·빌드 `omac3b`, 한 번에 하나·CPU 제한 — `ProcessorAffinity 0xFFF`·`BelowNormal`, 자식 `bee_backend`도 같다): 계획 글의 도우미 넷(Task 0 Step 2 블록을 그대로 쓴 `c3unity.ps1`·`c3run.py`·`c3check.py`·`c3fake.py`)을 쓰되, 실제 저장소 자리(`$Repo`·`$Live`)는 '가상 실제 저장소'(실제 클라이언트의 Assets·Packages·ProjectSettings 사본에 그 Unity 실행 시점의 계획 파일 상태를 얹은 것 — 재생이 Unity 실행 줄마다 남긴 상태)로 바꿔 계획의 `Sync-Scratch`·`Show-BakeChanges`·`Copy-BakedFile`·`Test-FileSame`이 구현자의 그 시점과 같은 것을 보게 했다(실제 저장소는 첫 복사·기준선에서 읽기만). Task 8·9의 실빌드 블록은 계획 글에서 뽑아 그대로 돌렸다.
  - 기준선(Step 4): `total=3354 passed=3351 failed=1 skipped=2`(실패는 `OrtUnityEnvTest.GetOrtLibPathExists`뿐), 결과 사본이 `…\OpenMascotAI C3 Check\TestResults.xml` — `B` = 3354.
  - 빨강(11번): 모두 컴파일 실패·결과 XML 없음. 0a(`PrefabTexts`·`AlertDefaultBody` CS0117 + 뒤따르는 CS8130), 0c·0d·T4·T5·T7은 계획에 적은 그대로. 0b·T1·T2·T3은 컴파일러가 형식·이름을 못 찾는 첫 오류 묶음에서 멈춰 계획이 함께 적었던 다른 이름이 나오지 않아 Expected를 실제 메시지로 고쳤다. 로그에는 같은 오류가 두 벌(앞 벌은 깨진 글자) — Step 10에 적었다.
  - 초록: 0a 19(굽기 전 18 + `Prefabs_CarryTheNewTexts` 실패 1)·0b 41·0c 75·0d 15·T1 79·T2 21·T3 112·T4 20·T5 131·T6 13·T7 68·56, 이 계획이 고친 파일의 `warning CS` 0(남은 경고 둘은 시작 상태에도 있는 `JarvisDispatcher` CS4014·`TransparentApp` CS0067).
  - 0a 프리팹 베이크: `exit=0`, 로그 `프리팹 글자: … «종료 하시겠습니까?» → «종료할까요?»`·`프리팹 글자 1곳 — OK`, `Show-BakeChanges`는 그 프리팹 하나, 옮긴 프리팹은 시작 상태와 `m_text` 한 줄만 다르고(1 insertion·1 deletion) 재생의 베이크 흉내와 바이트까지 같다, 다시 구워도 `프리팹 글자 1곳 — OK`만·`Test-FileSame` `True`(멱등).
  - Task 0 끝: EditMode 전체 `3377`(= B+23)·실패 1(같은 것), Win64 빌드 `[PlayerBuild] Succeeded errors=0`(제품 이름 `OpenMascotAI C3 Check`), 실빌드 셋 통과 — `t0_legacy` 높음 프리셋·최대 프레임 0.3·캐릭터 말투 끔에 알림 줄 없음, `t0_idle_off`·`t0_idle_on` 설치 로그 `"고급" 소제목 4곳(뒤 줄이 모두 숨어 감춘 곳 1)`·`… 0)`, 새 자가 점검 `[SettingsLayout] 탭 별칭·페이지 단계 — 탭과 일치`.
  - **무거운 확인이 찾아 고친 것**(계획 글을 고친 뒤 그 Task부터 다시 돌렸다): ① Task 4 `ControlPanelFinder.ReadState`의 `ok = ok && TryParse(…, out var status)` 뒤 `status`를 쓰면 C#이 할당을 따라가지 못해 CS0165로 프로젝트 전체가 컴파일되지 않았다(Task 4 초록 단계) → `if (ok && TryParse(…, out var status)) …`. ② Task 5 시작 화면의 '▸ 자세히'가 빈 네모 — 앱 글꼴 Galmuri11(SDF, 대체 글꼴 없음)에 ▸·▾·↗가 없다 → `DetailToggleModel.HeaderText(expanded, smallGlyphs)`와 부품의 글꼴 확인으로 ▶·▼(EditMode +1 — 합계 +125). ③ Task 5 펼친 '▸ 자세히'가 맨 아래 안내와 겹치고 캡처 사각형이 커지지 않으며 머리 줄이 묶음 폭(900)으로 늘어 진행 바 왼쪽 끝에 맞지 않았다 → 묶음이 줄 높이를 정하고(childControlHeight) 자세히의 늘이기를 0으로, 묶음에 바로 놓인 버튼에 크기. ④ `-introaction`이 원인 화면 줄을 남기자마자 눌러 무인 캡처의 첫 그림이 다음 화면이었다 → 1초 뒤에 누른다. ⑤ Task 9 Step 2 블록이 Step 1의 `$A`·`$PD`를 다시 정하지 않아 새 셸에서 돌지 않았다 → 블록에 넣었다.
  - Task 8: EditMode 전체 `3479`(= B+125)·실패 1(같은 것), Win64 빌드 `Succeeded errors=0`. 실빌드 원인 칸 모두 `shown` 기대 수·`Exception 줄 0개`·c3check 통과: L1 `LocalOff (Refused, 이 컴퓨터, 관리 패널 NotFound)`, L2 `Stopped`, L2 모름 `Unknown`, L4 `Failed`, L5 나 `Ready`, L3 `Starting (WarmingUp …)` → 183초에 `NotReadyTooLong`(기다리는 동안 5초마다 관리 패널을 봐 `[ControlPanel] 못 찾음` 줄이 쌓인다), L3 패널 `Starting (Refused, … 관리 패널 Starting)`, R1 `RemoteRefused (Refused, 다른 PC)`, R2 `RemoteUnreachable (TimedOut …)`, R3 `AddressNotFound (NameNotResolved …)`, 형식 `AddressInvalid (BadAddress …)`, A1·A2·O1 `AccessRejected`·`AccessThrottled`·`OtherProgram`. 스펙 §15의 전송 오류 셋(연결 거절 "Cannot connect to destination host"·시간 초과·주소 못 찾음)이 IL2CPP 빌드에서 그대로 갈린다. 넘겨주기 둘(`[Handoff] ServerAddress`·`AccessCode shown`, 상태 줄 "연결 끊김 — 서버가 꺼져 있어요"·"접속 코드가 맞지 않아요"), 서버 연결 탭 L2(메인 화면의 관리 패널 찾기 `찾음 … Stopped` → "연결 끊김 — 서버가 아직 시작되지 않았어요"), '▸ 자세히' 펼침이 50초 동안 자동 진행을 멈춤(메인 화면 설치 줄 없음), 영어 둘 — 모두 통과.
  - Task 9: '후' 캡처 16장(한국어 12·영어 4 — 내용 사각형만): 제목·본문 두 줄이 버튼 줄과 겹치지 않고, 원인별 버튼·링크가 한 줄 가운데, `▶ 자세히`가 진행 바 왼쪽 끝에 맞고, 펼치면 원문 넉 줄(시도한 주소·결과·원문·관리 패널)과 [복사] 아래로 안내가 밀려난다, 켜는 중은 [다시 시도] 없이 흰 제목·흐르는 바, 영어 버튼은 글에 맞춰 넓어진다. 금지어: 원인 화면 0건(9칸 + 영어), 서버 연결 탭 2건('접속 토큰' — C4c), 정적 게이트 206. 정리: 확인용 `settings.json`·R1 결과 파일·`HKCU:\Software\MelissaIndustry\OpenMascotAI C3 Check`·`LocalLow\…\OpenMascotAI C3 Check`를 지웠고(세 `Test-Path` 모두 `False`) 사용자 앱의 것은 그대로, 정션은 남겼다.
  - 무인으로 보지 못한 것(사용자 실측 점검표): [관리 패널 열기]로 창 앞으로·브라우저·꺼져 있음 줄(4 — 사용자 관리 패널을 건드리지 않으려고 누르지 않았다), 넘겨받은 칸의 커서(깜빡임이라 캡처에 안 찍힌다 — 로그로만), 확인 카드 스크롤·[보기] 강조·소프트 재시작(1~3), 링크 끝 ↗의 모양(13).
- **다시 돌려 보는 도구**(검토용, 저장소 밖): 스크래치 `c3plan/` — `repo/`(시작 상태 `git archive` 32624a91)·`head40/`(`git archive` 4045392d — `replay.py plan.md --base head40`)·`headnow/`(`git archive` 10960086 — `--base headnow`)·`stage/tN/`(Task별 고친 파일 원본)·`new/`(새 파일 원본)·`fills/`·`tmpl/`(계획 조각)·`tasks.json`(무대 차례·새 파일)·`guids.txt`·`build.py`(→ `plan.md` — `tools/mkedits.py`가 무대 차이를 '바꾸기 전/바꾼 뒤' 묶음으로, 문맥을 늘려 유일하게)·`replay.py`(→ `trial/`·`snap/tN/`·`replay.log`)·`tools/quick.py`(무대 하나 빠른 확인)·`tools/count_stage_tests.py`·`tools/final_cmp.py`·`tools/xref.py`·`tools/guid_check.py`·`tools/port_panel_state.py`·`tools/c3*.py`·`tools/c3unity.ps1`, 무거운 확인용 `replay.py --points points`(Unity 실행 줄마다 계획 파일 상태)·`tools/apply_point.py`(그 상태를 가상 실제 저장소 `c3virt/`에)·`tools/c3step.ps1`·`tools/c3batch.ps1`(계획의 도우미로 Unity 한 번·여러 번)·`tools/extract_helpers.py`·`tools/extract_steps.py`(계획 글의 도우미·실빌드 블록 뽑기).
