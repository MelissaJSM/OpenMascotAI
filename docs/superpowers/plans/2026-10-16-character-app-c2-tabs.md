# 캐릭터 앱 사용자 중심 UI C2 — 탭 구조(11탭 한 번 굽기·'고급 설정 보기' 스위치·저장값으로 거르기·숨긴 값 알림) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 캐릭터 앱(`OpenMascotAI_Client`) 덩어리 2의 두 번째 단계(스펙 §11의 2) — 설정 창을 14탭에서 11탭으로 다시 짠다. 씬은 이미 있는 베이커 둘(`SettingsLayoutBaker` → `SettingTabOrderBaker`)을 한 번씩 돌려 **한 커밋으로** 굽는다: 사운드 탭의 스피커·마이크 카드 → '소리·마이크'(옛 음성) 탭 맨 위, 비밀번호 탭 → '잠금' 탭의 비밀번호 바꾸기 카드, 초기화 탭 → '일반'(옛 기타) 탭 맨 아래 빨간 '설정 초기화' 카드, 빈 페이지 셋·나브 버튼 셋 삭제, 탭 이름 11개, '즉시 적용' 배지 5개 → '바로 저장', 창 제목 '로그' → '대화 기록'·'캐릭터 매핑' → '표정·모션 설정', 기본 카드 안 고급 줄은 카드 맨 아래. `UISettingEnums.TabsEnum`을 11탭으로 다시 매기고, 옛 탭을 이름·번호로 찾던 런타임 길(트레이 '비밀번호 관리'·'설정 초기화', 자비스 `open_tab`, 하단 줄 `IsNoSaveTab`, 무인 촬영 `-settingstab`, 재부팅 확인 카드의 복제 원본)을 옮긴다. 그 위에 메뉴 맨 아래 '고급 설정 보기' 스위치(바로 저장 — `misc.showAdvanced`)를 런타임으로 달고, C1의 표지·거르기가 이제 **저장값으로** 거른다(처음엔 꺼짐 — 고급 전용 '개발자 도구' 탭 버튼이 숨고, 기본 카드 안 고급 줄 앞에 "고급" 소제목). 숨긴 값 알림(스펙 §4-6 — 고급 칸 값이 기본값과 다르면 그 페이지 맨 아래 한 줄 + [보기])도 이 단계에 넣는다. 관리 패널의 캐릭터 앱 화면 이름 표(`client_screens.js`)와 그 테스트는 탭 이름을 바꾸는 같은 커밋에서 새 이름으로(스펙 §13), 옛 베이커 21개의 머리에 재실행 금지, `OpenMascotAI_Client/CLAUDE.md` 6번의 탭 이름(사용자 승인).

**Architecture:** 세로 치수는 순수 `Layout/NavRailMetrics` 하나 — 탭 순서 베이커가 그 값으로 버튼을 굽고 최소 창(레일 520px)의 세로 예산(메뉴 408 + 스위치 줄 → 480)을 SelfCheck하며, 런타임 스위치(`GUI/SettingsUi/AdvancedViewSwitch`)가 같은 상수로 자리를 잡는다(14탭이면 579라 들어가지 않는다 — 11탭이 스위치의 전제). 탭 합치기는 순수 표 `Settings/SettingsLayoutSpec`(`CardMoves`·`RetiredPages`·`SceneTexts`·`WindowTitles`, 페이지별 카드·행 순서)와 `SettingTabOrderBaker.Order`(라벨 칸 + 묶음)가 정하고, 두 베이커는 표대로 굽고 SelfCheck를 통과해야 저장한다 — EditMode `SettingsLayoutSpecTests`(표와 씬 글자)·`SettingLevelsTests`(스펙 카드의 고급 줄이 맨 아래)가 고정한다. 런타임 `SettingsViewFilter`는 저장값(또는 `-uiview` — 그 실행에서만)으로 거르고, 바뀌면 `ViewChanged`로 스위치·알림 줄을 맞춘다. 숨긴 값 판정은 순수 `Settings/HiddenValues`(단계 표의 고급·알림 이름 줄 × 읽기 표를 `AppSettings` 기본값과 비교 — 화면 품질이 정한 최대 프레임은 뺀다), 줄은 런타임 `HiddenValuesNotice`. Unity 검사와 베이크는 스크래치 사본에서 돌리고 실제 저장소에는 구운 씬 파일 하나만 옮긴다. 스펙: `docs/superpowers/specs/2026-10-16-character-app-ui-design.md` §2·§4-1·§4-3·§4-6·§11 C2·§13, 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §4.

**Tech Stack:** Unity 6000.3.5f2(C# — 순수 asmdef `OpenMascotAI.Settings`·`OpenMascotAI.Layout` + Assembly-CSharp의 GUI·Editor 베이커), NUnit EditMode, Python 3.13(conda `ProjectLucia` — `scripts/i18n` 번역 도구·게이트, `scripts/ui` 정적 게이트, 관리 패널 정적 테스트), PIL(캡처, Task 9).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. **C1 계획(`docs/superpowers/plans/2026-10-16-character-app-c1-foundation.md`)을 끝까지 구현한 커밋(HEAD `9abb6313` 또는 그 뒤)에서 시작한다** — 확인: `Test-Path scripts/ui/check_client_copy.py, scripts/ui/client_copy_gate.json, OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs`가 모두 `True`. 시작 전에 `git status --short`에 `?? result.json`과 이 계획 문서 말고는 없어야 한다(다른 일의 미커밋 변경이 이 계획의 커밋에 섞이지 않게 — 관리 패널 일이 `OpenMascotAI_Server/` 아래를 고치는 중이면 그 일이 끝난 뒤에 시작한다. Task 4는 관리 패널의 번역 표 `OpenMascotAI_Server/Ui/web/i18n/en.json`까지 다시 쓴다).
- 이 계획의 모든 '바꾸기 전' 글은 HEAD `9abb6313`(C1 구현 끝 — 관리 패널 7단계의 마지막 커밋 `559b72ba` 포함)의 `git archive`에 Task 1부터 차례로 적용하며 그 시점에 파일 안에서 줄 단위로 정확히 한 번 나오는 것을 스크립트로 확인했다(아래 계획 검증 기록). **실행 전에 각 Task의 '바꾸기 전'을 실제 글에서 한 번 더 확인하고, 맞지 않으면 짐작해 고치지 말고 그 자리의 실제 글을 보고 '바꾸기 전'만 실제 글로 맞춘다(바꾼 뒤의 뜻은 그대로) — 판단이 서지 않으면 멈추고 보고한다.** 특히 Task 4의 관리 패널 파일 넷(`client_screens.js`·`tabs/asr.js`·`tabs/devices/remote.js`·`tests/manager/test_web_ui_static.py`)은 관리 패널 7단계 후속 일이 아직 고칠 수 있다 — 그 넷의 '바꾸기 전'은 HEAD `9abb6313` 기준이니 그 뒤 커밋이 같은 곳을 고쳤으면 다시 맞춘다. 같은 파일의 편집은 적힌 순서대로(위에서 아래로) 한다 — 뒤 편집의 '바꾸기 전'은 앞 편집이 끝난 글 기준이다. 통째로 다시 쓰는 파일은 없다.
- 표기: "편집 `경로`" = Edit 도구로 '바꾸기 전'을 '바꾼 뒤'로(여러 줄이면 묶음 전체가 한 번에 맞아야 한다), "새 파일 `경로`" = Write 도구로 그 내용 그대로, "채움 `이름`" = 저장소 밖(스크래치 폴더)에 그 이름으로 Write한 뒤 번역 도구 `fill client`에 넘긴다, "웹 채움 `이름`" = 같은 꼴로 `fill web`에 넘긴다.
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY` — PowerShell `$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"`) — 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`. **번역 도구(`scripts/i18n/i18n_scan.py`)·정적 게이트(`scripts/ui/check_client_copy.py`)는 환경 변수 `PYTHONIOENCODING=utf-8`을 주고 돌린다**(이 PC의 cp949 콘솔에서 '−' 출력 때 멈춘다 — PowerShell `$env:PYTHONIOENCODING = "utf-8"`를 한 번 해 둔다). 관리 패널 테스트는 `OpenMascotAI_Server` 폴더에서 돈다(그 폴더의 `pytest.ini`).
- **번역 표(`OpenMascotAI_Client/Assets/Resources/Localization/en.json`·`OpenMascotAI_Server/Ui/web/i18n/en.json`)는 도구로만 바꾼다**(손 편집 금지). Task 4는 옛 탭 이름·배지·창 제목이 씬과 관리 패널에서 사라지므로 `sync`를 한 번 돈다(두 표에서 남은 옛 항목을 지우고 새 키를 빈 영어로 넣는다) — 그다음 `fill client`·`fill web`으로 영어를 채운다. Task 5·6은 새 키만 생겨 `fill client`("없는 항목은 추가")만 쓴다. 확인은 `$PY scripts/i18n/i18n_scan.py missing client`·`missing web`이 `[]`, `report`가 `OK`, `$PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider`가 `150 passed, 1 skipped`. 채움 파일은 `[{"ko", "ctx", "en"}]` 목록 모양, 한국어·기호를 글자 그대로(이스케이프 없이) 쓴다.
- 파일은 Edit·Write 도구로 고친다. **셸 heredoc으로 코드를 쓰지 않는다**(이 환경의 셸은 역슬래시를 바꿔 쓴다). 이 환경의 Write/Edit는 `\uXXXX` 이스케이프를 풀어 저장한 사고가 있었다 — 이 계획의 코드 블록에는 `\u`가 없다. C#·파이썬의 `\n`·`\"`·`\\`·정규식 `\s`는 그대로 쓴다.
- 클라이언트 규칙(`OpenMascotAI_Client/CLAUDE.md`): 네임스페이스 = 폴더, 순수 로직은 asmdef(`Settings`·`Layout`)에 두고 EditMode 테스트, MonoBehaviour·런타임 UI는 Assembly-CSharp(`GUI/…`, 런타임 생성 — 씬에 굽지 않는다). 화면에 보이는 새 한국어는 `Loc.T`/`Loc.F`, 상수로 두는 문구는 선언 줄에 `// loc-key`, 화면에 안 보이는 한국어(로그·오브젝트 이름·자비스 도구 결과)는 `Debug.Log*` 안이거나 `// loc-ignore`. `Assets/Tests`는 번역 검사 밖이다.
- **새 `.cs`에는 `.meta`를 계획에 적힌 GUID로 함께 만든다**(Write 도구, 아래 블록 그대로 — 스크립트 `.meta`는 Unity 6 꼴 두 줄, 끝 줄바꿈 없음). Unity 검사는 스크래치 사본에서 돌리므로 Unity가 만든 `.meta`는 실제 저장소로 오지 않는다. 커밋의 `git add`에 `.meta`를 함께 넣는다.
- **씬은 베이커로만 바꾼다**(손으로 고치지 않는다). 이 계획이 돌리는 베이커는 `SettingsLayoutBaker`와 `SettingTabOrderBaker` 둘뿐이고(Task 4 — 그 순서로, 스크래치 사본에서), 옛 행 베이커·탭 베이커(스펙 §2-5의 재실행 금지 목록 — Task 7이 머리에 적는다)는 돌리지 않는다. 씬의 `PrefabInstance` 글자 크기 덮어쓰기가 프리팹을 이긴다(2026-08-31) — 이 계획은 글자 크기를 바꾸지 않는다. **투명 창: 보이고 숨기는 것은 `SetActive`만**(알파 0 프레임 금지 — 새 스위치·소제목·알림 줄 모두). 말풍선 대사(`Live2D/ActionManager.cs`)·말풍선·입력창 머리 기준 배치·대화 중 모션 쉬기는 손대지 않는다.
- **Unity는 실제 프로젝트가 아니라 스크래치 사본에서만 돌린다**(에디터가 실제 프로젝트를 열고 있어도 되게, 실제 `Library`를 건드리지 않게). Task 0이 사본·정션·도우미 스크립트를 만든다. 베이크도 사본에서 돌리고 바뀐 씬 파일 하나만 실제 저장소로 옮긴다(Task 4). 무거운 실행(Unity·빌드·실빌드)은 **한 번에 하나**, CPU를 제한한다(`ProcessorAffinity = 0xFFF`, `PriorityClass = BelowNormal` — 이 PC는 병렬 부하에서 멈춘 이력이 있다). 다른 무거운 작업(다른 에이전트의 빌드·테스트·브라우저 확인)이 돌고 있으면 기다린다.
- Expected의 EditMode 수는 Task 0에서 잰 기준선(`B` — C1 끝 상태, C1 계획 검증 기록에서 3306)에 더한 값이다 — 이 계획이 더하는 EditMode 테스트는 48개(Task 1 +6, Task 2 +20, Task 3 +14, Task 4 +8). 기존 실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`(서드파티)는 기준선에 들어 있다. `scripts/i18n`·`scripts/ui`는 C1 끝에서 `150 passed, 1 skipped` → 이 계획 뒤에도 같다(테스트를 더하지 않는다). 관리 패널 `tests/manager/test_web_ui_static.py`는 Task 0에서 잰 수 그대로(테스트 둘의 바늘만 바꾼다).
- 추적하지 않는 `result.json`(저장소 루트)은 건드리지 않는다. `git add`는 각 Task에 적은 파일만. 푸시하지 않는다.
- 커밋 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.
- **개인정보**: 이 계획과 커밋에는 실제 주소·장치 이름을 쓰지 않는다(예시 주소는 문서용 `192.0.2.x`). 실빌드 확인(Task 8·9)의 캡처·글 쏟기 파일은 스크래치에만 둔다 — 화면에 사용자의 다른 창·대화가 찍힐 수 있어 커밋하지 않고 보고에도 옮기지 않는다.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `Assets/Scripts/OpenMascotAI/Layout/NavRailMetrics.cs` (새) | 메뉴 세로 치수(버튼 30·간격 3·구분선 9·위·옆 여백 8·스위치 줄 44·아래 여백 12·간격 8)와 `ButtonsHeight`·`RequiredRailHeight`(순수) |
| `Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs` | `AdvancedTailStart`·`SpecRowLevels`("고급" 소제목 자리), 대상 이름을 11탭 뒤 씬으로(Voice·Lock·Etc) |
| `Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs` | 별칭이 보여 줄 카드 `AliasRevealCards`·`RevealCardOf`(Password → 비밀번호 바꾸기 카드, Reset → 설정 초기화 카드) |
| `Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` | 탭 합치기 표(`CardMoves`·`RetiredPages`·`SceneTexts`·`WindowTitles`)·탭 이름 상수 11개·배지·창 제목·`ConfirmCardSourcePath`, 페이지 6개의 카드·행 순서 |
| `Assets/Scripts/OpenMascotAI/Settings/HiddenValues.cs` (새) | 숨긴 값 판정(순수) — 읽기 표(고급·알림 이름 줄의 설정 경로 63개), `Changed`·`NoticeNames`·제외 규칙(사용자 지정 아닐 때 화면 품질 세부, 프리셋이 정한 최대 프레임) |
| `Assets/Scripts/OpenMascotAI/GUI/UISettingEnums.cs` | `TabsEnum` 11탭(Live2D 0 … Debug 10) |
| `Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` | 카드 옮기기·옛 페이지 지우기·카드 이름(CallCard·VadCard)·씬 글자·창 제목·빨간 '설정 초기화' 카드와 간격 줄·SelfCheck |
| `Assets/Scripts/OpenMascotAI/Editor/SettingTabOrderBaker.cs` | 11탭 `Order`(라벨 칸)·없앤 나브 버튼 지우기·탭 이름 굽기(자동 크기 12~15 — 영어 'Server connection')·`NavRailMetrics`·세로 예산에 스위치 줄 |
| `Assets/Scenes/MainScene.unity` | 위 두 베이커가 굽는다(손 편집 없음) |
| `Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs`·`.Tray.cs`·`.cs` | 옮긴 카드를 찾는 경로(설정 초기화·스피커·비밀번호·재부팅 확인 카드 원본), 트레이 두 항목 → 합친 탭의 그 카드, 설치 끝에 스위치·알림 줄 |
| `Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Close.cs`·`.Tabs.cs` | `IsNoSaveTab`에서 초기화 탭을 뺀다, `OpenAtTabRevealing`(창을 열고 탭으로 간 뒤 카드가 보이게) |
| `Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsLayoutCheck.cs` | 기동 자가 점검이 확인 카드를 양쪽에서 세지 않는다 |
| `Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs` | 저장값으로 거르기·`SetAdvanced`(바로 저장)·`ViewChanged`·고급 전용 탭 버튼과 그 앞 구분선·"고급" 소제목·`RowOf` |
| `Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AdvancedViewSwitch.cs` (새) | '고급 설정 보기' 스위치 줄(자비스 탭 토글 템플릿 복제, 풍선 도움말) |
| `Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs` (새) | 숨긴 값 알림 줄(자비스 탭 행 템플릿 복제, [보기]) |
| `Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` | `-settingstab`이 숨은 탭을 건너뛴다, 기본 보기 글 쏟기는 지금 보기로 |
| `Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs` | `open_tab` — 옛 이름은 그 카드까지 스크롤, 숨은 개발자 도구 탭은 열지 않고 켜는 곳을 알려 준다 |
| `Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SoundTabController.cs`·`GUI/Widgets/InlineConfirmCard.cs` | 주석(페이지·복제 원본 이름) |
| `Assets/Scripts/OpenMascotAI/Editor/*Baker.cs` 22개 | 머리 주석 — 재실행 금지(21개)·다시 돌린 뒤 할 일(`ControlSkinBaker`) |
| `Assets/Tests/EditMode/Layout/NavRailMetricsTests.cs` (새) | 6개 |
| `Assets/Tests/EditMode/Settings/SettingLevelsTests.cs`·`SettingsTabNamesTests.cs`·`SettingsLayoutSpecTests.cs` | +9·+12·+7 |
| `Assets/Tests/EditMode/Settings/HiddenValuesTests.cs` (새) | 14개 |
| `Assets/Resources/Localization/en.json` | 탭 이름·배지·창 제목 8개(+ 옛 8개 지움), 스위치 2개, 알림 2개(도구가 고친다) |
| `scripts/ui/client_copy_gate.json` | 기준치 272 → 267(고쳐진 5건을 `--prune`) |
| `OpenMascotAI_Server/Ui/web/js/client_screens.js`·`tabs/asr.js`·`tabs/devices/remote.js` | 캐릭터 앱 화면 이름 — 일반·소리·마이크·서버 연결 |
| `OpenMascotAI_Server/Ui/web/i18n/en.json` | 새 이름 3개(+ 옛 문맥 항목 2개 지움, 도구가 고친다) |
| `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` | 화면 이름 표·바늘 |
| `OpenMascotAI_Client/CLAUDE.md` | 6번 — 개발자 도구 탭 |

(경로의 `Assets/…`는 `OpenMascotAI_Client/Assets/…`. 새 파일마다 `.meta`가 함께 있다.)

---
### Task 0: 스크래치 Unity 사본·도우미 스크립트·기준선

Unity 검사와 베이크는 실제 프로젝트가 아니라 스크래치 사본에서 돌린다(작업 환경). 사본은 한 번 만들고, 검사 때마다 실제 저장소의 `Assets`·`Packages`·`ProjectSettings`를 사본에 맞춘 뒤(`/MIR` — 바뀐 파일만 복사) Unity를 배치로 한 번 돌린다. 스크래치패드 경로가 길어 Unity·IL2CPP가 260자를 넘을 수 있으므로 `%TEMP%\omac2` 정션으로 짧게 부른다. C1의 사본(`%TEMP%\omac1`)은 그 세션의 스크래치에 있어 이 단계에서 쓰지 않는다 — 첫 복사가 실제 `Library`까지 가져오므로 다시 만드는 데 1분이 안 걸린다.

**Files:** (저장소 변경 없음 — 스크래치만)

- [ ] **Step 1: 스크래치 폴더와 정션**

`<스크래치>`는 이 세션의 스크래치패드 폴더다(시스템 안내의 Scratchpad directory). PowerShell:

```powershell
$S = "<스크래치>\c2unity"
New-Item -ItemType Directory -Force $S | Out-Null
if (-not (Test-Path "$env:TEMP\omac2")) { cmd /c mklink /J "$env:TEMP\omac2" "$S" }
Get-Item "$env:TEMP\omac2" | Select-Object FullName, LinkType, Target
```

Expected: `LinkType`이 `Junction`이고 `Target`이 `<스크래치>\c2unity`. (이미 `%TEMP%\omac2`가 다른 곳을 가리키면 `cmd /c rmdir "%TEMP%\omac2"`로 정션만 지우고 다시 만든다.)

- [ ] **Step 2: 도우미 스크립트**

`<스크래치>\c2unity\c2unity.ps1`을 아래 내용으로 만든다(Write 도구 — 저장소 밖이라 커밋하지 않는다). C1의 도우미와 같은 꼴에 베이크용 함수 넷(`Show-BakeLog`·`Show-BakeChanges`·`Test-SceneSame`·`Copy-BakedScene`)을 더했고, 컴파일 실패로 끝난 배치 실행(빨강 단계)이 남긴 잠금 파일 `Temp\UnityLockfile`은 아무도 쥐고 있지 않으면 지우고 간다(2026-10-16 계획 검증 — C1 도우미는 여기서 '다른 Unity가 열고 있다'로 멈췄다).

```powershell
# c2unity.ps1 — 캐릭터 앱 C2 계획의 Unity 검사 도우미(스크래치 전용). 쓰는 법: . "<스크래치>\c2unity\c2unity.ps1"
# 실제 저장소의 클라이언트를 스크래치 사본에 맞추고(Sync-Scratch), Unity를 배치로 한 번 돌리며(Invoke-ScratchUnity — CPU 제한), 결과 XML을 읽는다(Read-TestRun).
# 베이크(Task 4)는 사본에서 돌리고, 사본에서 내용이 바뀐 파일을 보고(Show-BakeChanges) 씬 하나만 실제 저장소로 옮긴다(Copy-BakedScene).
$Repo  = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$Live  = "$Repo\OpenMascotAI_Client"
# %TEMP%는 8.3 짧은 이름(사용자 이름이 길면 "…~1" 꼴)일 수 있다 — Unity에 짧은 이름 경로를 주면 에디터의 Resources.Load가 null을 돌려
# GraphicsPresetDesignTests 등 9개가 실패한다(2026-10-16 확인). 그래서 긴 이름으로 바꾼 정션 경로를 Unity에 준다.
$Tmp   = (Get-Item $env:TEMP).FullName
$Proj  = "$Tmp\omac2\OpenMascotAI_Client"     # 정션 경로(긴 이름) — Unity에는 늘 이 경로를 준다
$Unity = "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe"
$Scene = "Assets\Scenes\MainScene.unity"

function Sync-Scratch {
  foreach ($d in "Assets", "Packages", "ProjectSettings") {
    robocopy "$Live\$d" "$Proj\$d" /MIR /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy 실패($d): 종료 코드 $LASTEXITCODE" }
  }
  # ReleaseLayoutTests가 <프로젝트>\..\scripts\package-release.ps1을 읽는다 — 저장소와 같은 자리(사본 옆)에 둔다
  robocopy "$Repo\scripts" "$Tmp\omac2\scripts" package-release.ps1 /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
  if ($LASTEXITCODE -ge 8) { throw "robocopy 실패(scripts): 종료 코드 $LASTEXITCODE" }
  # 사본은 제품 이름을 따로 쓴다 — 같으면 사본의 Unity(EditMode의 TestResults.xml)와 확인용 빌드가 사용자 앱의 LocalLow 폴더(persistentDataPath)와
  # PlayerPrefs 레지스트리 키를 함께 쓴다. exe 이름·창 고르기·단일 인스턴스 뮤텍스는 제품 이름을 쓰지 않는다.
  $ps = "$Proj\ProjectSettings\ProjectSettings.asset"
  $t = [IO.File]::ReadAllText($ps)
  $u = $t -replace '(?m)^  productName: OpenMascotAI$', '  productName: OpenMascotAI C2 Check'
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
  # 베이커 로그 줄과 예외 줄만(베이커는 실패하면 SelfCheck 예외로 멈추고 씬을 저장하지 않는다)
  Select-String -Path $Log -Encoding UTF8 -Pattern ("\[" + $Tag + "\]|Exception") | ForEach-Object { $_.Line }
}

function Show-BakeChanges {
  # 사본 Assets에서 실제 저장소와 내용이 다른 파일 — robocopy /L로 후보(시각·크기가 다른 파일)를 고른 뒤 내용(해시)으로 거른다.
  # Sync-Scratch 바로 뒤에 베이크했으면 베이크가 바꾼 파일뿐이다. 기대: "바뀜: Assets\Scenes\MainScene.unity" 한 줄.
  # Fonts\ 아래(동적 글꼴 아틀라스 — git 제외 사용자 파일)는 빼고 본다.
  $cands = robocopy "$Proj\Assets" "$Live\Assets" /MIR /L /NJH /NJS /NDL /NP /NS /NC /FP /XD "$Proj\Assets\Fonts" "$Live\Assets\Fonts" |
    ForEach-Object { $_.Trim() } | Where-Object { $_ }
  foreach ($c in $cands) {
    if ($c.StartsWith($Proj)) {
      $rel = $c.Substring($Proj.Length + 1)
      $other = Join-Path $Live $rel
      if (-not (Test-Path $other)) { "사본에만: $rel" }
      elseif ((Get-FileHash $c).Hash -ne (Get-FileHash $other).Hash) { "바뀜: $rel" }
    } else { "실제에만: $c" }
  }
}

function Test-SceneSame {
  # 사본의 씬과 실제 저장소의 씬이 같은 내용인가(해시) — 베이크를 한 번 더 돌린 뒤 멱등 확인에 쓴다.
  (Get-FileHash "$Proj\$Scene").Hash -eq (Get-FileHash "$Live\$Scene").Hash
}

function Copy-BakedScene {
  # 베이크한 씬 하나만 실제 저장소로 — 다른 파일은 옮기지 않는다. 옮긴 뒤 두 파일이 같으면 True.
  Copy-Item "$Proj\$Scene" "$Live\$Scene" -Force
  Test-SceneSame
}
```

저장한 뒤 BOM을 붙인다 — Windows PowerShell 5.1은 BOM 없는 UTF-8 `.ps1`을 시스템 코드 페이지(cp949)로 읽어 한글 메시지가 깨진다(함수는 돈다):

```powershell
$f = "<스크래치>\c2unity\c2unity.ps1"
Set-Content -Path $f -Value (Get-Content -Raw -Encoding UTF8 $f) -Encoding UTF8 -NoNewline
. $f; Read-TestRun "$Proj\Logs\없음.xml"
```

Expected: `결과 XML 없음 — 컴파일 실패일 수 있다(로그의 error CS를 본다)`(글자가 깨지지 않는다).

- [ ] **Step 3: 첫 복사(한 번만)**

실제 클라이언트 폴더를 통째로(빌드 산출물·임시 폴더 빼고, `Library` 포함 — 처음 가져오기를 줄인다) 사본으로 복사한다. 수 GB라 몇십 초 걸린다. 에디터가 실제 프로젝트를 열고 있으면 `Library`의 잠긴 파일 몇 개가 실패로 남을 수 있다(종료 코드 8 이상) — Unity가 다시 만들므로 괜찮다.

```powershell
. "<스크래치>\c2unity\c2unity.ps1"
robocopy $Live $Proj /E /XD Temp Logs Builds Build obj .vs UserSettings /XF *.csproj *.sln *.log /NFL /NDL /NJH /NJS /NP /R:1 /W:1
Test-Path "$Proj\Assets\Scripts\OpenMascotAI\Settings\SettingLevels.cs"
```

Expected: `True`. robocopy의 종료 코드는 0~7이 성공이다(1 = 파일을 복사함 — 실행 도구가 "exit code 1"을 실패로 보여도 괜찮다).

- [ ] **Step 4: EditMode 기준선(스크래치 사본, 시작 커밋 그대로)**

```powershell
. "<스크래치>\c2unity\c2unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c2_base.xml", "-logFile", "$Proj\Logs\c2_base.log")
Read-TestRun "$Proj\Logs\c2_base.xml"
Select-String -Path "$Proj\Logs\c2_base.log" -Pattern "Saving results to"
```

Expected: `Saving results to` 두 줄 — 테스트 러너가 늘 남기는 사본(`…\LocalLow\MelissaIndustry\OpenMascotAI C2 Check\TestResults.xml` — 끝이 `\OpenMascotAI\TestResults.xml`이면 사본의 제품 이름이 바뀌지 않은 것이니 멈추고 `Sync-Scratch`를 본다)과 `-testResults`의 `c2_base.xml`. `failed=1`이고 실패 줄은 `FAILED …OrtUnityEnvTest.GetOrtLibPathExists`(서드파티 기존) 하나. `total`을 이 계획의 기준선 `B`로 적어 둔다(C1 구현 끝 HEAD `9abb6313`에서 3306). 실패가 `GraphicsPresetDesignTests`·`FrameLimitMigrationRulesTests`(9개)나 `ReleaseLayoutTests.PackageScript_*`(3개)로 더 나오면 사본 환경 문제다 — 앞의 것은 Unity에 8.3 짧은 이름 경로를 준 것(`$Proj`가 `~1` 꼴인지 본다), 뒤의 것은 `Sync-Scratch`가 `scripts\package-release.ps1`을 사본 옆에 두지 않은 것. 첫 실행은 사본의 가져오기·컴파일 때문에 오래 걸린다(시간 초과 40분, 넘으면 `-TimeoutMin 90`으로 한 번 더).

- [ ] **Step 5: 스크립트 게이트·관리 패널 테스트 기준선**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
& $PY scripts/ui/check_client_copy.py
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
```

Expected: `150 passed, 1 skipped`(번역 게이트 44 포함, playwright가 없는 환경이라 1개 건너뜀); 정적 게이트 `위반 272건 · 기준치 272건 · 예외 0건 · 새 위반 0 · 고쳐짐 0`(C1 Task 9의 기준치); 관리 패널 정적 테스트 모두 통과(`N passed` — 수를 적어 둔다, HEAD `9abb6313`에서 201개). 관리 패널 테스트가 실패하면 그 일(관리 패널 7단계 후속)이 끝나지 않은 것이니 이 계획을 시작하지 않는다.

---
### Task 1: 메뉴 세로 치수 `Layout/NavRailMetrics`

스펙 §2-3: '고급 설정 보기' 스위치는 메뉴 맨 아래에 붙는다. 지금 탭 순서 베이커는 버튼 높이 30·간격 3·구분선 9를 상수로 들고 최소 창(높이 560 − 머리 40 = 레일 520px)에서 메뉴가 들어가는지만 본다 — 14탭이면 메뉴만으로 515px라 스위치 자리가 없다. 치수를 순수 표 하나로 모아 베이커(굽기·세로 예산 SelfCheck, Task 4)와 런타임 스위치(Task 5)가 같은 값을 보게 하고, 두 경우(14탭은 안 들어가고 11탭은 들어간다)를 테스트로 고정한다.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/NavRailMetrics.cs` (+ `.meta`)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/NavRailMetricsTests.cs` (+ `.meta`)

- [ ] **Step 1: 실패하는 테스트 작성**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/NavRailMetricsTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Layout/NavRailMetricsTests.cs
// 설정 창 왼쪽 메뉴 세로 예산(NavRailMetrics, 스펙 2026-10-16 character-app-ui §2-3) — 14탭은 메뉴만으로 최소 창 레일(창 최소 높이 560 − 위 40 = 520)을
// 거의 채워 스위치 줄이 들어가지 않고, 11탭은 스위치 줄까지 들어간다. 씬 값(최소 창 560·레일 위 여백 40)은 Editor/SettingTabOrderBaker SelfCheck가 씬에서 읽는다.
// EN: Nav rail vertical budget — 14 tabs left no room for the switch row on the minimum window; 11 tabs fit it.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;

namespace OpenMascotAI.Layout.Tests
{
    public class NavRailMetricsTests
    {
        /// <summary>최소 창(높이 560)의 레일 높이 — NavRail은 창 위 40px(제목 줄) 아래부터 창 바닥까지(씬 sizeDelta.y = −40).</summary>
        const float RailAtMinWindow = 520f;

        [Test]
        public void FourteenTabs_FilledTheRail_SoTheSwitchDidNotFit()
        {
            Assert.That(NavRailMetrics.ButtonsHeight(14, 4), Is.EqualTo(507f), "지금 씬 NavButtons 높이(14 × 30 + 4 × 9 + 17 × 3)");
            Assert.That(NavRailMetrics.TopInset + NavRailMetrics.ButtonsHeight(14, 4), Is.EqualTo(515f), "옛 SelfCheck 주석의 '필요 515'");
            Assert.That(NavRailMetrics.RequiredRailHeight(14, 4), Is.GreaterThan(RailAtMinWindow));
        }

        [Test]
        public void ElevenTabs_LeaveRoomForTheSwitchRow()
        {
            Assert.That(NavRailMetrics.ButtonsHeight(11, 4), Is.EqualTo(408f), "11 × 30 + 4 × 9 + 14 × 3");
            Assert.That(NavRailMetrics.RequiredRailHeight(11, 4), Is.EqualTo(480f), "8 + 408 + 8 + 44 + 12");
            Assert.That(NavRailMetrics.RequiredRailHeight(11, 4), Is.LessThanOrEqualTo(RailAtMinWindow));
        }

        [TestCase(0, 0, 0f)]
        [TestCase(1, 0, 30f)]
        [TestCase(2, 1, 75f)]
        [TestCase(-1, -2, 0f)]
        public void ButtonsHeight_CountsGapsBetweenChildrenOnly(int tabs, int dividers, float expected)
        {
            Assert.That(NavRailMetrics.ButtonsHeight(tabs, dividers), Is.EqualTo(expected));
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/NavRailMetricsTests.cs.meta`

```text
fileFormatVersion: 2
guid: 2aa7233278ea4e60b67be4cc5f0bb271
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c2unity\c2unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.NavRailMetricsTests", "-testResults", "$Proj\Logs\c2_t1_red.xml", "-logFile", "$Proj\Logs\c2_t1_red.log")
Show-CompileErrors "$Proj\Logs\c2_t1_red.log"
```

Expected: 컴파일 실패 — `error CS0103: 'NavRailMetrics' 이름이 현재 컨텍스트에 없습니다.`(이 PC의 컴파일러 메시지는 한국어 — 영어 환경이면 `The name 'NavRailMetrics' does not exist in the current context`, 줄이 여럿), 결과 XML 없음. 실패로 끝난 배치 실행은 사본에 `Temp\UnityLockfile`을 남기지만 도우미가 다음 실행 때 지운다(아무도 쥐고 있지 않을 때만).

- [ ] **Step 3: 치수 표 작성**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/NavRailMetrics.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Layout/NavRailMetrics.cs
// 설정 창 왼쪽 메뉴(NavRail) 세로 치수의 단일 출처(스펙 2026-10-16 character-app-ui §2-3) — 탭 버튼 높이·간격·구분선·위 여백과 메뉴 맨 아래
// '고급 설정 보기' 스위치 줄. 탭 순서 베이커(Editor/SettingTabOrderBaker — 버튼 높이·간격을 굽고 최소 창에서 세로 예산을 SelfCheck)와 런타임
// 스위치(GUI/SettingsUi/AdvancedViewSwitch — 레일 아래쪽에 붙인다)가 같은 상수를 본다. 14탭일 때는 메뉴만으로 최소 창 레일(520px)을 거의
// 채워(필요 515) 스위치 자리가 없었다 — 11탭으로 줄인 것이 스위치 자리의 전제다(EditMode NavRailMetricsTests가 두 경우를 고정한다).
// EN: Single source of the settings nav rail's vertical metrics — tab button height, spacing, dividers, insets and the
//     "Show advanced" switch row at the bottom; shared by SettingTabOrderBaker (bake + budget check) and AdvancedViewSwitch.
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Layout
{
    /// <summary>설정 창 왼쪽 메뉴의 세로 치수(px)와 세로 예산 계산(순수, EditMode NavRailMetricsTests).</summary>
    public static class NavRailMetrics
    {
        /// <summary>탭 버튼 높이 — 라벨(UiTheme.FontSmall)에 넉넉하다.</summary>
        public const float ButtonHeight = 30f;
        /// <summary>메뉴 세로 레이아웃 간격.</summary>
        public const float Spacing = 3f;
        /// <summary>묶음 경계 구분선 항목 높이(가운데 1px 선 + 위아래 여백).</summary>
        public const float DividerHeight = 9f;
        /// <summary>메뉴 위 여백 — 씬의 NavButtons anchoredPosition.y(-8)와 같아야 한다(베이커 SelfCheck).</summary>
        public const float TopInset = 8f;
        /// <summary>메뉴 좌우 여백 — 씬의 NavButtons sizeDelta.x(-16)의 절반과 같아야 한다(베이커 SelfCheck). 스위치 줄도 같은 여백을 쓴다.</summary>
        public const float SideInset = 8f;
        /// <summary>'고급 설정 보기' 스위치 줄 높이 — 레일 폭이 좁아 라벨이 두 줄까지 감길 수 있다.</summary>
        public const float SwitchHeight = 44f;
        /// <summary>스위치 줄 아래 여백(레일 맨 아래에서).</summary>
        public const float SwitchBottomInset = 12f;
        /// <summary>마지막 탭과 스위치 줄 사이에 남겨 둘 최소 간격.</summary>
        public const float SwitchGap = 8f;

        /// <summary>탭 tabs개·구분선 dividers개의 메뉴 높이 — 버튼 + 구분선 + 그 사이 간격(자식 수 − 1).</summary>
        public static float ButtonsHeight(int tabs, int dividers)
        {
            int children = Math.Max(0, tabs) + Math.Max(0, dividers);
            return Math.Max(0, tabs) * ButtonHeight + Math.Max(0, dividers) * DividerHeight + Math.Max(0, children - 1) * Spacing;
        }

        /// <summary>레일에 필요한 높이 — 위 여백 + 메뉴 + 간격 + 스위치 줄 + 아래 여백. 최소 창의 레일 높이 이하여야 한다.</summary>
        public static float RequiredRailHeight(int tabs, int dividers)
            => TopInset + ButtonsHeight(tabs, dividers) + SwitchGap + SwitchHeight + SwitchBottomInset;
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/NavRailMetrics.cs.meta`

```text
fileFormatVersion: 2
guid: e8906f74ec2e43a98c4d21dcceefb681
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c2unity\c2unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.NavRailMetricsTests", "-testResults", "$Proj\Logs\c2_t1.xml", "-logFile", "$Proj\Logs\c2_t1.log")
Read-TestRun "$Proj\Logs\c2_t1.xml"
```

Expected: `total=6 passed=6 failed=0`.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/NavRailMetrics.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/NavRailMetrics.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Layout/NavRailMetricsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/NavRailMetricsTests.cs.meta
git commit -m "feat(client): 설정 메뉴 세로 치수 한 곳(Layout/NavRailMetrics — 탭 버튼·구분선·여백과 '고급 설정 보기' 스위치 줄, 최소 창 세로 예산) — 14탭이면 메뉴만으로 515px라 스위치(필요 579)가 레일 520px에 들어가지 않고 11탭이면 480, 두 경우를 EditMode로 고정 — 스펙 2026-10-16 character-app-ui §2-3, 캐릭터 앱 C2

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 2: 순수 도우미 — 고급 꼬리 찾기·옛 탭이 된 카드

베이크(Task 4)와 런타임(Task 5)이 기대는 작은 순수 함수 셋을 먼저 만든다.
- `SettingLevels.AdvancedTailStart(levels)`·`SpecRowLevels(page, card)` — 스펙 §2-5 "기본 카드 안 고급 줄은 카드 맨 아래"와 §4-3 "고급" 소제목 자리: 행 단계 목록에서 보이는 기본 줄 뒤에 고급 줄이 끝까지 모여 있으면 그 첫 자리, 아니면 -1(통째로 고급인 카드는 카드가 숨으니 -1). 스펙 카드의 행 순서로 단계 목록을 만드는 쪽은 `SpecRowLevels`.
- `SettingsTabNames.RevealCardOf(name, tabNames)` — 스펙 §2-4: 옛 이름 `Password`·`Reset`으로 열면 합친 탭에서 그 카드(잠금 탭 '비밀번호 바꾸기' `PasswordCard`, 일반 탭 맨 아래 '설정 초기화' `ResetCard`)가 보이게 스크롤한다 — 별칭과 같이 옛 탭이 목록에 없을 때만. `Sound`는 소리·마이크 탭 맨 위가 스피커 카드라 따로 스크롤하지 않는다.
- `SettingsLayoutSpec.PasswordCardId`·`ResetCardId` — 그 카드 이름(베이커가 옮기며 붙인다, Task 4).

C1 테스트의 탭 목록 `Now`(14탭)는 C2부터 '지금'이 아니므로 `Before`로 이름을 바꾼다(값은 그대로 — 옛 목록을 넘기면 옛 이름이 그대로 그 탭을 연다는 C1의 고정을 남긴다).

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs` (+8), `SettingsTabNamesTests.cs` (+12)

- [ ] **Step 1: 실패하는 테스트 작성**

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs` — 끝에 고급 꼬리 테스트(8개):

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        // ── 기본 카드 안 고급 줄 꼬리(스펙 §4-3 — "고급" 소제목 자리) ── 0 = Basic, 1 = Advanced, 2 = Hidden
        [TestCase(new[] { 0, 0, 1, 1 }, 2)]      // 기본 둘 + 고급 꼬리 둘
        [TestCase(new[] { 0, 1, 2 }, 1)]         // 꼬리에 숨김이 섞여도 된다
        [TestCase(new[] { 0, 2, 0, 1 }, 3)]      // 숨김은 기본 줄 사이에 있어도 된다
        [TestCase(new[] { 0, 0 }, -1)]           // 고급 줄이 없다
        [TestCase(new[] { 1, 1 }, -1)]           // 통째로 고급 — 카드가 숨으니 소제목이 필요 없다
        [TestCase(new[] { 2, 1, 1 }, -1)]        // 앞에 숨김뿐 — 보이는 기본 줄이 없다
        [TestCase(new[] { 0, 1, 0 }, -1)]        // 고급 뒤에 기본 — 맨 아래에 모여 있지 않다
        public void AdvancedTailStart_FindsTheAdvancedTail(int[] levels, int expected)
        {
            var list = levels.Select(l => (SettingLevel)l).ToList();
            Assert.That(SettingLevels.AdvancedTailStart(list), Is.EqualTo(expected));
        }

        [Test]
        public void AdvancedTailStart_NullAndCardsWithoutRowOrder()
        {
            Assert.That(SettingLevels.AdvancedTailStart(null), Is.EqualTo(-1));
            Assert.That(SettingLevels.SpecRowLevels("Menu", null), Is.Empty);
            Assert.That(SettingLevels.SpecRowLevels("Menu", new SettingsLayoutSpec.Card("SizeCard")), Is.Empty, "행 순서가 없는 카드");
        }
    }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsTabNamesTests.cs` — 머리 주석:

바꾸기 전:
```csharp
// 설정 창 탭 이름 규칙(SettingsTabNames, 스펙 2026-10-16 character-app-ui §2-4) — 지금 이름·옛 이름 별칭·숫자·-settingstab의 b/m 지시.
// 탭 목록은 지금(14탭)과 합친 뒤(11탭)의 TabsEnum 이름을 그대로 적어 두 시점의 동작을 함께 고정한다.
// EN: Settings tab-name resolver — current names, old-name aliases (only once the old tab is gone), numbers, and b/m scroll hints.
```
바꾼 뒤:
```csharp
// 설정 창 탭 이름 규칙(SettingsTabNames, 스펙 2026-10-16 character-app-ui §2-4) — 지금 이름·옛 이름 별칭·숫자·-settingstab의 b/m 지시·옛 탭이 된 카드.
// 탭 목록은 2026-10 탭 재구성 전(14탭)과 뒤(11탭 — 지금 TabsEnum)의 이름을 그대로 적어 두 목록의 동작을 함께 고정한다.
// EN: Settings tab-name resolver — current names, old-name aliases (only once the old tab is gone), numbers, b/m scroll hints and
//     the card an old tab became.
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsTabNamesTests.cs` — 옛 목록 이름 `Now` → `Before`(재구성 전 14탭 — C2부터 지금 목록은 `Merged`):

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
        // 2026-10 탭 재구성 전 TabsEnum(14탭, 값 = 메뉴 자리) — 옛 목록을 넘기면 옛 이름이 그대로 그 탭을 연다
        static readonly string[] Before =
            { "Live2D", "Graphic", "Jarvis", "Voice", "Sound", "Server", "Etc", "Lock", "Password", "Update", "Reset", "Debug", "Guide", "About" };
        // 지금 TabsEnum(C2부터 — GUI/UISettingEnums.cs, 스펙 §2-1: Sound·Password·Reset이 빠지고 값을 다시 매겼다)
        static readonly string[] Merged =
            { "Live2D", "Graphic", "Jarvis", "Voice", "Server", "Etc", "Lock", "Update", "Guide", "About", "Debug" };

        [TestCase("Jarvis", 2)]
        [TestCase("jarvis", 2)]
        [TestCase("  Etc ", 6)]
        [TestCase("Sound", 4)]       // 옛 목록에는 사운드 탭이 따로 있다 — 별칭을 쓰지 않는다
        [TestCase("Password", 8)]
        [TestCase("Reset", 10)]
        [TestCase("13", 13)]
        [TestCase("0", 0)]
        public void Before_NamesAndNumbersOpenTheirOwnTab(string entry, int expected)
        {
            Assert.That(SettingsTabNames.TryResolve(entry, Before, out var index), Is.True, entry);
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsTabNamesTests.cs` — `Unknown_IsRejected`의 목록 이름:

바꾸기 전:
```csharp
            Assert.That(SettingsTabNames.TryResolve(entry, Now, out var index), Is.False, entry ?? "(null)");
```
바꾼 뒤:
```csharp
            Assert.That(SettingsTabNames.TryResolve(entry, Before, out var index), Is.False, entry ?? "(null)");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsTabNamesTests.cs` — `WalkEntry_ReadsTabAndScrollHint`의 목록 이름:

바꾸기 전:
```csharp
            Assert.That(SettingsTabNames.TryParseWalkEntry(raw, Now, out var index, out var got), Is.True, raw);
```
바꾼 뒤:
```csharp
            Assert.That(SettingsTabNames.TryParseWalkEntry(raw, Before, out var index, out var got), Is.True, raw);
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsTabNamesTests.cs` — `WalkEntry_RejectsUnknown`의 목록 이름과 그 뒤 새 테스트(합친 목록의 `-settingstab`·옛 탭이 된 카드):

바꾸기 전:
```csharp
            Assert.That(SettingsTabNames.TryParseWalkEntry(raw, Now, out _, out var scroll), Is.False, raw);
            Assert.That(scroll, Is.EqualTo(SettingsTabScroll.None));
```
바꾼 뒤:
```csharp
            Assert.That(SettingsTabNames.TryParseWalkEntry(raw, Before, out _, out var scroll), Is.False, raw);
            Assert.That(scroll, Is.EqualTo(SettingsTabScroll.None));
        }

        // ── 지금 목록(11탭)에서의 -settingstab — 옛 촬영 스크립트의 이름 항목도 별칭으로 열린다 ──
        [TestCase("Etcb", 5, SettingsTabScroll.Bottom)]
        [TestCase("Soundb", 3, SettingsTabScroll.Bottom)]
        [TestCase("Resetb", 5, SettingsTabScroll.Bottom)]
        [TestCase("Debug", 10, SettingsTabScroll.None)]
        public void Merged_WalkEntry_ReadsTabAndScrollHint(string raw, int expected, SettingsTabScroll scroll)
        {
            Assert.That(SettingsTabNames.TryParseWalkEntry(raw, Merged, out var index, out var got), Is.True, raw);
            Assert.That(index, Is.EqualTo(expected), raw);
            Assert.That(got, Is.EqualTo(scroll), raw);
        }

        // ── 옛 탭이 된 카드(스펙 §2-4 — 비밀번호 → 잠금 탭 '비밀번호 바꾸기', 초기화 → 일반 탭 맨 아래 '설정 초기화') ──
        [TestCase("Reset", "ResetCard")]
        [TestCase(" RESET ", "ResetCard")]
        [TestCase("password", "PasswordCard")]
        [TestCase("Sound", null)]        // 소리·마이크 탭 맨 위가 스피커 카드 — 따로 스크롤하지 않는다
        [TestCase("Etc", null)]          // 지금 이름 — 별칭이 아니다
        [TestCase("5", null)]
        [TestCase("Nope", null)]
        public void Merged_AliasesRevealTheCardTheOldTabBecame(string entry, string card)
        {
            Assert.That(SettingsTabNames.RevealCardOf(entry, Merged), Is.EqualTo(card), entry);
        }

        [Test]
        public void Before_OldTabsStillExist_SoNothingIsRevealed()
        {
            Assert.That(SettingsTabNames.RevealCardOf("Reset", Before), Is.Null);
            Assert.That(SettingsTabNames.RevealCardOf("Password", Before), Is.Null);
            Assert.That(SettingsTabNames.RevealCardOf("Reset", null), Is.Null);
            Assert.That(SettingsTabNames.RevealCardOf(null, Merged), Is.Null);
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c2unity\c2unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingLevelsTests|OpenMascotAI.Settings.Tests.SettingsTabNamesTests", "-testResults", "$Proj\Logs\c2_t2_red.xml", "-logFile", "$Proj\Logs\c2_t2_red.log")
Show-CompileErrors "$Proj\Logs\c2_t2_red.log"
```

Expected: 컴파일 실패 — `error CS0117: 'SettingLevels'에는 'AdvancedTailStart'에 대한 정의가 포함되어 있지 않습니다.`·`… 'SpecRowLevels'…`·`error CS0117: 'SettingsTabNames'에는 'RevealCardOf'에 대한 정의가 포함되어 있지 않습니다.`(영어 환경이면 `… does not contain a definition for …`), 결과 XML 없음.

- [ ] **Step 3: 순수 도우미 작성**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — 옛 탭이 된 카드 이름 `PasswordCardId`·`ResetCardId`:

바꾸기 전:
```csharp
        /// <summary>리얼톡 카드로 옮긴 캡처 포함 토글의 행 라벨 — "화면 캡처 설정" 머리글이 없어져 "캐릭터·UI 포함"만으로는 뜻이 모호하다.</summary>
        public const string CaptureVisibleLabel = "캡처에 캐릭터·UI 포함";   // loc-key

        /// <summary>옮기면서 라벨을 바꾸는 행(행 이름 → (옛 라벨 원문, 새 라벨 원문)). 옛 문구는 템플릿 행에도 남아 있어 번역표에서 지우지 않는다.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>리얼톡 카드로 옮긴 캡처 포함 토글의 행 라벨 — "화면 캡처 설정" 머리글이 없어져 "캐릭터·UI 포함"만으로는 뜻이 모호하다.</summary>
        public const string CaptureVisibleLabel = "캡처에 캐릭터·UI 포함";   // loc-key

        // 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-2)으로 옛 탭이 합친 탭의 카드가 된 이름 — 베이커가 옮기며 붙이고, 트레이·자비스가 그 카드로 스크롤한다.
        /// <summary>'비밀번호 바꾸기' 카드 — 옛 비밀번호 탭의 카드를 잠금 탭으로 옮긴 이름.</summary>
        public const string PasswordCardId = "PasswordCard";
        /// <summary>'설정 초기화' 빨간 카드 — 옛 초기화 탭의 카드를 일반 탭 맨 아래로 옮긴 이름.</summary>
        public const string ResetCardId = "ResetCard";

        /// <summary>옮기면서 라벨을 바꾸는 행(행 이름 → (옛 라벨 원문, 새 라벨 원문)). 옛 문구는 템플릿 행에도 남아 있어 번역표에서 지우지 않는다.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs` — 기본 카드 안 고급 꼬리 찾기 — 새 함수 `AdvancedTailStart`·`SpecRowLevels`:

바꾸기 전:
```csharp
            => level == SettingLevel.Basic || (level == SettingLevel.Advanced && advanced);

        // ── 표 도우미 ──
        /// <summary>씬 줄(알림 이름 없음) — Id는 "페이지/대상".</summary>
```
바꾼 뒤:
```csharp
            => level == SettingLevel.Basic || (level == SettingLevel.Advanced && advanced);

        /// <summary>
        /// 기본 카드 안 고급 줄의 시작 자리(스펙 2026-10-16 character-app-ui §4-3 — 런타임이 그 앞에 "고급" 소제목 줄을 끼운다). rowLevels = 카드 행의 단계
        /// (형제 순서). 고급 줄이 있고, 첫 고급 줄부터 끝까지가 모두 고급·숨김이며, 그 앞에 기본 줄이 하나 이상 있을 때 첫 고급 줄의 자리.
        /// 아니면 -1 — 고급 줄이 없거나, 카드가 통째로 고급이거나(카드가 숨으니 소제목이 필요 없다), 고급 줄이 맨 아래에 모여 있지 않다.
        /// </summary>
        public static int AdvancedTailStart(IReadOnlyList<SettingLevel> rowLevels)
        {
            if (rowLevels == null) return -1;
            int first = -1;
            for (int i = 0; i < rowLevels.Count && first < 0; i++)
                if (rowLevels[i] == SettingLevel.Advanced) first = i;
            if (first <= 0) return -1;
            bool basicBefore = false;
            for (int i = 0; i < first; i++)
                if (rowLevels[i] == SettingLevel.Basic) basicBefore = true;
            if (!basicBefore) return -1;
            for (int i = first; i < rowLevels.Count; i++)
                if (rowLevels[i] == SettingLevel.Basic) return -1;
            return first;
        }

        /// <summary>
        /// SettingsLayoutSpec이 행 순서를 정한 카드의 행 단계(그 순서대로) — 표에 그 행 줄이 있으면 그 단계, 없으면 카드 통째 줄의 단계, 그것도 없으면
        /// 기본. 행 순서가 없는 카드(Rows null)면 빈 목록. 런타임 "고급" 소제목(SettingsViewFilter)과 EditMode 순서 검사가 함께 쓴다.
        /// </summary>
        public static List<SettingLevel> SpecRowLevels(string page, SettingsLayoutSpec.Card card)
        {
            var levels = new List<SettingLevel>();
            if (card == null || card.Rows == null) return levels;
            var whole = Find(page + "/" + card.Id);
            var cardLevel = whole != null && whole.IsScene && whole.TargetParts.Length == 1 ? whole.Level : SettingLevel.Basic;
            foreach (var row in card.Rows)
                levels.Add(Find(page + "/" + card.Id + "/" + row)?.Level ?? cardLevel);
            return levels;
        }

        // ── 표 도우미 ──
        /// <summary>씬 줄(알림 이름 없음) — Id는 "페이지/대상".</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs` — 머리 주석:

바꾸기 전:
```csharp
// 옛 이름 별칭(Sound→Voice, Password→Lock, Reset→Etc)은 그 이름이 지금 탭 목록에 없을 때만 쓴다 — 탭을 합치는 단계(C2)가 TabsEnum에서
// Sound·Password·Reset을 빼면 그때부터 별칭이 동작하고, 그 전에는 같은 이름의 탭이 그대로 열린다. 숫자는 지금 값(메뉴 자리)이다.
// EN: Pure resolver for settings tab names shared by Jarvis open_tab and the -settingstab debug flag. Old-name aliases apply only
//     when the name is not a current tab (they become active once the tab merge removes Sound/Password/Reset from TabsEnum).
```
바꾼 뒤:
```csharp
// 옛 이름 별칭(Sound→Voice, Password→Lock, Reset→Etc)은 그 이름이 지금 탭 목록에 없을 때만 쓴다 — 2026-10 탭 재구성(C2)이 TabsEnum에서
// Sound·Password·Reset을 빼서 지금은 별칭이 동작한다(옛 14탭 목록을 넘기면 같은 이름의 탭이 그대로 열린다). 숫자는 지금 값(메뉴 자리)이다.
// 옛 탭이 합친 탭의 한 카드가 된 경우(비밀번호 → 잠금 탭 '비밀번호 바꾸기', 초기화 → 일반 탭 맨 아래 '설정 초기화')는 RevealCardOf가 그 카드를 알려
// 준다 — 부르는 쪽이 탭을 연 뒤 그 카드가 보이게 스크롤한다(SettingController.OpenAtTabRevealing).
// EN: Pure resolver for settings tab names shared by Jarvis open_tab and the -settingstab debug flag. Old-name aliases apply only
//     when the name is not a current tab (active since the tab merge removed Sound/Password/Reset); RevealCardOf names the card an
//     old tab became inside the merged tab.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs` — 별칭이 보여 줄 카드 표 `AliasRevealCards`:

바꾸기 전:
```csharp
            ["Reset"] = "Etc",
        };
```
바꾼 뒤:
```csharp
            ["Reset"] = "Etc",
        };

        /// <summary>옛 탭 이름 → 합친 탭 안에서 그 탭이 된 카드(스펙 §2-2·§2-4). Sound는 소리·마이크 탭 맨 위(스피커 카드)라 따로 스크롤하지 않는다.</summary>
        public static readonly IReadOnlyDictionary<string, string> AliasRevealCards = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Password"] = SettingsLayoutSpec.PasswordCardId,
            ["Reset"] = SettingsLayoutSpec.ResetCardId,
        };
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs` — `RevealCardOf` — 별칭으로 열 때 스크롤할 카드:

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
        /// 항목이 옛 이름 별칭으로 탭을 찾았을 때, 그 탭에서 보이게 스크롤할 카드 이름(AliasRevealCards). 지금 탭 이름·숫자로 찾았거나(별칭을 쓰지 않음),
        /// 옮긴 카드가 없는 별칭(Sound)이거나, 못 찾으면 null. -settingstab의 끝 b·m 지시는 보지 않는다.
        /// </summary>
        public static string RevealCardOf(string entry, IReadOnlyList<string> tabNames)
        {
            var v = (entry ?? "").Trim();
            if (v.Length == 0 || tabNames == null || IndexOfName(tabNames, v) >= 0) return null;
            if (!Aliases.TryGetValue(v, out var target) || IndexOfName(tabNames, target) < 0) return null;
            return AliasRevealCards.TryGetValue(v, out var card) ? card : null;
        }

        /// <summary>대소문자를 무시하고 같은 이름의 자리. 없으면 -1.</summary>
        static int IndexOfName(IReadOnlyList<string> names, string name)
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c2unity\c2unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingLevelsTests|OpenMascotAI.Settings.Tests.SettingsTabNamesTests", "-testResults", "$Proj\Logs\c2_t2.xml", "-logFile", "$Proj\Logs\c2_t2.log")
Read-TestRun "$Proj\Logs\c2_t2.xml"
```

Expected: `total=67 passed=67 failed=0`(단계 표 15 + 8, 탭 이름 32 + 12). `SpecRowLevels`는 아직 C1의 행 순서를 읽는다 — 스펙 카드의 고급 줄이 맨 아래인지 보는 테스트는 행 순서를 바꾸는 Task 4에서 더한다.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsTabNamesTests.cs
git commit -m "feat(client): 탭 재구성 순수 도우미 — 기본 카드 안 고급 꼬리 찾기(SettingLevels.AdvancedTailStart·SpecRowLevels — '고급' 소제목 자리), 옛 이름으로 열 때 보여 줄 카드(SettingsTabNames.RevealCardOf — Password→PasswordCard·Reset→ResetCard, 옛 탭이 없을 때만), 카드 이름 상수 — 스펙 2026-10-16 character-app-ui §2-4·§2-5·§4-3, 캐릭터 앱 C2

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 3: 숨긴 값 판정 `Settings/HiddenValues`

스펙 §4-6(공통 §4-3): '고급 설정 보기'가 꺼져 있을 때 한 페이지의 고급 칸 값이 기본값과 다르면 그 페이지 맨 아래에 "고급 설정에서 바꾼 값이 {N}개 있어요 ({이름…}) [보기]"를 띄운다. 이 Task는 순수 판정만 만든다(줄은 Task 6). 이 단계에 넣는 까닭: C2부터 기존 사용자도 저장값(처음엔 꺼짐)으로 고급 칸이 숨는다 — 예전에 고급 칸을 바꿔 둔 사용자가 그 값이 숨었다는 것을 같은 단계에서 알아야 한다(공통 §4-3 "값이 숨어서 모르게 되는 일이 없게").

- 대상 칸 = 단계 표(`SettingLevels`)에서 알림 이름이 있는 고급 줄의 설정 경로(63개 — 줄 13종). 값은 리플렉션 없이 경로 표(`Readers`)로 읽는다(실빌드는 IL2CPP — 테스트가 리플렉션으로 표를 `AppSettings`와 대조한다).
- 비교: 기본값 = `new AppSettings()`의 같은 경로. 켜기·끄기·정수는 그대로, 실수는 0.0001까지 같게, 글은 앞뒤 공백 무시, 포트는 `""`와 `"3545"`를 같게.
- 빼는 것(스펙 결정 9): 화면 품질이 '직접 설정'이 아닐 때의 `graphics.custom.*`, 화면 품질 프리셋이 정한 최대 프레임(권장 fps를 받는 함수 `suggestedFpsOf` — 런타임은 `GraphicsPresetLibrary.SuggestedFpsOf`를 넘긴다), 숨김·내부 칸.
- 이름: 표 순서, 같은 이름은 한 번(`NoticeNames`) — 번역은 줄을 그리는 쪽이 `Loc.T`로(이름은 C1의 `// loc-key` 상수라 번역 표에 이미 있다).

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/HiddenValues.cs` (+ `.meta`)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/HiddenValuesTests.cs` (+ `.meta`)

- [ ] **Step 1: 실패하는 테스트 작성**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/HiddenValuesTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/HiddenValuesTests.cs
// 숨긴 값 알림 판정(HiddenValues, 스펙 2026-10-16 character-app-ui §4-6·§10-4) — 경로 표가 단계 표의 고급 칸(알림 이름 있는 줄의 설정 경로)과 정확히
// 같고 리플렉션으로 읽은 칸과 같은지, 기본 설정이면 모든 페이지 0개, 고급 값 하나면 그 페이지 1개와 맞는 이름, 뺀 칸('직접 설정'이 아닐 때의 세부·
// 프리셋 권장 프레임·숨김·내부·기본 칸)은 세지 않음, 포트 ""=="3545", 실수 오차·글 앞뒤 공백, 같은 이름은 한 번(표 순서).
// EN: Hidden-values rules — the path table equals the level table's advanced paths and reads the same field as reflection; zero on
//     defaults; one change per page with its name; exclusions; port/float/string equality; names once, in table order.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace OpenMascotAI.Settings.Tests
{
    public class HiddenValuesTests
    {
        static readonly string[] Pages = { "Menu", "Graphic", "Jarvis", "Voice", "Monitoring", "Etc", "Lock", "Update" };

        /// <summary>"section.field"·"graphics.custom.field" 경로의 필드와 그 필드를 가진 객체(테스트 전용 리플렉션).</summary>
        static (object owner, FieldInfo field) Resolve(AppSettings s, string path)
        {
            object owner = s;
            var parts = path.Split('.');
            for (int i = 0; i < parts.Length - 1; i++)
                owner = owner.GetType().GetField(parts[i], BindingFlags.Public | BindingFlags.Instance).GetValue(owner);
            return (owner, owner.GetType().GetField(parts[parts.Length - 1], BindingFlags.Public | BindingFlags.Instance));
        }

        /// <summary>같은 형의 다른 값.</summary>
        static object Other(object v)
        {
            switch (v)
            {
                case bool b: return !b;
                case int n: return n + 1;
                case float f: return f + 0.25f;
                case string t: return t + "x";
                default: throw new ArgumentException("모르는 형: " + v?.GetType());
            }
        }

        static List<string> AdvancedNoticePaths()
            => SettingLevels.All.Where(e => e.Level == SettingLevel.Advanced && e.NoticeName != null).SelectMany(e => e.Paths).ToList();

        static List<HiddenValueChange> Changed(string page, AppSettings s, Func<int, int> fps = null) => HiddenValues.Changed(page, s, fps);

        static List<string> Names(string page, AppSettings s, Func<int, int> fps = null) => HiddenValues.NoticeNames(Changed(page, s, fps));

        [Test]
        public void Readers_AreExactlyTheAdvancedNoticePaths()
        {
            Assert.That(HiddenValues.ReadablePaths, Is.EquivalentTo(AdvancedNoticePaths()));
            Assert.That(AdvancedNoticePaths().Count, Is.EqualTo(63), "고급 칸 63개 — 단계 표의 고급 줄이 바뀌면 이 수와 HiddenValues 읽기 표를 함께 고친다");
        }

        [Test]
        public void Readers_ReadTheSameFieldAsReflection()
        {
            foreach (var path in AdvancedNoticePaths())
            {
                var s = new AppSettings();
                var (owner, field) = Resolve(s, path);
                Assert.That(field, Is.Not.Null, path);
                var changed = Other(field.GetValue(owner));
                field.SetValue(owner, changed);   // 이 칸만 바꾼다 — 읽기가 다른 칸을 보면 값이 어긋난다
                Assert.That(HiddenValues.TryRead(s, path, out var read), Is.True, path);
                Assert.That(read, Is.EqualTo(changed), path);
            }
            Assert.That(HiddenValues.TryRead(new AppSettings(), "server.ip", out _), Is.False, "기본 칸은 읽기 표에 없다");
            Assert.That(HiddenValues.TryRead(null, "server.port", out _), Is.False);
        }

        [Test]
        public void Defaults_HaveNothingToShow_OnAnyPage()
        {
            var s = new AppSettings();
            foreach (var p in Pages) Assert.That(Changed(p, s), Is.Empty, p);
            s.Normalize();   // 파일에서 읽은 설정은 늘 정규화를 지난다
            foreach (var p in Pages) Assert.That(Changed(p, s), Is.Empty, p + " (Normalize 뒤)");
        }

        [Test]
        public void OneAdvancedValue_CountsOnItsPageOnly_WithItsName()
        {
            var s = new AppSettings();
            s.server.port = "3546";
            Assert.That(Names("Monitoring", s), Is.EqualTo(new[] { "포트 번호" }));
            Assert.That(Changed("Monitoring", s).Single().Path, Is.EqualTo("server.port"));
            foreach (var p in Pages.Where(p => p != "Monitoring")) Assert.That(Changed(p, s), Is.Empty, p);
        }

        [TestCase("", 0)]
        [TestCase("3545", 0)]
        [TestCase(" 3545 ", 0)]
        [TestCase("9000", 1)]
        public void Port_EmptyAndDefaultAreTheSame(string port, int expected)
        {
            var s = new AppSettings();
            s.server.port = port;
            Assert.That(Changed("Monitoring", s).Count, Is.EqualTo(expected), "'" + port + "'");
        }

        [Test]
        public void CustomGraphicsDetails_CountOnlyWhenPresetIsCustom()
        {
            var s = new AppSettings();
            s.graphics.custom.vsync = 0;
            s.graphics.custom.antiMode = 2;
            Assert.That(Changed("Graphic", s), Is.Empty, "프리셋(높음)이면 직접 설정 값은 쓰이지 않는다");
            s.graphics.presetId = GraphicsSettings.CustomPresetId;
            Assert.That(Changed("Graphic", s).Count, Is.EqualTo(2), "바꾼 값은 둘");
            Assert.That(Names("Graphic", s), Is.EqualTo(new[] { "화면 품질 세부" }), "같은 이름은 한 번");
        }

        [Test]
        public void PresetChosenFrameLimit_IsNotAChange()
        {
            Func<int, int> fps = preset => preset == 0 ? 30 : preset == 1 ? 45 : preset == 2 ? 60 : 0;   // 최저·낮음·보통의 권장 fps
            var s = new AppSettings();
            s.graphics.presetId = 0;
            s.graphics.frameLimit = GraphicsRules.FrameLimitFor(30);
            Assert.That(Changed("Graphic", s, fps), Is.Empty, "최저를 고르며 옮겨진 30fps");
            Assert.That(Names("Graphic", s), Is.EqualTo(new[] { "최대 프레임" }), "권장 fps를 모르면 기본값(60fps)과 견준다");
            s.graphics.frameLimit = GraphicsRules.FrameLimitFor(90);
            Assert.That(Names("Graphic", s, fps), Is.EqualTo(new[] { "최대 프레임" }), "사용자가 바꾼 90fps");
        }

        [Test]
        public void FloatToleranceAndTrimmedText()
        {
            var s = new AppSettings();
            s.character.idleRandomMax += HiddenValues.FloatTolerance / 2f;
            s.desktop.realTalkPixel = " " + s.desktop.realTalkPixel + " ";
            Assert.That(Changed("Menu", s), Is.Empty);
            Assert.That(Changed("Etc", s), Is.Empty);
            s.desktop.realTalkPixel = "Ultra";
            Assert.That(Names("Etc", s), Is.EqualTo(new[] { "리얼톡 세부" }));
        }

        [Test]
        public void BasicHiddenAndInternalFields_AreNeverCounted()
        {
            var s = new AppSettings();
            s.server.ip = "192.0.2.10";                          // 기본 칸
            s.voice.speakerThreshold = 0.6f;                     // 기본 칸(등록·보정이 저장하는 엄격도)
            s.graphics.custom.dynamicResolution = false;         // 숨김 칸('직접 설정'이어도 세지 않는다)
            s.graphics.presetId = GraphicsSettings.CustomPresetId;   // 화면 품질 자체는 기본 칸
            s.misc.showAdvanced = true;                          // 내부 칸
            s.misc.quietMode = true;
            foreach (var p in Pages) Assert.That(Changed(p, s), Is.Empty, p);
        }

        [Test]
        public void Names_FollowTheTableOrder_EachOnce()
        {
            var s = new AppSettings();
            s.misc.emotion = true;                    // 감정 상태 함께 보내기
            s.desktop.realTalkLookup = false;         // 리얼톡 세부
            s.desktop.captureVisible = false;         // 리얼톡 세부(같은 이름)
            s.notificationFilter.minIntervalSec = 30; // 알림 거르기
            Assert.That(Changed("Etc", s).Count, Is.EqualTo(4));
            Assert.That(Names("Etc", s), Is.EqualTo(new[] { "리얼톡 세부", "알림 거르기", "감정 상태 함께 보내기" }));
        }

        [Test]
        public void NothingToCompare_IsEmpty()
        {
            Assert.That(Changed("Etc", null), Is.Empty);
            Assert.That(Changed("", new AppSettings()), Is.Empty);
            Assert.That(Changed("Nope", new AppSettings()), Is.Empty);
            Assert.That(HiddenValues.NoticeNames(null), Is.Empty);
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/HiddenValuesTests.cs.meta`

```text
fileFormatVersion: 2
guid: 1c783048b614499dbcd80717a3eb0772
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c2unity\c2unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.HiddenValuesTests", "-testResults", "$Proj\Logs\c2_t3_red.xml", "-logFile", "$Proj\Logs\c2_t3_red.log")
Show-CompileErrors "$Proj\Logs\c2_t3_red.log"
```

Expected: 컴파일 실패 — `error CS0246: 'HiddenValueChange' 형식 또는 네임스페이스 이름을 찾을 수 없습니다.`(영어 환경이면 `The type or namespace name 'HiddenValueChange' could not be found` — 컴파일러가 형식 오류에서 멈춰 `HiddenValues`의 CS0103은 나오지 않을 수 있다), 결과 XML 없음.

- [ ] **Step 3: 판정 작성**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/HiddenValues.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Settings/HiddenValues.cs
// 숨긴 값 알림의 순수 판정(스펙 2026-10-16 character-app-ui §4-6, 공통 설계 §4-3) — '고급 설정 보기'가 꺼져 있을 때 한 페이지의 고급 칸(단계 표
// SettingLevels에서 숨긴 값 알림 이름이 있는 고급 줄의 설정 경로) 값이 기본값(new AppSettings())과 다른지 센다. 비교 대상은 [확인]을 누르면 저장될 값
// (설정 창이 열려 있으면 Draft — 부르는 쪽이 SettingsService.Active를 넘긴다)이라 고급을 켜고 바꾼 뒤 끄면 저장 전에도 알림이 뜬다.
// 같다는 판정: 켜기·끄기·정수는 그대로, 실수는 작은 오차(FloatTolerance) 허용, 글은 앞뒤 공백 무시, 포트는 ""와 "3545"(기본 포트)를 같게 본다.
// 빼는 것(결정 9): 화면 품질이 '직접 설정'이 아닐 때의 graphics.custom.*(쓰이지 않는 값 — 기본 화면의 '직접 설정' 안내가 대신 알린다), 화면 품질이
// 정한 최대 프레임(최저·낮음·보통을 고르면 GraphicsPanelController가 graphics.frameLimit를 그 프리셋 권장 fps로 옮긴다 — 그 값과 같으면 세지
// 않는다), 숨김·내부 칸과 알림 이름이 없는 줄(표에서 고급이 아니다). 값은 리플렉션 없이 경로 표(Readers)로 읽는다(IL2CPP — EditMode
// HiddenValuesTests가 리플렉션으로 표를 대조한다). 화면 줄은 GUI/SettingsUi/HiddenValuesNotice가 그린다.
// EN: Pure rules for the hidden-values notice: lists advanced settings on a page whose values differ from the defaults (the Draft
//     while the settings window is open), skipping custom graphics values unless the preset is Custom and a preset-chosen frame
//     limit. Values are read through an explicit path table (no runtime reflection — IL2CPP); a reflection test guards the table.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Settings
{
    /// <summary>기본값과 다른 고급 칸 하나 — 단계 표 줄과 그 설정 경로.</summary>
    public readonly struct HiddenValueChange
    {
        /// <summary>그 칸이 든 단계 표 줄(알림 이름·페이지·대상).</summary>
        public readonly SettingLevelEntry Entry;
        /// <summary>바뀐 설정 경로("section.field").</summary>
        public readonly string Path;

        /// <summary>필드를 그대로 채운다.</summary>
        public HiddenValueChange(SettingLevelEntry entry, string path)
        {
            Entry = entry;
            Path = path;
        }
    }

    /// <summary>숨긴 값 알림 판정(순수, EditMode HiddenValuesTests).</summary>
    public static class HiddenValues
    {
        /// <summary>서버 기본 포트 — Server/Protocol/ServerUrls.DefaultPort와 같은 값(이 어셈블리는 Server.Protocol을 모른다). 빈 포트 칸과 같게 본다.</summary>
        public const string DefaultPort = "3545";
        /// <summary>실수 칸을 같다고 볼 오차(슬라이더 0~1 값·초 단위 값).</summary>
        public const float FloatTolerance = 0.0001f;

        const string CustomGraphicsPrefix = "graphics.custom.";
        const string FrameLimitPath = "graphics.frameLimit";
        const string PortPath = "server.port";

        static readonly AppSettings s_defaults = new AppSettings();

        // 고급 칸 경로 → 값 읽기(리플렉션 없이 — IL2CPP). 단계 표에서 알림 이름이 있는 고급 줄의 경로와 정확히 같아야 한다(EditMode 대조).
        static readonly Dictionary<string, Func<AppSettings, object>> Readers = new Dictionary<string, Func<AppSettings, object>>(StringComparer.Ordinal)
        {
            // 캐릭터 — 대기 모션 간격
            ["character.idleMotionRandom"] = s => s.character.idleMotionRandom,
            ["character.idleRandomMax"] = s => s.character.idleRandomMax,
            ["character.idleRandomMin"] = s => s.character.idleRandomMin,
            ["character.idleFixed"] = s => s.character.idleFixed,
            // 그래픽 — 최대 프레임·화면 품질 세부('직접 설정'일 때만 센다)
            ["graphics.frameLimit"] = s => s.graphics.frameLimit,
            ["graphics.custom.vsync"] = s => s.graphics.custom.vsync,
            ["graphics.custom.antiMode"] = s => s.graphics.custom.antiMode,
            ["graphics.custom.msaaQuality"] = s => s.graphics.custom.msaaQuality,
            ["graphics.custom.fxaaFastMode"] = s => s.graphics.custom.fxaaFastMode,
            ["graphics.custom.fxaaKeepAlpha"] = s => s.graphics.custom.fxaaKeepAlpha,
            ["graphics.custom.smaaQuality"] = s => s.graphics.custom.smaaQuality,
            ["graphics.custom.taaJitterSpread"] = s => s.graphics.custom.taaJitterSpread,
            ["graphics.custom.taaStationaryBlending"] = s => s.graphics.custom.taaStationaryBlending,
            ["graphics.custom.taaMotionBlending"] = s => s.graphics.custom.taaMotionBlending,
            ["graphics.custom.taaSharpness"] = s => s.graphics.custom.taaSharpness,
            ["graphics.custom.anisotropic"] = s => s.graphics.custom.anisotropic,
            ["graphics.custom.mipmapLimit"] = s => s.graphics.custom.mipmapLimit,
            ["graphics.custom.renderingPath"] = s => s.graphics.custom.renderingPath,
            // 자비스 — 한 번 더 묻기 세부
            ["jarvis.confirmPower"] = s => s.jarvis.confirmPower,
            ["jarvis.confirmRecycle"] = s => s.jarvis.confirmRecycle,
            ["jarvis.confirmForceKill"] = s => s.jarvis.confirmForceKill,
            ["jarvis.confirmFileOverwrite"] = s => s.jarvis.confirmFileOverwrite,
            ["jarvis.confirmInput"] = s => s.jarvis.confirmInput,
            ["jarvis.confirmMascotMode"] = s => s.jarvis.confirmMascotMode,
            ["jarvis.confirmPowershell"] = s => s.jarvis.confirmPowershell,
            ["jarvis.confirmAppExit"] = s => s.jarvis.confirmAppExit,
            ["jarvis.confirmWaitSec"] = s => s.jarvis.confirmWaitSec,
            ["jarvis.textConfirm"] = s => s.jarvis.textConfirm,
            ["jarvis.confirmRemember"] = s => s.jarvis.confirmRemember,
            // 자비스 — 도구 허용
            ["jarvis.allowApp"] = s => s.jarvis.allowApp,
            ["jarvis.allowWindow"] = s => s.jarvis.allowWindow,
            ["jarvis.allowSystem"] = s => s.jarvis.allowSystem,
            ["jarvis.allowDisplay"] = s => s.jarvis.allowDisplay,
            ["jarvis.allowFile"] = s => s.jarvis.allowFile,
            ["jarvis.allowWeb"] = s => s.jarvis.allowWeb,
            ["jarvis.allowShell"] = s => s.jarvis.allowShell,
            ["jarvis.allowMedia"] = s => s.jarvis.allowMedia,
            ["jarvis.allowInput"] = s => s.jarvis.allowInput,
            ["jarvis.allowTimer"] = s => s.jarvis.allowTimer,
            ["jarvis.allowClipboard"] = s => s.jarvis.allowClipboard,
            ["jarvis.allowNotes"] = s => s.jarvis.allowNotes,
            ["jarvis.allowScreen"] = s => s.jarvis.allowScreen,
            ["jarvis.allowSelf"] = s => s.jarvis.allowSelf,
            ["jarvis.allowNetwork"] = s => s.jarvis.allowNetwork,
            ["jarvis.allowMemory"] = s => s.jarvis.allowMemory,
            // 자비스 — 실행 기록 남기기·한도·파일 색인·캐릭터 말투
            ["jarvis.showInLog"] = s => s.jarvis.showInLog,
            ["jarvis.maxCalls"] = s => s.jarvis.maxCalls,
            ["jarvis.toolTimeoutSec"] = s => s.jarvis.toolTimeoutSec,
            ["jarvis.fileIndexOn"] = s => s.jarvis.fileIndexOn,
            ["jarvis.fileIndexAllDrives"] = s => s.jarvis.fileIndexAllDrives,
            ["jarvis.fileIndexWatch"] = s => s.jarvis.fileIndexWatch,
            ["jarvis.useLora"] = s => s.jarvis.useLora,
            // 서버 연결 — 포트 번호
            ["server.port"] = s => s.server.port,
            // 일반 — 리얼톡 세부·알림 거르기·감정 상태 함께 보내기
            ["desktop.realTalkPixel"] = s => s.desktop.realTalkPixel,
            ["desktop.minSendInterval"] = s => s.desktop.minSendInterval,
            ["desktop.captureMonitor"] = s => s.desktop.captureMonitor,
            ["desktop.realTalkLookup"] = s => s.desktop.realTalkLookup,
            ["desktop.captureVisible"] = s => s.desktop.captureVisible,
            ["notificationFilter.allowApps"] = s => s.notificationFilter.allowApps,
            ["notificationFilter.blockApps"] = s => s.notificationFilter.blockApps,
            ["notificationFilter.minIntervalSec"] = s => s.notificationFilter.minIntervalSec,
            ["notificationFilter.collectWhenBusy"] = s => s.notificationFilter.collectWhenBusy,
            ["misc.emotion"] = s => s.misc.emotion,
        };

        /// <summary>값을 읽을 수 있는 경로(고급 칸) — EditMode가 단계 표와 대조한다.</summary>
        public static IEnumerable<string> ReadablePaths => Readers.Keys;

        /// <summary>경로의 값(상자에 넣은 bool·int·float·string). 표에 없는 경로·빈 설정이면 false.</summary>
        public static bool TryRead(AppSettings s, string path, out object value)
        {
            value = null;
            if (s == null || path == null || !Readers.TryGetValue(path, out var read)) return false;
            value = read(s);
            return true;
        }

        /// <summary>
        /// 그 페이지에서 기본값과 다른 고급 칸(표 순서). values = [확인]이면 저장될 값(SettingsService.Active). suggestedFpsOf = 화면 품질 프리셋 →
        /// 권장 fps(GraphicsPresetLibrary.SuggestedFpsOf — 없으면 최대 프레임을 기본값하고만 견준다). 페이지가 비었거나 values가 없으면 빈 목록.
        /// </summary>
        public static List<HiddenValueChange> Changed(string page, AppSettings values, Func<int, int> suggestedFpsOf = null)
        {
            var list = new List<HiddenValueChange>();
            if (values == null || string.IsNullOrEmpty(page)) return list;
            foreach (var e in SettingLevels.All)
            {
                if (e.Page != page || e.Level != SettingLevel.Advanced || e.NoticeName == null) continue;
                foreach (var path in e.Paths)
                {
                    if (IsExcluded(path, values)) continue;
                    if (!TryRead(values, path, out var now) || !TryRead(s_defaults, path, out var def)) continue;
                    if (Same(path, now, def)) continue;
                    if (path == FrameLimitPath && IsPresetFrameLimit(values, suggestedFpsOf)) continue;
                    list.Add(new HiddenValueChange(e, path));
                }
            }
            return list;
        }

        /// <summary>알림에 쓸 이름(표 순서, 같은 이름은 한 번) — 번역 전 원문(SettingLevels의 // loc-key 상수).</summary>
        public static List<string> NoticeNames(IReadOnlyList<HiddenValueChange> changed)
        {
            var names = new List<string>();
            if (changed == null) return names;
            foreach (var c in changed)
                if (c.Entry != null && c.Entry.NoticeName != null && !names.Contains(c.Entry.NoticeName)) names.Add(c.Entry.NoticeName);
            return names;
        }

        /// <summary>비교에서 빼는 칸인가 — 화면 품질이 '직접 설정'이 아닐 때의 graphics.custom.*(쓰이지 않는 값).</summary>
        public static bool IsExcluded(string path, AppSettings values)
            => path != null && path.StartsWith(CustomGraphicsPrefix, StringComparison.Ordinal)
               && values != null && values.graphics != null && !values.graphics.IsCustom;

        /// <summary>
        /// 두 값이 같은가 — 포트는 ""와 기본 포트를 같게, 글은 앞뒤 공백을 무시하고, 실수는 FloatTolerance까지, 그 밖(켜기·끄기·정수)은 그대로.
        /// </summary>
        public static bool Same(string path, object a, object b)
        {
            if (path == PortPath) return NormalizePort(a as string) == NormalizePort(b as string);
            if (a is string || b is string) return string.Equals((a as string ?? "").Trim(), (b as string ?? "").Trim(), StringComparison.Ordinal);
            if (a is float fa && b is float fb) return Math.Abs(fa - fb) <= FloatTolerance;
            return Equals(a, b);
        }

        /// <summary>최대 프레임이 지금 화면 품질 프리셋의 권장 fps와 같은가(프리셋을 고를 때 GraphicsPanelController가 옮겨 놓은 값).</summary>
        static bool IsPresetFrameLimit(AppSettings values, Func<int, int> suggestedFpsOf)
        {
            if (suggestedFpsOf == null || values.graphics.IsCustom) return false;
            int fps = suggestedFpsOf(values.graphics.presetId);
            return fps > 0 && Math.Abs(values.graphics.frameLimit - GraphicsRules.FrameLimitFor(fps)) <= FloatTolerance;
        }

        /// <summary>포트 표기 — 앞뒤 공백을 걷고, 비었으면 기본 포트.</summary>
        static string NormalizePort(string port)
        {
            var p = (port ?? "").Trim();
            return p.Length == 0 ? DefaultPort : p;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/HiddenValues.cs.meta`

```text
fileFormatVersion: 2
guid: 31ce82f7e62540dfae4a8ef1d72eb648
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c2unity\c2unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.HiddenValuesTests", "-testResults", "$Proj\Logs\c2_t3.xml", "-logFile", "$Proj\Logs\c2_t3.log")
Read-TestRun "$Proj\Logs\c2_t3.xml"
```

Expected: `total=14 passed=14 failed=0`. `Readers_AreExactlyTheAdvancedNoticePaths`가 실패하면 표(단계 표의 고급·알림 이름 줄)와 읽기 표가 어긋난 것 — 빠진 경로를 `Readers`에 더한다(테스트를 고치지 않는다). `Readers_ReadTheSameFieldAsReflection`이 실패하면 그 경로의 읽기 람다가 다른 칸을 읽는다.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/HiddenValues.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/HiddenValues.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Settings/HiddenValuesTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/HiddenValuesTests.cs.meta
git commit -m "feat(client): 숨긴 값 판정(Settings/HiddenValues) — 고급이 꺼져 있을 때 페이지의 고급 칸(단계 표의 알림 이름 줄 63칸)이 기본값과 다른지, 저장될 값 기준·실수 오차·글 공백·포트 빈칸=3545, 직접 설정이 아닐 때 화면 품질 세부와 프리셋이 정한 최대 프레임은 빼고, 이름은 표 순서로 한 번씩 — 스펙 2026-10-16 character-app-ui §4-6, 캐릭터 앱 C2

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 4: 11탭으로 한 번 굽기 — 표·`TabsEnum`·두 베이커·런타임 경로·번역 표·관리 패널 화면 이름(한 커밋)

스펙 §2-1·§2-2·§2-5·§13: 탭을 합치고 이름을 바꾸는 일은 씬·`TabsEnum`·이름으로 찾는 런타임 길·번역 표·관리 패널의 화면 이름 표가 한꺼번에 바뀌어야 맞는다 — 하나라도 따로 들어가면 그 사이 커밋에서 탭 번호가 어긋나거나(트레이가 엉뚱한 탭을 연다) 관리 패널이 없는 탭 이름을 안내한다. 그래서 이 Task 전체가 커밋 하나다.

무엇이 바뀌나(베이크 뒤 씬):
- 메뉴 11개(위→아래, 구분선 4개 — 캐릭터 | 기능 | 관리 | 도움말 | 고급): 캐릭터 · 그래픽 | 자비스 · 소리·마이크 · 서버 연결 · 일반 | 잠금 · 업데이트 | 도움말 · 정보 | 개발자 도구. 나브 오브젝트·페이지 이름은 내부 이름이라 그대로(`Nav_기타`의 라벨이 '일반', `Nav_디버그`의 라벨이 '개발자 도구'). 없어지는 것: 나브 버튼 `Nav_사운드`·`Nav_비밀번호`·`Nav_초기화`, 페이지 `Sound`·`Password`·`Reset`.
- 소리·마이크(`Voice`): 스피커 `OutputCard` → 마이크 `MicCard`(둘 다 옛 사운드 탭에서) → 이름 부르면 대답 `CallCard` → 내 목소리만 듣기 `SpeakerCard` → 말 시작·끝 감지 파일 `VadCard`. 이름이 같던 두 "Card"는 안의 서명 행(`CallNow`·`VadDownLoad`)으로 이름을 붙인다(`CardSignatures`).
- 잠금(`Lock`): 잠금 카드 → 그 확인 카드 → 비밀번호 바꾸기 `PasswordCard`(옛 비밀번호 탭의 카드).
- 일반(`Etc`): 지금 카드 8개 뒤에 간격 줄 `ResetGap`(16px) → 빨간 '설정 초기화' `ResetCard`(머리 글자와 [초기화] 글자가 `UiTheme.Danger`) → 그 확인 카드 `ResetConfirmCard`(옛 초기화 탭의 두 카드 — 확인 카드는 런타임 인라인 확인 카드(서버 다시 시작 등)의 복제 원본이기도 하다).
- 기본 카드 안 고급 줄은 카드 맨 아래: 캐릭터 카드의 그림 품질(`TextureQuality`), 반응 카드의 대기 모션 간격 넷, 리얼톡 카드는 말 거는 정도(`SpeakLevel`)가 맨 위로 — 세부 다섯이 그 아래. 연결 카드는 [서버 IP · 접속 코드 · 안내 · 포트 · 서버 설정 적용] — [서버 설정 적용]은 C5까지 기본 단계라 포트(고급)가 그 바로 위다(테스트의 예외 한 줄).
- 씬 글자: '즉시 적용' 배지 5개 → '바로 저장'(캐릭터·크기·감정 이미지·잠금·비밀번호 바꾸기 카드 머리), 창 제목 '로그' → '대화 기록'·'캐릭터 매핑' → '표정·모션 설정'(제목 글자와 `WindowChrome.Title` 값 둘 다).

카드 머리·행 이름·빈칸 안내 글(예: '비밀번호 변경' → '비밀번호 바꾸기')은 탭별 단계(C4)가 바꾼다 — 이 Task는 구조·탭 이름·배지·창 제목만.

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs`, `Settings/SettingLevels.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UISettingEnums.cs` (`TabsEnum`)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs`, `Editor/SettingTabOrderBaker.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs`, `.Tray.cs`, `.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Close.cs`, `SettingController.Tabs.cs`, `SettingsLayoutCheck.cs`, `SoundTabController.cs`, `GUI/Widgets/InlineConfirmCard.cs`, `JarvisHost/JarvisHost.Tools.cs`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` (+7), `SettingLevelsTests.cs` (+1)
- Bake: `OpenMascotAI_Client/Assets/Scenes/MainScene.unity` (베이커 둘 — 손 편집 없음)
- Modify(도구): `OpenMascotAI_Client/Assets/Resources/Localization/en.json`, `OpenMascotAI_Server/Ui/web/i18n/en.json`, `scripts/ui/client_copy_gate.json`
- Modify(관리 패널): `OpenMascotAI_Server/Ui/web/js/client_screens.js`, `Ui/web/js/tabs/asr.js`, `Ui/web/js/tabs/devices/remote.js`, `tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — 머리 주석:

바꾸기 전:
```csharp
// 설정 탭 카드 순서의 단일 진실(SettingsLayoutSpec)이 스펙 2026-10-07 §2와 같고 자기모순이 없는지, 그리고 MainScene에
// 새 카드 머리글이 구워져 있고 없어진 머리글이 남아 있지 않은지(베이커 실행 여부) 검사한다.
// EN: Guards the settings-card order spec (single source of truth) against the design doc and checks MainScene carries
//     the merged-card headers while the retired ones are gone.
```
바꾼 뒤:
```csharp
// 설정 탭 카드 순서의 단일 진실(SettingsLayoutSpec)이 스펙 2026-10-07 §2·2026-10-16 character-app-ui §2(탭 재구성)와 같고 자기모순이 없는지,
// 그리고 MainScene에 새 카드 머리글·탭 이름·'바로 저장' 배지·창 제목이 구워져 있고 없어진 머리글·옛 탭 이름·옛 배지가 남아 있지 않은지(베이커 실행 여부) 검사한다.
// EN: Guards the settings-card order spec (single source of truth, incl. the 2026-10 tab merge) against the design docs and checks
//     MainScene carries the merged-card headers, new tab labels, badges and window titles while the retired ones are gone.
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — 페이지 목록 테스트(5 → 6 — 소리·마이크·잠금이 굽는 페이지가 된다):

바꾸기 전:
```csharp
        public void Pages_AreTheFiveSceneBakedTabs()
        {
            // 자비스·사운드·음성은 코드가 행을 만들어 스펙 밖(JarvisTabController.BuildRows 순서)이다.
            Assert.That(SettingsLayoutSpec.PageIds, Is.EqualTo(new[] { "Menu", "Graphic", "Monitoring", "Etc" }));
```
바꾼 뒤:
```csharp
        public void Pages_AreTheSixSceneBakedTabs()
        {
            // 자비스는 코드가 행을 만들어 스펙 밖(JarvisTabController.BuildRows 순서)이다. 소리·마이크·잠금은 2026-10 탭 재구성으로 카드 순서를 이 표가 갖는다.
            Assert.That(SettingsLayoutSpec.PageIds, Is.EqualTo(new[] { "Menu", "Graphic", "Voice", "Monitoring", "Etc", "Lock" }));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — 소리·마이크·잠금·탭 합치기·탭 이름·씬 글자 테스트(새로):

바꾸기 전:
```csharp
            Assert.That(Rows("Menu", "BubbleInputCard"), Is.EqualTo(new[] { "BubbleText", "IconFade", "FontSize" }));
        }
```
바꾼 뒤:
```csharp
            Assert.That(Rows("Menu", "BubbleInputCard"), Is.EqualTo(new[] { "BubbleText", "IconFade", "FontSize" }));
            // 기본 카드 안의 고급 줄은 맨 아래(스펙 2026-10-16 §2-5) — 그림 품질, 대기 모션 간격 넷
            Assert.That(Rows("Menu", "CharacterCard").Last(), Is.EqualTo("TextureQuality"));
            Assert.That(Rows("Menu", "ReactionCard"), Is.EqualTo(new[]
            {
                "IsMouseChaser", "IsIdleMotion", "IsTouchMotion", "IsThinkBalloon",
                "IdleMotionRandom", "IdleMotionRandomMax", "IdleMotionRandomMin", "IdleMotionFixed",
            }));
        }

        [Test]
        public void SoundAndMicTab_SpeakerMicCallNameMyVoiceThenVoiceDetectionFile()
        {
            // 스펙 2026-10-16 §2-2: 스피커 → 마이크 → 이름 부르면 대답 → 내 목소리만 듣기 → 말 시작·끝 감지 파일(이름이 같던 두 "Card"는 CallCard·VadCard)
            Assert.That(Ids("Voice"), Is.EqualTo(new[] { "OutputCard", "MicCard", "CallCard", "SpeakerCard", "VadCard" }));
        }

        [Test]
        public void LockTab_LockThenItsConfirmThenPassword()
        {
            Assert.That(Ids("Lock"), Is.EqualTo(new[] { "Card", "ConfirmCard", SettingsLayoutSpec.PasswordCardId }));
        }

        [Test]
        public void TabMerge_MovesFiveCards_AndRetiresThreePages()
        {
            Assert.That(SettingsLayoutSpec.CardMoves, Is.EqualTo(new[]
            {
                ("Sound", "OutputCard", "Voice", "OutputCard"),
                ("Sound", "MicCard", "Voice", "MicCard"),
                ("Password", "Card", "Lock", "PasswordCard"),
                ("Reset", "Card", "Etc", "ResetCard"),
                ("Reset", "ConfirmCard", "Etc", "ResetConfirmCard"),
            }));
            Assert.That(SettingsLayoutSpec.RetiredPages, Is.EqualTo(new[] { "Sound", "Password", "Reset" }));
            foreach (var (fromPage, _, toPage, id) in SettingsLayoutSpec.CardMoves)
            {
                Assert.That(SettingsLayoutSpec.PageIds, Has.No.Member(fromPage), fromPage + " — 옛 페이지는 굽는 페이지가 아니다");
                Assert.That(Ids(toPage), Has.Member(id), toPage + "에 옮긴 카드 " + id + "의 자리가 없다");
            }
            Assert.That(SettingsLayoutSpec.ConfirmCardSourcePath, Is.EqualTo("ContentArea/Etc/Viewport/Content/ResetConfirmCard"));
        }

        [Test]
        public void TabLabels_FollowTheSpecNames()
        {
            // 스펙 2026-10-16 §2-1·결정 2 — 나브 라벨(SettingTabOrderBaker가 굽는다). 영어는 번역 표(스펙 §5-3)
            Assert.That(new[]
            {
                SettingsLayoutSpec.TabCharacter, SettingsLayoutSpec.TabGraphic, SettingsLayoutSpec.TabJarvis, SettingsLayoutSpec.TabSoundMic,
                SettingsLayoutSpec.TabServer, SettingsLayoutSpec.TabGeneral, SettingsLayoutSpec.TabLock, SettingsLayoutSpec.TabUpdate,
                SettingsLayoutSpec.TabHelp, SettingsLayoutSpec.TabAbout, SettingsLayoutSpec.TabDeveloper,
            }, Is.EqualTo(new[] { "캐릭터", "그래픽", "자비스", "소리·마이크", "서버 연결", "일반", "잠금", "업데이트", "도움말", "정보", "개발자 도구" }));
        }

        [Test]
        public void SceneTexts_RenameTheFiveBadges_AndTwoWindowTitles()
        {
            Assert.That(SettingsLayoutSpec.SceneTexts.Count, Is.EqualTo(5));
            foreach (var (path, oldText, newText) in SettingsLayoutSpec.SceneTexts)
            {
                Assert.That(path, Does.EndWith("/CardHeader/ImmediateBadge/Label"), path);
                Assert.That(oldText, Is.EqualTo("즉시 적용"), path);
                Assert.That(newText, Is.EqualTo(SettingsLayoutSpec.SaveInstantlyBadge), path);
            }
            Assert.That(SettingsLayoutSpec.SaveInstantlyBadge, Is.EqualTo("바로 저장"));
            Assert.That(SettingsLayoutSpec.WindowTitles, Is.EqualTo(new[]
            {
                ("LogPanel", "로그", "대화 기록"),
                ("CharacterMappingPanel", "캐릭터 매핑", "표정·모션 설정"),
            }));
        }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — 일반 탭 테스트(빨간 '설정 초기화' 카드가 맨 아래)와 서버 탭의 행 순서:

바꾸기 전:
```csharp
            Assert.That(Rows("Monitoring", "StatusCard"), Is.EqualTo(new[] { "Status" }));
            Assert.That(Rows("Monitoring", "RebootCard"), Is.EqualTo(new[] { "ForceReset" }));
        }

        [Test]
        public void EtcTab_EightCards_GroupedByTopic()
        {
            Assert.That(Ids("Etc"), Is.EqualTo(new[]
            {
                "LanguageCard", "WindowScaleCard", "StartupCard", "RealTalkCard",
                "NotificationFilterCard", "DoNotDisturbCard", "EmotionAnalysisCard", "HotkeyCard",
            }));
            Assert.That(Rows("Etc", "StartupCard"), Is.EqualTo(new[] { "IsLaunchOnStartup", "IsRestoreLastState", "IsDailyGreeting" }));
            Assert.That(Rows("Etc", "RealTalkCard"), Is.EqualTo(new[]
                { "RealtimePixel", "minSendInterval", "CaptureMonitor", "SpeakLevel", "IsRealTalkLookup", "IsCaptureVisible" }));
```
바꾼 뒤:
```csharp
            // 포트(고급)는 [서버 설정 적용] 바로 위 — C5에서 그 버튼이 숨김이 되면 고급 줄이 맨 아래
            Assert.That(Rows("Monitoring", "ConnectionCard"), Is.EqualTo(new[] { "IP", "AccessToken", "AccessTokenHint", "ServerPort", "ServerApply" }));
            Assert.That(Rows("Monitoring", "StatusCard"), Is.EqualTo(new[] { "Status" }));
            Assert.That(Rows("Monitoring", "RebootCard"), Is.EqualTo(new[] { "ForceReset" }));
        }

        [Test]
        public void GeneralTab_TenCards_GroupedByTopic_ResetLastAndRed()
        {
            Assert.That(Ids("Etc"), Is.EqualTo(new[]
            {
                "LanguageCard", "WindowScaleCard", "StartupCard", "RealTalkCard",
                "NotificationFilterCard", "DoNotDisturbCard", "EmotionAnalysisCard", "HotkeyCard",
                "ResetCard", "ResetConfirmCard",
            }));
            Assert.That(SettingsLayoutSpec.ResetPage, Is.EqualTo("Etc"));
            Assert.That(SettingsLayoutSpec.ResetGapHeight, Is.GreaterThan(0f));
            Assert.That(Rows("Etc", "StartupCard"), Is.EqualTo(new[] { "IsLaunchOnStartup", "IsRestoreLastState", "IsDailyGreeting" }));
            // 말 거는 정도(기본) 다음에 리얼톡 세부(고급) 다섯
            Assert.That(Rows("Etc", "RealTalkCard"), Is.EqualTo(new[]
                { "SpeakLevel", "RealtimePixel", "minSendInterval", "CaptureMonitor", "IsRealTalkLookup", "IsCaptureVisible" }));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — 끝에 씬 검사 둘(새 탭 이름·배지·창 제목이 있다 / 옛 이름이 없다):

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        [Test]
        public void MainScene_CarriesNewTabNamesBadgesAndTitles()
        {
            // 2026-10 탭 재구성 — SettingTabOrderBaker(탭 이름)와 SettingsLayoutBaker(배지·창 제목)가 굽는다
            var texts = SceneTexts();
            var wanted = new[]
            {
                SettingsLayoutSpec.TabCharacter, SettingsLayoutSpec.TabGraphic, SettingsLayoutSpec.TabJarvis, SettingsLayoutSpec.TabSoundMic,
                SettingsLayoutSpec.TabServer, SettingsLayoutSpec.TabGeneral, SettingsLayoutSpec.TabLock, SettingsLayoutSpec.TabUpdate,
                SettingsLayoutSpec.TabHelp, SettingsLayoutSpec.TabAbout, SettingsLayoutSpec.TabDeveloper,
                SettingsLayoutSpec.ChatHistoryTitle, SettingsLayoutSpec.MappingWindowTitle,
            };
            foreach (var t in wanted)
                Assert.That(texts, Has.Member(t), t + " 문구가 씬에 없다 — SettingsLayoutBaker → SettingTabOrderBaker 실행");
            Assert.That(texts.Count(t => t == SettingsLayoutSpec.SaveInstantlyBadge), Is.EqualTo(5), "'바로 저장' 배지 5개");
        }

        [Test]
        public void MainScene_HasNoRetiredTabNamesOrBadges()
        {
            // 옛 탭 이름·배지·창 제목 — 씬에서 그 글자만 쓰던 곳(나브 라벨·배지·제목)이 모두 바뀌었다(정확히 같은 글만 본다 — '가이드'·'About me'·'로그'는
            // 다른 곳(옛 팝업 머리·개발자 도구 카드)에도 있어 여기서 보지 않는다)
            var texts = SceneTexts();
            var left = new[] { "음성", "사운드", "서버", "기타", "비밀번호", "디버그", "즉시 적용", "캐릭터 매핑" }.Where(t => texts.Contains(t)).ToArray();
            Assert.That(left, Is.Empty, "옛 탭 이름·배지가 씬에 남아 있다(베이커 미실행 또는 옛 탭 베이커 재실행): " + string.Join(", ", left));
        }
    }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs` — 줄이 있는 페이지 목록(사운드·비밀번호·초기화 페이지가 없어진다):

바꾸기 전:
```csharp
            Assert.That(SettingLevels.RowPages, Is.EqualTo(new[]
                { "Menu", "Graphic", "Jarvis", "Voice", "Sound", "Monitoring", "Etc", "Lock", "Password", "Update", "Reset" }));
```
바꾼 뒤:
```csharp
            // 2026-10 탭 재구성(C2) — 사운드·비밀번호·초기화 페이지는 없어졌다(카드는 소리·마이크·잠금·일반으로)
            Assert.That(SettingLevels.RowPages, Is.EqualTo(new[]
                { "Menu", "Graphic", "Jarvis", "Voice", "Monitoring", "Etc", "Lock", "Update" }));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs` — 끝에 스펙 카드의 고급 줄이 맨 아래인지 보는 테스트:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        [Test]
        public void SpecCards_KeepAdvancedRowsAtTheBottom()
        {
            // 기본 카드 안의 고급 줄은 카드 맨 아래에 모인다(스펙 §2-5 행 순서 — 런타임이 그 앞에 "고급" 소제목을 끼운다). 행 순서를 정한 카드마다 본다.
            // 예외 하나: 서버 연결 카드의 [서버 설정 적용](ServerApply)은 저장 방식 단계(C5)에서 숨김이 될 때까지 기본이라 포트(고급) 뒤에 있다 — C5에서 지운다.
            var pendingHidden = new[] { "Monitoring/ConnectionCard/ServerApply" };
            int withTail = 0;
            foreach (var page in SettingsLayoutSpec.PageIds)
                foreach (var card in SettingsLayoutSpec.CardsOf(page).Where(c => c.Rows != null))
                {
                    var levels = SettingLevels.SpecRowLevels(page, card);
                    for (int i = 0; i < card.Rows.Length; i++)
                        if (pendingHidden.Contains(page + "/" + card.Id + "/" + card.Rows[i])) levels[i] = SettingLevel.Hidden;
                    bool mixed = levels.Contains(SettingLevel.Advanced) && levels.Contains(SettingLevel.Basic);
                    if (!mixed) continue;
                    Assert.That(SettingLevels.AdvancedTailStart(levels), Is.GreaterThan(0),
                        page + "/" + card.Id + " — 고급 줄이 맨 아래에 모여 있지 않다: " + string.Join(",", card.Rows));
                    withTail++;
                }
            Assert.That(withTail, Is.EqualTo(5), "고급 꼬리가 있는 기본 카드 — 캐릭터·반응·서버 연결·리얼톡·알림");
        }
    }
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c2unity\c2unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Settings.Tests.SettingLevelsTests", "-testResults", "$Proj\Logs\c2_t4_red.xml", "-logFile", "$Proj\Logs\c2_t4_red.log")
Show-CompileErrors "$Proj\Logs\c2_t4_red.log"
```

Expected: 컴파일 실패 — `error CS0117: 'SettingsLayoutSpec'에는 'CardMoves'에 대한 정의가 포함되어 있지 않습니다.`와 같은 꼴로 `ChatHistoryTitle`·`ConfirmCardSourcePath`·`SceneTexts`·`TabSoundMic` 등(영어 환경이면 `… does not contain a definition for …`), 결과 XML 없음.

- [ ] **Step 3: 표 — `SettingsLayoutSpec`(탭 합치기·탭 이름·페이지 6개)과 `SettingLevels`(대상 이름)**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — 머리 주석:

바꾸기 전:
```csharp
// 설정 창 카드 순서의 단일 진실(스펙 2026-10-07 settings-tab-reorder §2). 위→아래 = 처음에 꼭 만지는 것 → 자주 켜고 끄는 것 →
// 한 번 맞추면 안 보는 것. 씬이 굽는 네 탭(캐릭터 Menu·그래픽 Graphic·서버 Monitoring·기타 Etc)만 다룬다 — 자비스·사운드·음성은 코드가
// 행을 만들어 그 코드 순서가 진실이다(JarvisTabController.BuildRows).
// 보는 곳: Editor/SettingsLayoutBaker(씬을 이 순서로 다시 쌓음)·GUI/SettingsUi/SettingsLayoutCheck(기동 자가 점검)·EditMode 테스트.
// EN: Single source of truth for the settings-card order per tab (scene-baked tabs only); the baker, the startup self-check
//     and the tests all read these lists.
```
바꾼 뒤:
```csharp
// 설정 창 카드 순서의 단일 진실(스펙 2026-10-07 settings-tab-reorder §2, 2026-10 탭 재구성 — 스펙 2026-10-16 character-app-ui §2-5).
// 위→아래 = 처음에 꼭 만지는 것 → 자주 켜고 끄는 것 → 한 번 맞추면 안 보는 것. 씬이 굽는 여섯 탭(캐릭터 Menu·그래픽 Graphic·소리·마이크 Voice·
// 서버 연결 Monitoring·일반 Etc·잠금 Lock)의 카드 순서와, 탭을 합치며 옮기는 카드(CardMoves)·지우는 옛 페이지(RetiredPages)·탭 이름(Tab*)·
// 씬 글자 바꾸기(SceneTexts·WindowTitles)·'설정 초기화' 빨간 카드 앞 간격을 갖는다. 자비스는 코드가 행을 만들어 그 코드 순서가 진실이다
// (JarvisTabController.BuildRows). 기본 카드 안의 고급 줄(Settings/SettingLevels)은 행 순서(Rows)에서 카드 맨 아래에 모은다 — 런타임이 그 앞에
// "고급" 소제목 줄을 끼운다(스펙 §4-3). 단계만 바꿀 때는 이 표가 아니라 SettingLevels를 고친다(베이크 없음).
// 보는 곳: Editor/SettingsLayoutBaker(씬을 이 순서로 다시 쌓음)·Editor/SettingTabOrderBaker(탭 이름)·GUI/SettingsUi/SettingsLayoutCheck(기동 자가
// 점검)·GUI/SettingsUi/SettingsViewFilter("고급" 소제목)·GUI/Bootstrap(옮긴 카드의 경로)·EditMode 테스트.
// EN: Single source of truth for the settings-card order per scene-baked tab plus the 2026-10 tab merge (card moves, retired pages,
//     tab labels, scene text replacements, the separated red reset card); the bakers, the startup self-check and the tests read it.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — 탭 합치기 상수·표(카드 이름, 탭 이름, 배지·창 제목, `CardMoves`·`RetiredPages`·`SceneTexts`·`WindowTitles`):

바꾸기 전:
```csharp
        /// <summary>'설정 초기화' 빨간 카드 — 옛 초기화 탭의 카드를 일반 탭 맨 아래로 옮긴 이름.</summary>
        public const string ResetCardId = "ResetCard";

        /// <summary>옮기면서 라벨을 바꾸는 행(행 이름 → (옛 라벨 원문, 새 라벨 원문)). 옛 문구는 템플릿 행에도 남아 있어 번역표에서 지우지 않는다.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>'설정 초기화' 빨간 카드 — 옛 초기화 탭의 카드를 일반 탭 맨 아래로 옮긴 이름.</summary>
        public const string ResetCardId = "ResetCard";
        /// <summary>'설정 초기화' 확인 카드 — 런타임 인라인 확인 카드(서버 다시 시작 등)의 복제 원본이기도 하다(ConfirmCardSourcePath).</summary>
        public const string ResetConfirmCardId = "ResetConfirmCard";
        /// <summary>'설정 초기화' 카드가 있는 페이지(일반 — 옛 기타).</summary>
        public const string ResetPage = "Etc";
        /// <summary>
        /// 인라인 확인 카드 복제 원본의 경로(SettingPanel 기준) — 서버 다시 시작 확인(UiRuntimeBootstrap.WireServerRebootButton)과 뒤 단계의 새 확인
        /// 카드(스펙 §9-2)가 함께 쓴다. 2026-10 탭 재구성 전에는 옛 초기화 탭(Reset 페이지)의 ConfirmCard였다.
        /// </summary>
        public const string ConfirmCardSourcePath = "ContentArea/" + ResetPage + "/Viewport/Content/" + ResetConfirmCardId;
        /// <summary>'설정 초기화' 카드 바로 위 간격 오브젝트(빈 줄 — 카드가 아니다) — 위 카드와 떨어진 빨간 카드(스펙 §2-5).</summary>
        public const string ResetGapName = "ResetGap";
        /// <summary>그 간격의 높이(px) — 카드 사이 간격에 더해진다.</summary>
        public const float ResetGapHeight = 16f;

        // 탭 이름(스펙 §2-1·§2-2) — Editor/SettingTabOrderBaker가 나브 라벨(Nav_…/Label)에 굽는다. 씬 TMP 본문이 되므로 번역 키다(영어는 스펙 §5-3).
        // 나브 오브젝트 이름(Nav_…)·페이지 이름·TabsEnum 이름은 내부 이름이라 그대로 둔다.
        /// <summary>캐릭터 탭(Menu).</summary>
        public const string TabCharacter = "캐릭터";   // loc-key
        /// <summary>그래픽 탭(Graphic).</summary>
        public const string TabGraphic = "그래픽";   // loc-key
        /// <summary>자비스 탭(Jarvis).</summary>
        public const string TabJarvis = "자비스";   // loc-key
        /// <summary>소리·마이크 탭(Voice — 옛 음성 + 사운드).</summary>
        public const string TabSoundMic = "소리·마이크";   // loc-key
        /// <summary>서버 연결 탭(Monitoring — 옛 서버. 서버 '설정'은 관리 패널, 이 탭에는 연결만 있다).</summary>
        public const string TabServer = "서버 연결";   // loc-key
        /// <summary>일반 탭(Etc — 옛 기타 + 맨 아래 '설정 초기화').</summary>
        public const string TabGeneral = "일반";   // loc-key
        /// <summary>잠금 탭(Lock — 옛 잠금 + 비밀번호).</summary>
        public const string TabLock = "잠금";   // loc-key
        /// <summary>업데이트 탭(Update).</summary>
        public const string TabUpdate = "업데이트";   // loc-key
        /// <summary>도움말 탭(Guide — 옛 가이드).</summary>
        public const string TabHelp = "도움말";   // loc-key
        /// <summary>정보 탭(About — 옛 About me).</summary>
        public const string TabAbout = "정보";   // loc-key
        /// <summary>개발자 도구 탭(Debug — 옛 디버그, 고급 전용).</summary>
        public const string TabDeveloper = "개발자 도구";   // loc-key

        // 씬 글자 바꾸기의 새 글자(스펙 §2-5·§9-1·§6) — 씬 TMP 본문이 되므로 번역 키다.
        /// <summary>'즉시 적용' 배지의 새 이름(관리 패널과 같은 '바로 저장').</summary>
        public const string SaveInstantlyBadge = "바로 저장";   // loc-key
        /// <summary>로그 창의 새 이름(용어 사전 — 대화 기록).</summary>
        public const string ChatHistoryTitle = "대화 기록";   // loc-key
        /// <summary>캐릭터 매핑 창의 새 이름(용어 사전 — 표정·모션 설정).</summary>
        public const string MappingWindowTitle = "표정·모션 설정";   // loc-key
        /// <summary>옛 배지 글(비교용 원문).</summary>
        const string OldBadge = "즉시 적용";   // loc-ignore — 옛 글자는 비교용 원문

        /// <summary>
        /// 탭을 합치며 옮기는 카드(스펙 §2-5) — (출발 페이지, 카드 이름, 도착 페이지, 새 이름). 베이커가 카드를 통째로 옮기고 이름을 바꾼다(이미 옮겼으면
        /// 건너뜀). 마이크 카드는 원래 음성 탭에서 SoundTabBaker가 옮겨 간 것을 되옮긴다(DropdownManager.dropdowns[9] 참조는 그대로). 카드 순서는 아래 Pages.
        /// </summary>
        public static readonly IReadOnlyList<(string FromPage, string Card, string ToPage, string NewId)> CardMoves = new[]
        {
            ("Sound", "OutputCard", "Voice", "OutputCard"),
            ("Sound", "MicCard", "Voice", "MicCard"),
            ("Password", "Card", "Lock", PasswordCardId),
            ("Reset", "Card", ResetPage, ResetCardId),
            ("Reset", "ConfirmCard", ResetPage, ResetConfirmCardId),
        };

        /// <summary>카드를 옮긴 뒤 비어서 지우는 옛 페이지(ContentArea 아래 이름). 나브 버튼은 Editor/SettingTabOrderBaker.RetiredNavs가 지운다.</summary>
        public static readonly IReadOnlyList<string> RetiredPages = new[] { "Sound", "Password", "Reset" };

        /// <summary>
        /// 씬 글자 바꾸기(스펙 §2-5 — RowLabels를 넓힌 것): (GUI/TotalCanvas 기준 경로, 옛 글자, 새 글자). 베이커는 지금 글이 옛 글자나 새 글자일 때만
        /// 바꾼다(그 밖이면 씬 드리프트로 멈춘다). 이 단계(C2)는 '즉시 적용' 배지 5개 — 카드 머리·행 라벨·빈칸 안내 글은 탭별 단계(C4)가 더한다.
        /// </summary>
        public static readonly IReadOnlyList<(string Path, string From, string To)> SceneTexts = new[]
        {
            (BadgePath("Menu", "CharacterCard"), OldBadge, SaveInstantlyBadge),
            (BadgePath("Menu", "SizeCard"), OldBadge, SaveInstantlyBadge),
            (BadgePath("Menu", "EmotionImageCard"), OldBadge, SaveInstantlyBadge),
            (BadgePath("Lock", "Card"), OldBadge, SaveInstantlyBadge),
            (BadgePath("Lock", PasswordCardId), OldBadge, SaveInstantlyBadge),
        };

        /// <summary>창 제목 바꾸기: (GUI/TotalCanvas 아래 창 이름, 옛 제목, 새 제목) — 제목 글자(ChromeTitleBar/Title)와 크롬의 Title 값을 함께 바꾼다.</summary>
        public static readonly IReadOnlyList<(string Window, string From, string To)> WindowTitles = new[]
        {
            ("LogPanel", "로그", ChatHistoryTitle),                              // loc-ignore — 옛 제목은 비교용 원문
            ("CharacterMappingPanel", "캐릭터 매핑", MappingWindowTitle),        // loc-ignore — 옛 제목은 비교용 원문
        };

        /// <summary>카드 머리의 '즉시 적용' 배지 글자 경로(GUI/TotalCanvas 기준).</summary>
        static string BadgePath(string page, string card)
            => "SettingPanel/ContentArea/" + page + "/Viewport/Content/" + card + "/CardHeader/ImmediateBadge/Label";

        /// <summary>옮기면서 라벨을 바꾸는 행(행 이름 → (옛 라벨 원문, 새 라벨 원문)). 옛 문구는 템플릿 행에도 남아 있어 번역표에서 지우지 않는다.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `PageIds` — 굽는 페이지 6개:

바꾸기 전:
```csharp
        /// <summary>씬이 굽는 페이지(ContentArea 아래 이름) 순서 — 캐릭터·그래픽·서버·기타.</summary>
        public static readonly IReadOnlyList<string> PageIds = new[] { "Menu", "Graphic", "Monitoring", "Etc" };
```
바꾼 뒤:
```csharp
        /// <summary>씬이 굽는 페이지(ContentArea 아래 이름) 순서 — 캐릭터·그래픽·소리·마이크·서버 연결·일반·잠금.</summary>
        public static readonly IReadOnlyList<string> PageIds = new[] { "Menu", "Graphic", "Voice", "Monitoring", "Etc", "Lock" };
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — 캐릭터 탭 행 순서(그림 품질·대기 모션 간격을 맨 아래로):

바꾸기 전:
```csharp
            // 캐릭터: 캐릭터 파일(필수) → 크기(자주) → 말풍선·입력(자주) → 반응(가끔) → 감정 이미지(꾸미기, 드묾)
            ["Menu"] = new[]
            {
                new Card("CharacterCard"),
                new Card("SizeCard"),
                new Card("BubbleInputCard", BubbleInputHeader, new[] { "BubbleText", "IconFade", "FontSize" }),
                new Card("ReactionCard"),
```
바꾼 뒤:
```csharp
            // 캐릭터: 캐릭터 파일(필수) → 크기(자주) → 말풍선·입력(자주) → 반응(가끔) → 감정 이미지(꾸미기, 드묾).
            // 기본 카드 안의 고급 줄은 맨 아래(그림 품질·대기 모션 간격 — 스펙 §2-5 행 순서, 런타임이 그 앞에 "고급" 소제목을 끼운다)
            ["Menu"] = new[]
            {
                new Card("CharacterCard", null, new[]
                {
                    "CharacterSelect", "CharacterButtons", "CharacterButtons2", "LightIntensity", "CameraPitch", "CameraYaw",
                    "CharacterConfirm", "CharacterStatus", "TextureQuality",
                }),
                new Card("SizeCard"),
                new Card("BubbleInputCard", BubbleInputHeader, new[] { "BubbleText", "IconFade", "FontSize" }),
                new Card("ReactionCard", null, new[]
                {
                    "IsMouseChaser", "IsIdleMotion", "IsTouchMotion", "IsThinkBalloon",
                    "IdleMotionRandom", "IdleMotionRandomMax", "IdleMotionRandomMin", "IdleMotionFixed",
                }),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — 소리·마이크·서버 연결·일반·잠금 페이지:

바꾸기 전:
```csharp
            // 서버: 연결 설정(다른 PC 서버면 필수) → 상태 → 그래픽카드(정보) → 재부팅(되돌리기 어려운 버튼, 맨 아래)
            ["Monitoring"] = new[]
            {
                new Card("ConnectionCard"),
                new Card("StatusCard", null, new[] { "Status" }),
                new Card("GpuCard"),
                new Card("RebootCard", RebootHeader, new[] { "ForceReset" }),
            },
            // 기타: 언어·창 배율(첫 실행에 만짐) → 시작할 때 → 리얼톡 묶음 → 알림 묶음 → 방해 금지 → 감정 분석 → 단축키(한 번 맞추면 끝)
            ["Etc"] = new[]
            {
                new Card("LanguageCard"),
                new Card("WindowScaleCard"),
                new Card("StartupCard", StartupHeader, new[] { "IsLaunchOnStartup", "IsRestoreLastState", "IsDailyGreeting" }),
                new Card("RealTalkCard", RealTalkHeader,
                    new[] { "RealtimePixel", "minSendInterval", "CaptureMonitor", "SpeakLevel", "IsRealTalkLookup", "IsCaptureVisible" }),
                // 이름은 NotificationFilterCard 그대로 — QuietCardsBinder가 이 이름으로 카드를 찾아 입력칸을 묶는다.
                new Card("NotificationFilterCard", NotificationHeader,
                    new[] { "AlertNotification", "NotiAllowRow", "NotiBlockRow", "NotiIntervalRow", "NotiCollectToggle", "NotiHint" }),
                new Card("DoNotDisturbCard"),
                new Card("EmotionAnalysisCard"),
                new Card("HotkeyCard"),
```
바꾼 뒤:
```csharp
            // 소리·마이크(스펙 §2-2): 스피커 → 마이크 → 이름 부르면 대답 → 내 목소리만 듣기 → 말 시작·끝 감지 파일. 스피커·마이크 카드는 옛 사운드 탭에서,
            // 이름이 같던 두 "Card"는 서명 행으로 이름을 붙인다(SettingsLayoutBaker.CardSignatures — CallCard·VadCard). 행은 코드·런타임이 더해 순서를 두지 않는다.
            ["Voice"] = new[]
            {
                new Card("OutputCard"),
                new Card("MicCard"),
                new Card("CallCard"),
                new Card("SpeakerCard"),
                new Card("VadCard"),
            },
            // 서버 연결: 연결 설정(다른 PC 서버면 필수) → 상태 → 그래픽카드(정보) → 재부팅(되돌리기 어려운 버튼, 맨 아래).
            // 연결 카드의 포트(고급)는 [서버 설정 적용] 바로 위 — 저장 방식 단계(C5)에서 그 버튼이 숨김이 되면 고급 줄이 맨 아래가 된다.
            ["Monitoring"] = new[]
            {
                new Card("ConnectionCard", null, new[] { "IP", "AccessToken", "AccessTokenHint", "ServerPort", "ServerApply" }),
                new Card("StatusCard", null, new[] { "Status" }),
                new Card("GpuCard"),
                new Card("RebootCard", RebootHeader, new[] { "ForceReset" }),
            },
            // 일반: 언어·창 배율(첫 실행에 만짐) → 시작할 때 → 리얼톡 묶음 → 알림 묶음 → 방해 금지 → 감정 분석 → 단축키(한 번 맞추면 끝) →
            // 맨 아래 따로 떨어진 빨간 '설정 초기화' 카드(옛 초기화 탭)와 그 확인 카드. 리얼톡 세부(고급)는 리얼톡 카드 맨 아래.
            ["Etc"] = new[]
            {
                new Card("LanguageCard"),
                new Card("WindowScaleCard"),
                new Card("StartupCard", StartupHeader, new[] { "IsLaunchOnStartup", "IsRestoreLastState", "IsDailyGreeting" }),
                new Card("RealTalkCard", RealTalkHeader,
                    new[] { "SpeakLevel", "RealtimePixel", "minSendInterval", "CaptureMonitor", "IsRealTalkLookup", "IsCaptureVisible" }),
                // 이름은 NotificationFilterCard 그대로 — QuietCardsBinder가 이 이름으로 카드를 찾아 입력칸을 묶는다.
                new Card("NotificationFilterCard", NotificationHeader,
                    new[] { "AlertNotification", "NotiAllowRow", "NotiBlockRow", "NotiIntervalRow", "NotiCollectToggle", "NotiHint" }),
                new Card("DoNotDisturbCard"),
                new Card("EmotionAnalysisCard"),
                new Card("HotkeyCard"),
                new Card(ResetCardId),
                new Card(ResetConfirmCardId),
            },
            // 잠금(스펙 §2-2): 잠금 카드 → 그 확인 카드 → 비밀번호 바꾸기 카드(옛 비밀번호 탭)
            ["Lock"] = new[]
            {
                new Card("Card"),
                new Card("ConfirmCard"),
                new Card(PasswordCardId),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs` — 머리 주석(대상 이름은 11탭 뒤 씬 기준):

바꾸기 전:
```csharp
// 대상 이름은 지금 씬(14탭) 기준이다 — 탭을 합치는 단계(C2)가 페이지·카드를 옮길 때 이 표도 함께 고친다. 알림 이름(Notice*)은 숨긴 값 알림
// (같은 스펙 §4-6)이 쓰는 쉬운 말이라 번역 키다(// loc-key).
```
바꾼 뒤:
```csharp
// 대상 이름은 2026-10 탭 재구성(C2 — 11탭) 뒤의 씬 기준이다 — 카드를 옮기면(Settings/SettingsLayoutSpec.CardMoves) 이 표도 함께 고친다. 알림 이름
// (Notice*)은 숨긴 값 알림(같은 스펙 §4-6, Settings/HiddenValues)이 쓰는 쉬운 말이라 번역 키다(// loc-key).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs` — 페이지 통째 단계 주석:

바꾸기 전:
```csharp
        // 페이지 통째 단계 — 줄 단위로 나누지 않는 탭(개발자 도구 = 고급 전용, 도움말·정보 = 설정 줄 없음). 탭 버튼 숨기기는 다음 단계(C2).
```
바꾼 뒤:
```csharp
        // 페이지 통째 단계 — 줄 단위로 나누지 않는 탭(개발자 도구 = 고급 전용, 도움말·정보 = 설정 줄 없음). 고급 전용 탭은 '고급 설정 보기'가 꺼져 있으면
        // 탭 버튼과 그 앞 구분선을 런타임이 숨긴다(GUI/SettingsUi/SettingsViewFilter).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs` — 소리·마이크 줄(스피커·마이크 카드가 Voice로, 이름 붙은 CallCard·VadCard):

바꾸기 전:
```csharp
            // ── 음성(Voice) — 첫 두 카드는 이름이 같은 "Card"라 행으로 가리킨다 ──
            Row("Voice", "Card/VadDownLoad", SettingLevel.Basic),                               // 말 시작·끝 감지 파일(없을 때만 — 상황)
            Row("Voice", "Card/CallNow", SettingLevel.Basic, "voice.callNow"),
            Row("Voice", "Card/CallNameHint", SettingLevel.Basic),                              // 런타임 안내 줄(CallNameHintLine)
            Row("Voice", "SpeakerCard", SettingLevel.Basic, "voice.speakerThreshold"),          // 줄은 코드가 만든다(VoiceTabController)
            CodeRow(Ids.VoiceVerdict, "Voice", SettingLevel.Advanced),                          // 최근 판정(숫자)

            // ── 사운드(Sound) ──
            Row("Sound", "OutputCard", SettingLevel.Basic, "sound.outputDeviceId", "sound.volume"),   // 줄은 코드가 만든다(SoundTabController)
            Row("Sound", "MicCard/Mic", SettingLevel.Basic, "voice.micDevice"),
```
바꾼 뒤:
```csharp
            // ── 소리·마이크(Voice — 음성 + 사운드, 스펙 §2-2): 스피커 → 마이크 → 이름 부르면 대답 → 내 목소리만 듣기 → 말 시작·끝 감지 파일 ──
            Row("Voice", "OutputCard", SettingLevel.Basic, "sound.outputDeviceId", "sound.volume"),   // 줄은 코드가 만든다(SoundTabController)
            Row("Voice", "MicCard/Mic", SettingLevel.Basic, "voice.micDevice"),
            Row("Voice", "CallCard/CallNow", SettingLevel.Basic, "voice.callNow"),
            Row("Voice", "CallCard/CallNameHint", SettingLevel.Basic),                          // 런타임 안내 줄(CallNameHintLine)
            Row("Voice", "SpeakerCard", SettingLevel.Basic, "voice.speakerThreshold"),          // 줄은 코드가 만든다(VoiceTabController)
            CodeRow(Ids.VoiceVerdict, "Voice", SettingLevel.Advanced),                          // 최근 판정(숫자)
            Row("Voice", "VadCard/VadDownLoad", SettingLevel.Basic),                            // 말 시작·끝 감지 파일(없을 때만 — 상황)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs` — 잠금·업데이트·일반(설정 초기화) 줄:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
            Row("Etc", "HotkeyCard", SettingLevel.Basic, "hotkeys.screenCapture", "hotkeys.regionCapture", "hotkeys.micToggle",   // 단축키(결정 3 — 기본),
                "hotkeys.stopSpeaking", "hotkeys.openInput"),                                                                     // 줄은 코드(HotkeyRowsController)
            Row("Etc", SettingsLayoutSpec.ResetCardId + "/ResetRow", SettingLevel.Basic),                // 맨 아래 빨간 '설정 초기화'(옛 초기화 탭)
            Row("Etc", SettingsLayoutSpec.ResetConfirmCardId, SettingLevel.Basic),

            // ── 잠금(Lock — 잠금 + 비밀번호, 스펙 §2-2)·업데이트 ──
            Row("Lock", "Card/LockOnRow", SettingLevel.Basic),
            Row("Lock", "Card/BootingLockSwitch", SettingLevel.Basic, "locking.bootingLocked"),
            Row("Lock", "ConfirmCard", SettingLevel.Basic),
            Row("Lock", SettingsLayoutSpec.PasswordCardId + "/NowPasswordPanel", SettingLevel.Basic),     // 옛 비밀번호 탭의 카드
            Row("Lock", SettingsLayoutSpec.PasswordCardId + "/NewPasswordPanel", SettingLevel.Basic),
            Row("Lock", SettingsLayoutSpec.PasswordCardId + "/RePasswordPanel", SettingLevel.Basic),
            Row("Lock", SettingsLayoutSpec.PasswordCardId + "/PasswordAnnounce", SettingLevel.Basic),
            Row("Lock", SettingsLayoutSpec.PasswordCardId + "/PasswordApplyRow", SettingLevel.Basic),
            Row("Update", "Card/CurrentVersionRow", SettingLevel.Basic),
            Row("Update", "Card/LatestVersionRow", SettingLevel.Basic),
            Row("Update", "Card/CheckRow", SettingLevel.Basic),
            Row("Update", "Card/ReleaseNotesRow", SettingLevel.Basic),
            Row("Update", "Card/IsUpdateCheckOnStartup", SettingLevel.Basic, "update.checkOnStartup"),
            Row("Update", "Card/UpdateNowRow", SettingLevel.Basic),

            // ── 설정 창에 줄이 없는 칸(스펙 §4-2) — 상태 기록·창 밖 토글·서버가 주는 값 ──
```

- [ ] **Step 4: `TabsEnum` 11탭**

값이 곧 메뉴 자리다(`UiRuntimeBootstrap.WireNavRail`이 버튼을 가진 자식만 모은다 — 구분선은 세지 않는다). 탭 순서 베이커의 SelfCheck가 `Order`와 같은지 본다.

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UISettingEnums.cs` — `TabsEnum` — 11탭으로 다시 매긴다:

바꾸기 전:
```csharp
        /// 순서를 바꿀 때는 이 enum이 아니라 SettingTabOrderBaker.Order를 고치고 베이크한다.
        /// </remarks>
        public enum TabsEnum
        {
            // ── 캐릭터·화면 ──
            [Tooltip("Live2D 설정 탭")]
            Live2D = 0,
            [Tooltip("그래픽 설정 탭")]
            Graphic = 1,

            // ── 대화·기능 ──
            [Tooltip("자비스 탭 — 대화 + Windows 작업 제어 모드·안전 등급·도구 허용·한도·실행 기록")]
            Jarvis = 2,
            [Tooltip("음성 설정 탭")]
            Voice = 3,
            [Tooltip("사운드 탭 — 출력 장치·볼륨·소리 테스트·마이크 (스펙 2026-09-14 sound-settings)")]
            Sound = 4,
            [Tooltip("서버 설정 탭")]
            Server = 5,
            [Tooltip("기타 설정 탭")]
            Etc = 6,

            // ── 보안 ──
            // 6차: 트레이 전용이던 기능을 항목별 탭으로 편입. 팝업 내용을 탭으로 옮겼으므로
            // 트레이는 '설정창 열고 해당 탭 선택'으로 동작한다.
            [Tooltip("잠금 탭 — 잠금 활성화/부팅 잠금")]
            Lock = 7,
            [Tooltip("비밀번호 탭 — 비밀번호 변경")]
            Password = 8,

            // ── 관리 ──
            [Tooltip("업데이트 탭 — 현재/최신 버전, 시작 시 확인 토글, 지금 업데이트")]
            Update = 9,
            [Tooltip("초기화 탭 — 설정 초기화")]
            Reset = 10,
            [Tooltip("디버그 탭 — 성능/캐릭터/윈도우·입력/로그 뷰어 (구 디버그 모드·Reporter 대체)")]
            Debug = 11,

            // ── 도움말 ──
            [Tooltip("가이드 탭 — 사용 설명 본문")]
            Guide = 12,
            [Tooltip("About me 탭 — 프로젝트/라이선스 정보")]
            About = 13,
```
바꾼 뒤:
```csharp
        /// 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2)으로 14탭 → 11탭 — Sound(→ Voice)·Password(→ Lock)·Reset(→ Etc 맨 아래 카드)이
        /// 빠지고 값을 다시 매겼다. 옛 이름은 Settings/SettingsTabNames 별칭으로 열린다(자비스 open_tab·-settingstab). 값을 파일에 저장하는 곳은 없다.
        /// 이름(Live2D·Voice·Server·Etc·Guide·About·Debug)은 내부 이름이라 화면 이름(캐릭터·소리·마이크·서버 연결·일반·도움말·정보·개발자 도구)과 다르다.
        /// 순서를 바꿀 때는 이 enum이 아니라 SettingTabOrderBaker.Order를 고치고 베이크한다.
        /// </remarks>
        public enum TabsEnum
        {
            // ── 캐릭터 ──
            [Tooltip("캐릭터 탭")]
            Live2D = 0,
            [Tooltip("그래픽 탭")]
            Graphic = 1,

            // ── 기능 ──
            [Tooltip("자비스 탭 — 대화 + Windows 작업 제어 모드·안전 등급·도구 허용·한도·실행 기록")]
            Jarvis = 2,
            [Tooltip("소리·마이크 탭 — 스피커·마이크·이름 부르면 대답·내 목소리만 듣기·말 시작·끝 감지 파일(옛 음성 + 사운드)")]
            Voice = 3,
            [Tooltip("서버 연결 탭")]
            Server = 4,
            [Tooltip("일반 탭 — 맨 아래 '설정 초기화' 카드(옛 기타 + 초기화)")]
            Etc = 5,

            // ── 관리 ──
            // 6차: 트레이 전용이던 기능을 항목별 탭으로 편입. 팝업 내용을 탭으로 옮겼으므로
            // 트레이는 '설정창 열고 해당 탭 선택'으로 동작한다.
            [Tooltip("잠금 탭 — 화면 잠그기·켤 때 잠그기·비밀번호 바꾸기(옛 잠금 + 비밀번호)")]
            Lock = 6,
            [Tooltip("업데이트 탭 — 현재/최신 버전, 시작 시 확인 토글, 지금 업데이트")]
            Update = 7,

            // ── 도움말 ──
            [Tooltip("도움말 탭 — 사용 설명 본문(옛 가이드)")]
            Guide = 8,
            [Tooltip("정보 탭 — 프로젝트/라이선스 정보(옛 About me)")]
            About = 9,

            // ── 고급(맨 아래 묶음 — '고급 설정 보기'가 꺼져 있으면 탭 버튼과 그 앞 구분선을 숨긴다) ──
            [Tooltip("개발자 도구 탭 — 성능/캐릭터/윈도우·입력/로그 뷰어(옛 디버그)")]
            Debug = 10,
```

- [ ] **Step 5: 베이커 둘**

`SettingsLayoutBaker`가 먼저 돈다: 카드를 옮기고(이미 옮겼으면 건너뜀 — 멱등) 빈 옛 페이지를 지운 뒤 지금처럼 카드·행을 표 순서로 쌓고, 씬 글자·창 제목을 바꾸고(지금 글이 옛 글자도 새 글자도 아니면 멈춘다 — 엉뚱한 글을 덮지 않게), '설정 초기화' 카드를 빨갛게 칠하고 그 앞에 간격 줄을 둔다. 그다음 `SettingTabOrderBaker`가 없앤 탭의 나브 버튼을 지우고 11탭을 `Order`대로 정렬하며 라벨을 굽고(라벨 칸보다 긴 이름은 줄어들게 자동 크기 12~15 — 한국어 이름은 모두 15 그대로, 영어 'Server connection'이 레일 밖으로 넘치던 것을 2026-10-16 계획 검증 캡처에서 찾았다), 세로 예산(메뉴 + 스위치 줄)을 최소 창에서 확인한다. 둘 다 SelfCheck를 통과해야 저장한다(실패하면 예외 — 씬은 저장되지 않는다).

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — 머리 주석:

바꾸기 전:
```csharp
// 설정 창 카드를 SettingsLayoutSpec(스펙 2026-10-07 settings-tab-reorder §2) 순서로 다시 쌓는 베이커 — 카드 이름 부여, 행 이동(그래픽 탭의
// 입력창 표시 → 캐릭터 탭 말풍선·입력 카드 등), 없앤 행 삭제(위젯 배열 자리는 결번 null), 드롭다운 옵션 문구, 재부팅 카드 분리, 빈 카드 삭제,
// 머리글 교체, 형제 순서 정렬, SelfCheck, 저장.
// Content·카드가 VerticalLayoutGroup이라 순서는 형제 순서가 전부다(좌표 계산 없음). 멱등 — 이미 적용된 씬에 다시 돌려도 결과가 같다.
// ⚠️ 이 베이커 뒤에 옛 행 베이커(RestoreLastStateRowBaker·DailyGreetingRowBaker·SpeakLevelRowBaker·RealTalkLookupRowBaker·CaptureViewBaker 등)를
//    다시 돌리면 합쳐서 없앤 카드가 되살아난다 — 돌렸다면 이 베이커를 한 번 더 돌린다.
// 실행: 메뉴 Tools/OpenMascotAI/Bake Settings Layout 또는 배치 -executeMethod OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake
// EN: Re-stacks the settings cards to SettingsLayoutSpec (rename, move rows across cards/tabs, split the reboot card, drop emptied
//     cards, retitle headers, order siblings), self-checks and saves MainScene. Idempotent.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.GUI;
using OpenMascotAI.GUI.Widgets;
```
바꾼 뒤:
```csharp
// 설정 창 카드를 SettingsLayoutSpec(스펙 2026-10-07 settings-tab-reorder §2, 2026-10 탭 재구성 — 스펙 2026-10-16 character-app-ui §2-5) 순서로 다시
// 쌓는 베이커 — 탭 합치기(카드를 새 페이지로 옮기고 빈 옛 페이지 Sound·Password·Reset 삭제), 카드 이름 부여, 행 이동(그래픽 탭의 입력창 표시 →
// 캐릭터 탭 말풍선·입력 카드 등), 없앤 행 삭제(위젯 배열 자리는 결번 null), 드롭다운 옵션 문구, 재부팅 카드 분리, 씬 글자 바꾸기(배지·창 제목),
// '설정 초기화' 빨간 카드(머리·버튼 위험색, 위 간격), 빈 카드 삭제, 머리글 교체, 행·카드 순서 정렬(기본 카드의 고급 줄은 맨 아래), SelfCheck, 저장.
// Content·카드가 VerticalLayoutGroup이라 순서는 형제 순서가 전부다(좌표 계산 없음). 멱등 — 이미 적용된 씬에 다시 돌려도 결과가 같다.
// 실행 순서: 이 베이커 → Editor/SettingTabOrderBaker(없앤 탭의 나브 버튼·11탭 순서·탭 이름). 둘 다 SelfCheck를 통과해야 저장한다.
// ⚠️ 이 베이커 뒤에 옛 행·탭 베이커(RestoreLastStateRowBaker·SpeakLevelRowBaker·RealTalkLookupRowBaker·SoundTabBaker·ResetTabBaker·
//    SettingsSaveUiBaker·CharacterUiBaker 등 — 머리 주석에 '재실행 금지')를 다시 돌리면 합친 카드·없앤 탭·옛 글자가 되살아난다 — 돌렸다면 이 베이커와
//    SettingTabOrderBaker를 한 번 더 돌린다. 외관만 맞추는 베이커(ControlSkinBaker 등)를 돌렸을 때도 빨간 카드 글자색을 되돌리므로 같다.
// 실행: 메뉴 Tools/OpenMascotAI/Bake Settings Layout 또는 배치 -executeMethod OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake
// EN: Re-stacks the settings cards to SettingsLayoutSpec (merge tabs by moving cards and deleting the emptied pages, rename, move rows
//     across cards/tabs, split the reboot card, replace scene texts, style the red reset card, drop emptied cards, retitle headers,
//     order siblings), self-checks and saves MainScene. Idempotent. Run SettingTabOrderBaker right after it.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.GUI;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.GUI.Window;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — [초기화] 버튼 경로와 소리·마이크 카드 서명(`CardSignatures`):

바꾸기 전:
```csharp
        const string HeaderName = "CardHeader";

        // 이름이 "Card"로 겹치던 카드의 아이디 ← 그 카드만 가진 자식 행(서명). 이미 이름이 붙어 있으면 그대로 쓴다.
        static readonly (string page, string id, string signatureRow)[] CardSignatures =
        {
            ("Menu", "SizeCard", "L2dSize"), ("Menu", "BubbleInputCard", "BubbleText"), ("Menu", "ReactionCard", "IsMouseChaser"),
            ("Graphic", "PresetCard", "Preset"), ("Graphic", "FrameRateCard", "Vsync"), ("Graphic", "AntiAliasingCard", "Anti"),
            ("Graphic", "GraphicsEtcCard", "AnisotropicFiltering"),
            ("Monitoring", "StatusCard", "Status"), ("Monitoring", "ConnectionCard", "ServerApply"),
```
바꾼 뒤:
```csharp
        const string HeaderName = "CardHeader";
        /// <summary>'설정 초기화' 카드의 [초기화] 버튼 경로(카드 기준 — 옛 ResetTabBaker가 구운 구조).</summary>
        const string ResetButtonPath = "ResetRow/ResetButton";

        // 이름이 "Card"로 겹치던 카드의 아이디 ← 그 카드만 가진 자식 행(서명). 이미 이름이 붙어 있으면 그대로 쓴다.
        // 소리·마이크(Voice)의 두 "Card"는 2026-10 탭 재구성에서 이름을 붙였다(이름 부르면 대답 CallCard·말 시작·끝 감지 파일 VadCard).
        static readonly (string page, string id, string signatureRow)[] CardSignatures =
        {
            ("Menu", "SizeCard", "L2dSize"), ("Menu", "BubbleInputCard", "BubbleText"), ("Menu", "ReactionCard", "IsMouseChaser"),
            ("Graphic", "PresetCard", "Preset"), ("Graphic", "FrameRateCard", "Vsync"), ("Graphic", "AntiAliasingCard", "Anti"),
            ("Graphic", "GraphicsEtcCard", "AnisotropicFiltering"),
            ("Voice", "CallCard", "CallNow"), ("Voice", "VadCard", "VadDownLoad"),
            ("Monitoring", "StatusCard", "Status"), ("Monitoring", "ConnectionCard", "ServerApply"),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — `Bake` 처음 — 위젯 스냅숏을 옮기기 전에, 카드 옮기기·옛 페이지 지우기:

바꾸기 전:
```csharp
            var pages = SettingsLayoutSpec.PageIds.ToDictionary(p => p, p => ContentOf(area, p));
            var widgets = WidgetSnapshot.Take();
```
바꾼 뒤:
```csharp
            var canvas = FindTotalCanvas(area);
            var widgets = WidgetSnapshot.Take();   // 카드를 옮기기 전 — 옮기다 위젯 참조를 잃었는지 SelfCheck가 본다

            // 0-1) 탭 합치기(2026-10 탭 재구성, 스펙 SettingsLayoutSpec.CardMoves·RetiredPages) — 카드를 새 페이지로 옮기고(이미 옮겼으면 건너뜀) 빈 옛 페이지를
            //      지운다. 옛 페이지의 나브 버튼은 SettingTabOrderBaker가 지운다(이 베이커 다음에 돌린다).
            MoveCards(area);
            RemoveRetiredPages(area);

            var pages = SettingsLayoutSpec.PageIds.ToDictionary(p => p, p => ContentOf(area, p));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — `Bake` — 씬 글자·창 제목·빨간 '설정 초기화' 카드·간격 줄(3-2~3-4):

바꾸기 전:
```csharp
            }

            // 4) 비워진 카드 삭제 — 머리글만 남은 카드(옮긴 행의 출발지). 머리글 문구가 없어질 목록에 있어야 한다(엉뚱한 카드 삭제 방지).
            foreach (var content in pages.Values)
```
바꾼 뒤:
```csharp
            }

            // 3-2) 씬 글자 바꾸기(스펙 SceneTexts — 이 단계는 '즉시 적용' 배지 → '바로 저장'). 옛 글자도 새 글자도 아니면 멈춘다(엉뚱한 글을 덮지 않게).
            foreach (var (path, oldText, newText) in SettingsLayoutSpec.SceneTexts)
            {
                var tmp = TextAt(canvas, path, oldText, newText);
                if (tmp.text.Trim() != newText) { tmp.text = newText; MarkDirty(tmp); }
            }

            // 3-3) 창 제목(스펙 WindowTitles — 로그 → 대화 기록, 캐릭터 매핑 → 표정·모션 설정): 제목 글자와 크롬의 Title 값
            foreach (var (window, oldTitle, newTitle) in SettingsLayoutSpec.WindowTitles)
            {
                var tmp = TextAt(canvas, window + "/ChromeTitleBar/Title", oldTitle, newTitle);
                if (tmp.text.Trim() != newTitle) { tmp.text = newTitle; MarkDirty(tmp); }
                var chrome = canvas.Find(window)?.GetComponent<WindowChrome>() ?? throw new Exception(window + ": WindowChrome 없음");
                if (chrome.Title != newTitle) { chrome.Title = newTitle; MarkDirty(chrome); }
            }

            // 3-4) '설정 초기화' 빨간 카드(스펙 §2-5) — 머리·[초기화] 글자를 위험색으로, 위 카드와 떨어지게 간격 줄(ResetGap)을 둔다(자리는 아래 7)이 정한다)
            StyleResetCard(pages[SettingsLayoutSpec.ResetPage]);

            // 4) 비워진 카드 삭제 — 머리글만 남은 카드(옮긴 행의 출발지). 머리글 문구가 없어질 목록에 있어야 한다(엉뚱한 카드 삭제 방지).
            foreach (var content in pages.Values)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — 카드가 아닌 자식 정리 — 간격 줄은 '설정 초기화' 바로 앞에:

바꾸기 전:
```csharp
                // 카드가 아닌 자식(비활성 *Title 잔재)은 카드 뒤로 — 레이아웃은 비활성을 무시하므로 보이는 변화는 없다
                int tail = spec.Count;
                foreach (var t in content.Cast<Transform>().Where(t => !IsCard(t)).ToArray())
                    t.SetSiblingIndex(tail++);
            }

            SelfCheck(pages, widgets, retired);
```
바꾼 뒤:
```csharp
                // 카드가 아닌 자식(비활성 *Title 잔재)은 카드 뒤로 — 레이아웃은 비활성을 무시하므로 보이는 변화는 없다. '설정 초기화' 앞 간격 줄은 따로(아래)
                int tail = spec.Count;
                foreach (var t in content.Cast<Transform>().Where(t => !IsCard(t) && t.name != SettingsLayoutSpec.ResetGapName).ToArray())
                    t.SetSiblingIndex(tail++);
                var gap = content.Find(SettingsLayoutSpec.ResetGapName);
                if (gap != null)
                {
                    // 간격 줄을 '설정 초기화' 카드 바로 앞에 — 앞에서 빼면 카드 자리가 하나 당겨진다
                    int at = CardById(content, SettingsLayoutSpec.ResetCardId).GetSiblingIndex();
                    gap.SetSiblingIndex(gap.GetSiblingIndex() < at ? at - 1 : at);
                }
            }

            SelfCheck(area, canvas, pages, widgets, retired);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — 새 도우미 `FindTotalCanvas`·`MoveCards`·`RemoveRetiredPages`·`TextAt`·`StyleResetCard`·`SetColor`:

바꾸기 전:
```csharp
            return hits[0];
        }
```
바꾼 뒤:
```csharp
            return hits[0];
        }

        /// <summary>ContentArea가 든 캔버스(GUI/TotalCanvas — ContentArea → SettingPanel → TotalCanvas). 씬 글자 바꾸기 경로의 기준.</summary>
        static Transform FindTotalCanvas(Transform area)
        {
            var canvas = area.parent != null ? area.parent.parent : null;
            if (canvas == null || canvas.name != "TotalCanvas") throw new Exception("TotalCanvas 식별 실패 — ContentArea/SettingPanel 구조가 다르다");
            return canvas;
        }

        /// <summary>
        /// 탭 합치기 — SettingsLayoutSpec.CardMoves대로 카드를 새 페이지로 옮기고 이름을 붙인다. 새 자리에 이미 그 이름의 카드가 있으면 건너뛴다(재실행).
        /// 옮기는 카드는 모두 씬 오브젝트(옛 페이지의 더한 오브젝트·평범한 오브젝트)라 프리팹 인스턴스 페이지(소리·마이크·일반)로 들어가면 '더한 오브젝트'가 된다.
        /// </summary>
        static void MoveCards(Transform area)
        {
            foreach (var (fromPage, cardName, toPage, newId) in SettingsLayoutSpec.CardMoves)
            {
                var to = ContentOf(area, toPage);
                if (CardById(to, newId) != null) continue;
                var from = area.Find(fromPage + "/Viewport/Content") ?? throw new Exception($"{fromPage}: 페이지 없음 — {cardName}을 옮길 수 없다");
                var card = CardById(from, cardName) ?? throw new Exception($"{fromPage}: 카드 없음 — {cardName}. 실제: {Describe(from)}");
                var root = PrefabUtility.GetOutermostPrefabInstanceRoot(card.gameObject);
                if (root != null && root != card.gameObject) throw new Exception($"{fromPage}/{cardName}이 프리팹 인스턴스({root.name}) 안에 있어 옮길 수 없다");
                card.SetParent(to, false);
                card.name = newId;
                MarkDirty(card);
                Debug.Log($"[SettingsLayoutBaker] 카드 옮김: {fromPage}/{cardName} → {toPage}/{newId}");
            }
        }

        /// <summary>카드를 다 옮긴 옛 페이지(SettingsLayoutSpec.RetiredPages)를 지운다 — 카드가 남아 있으면 예외(지우면 그 카드가 사라진다). 재실행이면 이미 없다.</summary>
        static void RemoveRetiredPages(Transform area)
        {
            foreach (var name in SettingsLayoutSpec.RetiredPages)
            {
                var page = area.Find(name);
                if (page == null) continue;
                var content = page.Find("Viewport/Content");
                var left = content != null ? Cards(content).Select(c => c.name).ToArray() : Array.Empty<string>();
                if (left.Length > 0) throw new Exception($"없앨 페이지 {name}에 카드가 남아 있다: {string.Join(",", left)}");
                if (PrefabUtility.IsPartOfPrefabInstance(page.gameObject)) throw new Exception($"없앨 페이지 {name}이 프리팹 인스턴스다 — 지우는 대신 확인 필요");
                Debug.Log($"[SettingsLayoutBaker] 없앤 페이지 삭제: {name}");
                Object.DestroyImmediate(page.gameObject);
            }
        }

        /// <summary>path(GUI/TotalCanvas 기준)의 TMP(그 오브젝트 또는 첫 자식) — 지금 글이 from(옛) 또는 to(새, 재실행)가 아니면 예외(씬 드리프트).</summary>
        static TMP_Text TextAt(Transform canvas, string path, string from, string to)
        {
            var t = canvas.Find(path) ?? throw new Exception("글자 바꿀 오브젝트 없음 — " + path);
            var tmp = t.GetComponent<TMP_Text>() ?? t.GetComponentInChildren<TMP_Text>(true) ?? throw new Exception("TMP 없음 — " + path);
            var now = tmp.text.Trim();
            if (now != from && now != to) throw new Exception($"{path}: 글이 «{now}» — 옛 «{from}»도 새 «{to}»도 아니다(씬 드리프트)");
            return tmp;
        }

        /// <summary>'설정 초기화' 카드 — 머리·[초기화] 글자를 위험색(UiTheme.Danger)으로, 카드 앞에 간격 줄(ResetGap, LayoutElement 높이 ResetGapHeight)을 둔다(멱등).</summary>
        static void StyleResetCard(RectTransform content)
        {
            var card = CardById(content, SettingsLayoutSpec.ResetCardId) ?? throw new Exception($"{SettingsLayoutSpec.ResetPage}: 설정 초기화 카드 없음");
            var danger = OpenMascotAI.Layout.UiTheme.Danger;
            SetColor(card.Find(HeaderName).GetComponent<TMP_Text>() ?? throw new Exception("설정 초기화 카드 CardHeader TMP 없음"), danger);
            var buttonLabel = card.Find(ResetButtonPath)?.GetComponentInChildren<TMP_Text>(true) ?? throw new Exception("설정 초기화 카드 [초기화] 글자 없음");
            SetColor(buttonLabel, danger);
            var gap = content.Find(SettingsLayoutSpec.ResetGapName);
            if (gap == null)
            {
                gap = new GameObject(SettingsLayoutSpec.ResetGapName, typeof(RectTransform)).transform;
                gap.SetParent(content, false);
                Debug.Log("[SettingsLayoutBaker] 설정 초기화 카드 앞 간격 줄을 만들었다");
            }
            var le = gap.GetComponent<LayoutElement>() ?? gap.gameObject.AddComponent<LayoutElement>();
            if (!Mathf.Approximately(le.minHeight, SettingsLayoutSpec.ResetGapHeight) || !Mathf.Approximately(le.preferredHeight, SettingsLayoutSpec.ResetGapHeight))
            {
                le.minHeight = SettingsLayoutSpec.ResetGapHeight;
                le.preferredHeight = SettingsLayoutSpec.ResetGapHeight;
                MarkDirty(le);
            }
        }

        /// <summary>글자색을 바꾼다(같으면 그대로 — 멱등).</summary>
        static void SetColor(TMP_Text t, Color c)
        {
            if (t.color == c) return;
            t.color = c;
            MarkDirty(t);
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — `SelfCheck` 머리(인자 `canvas`):

바꾸기 전:
```csharp
        /// <summary>저장 전 검증 — 카드 순서·행 순서·머리글·없어진 머리글·없앤 행·드롭다운 옵션·위젯 배열 null·옮긴 위젯의 소속 카드. 어긋나면 예외.
        /// retired = 이번 실행에 없앤 행 때문에 비운 위젯 자리 수(그만큼만 null이 늘어도 된다).</summary>
        static void SelfCheck(Dictionary<string, RectTransform> pages, WidgetSnapshot before, (int toggles, int dropdowns) retired)
```
바꾼 뒤:
```csharp
        /// <summary>저장 전 검증 — 카드 순서·행 순서·머리글·없어진 머리글·없앤 행·드롭다운 옵션·위젯 배열 null·옮긴 위젯의 소속 카드, 탭 합치기(옛 페이지 없음·
        /// 옮긴 카드)·씬 글자·창 제목·빨간 '설정 초기화' 카드. 어긋나면 예외. retired = 이번 실행에 없앤 행 때문에 비운 위젯 자리 수(그만큼만 null이 늘어도 된다).</summary>
        static void SelfCheck(Transform area, Transform canvas, Dictionary<string, RectTransform> pages, WidgetSnapshot before, (int toggles, int dropdowns) retired)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — `SelfCheck` 끝 — 탭 합치기·씬 글자·창 제목·빨간 카드 검사:

바꾸기 전:
```csharp
            Must(CardById(pages["Monitoring"], "StatusCard").GetComponentInChildren<Button>(true) == null, "상태 카드에 버튼이 남아 있다");
        }
```
바꾼 뒤:
```csharp
            Must(CardById(pages["Monitoring"], "StatusCard").GetComponentInChildren<Button>(true) == null, "상태 카드에 버튼이 남아 있다");

            // 탭 합치기(2026-10 탭 재구성) — 옛 페이지가 없고, 옮긴 카드가 새 자리에 있고, 마이크 드롭다운(dropdowns[9])이 소리·마이크 탭의 마이크 카드에 있다
            foreach (var name in SettingsLayoutSpec.RetiredPages)
                Must(area.Find(name) == null, $"없앤 페이지가 남아 있다 — {name}");
            foreach (var (_, _, toPage, newId) in SettingsLayoutSpec.CardMoves)
                Must(CardById(pages[toPage], newId) != null, $"{toPage}: 옮긴 카드 없음 — {newId}");
            var mic = CardOfWidget(dm.Dropdowns[(int)UISettingEnums.DropDownEnum.MicDevice]);
            Must(mic != null && mic.name == "MicCard" && mic.parent == pages["Voice"], "마이크 드롭다운이 소리·마이크 탭 MicCard에 없다");

            // 씬 글자·창 제목
            foreach (var (path, _, to) in SettingsLayoutSpec.SceneTexts)
                Must(TextAt(canvas, path, to, to).text.Trim() == to, $"{path} 글 ≠ «{to}»");
            foreach (var (window, _, to) in SettingsLayoutSpec.WindowTitles)
            {
                Must(TextAt(canvas, window + "/ChromeTitleBar/Title", to, to).text.Trim() == to, $"{window} 제목 ≠ «{to}»");
                Must(canvas.Find(window).GetComponent<WindowChrome>().Title == to, $"{window} WindowChrome.Title ≠ «{to}»");
            }

            // 빨간 '설정 초기화' 카드 — 머리·[초기화] 글자 위험색, 바로 앞 간격 줄
            var etc = pages[SettingsLayoutSpec.ResetPage];
            var resetCard = CardById(etc, SettingsLayoutSpec.ResetCardId);
            var danger = OpenMascotAI.Layout.UiTheme.Danger;
            Must(resetCard.Find(HeaderName).GetComponent<TMP_Text>().color == danger, "설정 초기화 카드 머리가 위험색이 아니다");
            Must(resetCard.Find(ResetButtonPath).GetComponentInChildren<TMP_Text>(true).color == danger, "설정 초기화 [초기화] 글자가 위험색이 아니다");
            var gap = etc.Find(SettingsLayoutSpec.ResetGapName);
            Must(gap != null && gap.GetSiblingIndex() == resetCard.GetSiblingIndex() - 1, "설정 초기화 카드 바로 앞에 간격 줄(ResetGap)이 없다");
            Must(Mathf.Approximately(gap.GetComponent<LayoutElement>().preferredHeight, SettingsLayoutSpec.ResetGapHeight), "간격 줄 높이가 스펙과 다르다");
            Debug.Log("[SettingsLayoutBaker] SelfCheck 통과 — 탭 합치기·씬 글자 " + SettingsLayoutSpec.SceneTexts.Count + "곳·창 제목 "
                      + SettingsLayoutSpec.WindowTitles.Count + "곳·설정 초기화 카드");
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingTabOrderBaker.cs` — 머리 주석:

바꾸기 전:
```csharp
// MainScene 설정창 탭 순서의 정본(Order 표). NavButtons·ContentArea 페이지를 그 순서로 정렬하고 그룹 경계 구분선·버튼 높이를 맞춘 뒤
// PanelManager.tabs / NavRailSelection.Markers / SettingController.tabButtons 를 같은 순서로 다시 쓴다.
// 메뉴 Tools/OpenMascotAI/Bake Setting Tab Order 또는 -executeMethod ...SettingTabOrderBaker.Bake. 멱등(구분선은 재사용).
// 개별 탭 베이커(SoundTabBaker·UpdateTabBaker·VoiceTabBaker 등)는 탭을 만든 뒤 Apply(panel)를 불러 배치를 맡긴다.
// EN: Single source of truth for the settings-window tab order. Sorts nav buttons and content pages,
//     inserts group dividers, normalizes button height and rewrites the three index-bound serialized arrays.
//     Idempotent; other tab bakers call Apply() after creating their tab.
```
바꾼 뒤:
```csharp
// MainScene 설정창 탭 순서의 정본(Order 표). NavButtons·ContentArea 페이지를 그 순서로 정렬하고 그룹 경계 구분선·버튼 높이·나브 라벨(탭 이름)을
// 맞춘 뒤 PanelManager.tabs / NavRailSelection.Markers / SettingController.tabButtons 를 같은 순서로 다시 쓴다.
// 메뉴 Tools/OpenMascotAI/Bake Setting Tab Order 또는 -executeMethod ...SettingTabOrderBaker.Bake. 멱등(구분선은 재사용).
// 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-5): 14탭 → 11탭 — 없앤 탭의 나브 버튼(RetiredNavs)을 지우고, 세로 예산에 메뉴 맨 아래
// '고급 설정 보기' 스위치 줄(Layout/NavRailMetrics — 런타임 AdvancedViewSwitch와 같은 상수)을 더한다. 실행 순서: SettingsLayoutBaker.Bake(카드 옮기기·
// 빈 페이지 지우기) → 이 베이커. 옛 개별 탭 베이커(SoundTabBaker·UpdateTabBaker·DebugTabBaker·JarvisTabBaker 등)는 옛 탭 번호를 상수로 들고 있어
// 재실행 금지(그 머리 주석).
// EN: Single source of truth for the settings-window tab order. Sorts nav buttons and content pages, inserts group dividers,
//     normalizes button height, bakes the nav labels and rewrites the three index-bound serialized arrays; removes the nav
//     buttons of the tabs merged in the 2026-10 restructure and budgets the "Show advanced" switch row. Idempotent.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingTabOrderBaker.cs` — using:

바꾸기 전:
```csharp
using Object = UnityEngine.Object;
using OpenMascotAI.GUI.SettingsUi;

using OpenMascotAI.GUI.Window;
```
바꾼 뒤:
```csharp
using Object = UnityEngine.Object;
using OpenMascotAI.GUI.SettingsUi;
using OpenMascotAI.Settings;
using TMPro;

using OpenMascotAI.GUI.Window;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingTabOrderBaker.cs` — 클래스 설명:

바꾸기 전:
```csharp
    /// 이제 순서·구분선·치수는 <see cref="Order"/> 하나가 소유하고, 개별 탭 베이커는
    /// 만들고 등록만 한 뒤 <see cref="Apply"/>를 불러 배치를 맡긴다.
    ///
    /// 바꾸는 것:
    ///  · NavButtons 자식과 ContentArea 페이지를 Order 순서로 정렬
    ///  · 그룹이 바뀌는 자리에 얇은 구분선 삽입(그룹 헤더 텍스트는 두지 않는다 — 세로 예산 부족)
    ///  · 버튼 높이·간격을 컴팩트 값으로 통일하고 NavButtons 높이를 실제 내용 높이로
```
바꾼 뒤:
```csharp
    /// 이제 순서·구분선·치수·탭 이름은 <see cref="Order"/> 하나가 소유하고, 개별 탭 베이커는
    /// 만들고 등록만 한 뒤 <see cref="Apply"/>를 불러 배치를 맡긴다(2026-10 탭 재구성 뒤로는 그 베이커들을 다시 돌리지 않는다).
    ///
    /// 바꾸는 것:
    ///  · 없앤 탭의 나브 버튼(RetiredNavs) 삭제 — 그 페이지는 SettingsLayoutBaker가 카드를 옮긴 뒤 지운다(먼저 돌린다)
    ///  · NavButtons 자식과 ContentArea 페이지를 Order 순서로 정렬
    ///  · 그룹이 바뀌는 자리에 얇은 구분선 삽입(그룹 헤더 텍스트는 두지 않는다 — 세로 예산 부족)
    ///  · 버튼 높이·간격을 컴팩트 값으로 통일하고 NavButtons 높이를 실제 내용 높이로, 나브 라벨을 Order.Label로
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingTabOrderBaker.cs` — 라벨 자동 크기 하한·치수 상수(`NavRailMetrics`)·`Order`(라벨 칸, 11탭)·`RetiredNavs`:

바꾸기 전:
```csharp
        const string DividerPrefix = "Divider_";
        const string SelectedName = "Selected";

        /// <summary>탭 버튼 높이(px). 라벨이 13.5pt라 30px로도 넉넉하다 — 14탭이 최소 창(560) 레일 520에 들어가도록 32에서 줄였다(필요 515).</summary>
        const float ButtonHeight = 30f;
        /// <summary>세로 레이아웃 간격(px).</summary>
        const float Spacing = 3f;
        /// <summary>구분선 항목의 높이(px) — 가운데 1px 선 + 위아래 여백.</summary>
        const float DividerHeight = 9f;
        /// <summary>구분선의 좌우 여백(px).</summary>
        const float DividerInset = 10f;

        /// <summary>
        /// 탭 정본 순서. 인덱스가 곧 UISettingEnums.TabsEnum 값이고(SelfCheck가 강제),
        /// Group이 바뀌는 경계마다 구분선이 들어간다.
        ///
        /// 순서 기준: 캐릭터·화면 → 대화·기능 → 보안 → 관리 → 도움말.
        /// 자주 여는 것을 위로, 한 번 정하면 잘 안 여는 것을 아래로 둔다.
        /// 캐릭터(Live2D)가 0번인 것은 유지 — 설정창을 열 때 선택되는 기본 탭이다
        /// (NavRailSelection.OnEnable → Select(0)).
        /// </summary>
        public static readonly (UISettingEnums.TabsEnum Tab, string Nav, string Page, string Group)[] Order =
        {
            (UISettingEnums.TabsEnum.Live2D,   "Nav_Live2D",   "Menu",       "캐릭터"),
            (UISettingEnums.TabsEnum.Graphic,  "Nav_그래픽",    "Graphic",    "캐릭터"),

            (UISettingEnums.TabsEnum.Jarvis,   "Nav_자비스",    "Jarvis",     "기능"),
            (UISettingEnums.TabsEnum.Voice,    "Nav_음성",      "Voice",      "기능"),
            (UISettingEnums.TabsEnum.Sound,    "Nav_사운드",    "Sound",      "기능"),
            (UISettingEnums.TabsEnum.Server,   "Nav_서버",      "Monitoring", "기능"),
            (UISettingEnums.TabsEnum.Etc,      "Nav_기타",      "Etc",        "기능"),

            (UISettingEnums.TabsEnum.Lock,     "Nav_잠금",      "Lock",       "보안"),
            (UISettingEnums.TabsEnum.Password, "Nav_비밀번호",   "Password",   "보안"),

            (UISettingEnums.TabsEnum.Update,   "Nav_업데이트",   "Update",     "관리"),
            (UISettingEnums.TabsEnum.Reset,    "Nav_초기화",    "Reset",      "관리"),
            (UISettingEnums.TabsEnum.Debug,    "Nav_디버그",    "Debug",      "관리"),

            (UISettingEnums.TabsEnum.Guide,    "Nav_가이드",    "Guide",      "도움말"),
            (UISettingEnums.TabsEnum.About,    "Nav_About me", "About",      "도움말"),
        };

        /// <summary>탭 개수 — TabsEnum과 같아야 한다(SelfCheck).</summary>
```
바꾼 뒤:
```csharp
        const string DividerPrefix = "Divider_";
        const string SelectedName = "Selected";
        const string LabelName = "Label";
        /// <summary>
        /// 나브 라벨 자동 크기의 하한(px) — 라벨 칸보다 긴 이름만 줄어든다(위는 UiTheme.FontSmall). 한국어 이름은 모두 FontSmall 그대로 들어가고, 영어
        /// 'Server connection'(스펙 §5-3)이 넘쳐 레일 밖으로 나가던 것을 막는다(2026-10-16 계획 검증 캡처).
        /// </summary>
        const float LabelMinSize = 12f;

        // 세로 치수는 Layout/NavRailMetrics 하나에서 — 런타임 '고급 설정 보기' 스위치(AdvancedViewSwitch)와 같은 상수를 본다(스펙 §2-3).
        /// <summary>탭 버튼 높이(px) — NavRailMetrics.ButtonHeight.</summary>
        const float ButtonHeight = NavRailMetrics.ButtonHeight;
        /// <summary>세로 레이아웃 간격(px) — NavRailMetrics.Spacing.</summary>
        const float Spacing = NavRailMetrics.Spacing;
        /// <summary>구분선 항목의 높이(px) — 가운데 1px 선 + 위아래 여백(NavRailMetrics.DividerHeight).</summary>
        const float DividerHeight = NavRailMetrics.DividerHeight;
        /// <summary>구분선의 좌우 여백(px).</summary>
        const float DividerInset = 10f;

        /// <summary>
        /// 탭 정본 순서. 인덱스가 곧 UISettingEnums.TabsEnum 값이고(SelfCheck가 강제),
        /// Group이 바뀌는 경계마다 구분선이 들어간다. Label은 나브 라벨(Nav_…/Label)에 굽는 탭 이름이다(번역 키 원문 — SettingsLayoutSpec의 상수라
        /// 번역 도구가 읽는다). 나브 오브젝트·페이지 이름은 내부 이름이라 그대로 둔다(Nav_기타의 라벨이 '일반').
        ///
        /// 순서 기준: 캐릭터 → 기능 → 관리 → 도움말 → 고급(맨 아래 따로 떨어진 묶음).
        /// 자주 여는 것을 위로, 한 번 정하면 잘 안 여는 것을 아래로 둔다. 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-1)으로
        /// 음성+사운드 → 소리·마이크(Voice), 잠금+비밀번호 → 잠금(Lock), 초기화 → 일반(Etc) 맨 아래 카드, 디버그 → 고급 전용 '개발자 도구'.
        /// 개발자 도구는 '고급 설정 보기'가 꺼져 있으면 런타임(SettingsViewFilter)이 버튼과 그 앞 구분선(Divider_고급)을 숨긴다.
        /// 캐릭터(Live2D)가 0번인 것은 유지 — 설정창을 열 때 선택되는 기본 탭이다
        /// (NavRailSelection.OnEnable → Select(0)).
        /// </summary>
        public static readonly (UISettingEnums.TabsEnum Tab, string Nav, string Page, string Group, string Label)[] Order =
        {
            (UISettingEnums.TabsEnum.Live2D,   "Nav_Live2D",   "Menu",       "캐릭터", SettingsLayoutSpec.TabCharacter),
            (UISettingEnums.TabsEnum.Graphic,  "Nav_그래픽",    "Graphic",    "캐릭터", SettingsLayoutSpec.TabGraphic),

            (UISettingEnums.TabsEnum.Jarvis,   "Nav_자비스",    "Jarvis",     "기능",   SettingsLayoutSpec.TabJarvis),
            (UISettingEnums.TabsEnum.Voice,    "Nav_음성",      "Voice",      "기능",   SettingsLayoutSpec.TabSoundMic),
            (UISettingEnums.TabsEnum.Server,   "Nav_서버",      "Monitoring", "기능",   SettingsLayoutSpec.TabServer),
            (UISettingEnums.TabsEnum.Etc,      "Nav_기타",      "Etc",        "기능",   SettingsLayoutSpec.TabGeneral),

            (UISettingEnums.TabsEnum.Lock,     "Nav_잠금",      "Lock",       "관리",   SettingsLayoutSpec.TabLock),
            (UISettingEnums.TabsEnum.Update,   "Nav_업데이트",   "Update",     "관리",   SettingsLayoutSpec.TabUpdate),

            (UISettingEnums.TabsEnum.Guide,    "Nav_가이드",    "Guide",      "도움말", SettingsLayoutSpec.TabHelp),
            (UISettingEnums.TabsEnum.About,    "Nav_About me", "About",      "도움말", SettingsLayoutSpec.TabAbout),

            (UISettingEnums.TabsEnum.Debug,    "Nav_디버그",    "Debug",      "고급",   SettingsLayoutSpec.TabDeveloper),
        };

        /// <summary>2026-10 탭 재구성으로 없앤 탭의 나브 버튼 — Apply가 지운다(페이지는 SettingsLayoutBaker가 카드를 옮긴 뒤 지운다 — SettingsLayoutSpec.RetiredPages).</summary>
        public static readonly string[] RetiredNavs = { "Nav_사운드", "Nav_비밀번호", "Nav_초기화" };

        /// <summary>탭 개수 — TabsEnum과 같아야 한다(SelfCheck).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingTabOrderBaker.cs` — `Bake` 끝 로그:

바꾸기 전:
```csharp
            Debug.Log("[SettingTabOrderBaker] OK — " + string.Join(" / ", Order.Select(o => o.Nav)));
```
바꾼 뒤:
```csharp
            Debug.Log("[SettingTabOrderBaker] OK — " + string.Join(" / ", Order.Select(o => o.Nav + "=" + o.Label)));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingTabOrderBaker.cs` — `Apply` 0) 없앤 탭의 나브 버튼 지우기:

바꾸기 전:
```csharp
            var pm = Object.FindFirstObjectByType<PanelManager>(FindObjectsInactive.Include) ?? throw new Exception("PanelManager 없음");
            var sc = Object.FindFirstObjectByType<SettingController>(FindObjectsInactive.Include) ?? throw new Exception("SettingController 없음");

            // 1) 이제 필요 없는 구분선만 지운다. 남은 것은 아래에서 재사용한다 —
```
바꾼 뒤:
```csharp
            var pm = Object.FindFirstObjectByType<PanelManager>(FindObjectsInactive.Include) ?? throw new Exception("PanelManager 없음");
            var sc = Object.FindFirstObjectByType<SettingController>(FindObjectsInactive.Include) ?? throw new Exception("SettingController 없음");

            // 0) 없앤 탭의 나브 버튼을 지운다(2026-10 탭 재구성 — 재실행이면 이미 없다). 선택 마커·탭 버튼 배열은 아래 5)가 다시 쓴다.
            foreach (var retired in RetiredNavs)
            {
                var gone = navButtons.Find(retired);
                if (gone == null) continue;
                var root = PrefabUtility.GetOutermostPrefabInstanceRoot(gone.gameObject);
                if (root != null && root != gone.gameObject)
                    throw new Exception(retired + "이 다른 프리팹 인스턴스(" + root.name + ") 안에 있어 지울 수 없다");
                Debug.Log("[SettingTabOrderBaker] 없앤 탭의 나브 버튼 삭제: " + retired);
                Object.DestroyImmediate(gone.gameObject);
            }

            // 1) 이제 필요 없는 구분선만 지운다. 남은 것은 아래에서 재사용한다 —
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingTabOrderBaker.cs` — `Apply` — 나브 라벨 굽기(이름·자동 크기):

바꾸기 전:
```csharp
                    MarkChanged(nrt);
                }
```
바꾼 뒤:
```csharp
                    MarkChanged(nrt);
                }

                // 탭 이름(나브 라벨) — 씬 TMP 본문이라 한국어 원문이 번역 키다(SceneLocalizer가 실행 때 바꾼다)
                var label = navs[i].Find(LabelName)?.GetComponent<TMP_Text>() ?? throw new Exception(Order[i].Nav + "/" + LabelName + " TMP 없음");
                if (label.text != Order[i].Label)
                {
                    label.text = Order[i].Label;
                    MarkChanged(label);
                }
                // 라벨 칸보다 긴 이름(영어)만 줄어든다 — 자동 크기 LabelMinSize~FontSmall(글자 크기 토큰 m_fontSize는 그대로 FontSmall)
                if (!label.enableAutoSizing || !Mathf.Approximately(label.fontSizeMin, LabelMinSize)
                    || !Mathf.Approximately(label.fontSizeMax, UiTheme.FontSmall))
                {
                    label.enableAutoSizing = true;
                    label.fontSizeMin = LabelMinSize;
                    label.fontSizeMax = UiTheme.FontSmall;
                    MarkChanged(label);
                }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingTabOrderBaker.cs` — `ContentHeight` → `NavRailMetrics.ButtonsHeight`:

바꾸기 전:
```csharp
        /// <summary>버튼 + 구분선 + 간격의 합(px).</summary>
        static float ContentHeight()
        {
            int dividers = DividerCount();
            int children = Order.Length + dividers;
            return Order.Length * ButtonHeight + dividers * DividerHeight + (children - 1) * Spacing;
        }
```
바꾼 뒤:
```csharp
        /// <summary>버튼 + 구분선 + 간격의 합(px) — NavRailMetrics.ButtonsHeight.</summary>
        static float ContentHeight() => NavRailMetrics.ButtonsHeight(Order.Length, DividerCount());
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingTabOrderBaker.cs` — `SelfCheck` 설명:

바꾸기 전:
```csharp
        /// Apply 뒤 자가 검증 — Order와 TabsEnum의 개수·값 일치, 버튼/페이지 순서·높이, 그룹 경계마다 구분선 하나,
        /// 잔재 없음, Markers/tabs/tabButtons 배열 정합, 최소 창 크기에서 레일 세로 예산 초과 여부. 어긋나면 예외.
```
바꾼 뒤:
```csharp
        /// Apply 뒤 자가 검증 — Order와 TabsEnum의 개수·값 일치, 버튼/페이지 순서·높이·라벨, 그룹 경계마다 구분선 하나,
        /// 잔재 없음(없앤 나브·페이지 포함), Markers/tabs/tabButtons 배열 정합, 최소 창 크기에서 레일 세로 예산(메뉴 + '고급 설정 보기' 스위치 줄)
        /// 초과 여부. 어긋나면 예외.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingTabOrderBaker.cs` — `SelfCheck` — 라벨(이름·자동 크기)·없앤 나브:

바꾸기 전:
```csharp
                Must(contentArea.GetChild(i).name == Order[i].Page,
                    $"페이지 {i}번이 {contentArea.GetChild(i).name} (기대 {Order[i].Page})");
            }

            // 구분선은 그룹이 바뀌는 자리에만, 그 자리마다 하나씩.
```
바꾼 뒤:
```csharp
                Must(contentArea.GetChild(i).name == Order[i].Page,
                    $"페이지 {i}번이 {contentArea.GetChild(i).name} (기대 {Order[i].Page})");
                var label = buttons[i].Find(LabelName)?.GetComponent<TMP_Text>();
                Must(label != null && label.text == Order[i].Label, $"{Order[i].Nav} 라벨 «{label?.text}» (기대 «{Order[i].Label}»)");
                Must(label.enableAutoSizing && Mathf.Approximately(label.fontSizeMin, LabelMinSize)
                     && Mathf.Approximately(label.fontSize, UiTheme.FontSmall),
                    $"{Order[i].Nav} 라벨 자동 크기 {label.enableAutoSizing}·하한 {label.fontSizeMin}·크기 {label.fontSize} (기대 켬·{LabelMinSize}·{UiTheme.FontSmall})");
            }
            foreach (var retired in RetiredNavs)
                Must(navButtons.Find(retired) == null, $"없앤 탭의 나브 버튼이 남아 있다 — {retired}");
            Must(contentArea.childCount == Order.Length,
                $"ContentArea 자식 {contentArea.childCount}개 (기대 {Order.Length}) — 없앤 페이지(Sound·Password·Reset)가 남았다(SettingsLayoutBaker 먼저)");

            // 구분선은 그룹이 바뀌는 자리에만, 그 자리마다 하나씩.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingTabOrderBaker.cs` — `SelfCheck` — 세로 예산에 스위치 줄:

바꾸기 전:
```csharp
            // 세로가 실제로 들어가는지 — 창을 가장 작게 줄였을 때가 최악이다.
            var window = settingPanel.GetComponent<DraggableWindow>() ?? throw new Exception("SettingPanel에 DraggableWindow 없음");
            var topInset = -((RectTransform)navButtons).anchoredPosition.y;
            // NavRail은 세로 스트레치라 sizeDelta.y가 상하 여백의 합(음수)이다.
            var railAtMin = window.MinSize.y + ((RectTransform)navRail).sizeDelta.y;
            var need = topInset + ContentHeight();
            Must(need <= railAtMin,
                $"탭 {Order.Length}개가 최소 창에서 레일을 넘는다 (필요 {need:F0} > 레일 {railAtMin:F0}) — " +
                "ButtonHeight/Spacing을 줄이거나 DraggableWindow.MinSize.y를 키워라");
```
바꾼 뒤:
```csharp
            // 세로가 실제로 들어가는지 — 창을 가장 작게 줄였을 때가 최악이다. 메뉴 맨 아래 '고급 설정 보기' 스위치 줄(런타임 AdvancedViewSwitch)까지 센다.
            var window = settingPanel.GetComponent<DraggableWindow>() ?? throw new Exception("SettingPanel에 DraggableWindow 없음");
            var navRect = (RectTransform)navButtons;
            var topInset = -navRect.anchoredPosition.y;
            Must(Mathf.Approximately(topInset, NavRailMetrics.TopInset),
                $"NavButtons 위 여백 {topInset} — NavRailMetrics.TopInset {NavRailMetrics.TopInset}과 다르다(스위치 줄 자리 계산이 어긋난다)");
            Must(Mathf.Approximately(navRect.sizeDelta.x, -2f * NavRailMetrics.SideInset),
                $"NavButtons 좌우 여백 {navRect.sizeDelta.x} — NavRailMetrics.SideInset × 2와 다르다(스위치 줄 폭이 메뉴와 어긋난다)");
            // NavRail은 세로 스트레치라 sizeDelta.y가 상하 여백의 합(음수)이다.
            var railAtMin = window.MinSize.y + ((RectTransform)navRail).sizeDelta.y;
            var need = NavRailMetrics.RequiredRailHeight(Order.Length, DividerCount());
            Must(need <= railAtMin,
                $"탭 {Order.Length}개 + 스위치 줄이 최소 창에서 레일을 넘는다 (필요 {need:F0} > 레일 {railAtMin:F0}) — " +
                "탭을 줄이거나 NavRailMetrics·DraggableWindow.MinSize.y를 고쳐라");
            Debug.Log($"[SettingTabOrderBaker] 세로 예산 — 메뉴 {ContentHeight():F0} + 스위치 줄 → 필요 {need:F0} / 레일 {railAtMin:F0}");
```

- [ ] **Step 6: 런타임 경로 — 옮긴 카드·트레이·자비스·하단 줄·기동 자가 점검**

- '설정 초기화' 버튼·확인 카드는 일반 탭의 두 카드에서 찾는다(이름은 페이지 전체가 아니라 그 카드 안에서 — 일반 탭에는 줄이 많다). 재부팅 확인 카드의 복제 원본 경로는 `SettingsLayoutSpec.ConfirmCardSourcePath` 한 곳.
- 스피커 카드(`SoundTabController`)는 `Voice` 페이지, 비밀번호 '변경' 버튼은 `Lock` 페이지에서 찾는다.
- 트레이 '비밀번호 관리' → 잠금 탭을 열고 `PasswordCard`가 보이게, '설정 초기화' → 일반 탭을 열고 `ResetCard`가 보이게(`SettingController.OpenAtTabRevealing` — 창 열기 애니메이션·레이아웃이 끝난 다음 프레임에 `InlineConfirmCard.Reveal`). 트레이 항목 이름은 그대로(C7).
- 자비스 `open_tab`: 옛 이름(`Password`·`Reset`)은 같은 길로 그 카드까지 스크롤한다(C1의 별칭이 이제 쓰인다 — `Sound`·`Password`·`Reset`이 `TabsEnum`에 없다).
- 하단 줄 `IsNoSaveTab`: 초기화 탭이 없어졌으니 그 줄을 뺀다(도움말·정보·개발자 도구는 그대로). 일반 탭은 저장할 것이 있는 탭이라 하단 확인·취소가 보인다 — '설정 초기화'의 확인 카드에는 자기 취소가 따로 있다(인라인 확인 카드가 열렸을 때 하단 줄을 숨기는 규칙은 C5).
- 기동 자가 점검(`SettingsLayoutCheck`): 확인 카드(`*ConfirmCard`)는 스펙 쪽과 씬 쪽 모두에서 세지 않는다(잠금·일반 탭의 베이크된 확인 카드가 스펙 표에 있어도, 런타임 재부팅 확인 카드는 표에 없어도 같은 규칙).

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — 머리 주석:

바꾸기 전:
```csharp
// UiRuntimeBootstrap의 설정창 탭 조각 — NavRail 버튼 14개(TabsEnum) onClick 배선과 탭별 위젯 배선
// (가이드 본문·초기화 확인 카드·업데이트·사운드·디버그·잠금(기본 비밀번호 안내·부팅 시 잠금 스위치)·비밀번호·서버 재부팅 확인 카드·캡처 토글·
// 그래픽 탭 다이나믹 해상도 안내·설명서 버튼). Install()이 부른다.
// EN: Settings-tab slice — wires the 14 NavRail buttons (TabsEnum) and the per-tab widgets (guide body,
//     reset/lock confirm cards, update/sound/debug tab controllers, password, server-reboot confirm card,
//     capture toggle, dynamic-resolution hint on the graphics tab). Called from Install().
```
바꾼 뒤:
```csharp
// UiRuntimeBootstrap의 설정창 탭 조각 — NavRail 버튼 11개(TabsEnum) onClick 배선과 탭별 위젯 배선
// (도움말 본문·'설정 초기화' 확인 카드·업데이트·소리·마이크의 스피커 카드·개발자 도구·잠금(기본 비밀번호 안내·부팅 시 잠금 스위치·비밀번호 바꾸기)·
// 서버 재부팅 확인 카드·캡처 토글·그래픽 탭 다이나믹 해상도 안내·설명서 버튼). Install()이 부른다. 2026-10 탭 재구성(스펙 2026-10-16
// character-app-ui §2-5)으로 사운드 카드는 소리·마이크(Voice) 페이지, 비밀번호 카드는 잠금 페이지, 초기화 카드는 일반(Etc) 페이지 맨 아래에 있다.
// EN: Settings-tab slice — wires the 11 NavRail buttons (TabsEnum) and the per-tab widgets (help body, reset confirm card, update,
//     speaker card, developer tools, lock incl. password change, server-reboot confirm card, capture toggle, dynamic-resolution
//     hint on the graphics tab). Called from Install().
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — 클래스 설명:

바꾸기 전:
```csharp
    /// <summary>UiRuntimeBootstrap의 설정창 탭 배선 — NavRail 14탭 전환과 탭별 위젯(가이드·초기화·업데이트·사운드·디버그·잠금·비밀번호·서버 재부팅 확인 카드·캡처) 부분(partial).</summary>
    public static partial class UiRuntimeBootstrap
    {
        /// <summary>
        /// NavRail 탭 버튼 14개(= TabsEnum) 배선. 씬 실측 경로 SettingPanel/NavRail/NavButtons.
```
바꾼 뒤:
```csharp
    /// <summary>UiRuntimeBootstrap의 설정창 탭 배선 — NavRail 11탭 전환과 탭별 위젯(도움말·설정 초기화·업데이트·스피커 카드·개발자 도구·잠금·비밀번호·서버 재부팅 확인 카드·캡처) 부분(partial).</summary>
    public static partial class UiRuntimeBootstrap
    {
        /// <summary>
        /// NavRail 탭 버튼 11개(= TabsEnum) 배선. 씬 실측 경로 SettingPanel/NavRail/NavButtons.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — `OpenTab` 설명:

바꾸기 전:
```csharp
        /// <summary>트레이 → 설정창 해당 탭 (6차). 잠금 중에는 차단(기존 가드 유지).</summary>
        static void OpenTab(SettingController sc, System.Func<bool> unlocked, UISettingEnums.TabsEnum tab)
        {
            if (!unlocked() || sc == null) return;
            sc.OpenAtTab((int)tab);
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 트레이 → 설정창 해당 탭 (6차). revealCard가 있으면 그 카드가 보이게 스크롤한다 — 합친 탭 안의 옛 탭 자리(비밀번호 바꾸기·설정 초기화,
        /// 스펙 2026-10-16 character-app-ui §2-4). 잠금 중에는 차단(기존 가드 유지).
        /// </summary>
        static void OpenTab(SettingController sc, System.Func<bool> unlocked, UISettingEnums.TabsEnum tab, string revealCard = null)
        {
            if (!unlocked() || sc == null) return;
            sc.OpenAtTabRevealing((int)tab, revealCard);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — '설정 초기화' 카드 배선 설명:

바꾸기 전:
```csharp
        /// 초기화 탭 배선. '초기화'는 팝업 대신 **같은 탭 안의 확인 카드**(베이크: ResetTabBaker)를
        /// 연다 — 잠금 탭과 같은 방식이다. 되돌릴 수 없는 동작이라 확인 단계 자체는 유지한다.
```
바꾼 뒤:
```csharp
        /// '설정 초기화' 카드 배선. [초기화]는 팝업 대신 **같은 탭 안의 확인 카드**를 연다 — 잠금 탭과 같은 방식이다.
        /// 되돌릴 수 없는 동작이라 확인 단계 자체는 유지한다. 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-2)으로 옛 초기화 탭의 두 카드가
        /// '일반' 탭 맨 아래 빨간 카드(SettingsLayoutSpec.ResetCardId)와 그 확인 카드(ResetConfirmCardId)가 됐다 — 이름은 페이지 전체가 아니라
        /// 그 두 카드 안에서 찾는다(일반 탭에는 다른 줄이 많다).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — `WireResetTab` — 일반 탭의 두 카드에서 찾는다:

바꾸기 전:
```csharp
            var page = settingRt.Find("ContentArea/Reset");
            if (page == null)
            { Debug.LogWarning("[UiBootstrap] 초기화 탭 미발견 — 버튼 배선 생략"); return; }
            Transform row = null;
            foreach (var t in page.GetComponentsInChildren<Transform>(true))
                if (t.name == "ResetRow") { row = t; break; }
            var btn = row != null ? row.GetComponentInChildren<Button>(true) : null;
            if (btn == null)
            { Debug.LogError("[UiBootstrap] 초기화 탭 ResetRow/버튼 미발견 — 초기화 불능"); return; }
            if (rebooter == null)
            { Debug.LogError("[UiBootstrap] ProgramRebooter 미발견 — 초기화 버튼 죽음"); return; }

            var confirm = FindByName(page, "ConfirmCard");
            var ok = FindByName(page, "ConfirmOk")?.GetComponent<Button>();
            var cancel = FindByName(page, "ConfirmCancel")?.GetComponent<Button>();
            if (confirm == null || ok == null || cancel == null)
            {
                Debug.LogError($"[UiBootstrap] 초기화 탭 확인 카드 결손(ResetTabBaker 재실행 필요) — " +
```
바꾼 뒤:
```csharp
            var content = settingRt.Find("ContentArea/" + OpenMascotAI.Settings.SettingsLayoutSpec.ResetPage + "/Viewport/Content");
            var card = content != null ? content.Find(OpenMascotAI.Settings.SettingsLayoutSpec.ResetCardId) : null;
            if (card == null)
            { Debug.LogWarning("[UiBootstrap] '설정 초기화' 카드 미발견(SettingsLayoutBaker 미실행?) — 버튼 배선 생략"); return; }
            var row = FindByName(card, "ResetRow");
            var btn = row != null ? row.GetComponentInChildren<Button>(true) : null;
            if (btn == null)
            { Debug.LogError("[UiBootstrap] '설정 초기화' 카드 ResetRow/버튼 미발견 — 초기화 불능"); return; }
            if (rebooter == null)
            { Debug.LogError("[UiBootstrap] ProgramRebooter 미발견 — 초기화 버튼 죽음"); return; }

            var confirm = content.Find(OpenMascotAI.Settings.SettingsLayoutSpec.ResetConfirmCardId);
            var ok = confirm != null ? FindByName(confirm, "ConfirmOk")?.GetComponent<Button>() : null;
            var cancel = confirm != null ? FindByName(confirm, "ConfirmCancel")?.GetComponent<Button>() : null;
            if (confirm == null || ok == null || cancel == null)
            {
                Debug.LogError($"[UiBootstrap] '설정 초기화' 확인 카드 결손(SettingsLayoutBaker 재실행 필요) — " +
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — `WireResetTab` 끝 로그:

바꾸기 전:
```csharp
            Debug.Log("[UiBootstrap] 초기화 탭 배선 완료 (인라인 확인 카드)");
```
바꾼 뒤:
```csharp
            Debug.Log("[UiBootstrap] '설정 초기화' 카드 배선 완료 (일반 탭 맨 아래, 인라인 확인 카드)");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — 스피커 카드 배선 설명:

바꾸기 전:
```csharp
        /// 설정창 '사운드' 탭(베이크: SoundTabBaker) 배선 — 출력 장치·볼륨·소리 테스트. 마이크 행은 설치기가 묶는다.
        /// 설치기 생성 뒤·첫 LoadAll 전에 부른다: 탭 바인딩이 그 LoadAll을 타야 부팅 때 저장된 볼륨·출력 장치가 적용된다.
        /// 탭 페이지가 없거나 Bind가 실패하면(SoundTabBaker 미실행 등) 여기서 직접 한 번 적용해 저장된 지정이 죽지 않게 한다.
```
바꾼 뒤:
```csharp
        /// 설정창 '소리·마이크' 탭의 스피커 카드(OutputCard — 옛 사운드 탭, 2026-10 탭 재구성으로 Voice 페이지 맨 위) 배선 — 출력 장치·볼륨·소리 테스트.
        /// 마이크 행은 설치기가 묶는다. 설치기 생성 뒤·첫 LoadAll 전에 부른다: 탭 바인딩이 그 LoadAll을 타야 부팅 때 저장된 볼륨·출력 장치가 적용된다.
        /// 페이지가 없거나 Bind가 실패하면(카드 결손 등) 여기서 직접 한 번 적용해 저장된 지정이 죽지 않게 한다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — `WireSoundTab` — Voice 페이지:

바꾸기 전:
```csharp
            var page = settingRt != null ? settingRt.Find("ContentArea/Sound") : null;
            bool bound = false;
            if (page == null)
                Debug.LogWarning("[UiBootstrap] 사운드 탭 미발견(SoundTabBaker 미실행?) — 배선 생략");
            else
            {
                var ctrl = host.AddComponent<SettingsUi.SoundTabController>();
                bound = ctrl.Bind(page, bindings);
                if (!bound) Object.Destroy(ctrl);
                else Debug.Log("[UiBootstrap] 사운드 탭 배선 완료");
```
바꾼 뒤:
```csharp
            var page = settingRt != null ? settingRt.Find("ContentArea/Voice") : null;   // 소리·마이크(옛 음성 + 사운드)
            bool bound = false;
            if (page == null)
                Debug.LogWarning("[UiBootstrap] 소리·마이크 탭 미발견 — 스피커 카드 배선 생략");
            else
            {
                var ctrl = host.AddComponent<SettingsUi.SoundTabController>();
                bound = ctrl.Bind(page, bindings);
                if (!bound) Object.Destroy(ctrl);
                else Debug.Log("[UiBootstrap] 소리·마이크 탭 스피커 카드 배선 완료");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — 재부팅 확인 카드 설명:

바꾸기 전:
```csharp
        /// 확인 카드는 초기화 탭의 베이크된 ConfirmCard를 복제해 같은 외관을 쓰고(InlineConfirmCard), 버튼이 든 카드 바로 아래에 둔다.
        /// 카드를 못 만들면 확인 없이 재시작하는 배선은 만들지 않고 버튼을 끈다(초기화 탭과 같은 원칙).
```
바꾼 뒤:
```csharp
        /// 확인 카드는 '일반' 탭 '설정 초기화'의 베이크된 확인 카드(SettingsLayoutSpec.ConfirmCardSourcePath)를 복제해 같은 외관을 쓰고
        /// (InlineConfirmCard), 버튼이 든 카드 바로 아래에 둔다. 카드를 못 만들면 확인 없이 재시작하는 배선은 만들지 않고 버튼을 끈다(설정 초기화와 같은 원칙).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — 확인 카드 복제 원본 경로:

바꾸기 전:
```csharp
            var source = settingRt.Find("ContentArea/Reset/Viewport/Content/ConfirmCard");
```
바꾼 뒤:
```csharp
            var source = settingRt.Find(OpenMascotAI.Settings.SettingsLayoutSpec.ConfirmCardSourcePath);   // 복제 원본 경로는 한 곳(새 확인 카드도 같은 원본)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — 재부팅 확인 카드 실패 로그:

바꾸기 전:
```csharp
                Debug.LogError("[UiBootstrap] 서버 재부팅 확인 카드 구성 실패(초기화 탭 ConfirmCard 결손 — ResetTabBaker 재실행) — 버튼을 끈다");
```
바꾼 뒤:
```csharp
                Debug.LogError("[UiBootstrap] 서버 재부팅 확인 카드 구성 실패(일반 탭 ResetConfirmCard 결손 — SettingsLayoutBaker 재실행) — 버튼을 끈다");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — `WirePasswordTab` — 잠금 페이지:

바꾸기 전:
```csharp
        /// 비밀번호 탭 배선 (6차 F10). 팝업의 확인 버튼(Bottom)은 프리팹 내부라 못 옮겨
        /// 탭에 '변경' 버튼을 새로 만들었다 — 그게 없어서 비밀번호를 바꿀 수 없었다.
        /// </summary>
        static void WirePasswordTab(RectTransform settingRt, LockController lockCtrl)
        {
            var page = settingRt.Find("ContentArea/Password");
            if (page == null) { Debug.LogWarning("[UiBootstrap] 비밀번호 탭 미발견 — 배선 생략"); return; }
```
바꾼 뒤:
```csharp
        /// 비밀번호 바꾸기 카드 배선 (6차 F10). 팝업의 확인 버튼(Bottom)은 프리팹 내부라 못 옮겨
        /// 탭에 '변경' 버튼을 새로 만들었다 — 그게 없어서 비밀번호를 바꿀 수 없었다. 2026-10 탭 재구성으로 카드가 잠금 탭(PasswordCard)에 있다.
        /// </summary>
        static void WirePasswordTab(RectTransform settingRt, LockController lockCtrl)
        {
            var page = settingRt.Find("ContentArea/Lock");   // 잠금 + 비밀번호
            if (page == null) { Debug.LogWarning("[UiBootstrap] 잠금 탭 미발견 — 비밀번호 바꾸기 배선 생략"); return; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — `WirePasswordTab` 끝 로그:

바꾸기 전:
```csharp
            Debug.Log("[UiBootstrap] 비밀번호 탭 — '변경' 버튼 배선 완료");
```
바꾼 뒤:
```csharp
            Debug.Log("[UiBootstrap] 잠금 탭 비밀번호 바꾸기 — '변경' 버튼 배선 완료");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs` — 트레이 '비밀번호 변경'·'설정 초기화' → 합친 탭의 그 카드:

바꾸기 전:
```csharp
                OpenLock = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Lock),
                OpenGuide = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Guide),
                OpenAbout = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.About),
                OpenPassword = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Password),
                ResetSettings = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Reset),
```
바꾼 뒤:
```csharp
                // 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-4): 비밀번호는 잠금 탭의 '비밀번호 바꾸기' 카드, 설정 초기화는 일반 탭 맨 아래
                // 빨간 카드 — 탭을 연 뒤 그 카드가 보이게 스크롤한다. 메뉴 항목 이름·묶음(잠금·비밀번호 한 항목 등)은 트레이 단계(C7)가 바꾼다.
                OpenLock = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Lock),
                OpenGuide = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Guide),
                OpenAbout = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.About),
                OpenPassword = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Lock, OpenMascotAI.Settings.SettingsLayoutSpec.PasswordCardId),
                ResetSettings = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Etc, OpenMascotAI.Settings.SettingsLayoutSpec.ResetCardId),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — 예외 2건 설명:

바꾸기 전:
```csharp
    /// 예외 2건(2026-09-29 점검 R6·R8): 서버 탭 '서버 재부팅' 확인 카드(초기화 탭 확인 카드 복제)와 잠금 화면의
    /// [비밀번호를 잊었나요?]·초기화 확인 보기(잠금 카드 요소 복제), 잠금 확인 카드의 기본 비밀번호 안내 줄은 런타임에 만든다 —
    /// 베이크된 요소를 복제해 외관을 공유하므로 새 베이커 없이 붙였다(WireServerRebootButton·LockController.InstallRecovery).
    ///
    /// 경로는 전부 씬 YAML 실측 확인분이다 (5차 T8):
    /// - SettingPanel/NavRail/NavButtons (자식 14 = TabsEnum — 순서는 SettingTabOrderBaker.Order)
```
바꾼 뒤:
```csharp
    /// 예외 2건(2026-09-29 점검 R6·R8): 서버 탭 '서버 재부팅' 확인 카드(일반 탭 '설정 초기화' 확인 카드 복제)와 잠금 화면의
    /// [비밀번호를 잊었나요?]·초기화 확인 보기(잠금 카드 요소 복제), 잠금 확인 카드의 기본 비밀번호 안내 줄은 런타임에 만든다 —
    /// 베이크된 요소를 복제해 외관을 공유하므로 새 베이커 없이 붙였다(WireServerRebootButton·LockController.InstallRecovery).
    ///
    /// 경로는 전부 씬 YAML 실측 확인분이다 (5차 T8):
    /// - SettingPanel/NavRail/NavButtons (탭 버튼 11 = TabsEnum + 묶음 구분선 — 순서는 SettingTabOrderBaker.Order, 2026-10 탭 재구성)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — 8) 탭 수 주석:

바꾸기 전:
```csharp
            // ── 8) NavRail 탭 14개(= TabsEnum) ───────────────────────────────────────────────
```
바꾼 뒤:
```csharp
            // ── 8) NavRail 탭 11개(= TabsEnum) ───────────────────────────────────────────────
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — 11-2) '설정 초기화' 카드 버튼 주석:

바꾸기 전:
```csharp
            // ── 11-2) 초기화 탭 버튼 (6차) — 기존 확인 팝업을 띄운다 ───────────
            WireResetTab(ctx.SettingRt, gm.ProgramRebooter != null
                ? gm.ProgramRebooter : Object.FindFirstObjectByType<ProgramRebooter>());

            // ── 11-3) 잠금·비밀번호 탭 배선 (6차 F10) ──────────────────────────
```
바꾼 뒤:
```csharp
            // ── 11-2) '설정 초기화' 카드 버튼(일반 탭 맨 아래 — 옛 초기화 탭) — 같은 탭 안의 확인 카드를 연다 ──
            WireResetTab(ctx.SettingRt, gm.ProgramRebooter != null
                ? gm.ProgramRebooter : Object.FindFirstObjectByType<ProgramRebooter>());

            // ── 11-3) 잠금 탭 배선 — 잠금 카드·비밀번호 바꾸기 카드(옛 비밀번호 탭) (6차 F10) ──
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Close.cs` — 머리 주석:

바꾸기 전:
```csharp
// 기존 확인·취소 경로로 잇는다. 저장할 것이 없는 탭(가이드·About·디버그·초기화)을 정하고, 탭 전환·창 열기/닫기를 하단 줄
```
바꾼 뒤:
```csharp
// 기존 확인·취소 경로로 잇는다. 저장할 것이 없는 탭(도움말·정보·개발자 도구)을 정하고, 탭 전환·창 열기/닫기를 하단 줄
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Close.cs` — `IsNoSaveTab` 설명:

바꾸기 전:
```csharp
        /// 확인으로 저장할 것이 없는 탭인가(C16) — 가이드·About·디버그·초기화는 하단 확인·취소를 숨긴다(초기화 탭은 자기 확인 카드에 취소가 따로 있어
        /// 취소 버튼이 두 개로 보였다). 잠금·비밀번호도 즉시 적용뿐이지만 점검 보고서가 꼽은 네 탭만 숨긴다.
```
바꾼 뒤:
```csharp
        /// 확인으로 저장할 것이 없는 탭인가(C16) — 도움말·정보·개발자 도구는 하단 확인·취소를 숨긴다. 옛 초기화 탭(자기 확인 카드에 취소가 따로 있어
        /// 취소 버튼이 두 개로 보였다)은 2026-10 탭 재구성으로 '일반' 탭 맨 아래 카드가 됐다 — 인라인 확인 카드가 열린 동안 하단 줄을 숨기는 규칙과
        /// 잠금 탭(잠금 + 비밀번호 — 바로 저장뿐) 숨기기는 저장 방식 단계(C5, 스펙 2026-10-16 character-app-ui §9-1)가 더한다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Close.cs` — `IsNoSaveTab` — 초기화 탭 줄을 뺀다:

바꾸기 전:
```csharp
                case UISettingEnums.TabsEnum.Debug:
                case UISettingEnums.TabsEnum.Reset:
                    return true;
```
바꾼 뒤:
```csharp
                case UISettingEnums.TabsEnum.Debug:
                    return true;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Tabs.cs` — 머리 주석:

바꾸기 전:
```csharp
// OnTab*(고유 부수효과가 있는 5탭)·OnTabSimple(그 외)·OpenTab(단일 진입점)·OpenAtTab(창 열고 이동)·TabInteractable(버튼 잠금+TabSelected 발화).
// 호출처: NavRail 버튼(UiRuntimeBootstrap.Tabs)·트레이 메뉴(UiRuntimeBootstrap.Tray)·자비스 open_tab(JarvisHost.Tools).
// EN: SettingController partial for tab switching — per-tab handlers with side effects (polling, voice list),
//     OpenTab as the single entry point, OpenAtTab for tray/Jarvis, and TabInteractable which locks the active button.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI;
using OpenMascotAI.Settings;
using OpenMascotAI.Diagnostics;
```
바꾼 뒤:
```csharp
// OnTab*(고유 부수효과가 있는 5탭)·OnTabSimple(그 외)·OpenTab(단일 진입점)·OpenAtTab(창 열고 이동)·OpenAtTabRevealing(창 열고 이동한 뒤 카드까지
// 스크롤 — 합친 탭 안의 옛 탭 자리)·TabInteractable(버튼 잠금+TabSelected 발화).
// 호출처: NavRail 버튼(UiRuntimeBootstrap.Tabs)·트레이 메뉴(UiRuntimeBootstrap.Tray)·자비스 open_tab(JarvisHost.Tools).
// EN: SettingController partial for tab switching — per-tab handlers with side effects (polling, voice list),
//     OpenTab as the single entry point, OpenAtTab/OpenAtTabRevealing for tray/Jarvis, and TabInteractable which locks the active button.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using OpenMascotAI.GUI;
using OpenMascotAI.Settings;
using OpenMascotAI.Diagnostics;
using UnityEngine;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Tabs.cs` — 항목별 탭 전환 설명:

바꾸기 전:
```csharp
        /// 항목별 탭 전환 (6차) — 잠금/비밀번호/가이드/About/초기화.
```
바꾼 뒤:
```csharp
        /// 항목별 탭 전환 (6차) — 자비스/잠금/업데이트/도움말/정보/개발자 도구.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Tabs.cs` — `OpenAtTabRevealing`(새) — 창을 열고 탭으로 간 뒤 카드가 보이게:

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
        /// OpenAtTab 뒤 그 탭 페이지의 카드(cardId — 페이지 Viewport/Content의 직계 자식 이름)가 보이게 스크롤한다 — 2026-10 탭 재구성으로 옛 탭이
        /// 합친 탭의 카드가 된 자리(잠금 탭 '비밀번호 바꾸기', 일반 탭 맨 아래 '설정 초기화', 스펙 2026-10-16 character-app-ui §2-4). cardId가 비면
        /// OpenAtTab과 같다. 스크롤은 페이지 전환·레이아웃이 반영된 두 프레임 뒤(그 사이 다른 탭으로 갔으면 하지 않는다).
        /// </summary>
        public void OpenAtTabRevealing(int tabIndex, string cardId)
        {
            OpenAtTab(tabIndex);
            if (!string.IsNullOrEmpty(cardId) && isActiveAndEnabled) StartCoroutine(RevealCardSoon(tabIndex, cardId));
        }

        /// <summary>두 프레임 뒤 그 탭이 그대로면 카드를 스크롤해 보인다(Widgets.InlineConfirmCard.Reveal — 최소한만 움직인다).</summary>
        IEnumerator RevealCardSoon(int tabIndex, string cardId)
        {
            yield return null;
            yield return null;
            if (CurrentTab != tabIndex || _panelManager == null || _panelManager.Tabs == null || tabIndex >= _panelManager.Tabs.Count) yield break;
            var page = _panelManager.Tabs[tabIndex];
            var card = page != null ? page.transform.Find("Viewport/Content/" + cardId) as RectTransform : null;
            if (card != null) OpenMascotAI.GUI.Widgets.InlineConfirmCard.Reveal(card);
        }

        /// <summary>선택된 탭 버튼만 비활성(눌린 표시)으로 두고 TabSelected를 발화한다 — 모든 탭 전환과 OnSettings 초기화가 지나는 공통 경유점.
        /// 하단 줄(확인·취소 표시·잠금 이유·미저장 표시)도 여기서 탭에 맞춘다(C3·C16).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsLayoutCheck.cs` — `Check` 설명:

바꾸기 전:
```csharp
        /// <summary>settingRt(설정 창 루트) 아래 네 페이지를 대조하고 어긋난 항목을 돌려준다(빈 목록 = 일치). 로그는 Run이 남긴다.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>settingRt(설정 창 루트) 아래 씬이 굽는 페이지(SettingsLayoutSpec.PageIds)를 대조하고 어긋난 항목을 돌려준다(빈 목록 = 일치). 로그는 Run이 남긴다.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsLayoutCheck.cs` — 확인 카드는 양쪽에서 세지 않는다:

바꾸기 전:
```csharp
                // 런타임이 끼워 넣는 확인 카드(서버 재부팅 RebootConfirmCard 등 "*ConfirmCard")는 스펙 밖 — 세지 않는다
                var cards = content.Cast<Transform>()
                    .Where(t => t.Find(HeaderName) != null && !t.name.EndsWith("ConfirmCard", System.StringComparison.Ordinal)).ToList();
                var expected = SettingsLayoutSpec.CardsOf(page);
```
바꾼 뒤:
```csharp
                // 확인 카드("*ConfirmCard")는 양쪽에서 세지 않는다 — 런타임이 끼워 넣는 것(서버 재부팅 RebootConfirmCard)은 스펙 밖이고, 베이크된 것(잠금
                // ConfirmCard·설정 초기화 ResetConfirmCard)의 자리는 베이커 SelfCheck가 본다
                var cards = content.Cast<Transform>()
                    .Where(t => t.Find(HeaderName) != null && !IsConfirmCard(t.name)).ToList();
                var expected = SettingsLayoutSpec.CardsOf(page).Where(c => !IsConfirmCard(c.Id)).ToList();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsLayoutCheck.cs` — `IsConfirmCard`(새):

바꾸기 전:
```csharp
        }

        /// <summary>대조 결과를 로그로 — 카드 순서와 단계 표 대상 각각, 일치면 1줄, 어긋나면 경고 1줄.</summary>
        public static void Run(Transform settingRt)
```
바꾼 뒤:
```csharp
        }

        /// <summary>인라인 확인 카드 이름인가("…ConfirmCard").</summary>
        static bool IsConfirmCard(string name) => name.EndsWith("ConfirmCard", System.StringComparison.Ordinal);

        /// <summary>대조 결과를 로그로 — 카드 순서와 단계 표 대상 각각, 일치면 1줄, 어긋나면 경고 1줄.</summary>
        public static void Run(Transform settingRt)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs` — `open_tab` — 옛 이름은 그 카드까지 스크롤:

바꾸기 전:
```csharp
                        gm.SettingController.OpenAtTab((int)tab);
```
바꾼 뒤:
```csharp
                        // 옛 이름(Password·Reset)은 합친 탭에서 그 카드가 보이게 스크롤한다(잠금 탭 '비밀번호 바꾸기'·일반 탭 맨 아래 '설정 초기화' — 스펙 2026-10-16 §2-4)
                        gm.SettingController.OpenAtTabRevealing((int)tab, SettingsTabNames.RevealCardOf(value, Enum.GetNames(typeof(UISettingEnums.TabsEnum))));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs` — `TryParseTab` 설명:

바꾸기 전:
```csharp
        /// open_tab의 value를 설정 탭 enum으로 — 이름(대소문자 무시)·숫자, 탭을 합친 뒤에는 옛 이름 별칭(Sound→Voice·Password→Lock·Reset→Etc)까지.
```
바꾼 뒤:
```csharp
        /// open_tab의 value를 설정 탭 enum으로 — 이름(대소문자 무시)·숫자, 옛 이름 별칭(Sound→Voice·Password→Lock·Reset→Etc — 2026-10 탭 재구성 뒤)까지.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SoundTabController.cs` — `Bind`의 page 설명:

바꾸기 전:
```csharp
        /// <param name="page">SettingPanel/ContentArea/Sound</param>
```
바꾼 뒤:
```csharp
        /// <param name="page">SettingPanel/ContentArea/Voice — 소리·마이크 탭(2026-10 탭 재구성 전에는 Sound 페이지)</param>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/InlineConfirmCard.cs` — 머리 주석(복제 원본):

바꾸기 전:
```csharp
// (초기화 탭 ConfirmCard, Editor/ResetTabBaker)를 원본으로 외관을 공유하고, 영속 onClick은 버린 뒤 런타임 리스너만 건다.
```
바꾼 뒤:
```csharp
// ('일반' 탭 '설정 초기화'의 ResetConfirmCard — Settings/SettingsLayoutSpec.ConfirmCardSourcePath, 옛 초기화 탭 ConfirmCard)를 원본으로
// 외관을 공유하고, 영속 onClick은 버린 뒤 런타임 리스너만 건다.
```

남은 옛 이름 확인(실제 저장소에서 — 런타임 코드에 옛 페이지·옛 탭 값이 남지 않았는지):

```powershell
Get-ChildItem OpenMascotAI_Client/Assets/Scripts/OpenMascotAI -Recurse -Filter *.cs | Where-Object { $_.FullName -notmatch '\\Editor\\' } | Select-String -Pattern 'ContentArea/(Sound|Password|Reset)|TabsEnum\.(Sound|Password|Reset)\b' | ForEach-Object { "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
```

Expected: 아무 줄도 없다(옛 베이커 — `Editor/` — 는 재실행 금지라 옛 이름을 그대로 둔다, Task 7).

- [ ] **Step 7: 베이크 전 — 컴파일과 순수 테스트**

```powershell
. "<스크래치>\c2unity\c2unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Settings.Tests.SettingLevelsTests|OpenMascotAI.Settings.Tests.SettingsTabNamesTests|OpenMascotAI.Layout.Tests.SceneFontScaleTests", "-testResults", "$Proj\Logs\c2_t4_pre.xml", "-logFile", "$Proj\Logs\c2_t4_pre.log")
Read-TestRun "$Proj\Logs\c2_t4_pre.xml"
Show-CompileErrors "$Proj\Logs\c2_t4_pre.log"
```

Expected: `total=87 passed=85 failed=2`, 실패는 씬 검사 둘 `MainScene_CarriesNewTabNamesBadgesAndTitles`·`MainScene_HasNoRetiredTabNamesOrBadges`(아직 굽지 않았다), `error CS` 없음(에디터 베이커·런타임 모두 컴파일된다). 다른 테스트가 실패하면 표(Step 3)를 고친다 — 굽기 전에 표가 맞아야 SelfCheck가 통과한다.

- [ ] **Step 8: 베이크(스크래치 사본) — `SettingsLayoutBaker` → `SettingTabOrderBaker`**

Step 7의 `Sync-Scratch` 뒤 사본은 실제 저장소와 같다. 베이커를 순서대로 한 번씩 돌린다(각각 Unity 한 번 — 베이커가 씬을 열고 저장한다):

```powershell
. "<스크래치>\c2unity\c2unity.ps1"
$code = Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake", "-logFile", "$Proj\Logs\c2_bake_layout.log")
"exit=$code"; Show-CompileErrors "$Proj\Logs\c2_bake_layout.log"
Show-BakeLog "$Proj\Logs\c2_bake_layout.log" "SettingsLayoutBaker"
```

Expected: `exit=0`, `error CS` 없음, `Exception` 줄 없음, 그리고 이 줄들:
- `[SettingsLayoutBaker] 카드 옮김: Sound/OutputCard → Voice/OutputCard`, `… Sound/MicCard → Voice/MicCard`, `… Password/Card → Lock/PasswordCard`, `… Reset/Card → Etc/ResetCard`, `… Reset/ConfirmCard → Etc/ResetConfirmCard`
- `[SettingsLayoutBaker] 없앤 페이지 삭제: Sound`·`Password`·`Reset`
- `[SettingsLayoutBaker] 설정 초기화 카드 앞 간격 줄을 만들었다`
- `[SettingsLayoutBaker] SelfCheck 통과 — 탭 합치기·씬 글자 5곳·창 제목 2곳·설정 초기화 카드`
- `[SettingsLayoutBaker] OK — Menu: CharacterCard → SizeCard → BubbleInputCard → ReactionCard → EmotionImageCard | Graphic: TargetMonitorCard → PresetCard → FrameRateCard → AntiAliasingCard → GraphicsEtcCard | Voice: OutputCard → MicCard → CallCard → SpeakerCard → VadCard | Monitoring: ConnectionCard → StatusCard → GpuCard → RebootCard | Etc: LanguageCard → WindowScaleCard → StartupCard → RealTalkCard → NotificationFilterCard → DoNotDisturbCard → EmotionAnalysisCard → HotkeyCard → ResetCard → ResetConfirmCard | Lock: Card → ConfirmCard → PasswordCard`

`SelfCheck 실패: …` 예외가 나오면 씬은 저장되지 않았다 — 메시지가 가리키는 표(Step 3)나 베이커(Step 5)를 고치고, `Sync-Scratch`(사본의 씬을 실제 것으로 되돌린다)부터 다시 한다. 이어서:

```powershell
$code = Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingTabOrderBaker.Bake", "-logFile", "$Proj\Logs\c2_bake_tabs.log")
"exit=$code"; Show-BakeLog "$Proj\Logs\c2_bake_tabs.log" "SettingTabOrderBaker"
Show-BakeChanges
```

Expected: `exit=0`, 그리고:
- `[SettingTabOrderBaker] 없앤 탭의 나브 버튼 삭제: Nav_사운드`·`Nav_비밀번호`·`Nav_초기화`
- `[SettingTabOrderBaker] 세로 예산 — 메뉴 408 + 스위치 줄 → 필요 480 / 레일 520`
- `[SettingTabOrderBaker] OK — Nav_Live2D=캐릭터 / Nav_그래픽=그래픽 / Nav_자비스=자비스 / Nav_음성=소리·마이크 / Nav_서버=서버 연결 / Nav_기타=일반 / Nav_잠금=잠금 / Nav_업데이트=업데이트 / Nav_가이드=도움말 / Nav_About me=정보 / Nav_디버그=개발자 도구`
- `Show-BakeChanges`: `바뀜: Assets\Scenes\MainScene.unity` 한 줄. 다른 파일이 보이면 옮기지 말고 무엇인지 본다(베이커가 씬 말고 다른 애셋을 고칠 일은 없다).

- [ ] **Step 9: 구운 씬을 실제 저장소로, 멱등 확인**

```powershell
. "<스크래치>\c2unity\c2unity.ps1"
Copy-BakedScene
git diff --stat -- OpenMascotAI_Client/Assets/Scenes/MainScene.unity
Sync-Scratch
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake", "-logFile", "$Proj\Logs\c2_bake_layout2.log") | Out-Null
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingTabOrderBaker.Bake", "-logFile", "$Proj\Logs\c2_bake_tabs2.log") | Out-Null
Show-BakeLog "$Proj\Logs\c2_bake_layout2.log" "SettingsLayoutBaker" | Select-String "카드 옮김|삭제|간격 줄|SelfCheck"
Show-BakeLog "$Proj\Logs\c2_bake_tabs2.log" "SettingTabOrderBaker" | Select-String "삭제|세로 예산"
Test-SceneSame
```

Expected: `Copy-BakedScene`이 `True`; `git diff --stat`에 `MainScene.unity` 한 줄(수백 줄 바뀜 — 카드를 옮기면 그 아래 오브젝트의 부모·순서가 바뀐다); 두 번째 굽기에는 `카드 옮김`·`삭제`·`간격 줄` 줄이 없고 `SelfCheck 통과`·`세로 예산` 줄만 있다; `Test-SceneSame`이 `True`(다시 구워도 씬이 같다 — 멱등). `False`면 두 씬을 `git diff --no-index`로 견줘 무엇이 매번 바뀌는지 보고 멈춘다(커밋하지 않는다).

- [ ] **Step 10: 베이크 뒤 테스트**

```powershell
. "<스크래치>\c2unity\c2unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Settings.Tests.SettingLevelsTests|OpenMascotAI.Settings.Tests.SettingsTabNamesTests|OpenMascotAI.Layout.Tests.SceneFontScaleTests", "-testResults", "$Proj\Logs\c2_t4.xml", "-logFile", "$Proj\Logs\c2_t4.log")
Read-TestRun "$Proj\Logs\c2_t4.xml"
```

Expected: `total=87 passed=87 failed=0`.

- [ ] **Step 11: 관리 패널 — 캐릭터 앱 화면 이름(스펙 §13, 같은 커밋)**

관리 패널이 캐릭터 앱 화면을 가리키는 이름 표(`client_screens.js`)를 새 탭 이름으로: `etcTab` "기타" → "일반", 새 상수 `voiceTab` "소리·마이크"·`serverTab` "서버 연결"(겹치는 한 낱말이 아니라 문맥 없는 `// loc-key` 상수 — 지금까지는 '음성'·'서버'라 `wordScreens`가 문맥 '캐릭터 앱 화면'을 달아 번역했다). `wordScreens`에는 트레이 '마이크'만 남는다. 관리 패널 7단계 후속 일과 겹치지 않게 이 넷만, 이 자리만 고친다.

편집 `OpenMascotAI_Server/Ui/web/js/client_screens.js` — `CLIENT_SCREENS`·`wordScreens` — 새 탭 이름:

바꾸기 전:
```js
// 한 낱말 이름(트레이의 '마이크'·설정 '음성' 탭)은 번역 표에서 다른 곳의 같은 낱말과 번역이 섞이지 않게 문맥('캐릭터 앱 화면')을 달아 번역한다 —
// 번역 표 도구(scripts/i18n)는 문맥을 리터럴 t() 호출에서만 뽑고 // loc-key 상수에는 달 수 없어서, 이 둘은 상수가 아니라 wordScreens(t)가 맡는다
// (t는 부르는 쪽이 넘긴다 — 이 모듈은 아무것도 불러오지 않는다).
// 부르는 곳: tabs/monitoring/panel_prefs.js(홈 '켜는 방법' 카드)·tabs/asr.js(목소리·듣기 탭 '듣기' 카드)·tabs/devices/remote.js(기기 연결 탭
// '캐릭터 앱에 넣을 주소'·접속 코드 — 설정 창 '서버' 탭의 '서버 IP' 칸).
// EN: Character-app screen names the control panel's text refers to — one place to update when the app renames them. The two one-word
//     names (tray "Microphone", settings tab "Voice") are translated with a context by wordScreens(t) so they never mix with the same
//     word elsewhere; the caller passes t because this module loads nothing.
// ──────────────────────────────────────────────────────────────────────────────
export const CLIENT_SCREENS = {
  etcTab: "기타", // loc-key — 캐릭터 앱 설정 창의 '기타' 탭(영어 Other)
  autostart: "시작 시 자동 실행", // loc-key — 그 탭의 자동 실행 칸(영어 Run on startup)
  onlyMyVoice: "내 목소리만 듣기", // loc-key — 그 탭의 내 목소리 등록 카드(영어 Respond to my voice only)
  serverIp: "서버 IP", // loc-key — 캐릭터 앱 설정 창 '서버' 탭의 서버 주소 칸(영어 Server IP)
};

/** 한 낱말인 캐릭터 앱 화면 이름의 번역 — {trayMic, voiceTab, serverTab}. t = i18n.js의 t(부르는 쪽이 넘긴다). 영어는 캐릭터 앱 번역 표와 같은 말이다. */
export function wordScreens(t) {
  return {
    trayMic: t("마이크", { ctx: "캐릭터 앱 화면" }), // 트레이 메뉴의 마이크 켜기·끄기(영어 Microphone)
    voiceTab: t("음성", { ctx: "캐릭터 앱 화면" }), // 캐릭터 앱 설정 창의 '음성' 탭(영어 Voice)
    serverTab: t("서버", { ctx: "캐릭터 앱 화면" }), // 캐릭터 앱 설정 창의 '서버' 탭(영어 Server)
```
바꾼 뒤:
```js
// 캐릭터 앱 2026-10 탭 재구성(덩어리 2 C2 — 스펙 2026-10-16 character-app-ui §13)으로 설정 창 탭 이름이 바뀌었다: 기타 → 일반, 음성 → 소리·마이크
// (음성 + 사운드), 서버 → 서버 연결. 새 두 이름은 다른 곳의 같은 낱말과 겹치지 않아 문맥 없이 상수로 둔다.
// 한 낱말 이름(트레이의 '마이크')은 번역 표에서 다른 곳의 같은 낱말과 번역이 섞이지 않게 문맥('캐릭터 앱 화면')을 달아 번역한다 —
// 번역 표 도구(scripts/i18n)는 문맥을 리터럴 t() 호출에서만 뽑고 // loc-key 상수에는 달 수 없어서, 그 이름은 상수가 아니라 wordScreens(t)가 맡는다
// (t는 부르는 쪽이 넘긴다 — 이 모듈은 아무것도 불러오지 않는다).
// 부르는 곳: tabs/monitoring/panel_prefs.js(홈 '켜는 방법' 카드)·tabs/asr.js(목소리·듣기 탭 '듣기' 카드)·tabs/devices/remote.js(기기 연결 탭
// '캐릭터 앱에 넣을 주소'·접속 코드 — 설정 창 '서버 연결' 탭의 '서버 IP' 칸).
// EN: Character-app screen names the control panel's text refers to — one place to update when the app renames them. The one-word
//     name (tray "Microphone") is translated with a context by wordScreens(t) so it never mixes with the same word elsewhere; the
//     caller passes t because this module loads nothing.
// ──────────────────────────────────────────────────────────────────────────────
export const CLIENT_SCREENS = {
  etcTab: "일반", // loc-key — 캐릭터 앱 설정 창의 '일반' 탭(옛 기타, 영어 General)
  autostart: "시작 시 자동 실행", // loc-key — 그 탭의 자동 실행 칸(영어 Run on startup)
  onlyMyVoice: "내 목소리만 듣기", // loc-key — '소리·마이크' 탭의 내 목소리 등록 카드(영어 Respond to my voice only)
  serverIp: "서버 IP", // loc-key — 캐릭터 앱 설정 창 '서버 연결' 탭의 서버 주소 칸(영어 Server IP)
  voiceTab: "소리·마이크", // loc-key — 캐릭터 앱 설정 창의 '소리·마이크' 탭(옛 음성 + 사운드, 영어 Sound & mic)
  serverTab: "서버 연결", // loc-key — 캐릭터 앱 설정 창의 '서버 연결' 탭(옛 서버, 영어 Server connection)
};

/** 한 낱말인 캐릭터 앱 화면 이름의 번역 — {trayMic}. t = i18n.js의 t(부르는 쪽이 넘긴다). 영어는 캐릭터 앱 번역 표와 같은 말이다. */
export function wordScreens(t) {
  return {
    trayMic: t("마이크", { ctx: "캐릭터 앱 화면" }), // 트레이 메뉴의 마이크 켜기·끄기(영어 Microphone)
```

편집 `OpenMascotAI_Server/Ui/web/js/tabs/asr.js` — `wordScreens` 주석:

바꾸기 전:
```js
  const screens = wordScreens(t);     // 트레이 '마이크'·설정 '음성' 탭 — 문맥을 달아 번역한 이름(client_screens.js)
```
바꾼 뒤:
```js
  const screens = wordScreens(t);     // 트레이 '마이크' — 문맥을 달아 번역한 이름(client_screens.js)
```

편집 `OpenMascotAI_Server/Ui/web/js/tabs/asr.js` — 듣기 카드 안내의 탭 이름:

바꾸기 전:
```js
        screens.trayMic, screens.voiceTab, t(CLIENT_SCREENS.onlyMyVoice))}</div>
```
바꾼 뒤:
```js
        screens.trayMic, t(CLIENT_SCREENS.voiceTab), t(CLIENT_SCREENS.onlyMyVoice))}</div>
```

편집 `OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js` — import:

바꾸기 전:
```js
import { CLIENT_SCREENS, wordScreens } from "../../client_screens.js";
```
바꾼 뒤:
```js
import { CLIENT_SCREENS } from "../../client_screens.js";
```

편집 `OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js` — `cardHtml` — `screens` 지우기:

바꾸기 전:
```js
export function cardHtml() {
  const screens = wordScreens(t);
  return `
```
바꾼 뒤:
```js
export function cardHtml() {
  return `
```

편집 `OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js` — 주소 안내의 탭 이름:

바꾸기 전:
```js
        <div id="dev-address-note" class="card-note">${t("캐릭터 앱 설정 창 '{0}' 탭의 '{1}' 칸에 넣으세요", screens.serverTab, t(CLIENT_SCREENS.serverIp))}<span id="dev-address-port"></span></div>
```
바꾼 뒤:
```js
        <div id="dev-address-note" class="card-note">${t("캐릭터 앱 설정 창 '{0}' 탭의 '{1}' 칸에 넣으세요", t(CLIENT_SCREENS.serverTab), t(CLIENT_SCREENS.serverIp))}<span id="dev-address-port"></span></div>
```

편집 `OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js` — 접속 코드 안내의 탭 이름:

바꾸기 전:
```js
        <div id="mon-token-reveal-note" class="muted">${t("이 코드는 지금만 볼 수 있습니다 — 복사해서 다른 기기의 캐릭터 앱 설정 창 '{0}' 탭에 넣으세요. 닫으면 끝 네 글자만 남습니다.", screens.serverTab)}</div>
```
바꾼 뒤:
```js
        <div id="mon-token-reveal-note" class="muted">${t("이 코드는 지금만 볼 수 있습니다 — 복사해서 다른 기기의 캐릭터 앱 설정 창 '{0}' 탭에 넣으세요. 닫으면 끝 네 글자만 남습니다.", t(CLIENT_SCREENS.serverTab))}</div>
```

편집 `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` — 듣기 카드 — wordScreens 확인 메시지와 바늘:

바꾸기 전:
```python
    assert "const screens = wordScreens(t);" in tpl[:tpl.index('id="asr-listen-card"')], "한 낱말 이름 둘은 문맥을 단 번역(wordScreens)"
    listen = tpl[tpl.index('id="asr-listen-card"'):tpl.index('id="asr-detail-card"')]
    assert "data-level" not in listen[:listen.index(">")], "'듣기' 카드는 기본 화면"
    for needle in ('t("듣기")', 'id="asr-status"', 't("상태: {0}", "-")', 'settingAttrs("ASR_ENABLED")', 't("음성 인식 사용")',
                   'id="asr-model-note"', "screens.trayMic, screens.voiceTab, t(CLIENT_SCREENS.onlyMyVoice)"):
```
바꾼 뒤:
```python
    assert "const screens = wordScreens(t);" in tpl[:tpl.index('id="asr-listen-card"')], "한 낱말 이름(트레이 '마이크')은 문맥을 단 번역(wordScreens)"
    listen = tpl[tpl.index('id="asr-listen-card"'):tpl.index('id="asr-detail-card"')]
    assert "data-level" not in listen[:listen.index(">")], "'듣기' 카드는 기본 화면"
    for needle in ('t("듣기")', 'id="asr-status"', 't("상태: {0}", "-")', 'settingAttrs("ASR_ENABLED")', 't("음성 인식 사용")',
                   'id="asr-model-note"', "screens.trayMic, t(CLIENT_SCREENS.voiceTab), t(CLIENT_SCREENS.onlyMyVoice)"):
```

편집 `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` — 캐릭터 앱 화면 이름 표:

바꾸기 전:
```python
    # 캐릭터 앱 화면 이름 — 영어도 캐릭터 앱 번역 표와 같은 말(이름이 어긋나면 사용자가 그 화면을 못 찾는다). 한 낱말 이름(마이크·음성)은 번역
    # 표에서 다른 곳의 같은 낱말과 섞이지 않게 문맥('캐릭터 앱 화면')을 달아 wordScreens(t)가 번역한다 — 번역 표 도구는 문맥을 리터럴 t() 호출에서만
    # 뽑고 // loc-key 상수에는 달 수 없어서다. 그래서 그 둘은 상수 목록에 없고, 표에는 (원문, 문맥) 키로 들어 있다
    screens_src = _read("client_screens.js")
    # 캐릭터 앱이 아직 쓰지 않는 새 이름(NEXT_CLIENT_SCREENS — 덩어리 2에서 바뀐다)은 캐릭터 앱 번역 표와 맞추지 않는다 — 이 표만 본다(5c)
    block = re.search(r"export const CLIENT_SCREENS = \{([\s\S]*?)\n\};", screens_src).group(1)
    screens = {(ko, "") for ko in re.findall(r'\w+: "([^"]+)", // loc-key', block)}
    screens |= set(re.findall(r't\("([^"]+)", \{ ctx: "([^"]+)" \}\)', screens_src))
    assert screens == {("기타", ""), ("시작 시 자동 실행", ""), ("내 목소리만 듣기", ""), ("마이크", "캐릭터 앱 화면"), ("음성", "캐릭터 앱 화면"),
                       ("서버 IP", ""), ("서버", "캐릭터 앱 화면")}       # 서버 IP·서버 탭 — 기기 연결 탭(5b)
    words = _fn_body(screens_src, "export function wordScreens(")
    assert 'trayMic: t("마이크", { ctx: "캐릭터 앱 화면" })' in words and 'voiceTab: t("음성", { ctx: "캐릭터 앱 화면" })' in words
```
바꾼 뒤:
```python
    # 캐릭터 앱 화면 이름 — 영어도 캐릭터 앱 번역 표와 같은 말(이름이 어긋나면 사용자가 그 화면을 못 찾는다). 한 낱말 이름(마이크)은 번역
    # 표에서 다른 곳의 같은 낱말과 섞이지 않게 문맥('캐릭터 앱 화면')을 달아 wordScreens(t)가 번역한다 — 번역 표 도구는 문맥을 리터럴 t() 호출에서만
    # 뽑고 // loc-key 상수에는 달 수 없어서다. 그래서 그 이름은 상수 목록에 없고, 표에는 (원문, 문맥) 키로 들어 있다. 캐릭터 앱 2026-10 탭 재구성
    # (덩어리 2 C2)으로 기타 → 일반, 음성 → 소리·마이크, 서버 → 서버 연결 — 새 두 이름은 겹치는 낱말이 아니라 문맥 없는 상수다
    screens_src = _read("client_screens.js")
    # 캐릭터 앱이 아직 쓰지 않는 새 이름(NEXT_CLIENT_SCREENS — 덩어리 2에서 바뀐다)은 캐릭터 앱 번역 표와 맞추지 않는다 — 이 표만 본다(5c)
    block = re.search(r"export const CLIENT_SCREENS = \{([\s\S]*?)\n\};", screens_src).group(1)
    screens = {(ko, "") for ko in re.findall(r'\w+: "([^"]+)", // loc-key', block)}
    screens |= set(re.findall(r't\("([^"]+)", \{ ctx: "([^"]+)" \}\)', screens_src))
    assert screens == {("일반", ""), ("시작 시 자동 실행", ""), ("내 목소리만 듣기", ""), ("마이크", "캐릭터 앱 화면"), ("소리·마이크", ""),
                       ("서버 IP", ""), ("서버 연결", "")}       # 서버 IP·서버 연결 탭 — 기기 연결 탭(5b)
    words = _fn_body(screens_src, "export function wordScreens(")
    assert 'trayMic: t("마이크", { ctx: "캐릭터 앱 화면" })' in words and "voiceTab" not in words and "serverTab" not in words
```

편집 `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` — 기기 연결 카드 바늘:

바꾸기 전:
```python
                   "t(CLIENT_SCREENS.serverIp)", "screens.serverTab", 'docUrl("firewall", language())'):
```
바꾼 뒤:
```python
                   "t(CLIENT_SCREENS.serverIp)", "t(CLIENT_SCREENS.serverTab)", 'docUrl("firewall", language())'):
```

- [ ] **Step 12: 번역 표 — `sync` 한 번, 채움 둘**

베이크로 씬에서 옛 글자(나브 라벨·배지·창 제목)가 사라지고 관리 패널에서 문맥 달린 '음성'·'서버'가 사라졌다. `sync`가 두 표의 남은 옛 항목을 지우고 새 키를 빈 영어로 넣는다:

```powershell
$env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +8 −8 → 911개`, `web: +3 −2 → 1702개`(전체 수는 C1 구현·관리 패널 일이 표를 바꿨으면 그만큼 다르다 — `+8 −8`·`+3 −2`가 맞으면 된다). 캐릭터 앱 −8 = 기타·디버그·비밀번호·사운드·서버·음성·즉시 적용·캐릭터 매핑, +8 = 아래 채움의 8개. 웹 −2 = ('음성', 캐릭터 앱 화면)·('서버', 캐릭터 앱 화면), +3 = 아래 웹 채움의 3개. 다른 항목이 지워지거나 더해지면 멈추고 보고한다(이 Task와 상관없는 표 어긋남이다).

채움 `fill_c2_t4_client.json`

```json
[
  {"ko": "개발자 도구", "ctx": "", "en": "Developer tools"},
  {"ko": "대화 기록", "ctx": "", "en": "Chat history"},
  {"ko": "도움말", "ctx": "", "en": "Help"},
  {"ko": "바로 저장", "ctx": "", "en": "Saves instantly"},
  {"ko": "서버 연결", "ctx": "", "en": "Server connection"},
  {"ko": "소리·마이크", "ctx": "", "en": "Sound & mic"},
  {"ko": "일반", "ctx": "", "en": "General"},
  {"ko": "표정·모션 설정", "ctx": "", "en": "Expressions & motions"}
]
```

웹 채움 `fill_c2_t4_web.json`

```json
[
  {"ko": "서버 연결", "ctx": "", "en": "Server connection"},
  {"ko": "소리·마이크", "ctx": "", "en": "Sound & mic"},
  {"ko": "일반", "ctx": "", "en": "General"}
]
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c2_t4_client.json
& $PY scripts/i18n/i18n_scan.py fill web <스크래치>\fill_c2_t4_web.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py missing web
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `client: 8개 채움`, `web: 3개 채움`, `[]`, `[]`, `OK`. 영어는 관리 패널과 같은 말이다('소리·마이크' = Sound & mic, '서버 연결' = Server connection, '일반' = General — 관리 패널 테스트가 두 표의 영어가 같은지 본다).

- [ ] **Step 13: 정적 게이트 기준치 줄이기, 스크립트·관리 패널 테스트**

옛 이름 다섯 건(금지어 '디버그' 한국어·영어, '캐릭터 매핑' 금지어·옛 이름, 옛 이름 '즉시 적용')이 화면 문구에서 사라졌다 — 기준치 모드는 고쳐진 항목이 기준치에 남아 있어도 실패로 센다:

```powershell
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
```

Expected: 첫 실행 종료 코드 1 — `고쳐짐(기준치에서 지운다 — --prune): banned|en|g-debug-en||디버그`·`banned|ko|g-debug-ko||디버그`·`banned|ko|g-mapping-ko||캐릭터 매핑`·`old-name|ko|old-instant-apply||즉시 적용`·`old-name|ko|old-mapping||캐릭터 매핑`, `위반 267건 · 기준치 272건 · 예외 0건 · 새 위반 0 · 고쳐짐 5`; `--prune` → `기준치 −5 · 예외 −0 → 기준치 267건`; 다시 → `위반 267건 · 기준치 267건 · 예외 0건 · 새 위반 0 · 고쳐짐 0`; `150 passed, 1 skipped`; 관리 패널 정적 테스트 Task 0과 같은 수 모두 통과. `새 위반`이 0이 아니면 이 Task가 더한 문구(탭 이름)가 금지어에 걸린 것 — 기준치에 넣지 말고 멈추고 보고한다.

- [ ] **Step 14: 커밋(한 커밋)**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UISettingEnums.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingTabOrderBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Close.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Tabs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsLayoutCheck.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SoundTabController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/InlineConfirmCard.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs OpenMascotAI_Client/Assets/Scenes/MainScene.unity OpenMascotAI_Client/Assets/Resources/Localization/en.json OpenMascotAI_Server/Ui/web/i18n/en.json scripts/ui/client_copy_gate.json OpenMascotAI_Server/Ui/web/js/client_screens.js OpenMascotAI_Server/Ui/web/js/tabs/asr.js OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git status --short
git commit -m "feat(client,web): 설정 창 14탭 → 11탭 한 번 굽기 — 사운드 카드 둘은 소리·마이크(옛 음성)로, 비밀번호는 잠금 탭 카드로, 초기화는 일반(옛 기타) 탭 맨 아래 빨간 '설정 초기화' 카드로, 빈 페이지·나브 셋 삭제, 탭 이름 11개(서버 연결·도움말·정보·개발자 도구)·'바로 저장' 배지 5·창 제목 대화 기록·표정·모션 설정, 기본 카드 안 고급 줄은 맨 아래, 11탭 세로 예산에 '고급 설정 보기' 스위치 줄 — TabsEnum 다시 매기기·트레이(비밀번호·설정 초기화 → 그 카드로 스크롤)·자비스 open_tab 옛 이름·IsNoSaveTab·재부팅 확인 카드 원본 경로, 관리 패널 캐릭터 앱 화면 이름(일반·소리·마이크·서버 연결)과 테스트, 번역 표 sync, 정적 게이트 기준치 272 → 267 — 스펙 2026-10-16 character-app-ui §2·§13, 캐릭터 앱 C2

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

`git status --short`에 위 파일 말고 바뀐 것이 남으면(예: 베이크가 고친 다른 애셋) 커밋 전에 멈추고 본다. `?? result.json`과 이 계획 문서는 그대로 둔다.

---
### Task 5: '고급 설정 보기' 스위치·저장값으로 거르기·고급 전용 탭 숨기기·"고급" 소제목

스펙 §4-1·§4-3·§2-2·§2-4: 메뉴 맨 아래에 관리 패널과 같은 이름·같은 동작의 스위치를 런타임으로 단다(씬은 고치지 않는다 — 자비스 탭의 비활성 `ToggleTemplate`을 복제, 자리는 `NavRailMetrics`). C1의 `SettingsViewFilter`는 `-uiview`가 있을 때만 걸렀다 — 이제 **저장값으로 늘 거른다**(처음엔 꺼짐 — 새 설치·기존 설치 같음, `-uiview`는 그 실행에서만 덮고 스위치를 눌러도 저장하지 않는다).
- 스위치를 누르면 `SettingsViewFilter.SetAdvanced`: `Current.misc.showAdvanced`에 바로 쓰고 바로 저장(트레이 토글과 같은 길 — [확인]·[취소]는 C1의 `CarryOverExternalFields`가 이월한다), 보기를 다시 적용, 끄는데 개발자 도구 탭을 보고 있으면 캐릭터 탭으로 옮긴 뒤 `ViewChanged`. '바로 저장'은 관리 패널처럼 풍선 도움말로 알린다(C1의 `HoverHint`).
- 고급 전용 탭(개발자 도구 — 단계 표의 페이지 통째 단계)은 꺼져 있으면 탭 버튼과 그 앞 구분선(`Divider_고급`)을 숨긴다(`SetActive`만). 탭 번호는 그대로(버튼을 지우지 않는다).
- 기본 카드 안 고급 줄 앞에 런타임 소제목 줄 `ViewRow_Advanced`("고급" — 카드 머리 글꼴, `FontBody` 굵게, `TextSecondary`, 높이 34)를 끼우고 고급 표지를 단다(고급이 꺼지면 함께 숨는다). 자리는 Task 2의 `SpecRowLevels`+`AdvancedTailStart` — 이 단계에서 4곳(캐릭터·반응·리얼톡·알림 카드). 연결 카드는 포트 뒤에 [서버 설정 적용](기본)이 있어 고급 줄이 맨 아래가 아니므로 소제목이 없다(C5에서 그 버튼이 숨김이 되면 생긴다). 자비스·소리·마이크의 코드 줄 소제목은 C4.
- 자비스 `open_tab`이 숨은 개발자 도구 탭을 고르면 스위치를 대신 켜지 않고 켜는 곳을 알려 준다(모델에게 돌려주는 글 — `// loc-ignore 도구 결과`, 관리 패널 2단계와 같은 규칙). 무인 촬영 `-settingstab`은 숨은 탭을 로그 한 줄과 함께 건너뛴다(촬영 스크립트가 고급을 보려면 `-uiview advanced`). 글 쏟기의 '기본 보기' 판정은 지금 보기(`!SettingsViewFilter.Advanced`)로.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AdvancedViewSwitch.cs` (+ `.meta`)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs`, `UiRuntimeBootstrap.DebugArgs.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs`
- Modify(도구): `OpenMascotAI_Client/Assets/Resources/Localization/en.json`

런타임 UI라 EditMode 테스트가 없다 — 판정은 이미 테스트된 순수 함수(`SettingLevels.IsShown`·`TryGetPageLevel`·`AdvancedTailStart`, `NavRailMetrics`)를 부르고, 화면은 Task 8의 실빌드 글 쏟기·로그와 Task 9 캡처로 본다.

- [ ] **Step 1: 스위치 줄**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AdvancedViewSwitch.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/AdvancedViewSwitch.cs
// 설정 창 왼쪽 메뉴 맨 아래 '고급 설정 보기' 스위치(스펙 2026-10-16 character-app-ui §4-1) — 관리 패널과 같은 이름·같은 동작. 씬을 고치지 않고 런타임에
// 자비스 탭의 비활성 ToggleTemplate(라벨 + 스위치 — 자비스 행과 같은 모양)을 복제해 NavRail 아래쪽에 붙인다. 자리·높이는 Layout/NavRailMetrics
// (탭 순서 베이커가 같은 상수로 최소 창의 세로 예산을 SelfCheck한다). 레일 폭이 좁아 라벨은 두 줄까지 감긴다(FontSmall 한 줄에 다 들어가지 않는다).
// 누르면 SettingsViewFilter.SetAdvanced — Current에 바로 쓰고 바로 저장한다('바로 저장'은 풍선 도움말로 알린다, 관리 패널과 같음). 다른 길(숨긴 값 알림
// [보기])로 보기가 바뀌면 ViewChanged로 스위치를 맞춘다. 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// 부르는 곳: UiRuntimeBootstrap.Install(SettingsViewFilter.Install 바로 뒤).
// EN: The "Show advanced" switch at the bottom of the settings nav rail — cloned at runtime from the Jarvis tab's toggle template,
//     placed with NavRailMetrics, saves instantly through SettingsViewFilter.SetAdvanced and follows ViewChanged.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>'고급 설정 보기' 스위치 줄 — 메뉴 맨 아래(런타임 생성).</summary>
    public static class AdvancedViewSwitch
    {
        /// <summary>스위치 줄 오브젝트 이름(NavRail 직계 자식).</summary>
        public const string ObjectName = "AdvancedViewSwitch";
        /// <summary>스위치 이름(관리 패널과 같다 — 영어 "Show advanced").</summary>
        public const string Label = "고급 설정 보기";   // loc-key
        /// <summary>풍선 도움말 — '바로 저장'을 알린다(관리 패널은 스위치 밑 글씨 대신 같은 풍선을 쓴다).</summary>
        public const string Tip = "세부 조정·개발자 도구 같은 고급 항목을 보이거나 숨겨요. 누르면 바로 저장돼요.";   // loc-key

        // 줄 안 배치(px) — 레일 폭(176 − 좌우 여백 8 × 2 = 160)에 라벨과 스위치(56)를 함께 둔다. 템플릿은 카드 폭(686)용이라 여백을 줄인다.
        const float LabelLeft = 8f;
        const float SwitchRight = 6f;
        const float SwitchWidth = 56f;
        const float Gap = 6f;
        const float LabelMinSize = 12f;

        /// <summary>
        /// 스위치 줄을 만들고 배선한다(멱등 — 이미 있으면 그 Toggle). 자비스 탭 템플릿이나 NavRail이 없으면 경고 한 줄과 null(보기는 저장값 그대로).
        /// </summary>
        public static Toggle Install(RectTransform settingRt)
        {
            var rail = settingRt != null ? settingRt.Find("NavRail") as RectTransform : null;
            var template = settingRt != null
                ? settingRt.Find("ContentArea/Jarvis/Viewport/Content/Card/" + JarvisTabNames.ToggleTemplate) as RectTransform
                : null;
            if (rail == null || template == null)
            {
                Debug.LogWarning("[SettingsView] '고급 설정 보기' 스위치를 만들 수 없음 — NavRail " + (rail != null) + ", 자비스 ToggleTemplate " + (template != null));
                return null;
            }
            var existing = rail.Find(ObjectName);
            if (existing != null) return existing.GetComponent<Toggle>();

            var go = Object.Instantiate(template.gameObject, rail, false);   // 템플릿이 비활성이라 복제본도 비활성 — 배선을 마친 뒤 켠다
            go.name = ObjectName;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, NavRailMetrics.SwitchBottomInset);
            rt.sizeDelta = new Vector2(-2f * NavRailMetrics.SideInset, NavRailMetrics.SwitchHeight);

            var label = rt.Find(JarvisTabNames.Label)?.GetComponent<TMP_Text>();
            if (label != null)
            {
                var lrt = label.rectTransform;
                lrt.anchoredPosition = new Vector2(LabelLeft, 0f);
                lrt.sizeDelta = new Vector2(-(LabelLeft + Gap + SwitchWidth + SwitchRight), NavRailMetrics.SwitchHeight - 4f);
                label.text = Loc.T(Label);
                label.fontSize = UiTheme.FontSmall;
                label.enableAutoSizing = true;
                label.fontSizeMin = LabelMinSize;
                label.fontSizeMax = UiTheme.FontSmall;
                label.textWrappingMode = TextWrappingModes.Normal;
                label.overflowMode = TextOverflowModes.Overflow;
                label.raycastTarget = false;
            }
            var track = rt.Find("SwitchTrack") as RectTransform;
            if (track != null) track.anchoredPosition = new Vector2(-SwitchRight, 0f);

            var toggle = go.GetComponent<Toggle>();
            if (toggle == null)
            {
                Debug.LogWarning("[SettingsView] '고급 설정 보기' 템플릿에 Toggle 없음 — 스위치 생략");
                Object.Destroy(go);
                return null;
            }
            toggle.onValueChanged = new Toggle.ToggleEvent();   // 템플릿에 남은 영속 호출을 버린다(가이드 버튼과 같은 방식)
            toggle.SetIsOnWithoutNotify(SettingsViewFilter.Advanced);
            toggle.onValueChanged.AddListener(SettingsViewFilter.SetAdvanced);
            SettingsViewFilter.ViewChanged += on => { if (toggle != null && toggle.isOn != on) toggle.SetIsOnWithoutNotify(on); };
            go.SetActive(true);   // ToggleSwitchVisual이 OnEnable에서 노브를 지금 상태로 맞추고 onValueChanged를 다시 구독한다
            HoverHint.Attach(rt, settingRt, Loc.T(Tip));
            Debug.Log("[SettingsView] '고급 설정 보기' 스위치 설치 — " + (toggle.isOn ? "켜짐" : "꺼짐"));
            return toggle;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AdvancedViewSwitch.cs.meta`

```text
fileFormatVersion: 2
guid: 6a253f871d2f433f8d8849f0f0453041
```

- [ ] **Step 2: 저장값으로 거르기 — `SettingsViewFilter`**

C1의 `Active`(인자가 있을 때만 거름)를 없애고, 보기 = 세션 값(`-uiview` 실행에서 스위치를 누른 값) → `-uiview` → 저장값 순서로 정한다. `Install`은 이제 설정 창 루트와 컨트롤러를 받는다(끄면서 숨은 탭에서 캐릭터 탭으로 옮길 때). 씬을 다시 읽으면(재시작·설정 초기화) `Install`이 `ViewChanged` 구독을 비운다 — 파괴된 옛 스위치·알림 줄이 남지 않게.

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs` — 머리 주석·상태(저장값으로 보기, `ViewChanged`)·`Install`·`SetAdvanced`·`IsTabHidden`:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
// 설정 창 기본·고급 보기 거르기(스펙 2026-10-16 character-app-ui §4-1·§4-3·§4-4) — 단계 표(Settings/SettingLevels)의 씬 대상을 ContentArea/<페이지>/
// Viewport/Content 아래에서 찾아 표지(SettingLevelTag)를 런타임에 달고(씬은 그대로), 코드로 만드는 줄은 만든 코드가 TagCodeRow로 Id를 넘긴다.
// 카드의 단계는 안의 줄들에서 저절로 나온다 — 카드 통째 줄("카드")이면 그 단계, 아니면 표에 적힌 행 단계 가운데 가장 잘 보이는 것(모두 고급이면
// 고급 카드). 카드와 단계가 같은 행에는 표지를 달지 않는다(그 행의 켜고 끄기는 원래 코드 몫 — 안티앨리어싱 모드별 세부·최대 프레임 줄).
// 보기는 저장값 settings.json misc.showAdvanced('고급 설정 보기' — 메뉴 맨 아래 스위치 AdvancedViewSwitch가 SetAdvanced로 바꾸고 바로 저장, 처음엔
// 꺼짐)를 따른다(C2부터). 검사·촬영용 명령행 -uiview simple|advanced가 있으면 그 실행에서만 그 보기를 쓰고 저장하지 않는다(스위치로 바꿔도 저장 안 함).
// 고급 전용 탭(개발자 도구 — SettingLevels 페이지 통째 단계)은 고급이 꺼져 있으면 탭 버튼과 그 앞 구분선을 숨기고, 그 탭을 보던 중에 끄면 캐릭터
// 탭으로 옮긴다(스펙 §2-2). 행 순서를 정한 기본 카드(SettingsLayoutSpec)의 맨 아래 고급 줄 앞에는 "고급" 소제목 줄(AdvancedHeaderName)을 끼운다.
// 기동 자가 점검(SettingsLayoutCheck)이 MissingTargets를, 글 쏟기(-uitextdump, GUI/Localize/UiTextDump)가 UnclassifiedRows를 쓴다. 메인스레드 전용.
// EN: Settings view filter — tags scene targets from SettingLevels at runtime (scene untouched) and code rows via TagCodeRow; a card's
//     level comes from its rows. Follows the saved "Show advanced" value (or -uiview for one run), hides the advanced-only tab button
//     and inserts the "Advanced" sub-heading above the advanced tail of basic cards.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>설정 창 기본·고급 보기 — 표지 달기·적용·대조·'고급 설정 보기' 바꾸기(스펙 §4-1·§4-3·§4-4).</summary>
    public static class SettingsViewFilter
    {
        const string HeaderName = "CardHeader";
        /// <summary>메뉴 구분선 이름 앞붙이 — Editor/SettingTabOrderBaker가 굽는 이름과 같다.</summary>
        const string DividerPrefix = "Divider_";
        /// <summary>기본 카드의 맨 아래 고급 줄 앞에 끼우는 "고급" 소제목 줄 이름(런타임 예약 앞붙이 — 기동 자가 점검·표지 없는 줄 찾기가 건너뛴다).</summary>
        public const string AdvancedHeaderName = SettingLevels.RuntimeRowPrefix + "Advanced";
        /// <summary>그 소제목 줄 높이(px) — 자비스 탭 소구역 제목(SubHeader)과 같다.</summary>
        const float AdvancedHeaderHeight = 34f;
        /// <summary>소제목 글자 왼쪽 여백(px) — 카드 행 라벨과 줄을 맞춘다.</summary>
        const float AdvancedHeaderInset = 16f;

        /// <summary>이번 실행의 보기 지정(-uiview) — simple이면 false, advanced면 true, 없으면 null. 저장하지 않는다.</summary>
        public static readonly bool? ViewOverride = UiDebugArgs.View(Environment.GetCommandLineArgs());

        static bool? s_sessionView;  // -uiview 실행에서 스위치로 바꾼 보기(저장하지 않는다) — 없으면 null

        /// <summary>고급 항목을 보이는가 — -uiview 실행이면 그 지정(스위치로 바꾼 값), 아니면 저장값 misc.showAdvanced(처음엔 꺼짐).</summary>
        public static bool Advanced => s_sessionView ?? ViewOverride ?? (SettingsService.Current != null && SettingsService.Current.misc.showAdvanced);

        /// <summary>'고급 설정 보기'가 바뀐 뒤(SetAdvanced) 알린다 — 메뉴 아래 스위치·숨긴 값 알림이 받는다. 씬을 다시 읽으면(Install) 비운다.</summary>
        public static event Action<bool> ViewChanged;

        static Transform s_root;     // 설정 창 루트(SettingPanel) — Install이 정한다
        static SettingController s_ctrl;   // 숨은 탭을 보던 중에 끄면 캐릭터 탭으로 옮길 때 쓴다
        static bool s_installed;     // 이 씬에서 Install을 마쳤는가 — 뒤에 만든 코드 줄은 바로 적용한다

        /// <summary>
        /// 기동 때 한 번(UiRuntimeBootstrap.Install 끝) — 씬 줄에 표지를 달고, "고급" 소제목을 끼우고, 저장값(또는 -uiview)으로 보기를 적용한다.
        /// 개발 빌드는 표지 없는 줄을 경고 한 줄로. 코드 줄은 이보다 먼저(탭 컨트롤러 Bind) TagCodeRow로 표지가 달려 있다.
        /// </summary>
        public static void Install(Transform settingRt, SettingController ctrl)
        {
            s_root = settingRt;
            s_ctrl = ctrl;
            s_installed = settingRt != null;
            ViewChanged = null;   // 씬을 다시 읽었다(재시작·설정 초기화) — 파괴된 옛 스위치·알림 줄의 구독을 버린다
            if (settingRt == null) return;
            foreach (var page in SettingLevels.RowPages)
            {
                var content = ContentOf(settingRt, page);
                if (content != null) TagPage(page, content);
            }
            int headers = InsertAdvancedHeaders(settingRt);
            Apply();
            if (Debug.isDebugBuild)
            {
                var loose = UnclassifiedRows(settingRt, null);
                if (loose.Count > 0)
                    Debug.LogWarning("[SettingsView] 단계 표지가 없는 설정 줄 " + loose.Count + "개 — Settings/SettingLevels에 더한다: " + string.Join(", ", loose));
            }
            Debug.Log("[SettingsView] 설치 — " + ViewSource() + " · \"고급\" 소제목 " + headers + "곳");
        }

        /// <summary>보기의 출처(로그용) — -uiview 지정 또는 저장값.</summary>
        static string ViewSource()
            => ViewOverride.HasValue ? (ViewOverride.Value ? "-uiview advanced" : "-uiview simple")
                                     : (Advanced ? "고급 켜짐(저장값)" : "고급 꺼짐(저장값)");   // loc-ignore 로그 전용(설치 줄)

        /// <summary>
        /// '고급 설정 보기'를 켜거나 끈다(메뉴 맨 아래 스위치·숨긴 값 알림 [보기]) — 트레이 토글과 같은 길로 Current에 바로 쓰고 바로 저장한다
        /// ([확인]·[취소]는 SettingsService.CarryOverExternalFields가 이월해 덮어쓰지 않는다). -uiview 실행에서는 저장하지 않고 그 실행에서만 바꾼다.
        /// 보기를 다시 적용하고, 끄는데 지금 고급 전용 탭을 보고 있으면 캐릭터 탭으로 옮긴 뒤(스펙 §2-2) ViewChanged를 알린다. 같은 값이면 아무것도 안 한다.
        /// </summary>
        public static void SetAdvanced(bool on)
        {
            if (on == Advanced) return;
            if (ViewOverride.HasValue) s_sessionView = on;
            else
            {
                SettingsService.EnsureInitialized();
                SettingsService.Current.misc.showAdvanced = on;
                SettingsService.Save();
            }
            Debug.Log("[SettingsView] 고급 설정 보기 → " + (on ? "켬" : "끔") + (ViewOverride.HasValue ? " (-uiview 실행 — 저장 안 함)" : " (저장)"));
            Apply();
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

        /// <summary>
        /// 코드로 만든 줄에 표지를 단다(만든 코드가 SettingLevels.Ids의 Id로 부른다). 표에 없는 Id면 표지를 달지 않고 개발 빌드에서 경고한다 —
        /// 표지 없는 줄로 남아 글 쏟기에서 실패로 센다. Install 뒤에 만든 줄이면 바로 지금 보기를 적용한다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs` — `Apply` — 늘 적용, 고급 전용 탭 버튼·"고급" 소제목·`RowOf`:

바꾸기 전:
```csharp
            if (s_installed && Active) tag.ApplyView(SettingLevels.IsShown(entry.Level, Advanced));
        }

        /// <summary>지금 보기를 모든 표지에 적용한다(거르는 중일 때만 — 아니면 아무것도 하지 않는다).</summary>
        public static void Apply()
        {
            if (!Active || s_root == null) return;
            foreach (var tag in s_root.GetComponentsInChildren<SettingLevelTag>(true))
                tag.ApplyView(SettingLevels.IsShown(tag.Level, Advanced));
```
바꾼 뒤:
```csharp
            if (s_installed) tag.ApplyView(SettingLevels.IsShown(entry.Level, Advanced));
        }

        /// <summary>지금 보기를 모든 표지와 고급 전용 탭 버튼에 적용한다(Install 전이면 아무것도 하지 않는다).</summary>
        public static void Apply()
        {
            if (s_root == null) return;
            bool advanced = Advanced;
            foreach (var tag in s_root.GetComponentsInChildren<SettingLevelTag>(true))
                tag.ApplyView(SettingLevels.IsShown(tag.Level, advanced));
            ApplyTabButtons();
        }

        /// <summary>
        /// 고급 전용 탭(페이지 통째 단계가 지금 보기에서 숨는 탭 — 개발자 도구)의 메뉴 버튼과 그 바로 앞 구분선을 숨기거나 되살린다(SetActive만 —
        /// 투명 창 알파 0 프레임 금지). 메뉴는 세로 레이아웃이라 숨긴 자리는 저절로 당겨진다. 버튼 i ↔ 탭 i(SettingTabOrderBaker가 같은 순서로 굽는다).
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
        }

        /// <summary>탭 자리의 페이지 이름 — PanelManager.Tabs(SettingTabOrderBaker가 TabsEnum 순서로 굽는다). 없거나 범위 밖이면 null.</summary>
        static string PageOfTab(int tabIndex)
        {
            var tabs = GameManager.Instance != null && GameManager.Instance.PanelManager != null ? GameManager.Instance.PanelManager.Tabs : null;
            if (tabs == null || tabIndex < 0 || tabIndex >= tabs.Count || tabs[tabIndex] == null) return null;
            return tabs[tabIndex].name;
        }

        /// <summary>
        /// 행 순서를 정한 기본 카드(SettingsLayoutSpec.Rows)의 맨 아래 고급 줄 앞에 "고급" 소제목 줄을 끼운다(스펙 §4-3, 멱등 — 이미 있으면 그대로).
        /// 자리는 단계 표의 행 단계로 정한다(SettingLevels.AdvancedTailStart — 고급 줄이 맨 아래에 모여 있고 앞에 기본 줄이 있을 때만). 소제목 줄은 고급
        /// 표지를 달아 고급이 꺼지면 함께 숨는다. 끼운 수를 돌려준다.
        /// </summary>
        static int InsertAdvancedHeaders(Transform settingRt)
        {
            int inserted = 0;
            foreach (var page in SettingsLayoutSpec.PageIds)
            {
                var content = ContentOf(settingRt, page);
                if (content == null) continue;
                foreach (var spec in SettingsLayoutSpec.CardsOf(page))
                {
                    int start = SettingLevels.AdvancedTailStart(SettingLevels.SpecRowLevels(page, spec));
                    if (start <= 0) continue;
                    var card = content.Find(spec.Id);
                    var firstAdvanced = card != null ? card.Find(spec.Rows[start]) : null;
                    if (firstAdvanced == null) continue;
                    var header = card.Find(AdvancedHeaderName) ?? CreateAdvancedHeader(card);
                    if (header == null) continue;
                    int at = firstAdvanced.GetSiblingIndex();   // 첫 고급 줄 바로 앞 — 앞에서 빼면 그 줄 자리가 하나 당겨진다
                    header.SetSiblingIndex(header.GetSiblingIndex() < at ? at - 1 : at);
                    SettingLevelTag.Attach(header.gameObject, page + "/" + spec.Id + "/" + AdvancedHeaderName, SettingLevel.Advanced);
                    inserted++;
                }
            }
            return inserted;
        }

        /// <summary>
        /// "고급" 소제목 줄 하나를 카드 끝에 만든다 — 자비스 탭 소구역 제목(SubHeader)과 같은 모양(34px, 회색 굵은 본문 크기). 글꼴은 카드 머리에서 빌린다
        /// (런타임 TMP 기본 글꼴에는 한글이 없다). 카드의 세로 레이아웃이 폭을 정하고 높이는 sizeDelta(카드 VLG childControlHeight=0)와 LayoutElement가 정한다.
        /// </summary>
        static Transform CreateAdvancedHeader(Transform card)
        {
            var source = card.Find(HeaderName) != null ? card.Find(HeaderName).GetComponent<TMP_Text>() : null;
            if (source == null || source.font == null) return null;
            var go = new GameObject(AdvancedHeaderName, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(card, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, AdvancedHeaderHeight);
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = AdvancedHeaderHeight;
            le.preferredHeight = AdvancedHeaderHeight;

            var labelGo = new GameObject("Label", typeof(RectTransform));
            var lrt = (RectTransform)labelGo.transform;
            lrt.SetParent(rt, false);
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(AdvancedHeaderInset, 0f);
            lrt.offsetMax = new Vector2(-AdvancedHeaderInset, 0f);
            var tmp = labelGo.AddComponent<TextMeshProUGUI>();
            tmp.font = source.font;
            tmp.fontSharedMaterial = source.fontSharedMaterial;
            tmp.text = Loc.T("고급");
            tmp.fontSize = OpenMascotAI.Layout.UiTheme.FontBody;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = OpenMascotAI.Layout.UiTheme.TextSecondary;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            return rt;
        }

        /// <summary>
        /// 단계 표 줄의 화면 줄 — 씬 줄은 대상("카드/행"·"카드/행/자식"·카드 통째), 코드 줄은 그 Id의 표지가 달린 첫 줄. 숨긴 값 알림 [보기]가 첫 칸으로
        /// 스크롤할 때 쓴다(HiddenValuesNotice). 못 찾으면 null.
        /// </summary>
        public static RectTransform RowOf(SettingLevelEntry entry)
        {
            if (entry == null || s_root == null) return null;
            var content = ContentOf(s_root, entry.Page);
            if (content == null) return null;
            if (entry.IsScene) return Resolve(content, entry.TargetParts) as RectTransform;
            foreach (var tag in content.GetComponentsInChildren<SettingLevelTag>(true))
                if (tag.Id == entry.Id) return tag.transform as RectTransform;
            return null;
```

- [ ] **Step 3: 설치 — 기동 끝에 거르기와 스위치**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — 설치 끝 — 거르기(저장값)와 스위치:

바꾸기 전:
```csharp
            // 설정 줄 단계 표지(스펙 2026-10-16 character-app-ui §4-3) — 모든 설정 줄이 만들어진 뒤. 이 단계는 -uiview가 있을 때만 거른다(없으면 화면 그대로)
            SettingsUi.SettingsViewFilter.Install(ctx.SettingRt);
```
바꾼 뒤:
```csharp
            // 설정 줄 단계 표지·'고급 설정 보기'(스펙 2026-10-16 character-app-ui §4) — 모든 설정 줄이 만들어진 뒤. 저장값(misc.showAdvanced, 처음엔 꺼짐)으로
            // 고급 줄과 고급 전용 탭(개발자 도구)을 거르고, 메뉴 맨 아래에 스위치를 붙인다(-uiview가 있으면 그 실행에서만 그 보기 — 저장 안 함)
            SettingsUi.SettingsViewFilter.Install(ctx.SettingRt, ctx.SettingCtrl);
            SettingsUi.AdvancedViewSwitch.Install(ctx.SettingRt);
```

- [ ] **Step 4: 무인 인자 — `-settingstab`이 숨은 탭을 건너뛴다, 글 쏟기의 기본 보기 판정**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — 머리 주석(숫자가 바뀌었으니 이름을 쓴다):

바꾸기 전:
```csharp
// 뒤에 b를 붙이면 그 탭을 맨 아래로, m이면 가운데로 스크롤("6b"·"6m"·"Etcb"). 항목마다 로그 한 줄
```
바꾼 뒤:
```csharp
// 뒤에 b를 붙이면 그 탭을 맨 아래로, m이면 가운데로 스크롤("5b"·"5m"·"Etcb"). 2026-10 탭 재구성(11탭)으로 숫자가 바뀌었으니 촬영 스크립트는 이름을 쓴다.
// 지금 보기에서 숨은 고급 전용 탭(개발자 도구 — '고급 설정 보기' 꺼짐)은 열지 않고 로그 한 줄로 건너뛴다(-uiview advanced로 찍는다). 항목마다 로그 한 줄
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — `DumpSettingsPage` — 기본 보기 판정은 지금 보기:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
        /// -uitextdump — 지금 보이는 설정 페이지의 글을 "settings/&lt;페이지&gt;"로, 창 틀(메뉴·아래 줄·제목·'고급 설정 보기' 스위치)의 글을 "settings/chrome"으로
        /// 모으고 단계 표지가 없는 줄을 함께 적는다(스펙 2026-10-16 character-app-ui §10-1 나). 고급을 끈 보기(저장값 또는 -uiview simple)에서는 고급 전용 탭
        /// (개발자 도구)을 모으지 않는다 — 기본 화면에 없는 탭이다(메뉴 버튼도 숨는다). 인자가 없으면 아무것도 하지 않는다.
        /// </summary>
        static void DumpSettingsPage(RectTransform settingRt)
        {
            if (!Localize.UiTextDump.Enabled || settingRt == null) return;
            var page = ActivePageName(settingRt);
            if (page == null) return;
            bool simple = !SettingsViewFilter.Advanced;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — `WalkSettingsTabs` — 숨은 탭은 건너뛴다:

바꾸기 전:
```csharp
                { Debug.LogWarning("[DebugArgs] -settingstab 항목을 읽지 못함: " + raw); continue; }
                if (settingCtrl == null) yield break;
```
바꾼 뒤:
```csharp
                { Debug.LogWarning("[DebugArgs] -settingstab 항목을 읽지 못함: " + raw); continue; }
                if (SettingsViewFilter.IsTabHidden((int)TabValues[index]))
                { Debug.Log("[DebugArgs] -settingstab " + entry + " — 고급 전용 탭('고급 설정 보기' 꺼짐) — 건너뜀"); continue; }
                if (settingCtrl == null) yield break;
```

- [ ] **Step 5: 자비스 `open_tab` — 숨은 개발자 도구 탭**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs` — `open_tab` — 숨은 개발자 도구 탭은 열지 않는다:

바꾸기 전:
```csharp
                        if (!TryParseTab(value, out var tab)) return null;
                        // 옛 이름(Password·Reset)은 합친 탭에서 그 카드가 보이게 스크롤한다(잠금 탭 '비밀번호 바꾸기'·일반 탭 맨 아래 '설정 초기화' — 스펙 2026-10-16 §2-4)
```
바꾼 뒤:
```csharp
                        if (!TryParseTab(value, out var tab)) return null;
                        // 고급 전용 탭(개발자 도구)은 '고급 설정 보기'가 꺼져 있으면 열지 않는다 — 스위치를 대신 켜지 않고 켜는 곳을 알려 준다(스펙 2026-10-16 §2-4, 관리 패널 2단계와 같은 규칙)
                        if (SettingsViewFilter.IsTabHidden((int)tab))
                            return "'" + SettingsLayoutSpec.TabDeveloper + "' 탭은 설정 창 메뉴 맨 아래 '" + AdvancedViewSwitch.Label   // loc-ignore 도구 결과(LLM 전용)
                                   + "'를 켜야 보이는 탭이에요 — 대신 켜지 않았어요. 사용자가 직접 켜면 열 수 있어요";   // loc-ignore 도구 결과(LLM 전용)
                        // 옛 이름(Password·Reset)은 합친 탭에서 그 카드가 보이게 스크롤한다(잠금 탭 '비밀번호 바꾸기'·일반 탭 맨 아래 '설정 초기화' — 스펙 2026-10-16 §2-4)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs` — `TryParseTab` 설명:

바꾸기 전:
```csharp
        /// 숨은 개발자 도구 탭은 열지 않는다는 규칙은 탭을 합치는 단계(C2)에서 더한다.
```
바꾼 뒤:
```csharp
        /// 숨은 고급 전용 탭(개발자 도구)을 열지 않는 규칙은 부르는 쪽(open_tab — SettingsViewFilter.IsTabHidden)이 본다.
```

- [ ] **Step 6: 번역 표 — 스위치 이름·풍선 도움말**

```powershell
$env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py missing client
```

Expected: 아래 채움의 `ko` 2개가 `"en": ""`로 나온다(그 밖의 줄이 있으면 멈추고 보고 — "고급"·"보기"는 표에 이미 있다).

채움 `fill_c2_t5_client.json`

```json
[
  {"ko": "고급 설정 보기", "ctx": "", "en": "Show advanced"},
  {"ko": "세부 조정·개발자 도구 같은 고급 항목을 보이거나 숨겨요. 누르면 바로 저장돼요.", "ctx": "", "en": "Shows or hides advanced items such as fine-tuning and developer tools. Saved as soon as you click."}
]
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c2_t5_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: `client: 2개 채움`, `[]`, `OK`, `위반 267건 · 기준치 267건 · 예외 0건 · 새 위반 0 · 고쳐짐 0`, `150 passed, 1 skipped`. (영어 'Show advanced'는 관리 패널 스위치와 같은 말.)

- [ ] **Step 7: 컴파일 확인**

```powershell
. "<스크래치>\c2unity\c2unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingLevelsTests|OpenMascotAI.Settings.Tests.SettingsTabNamesTests", "-testResults", "$Proj\Logs\c2_t5.xml", "-logFile", "$Proj\Logs\c2_t5.log")
Read-TestRun "$Proj\Logs\c2_t5.xml"
Show-CompileErrors "$Proj\Logs\c2_t5.log"
Select-String -Path "$Proj\Logs\c2_t5.log" -Pattern "warning CS" | Where-Object { $_.Line -match "AdvancedViewSwitch|SettingsViewFilter|DebugArgs|JarvisHost.Tools" } | ForEach-Object { $_.Line }
```

Expected: `total=68 passed=68 failed=0`, `error CS` 없음, 고친 파일의 `warning CS` 없음.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AdvancedViewSwitch.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AdvancedViewSwitch.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json
git commit -m "feat(client): '고급 설정 보기' 스위치(메뉴 맨 아래, 바로 저장 — 풍선 도움말)와 저장값으로 거르기(처음엔 꺼짐, -uiview는 그 실행에서만), 끄면 개발자 도구 탭 버튼과 그 앞 구분선을 숨기고 보던 중이면 캐릭터 탭으로, 기본 카드 안 고급 줄 앞 '고급' 소제목(4곳), 자비스 open_tab은 숨은 개발자 도구 탭을 열지 않고 켜는 곳을 알려 준다, -settingstab은 숨은 탭을 건너뛴다 — 스펙 2026-10-16 character-app-ui §2-2·§2-4·§4-1·§4-3, 캐릭터 앱 C2

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 6: 숨긴 값 알림 줄 `HiddenValuesNotice`

스펙 §4-6: 고급이 꺼져 있을 때 그 페이지의 고급 칸 값이 기본값과 다르면 **페이지 맨 아래**(관리 패널과 같은 자리 — '일반' 탭은 '설정 초기화' 앞 간격 줄 바로 위)에 한 줄: "고급 설정에서 바꾼 값이 {N}개 있어요 ({이름, 이름})" + [보기]. [보기]는 스위치를 켜고(바로 저장 — Task 5의 `SetAdvanced`) 첫 바뀐 칸으로 스크롤한 뒤 그 줄의 글자를 1.5초 강조색으로 바꿨다 되돌린다(알파는 건드리지 않는다).
- 판정은 Task 3의 `HiddenValues.Changed(페이지, SettingsService.Active, GraphicsPresetLibrary의 권장 fps)` — 설정 창이 열려 있으면 Draft를 본다(고급을 켜고 바꾼 뒤 끄면 저장 전에도 뜬다).
- 줄은 자비스 탭의 비활성 `RowTemplate`(라벨 + 버튼)을 복제해 페이지 `Viewport/Content`의 직계 자식으로 둔다 — 카드가 아니라 런타임 줄(이름 `ViewRow_HiddenValues`, 기동 자가 점검·표지 없는 줄 찾기 밖). 알림이 있을 수 있는 페이지(단계 표에 알림 이름 있는 고급 줄이 있는 페이지)마다 하나: 캐릭터·그래픽·자비스·서버 연결·일반 — 5곳.
- 다시 세는 때: 그 페이지가 보이는 동안 0.5초마다(편집 중인 Draft를 따라간다)와 `ViewChanged`. 보이고 숨기는 것은 `SetActive`만.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs` (+ `.meta`)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs`
- Modify(도구): `OpenMascotAI_Client/Assets/Resources/Localization/en.json`

- [ ] **Step 1: 알림 줄**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/HiddenValuesNotice.cs
// 숨긴 값 알림 줄(스펙 2026-10-16 character-app-ui §4-6, 공통 설계 §4-3) — '고급 설정 보기'가 꺼져 있을 때 그 페이지의 고급 칸 값이 기본값과 다르면 페이지
// 맨 아래(관리 패널과 같은 자리 — '일반' 탭은 '설정 초기화' 카드 바로 위)에 한 줄: "고급 설정에서 바꾼 값이 {N}개 있어요 ({이름, 이름})" + [보기].
// [보기]는 스위치를 켜고(바로 저장 — SettingsViewFilter.SetAdvanced) 첫 칸으로 스크롤한 뒤 잠깐 강조한다. 판정은 순수 Settings/HiddenValues(비교 대상 =
// [확인]이면 저장될 값 — SettingsService.Active, 화면 품질이 정한 최대 프레임은 GraphicsPresetLibrary의 권장 fps로 뺀다). 줄은 런타임이 끼우는 줄이라 카드가
// 아니다(이름 앞붙이 SettingLevels.RuntimeRowPrefix — 베이커 순서 검사·기동 자가 점검 밖). 컴포넌트는 페이지(ContentArea/<페이지>)에 붙어 그 페이지가 보이는
// 동안만 0.5초마다 다시 센다(편집 중인 Draft를 따라간다). 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// 부르는 곳: UiRuntimeBootstrap.Install(AdvancedViewSwitch 뒤 — InstallAll).
// EN: Hidden-values line at the bottom of a settings page while "Show advanced" is off — counts advanced values that differ from the
//     defaults (Settings/HiddenValues, Draft while editing) and offers [Show], which turns the view on, scrolls to the first such
//     field and flashes it. Lives on the page object; refreshes while the page is visible.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Collections.Generic;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>한 설정 페이지의 숨긴 값 알림 줄 — 페이지 오브젝트에 붙는다.</summary>
    public sealed class HiddenValuesNotice : MonoBehaviour
    {
        /// <summary>알림 줄 오브젝트 이름(페이지 Viewport/Content의 직계 자식 — 카드가 아니다).</summary>
        public const string RowName = SettingLevels.RuntimeRowPrefix + "HiddenValues";
        /// <summary>알림 글 — {0} = 바꾼 값 수, {1} = 쉬운 이름들(관리 패널과 같은 말, 영어 "Changed in advanced settings: {0} ({1})").</summary>
        public const string NoticeFormat = "고급 설정에서 바꾼 값이 {0}개 있어요 ({1})";   // loc-key
        /// <summary>[보기] 버튼 글.</summary>
        public const string ShowLabel = "보기";   // loc-key
        /// <summary>[보기] 풍선 도움말.</summary>
        public const string ShowTip = "'고급 설정 보기'를 켜고 그 칸으로 가요";   // loc-key

        const float RefreshInterval = 0.5f;   // 페이지가 보이는 동안 다시 세는 간격(초)
        const float FlashSeconds = 1.5f;      // [보기] 뒤 첫 칸을 강조하는 시간(초)
        const float RowHeight = 44f;          // 알림 줄 높이(px) — 글이 두 줄까지

        string _page;
        RectTransform _row;
        TMP_Text _text;
        Func<int, int> _suggestedFps;
        float _next;

        /// <summary>
        /// 숨긴 값이 있을 수 있는 페이지마다(단계 표에 알림 이름이 있는 고급 줄이 있는 페이지) 알림 줄을 만든다(멱등). 줄 모양은 자비스 탭의 비활성
        /// RowTemplate(라벨 + 버튼)을 복제한다. 만든 페이지 수를 돌려준다(템플릿이 없으면 0과 경고 한 줄).
        /// </summary>
        public static int InstallAll(RectTransform settingRt)
        {
            var template = settingRt != null
                ? settingRt.Find("ContentArea/Jarvis/Viewport/Content/Card/" + JarvisTabNames.RowTemplate) as RectTransform
                : null;
            if (template == null) { Debug.LogWarning("[SettingsView] 숨긴 값 알림 — 자비스 RowTemplate 없음, 알림 생략"); return 0; }
            var pages = new List<string>();
            foreach (var e in SettingLevels.All)
                if (e.Level == SettingLevel.Advanced && e.NoticeName != null && !pages.Contains(e.Page)) pages.Add(e.Page);
            var lib = GraphicsPresetLibrary.LoadDefault();
            Func<int, int> fps = lib != null ? (Func<int, int>)lib.SuggestedFpsOf : null;
            int made = 0;
            foreach (var page in pages)
            {
                var pageTr = settingRt.Find("ContentArea/" + page);
                var content = pageTr != null ? pageTr.Find("Viewport/Content") : null;
                if (content == null) continue;
                var notice = pageTr.GetComponent<HiddenValuesNotice>() ?? pageTr.gameObject.AddComponent<HiddenValuesNotice>();
                if (notice.Build(page, content, template, settingRt, fps)) made++;
            }
            Debug.Log("[SettingsView] 숨긴 값 알림 줄 " + made + "곳(" + string.Join(", ", pages) + ")");
            return made;
        }

        /// <summary>줄을 만들어 페이지 맨 아래(일반 탭은 '설정 초기화' 간격 줄 바로 위)에 둔다. 이미 있으면 그 줄을 쓴다.</summary>
        bool Build(string page, Transform content, RectTransform template, RectTransform settingRt, Func<int, int> fps)
        {
            _page = page;
            _suggestedFps = fps;
            var existing = content.Find(RowName) as RectTransform;
            _row = existing != null ? existing : (RectTransform)Instantiate(template.gameObject, content, false).transform;   // 템플릿이 비활성이라 복제본도 비활성
            _row.name = RowName;
            _row.SetSiblingIndex(SiblingIndexFor(content, _row));
            var le = _row.GetComponent<LayoutElement>() ?? _row.gameObject.AddComponent<LayoutElement>();
            le.minHeight = RowHeight;
            le.preferredHeight = RowHeight;
            _row.sizeDelta = new Vector2(_row.sizeDelta.x, RowHeight);

            _text = _row.Find(JarvisTabNames.Label)?.GetComponent<TMP_Text>();
            if (_text != null)
            {
                _text.color = UiTheme.TextSecondary;
                _text.fontSize = UiTheme.FontMedium;
                _text.textWrappingMode = TextWrappingModes.Normal;
                _text.overflowMode = TextOverflowModes.Ellipsis;
                _text.raycastTarget = false;
            }
            var button = _row.Find(JarvisTabNames.Button)?.GetComponent<Button>();
            if (button == null || _text == null) { Debug.LogWarning("[SettingsView] 숨긴 값 알림 줄 결손 — " + page); return false; }
            var buttonLabel = button.GetComponentInChildren<TMP_Text>(true);
            if (buttonLabel != null) { buttonLabel.text = Loc.T(ShowLabel); buttonLabel.color = UiTheme.TextPrimary; }
            button.onClick = new Button.ButtonClickedEvent();   // 템플릿에 남은 영속 호출을 버린다
            button.onClick.AddListener(OnShow);
            HoverHint.Attach((RectTransform)button.transform, settingRt, Loc.T(ShowTip));
            SettingsViewFilter.ViewChanged += _ => Refresh();
            Refresh();
            return true;
        }

        /// <summary>줄 자리 — '설정 초기화' 간격 줄(또는 카드) 바로 앞, 그런 카드가 없는 페이지는 마지막 카드 바로 뒤(줄 자신은 세지 않는다).</summary>
        static int SiblingIndexFor(Transform content, Transform self)
        {
            var anchor = content.Find(SettingsLayoutSpec.ResetGapName) ?? content.Find(SettingsLayoutSpec.ResetCardId);
            if (anchor != null)
            {
                int at = anchor.GetSiblingIndex();
                return self.GetSiblingIndex() < at ? at - 1 : at;
            }
            int last = -1;
            foreach (Transform child in content)
                if (child != self && child.Find("CardHeader") != null) last = child.GetSiblingIndex();
            int index = last + 1;
            return self.GetSiblingIndex() <= last ? index - 1 : index;
        }

        /// <summary>페이지가 다시 보이면 바로 센다.</summary>
        void OnEnable() => _next = 0f;

        /// <summary>페이지가 보이는 동안 RefreshInterval마다 다시 센다(편집 중인 Draft를 따라간다).</summary>
        void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + RefreshInterval;
            Refresh();
        }

        /// <summary>
        /// 고급이 꺼져 있고 바꾼 값이 있으면 줄을 보이고 글을 맞춘다, 아니면 숨긴다. 이름은 번역(Loc.T — SettingLevels의 // loc-key 원문)해 ", "로 잇는다.
        /// </summary>
        public void Refresh()
        {
            if (_row == null) return;
            string text = null;
            if (!SettingsViewFilter.Advanced && SettingsService.Active != null)
            {
                var changed = HiddenValues.Changed(_page, SettingsService.Active, _suggestedFps);
                if (changed.Count > 0)
                {
                    var names = HiddenValues.NoticeNames(changed);
                    var shown = new string[names.Count];
                    for (int i = 0; i < names.Count; i++) shown[i] = Loc.T(names[i]);
                    text = Loc.F(NoticeFormat, changed.Count, string.Join(", ", shown));
                }
            }
            bool show = text != null;
            if (show && _text != null && _text.text != text) _text.text = text;
            if (_row.gameObject.activeSelf != show) _row.gameObject.SetActive(show);
        }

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
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs.meta`

```text
fileFormatVersion: 2
guid: 1dae18365ebb4b9d96a3910246007dd3
```

- [ ] **Step 2: 설치 — 스위치 뒤에**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — 스위치 뒤에 숨긴 값 알림:

바꾸기 전:
```csharp
            SettingsUi.AdvancedViewSwitch.Install(ctx.SettingRt);
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
```
바꾼 뒤:
```csharp
            SettingsUi.AdvancedViewSwitch.Install(ctx.SettingRt);
            // 숨긴 값 알림(스펙 §4-6) — 고급이 꺼져 있을 때 고급 칸 값이 기본값과 다르면 그 페이지 맨 아래에 한 줄 + [보기]
            SettingsUi.HiddenValuesNotice.InstallAll(ctx.SettingRt);
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
```

- [ ] **Step 3: 번역 표 — 알림 글·[보기] 풍선 도움말**

```powershell
$env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py missing client
```

Expected: 아래 채움의 `ko` 2개가 `"en": ""`로 나온다("보기"는 표에 이미 있다 — 'Show').

채움 `fill_c2_t6_client.json`

```json
[
  {"ko": "'고급 설정 보기'를 켜고 그 칸으로 가요", "ctx": "", "en": "Turns on 'Show advanced' and goes to that field"},
  {"ko": "고급 설정에서 바꾼 값이 {0}개 있어요 ({1})", "ctx": "", "en": "Changed in advanced settings: {0} ({1})"}
]
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c2_t6_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: `client: 2개 채움`, `[]`, `OK`, `위반 267건 · 기준치 267건 · 예외 0건 · 새 위반 0 · 고쳐짐 0`, `150 passed, 1 skipped`. (영어는 관리 패널의 같은 알림 'Changed in advanced settings: {0} ({1})'·[보기] 확인 'Turns on 'Show advanced' and goes to that field'와 같은 말.)

- [ ] **Step 4: 컴파일 확인**

```powershell
. "<스크래치>\c2unity\c2unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.HiddenValuesTests", "-testResults", "$Proj\Logs\c2_t6.xml", "-logFile", "$Proj\Logs\c2_t6.log")
Read-TestRun "$Proj\Logs\c2_t6.xml"
Show-CompileErrors "$Proj\Logs\c2_t6.log"
Select-String -Path "$Proj\Logs\c2_t6.log" -Pattern "warning CS" | Where-Object { $_.Line -match "HiddenValuesNotice" } | ForEach-Object { $_.Line }
```

Expected: `total=14 passed=14 failed=0`, `error CS` 없음, `HiddenValuesNotice`의 `warning CS` 없음.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json
git commit -m "feat(client): 숨긴 값 알림 줄 — 고급이 꺼져 있을 때 페이지의 고급 칸이 기본값과 다르면 페이지 맨 아래(일반 탭은 설정 초기화 위)에 '고급 설정에서 바꾼 값이 N개 있어요 (이름)' + [보기](스위치를 켜고 첫 칸으로 스크롤해 잠깐 강조), Draft를 따라 0.5초마다 다시 센다, 5개 페이지 — 스펙 2026-10-16 character-app-ui §4-6, 캐릭터 앱 C2

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 7: 옛 베이커 머리에 재실행 금지, `CLAUDE.md` 6번

스펙 §2-5: 탭 재구성 뒤에 옛 행 베이커·탭 베이커를 다시 돌리면 옛 탭 번호·없어진 페이지·옛 글자를 전제로 씬을 되돌린다. 머리 주석 첫 줄 바로 아래에 두 줄을 더해 다음 사람이 알게 한다(동작은 그대로 — 주석만). 스펙 §2-5가 돌려도 된다고 한 것(`SettingsLayoutBaker`·`SettingTabOrderBaker`·외관 베이커)은 빼고, 외관 베이커 `ControlSkinBaker`에는 다시 돌린 뒤 할 일을 적는다('설정 초기화' 카드의 위험색을 기본 글자색으로 되돌릴 수 있다). `OpenMascotAI_Client/CLAUDE.md` 6번의 '디버그 탭'은 새 이름으로(사용자 승인 — 스펙 §13).

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/` 아래 22개(아래 편집마다 경로)
- Modify: `OpenMascotAI_Client/CLAUDE.md`

- [ ] **Step 1: 옛 베이커 21개 — 재실행 금지 두 줄**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/StartupRowBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/QuietHotkeyUiBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SpeakLevelRowBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/RealTalkLookupRowBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/RestoreLastStateRowBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/ServerFeatureUiBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsWordingBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/CaptureMonitorRowBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/JarvisTabBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Editor/JarvisTabBaker.cs
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/JarvisTabBaker.cs
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SoundTabBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Editor/SoundTabBaker.cs
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/SoundTabBaker.cs
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/UpdateTabBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Editor/UpdateTabBaker.cs
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/UpdateTabBaker.cs
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/DebugTabBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Editor/DebugTabBaker.cs
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/DebugTabBaker.cs
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/ResetTabBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Editor/ResetTabBaker.cs
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/ResetTabBaker.cs
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/VoiceTabBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Editor/VoiceTabBaker.cs
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/VoiceTabBaker.cs
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsSaveUiBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Editor/SettingsSaveUiBaker.cs
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/SettingsSaveUiBaker.cs
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/CharacterUiBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Editor/CharacterUiBaker.cs — CharacterUiBaker의 본체(진입점·조립 헬퍼) 조각(partial).
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/CharacterUiBaker.cs — CharacterUiBaker의 본체(진입점·조립 헬퍼) 조각(partial).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/WindowScaleRowBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Editor/WindowScaleRowBaker.cs
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/WindowScaleRowBaker.cs
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/LanguageRowBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Editor/LanguageRowBaker.cs
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/LanguageRowBaker.cs
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/TargetMonitorRowBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Editor/TargetMonitorRowBaker.cs
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/TargetMonitorRowBaker.cs
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/ServerGpuCardBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Editor/ServerGpuCardBaker.cs
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/ServerGpuCardBaker.cs
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/NewConversationCardBaker.cs` — 머리 주석 — 재실행 금지 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Editor/NewConversationCardBaker.cs
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/NewConversationCardBaker.cs
```

- [ ] **Step 2: 외관 베이커 — 다시 돌렸을 때 할 일**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/ControlSkinBaker.cs` — 머리 주석 — 탭 재구성 뒤에 이 베이커를 돌렸을 때 할 일 두 줄:

바꾸기 전:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Editor/ControlSkinBaker.cs
```
바꾼 뒤:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-5) 뒤에 이 베이커를 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다 —
//    외관을 맞추며 '설정 초기화' 빨간 카드의 위험색 글자를 밝은 기본 글자로 되돌릴 수 있다.
// Editor/ControlSkinBaker.cs
```

- [ ] **Step 3: `CLAUDE.md` 6번**

편집 `OpenMascotAI_Client/CLAUDE.md` — 6번 — 개발자 도구 탭:

바꾸기 전:
```markdown
6. 성능 변경은 디버그 탭 측정 모드("측정 시작" → 60초 유휴 CPU/프레임/GC, startup·load 단계 타임라인, capture 분해 → "측정 결과 복사")로 전후 수치를 남긴다.
```
바꾼 뒤:
```markdown
6. 성능 변경은 개발자 도구 탭(설정 창 메뉴 맨 아래 '고급 설정 보기'를 켜야 보임 — 옛 디버그 탭) 측정 모드("측정 시작" → 60초 유휴 CPU/프레임/GC, startup·load 단계 타임라인, capture 분해 → "측정 결과 복사")로 전후 수치를 남긴다.
```

- [ ] **Step 4: 확인**

```powershell
(Get-ChildItem OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor -Filter *.cs | Select-String -Encoding UTF8 -Pattern "탭 재구성\(캐릭터 앱 C2 — 11탭·카드 옮기기" -List).Count
git diff --stat -- OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor OpenMascotAI_Client/CLAUDE.md
```

Expected: `21`(재실행 금지 두 줄을 단 베이커 수 — `ControlSkinBaker`의 두 줄은 다른 글이라 세지 않는다), `git diff --stat`에 23개 파일(베이커 22 + `CLAUDE.md`), 베이커마다 `+2`, `CLAUDE.md`는 `+1 -1`. 주석만 바뀌어 컴파일 확인은 Task 8의 전체 실행이 맡는다.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/StartupRowBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/QuietHotkeyUiBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SpeakLevelRowBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/RealTalkLookupRowBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/RestoreLastStateRowBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/ServerFeatureUiBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsWordingBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/CaptureMonitorRowBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/JarvisTabBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SoundTabBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/UpdateTabBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/DebugTabBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/ResetTabBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/VoiceTabBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsSaveUiBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/CharacterUiBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/WindowScaleRowBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/LanguageRowBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/TargetMonitorRowBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/ServerGpuCardBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/NewConversationCardBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/ControlSkinBaker.cs OpenMascotAI_Client/CLAUDE.md
git commit -m "docs(client): 옛 행·탭 베이커 21개 머리에 2026-10 탭 재구성 뒤 재실행 금지(돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker 다시), ControlSkinBaker에 다시 돌린 뒤 할 일, CLAUDE.md 6번 디버그 탭 → 개발자 도구 탭('고급 설정 보기'를 켜야 보임) — 스펙 2026-10-16 character-app-ui §2-5·§13, 캐릭터 앱 C2

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 8: 전체 확인 — EditMode 전체·게이트·관리 패널 테스트·Win64 빌드·실빌드에서 11탭·스위치·거르기·알림

**Files:** (코드 변경 없음 — 실패가 나오면 고친 커밋을 그 Task의 꼴로 더하고 이 Task를 다시 돈다. 결과 파일·캡처는 스크래치에만)

- [ ] **Step 1: EditMode 전체(스크래치 사본)**

```powershell
. "<스크래치>\c2unity\c2unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c2_full.xml", "-logFile", "$Proj\Logs\c2_full.log")
Read-TestRun "$Proj\Logs\c2_full.xml"
Show-CompileErrors "$Proj\Logs\c2_full.log"
```

Expected: `total=B+48`(C1 끝이 3306이면 3354), `failed=1`(Task 0과 같은 `OrtUnityEnvTest.GetOrtLibPathExists`만), `error CS` 없음.

- [ ] **Step 2: 스크립트 게이트·번역 표·관리 패널 테스트**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py missing web
& $PY scripts/ui/check_client_copy.py
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
```

Expected: `150 passed, 1 skipped`; `[]`; `[]`; `위반 267건 · 기준치 267건 · 예외 0건 · 새 위반 0 · 고쳐짐 0`; 관리 패널 정적 테스트 Task 0과 같은 수 모두 통과.

- [ ] **Step 3: Win64 빌드(스크래치 사본 → 스크래치 빌드 폴더)**

빌드 출력도 짧은 정션으로(IL2CPP 산출물 경로 260자). 확인용 빌드의 제품 이름은 `Sync-Scratch`가 사본에서만 `OpenMascotAI C2 Check`로 바꿔 둔다(PlayerPrefs·LocalLow를 사용자 앱과 함께 쓰지 않게, exe 이름은 그대로 `OpenMascotAI.exe`).

```powershell
. "<스크래치>\c2unity\c2unity.ps1"
New-Item -ItemType Directory -Force "<스크래치>\c2build" | Out-Null
if (-not (Test-Path "$env:TEMP\omac2b")) { cmd /c mklink /J "$env:TEMP\omac2b" "<스크래치>\c2build" }
Sync-Scratch
Select-String -Path "$Proj\ProjectSettings\ProjectSettings.asset" -Pattern "^  productName:"
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$Tmp\omac2b", "-logFile", "$Proj\Logs\c2_build.log") -TimeoutMin 60
Select-String -Path "$Proj\Logs\c2_build.log" -Pattern "\[PlayerBuild\]"
Show-CompileErrors "$Proj\Logs\c2_build.log"
```

Expected: `productName: OpenMascotAI C2 Check`, `[PlayerBuild] Succeeded errors=0 …`, `error CS` 없음. 빌드 폴더 `<스크래치>\c2build`에 `OpenMascotAI.exe`가 있다(사용자 `Builds/`와 따로).

- [ ] **Step 4: 확인 도구(스크래치)**

`<스크래치>\c2run.py`를 아래 내용으로 만든다(Write — 커밋하지 않는다). 빌드 폴더 exe 옆에 확인용 `settings.json`(서버 주소 비움 — 서버가 꺼져 있으면 시작 화면이 30초 뒤 스스로 넘어간다, 자비스·업데이트 확인 끔, '고급 설정 보기' 저장값 `--advanced`, 칸 하나씩 `--set`)을 쓰고 인자를 주어 띄운 뒤, 로그의 `shown rect=` 줄마다 그 사각형을 캡처하고(`--shots`), 기대한 줄 수를 보면 끈다. 화면을 누르거나 글을 치지 않는다.

```python
# c2run.py — 캐릭터 앱 C2 실빌드 확인·'후' 캡처(스크래치 전용, 커밋하지 않는다).
# 스크래치 빌드 폴더의 exe 옆에 확인용 settings.json을 쓰고(서버 주소 비움·자비스·업데이트 확인 끔, '고급 설정 보기' 저장값은 --advanced, 칸 하나씩 --set —
# 사용자 설정은 건드리지 않는다), 인자를 주어 띄운 뒤 로그의 "[DebugArgs] … shown rect=x0,y0,x1,y1" 줄마다 그 사각형을 캡처한다(--shots).
# 끝나는 조건: 기대한 "shown" 줄 수(--expect)를 다 보거나 --seconds가 지나면 프로세스를 끈다. 마지막에 확인할 로그 줄을 요약한다.
# 사용: python c2run.py <빌드 폴더> <출력 폴더> <이름> [--lang ko|en] [--advanced] [--set 경로=JSON값 …] [--expect N] [--seconds S] [--shots] -- <앱 인자…>
#   예: --set server.port=s:4000 --set character.idleRandomMax=0.5   (값은 JSON, 글은 앞에 s: — PowerShell이 따옴표를 먹지 않게)
import argparse
import json
import os
import re
import subprocess
import sys
import time

SHOWN = re.compile(r"\[DebugArgs\] (-\w+)(?: (\S+))? shown rect=(-?\d+),(-?\d+),(-?\d+),(-?\d+)")
WATCH = ("[SettingsView]", "[SettingsLayout]", "[UiTextDump]", "[DebugArgs]")


def write_settings(build, lang, advanced, sets):
    """확인용 settings.json — 서버 주소 비움(이 컴퓨터·꺼짐 → 시작 화면이 실패 뒤 30초에 넘어간다), 자비스·파일 색인·업데이트 확인 끔."""
    data = {
        "version": 6,
        "server": {"ip": "", "port": "", "accessToken": ""},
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
    a = p.parse_args(argv)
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
                elif any(w in line for w in WATCH):
                    print("  " + line.rstrip()[:240])
        if last_dump:
            print("  " + last_dump[:240])
        print(f"  Exception 줄 {exceptions}개")
    return 0 if (not a.expect or seen >= a.expect) else 1


if __name__ == "__main__":
    sys.exit(main())
```

`<스크래치>\c2check.py`를 아래 내용으로 만든다(Write — 커밋하지 않는다). 글 쏟기 파일의 자리별 수·표지 없는 줄·있어야 할/없어야 할 글·있어야 할/없어야 할 자리·금지어 위반(기준치, 실패로 세지 않는다)을 센다.

```python
# c2check.py — 캐릭터 앱 C2 글 쏟기 파일 확인(스크래치 전용, 커밋하지 않는다).
# 글 쏟기(-uitextdump) 파일을 읽어 자리별 글 수, 단계 표지 없는 줄("unclassified"), 있어야 할 글·없어야 할 글, 있어야 할 자리·없어야 할 자리,
# 금지어 검사(scripts/ui/check_simple_view.py) 결과를 자리·규칙별로 센다. 실패(표지 없는 줄이 있거나, 있어야 할 글·자리가 없거나, 없어야 할 글·자리가
# 있으면) 종료 코드 1 — 금지어 위반 수는 기준치라 실패로 세지 않는다.
# 사용: python c2check.py <저장소 루트> <파일> [--present 글 …] [--absent 글 …] [--where 자리 …] [--no-where 자리 …]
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
    vs = c.check_items([i for i in items if i.get("text")], c.load_terms())
    print(f"금지어 위반 {len(vs)}건(기준치)")
    print("  자리별:", collections.Counter(v.where for v in vs).most_common())
    print("  규칙별:", collections.Counter(f"{v.lang}:{v.rule_id}" for v in vs).most_common(20))
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
```

- [ ] **Step 5: 실빌드 — 기본 보기(저장값 꺼짐), 한국어**

먼저 확인한다: ① 사용자의 캐릭터 앱이 켜져 있지 않아야 한다 — 앱은 단일 인스턴스 가드가 있어, 켜져 있으면 확인용 빌드가 그 창을 앞으로 가져오고 바로 끝난다. `Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Select-Object Id, Path`에 `c2build`가 아닌 경로가 보이면 멈추고 사용자에게 잠시 꺼 달라고 보고한다(사용자 앱을 대신 끄지 않는다). ② 이 컴퓨터의 서버(관리 패널)가 꺼져 있으면 시작 화면이 30초 뒤 스스로 넘어간다. 앱은 바탕화면 위에 1~3분 뜬다(누르지 않는다). PowerShell(`$B` = `<스크래치>\c2build`, `$O` = `<스크래치>\c2out`):

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $B = "<스크래치>\c2build"; $O = "<스크래치>\c2out"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$Walk = "Debug,Live2D,Graphic,Jarvis,Voice,Server,Etc,Lock,Update,Guide,About"
& $PY "<스크래치>\c2run.py" $B $O simple_ko --lang ko --expect 10 --seconds 200 -- -uitextdump "$O\simple_ko.json" -settingstab $Walk -settingstabdelay 10 -settingstabstep 2.5
& $PY "<스크래치>\c2check.py" $R "$O\simple_ko.json" --present "캐릭터" "그래픽" "자비스" "소리·마이크" "서버 연결" "일반" "잠금" "업데이트" "도움말" "정보" "고급 설정 보기" "바로 저장" "스피커" "마이크" "비밀번호 변경" "설정 초기화" --absent "개발자 도구" "서버 포트 번호" "텍스처 품질" "MyIP" "측정 시작" "사운드" "음성" "기타" "디버그" "즉시 적용" "캐릭터 매핑" "고급 설정에서 바꾼 값이 1개 있어요 (포트 번호)" --no-where settings/Debug settings/Sound settings/Password settings/Reset
```

개발자 도구(`Debug`)는 맨 앞에 둔다 — 고급이 꺼진 실행에서 건너뜀 로그가 남게(맨 뒤에 두면 앞 항목 수를 다 본 c2run이 그 전에 앱을 끈다 — 2026-10-16 계획 검증).

Expected(c2run): `simple_ko: shown 10개`, 로그 요약에 `[SettingsView] 설치 — 고급 꺼짐(저장값) · "고급" 소제목 4곳`·`[SettingsView] '고급 설정 보기' 스위치 설치 — 꺼짐`·`[SettingsView] 숨긴 값 알림 줄 5곳(Menu, Graphic, Jarvis, Monitoring, Etc)`·`[SettingsLayout] 설정 카드 순서 — 스펙과 일치`·`[SettingsLayout] 단계 표 대상 — 씬과 일치`·`[DebugArgs] -settingstab Debug — 고급 전용 탭('고급 설정 보기' 꺼짐) — 건너뜀`, `Exception 줄 0개`.
Expected(c2check): 종료 코드 0 — 표지 없는 줄 0개, 탭 이름 11개 가운데 개발자 도구만 없다(버튼이 숨었다), 스위치·배지·옮긴 카드 머리가 있다, 고급·숨김 줄과 옛 이름이 없다, 알림 줄이 없다(기본값뿐), 자리에 `settings/Voice`·`settings/Lock`·`settings/Etc`가 있고 옛 페이지·개발자 도구가 없다.

- [ ] **Step 6: 실빌드 — 고급 보기(`-uiview advanced`), 저장값 켜짐, 영어**

```powershell
& $PY "<스크래치>\c2run.py" $B $O advanced_ko --lang ko --expect 11 --seconds 200 -- -uiview advanced -uitextdump "$O\advanced_ko.json" -settingstab $Walk -settingstabdelay 10 -settingstabstep 2.5
& $PY "<스크래치>\c2check.py" $R "$O\advanced_ko.json" --present "개발자 도구" "고급" "서버 포트 번호" "텍스처 품질" "측정 시작" "고급 설정 보기" --absent "MyIP" --where settings/Debug
& $PY "<스크래치>\c2run.py" $B $O saved_on_ko --lang ko --advanced --expect 11 --seconds 200 -- -uitextdump "$O\saved_on_ko.json" -settingstab $Walk -settingstabdelay 10 -settingstabstep 2.5
& $PY "<스크래치>\c2check.py" $R "$O\saved_on_ko.json" --present "개발자 도구" "서버 포트 번호" --where settings/Debug
& $PY "<스크래치>\c2run.py" $B $O simple_en --lang ko --expect 10 --seconds 200 -- -uilang en -uitextdump "$O\simple_en.json" -settingstab $Walk -settingstabdelay 10 -settingstabstep 2.5
& $PY "<스크래치>\c2check.py" $R "$O\simple_en.json" --present "Sound & mic" "Server connection" "General" "Help" "About" "Show advanced" "Saves instantly" --absent "Developer tools" "Server port" "Enter port number" "Texture quality" --no-where settings/Debug
```

Expected: `advanced_ko: shown 11개`, 로그에 `[SettingsView] 설치 — -uiview advanced · "고급" 소제목 4곳`·`스위치 설치 — 켜짐`, c2check 종료 코드 0(개발자 도구 탭이 열리고 "고급" 소제목·고급 줄이 있다, 숨김 줄 MyIP는 어느 보기에서도 없다). `saved_on_ko: shown 11개`, 로그에 `[SettingsView] 설치 — 고급 켜짐(저장값)`·`스위치 설치 — 켜짐`, c2check 종료 코드 0. `simple_en: shown 10개`, c2check 종료 코드 0(저장값이 `ko`인데 `-uilang en`으로 영어가 보인다 — 끝난 뒤 빌드 폴더 `settings.json`의 `misc.uiLanguage`가 그대로 `ko`). 영어의 `--absent` 낱말이 다른 글의 일부로 들어가는 것은 상관없다(c2check는 글 전체가 같은지만 본다).

- [ ] **Step 7: 실빌드 — 숨긴 값 알림**

고급 칸 둘을 기본값과 다르게 둔 설정으로(포트 4000 — 서버 연결 탭, 대기 모션 '가장 길게' 0.5 — 캐릭터 탭):

```powershell
& $PY "<스크래치>\c2run.py" $B $O notice_ko --lang ko --set server.port=s:4000 --set character.idleRandomMax=0.5 --expect 3 --seconds 150 -- -uitextdump "$O\notice_ko.json" -settingstab "Live2D,Server,Etc" -settingstabdelay 10 -settingstabstep 2.5
& $PY "<스크래치>\c2check.py" $R "$O\notice_ko.json" --present "고급 설정에서 바꾼 값이 1개 있어요 (대기 모션 간격)" "고급 설정에서 바꾼 값이 1개 있어요 (포트 번호)" "보기"
& $PY "<스크래치>\c2run.py" $B $O notice_adv --lang ko --advanced --set server.port=s:4000 --expect 1 --seconds 120 -- -uitextdump "$O\notice_adv.json" -settingstab "Server" -settingstabdelay 10 -settingstabstep 2.5
& $PY "<스크래치>\c2check.py" $R "$O\notice_adv.json" --absent "고급 설정에서 바꾼 값이 1개 있어요 (포트 번호)"
```

Expected: `notice_ko: shown 3개`, c2check 종료 코드 0 — 캐릭터 탭과 서버 연결 탭에 알림 줄이 하나씩, 일반 탭에는 없다(그 탭의 고급 칸은 기본값). `notice_adv: shown 1개`, c2check 종료 코드 0 — 고급이 켜져 있으면 알림 줄이 숨는다.

- [ ] **Step 8: 실빌드 — 대화 기록 창·표정·모션 설정 창**

```powershell
& $PY "<스크래치>\c2run.py" $B $O windows_ko --lang ko --expect 2 --seconds 120 -- -uitextdump "$O\windows_ko.json" -logwindow -logwindowdelay 8 -mappingwindow -mappingwindowdelay 14
& $PY "<스크래치>\c2check.py" $R "$O\windows_ko.json" --present "대화 기록" "표정·모션 설정" --absent "캐릭터 매핑" --where log mapping
```

Expected: `shown 2개`(`-logwindow shown`·`-mappingwindow shown`), c2check 종료 코드 0 — 두 창 제목이 새 이름이다.

- [ ] **Step 9: 정리**

빌드 폴더 `<스크래치>\c2build`의 `settings.json`·`Jarvis/`·로그는 스크래치라 그대로 둬도 된다(Task 9가 다시 쓴다). 앱 창이 남아 있으면(트레이 아이콘) `Get-Process OpenMascotAI | Where-Object { $_.Path -like "*c2build*" } | Stop-Process` — 경로로 골라 스크래치 빌드만 끈다(사용자가 쓰는 앱을 끄지 않게).

---
### Task 9: '후' 캡처(11탭 × 고급 끔·켬 × 한국어·영어), 금지어 수(보고용), 정리, 사용자 실측 점검표

스펙 §10-5·§11: 화면이 바뀌는 단계마다 '후' 세트를 찍는다 — 이 단계는 설정 창 11탭 × 고급 끔·켬 × 한국어·영어 + 대화 기록 창·표정·모션 설정 창(시작 화면 원인 셋은 C3). 캡처·글 쏟기 파일은 스크래치에만 두고 커밋하지 않는다(사용자의 다른 창이 찍힐 수 있다).

**Files:** (코드 변경 없음 — 결과는 보고만)

- [ ] **Step 1: '후' 캡처 — 설정 창(긴 탭은 가운데·맨 아래까지)**

Task 8 Step 5의 확인 ①(사용자 앱 꺼짐)을 다시 본다. PowerShell(`$PY`·`$B`·`$O`·`$R`는 Task 8과 같다):

```powershell
$Shots = "Debug,Debugm,Debugb,Live2D,Live2Dm,Live2Db,Graphic,Graphicb,Jarvis,Jarvism,Jarvisb,Voice,Voicem,Voiceb,Server,Serverb,Etc,Etcm,Etcb,Lock,Lockb,Update,Guide,About"
& $PY "<스크래치>\c2run.py" $B "$O\after" off_ko --lang ko --shots --expect 21 --seconds 260 -- -settingstab $Shots -settingstabdelay 10 -settingstabstep 2.5
& $PY "<스크래치>\c2run.py" $B "$O\after" on_ko --lang ko --advanced --shots --expect 24 --seconds 280 -- -settingstab $Shots -settingstabdelay 10 -settingstabstep 2.5
& $PY "<스크래치>\c2run.py" $B "$O\after" off_en --lang ko --shots --expect 21 --seconds 260 -- -uilang en -settingstab $Shots -settingstabdelay 10 -settingstabstep 2.5
& $PY "<스크래치>\c2run.py" $B "$O\after" on_en --lang ko --advanced --shots --expect 24 --seconds 280 -- -uilang en -settingstab $Shots -settingstabdelay 10 -settingstabstep 2.5
```

Expected: `off_ko: shown 21개`(개발자 도구 세 항목은 건너뜀 로그), `on_ko: shown 24개`, `off_en: shown 21개`, `on_en: shown 24개`, 각 실행 `Exception 줄 0개`. `<스크래치>\c2out\after\`의 그림을 열어 본다: 메뉴 버튼 11개(끔은 10개 — 개발자 도구와 그 앞 구분선이 없다)와 맨 아래 '고급 설정 보기' 스위치가 겹치거나 잘리지 않는다(라벨은 두 줄까지 감긴다), 스위치의 켬·끔이 실행과 맞다, 일반 탭 맨 아래 빨간 '설정 초기화' 카드와 그 위 간격, 소리·마이크 탭 맨 위 스피커·마이크 카드, 잠금 탭 아래 비밀번호 카드, 켬 그림의 "고급" 소제목(캐릭터·반응·리얼톡·알림 카드), 영어 메뉴 라벨이 잘리지 않는다. 설정 창이 잘리거나 첫 장이 작고 비치면 C1 Task 11 Step 1의 안내대로 다시 찍는다.

- [ ] **Step 2: '후' 캡처 — 대화 기록 창·표정·모션 설정 창**

```powershell
& $PY "<스크래치>\c2run.py" $B "$O\after" windows_ko --lang ko --shots --expect 2 --seconds 120 -- -logwindow -logwindowdelay 8 -mappingwindow -mappingwindowdelay 14
& $PY "<스크래치>\c2run.py" $B "$O\after" windows_en --lang ko --shots --expect 2 --seconds 120 -- -uilang en -logwindow -logwindowdelay 8 -mappingwindow -mappingwindowdelay 14
```

Expected: 둘 다 `shown 2개`, 창 제목이 '대화 기록'·'표정·모션 설정'(영어 'Chat history'·'Expressions & motions'). 대화 기록 창은 서버가 꺼져 있어 대화가 비어 있다(실제 대화가 찍혔으면 그 그림은 보고에 쓰지 않는다).

- [ ] **Step 3: 금지어 수 — C1 기준치와 견주기(보고용)**

Task 8의 글 쏟기 파일로:

```powershell
foreach ($n in "simple_ko", "simple_en", "advanced_ko", "windows_ko") { & $PY "<스크래치>\c2check.py" $R "$O\$n.json" }
& $PY scripts/ui/check_client_copy.py --list
```

Expected: 모두 종료 코드 0(표지 없는 줄 0). 금지어 위반 수를 아래 꼴의 표로 보고에 적는다(C1 Task 11의 기준치 — `simple_ko` 18·`simple_en` 12·`windows_ko` 30·정적 게이트 272 — 와 함께):

| 모음 | 글 | 위반(C2 뒤) | C1 기준치 | 줄어든 것 |
|---|---|---|---|---|
| simple_ko | … | … | 18 | … |
| simple_en | … | … | 12 | … |
| windows_ko | … | … | 30 | … |
| 정적 게이트 | — | 267 | 272 | 디버그(한·영)·캐릭터 매핑(둘)·즉시 적용 |

- [ ] **Step 4: 정리**

스크래치 빌드만 끈다(Task 8 Step 9와 같다). 사본의 제품 이름(`Sync-Scratch`)으로 생긴 PlayerPrefs 키와 LocalLow 폴더를 지운다 — 경로 끝이 `OpenMascotAI C2 Check`인 것만(사용자 앱의 `…\OpenMascotAI`는 건드리지 않는다):

```powershell
Remove-Item "HKCU:\Software\MelissaIndustry\OpenMascotAI C2 Check" -Recurse -ErrorAction SilentlyContinue
Remove-Item "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI C2 Check" -Recurse -ErrorAction SilentlyContinue
Test-Path "HKCU:\Software\MelissaIndustry\OpenMascotAI C2 Check", "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI C2 Check"
```

Expected: `False`·`False`. 정션 `%TEMP%\omac2`·`%TEMP%\omac2b`는 다음 단계가 쓸 수 있으니 그대로 둔다(지울 때는 `cmd /c rmdir "%TEMP%\omac2"` — 정션만 지워지고 스크래치 사본은 남는다). 캡처·글 쏟기 파일은 커밋하지 않는다.

- [ ] **Step 5: 사용자 실측 점검표(보고에 그대로 싣는다)**

이 단계는 사용자 화면이 바뀐다. 무인 확인(Task 8·9)이 보지 못하는 손 조작을 사용자가 실제 앱(PlayMode나 빌드)에서 본다:

1. 설정 창 메뉴가 11개다 — 캐릭터·그래픽 | 자비스·소리·마이크·서버 연결·일반 | 잠금·업데이트 | 도움말·정보 (| 개발자 도구 — 고급을 켰을 때만). 창을 가장 작게 줄여도 맨 아래 '고급 설정 보기' 스위치와 메뉴가 겹치지 않는다.
2. 스위치에 마우스를 올리면 "세부 조정·개발자 도구 같은 고급 항목을 보이거나 숨겨요. 누르면 바로 저장돼요."가 뜬다. 켜면 개발자 도구 탭과 고급 줄("고급" 소제목 아래)이 나타나고 끄면 숨는다. [취소]를 눌러도 스위치는 그대로이고, 앱을 다시 켜도 마지막 상태다.
3. 개발자 도구 탭을 보던 중에 스위치를 끄면 캐릭터 탭으로 옮겨진다.
4. 트레이 '비밀번호 관리' → 잠금 탭이 열리며 비밀번호 바꾸기 카드가 보인다. 트레이 '설정 초기화' → 일반 탭 맨 아래 빨간 '설정 초기화' 카드가 보인다 — [초기화] → 확인 카드 → [취소]로 닫힌다(초기화는 하지 않는다).
5. 소리·마이크 탭 맨 위 스피커 카드(출력 장치·볼륨·[소리 테스트])와 마이크 장치가 예전 사운드 탭처럼 동작한다.
6. 잠금 탭 비밀번호 바꾸기의 [변경]이 동작한다(현재 → 새 → 확인). 서버 연결 탭 [서버 재부팅]의 확인 카드가 예전처럼 열리고 [취소]로 닫힌다.
7. 숨긴 값 알림: 고급을 켜고 캐릭터 탭 반응 카드의 대기 모션 간격을 바꾼 뒤 [확인] → 고급을 끄면 캐릭터 탭 맨 아래에 "고급 설정에서 바꾼 값이 1개 있어요 (대기 모션 간격)" → [보기]를 누르면 고급이 켜지고 그 칸으로 스크롤되어 잠깐 강조된다.
8. 자비스에게 "개발자 도구 탭 열어 줘" → 고급이 꺼져 있으면 열지 않고 켜는 곳을 말한다. "설정 초기화 탭 열어 줘" → 일반 탭 맨 아래 카드가 보인다.
9. 영어(설정 → 언어 English): 메뉴 'General'·'Sound & mic'·'Server connection'·'Help'·'Show advanced'가 잘리지 않는다. 대화 기록 창 제목 'Chat history', 표정·모션 설정 창 'Expressions & motions'.
10. 알고 있는 과도기(C5에서 정리): 일반 탭은 저장할 것이 있는 탭이라 하단 [확인]·[취소]가 보인다 — '설정 초기화' 확인 카드에는 자기 [취소]가 따로 있어 취소가 두 개 보인다. 트레이 항목 이름('비밀번호 관리'·'로그')은 C7에서 바뀐다.

---
## 이 계획에서 정한 것(스펙이 정하지 않은 부분)

- **Task 나눔(0 + 9개)**: 스크래치 Unity 사본(Task 0) → 메뉴 치수(1) → 순수 도우미(2) → 숨긴 값 판정(3) → 11탭 한 번 굽기 한 커밋(4) → 스위치·저장값으로 거르기(5) → 숨긴 값 알림 줄(6) → 옛 베이커 머리·`CLAUDE.md`(7) → 전체 확인(8) → '후' 캡처·정리·점검표(9). 베이크 Task가 기대는 순수 값(치수·고급 꼬리·옛 탭이 된 카드)을 먼저 테스트로 굳혔다. 베이크 Task는 스펙 §13대로 관리 패널 화면 이름까지 한 커밋이다(따로 들어가면 그 사이 커밋에서 관리 패널이 없는 탭 이름을 안내한다).
- **숨긴 값 알림(스펙 §4-6)은 C2에 넣는다**(C1 계획이 C2 계획에 미룬 결정): C2부터 기존 사용자도 저장값(처음엔 꺼짐)으로 고급 칸이 숨는다 — 예전에 고급 칸을 바꿔 둔 사용자가 같은 단계에서 그 사실을 알아야 한다(공통 §4-3). 순수 판정(Task 3)과 런타임 줄(Task 6)뿐이고 베이크가 없어 이 단계에 무리가 없다. C4 하위 단계로 미루는 안은 C2~C4 사이에 '값이 숨어서 모르는' 기간이 생겨 쓰지 않았다.
- **베이크 범위**: 카드 다섯 장 옮기기(사운드의 스피커·마이크 → 소리·마이크, 비밀번호 → 잠금, 초기화의 두 카드 → 일반), 옛 페이지 셋·나브 셋 삭제, 11탭 순서와 라벨(`Order`의 Label 칸 — 원문은 `SettingsLayoutSpec`의 `// loc-key` 상수라 번역 도구가 읽는다), 기본 카드 안 고급 줄을 맨 아래로(캐릭터·반응·리얼톡 카드, 연결 카드는 포트를 [서버 설정 적용] 바로 위로), 소리·마이크의 두 "Card"에 이름(`CallCard`·`VadCard` — 안의 서명 행으로), 씬 글자(배지 5·창 제목 2 + `WindowChrome.Title`), 빨간 '설정 초기화' 카드(머리·[초기화] 글자 `UiTheme.Danger`, 앞 간격 줄 `ResetGap` 16px). **C4a로 미룬 것**: 3D 보기 카드(`CharacterViewCard`) 나누기와 [표정·모션 설정] 버튼 옮기기 — 새 문구·버튼 너비에 기대므로 탭별 단계에서 한다. 카드 머리·행 이름·빈칸 안내 글은 C4.
- **나브 라벨 자동 크기(12~15)**: 라벨 칸보다 긴 이름만 줄어든다 — 한국어 이름은 모두 15 그대로(`m_fontSize` 토큰 그대로), 영어 'Server connection'(스펙 §5-3)이 레일 밖으로 넘치던 것을 계획 검증 캡처에서 찾아 탭 순서 베이커가 굽고 SelfCheck가 본다. 이름을 줄이는 안(스펙 영어 이름과 관리 패널이 같은 말이어야 한다)과 레일을 넓히는 안(창 최소 폭·콘텐츠 폭)은 쓰지 않았다.
- **나브 오브젝트·페이지 이름은 그대로**: `Nav_기타`의 라벨이 '일반', `Nav_디버그`의 라벨이 '개발자 도구', 페이지 `Monitoring`이 '서버 연결' — 내부 이름을 바꾸면 씬 참조·옛 베이커·로그가 함께 흔들린다. 화면 이름은 `Order.Label`과 `TabsEnum`(이름은 그대로, 값만 다시 매김)이 맡는다.
- **'설정 초기화' 확인 카드 = 런타임 확인 카드의 복제 원본**: 서버 재부팅 확인 카드가 이 카드를 복제한다 — 경로를 `SettingsLayoutSpec.ConfirmCardSourcePath` 한 곳에 두었다(옛 길 `ContentArea/Reset/…/ConfirmCard`).
- **`IsNoSaveTab`**: 이 단계는 초기화 탭 줄만 뺀다(도움말·정보·개발자 도구는 그대로). 잠금 탭의 하단 줄 규칙과 '인라인 확인 카드가 열리면 하단 줄 숨기기'는 C5(저장 방식 — 스펙 §11의 5) — 그 사이 일반 탭의 '설정 초기화' 확인 카드를 열면 취소가 둘 보이는 과도기를 점검표에 적었다.
- **트레이**: '비밀번호 관리' → 잠금 탭 + 비밀번호 바꾸기 카드로 스크롤, '설정 초기화' → 일반 탭 + 빨간 카드로 스크롤(`SettingController.OpenAtTabRevealing` — 창 여는 애니메이션·레이아웃이 끝난 다음 프레임에 `InlineConfirmCard.Reveal`). 트레이 항목 이름·순서는 C7(그 사이 트레이 '로그'가 제목이 '대화 기록'인 창을 연다).
- **자비스 `open_tab`**: C1의 옛 이름 별칭이 이 단계부터 쓰인다(`Sound` → 소리·마이크, `Password` → 잠금 + 카드, `Reset` → 일반 + 카드). 숨은 개발자 도구 탭은 열지 않고 켜는 곳을 알려 준다 — 스위치를 대신 켜지 않는다(관리 패널 2단계와 같은 규칙, 모델에게 돌려주는 글이라 `// loc-ignore 도구 결과`).
- **무인 촬영 `-settingstab`**: 탭 숫자가 바뀌었으니 이름을 쓴다(이 계획의 확인·캡처 명령도 이름). 숨은 탭 항목은 로그 한 줄과 함께 건너뛴다 — 개발자 도구를 찍으려면 `-uiview advanced`나 저장값 켬. 확인·캡처 명령은 개발자 도구 항목을 맨 앞에 둔다(맨 뒤면 앞 항목 수를 다 본 c2run이 건너뜀 로그 전에 앱을 끈다). 글 쏟기의 '기본 보기'는 지금 보기(`!SettingsViewFilter.Advanced`).
- **스위치 모양·자리**: 자비스 탭의 비활성 `ToggleTemplate`(라벨 + 56px 스위치) 복제, 레일 맨 아래(아래 여백 12, 높이 44, 좌우 여백 8). 레일 안쪽 폭 160px에 `FontSmall`(15) "고급 설정 보기"와 스위치가 한 줄에 들어가지 않아 라벨은 두 줄로 감긴다(자동 크기 최소 12 — 실빌드 캡처에서 한국어·영어 모두 두 줄, 메뉴와 겹치지 않는다). 세로 예산: 위 8 + 11탭 메뉴 408 + 간격 8 + 스위치 44 + 아래 12 = 480 ≤ 최소 창 레일 520(14탭이면 579). `-uiview` 실행에서는 스위치가 그 실행의 보기만 바꾸고 저장하지 않는다.
- **고급 전용 탭 숨기기**: 탭 버튼과 그 바로 앞 구분선(`Divider_고급`)을 함께 `SetActive(false)` — 버튼을 지우지 않아 탭 번호·`PanelManager.tabs`가 그대로다. 끄는 순간 그 탭을 보고 있으면 캐릭터 탭으로.
- **"고급" 소제목**: 런타임 줄 `ViewRow_Advanced`(높이 34, 카드 머리 글꼴, `FontBody` 굵게, `TextSecondary`, 고급 표지 — 고급이 꺼지면 함께 숨는다). 자리는 스펙 카드의 행 순서에서 '보이는 기본 줄 뒤에 고급 줄이 끝까지 모여 있을 때' 그 첫 고급 줄 앞(`AdvancedTailStart`) — 이 단계 4곳(캐릭터·반응·리얼톡·알림 카드).
- **숨긴 값 알림의 꼴**: 알림 이름이 있는 고급 줄이 있는 페이지마다 하나(5곳 — 캐릭터·그래픽·자비스·서버 연결·일반), 자비스 탭의 비활성 `RowTemplate`(라벨 + 버튼) 복제, 높이 44(글이 두 줄까지), 글 `TextSecondary`·`FontMedium`. 페이지가 보이는 동안 0.5초마다·`ViewChanged`에 다시 센다(값 바뀜 이벤트를 따로 걸지 않는다 — 칸이 60개가 넘고 Draft가 여러 길로 바뀐다). [보기]의 강조는 글자 색만 1.5초(`UiTheme.Accent`) — 알파는 건드리지 않는다.
- **기동 자가 점검의 확인 카드**: 스펙 표에 베이크된 확인 카드(잠금·일반)를 올리면서 `SettingsLayoutCheck`가 `*ConfirmCard`를 스펙 쪽·씬 쪽 모두에서 세지 않게 했다(런타임 재부팅 확인 카드와 같은 규칙).
- **번역 표**: Task 4에서 `sync`를 한 번 — 옛 글이 씬·관리 패널에서 사라져 남은 항목을 지워야 번역 게이트(`test_no_stale_entries`)가 통과한다. 새 영어는 관리 패널과 같은 말: 일반 General · 소리·마이크 Sound & mic · 서버 연결 Server connection · 도움말 Help · 개발자 도구 Developer tools · 바로 저장 Saves instantly · 대화 기록 Chat history · 표정·모션 설정 Expressions & motions · 고급 설정 보기 Show advanced · 알림 Changed in advanced settings: {0} ({1}) · [보기] 풍선 Turns on 'Show advanced' and goes to that field · 스위치 풍선 Shows or hides advanced items such as fine-tuning and developer tools. Saved as soon as you click.
- **관리 패널 쪽은 최소로**: `client_screens.js`의 표(`etcTab` 값, 새 `voiceTab`·`serverTab` 상수)와 그것을 쓰는 곳(`asr.js` 한 줄, `remote.js` 두 줄 + 가져오기), 테스트의 표·바늘과 확인 메시지 한 줄만. 관리 패널 후속 일이 같은 파일을 고치면 '바꾸기 전'을 다시 맞춘다(뜻은 그대로).
- **베이크 방식**: 스크래치 사본에서 두 베이커를 각각 Unity 한 번씩(`-quit -executeMethod`), 내용이 바뀐 파일이 씬 하나인지 해시로 확인한 뒤 그 파일만 실제 저장소로 옮기고, 같은 베이크를 한 번 더 돌려 씬이 같은지(멱등) 본다. C1의 사본 대신 새 사본(`%TEMP%\omac2`, 제품 이름 `OpenMascotAI C2 Check`) — 스크래치는 세션마다 따로라 구현 세션에 C1 사본이 없을 수 있다. 도우미는 컴파일 실패로 끝난 배치 실행(빨강 단계)이 남긴 잠금 파일을 아무도 쥐고 있지 않으면 지운다.
- **새 `.meta` GUID 6개**는 저장소(C1 끝 상태 포함)의 다른 `.meta` 1825개와 겹치지 않는 것을 골랐다.

## 이 단계가 하지 않는 것(다음 단계·후속)

- **옛 탭 이름을 부르는 안내 글**은 문구 단계가 고친다 — 단축키 등록 실패의 '기타 탭'(→ 일반), 내 목소리 등록 실패의 '사운드 탭'(→ 소리·마이크), 시작 화면·하단 줄의 '서버 탭'(→ 서버 연결 — 영어 하단 줄 "On the Server tab, save with the 'Apply' button"). 정적 게이트 기준치에 옛 이름 위반으로 남아 있고(②), 시작 화면은 C3, 탭 안의 글은 C4, 하단 줄은 C5가 고친다 — C2와 그 단계 사이에 옛 이름이 잠깐 남는다.
- **C3(시작 화면·연결)**: 원인 판정·관리 패널 찾기, 캐릭터 앱이 부르는 관리 패널 화면 이름 표와 정적 게이트 ④.
- **C4(탭별 기본 화면)**: 카드 머리·행 이름·빈칸 안내 글(예: '비밀번호 변경' → '비밀번호 바꾸기', '서버 IP' → '서버 주소'), 3D 보기 카드 나누기와 [표정·모션 설정] 버튼 옮기기(C4a — 기본 보기에서 캐릭터 카드 아래 빈 상태 줄 자리도 그때), 자비스·소리·마이크 코드 줄의 "고급" 소제목, 말 시작·끝 감지 파일 카드의 `SetContext`(C4b), 분류 확정.
- **C5(저장 방식)**: [서버 설정 적용] 숨김(그러면 연결 카드에도 "고급" 소제목이 생긴다 — `SettingLevelsTests`의 예외 한 줄 `Monitoring/ConnectionCard/ServerApply`를 지운다), 하단 줄 규칙(잠금 탭, 인라인 확인 카드가 열리면 하단 줄 숨기기), '바로 저장' 배지의 풍선 도움말.
- **C7(트레이·창 이름)**: 트레이 항목 이름('비밀번호 관리'·'로그' 등)과 관리 패널의 `NEXT_CLIENT_SCREENS` 정리.
- **C8(표정·모션 설정 창)**: 같은 '고급 설정 보기'를 그 창에 넓히기(창의 값은 캐릭터 파일이라 숨긴 값 알림은 두지 않는다 — 스펙 결정 9). 영어 창에서 '동작 묶어 고르기' 머리와 안내 글이 겹치는 것(이 단계 전부터 — C2는 창 제목만 바꿨다)도 그 창을 다시 짤 때.
- **C9(마무리)**: 금지어 0건 게이트, 용어 사전, '후' 캡처 검토.
- 설명서(덩어리 3) — 탭 이름이 바뀌었으니 설명서의 설정 창 그림·이름은 그 덩어리에서.

## 계획 검증 기록(2026-10-16)

- **시작 상태**: HEAD `9abb6313`(C1 Task 1~9 구현 끝 — 클라이언트·`scripts/`가 C1 계획 재생 결과와 바이트까지 같다, 관리 패널 7단계 마지막 `54460354`·`559b72ba` 포함)의 `git archive` 전체. 처음 가벼운 검증은 C1 재생 결과 + HEAD `3ebe2d82`의 관리 패널로 했고, 이 시작 상태로 옮기며 다시 맞췄다: 클라이언트·`scripts/` 차이 0(정적 게이트 기준치 파일은 줄 끝만 다르고 272건 같음), 관리 패널 파일 넷 가운데 `tabs/asr.js`·`tabs/devices/remote.js`·`tests/manager/test_web_ui_static.py`가 7단계에서 다른 곳(`onSaved` 등)이 바뀌었지만 이 계획의 '바꾸기 전'은 모두 그대로 한 번씩 맞았다(`client_screens.js`는 그대로). 관리 패널 번역 표는 1683 → 1702개(`sync` 기대값을 고쳤다), 관리 패널 정적 테스트는 `201 passed`. 시작 상태에서 `scripts/i18n`·`scripts/ui` `150 passed, 1 skipped`, 정적 게이트 272건.
- 씬 조사(파이썬으로 `MainScene.unity`를 펼쳐 — 프리팹 인스턴스·덮어쓰기 포함): 옮기는 카드·없애는 페이지·나브를 가리키는 직렬화 참조는 `PanelManager.tabs`·`NavRailSelection.Markers`·`SettingController.tabButtons`(탭 순서 베이커가 다시 쓴다)와 옮기는 카드의 부모뿐. 마이크 드롭다운(`DropdownManager.dropdowns[9]`)은 카드째 옮겨 참조가 그대로다. '즉시 적용' 배지는 정확히 5곳, 창 제목 2곳(+ `WindowChrome.Title` 값). 숨긴 값 대상 칸(고급 + 알림 이름 63칸 — 읽기 표와 `AppSettings` 칸 타입 bool 38·float 9·int 11·string 5)을 파이썬으로 대조했다.
- **재생**(`replay.py`, 위 시작 상태에 Task 0부터 차례로): 편집 119곳·새 파일 12개(`.meta` 6 포함)·채움 3번·웹 채움 1번 — 모든 '바꾸기 전'이 그 시점에 줄 단위로도 글 조각으로도 정확히 한 번 나왔고(앞뒤 빈 줄로 시작·끝나는 블록 없음) `\u`가 든 블록은 없다. 재생 결과는 무대 파일 53개와 바이트까지 같다. 계획의 명령을 차례로: Task 4 `sync` → `client: +8 −8 → 911개`·`web: +3 −2 → 1702개`, 채움 8·웹 채움 3, `missing` 둘 다 `[]`, `report` `OK`, 정적 게이트 첫 실행 `고쳐짐 5`(종료 코드 1) → `--prune` `기준치 −5 · 예외 −0 → 기준치 267건` → `새 위반 0 · 고쳐짐 0`; Task 5·6 채움 2·2; 모든 Task 끝에서 `report` `OK`·정적 게이트 종료 코드 0; Task 4 끝 런타임 코드에 옛 페이지·옛 탭 값 0; 끝 상태 `scripts/i18n`·`scripts/ui` `150 passed, 1 skipped`, 관리 패널 정적 테스트 전체 `201 passed`(Task 0·4·8 모두). 베이크는 재생에서 글자만 흉내 냈고(씬 글자 16곳), 아래 Unity 베이크로 만든 실제 씬을 재생 결과에 넣어 다시 돌려도 `report` `OK`·`missing` `[]`·정적 게이트 267·`150 passed, 1 skipped`(흉내와 실제 씬의 글 모음이 같다).
- 테스트 수(파일에서 센 것과 Unity 결과가 같다): `NavRailMetricsTests` 6, `SettingLevelsTests` 15 → 23(Task 2) → 24(Task 4), `SettingsTabNamesTests` 32 → 44, `HiddenValuesTests` 14, `SettingsLayoutSpecTests` 10 → 17, `SceneFontScaleTests` 2.
- **Unity 확인(2026-10-16, 스크래치 사본 `%TEMP%\omac2` — 이 계획의 Task 0 그대로 만들고, 실제 저장소 대신 재생 결과의 Task별 끝 상태를 사본에 덮어 돌렸다. 한 번에 Unity 하나, `ProcessorAffinity 0xFFF`·`BelowNormal`, 사용자 앱·다른 Unity 꺼짐 확인)**:
  - 기준선(Task 0 Step 4): `total=3306 passed=3303 failed=1 skipped=2`(실패는 `OrtUnityEnvTest.GetOrtLibPathExists`뿐), `Saving results to`의 사본 쪽 경로 끝이 `OpenMascotAI C2 Check\TestResults.xml` — `B` = 3306. 사본의 첫 가져오기·EditMode 전체가 3분.
  - Task별 빨강·초록: Task 1 `error CS0103`('NavRailMetrics') → `total=6 passed=6`; Task 2 `error CS0117`('RevealCardOf'·'AdvancedTailStart'·'SpecRowLevels') → `67/67`; Task 3 `error CS0246`('HiddenValueChange') → `14/14`; Task 4 `error CS0117`('SettingsLayoutSpec'의 'CardMoves'·'ChatHistoryTitle'·'ConfirmCardSourcePath'·'SceneTexts'·'TabAbout' 등) → 굽기 전 `total=87 passed=85 failed=2`(`MainScene_CarriesNewTabNamesBadgesAndTitles`·`MainScene_HasNoRetiredTabNamesOrBadges`); Task 5 `68/68`·Task 6 `14/14`, 고친 파일의 `warning CS` 0. 이 PC의 컴파일러 메시지는 한국어라 Expected에 그 꼴을 적었다.
  - 베이크(Task 4 Step 8~10): `SettingsLayoutBaker` `exit=0` — 카드 옮김 5줄·없앤 페이지 삭제 3줄·간격 줄·`SelfCheck 통과 — 탭 합치기·씬 글자 5곳·창 제목 2곳·설정 초기화 카드`·`OK — …`(Step 8의 Expected와 글자까지 같다); `SettingTabOrderBaker` `exit=0` — 나브 삭제 3줄·`세로 예산 — 메뉴 408 + 스위치 줄 → 필요 480 / 레일 520`·`OK — Nav_Live2D=캐릭터 / … / Nav_디버그=개발자 도구`. 굽기 전후 사본 `Assets` 파일 3236개(Fonts 빼고) 해시 비교 — 바뀐 파일 `Scenes/MainScene.unity` 하나(132,077 → 129,363줄). 한 번 더 굽기: `SelfCheck 통과`·`세로 예산` 줄만, 바뀐 파일 0, 씬 해시 같음(멱등). 굽기 뒤 `total=87 passed=87`.
  - EditMode 전체(Task 8 Step 1, 끝 상태): `total=3354 passed=3351 failed=1 skipped=2`(= `B`+48, 실패는 같은 1건), `error CS` 0, 이 계획이 고친 파일의 `warning CS` 0.
  - Win64 빌드(제품 이름 `OpenMascotAI C2 Check`): `[PlayerBuild] Succeeded errors=0`(경고는 기존 `JarvisDispatcher`의 `CS4014`뿐), 2분.
  - 실빌드 글 쏟기(Task 8 Step 5~8, 서버 꺼짐): `simple_ko` 10개 보임·글 188·표지 없는 줄 0 — 로그 `[SettingsLayout] … 스펙과 일치`·`… 씬과 일치`·`[SettingsView] 설치 — 고급 꺼짐(저장값) · "고급" 소제목 4곳`·`'고급 설정 보기' 스위치 설치 — 꺼짐`·`숨긴 값 알림 줄 5곳(Menu, Graphic, Jarvis, Monitoring, Etc)`·`-settingstab Debug — … 건너뜀`, 금지어 16건(C1 기준치 18); `advanced_ko` 11·358·0(개발자 도구·"고급" 소제목·고급 줄 있음, MyIP 없음), 금지어 32건; `saved_on_ko` 11·358·0(`고급 켜짐(저장값)`·스위치 켜짐); `simple_en` 10·187·0, 금지어 10건(C1 12), 끝난 뒤 저장 언어 `ko` 그대로; `notice_ko` 3개 보임 — 캐릭터 탭 "고급 설정에서 바꾼 값이 1개 있어요 (대기 모션 간격)", 서버 연결 탭 "… (포트 번호)", 일반 탭은 없음, `notice_adv`(고급 켬)에서는 알림 없음; `windows_ko` 2개 보임·글 51(표정·모션 설정 45·대화 기록 6)·제목이 새 이름, 금지어 29건(C1 30). 모든 실행 `Exception 줄 0개`, c2check 종료 코드 0(`simple_ko`·`simple_en`은 아래 라벨 고친 뒤 빌드로 다시 돌렸고, 나머지는 그 전 빌드 — 고친 것은 나브 라벨 자동 크기뿐이라 글은 같다).
  - '후' 캡처(Task 9, 창 사각형만 — 바탕화면 전체는 찍지 않음): `off_ko`·`off_en` 21장, `on_ko`·`on_en` 24장, 대화 기록·표정·모션 설정 창 한국어·영어 2장씩 — 94장. 그림으로 본 것: 끔 메뉴 10개·구분선 3, 켬 메뉴 11개·구분선 4(개발자 도구 맨 아래), 맨 아래 스위치 두 줄 라벨·켬/끔 표시, 메뉴와 겹치지 않음, '바로 저장' 배지, 일반 탭 맨 아래 간격 뒤 빨간 '설정 초기화'와 [초기화], 소리·마이크 탭 맨 위 스피커(출력 장치·볼륨·재생)·마이크 카드, 잠금 탭 아래 비밀번호 바꾸기 카드, 켬의 "고급" 소제목과 [폴더 열기]·그림 품질. 첫 캡처에서 영어 메뉴 'Server connection'이 라벨 칸을 넘어 레일 밖으로 나갔다 → 나브 라벨 자동 크기(12~15)를 탭 순서 베이커에 더하고(SelfCheck 포함) 굽기 둘·멱등·굽기 뒤 87·EditMode 전체 3354·빌드를 다시 돌린 뒤 다시 찍어 들어가는 것을 확인했다(한국어 라벨 크기는 15 그대로 — 두 굽기의 차이는 나브 라벨 11개의 자동 크기 세 칸과 새로 만든 오브젝트의 파일 ID뿐).
  - 정리(Task 9 Step 4): `HKCU:\Software\MelissaIndustry\OpenMascotAI C2 Check`·`…\LocalLow\MelissaIndustry\OpenMascotAI C2 Check` 지움(`False`·`False`), 스크래치 빌드 프로세스 없음, 실제 저장소는 이 계획 문서 말고 바뀐 것 없음. 정션 `omac2`·`omac2b`와 스크래치 사본·빌드는 남겨 둔다.
  - 이 확인으로 고친 곳: 도우미가 빨강 단계 뒤 남은 잠금 파일에서 멈추던 것(Task 0), 빨강 단계 Expected(한국어 컴파일러 메시지, Task 3은 `CS0246`), 확인·캡처 항목 순서(개발자 도구를 맨 앞으로 — Task 8·9), 나브 라벨 자동 크기(Task 4 — 베이커와 SelfCheck), 관리 패널 테스트 확인 메시지 한 줄('한 낱말 이름 둘' → 트레이 '마이크')과 번역 표 수 1702(Task 4), 시작 상태 HEAD `9abb6313`(작업 환경).
- 다시 돌려 보는 도구(검토용, 저장소 밖): 스크래치 `c2plan/` — `repo/`(시작 상태 `git archive` 9abb6313)·`stage/tN/`(Task별 고친 파일 원본)·`new/`(새 파일 원본)·`fills/`·`tmpl/`(계획 조각)·`desc.json`(편집 묶음 설명)·`guids.txt`·`build.py`(→ `plan.md` — `tools/mkedits.py`가 무대 차이를 '바꾸기 전/바꾼 뒤' 묶음으로, 문맥을 늘려 그 시점에 한 번만 나오게)·`replay.py <plan.md> [--upto N]`(→ `trial/`, Task별 `snap/tN/`, `replay.log`)·`tools/simulate_bake.py`(베이크 글자 흉내)·`tools/real_scene_check.py`(실제 구운 씬으로 번역 표·게이트)·`tools/check_hidden_paths.py`·`tools/restage.py`(시작 상태가 바뀌면 무대를 옮긴다)·`tools/tree_hash.py`(베이크가 바꾼 파일)·`tools/c2unity.ps1`·`tools/c2run.py`·`tools/c2check.py`(Task 0·8·9 도구 원본); 스크래치 `c2unity/` — `c2verify.ps1`(재생 결과를 사본에 덮는 검증 전용 도우미)·`run_t1_t4.ps1`·`run_bake.ps1`·`run_t5_full.ps1`·`run_rebake.ps1`; 구운 씬 `c2plan/baked/MainScene.unity`.
