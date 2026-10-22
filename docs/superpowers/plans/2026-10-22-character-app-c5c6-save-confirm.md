# 캐릭터 앱 사용자 중심 UI C5·C6 — 저장 방식(하단 줄 규칙·'바로 저장' 표시·언어 바꾸기 확인)과 확인 창·위험한 동작 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 캐릭터 앱(`OpenMascotAI_Client`) 덩어리 2의 다섯째·여섯째 단계(스펙 §11의 5·6 — C5·C6)를 한 계획으로 한다(무거운 Unity 확인을 한 번만 돌리려고). **C5 저장 방식(스펙 §9-1)** — 규칙 하나: 설정 창에서 고친 것은 아래 [확인]으로 저장하고 [취소]는 되돌린다. ① 서버 연결 탭의 [서버 설정 적용]을 숨기고 서버 칸도 [확인]이 저장한 뒤 다시 연결한다(그 탭에서 [확인]을 잠그던 것, 하단 줄 "'서버 연결' 탭은 [서버 설정 적용]으로 저장해요", `SettingsFooterModel`의 서버 탭 갈래를 없앤다). ② 하단 [확인]·[취소]를 숨기는 곳: 저장할 것이 없는 탭 — 잠금(합친 탭 — 잠그기·켤 때 잠그기·비밀번호 바꾸기 모두 바로 저장)·도움말·정보·개발자 도구 — 그리고 **인라인 확인 카드가 펼쳐진 동안**(일반 탭 '설정 초기화' 확인 카드의 [취소]와 하단 [취소]가 두 벌로 보이던 것). 하단 상태 글은 해요체 "저장하지 않은 변경이 있어요". ③ '바로 저장' 표시: 자비스 탭 '자비스 모드 켜기' 줄의 스위치 옆에 배지를 붙이고, 그 줄 아래 안내는 "트레이·우클릭 메뉴에서도 켜고 끌 수 있어요."만 남긴다(C4b의 "켜고 끄면 바로 저장돼요."는 배지와 같은 말이라 두 번 말하지 않는다). 배지 여섯(씬 카드 머리 다섯 — 캐릭터·크기·감정 이미지·잠금·비밀번호 바꾸기 — 과 자비스 줄)에 풍선 도움말 "누르는 즉시 저장돼요. [취소]로 되돌릴 수 없어요."(관리 패널 '바로 저장' 표시와 같은 몫). ④ 언어를 바꾸는 [확인]은 앱이 다시 시작되므로 먼저 묻는다 — 설정 창 '저장하지 않고 닫을까요?' 카드 껍데기를 복제한 '언어 바꾸기' 카드("언어를 바꾸면 앱이 다시 시작돼요. 지금 저장하고 다시 시작할까요?" [취소] [저장하고 다시 시작], [취소]는 설정 창에 그대로 남는다). 다시 시작 없이 바로 바꾸는 것은 2단계. **C6 확인 창과 위험한 동작(스펙 §9-2~§9-4)** — 확인 없이 지워지던 넷에 확인을 붙인다(문구는 스펙 표 그대로, 모두 이미 있는 부품 — 설정 창 안은 `InlineConfirmCard`, 표정·모션 창은 그 창의 확인 카드): 소리·마이크 '내 목소리' [지우기] → "내 목소리 등록을 지울까요? 지우면 다시 모든 목소리에 반응해요. 다시 쓰려면 문장 5개를 다시 읽어야 해요." [취소] [등록 지우기](빨강), 자비스 "'다시 묻지 않기'로 허용한 것" [모두 지우기] → "기억해 둔 허용 {N}개를 지울까요? 다음부터 그 일들도 한 번 더 물어봐요." [취소] [모두 지우기], 표정·모션 창 [만든 표정·모션 삭제] → "자동으로 만든 표정·모션 파일 {N}개를 지울까요? …" [취소] [지우기](빨강), 부위 [삭제] → "'{부위}' 부위를 지울까요? 이 부위에 연결한 터치 반응도 함께 사라져요." [취소] [삭제](빨강). 트레이·우클릭 '새 대화 시작'은 **확인 없이** 바로 시작하고(사용자 결정 — 지워지는 것이 없다) 안내가 "새 대화를 시작했어요. 이전 대화는 대화 기록 창 왼쪽 목록에 있어요."가 된다. 대화 기록 창 [전체 삭제]가 실패하면 창 안 맨 아래에 이유 후보와 할 일을 적은 한 줄(관리 패널 '데이터' 탭). 앞 단계가 넘긴 넷: 내 목소리 등록 지우기가 실패하면 실패 글이 곧바로 '등록됨'으로 덮이고 마지막 판정 줄까지 지워지던 것(C4b 검토 M2), 누를 수 없는 [지우기]가 빨갛던 것(M5 — 누를 수 있을 때만 위험색), 자비스 확인 패널의 "이 동작만 기억합니다"(→ "이 동작만 기억해요"), 영어 화면에서 팝업 제목이 오른쪽 위 ✕에 닿던 것(C4a — 제목 좌우를 ✕ 자리만큼 비우고 긴 제목은 칸 안에서 줄인다). 끝 기준: 이 계획이 손댄 탭·창의 기본 보기 금지어 0건(한국어·영어 — 표정·모션 창은 새 확인 카드만, 창의 나머지 글은 C8 몫), 새 확인 창 모두가 무인 캡처에 보인다(새 검사 인자 `-confirmpreview`), 정적 게이트 기준치 51 → 50(예외 7 그대로). 그 앞 **Task 0**에서 C4cd 코드 검토의 후속 둘을 커밋 둘로 따로 고친다(C4cd의 0a·0b와 같은 꼴): 관리 패널 홈 '켜는 방법' 카드 안내의 조사(I1 — {1}이 'Windows를 켜면 함께 켜기'가 되어 "…켜기'을 켜 두면"으로 보이던 것 → "'{1}' 칸을 켜 두면"), 정보 탭 옛 '문의' 머리와 주소 줄을 배치의 줄 검사보다 먼저 숨기기(M1 — 쓰는 줄 하나의 이름만 바뀌어도 개인 주소 줄이 되살아났다; 정보 카드 줄 이름을 씬과 맞추는 EditMode 테스트). 검토의 나머지 둘은 그 화면을 고치는 Task에 넣었다 — 도움말 탭 내장 요약본의 설정 창 저장 방식 글(M2 — Task 1·2: [확인]·[취소] 대괄호, 서버 연결 탭도 [확인], 저장할 것이 없는 탭, '바로 저장'은 [취소]로 되돌릴 수 없음과 자비스 줄, 언어 확인; '바로 저장'이 배지 글 상수와 같은 말인지 보는 테스트), 옛 초기화·잠금 알림 팝업을 여는 죽은 길과 트레이 경로 주석(M3 — Task 4).

**Architecture:** 판정·문구는 순수 어셈블리(EditMode): `Layout/SettingsFooterModel`(다시 씀 — 상태 둘 `None`·`Unsaved`, 저장할 것이 없는 탭 이름 표 `NoSaveTabNames`(TabsEnum 이름 — 이 어셈블리는 GUI를 모른다)·`IsNoSaveTab`·`MissingNoSaveTabs`(기동 자가 점검), `Decide(noSaveTab, confirmOpen, dirty)`, `NeedsLanguageRestartConfirm`), 새 `Settings/ConfirmText`(새 확인 창 글 전부 — 스펙 §9-2), `Settings/SettingLevels`([서버 설정 적용] 줄 `Hidden`), `Layout/UiTheme.DangerLabel`(누를 수 있을 때만 위험색), `Layout/LogDeletePrompt.AllFailedLine`, `Server/Protocol/NewConversationRequest.Notice`, `Settings/UiDebugArgs`(`-confirmpreview` 읽기). 런타임(Assembly-CSharp): `GUI/Widgets/InlineConfirmCard`(설정 창 확인 카드 적어 두기 `Track`·`AnyOpen`, 확인 글자 보통 색 `danger: false`, 카드 안에서 제 높이 맞추기, `FindSource`·`SetNotice`), `GUI/SettingsUi/SettingsSaveStatusView`(하단 줄 규칙·언어 바꾸기 카드), `SettingController`(서버 연결 탭 [확인]·언어 확인 관문·`ConfirmLanguageRestart`), `SettingsLayoutCheck`(숨김 탭 이름 표 대조), 새 `GUI/SettingsUi/SaveInstantlyBadges`(배지 풍선·자비스 줄 배지), `GUI/Widgets/HoverHint`(스크롤 목록 밖이면 띄우지 않기), `JarvisTabController`(배지·안내 줄·허용 지우기 확인 카드), `VoiceTabController`(등록 지우기 확인 카드·M2·M5), `GUI/CharacterUi/CharacterMappingController`(확인 카드 한 장을 다시 배정·만든 것 지우기·부위 삭제가 함께 쓴다), `UiRuntimeBootstrap.Tray`(새 대화 확인 빼기)·`.Windows`(팝업 머리 손질), `GUI/Widgets/NewConversationPrompt`(이름만 남김), `GUI/Log/LogController.Deletion`(전체 삭제 실패 줄), 새 `GUI/Widgets/DialogHeadInset`, `JarvisHost/JarvisConfirmPanel`, `UiRuntimeBootstrap.DebugArgs`(`-confirmpreview` 걷기·`-settingstab` 항목마다 하단 줄 상태 한 줄). Task 0: 관리 패널 `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/panel_prefs.js` 한 줄(+ 관리 패널 번역 표 — 도구), `GUI/SettingsUi/AboutTabView`(연락처 줄 먼저 숨기기)와 새 EditMode `Settings/AboutCardSceneTests`(MainScene YAML을 읽는다). 도움말 요약본 `GUI/Guide/GuideViewer.Sections`(Task 1·2)와 새 EditMode `UiText/GuideSummaryTextTests`(요약본은 Assembly-CSharp라 소스 파일을 글로 읽는다). M3: `GUI/Lock/PowerController`·`Windows/Process/ProgramRebooter`·`GUI/Lock/LockController(.Panels)`(Task 4). **씬은 바꾸지 않는다** — 모두 런타임이다(새 확인 카드는 이미 있는 카드를 복제하고, 옛 새 대화 확인 카드 `Dimmers/NewConversationAlert`는 씬에 남아 쓰지 않는다 — 지우려면 베이크가 필요하다). 실빌드 확인은 확인용 빌드(제품 이름 `OpenMascotAI C5C6 Check`)·스크래치 포트 47545·`-panelports 47990-47993`·`-uitextdump`·`-confirmpreview`(확인 카드를 하나씩 펼쳐 찍기만 — 아무것도 누르지 않는다)·`-characteralert`로 손댄 탭의 기본·고급 × 한국어·영어 글과 새 확인 창을 모아 금지어를 센다. 스펙: `docs/superpowers/specs/2026-10-16-character-app-ui-design.md` §9(전부)·§4-1·§2-5·§5·§10·§11 C5·C6·§13·§14(19·22), 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §5-4·§6-1·§6-2.

**Tech Stack:** Unity 6000.3.5f2(C# — 순수 asmdef `OpenMascotAI.Layout`·`OpenMascotAI.Settings`·`OpenMascotAI.Server.Protocol` + Assembly-CSharp의 GUI, IL2CPP Win64), NUnit EditMode, Python 3.13(conda `ProjectLucia` — `scripts/i18n` 번역 도구, `scripts/ui` 정적 게이트, 확인 도구 `c5c6run.py`·`c5c6check.py`), 관리 패널 정적 테스트(pytest — Task 0a가 관리 패널 글 한 줄을 고친 뒤에도 준비와 같은 수 통과), PIL(캡처).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. **C4cd 계획(`docs/superpowers/plans/2026-10-22-character-app-c4cd-server-general-lock-update-help.md`)을 구현한 커밋 HEAD `cbaedd9c`(C4cd 일곱 커밋 `58f7486a..cbaedd9c`) 또는 그 뒤의 커밋에서 시작한다.** 확인: `Test-Path OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/GeneralTabModel.cs, OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs`가 모두 `True`이고 `Test-Path OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/ConfirmText.cs, OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveInstantlyBadges.cs`가 모두 `False`(이 계획을 아직 하지 않았다 — `True`면 누가 이미 한 것이니 멈추고 보고한다). 시작 전에 `git status --short`에 이 문서(아직 커밋하지 않았다면 `?? docs/superpowers/plans/2026-10-22-character-app-c5c6-save-confirm.md`)와 추적하지 않는 `result.json`(있다면) 말고는 없어야 한다(다른 일의 미커밋 변경이 이 계획의 커밋에 섞이지 않게 — 관리 패널 쪽 일이 `OpenMascotAI_Server/`·`scripts/ui`를 고치는 중이면 그 커밋이 끝날 때까지 기다린다). 이 계획이 고치는 클라이언트 밖 파일은 관리 패널 둘(Task 0a — `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/panel_prefs.js` 한 줄과 관리 패널 번역 표 `OpenMascotAI_Server/Ui/web/i18n/en.json`(도구))과 `scripts/ui/client_copy_gate.json`(Task 4의 도구 `--prune`)뿐이다 — 정적 게이트·번역 도구의 코드와 관리 패널의 다른 파일은 고치지 않는다.
- 이 계획의 모든 '바꾸기 전' 글은 HEAD `cbaedd9c`의 `git archive`(정적 게이트 파일만 작업 트리처럼 CRLF — 아래)에 준비·Task 0부터 차례로 적용하며 그 시점에 파일 안에서 줄 단위로도 글 조각으로도 정확히 한 번 나오는 것을 스크립트로 확인했다(아래 계획 검증 기록). **그 뒤 다른 일이 같은 파일을 고쳤으면 '바꾸기 전'이 맞지 않을 수 있다 — 실행 전에 각 Task의 '바꾸기 전'을 실제 글에서 한 번 더 확인하고, 맞지 않으면 짐작해 고치지 말고 그 자리의 실제 글을 보고 '바꾸기 전'만 실제 글로 맞춘다(바꾼 뒤의 뜻은 그대로) — 판단이 서지 않으면 멈추고 보고한다.** 같은 파일의 편집은 적힌 순서대로(위에서 아래로) 한다 — 뒤 편집의 '바꾸기 전'은 앞 편집이 끝난 글 기준이다. 새 파일은 처음부터 끝까지 블록 그대로 쓴다(고친 파일을 통째로 다시 쓰지 않는다).
- **줄끝**: 저장소는 LF(`.gitattributes` `* text=auto eol=lf` — `.ps1`·`.bat`·`.cmd`만 CRLF)이고 이 계획의 블록도 LF다. 이 PC에서 정적 게이트 `scripts/ui/check_client_copy.py --prune`은 `scripts/ui/client_copy_gate.json`을 **CRLF로 다시 쓴다**(파이썬 `write_text`) — 지금 작업 트리의 그 파일도 C4cd의 `--prune` 뒤라 CRLF일 수 있다(`git ls-files --eol`에 `w/crlf`; git은 커밋 때 LF로 맞추므로 저장소는 LF). 이 계획은 그 파일을 **손으로 고치지 않는다**(도구 `--prune`만 — Task 4) — 그래서 줄끝을 맞추는 단계가 없다. 계획에 없는 까닭으로 그 파일을 손으로 고쳐야 하게 되면(예외 항목을 더할 때 등) 고치기 바로 앞에 `& $PY -c "import pathlib; p = pathlib.Path('scripts/ui/client_copy_gate.json'); p.write_bytes(p.read_bytes().replace(b'\r\n', b'\n'))"`로 LF로 되돌린 뒤 고친다(Edit 도구는 CRLF 파일에서 LF 블록을 찾지 못한다 — C4b 구현 때 생긴 일). `git add` 때 'CRLF will be replaced by LF' 꼴의 경고가 나올 수 있다 — 괜찮다. 다른 파일은 도구가 LF로 쓴다(번역 도구는 `newline="\n"`). Git Bash의 `grep`은 CR을 숨겨 줄끝 확인에 쓰지 않는다 — `git ls-files --eol <경로>`로 본다.
- 표기: "편집 `경로`" = Edit 도구로 '바꾸기 전'을 '바꾼 뒤'로(여러 줄이면 묶음 전체가 한 번에 맞아야 한다), "새 파일 `경로`" = Write 도구로 그 내용 그대로, "채움 `이름`" = 저장소 밖(스크래치 폴더)에 그 이름으로 Write한 뒤 번역 도구 `fill client`에, "웹 채움 `이름`" = 같은 꼴로 `fill web`(관리 패널 번역 표 — Task 0a)에 넘긴다.
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY` — PowerShell `$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"`) — 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`. **번역 도구(`scripts/i18n/i18n_scan.py`)·정적 게이트(`scripts/ui/check_client_copy.py`)는 환경 변수 `PYTHONIOENCODING=utf-8`을 주고 돌린다**(이 PC의 cp949 콘솔에서 '−' 출력 때 멈춘다 — PowerShell `$env:PYTHONIOENCODING = "utf-8"`를 한 번 해 둔다). 관리 패널 테스트는 `OpenMascotAI_Server` 폴더에서 돈다(그 폴더의 `pytest.ini`).
- **번역 표(`OpenMascotAI_Client/Assets/Resources/Localization/en.json`)는 도구로만 바꾼다**(손 편집 금지). 글이 코드에서 바뀌는 자리(Task 0~4)마다 `sync`를 한 번 돈다(남은 옛 항목을 지우고 새 키를 빈 영어로 넣는다) — 그다음 `fill client`로 영어를 채운다. 확인은 `missing client`가 `[]`, `report`가 `OK`. 채움 파일은 `{"한국어 원문": "영어"}` 모양(문맥 키가 있으면 `[{"ko": …, "ctx": …, "en": …}]` 목록 모양 — Task 3), 한국어·기호를 글자 그대로(이스케이프 없이) 쓴다. 영어는 이 앱의 번역 표 관례대로 ' — ' 대신 ' - '를 쓰고, 버튼·창 이름은 번역 표에 이미 있는 영어와 같게([Cancel]·Chat history·Create expressions/motions·Clear all·Delete·control panel). 관리 패널 번역 표(`OpenMascotAI_Server/Ui/web/i18n/en.json`)는 Task 0a에서만 바뀐다(`web: +1 −1` — 고친 안내 하나, 영어는 옛 키의 것 그대로 `fill web`); 다른 Task는 `web: +0 −0`.
- 파일은 Edit·Write 도구로 고친다. **셸 heredoc으로 코드를 쓰지 않는다**(이 환경의 셸은 역슬래시를 바꿔 쓴다). 이 환경의 Write/Edit는 역슬래시-u 이스케이프(`\` 뒤 `u`와 16진 넷)를 풀어 저장한 사고가 있었다 — 이 계획의 코드 블록에는 그 꼴이 없다. C#의 `\n`·`\"`·`\\`는 그대로 쓴다.
- 클라이언트 규칙(`OpenMascotAI_Client/CLAUDE.md`): 네임스페이스 = 폴더, 순수 로직은 asmdef에 두고 EditMode 테스트, MonoBehaviour·런타임 UI는 Assembly-CSharp(런타임 생성 — 확인 카드는 이미 있는 카드를 복제하고, 배지는 씬 배지를 복제한다; 이름은 하단 줄 규칙·기동 자가 점검이 아는 꼴 — 확인 카드는 "…ConfirmCard"). 화면에 보이는 새 한국어는 `Loc.T`/`Loc.F`, 상수로 두는 문구는 선언 줄에 `// loc-key`, 화면에 안 보이는 한국어(로그·오브젝트 이름)는 `Debug.Log*` 안이거나 `// loc-ignore`. `Assets/Tests`는 번역 검사 밖이다. **IL2CPP**: `Process.Start`(UseShellExecute)·새 P/Invoke·런타임 리플렉션을 쓰지 않는다(이 계획은 셋 다 쓰지 않는다).
- **새 `.cs`에는 `.meta`를 계획에 적힌 GUID로 함께 만든다**(Write 도구, 아래 블록 그대로 — 스크립트 `.meta`는 Unity 6 꼴 두 줄, 끝 줄바꿈 없음). Unity 검사는 스크래치 사본에서 돌리므로 Unity가 만든 `.meta`는 실제 저장소로 오지 않는다. 커밋의 `git add`에 `.meta`를 함께 넣는다.
- **씬(`Assets/Scenes/MainScene.unity`)·프리팹은 바꾸지 않는다** — 베이커를 돌리지 않는다(옛 베이커 — 머리 주석에 '재실행 금지' — 는 물론, `SettingsLayoutBaker`·`SettingTabOrderBaker`도). 각 Task의 커밋에 씬이 들어가지 않는지 `git status --short`로 보고, Task 6이 사본의 씬이 실제 저장소와 같은지(바뀐 파일 0) 한 번 더 본다. **투명 창: 보이고 숨기는 것은 `SetActive`만**(알파 0 프레임 금지 — 확인 카드·하단 버튼·배지·실패 줄·풍선 모두). 말풍선 대사(`Live2D/ActionManager.cs` — 대화 기록 전체 삭제 실패의 말풍선 대사 1004도 그대로), 말풍선·입력창 머리 기준 배치, 대화 중 모션 쉬기는 손대지 않는다.
- **Unity는 실제 프로젝트가 아니라 스크래치 사본에서만 돌린다**(에디터가 실제 프로젝트를 열고 있어도 되게, 실제 `Library`를 건드리지 않게). 준비가 사본(`%TEMP%\omac7` 정션)·빌드 폴더(`%TEMP%\omac7b` 정션)·도우미 스크립트를 만든다(C4cd의 `omac6`·`omac6b`와 따로 — 남아 있어도 쓰지 않는다). 무거운 실행(Unity·빌드·실빌드)은 **한 번에 하나**, CPU를 제한한다 — **`ProcessorAffinity = 0xF`(논리 프로세서 4개)**, `PriorityClass = BelowNormal`, 모든 Unity 실행(테스트·빌드)에, Unity가 띄우는 컴파일러·IL2CPP 자식 프로세스까지(`Invoke-ScratchUnity`가 띄울 때 셸의 제한을 물려주게 한다). 이 PC는 무거운 부하에서 멈춘다 — 2026-10-22 하루에 세 번(IL2CPP 빌드 중 두 번 — `0xFFF`(12개) 09:23 버그체크 0x1E, `0xFF`(8개) 10:52 — 와 부팅 직후 유휴 때 한 번). Unity가 도는 동안 pytest·브라우저·다른 빌드도 겹쳐 돌리지 않는다(Task의 파이썬 명령은 Unity 명령이 끝난 뒤에). 실빌드 앱도 한 번에 하나다(앞 실행이 끝나 꺼진 뒤 다음). 다른 무거운 작업(다른 에이전트의 빌드·테스트·브라우저 확인)이 돌고 있으면 기다린다. Unity를 기다릴 때는 띄운 그 PID로만(`Invoke-ScratchUnity`가 `Unity PID …` 줄을 찍는다 — 이름으로 기다리지 않는다: 사용자의 Unity 에디터가 열려 있을 수 있다). **PC가 멈췄으면(무엇을 하던 중이든) 다시 켠 뒤**: ① 스크래치 사본을 통째로 지운다 — 정션을 거치지 말고 대상 폴더 `<스크래치>\c5c6unity`를 지운다(도우미 `c5c6unity.ps1`도 그 안이라 함께 지워진다); ② 스크래치 빌드 폴더 `<스크래치>\c5c6build`를 비운다; ③ 준비의 Step 1~3(폴더·정션 — 이미 있으면 그대로, 도우미, 첫 복사)을 다시 한다; ④ 멈춘 그 Step을 처음부터 다시 한다(Step 첫 줄의 `Sync-Scratch`가 사본을 그때의 실제 저장소로 맞춘다 — 커밋한 앞 Task는 다시 하지 않는다). 실제 프로젝트·저장소는 건드리지 않는다. 까닭: 멈출 때 쓰던 파일은 크기만 남고 내용이 0이 될 수 있고(NTFS는 파일 내용을 저널링하지 않는다), Unity의 증분 빌드·캐시는 크기·시각이 같으면 그 파일을 다시 쓰지 않는다 — 2026-10-22에 빌드 폴더의 `boot.config`가 그렇게 비어 확인용 빌드가 플립 모델로 떠 주 모니터 전체를 검게 덮었다. 그래서 빌드마다 `boot.config`의 `force-d3d11-bitblt-model=` 줄을 보고, 실빌드마다 투명 창 검사(주 모니터의 거의 검은 비율)가 돈다.
- **사용자의 실제 서버·관리 패널·데이터는 건드리지 않는다.** 실빌드 확인은 확인용 빌드(제품 이름 `OpenMascotAI C5C6 Check` — PlayerPrefs·LocalLow를 사용자 앱과 따로 쓴다)의 `settings.json`에 스크래치 포트 47545를 쓰고(아무도 듣지 않는다 — 서버가 꺼진 화면), 관리 패널은 검사 인자 `-panelports 47990-47993`로 아무도 듣지 않는 스크래치 포트만 보게 한다(관리 패널의 포트 3990~4009는 건드리지 않는다). 가짜 서버는 쓰지 않는다. 무인 확인은 **아무것도 누르지 않는다** — 확인 카드는 `-confirmpreview`가 펼쳐 찍고 접기만 하고(표정·모션 창의 미리보기는 [확인]도 접기만 한다), [지우기]·[등록 지우기]·[모두 지우기]·만든 것 [지우기]·부위 [삭제]·[전체 삭제]·[초기화]·[잠그기]·[서버 다시 시작]·[저장하고 다시 시작]·트레이 '새 대화 시작'·[관리 패널 열기]는 누르지 않는다(손으로 봐야 할 것은 사용자 실측 점검표로). 사용자의 캐릭터 앱이 켜져 있으면 확인용 빌드가 단일 인스턴스 가드로 끝나므로 멈추고 사용자에게 잠시 꺼 달라고 보고한다(대신 끄지 않는다).
- Expected의 EditMode 수는 준비에서 잰 기준선(`B` — C4cd 구현 커밋 `cbaedd9c`에서; C4cd 계획 끝의 기대값은 3572, 알려진 실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`(서드파티) 포함)에 더한 값이다 — 이 계획이 더하는 EditMode 테스트는 15개(Task 0 +1, Task 1 +7, Task 3 +6, Task 5 +1, Task 2·4 0). `scripts/i18n`·`scripts/ui` 테스트 수는 준비 Step 5에서 잰 수(`P passed, S skipped` — C4cd 끝 `277 passed, 3 skipped`) 그대로, 관리 패널 `tests/manager/test_web_ui_static.py`도 준비에서 잰 수(209) 그대로. 정적 게이트 기준치 51 + 예외 7(C4cd 끝 — Task 0·1·2·3 그대로) → 50(Task 4 — '이 동작만 기억합니다'가 고쳐짐) → 50(Task 5), 예외는 7 그대로.
- 추적하지 않는 `result.json`(저장소 루트 — 있다면)과 다른 일의 파일은 건드리지 않는다. `git add`는 각 Task에 적은 파일만. 푸시하지 않는다.
- 커밋 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.
- **개인정보**: 이 계획과 커밋에는 실제 주소·장치 이름·이 PC의 사설 주소를 쓰지 않는다(예시 주소는 문서용 `192.0.2.x`). 캡처·글 쏟기·로그 파일은 스크래치에만 둔다 — 화면에 사용자의 다른 창이 찍힐 수 있으므로 커밋하지 않고 보고에도 옮기지 않는다.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/panel_prefs.js`·`OpenMascotAI_Server/Ui/web/i18n/en.json` | 관리 패널 홈 '켜는 방법' 카드 안내 — "'{1}' 칸을 켜 두면"(Task 0a — C4cd 검토 I1), 번역 표는 도구 |
| `GUI/SettingsUi/AboutTabView.cs` | 정보 탭 — 옛 '문의' 머리와 주소 줄을 카드를 찾자마자(줄 검사보다 먼저) 숨기기(Task 0b — C4cd 검토 M1) |
| `Layout/SettingsFooterModel.cs` | 하단 줄 판정(순수 — Task 1): 상태 둘(`None`·`Unsaved` — 옛 `ServerApplyOnly` 없앰)과 글 "저장하지 않은 변경이 있어요", 저장할 것이 없는 탭 이름 표 `NoSaveTabNames`(Lock·Guide·About·Debug)·`IsNoSaveTab`·`MissingNoSaveTabs`, `Decide(noSaveTab, confirmOpen, dirty)`, 언어 바꾸기 확인 판정 `NeedsLanguageRestartConfirm` |
| `Settings/ConfirmText.cs` (새) | 새 확인 창 글(순수 — 스펙 §9-2): 언어 바꾸기(Task 1), 내 목소리 등록 지우기·자비스 허용 모두 지우기·만든 표정·모션 지우기·부위 삭제(Task 3), [취소] |
| `Settings/SettingLevels.cs`·`Settings/SettingsLayoutSpec.cs` | [서버 설정 적용] 줄 `Hidden`(서버 연결 카드의 포트(고급)가 보이는 줄의 꼬리가 되어 "고급" 소제목이 생긴다)·주석(Task 1) |
| `GUI/Widgets/InlineConfirmCard.cs` | 설정 창 확인 카드 적어 두기 `Track`·펼친 것이 있는가 `AnyOpen`(Task 1), 확인 글자 보통 색 `danger: false`·카드 안에서 제 높이 맞추기·`FindSource`·`SetNotice`(Task 4) |
| `GUI/SettingsUi/SettingsSaveStatusView.cs` | 하단 줄 규칙 — 확인 카드가 펼쳐진 동안 숨김(Task 1), 언어 바꾸기 카드(닫기 확인 카드 복제 — Task 2) |
| `GUI/SettingsUi/SettingController.cs`·`.Close.cs`·`.Tabs.cs`·`.ServerTab.cs` | 서버 연결 탭도 [확인]으로 저장(확인 잠금 없앰)·저장할 것이 없는 탭은 순수 표로(Task 1), [확인] 앞 언어 확인 관문·`ConfirmLanguageRestart`(Task 2) |
| `GUI/SettingsUi/SettingsLayoutCheck.cs` | 기동 자가 점검 — 숨김 탭 이름 표가 탭 목록과 맞는지(Task 1) |
| `GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` | '설정 초기화'·잠그기 확인 카드를 `Track`(Task 1) |
| `Settings/AppSettings.cs`·`Settings/SettingsService.cs`·`Settings/CharacterViewSnapshot.cs`·`GUI/CharacterUi/CharacterCardController.cs`·`GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs`·`Tests/…/SettingsServiceTests.cs` | 주석만 — 서버 칸 저장 경로·새 하단 줄 글(Task 1·2) |
| `GUI/SettingsUi/SaveInstantlyBadges.cs` (새) | '바로 저장' 배지 풍선 도움말(씬 배지 다섯 + 자비스 줄)·자비스 '자비스 모드 켜기' 줄 옆 배지(Task 2) |
| `GUI/Guide/GuideViewer.Sections.cs` | 도움말 탭 내장 요약본의 설정 창 저장 방식 글 — [확인]·[취소]·서버 연결 탭·저장할 것이 없는 탭·'바로 저장'(Task 1), 자비스 켜기 줄의 '바로 저장'·언어 바꾸기 확인(Task 2) — C4cd 검토 M2 |
| `GUI/Widgets/HoverHint.cs` | 대상이 스크롤 목록 안이면 보이는 칸 밖에서 띄우지 않기(Task 2) |
| `GUI/SettingsUi/JarvisTabController.cs` | 켜기 줄 배지와 안내 줄 "트레이·우클릭 메뉴에서도 켜고 끌 수 있어요."(Task 2), 허용 모두 지우기 확인 카드(Task 4) |
| `GUI/Bootstrap/UiRuntimeBootstrap.cs` | 배지 풍선 설치(Task 2), `-confirmpreview` 설치(Task 5) |
| `Layout/UiTheme.cs`·`Layout/LogDeletePrompt.cs`·`Server/Protocol/NewConversationRequest.cs` | 위험한 동작 버튼 글자 색 `DangerLabel`, 전체 삭제 실패 줄 `AllFailedLine`, 새 대화 안내(Task 3) |
| `GUI/SettingsUi/VoiceTabController.cs`·`.Flow.cs`·`.Status.cs` | 등록 지우기 확인 카드, 실패하면 실패 글·판정을 그대로(M2), 꺼진 [지우기]는 흐린 색(M5)(Task 4) |
| `GUI/CharacterUi/CharacterMappingController.cs`·`.AutoGenerate.cs`·`.Motions.cs` | 확인 카드 한 장을 다시 배정·만든 것 지우기·부위 삭제가 함께 쓰기(글·버튼 이름·색·할 일을 펼칠 때마다), 무인 미리보기 `PreviewConfirm`(Task 4) |
| `GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs`·`GUI/Widgets/NewConversationPrompt.cs` | 트레이·우클릭 '새 대화 시작'을 확인 없이, 옛 카드 배선 지움(이름 상수만 — 옛 베이커가 대조한다), 트레이 경로 주석을 지금 길로(Task 4) |
| `GUI/Lock/PowerController.cs`·`Windows/Process/ProgramRebooter.cs`·`GUI/Lock/LockController.Panels.cs`·`GUI/Lock/LockController.cs` | 옛 초기화·잠금 알림 팝업을 여는 죽은 길(`TurnResetMenu`·`AlertDisplayReset`·`OnLockAlertDimmer`) 지우기 — 직렬화 칸과 닫는 길은 남긴다(Task 4 — C4cd 검토 M3) |
| `GUI/Log/LogController.Deletion.cs` | 대화 기록 창 전체 삭제 실패 줄(Task 4) |
| `GUI/Widgets/DialogHeadInset.cs` (새)·`GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs` | 팝업 머리 제목 좌우를 ✕ 자리만큼 비우고 긴 제목은 칸 안에서 감아 줄이기(Task 4) |
| `JarvisHost/JarvisConfirmPanel.cs` | "이 동작만 기억해요"(Task 4) |
| `Settings/UiDebugArgs.cs`·`GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` | 검사 인자 `-confirmpreview`(읽기 — 순수, 걷기 — 런타임)·`-settingstab` 항목마다 하단 줄 상태 한 줄(Task 5) |
| `Assets/Tests/EditMode/…` | 새 `Settings/AboutCardSceneTests`(Task 0 — 처음부터 통과하는 씬 테스트); 고친 `Layout/SettingsFooterModelTests`·`Settings/SettingLevelsTests`·`UiText/PureUiTextDumpTests`, 새 `Settings/ConfirmTextTests`·`UiText/GuideSummaryTextTests`(Task 1); 고친 `Settings/ConfirmTextTests`·`Layout/UiThemeTests`·`Layout/LogDeletePromptTests`·`Server/NewConversationRequestTests`·`UiText/PureUiTextDumpTests`(Task 3); 주석만 `Jarvis/JarvisConfirmAllowTests`(Task 4); 고친 `Settings/UiDebugArgsTests`(Task 5) |
| `Assets/Resources/Localization/en.json`·`scripts/ui/client_copy_gate.json` | 도구가 고친다(Task 1~4 — 게이트는 Task 4의 `--prune`만; 관리 패널 번역 표는 Task 0a) |

(경로의 `Settings/…`·`Server/…`·`Layout/…`·`GUI/…`·`JarvisHost/…`는 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/…` 아래, `Tests/…`는 `OpenMascotAI_Client/Assets/Tests/EditMode/…` 아래. 새 `.cs`마다 `.meta`가 함께 있다. 씬·프리팹은 바뀌지 않는다 — 관리 패널은 Task 0a의 글 한 줄과 번역 표뿐이다.)

---

### 준비: 스크래치 Unity 사본·도우미·기준선과 '전' 세트

Unity 검사는 실제 프로젝트가 아니라 스크래치 사본에서 돌린다(작업 환경). 사본은 한 번 만들고, 검사 때마다 실제 저장소의 `Assets`·`Packages`·`ProjectSettings`를 사본에 맞춘 뒤(`/MIR` — 바뀐 파일만 복사) Unity를 배치로 한 번 돌린다. 스크래치패드 경로가 길어 Unity·IL2CPP가 260자를 넘을 수 있으므로 `%TEMP%\omac7`(사본)·`%TEMP%\omac7b`(빌드) 정션으로 짧게 부른다. 확인 도구는 C4cd의 셋(`c4cdunity.ps1`·`c4cdrun.py`·`c4cdcheck.py` — C4cd 계획 Task 0 Step 2의 블록)을 그대로 쓰고 이름·정션·제품 이름·지켜볼 로그 줄과, `c5c6run.py`의 투명 창 검사 시점 하나만 바꿨다 — '메인 화면' 그림을 첫 `-settingstab` 줄이 아니라 첫 `[DebugArgs] … shown` 줄에서 잡는다(이 계획의 실행 가운데 `-settingstab` 없이 `-confirmpreview`·`-characteralert`만 쓰는 것도 투명 창 검사를 받게). 시작 상태(C4cd 끝) 빌드로 이 계획이 바꿀 탭들과 영어 실패 알림의 지금 모습('전' 세트)을 먼저 남긴다.

**Files:** 저장소 변경 없음(스크래치만).

- [ ] **Step 1: 스크래치 폴더와 정션**

`<스크래치>`는 이 세션의 스크래치패드 폴더다(시스템 안내의 Scratchpad directory). PowerShell:

```powershell
$S = "<스크래치>\c5c6unity"; $SB = "<스크래치>\c5c6build"
New-Item -ItemType Directory -Force $S, $SB | Out-Null
if (-not (Test-Path "$env:TEMP\omac7")) { cmd /c mklink /J "$env:TEMP\omac7" "$S" }
if (-not (Test-Path "$env:TEMP\omac7b")) { cmd /c mklink /J "$env:TEMP\omac7b" "$SB" }
Get-Item "$env:TEMP\omac7", "$env:TEMP\omac7b" | Select-Object FullName, LinkType, Target
```

Expected: 둘 다 `LinkType`이 `Junction`이고 `Target`이 `<스크래치>\c5c6unity`·`<스크래치>\c5c6build`. (이미 다른 곳을 가리키면 `cmd /c rmdir "%TEMP%\omac7"`로 정션만 지우고 다시 만든다.)

- [ ] **Step 2: 도우미 스크립트와 확인 도구**

`<스크래치>\c5c6unity\c5c6unity.ps1`을 아래 내용으로 만든다(Write 도구 — 저장소 밖이라 커밋하지 않는다). C4cd 도우미와 같은 꼴(사본 맞추기·Unity 한 번(CPU 제한, 자식 프로세스까지)·결과 XML·컴파일 오류·바뀐 파일 보기)이고 정션 `omac7`·제품 이름 `OpenMascotAI C5C6 Check`만 다르다(베이크 도우미 셋은 그대로 두었다 — 이 계획은 쓰지 않는다; `Show-BakeChanges`만 Task 6이 사본과 실제 저장소가 같은지 보는 데 쓴다).

```powershell
# c5c6unity.ps1 — 캐릭터 앱 C5·C6 계획의 Unity 검사 도우미(스크래치 전용 — C4cd의 c4cdunity.ps1과 같고 정션·제품 이름·주석만 C5·C6). 쓰는 법: . "<스크래치>\c5c6unity\c5c6unity.ps1"
# 실제 저장소의 클라이언트를 스크래치 사본에 맞추고(Sync-Scratch), Unity를 배치로 한 번 돌리며(Invoke-ScratchUnity — CPU 제한: 논리 프로세서 4개·낮은 우선순위,
# 자식 프로세스까지), 결과 XML을 읽는다(Read-TestRun).
# C5·C6는 씬을 굽지 않는다 — Show-BakeChanges·Test-FileSame·Copy-BakedFile은 C4cd 도우미 그대로 두었다(쓰지 않는다).
$Repo   = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$Live   = "$Repo\OpenMascotAI_Client"
# %TEMP%는 8.3 짧은 이름(사용자 이름이 길면 "…~1" 꼴)일 수 있다 — Unity에 짧은 이름 경로를 주면 에디터의 Resources.Load가 null을 돌려
# GraphicsPresetDesignTests 등 9개가 실패한다(2026-10-16 확인). 그래서 긴 이름으로 바꾼 정션 경로를 Unity에 준다.
$Tmp    = (Get-Item $env:TEMP).FullName
$Proj   = "$Tmp\omac7\OpenMascotAI_Client"     # 정션 경로(긴 이름) — Unity에는 늘 이 경로를 준다
$Unity  = "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe"
$Scene  = "Assets\Scenes\MainScene.unity"
$Prefab = "Assets\Prefabs\DownLoad.prefab"     # 받기 프리팹 — C5·C6는 고치지 않는다

function Sync-Scratch {
  foreach ($d in "Assets", "Packages", "ProjectSettings") {
    robocopy "$Live\$d" "$Proj\$d" /MIR /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy 실패($d): 종료 코드 $LASTEXITCODE" }
  }
  # ReleaseLayoutTests가 <프로젝트>\..\scripts\package-release.ps1을 읽는다 — 저장소와 같은 자리(사본 옆)에 둔다
  robocopy "$Repo\scripts" "$Tmp\omac7\scripts" package-release.ps1 /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
  if ($LASTEXITCODE -ge 8) { throw "robocopy 실패(scripts): 종료 코드 $LASTEXITCODE" }
  # 사본은 제품 이름을 따로 쓴다 — 같으면 사본의 Unity(EditMode의 TestResults.xml)와 확인용 빌드가 사용자 앱의 LocalLow 폴더(persistentDataPath)와
  # PlayerPrefs 레지스트리 키를 함께 쓴다. exe 이름·창 고르기·단일 인스턴스 뮤텍스는 제품 이름을 쓰지 않는다.
  $ps = "$Proj\ProjectSettings\ProjectSettings.asset"
  $t = [IO.File]::ReadAllText($ps)
  $u = $t -replace '(?m)^  productName: OpenMascotAI$', '  productName: OpenMascotAI C5C6 Check'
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
  # CPU 제한 — 논리 프로세서 4개(0xF)·낮은 우선순위(이 PC는 무거운 부하에서 멈춘다 — 2026-10-22 계획 확인 중 IL2CPP 빌드 넷 가운데 둘에서 꺼졌다:
  # 0xFFF(12개) 09:23 버그체크 0x1E, 0xFF(8개) 10:52, 그리고 부팅 직후 유휴 때 한 번). 이 셸의 제한을 잠깐 같게 두고 띄운다 — Unity가 첫 순간부터, 그리고 Unity가 띄우는 컴파일러·IL2CPP·셰이더 자식 프로세스도
  # 만들어질 때 그 제한을 물려받는다(띄운 뒤에만 걸면 그 사이에 뜬 자식이 빠진다). 셸의 원래 값은 바로 되돌린다.
  $me = [Diagnostics.Process]::GetCurrentProcess()
  $oldAffinity = $me.ProcessorAffinity; $oldPriority = $me.PriorityClass
  try {
    $me.ProcessorAffinity = 0xF; $me.PriorityClass = "BelowNormal"
    $p = Start-Process -FilePath $Unity -ArgumentList (@("-batchmode", "-projectPath", $Proj) + $UnityArgs) -PassThru
  } finally { $me.ProcessorAffinity = $oldAffinity; $me.PriorityClass = $oldPriority }
  $p.ProcessorAffinity = 0xF
  $p.PriorityClass = "BelowNormal"
  # 기다림은 이 PID로만(이름으로 기다리지 않는다 — 사용자의 Unity 에디터가 열려 있을 수 있다)
  Write-Host ("Unity PID {0} · affinity 0x{1:X} · {2}" -f $p.Id, [int64]$p.ProcessorAffinity, $p.PriorityClass)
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
$f = "<스크래치>\c5c6unity\c5c6unity.ps1"
Set-Content -Path $f -Value (Get-Content -Raw -Encoding UTF8 $f) -Encoding UTF8 -NoNewline
. $f; Read-TestRun "$Proj\Logs\없음.xml"
```

Expected: `결과 XML 없음 — 컴파일 실패일 수 있다(로그의 error CS를 본다)`(글자가 깨지지 않는다).

확인 도구 둘도 지금 만든다(Write — 커밋하지 않는다, 이 준비와 Task 6·7이 쓴다). `<스크래치>\c5c6run.py` — 빌드 폴더 exe 옆에 확인용 `settings.json`(서버 주소 비움·포트 47545 — 아무도 듣지 않는 스크래치 포트, 자비스·파일 색인·업데이트 확인 끔, 칸 하나씩 `--set`)을 쓰고 인자를 주어 띄운 뒤 로그의 `shown rect=` 줄(`[DebugArgs]`·`[IntroDump]`)마다 그 사각형만 캡처하고(`--shots`), 기대한 줄 수를 보면 끈다. 로그에 있어야 할 글·없어야 할 글(`--log-has`·`--log-lacks`)과 투명 창(주 모니터의 거의 검은 비율 — 그림은 저장하지 않는다)도 본다. 화면을 누르거나 글을 치지 않는다:

```python
# c5c6run.py — 캐릭터 앱 C5·C6 실빌드 확인·'전'·'후' 캡처(스크래치 전용, 커밋하지 않는다 — C4cd의 c4cdrun.py와 같고, 지켜볼 로그 줄과 투명 창 검사의
# '메인 화면' 시점만 다르다: 첫 -settingstab 줄이 아니라 첫 [DebugArgs] shown 줄 — -confirmpreview·-characteralert만 쓰는 실행도 검사를 받는다).
# 스크래치 빌드 폴더의 exe 옆에 확인용 settings.json을 쓰고(서버 주소 비움·포트 47545(스크래치 포트 — 사용자의 서버 3545가 아니다)·자비스·업데이트 확인 끔,
# '고급 설정 보기' 저장값은 --advanced, 칸 하나씩 --set — 사용자 설정은 건드리지 않는다), 인자를 주어 띄운 뒤 로그의
# "[DebugArgs] … shown rect=x0,y0,x1,y1" 줄마다 그 사각형만 캡처한다(--shots — 창 밖 바탕화면은 찍지 않는다).
# 끝나는 조건: 기대한 "shown" 줄 수(--expect)를 다 보거나 --seconds가 지나면 프로세스를 끈다. 로그에 있어야 할 글(--log-has)·없어야 할 글(--log-lacks)을 보고,
# 마지막에 확인할 로그 줄을 요약한다(주소가 든 줄은 옮기지 않는다 — 요약은 표식 줄만).
# 투명 창 검사(늘 — 창 사각형 캡처로는 보이지 않는다): 띄우기 전과 메인 화면이 뜬 뒤(첫 "[DebugArgs] … shown" 줄) 주 모니터 전체를 잡아
# 거의 검은 픽셀의 비율(1/8로 줄여 채널 최댓값 < 12)을 재고, BLACK_RISE 이상 오르면 실패한다 — 투명 창이 깨지면(예: 플립 모델 스왑체인) 앱이 주 모니터를
# 검게 덮는다(2026-10-22 — 빌드 중 PC가 멈춰 비어 버린 boot.config). 화면 그림은 저장하지 않는다(사용자의 다른 창이 비친다 — 비율만 쓴다).
# 사용: python c5c6run.py <빌드 폴더> <출력 폴더> <이름> [--lang ko|en] [--advanced] [--set 경로=JSON값 …] [--expect N] [--seconds S] [--shots]
#                        [--log-has 글 …] [--log-lacks 글 …] -- <앱 인자…>
#   예: --set server.ip=s:192.0.2.1 --set graphics.presetId=6   (값은 JSON, 글은 앞에 s: — PowerShell이 따옴표를 먹지 않게)
import argparse
import json
import os
import re
import subprocess
import sys
import time

SHOWN = re.compile(r"\[(DebugArgs|IntroDump|Handoff)\] (\S+)(?: (\S+))? shown rect=(-?\d+),(-?\d+),(-?\d+),(-?\d+)")
WATCH = ("[SettingsView]", "[SettingsLayout]", "[UiTextDump]", "[DebugArgs]", "[Intro] 원인 화면", "[SettingsSaveStatus]", "[VoiceTab]", "[JarvisTab]",
         "[CharacterMapping]", "[UiBootstrap] 팝업 머리", "[UiBootstrap] 잠금 탭", "[UiBootstrap] 서버 탭", "[UiBootstrap] '설정 초기화'",
         "[UiBootstrap] 화자 카드", "[UiBootstrap] 자비스 배선", "[UiBootstrap] 새 대화")
BLACK_MAX = 12      # 채널 최댓값이 이보다 작으면 '거의 검정'
BLACK_RISE = 0.25   # 띄우기 전보다 거의 검은 비율이 이만큼 이상 오르면 투명 창이 깨진 것으로 본다


def black_ratio(image_grab):
    """주 모니터(ImageGrab.grab()의 기본 — 주 모니터만)의 거의 검은 픽셀 비율. 1/8로 줄여(8×8 평균) 센다. 그림은 메모리에서만 쓰고 저장하지 않는다."""
    small = image_grab.grab().convert("RGB").reduce(8)
    px = list(small.getdata())
    return sum(1 for r, g, b in px if max(r, g, b) < BLACK_MAX) / max(1, len(px))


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
    from PIL import ImageGrab
    grab = ImageGrab
    black_before = black_ratio(grab)   # 투명 창 검사 — 띄우기 전 주 모니터
    black_main = None                  # 메인 화면이 뜬 뒤(첫 [DebugArgs] shown 줄)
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
                tag = (m.group(2).strip("-") + ("_" + m.group(3) if m.group(3) else "")).replace("/", "_").replace("+", "_")
                x0, y0, x1, y1 = (int(m.group(i)) for i in range(4, 8))
                if a.shots and x1 > x0 and y1 > y0:
                    grab.grab(bbox=(x0, y0, x1, y1)).save(os.path.join(a.out, f"{a.name}_{seen:02d}_{tag}.png"))
                if black_main is None and m.group(1) == "DebugArgs":
                    black_main = black_ratio(grab)   # 메인 화면 — 투명 창이면 바탕화면이 그대로 비친다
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
    if black_main is None:
        print(f"  투명 창 검사: 띄우기 전 {black_before:.3f} → 메인 화면 그림 없음([DebugArgs] shown 줄이 없다)")
    else:
        rise = black_main - black_before
        verdict = "통과" if rise < BLACK_RISE else f"실패 — 주 모니터가 검게 덮였다(투명 창이 깨짐: boot.config의 force-d3d11-bitblt-model 등)"
        print(f"  투명 창 검사: 거의 검은 비율 띄우기 전 {black_before:.3f} → 메인 화면 {black_main:.3f}(+{rise:.3f}, 기준 +{BLACK_RISE}) — {verdict}")
        if rise >= BLACK_RISE:
            bad = True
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

`<스크래치>\c5c6check.py` — 글 쏟기 파일의 자리별 수·표지 없는 줄·있어야 할/없어야 할 글(글 통째로 같은 것)·자리, 자리별로 있어야 할 글(`--where-has 자리=글` — 그 자리의 글 가운데 하나가 품으면 된다)과 없어야 할 글(`--where-lacks 자리=글` — 그 자리의 어느 글도 품지 않아야 한다), 금지어 위반 — 그리고 `--zero 자리`(앞부분이 같은 자리의 금지어 위반이 0이어야 한다 — 이 단계가 손댄 탭·창의 기본 보기와 새 확인 창):

```python
# c5c6check.py — 캐릭터 앱 C5·C6 글 쏟기 파일 확인(스크래치 전용, 커밋하지 않는다 — C4cd의 c4cdcheck.py와 같다).
# 글 쏟기(-uitextdump) 파일을 읽어 자리별 글 수, 단계 표지 없는 줄("unclassified"), 있어야 할 글·없어야 할 글, 있어야 할 자리·없어야 할 자리,
# 금지어 검사(scripts/ui/check_simple_view.py) 결과를 자리·규칙별로 센다. 실패(표지 없는 줄이 있거나, 있어야 할 글·자리가 없거나, 없어야 할 글·자리가
# 있거나, --zero 자리의 금지어 위반이 0이 아니면) 종료 코드 1. --where-has 자리=글 은 그 자리(예: settings/Menu)의 글 가운데 하나가 그 글을 품어야 한다
# (부분 일치). --where-lacks 자리=글 은 그 반대 — 그 자리의 어느 글도 그 글을 품지 않아야 한다(예: 정보 탭에 '@' — 개인 연락처가 화면 글로 남지 않았다).
# --zero 자리 … 는 그 자리(앞부분 일치 — 예: settings/Menu)의 금지어 위반이 0이어야 한다(이 단계가 끝낸 탭의 기본 보기 — 스펙 §11의 4).
# 사용: python c5c6check.py <저장소 루트> <파일> [--present 글 …] [--absent 글 …] [--where 자리 …] [--no-where 자리 …] [--where-has 자리=글 …]
#                           [--where-lacks 자리=글 …] [--zero 자리 …]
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
    p.add_argument("--where-lacks", nargs="*", default=[])
    p.add_argument("--zero", nargs="*", default=[])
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
    for pair in a.where_lacks:
        w, _, t = pair.partition("=")
        hit = [have for have in by_where.get(w, set()) if t in have]
        if hit:
            print(f"  {w}에 없어야 할 글이 있다: {t} — {hit[0][:80]!r}")
            bad = True
    vs = c.check_items([i for i in items if i.get("text")], c.load_terms())
    print(f"금지어 위반 {len(vs)}건")
    print("  자리별:", collections.Counter(v.where for v in vs).most_common())
    print("  규칙별:", collections.Counter(f"{v.lang}:{v.rule_id}" for v in vs).most_common(20))
    for z in a.zero:
        hit = [v for v in vs if v.where.startswith(z)]
        for v in hit:
            print(f"  {z}의 금지어: {v.lang} [{v.rule_id}] {v.match!r} — {v.snippet!r}")
        if hit:
            bad = True
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
```

- [ ] **Step 3: 첫 복사(한 번만)**

실제 클라이언트 폴더를 통째로(빌드 산출물·임시 폴더 빼고, `Library` 포함 — 처음 가져오기를 줄인다) 사본으로 복사한다. 수 GB라 몇십 초 걸린다. 에디터가 실제 프로젝트를 열고 있으면 `Library`의 잠긴 파일 몇 개가 실패로 남을 수 있다(종료 코드 8 이상) — Unity가 다시 만드므로 괜찮다.

```powershell
. "<스크래치>\c5c6unity\c5c6unity.ps1"
robocopy $Live $Proj /E /XD Temp Logs Builds Build obj .vs UserSettings /XF *.csproj *.sln *.log /NFL /NDL /NJH /NJS /NP /R:1 /W:1
Test-Path "$Proj\Assets\Scripts\OpenMascotAI\GUI\SettingsUi\AboutTabView.cs", "$Proj\Assets\StreamingAssets\Vad\silero_vad.onnx"
```

Expected: `True`·`True`(둘째 — 말 시작·끝 감지 파일이 사본에도 있다: 확인용 빌드가 시작할 때 그 파일을 인터넷에서 내려받지 않는다. `False`면 실제 저장소에도 없는 것이니 멈추고 보고한다). robocopy의 종료 코드는 0~7이 성공이다(1 = 파일을 복사함 — 실행 도구가 "exit code 1"을 실패로 보여도 괜찮다).

- [ ] **Step 4: EditMode 기준선(스크래치 사본, 시작 커밋 그대로)**

```powershell
. "<스크래치>\c5c6unity\c5c6unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c5c6_base.xml", "-logFile", "$Proj\Logs\c5c6_base.log")
Read-TestRun "$Proj\Logs\c5c6_base.xml"
Select-String -Path "$Proj\Logs\c5c6_base.log" -Pattern "Saving results to"
```

Expected: `Saving results to` 두 줄 — 테스트 러너가 늘 남기는 사본(`…\LocalLow\MelissaIndustry\OpenMascotAI C5C6 Check\TestResults.xml` — 끝이 `\OpenMascotAI\TestResults.xml`이면 사본의 제품 이름이 바뀌지 않은 것이니 멈추고 `Sync-Scratch`를 본다)과 `-testResults`의 `c5c6_base.xml`. `failed=1`이고 실패 줄은 `FAILED …OrtUnityEnvTest.GetOrtLibPathExists`(서드파티 기존) 하나. `total`을 이 계획의 기준선 `B`로 적어 둔다(C4cd 계획 끝의 기대값 3572). 실패가 `GraphicsPresetDesignTests`·`FrameLimitMigrationRulesTests`(9개)나 `ReleaseLayoutTests.PackageScript_*`(3개)로 더 나오면 사본 환경 문제다 — 앞의 것은 Unity에 8.3 짧은 이름 경로를 준 것(`$Proj`가 `~1` 꼴인지 본다), 뒤의 것은 `Sync-Scratch`가 `scripts\package-release.ps1`을 사본 옆에 두지 않은 것. 첫 실행은 사본의 가져오기·컴파일 때문에 오래 걸린다(시간 초과 40분, 넘으면 `-TimeoutMin 90`으로 한 번 더).

- [ ] **Step 5: 스크립트 게이트·번역 표·관리 패널 테스트 기준선**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
git ls-files --eol scripts/ui/client_copy_gate.json
git rev-parse --short HEAD
```

Expected: 마지막 줄은 이 계획의 시작 커밋 — `cbaedd9c`(또는 그 뒤의 커밋)를 적어 둔다(Task 6 Step 2가 씬·프리팹이 그대로인지 이 커밋과 견준다). 모두 통과 — 수를 `P passed, S skipped`로 적어 둔다(C4cd 끝 `277 passed, 3 skipped` — playwright가 없는 환경이라 건너뜀이 있다; 이 계획은 이 수를 바꾸지 않는다); `report` `OK`(번역 표 캐릭터 앱 1018개·관리 패널 1702개); 정적 게이트 `위반 58건 · 기준치 51건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`(C4cd 끝 — 관리 패널 쪽 일이 `scripts/ui/terms.json`을 바꿨으면 수가 다를 수 있다: 그때는 그 수를 출발점으로 적고, 아래 Task의 '고쳐짐' 항목이 같은지만 본다); 관리 패널 정적 테스트 모두 통과(`N passed` — 수를 적어 둔다, C4cd 끝 209). 마지막 줄은 `i/lf … w/crlf …` 또는 `w/lf`다 — 어느 쪽이어도 된다(이 계획은 그 파일을 손으로 고치지 않는다). 관리 패널 테스트가 실패하면 그쪽 일이 끝나지 않은 것이니 이 계획을 시작하지 않는다.

- [ ] **Step 6: 시작 상태 Win64 빌드(스크래치 사본 → 스크래치 빌드 폴더)**

빌드 출력도 짧은 정션으로(IL2CPP 산출물 경로 260자). 확인용 빌드의 제품 이름은 `Sync-Scratch`가 사본에서만 `OpenMascotAI C5C6 Check`로 바꿔 둔다(exe 이름은 그대로 `OpenMascotAI.exe`).

```powershell
. "<스크래치>\c5c6unity\c5c6unity.ps1"
Sync-Scratch
Select-String -Path "$Proj\ProjectSettings\ProjectSettings.asset" -Pattern "^  productName:"
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$Tmp\omac7b", "-logFile", "$Proj\Logs\c5c6_start_build.log") -TimeoutMin 60
Select-String -Path "$Proj\Logs\c5c6_start_build.log" -Pattern "\[PlayerBuild\]"
Show-CompileErrors "$Proj\Logs\c5c6_start_build.log"
Test-Path "<스크래치>\c5c6build\OpenMascotAI_Data\StreamingAssets\Vad\silero_vad.onnx"
Select-String -Path "<스크래치>\c5c6build\OpenMascotAI_Data\boot.config" -Pattern "^force-d3d11-bitblt-model" | ForEach-Object { $_.Line }
```

Expected: `productName: OpenMascotAI C5C6 Check`, `[PlayerBuild] Succeeded errors=0 …`, `error CS` 없음, `True`(빌드에 말 시작·끝 감지 파일이 들어 있다); 그 뒤 줄 `force-d3d11-bitblt-model=`(투명 창 전제 — 플립 모델이 아닌 비트블트 스왑체인. 없으면 확인용 빌드가 화면 전체를 검게 덮는다: 빌드 중 PC가 멈추면 `boot.config`가 크기만 남고 내용이 0이 될 수 있고, 증분 다시 빌드는 크기·시각이 같은 그 파일을 다시 쓰지 않는다 — 그때는 실빌드를 띄우지 말고 머리글의 'PC가 멈췄으면' 순서대로 사본을 지우고 빌드 폴더를 비운 뒤 이 Step을 처음부터 다시 한다). 빌드 폴더 `<스크래치>\c5c6build`에 `OpenMascotAI.exe`가 있다.

- [ ] **Step 7: 실빌드 준비 — 확인, 변수**

먼저 확인한다: ① 사용자의 캐릭터 앱이 켜져 있지 않아야 한다 — `Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Select-Object Id, Path`에 `c5c6build`가 아닌 경로가 보이면 멈추고 사용자에게 잠시 꺼 달라고 보고한다(사용자 앱을 대신 끄지 않는다). 다른 Unity(`Get-Process Unity`)가 돌고 있으면 끝날 때까지 기다린다. ② 스크래치 포트 47545·47990~47993을 다른 프로그램이 쓰지 않는다: `Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue`가 비어 있어야 한다(무엇이 있으면 멈추고 보고한다 — 그 프로그램을 끄지 않는다). 무인 확인은 아무것도 누르지 않는다(작업 환경). 앱은 바탕화면 위에 1~2분씩 뜬다(누르지 않는다). 실행은 한 번에 하나다 — `c5c6run.py`는 끝날 때 앱을 끈다. `c5c6run.py`는 매 실행 투명 창 검사 줄(`투명 창 검사: … — 통과`)을 찍고, 주 모니터의 거의 검은 비율이 +0.25 이상 오르면 그 실행을 실패로 한다 — 실패하면 그 빌드로 더 띄우지 말고 `boot.config`(Step 6)부터 본다. 매 실행의 첫 `shown`은 시작 화면 원인 화면(`[IntroDump] intro/…` — 서버 꺼짐. 이 줄은 검사 인자 `-uitextdump`가 있을 때만 찍힌다 — 그래서 이 계획의 실행은 모두 글 쏟기를 함께 하고, `--expect`는 이 줄을 센 수다)이고, 30초 뒤 메인 화면이 뜬 다음 검사 인자가 돈다. `-settingstab`의 항목은 탭 이름(서버 연결 = `Server`, 일반 = `Etc`, 잠금 = `Lock`, 소리·마이크 = `Voice`, 자비스 = `Jarvis`, 도움말 = `Guide`, 정보 = `About`) 뒤에 `m`(가운데로 스크롤)·`b`(맨 아래로)를 붙인 것이다. 글 쏟기의 자리 이름은 페이지 이름이다(서버 연결 = `settings/Monitoring`, 일반 = `settings/Etc` — 옛 이름 그대로, 하단 줄·탭 목록·제목줄 = `settings/chrome`).

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $B = "<스크래치>\c5c6build"; $O = "<스크래치>\c5c6out"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$PP = @("-panelports", "47990-47993", "-guidebuiltin")
$W = "$O\before"
$TB = @("-settingstab", "Server,Etc,Etcb,Lock,Voice,Jarvis,Guide,About", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$TBA = @("-settingstab", "Server,Serverb,Jarvisb", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$AL = @("-characteralert", "-characteralertdelay", "10")
```

- [ ] **Step 8: 실빌드 '전' 세트 — 손댈 탭의 기본·고급 보기와 영어 실패 알림(이 계획이 바꾸기 전)**

확인용 설정은 서버 포트 47545(아무도 듣지 않는다)라 시작 화면이 원인 화면 '서버가 꺼져 있어요'를 보이다 30초 뒤 스스로 넘어가고, 그 뒤 설정 창이 탭을 차례로 연다. 이 빌드에는 `-confirmpreview`가 없다(이 계획이 더한다) — 새 확인 창의 '전'은 '확인 없이 바로 지운다'라 그림이 없다. 대신 지금 모습을 남긴다: 서버 연결 탭 하단의 잠긴 [확인]과 안내 줄 "'서버 연결' 탭은 [서버 설정 적용]으로 저장해요", 고급 보기 연결 카드 맨 아래 [서버 설정 적용], 잠금 탭 하단의 [확인]·[취소], 자비스 탭 맨 위 안내 "켜고 끄면 바로 저장돼요. 트레이·우클릭 메뉴에서도 켜고 끌 수 있어요."(배지 없음), 영어 실패 알림 제목 "Import character"와 ✕의 간격.

```powershell
& $PY "<스크래치>\c5c6run.py" $B $W b_ko --shots --expect 9 --seconds 150 -- -uitextdump "$W\b_ko.json" @PP @TB
& $PY "<스크래치>\c5c6run.py" $B $W b_en --shots --expect 9 --seconds 150 -- -uilang en -uitextdump "$W\b_en.json" @PP @TB
& $PY "<스크래치>\c5c6run.py" $B $W ba_ko --shots --expect 4 --seconds 150 -- -uiview advanced -uitextdump "$W\ba_ko.json" @PP @TBA
& $PY "<스크래치>\c5c6run.py" $B $W bal_en --shots --expect 3 --seconds 150 -- -uilang en -uitextdump "$W\bal_en.json" @PP @AL
foreach ($n in "b_ko", "b_en") { & $PY "<스크래치>\c5c6check.py" $R "$W\$n.json" --where settings/Monitoring settings/Etc settings/Lock settings/Voice settings/Jarvis settings/Guide settings/About }
& $PY "<스크래치>\c5c6check.py" $R "$W\b_ko.json" --present "'서버 연결' 탭은 [서버 설정 적용]으로 저장해요" "켜고 끄면 바로 저장돼요. 트레이·우클릭 메뉴에서도 켜고 끌 수 있어요."
& $PY "<스크래치>\c5c6check.py" $R "$W\ba_ko.json" --where settings/Monitoring settings/Jarvis
& $PY "<스크래치>\c5c6check.py" $R "$W\bal_en.json" --where-has "alert/character=Import character"
```

Expected: 모든 실행의 `투명 창 검사` 줄이 `통과`(오름 +0.25 미만)이고, `b_ko`·`b_en`은 `shown 9개`(시작 화면 1 + 설정 창 8), `ba_ko`는 `shown 4개`(시작 화면 1 + 3), `bal_en`은 `shown 3개`(시작 화면 1 + 접힌 알림 + 펼친 알림), 네 실행 모두 `Exception 줄 0개`, c5c6check 다섯 모두 종료 코드 0(표지 없는 줄 0, 옛 안내 두 줄이 지금 화면에 있다, 영어 알림 제목이 있다). 금지어 위반은 기준이라 실패로 세지 않는다 — 자리별 수(c5c6check의 `자리별:`·`규칙별:` 줄)를 보고에 적는다(Task 7의 표 '전' 칸 — C4b·C4cd 끝 기준으로 이 일곱 탭의 기본 보기는 0이다). 로그의 `[SettingsView] 설치 — … "고급" 소제목 N곳` 줄의 N을 적어 둔다(C4cd 끝 4 — Task 1 뒤 5가 된다). `<스크래치>\c5c6out\before\`의 그림(`b_ko_02_settingstab_Server.png` 꼴 — 창 사각형만)은 Task 7에서 '후'와 나란히 본다.

- [ ] **Step 9: 정리**

스크래치 빌드만 끈다(경로로 골라 사용자 앱을 끄지 않게):

```powershell
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c5c6build*" } | Stop-Process
Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue
```

Expected: 마지막 줄이 비어 있다. 빌드 폴더의 확인용 `settings.json`은 Task 7 끝에 지운다.

---

### Task 0: C4cd 검토 후속 — 관리 패널 '켜는 방법' 카드 조사(I1), 정보 탭 연락처 줄을 검사보다 먼저 숨기기(M1) — 커밋 둘

C4cd 코드 검토(`58f7486a..cbaedd9c`, 승인)가 남긴 것 가운데 C5·C6의 화면과 상관없는 둘을 다른 일보다 먼저, 커밋 둘로 따로 고친다(C4cd의 0a·0b와 같은 꼴 — 이 둘만 따로 내보낼 수 있다). 검토의 나머지 둘은 그 화면을 고치는 Task에 넣었다 — M2(도움말 내장 요약본의 저장 방식 글)는 Task 1·2, M3(옛 초기화·잠금 알림 팝업을 여는 죽은 길)는 Task 4. **0a**(관리 패널 — 커밋 하나): 홈 '켜는 방법' 카드 안내 "캐릭터 앱은 따로 켭니다 — 캐릭터 앱 설정 '{0}' 탭의 '{1}'을 켜 두면 …"의 {1}이 C4cd에서 'Windows를 켜면 함께 켜기'(관리 패널 `client_screens.js` — 캐릭터 앱 칸 이름)가 되어 화면에 "…함께 켜기'을 켜 두면"으로 보인다(조사가 받침 없는 말 뒤에 '을'). 이름 뒤에 고정 낱말 '칸'을 두어 조사가 이름에 기대지 않게 한다 — "'{1}' 칸을 켜 두면"(관리 패널 `js/tabs/devices/remote.js`의 "'{1}' 칸에 넣으세요"와 같은 꼴). 영어는 그대로(번역 키만 새 글 — `sync`가 옛 키를 지우고 새 키를 넣는다). 다른 "'{N}'+조사" 자리(내 목소리 인식 모델이·시작을·…허용을·성능·메모리가·마이크를·…(NVIDIA 전용, 선택)을)는 지금 값에 맞는 조사라 그대로다(조정자가 클라이언트·관리 패널 전체를 대조했다 — 일반 검사 테스트는 두지 않는다). **0b**(캐릭터 앱 — 커밋 하나): 정보 탭 배치(`GUI/SettingsUi/AboutTabView.Install`)는 쓰는 줄(배너·이름과 버전·라이선스·링크·개발자 표기·접힘 머리) 가운데 하나라도 없으면 경고 한 줄과 함께 배치를 통째로 건너뛰는데, 옛 '문의' 머리와 주소 줄(email)을 숨기는 일이 그 검사 뒤(`Build`)에 있어 줄 이름 하나만 바뀌어도 개인 주소 줄이 화면에 되살아난다. 카드를 찾자마자 두 줄을 먼저 숨기고(`HideContactRows`) 그다음 검사·배치를 한다. 줄 이름은 새 EditMode 씬 테스트(`Settings/AboutCardSceneTests` — MainScene YAML을 읽는 `RowTemplateSceneTests`와 같은 꼴)가 씬과 맞춘다: 정보 카드 `ContentArea/About/Viewport/Content/Card`의 직계 자식에 Profile·Title·License·github·name·Use License·Contact·email이 있다(소개 한 줄 `ViewRow_AboutIntro`는 런타임 줄이라 씬에 없다). **이 테스트는 처음부터 통과한다** — 지금 씬을 지키는 테스트라 빨강 단계가 없다(이름을 바꾸는 미래의 변경을 잡는다).

**Files:** 0a·0b의 파일은 각 커밋 Step에 적었다.

#### 0a — 관리 패널 '켜는 방법' 카드 조사(I1)

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/panel_prefs.js`, `OpenMascotAI_Server/Ui/web/i18n/en.json`(도구)

- [ ] **Step 1: 이름 뒤에 고정 낱말 '칸'**

편집 `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/panel_prefs.js` — «<p class="card-note">${t("캐릭터 앱은 따로 켭니다 »:

바꾸기 전:
```js
      <p class="card-note">${t("캐릭터 앱은 따로 켭니다 — 캐릭터 앱 설정 '{0}' 탭의 '{1}'을 켜 두면 Windows에 로그인할 때 함께 켜집니다", t(CLIENT_SCREENS.etcTab), t(CLIENT_SCREENS.autostart))}</p>
```
바꾼 뒤:
```js
      <p class="card-note">${t("캐릭터 앱은 따로 켭니다 — 캐릭터 앱 설정 '{0}' 탭의 '{1}' 칸을 켜 두면 Windows에 로그인할 때 함께 켜집니다", t(CLIENT_SCREENS.etcTab), t(CLIENT_SCREENS.autostart))}</p>
```

- [ ] **Step 2: 번역 표 — `sync` 한 번, 웹 채움 하나, 관리 패널 정적 테스트, 게이트**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +0 −0 → 1018개`, `web: +1 −1 → 1702개` — 지운 것은 옛 안내("…'{1}'을 켜 두면 …"), 더한 것은 새 안내(빈 영어). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

웹 채움 `fill_c5c6_t0a_web.json`(영어는 옛 키의 것 그대로 — 영어 문장은 조사 문제가 없다)

```json
{
 "캐릭터 앱은 따로 켭니다 — 캐릭터 앱 설정 '{0}' 탭의 '{1}' 칸을 켜 두면 Windows에 로그인할 때 함께 켜집니다": "The character app starts separately - turn on '{1}' on the '{0}' tab of its settings to open it when you sign in to Windows"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill web <스크래치>\fill_c5c6_t0a_web.json
& $PY scripts/i18n/i18n_scan.py missing web
& $PY scripts/i18n/i18n_scan.py report
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: `web: 1개 채움`, `[]`, `OK`, 관리 패널 정적 테스트 준비 Step 5와 같은 수 모두 통과(`209 passed` — 옛 한국어 글을 그대로 적은 테스트는 없다: 그 카드를 보는 테스트는 `t(CLIENT_SCREENS.etcTab)`·`t(CLIENT_SCREENS.autostart)` 꼴만 본다 — 실패하면 그 테스트의 기대 글을 새 글로 같은 커밋에서 고친다), `위반 58건 · 기준치 51건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`(캐릭터 앱 게이트 그대로), `P passed, S skipped`(준비와 같은 수 — `scripts/ui/test_client_panel_*`도 통과).

- [ ] **Step 3: 커밋(0a)**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/monitoring/panel_prefs.js OpenMascotAI_Server/Ui/web/i18n/en.json
git status --short
git commit -m "fix(panel): 홈 '켜는 방법' 카드 안내의 조사 — 캐릭터 앱 칸 이름이 'Windows를 켜면 함께 켜기'(받침 없음)가 되어 '…함께 켜기'을'로 보이던 것을 이름 뒤 고정 낱말 '칸'으로('{1}' 칸을 켜 두면 — 기기 연결 탭 '{1}' 칸에 넣으세요와 같은 꼴), 영어 그대로, 관리 패널 번역 표 sync — C4cd 검토 후속 I1, 캐릭터 앱 C5·C6 Task 0

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

#### 0b — 정보 탭: 연락처 줄을 검사보다 먼저 숨기기(M1), 정보 카드 줄 이름 씬 테스트

**Files:**
- Create: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/AboutCardSceneTests.cs` (+ `.meta`)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs`

- [ ] **Step 4: 정보 카드 줄 이름 씬 테스트(처음부터 통과)**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/AboutCardSceneTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/AboutCardSceneTests.cs
// 정보 탭 카드(MainScene ContentArea/About/Viewport/Content/Card)에 런타임 배치(GUI/SettingsUi/AboutTabView — Assembly-CSharp라 이 테스트가 이름을
// 부를 수 없어 같은 이름을 여기 적는다)가 찾는 줄이 이름 그대로 있는지 씬 파일(YAML)로 본다(C4cd 검토 후속 M1, 캐릭터 앱 C5·C6 Task 0). 쓰는 줄(배너 Profile·
// 이름과 버전 Title·라이선스 License·링크 github·개발자 표기 name·접힘 머리 Use License) 가운데 하나라도 이름이 바뀌면 배치가 통째로 생략되고, 숨겨야 하는 옛
// 연락처 줄(Contact·email)의 이름이 바뀌면 개인 주소 줄이 화면에 남는다 — 그래서 둘 다 여기서 먼저 걸린다. 소개 한 줄(ViewRow_AboutIntro)은 런타임 줄이라
// 씬에 없다. 씬을 고치지 않는 지금은 처음부터 통과한다(이미 있는 씬을 지키는 테스트).
// 읽는 법은 RowTemplateSceneTests와 같다 — 이름 사슬은 프리팹 인스턴스 안쪽에서 끊기지만 정보 카드와 그 위 ContentArea는 씬에 직접 있는 오브젝트다.
// EN: Guards, in MainScene's YAML, that the About card keeps the child names AboutTabView looks up (the rows it lays out and the
//     old contact rows it must hide).
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace OpenMascotAI.Settings.Tests
{
    public class AboutCardSceneTests
    {
        /// <summary>정보 카드 경로(설정 창 루트 기준 — AboutTabView.Install이 찾는 자리).</summary>
        const string CardPath = "ContentArea/About/Viewport/Content/Card";
        /// <summary>배치가 꼭 쓰는 줄 — 하나라도 없으면 AboutTabView가 배치를 건너뛴다.</summary>
        static readonly string[] RequiredRows = { "Profile", "Title", "License", "github", "name", "Use License" };
        /// <summary>숨기는 옛 연락처 줄 — '문의' 머리와 주소 줄.</summary>
        static readonly string[] ContactRows = { "Contact", "email" };

        static readonly Regex DocHeader = new Regex(@"^--- !u!(\d+) &(-?\d+)");
        static readonly Regex NameLine = new Regex(@"^  m_Name: (.*)$");
        static readonly Regex GameObjectLine = new Regex(@"^  m_GameObject: \{fileID: (-?\d+)\}");
        static readonly Regex FatherLine = new Regex(@"^  m_Father: \{fileID: (-?\d+)\}");

        [Test]
        public void AboutCard_KeepsTheRowNamesTheAboutTabUses()
        {
            var name = new Dictionary<string, string>();          // GameObject → 이름
            var transformOf = new Dictionary<string, string>();   // GameObject → Transform
            var objectOf = new Dictionary<string, string>();      // Transform → GameObject
            var father = new Dictionary<string, string>();        // Transform → 부모 Transform
            string type = null, id = null;
            foreach (var line in File.ReadLines(Path.Combine(Application.dataPath, "Scenes", "MainScene.unity")))
            {
                var h = DocHeader.Match(line);
                if (h.Success) { type = h.Groups[1].Value; id = h.Groups[2].Value; continue; }
                if (type == "1")
                {
                    var n = NameLine.Match(line);
                    if (n.Success) name[id] = n.Groups[1].Value.Trim();
                }
                else if (type == "4" || type == "224")   // Transform · RectTransform
                {
                    var g = GameObjectLine.Match(line);
                    if (g.Success) { objectOf[id] = g.Groups[1].Value; transformOf[g.Groups[1].Value] = id; }
                    var f = FatherLine.Match(line);
                    if (f.Success) father[id] = f.Groups[1].Value;
                }
            }

            string PathOf(string go)
            {
                var parts = new List<string> { name[go] };
                transformOf.TryGetValue(go, out var t);
                while (t != null && father.TryGetValue(t, out var up) && objectOf.TryGetValue(up, out var parent) && name.ContainsKey(parent))
                {
                    parts.Insert(0, name[parent]);
                    t = up;
                }
                return string.Join("/", parts);
            }

            var cards = name.Where(kv => kv.Value == "Card" && PathOf(kv.Key).EndsWith(CardPath)).Select(kv => kv.Key).ToList();
            Assert.That(cards.Count, Is.EqualTo(1), CardPath + " — 정보 카드가 그 자리에 하나 있어야 한다(옮겼다면 AboutTabView.Install의 경로를 함께 고친다)");
            var card = transformOf[cards[0]];
            var children = father.Where(kv => kv.Value == card && objectOf.ContainsKey(kv.Key) && name.ContainsKey(objectOf[kv.Key]))
                                 .Select(kv => name[objectOf[kv.Key]]).ToList();
            Assert.That(children, Is.SupersetOf(RequiredRows), "배치가 쓰는 줄 — 이름을 바꿨다면 AboutTabView를 함께 고친다(아니면 정보 탭 배치가 생략된다)");
            Assert.That(children, Is.SupersetOf(ContactRows), "숨기는 연락처 줄 — 이름을 바꿨다면 AboutTabView.ContactRows를 함께 고친다(아니면 주소 줄이 보인다)");
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/AboutCardSceneTests.cs.meta`

```text
fileFormatVersion: 2
guid: 5b4a9b4518a94b0d8d15e67c126ab0e6
```

- [ ] **Step 5: 연락처 줄을 카드를 찾자마자 숨기기**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs` — «// 화면 글 검사 밖 UiTextRole.Detail, 관리 패널의 접»:

바꾸기 전:
```csharp
// 화면 글 검사 밖 UiTextRole.Detail, 관리 패널의 접힌 '사용한 라이브러리와 모델'과 같다). 옛 '문의' 머리와 주소 줄(email)은 숨긴다 — 개인 연락처는 '문의' 링크로만.
// 글은 Layout/AboutText, 펼침 표시는 Layout/DetailToggleModel.FoldHeader(글꼴에 ▸·▾가 없으면 ▶·▼ — DetailToggle.DrawsSmallGlyphs). 보이고 숨기는 것은 SetActive만(투명 창).
```
바꾼 뒤:
```csharp
// 화면 글 검사 밖 UiTextRole.Detail, 관리 패널의 접힌 '사용한 라이브러리와 모델'과 같다). 옛 '문의' 머리와 주소 줄(email)은 숨긴다 — 개인 연락처는 '문의' 링크로만.
// 그 둘은 카드를 찾자마자 다른 줄 검사보다 먼저 숨긴다 — 쓰는 줄 하나의 이름이 바뀌어 배치를 건너뛰어도 주소 줄이 되살아나지 않게(C4cd 검토 후속 M1,
// 캐릭터 앱 C5·C6 Task 0). 줄 이름은 EditMode AboutCardSceneTests가 씬과 맞춘다.
// 글은 Layout/AboutText, 펼침 표시는 Layout/DetailToggleModel.FoldHeader(글꼴에 ▸·▾가 없으면 ▶·▼ — DetailToggle.DrawsSmallGlyphs). 보이고 숨기는 것은 SetActive만(투명 창).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs` — `LibraryRows` 근처:

바꾸기 전:
```csharp
        static readonly string[] LibraryRows = { "Live2d", "SileroVAD", "UniVRM", "OnnxRuntime" };

        TMP_Text _foldHeader;
        GameObject[] _libraries;
        bool _expanded;
        bool _smallGlyphs = true;

        /// <summary>정보 카드를 다시 늘어놓는다(멱등). 카드나 쓰는 줄(배너·이름·라이선스·링크·개발자·접힘 머리) 가운데 하나라도 없으면 경고 한 줄과 null.</summary>
        public static AboutTabView Install(RectTransform settingRt)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/About") : null;
            var card = page != null ? page.Find("Viewport/Content/Card") : null;
            var profile = card != null ? card.Find("Profile") : null;
```
바꾼 뒤:
```csharp
        static readonly string[] LibraryRows = { "Live2d", "SileroVAD", "UniVRM", "OnnxRuntime" };
        /// <summary>숨기는 옛 연락처 줄 — '문의' 머리와 주소 줄(씬 이름 그대로). 개인 연락처는 '문의' 링크로만(스펙 §14-16).</summary>
        static readonly string[] ContactRows = { "Contact", "email" };

        TMP_Text _foldHeader;
        GameObject[] _libraries;
        bool _expanded;
        bool _smallGlyphs = true;

        /// <summary>
        /// 정보 카드를 다시 늘어놓는다(멱등). 카드를 찾으면 먼저 옛 연락처 줄을 숨기고(HideContactRows — 아래 검사와 상관없이), 쓰는 줄(배너·이름·라이선스·
        /// 링크·개발자·접힘 머리) 가운데 하나라도 없으면 경고 한 줄과 null.
        /// </summary>
        public static AboutTabView Install(RectTransform settingRt)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/About") : null;
            var card = page != null ? page.Find("Viewport/Content/Card") : null;
            if (card != null) HideContactRows(card);   // 배치를 건너뛰어도 개인 연락처 줄이 보이지 않게 — 검사보다 먼저(C4cd 검토 후속 M1)
            var profile = card != null ? card.Find("Profile") : null;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs` — «}»:

바꾸기 전:
```csharp
            }
            _libraries = libs.ToArray();
            foreach (var hidden in new[] { "Contact", "email" })
            {
                var t = card.Find(hidden);
                if (t != null && t.gameObject.activeSelf) t.gameObject.SetActive(false);   // 개인 연락처는 '문의' 링크로만(스펙 §14-16)
            }

            _foldHeader = fold;
```
바꾼 뒤:
```csharp
            }
            _libraries = libs.ToArray();

            _foldHeader = fold;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs` — `HideContactRows` 근처:

바꾸기 전:
```csharp
            Debug.Log("[SettingsView] 정보 탭 배치 — 이름과 버전·소개·링크 넷·개발자 표기·라이선스·'사용한 라이브러리' 접힘(" + _libraries.Length + "줄)");
        }
```
바꾼 뒤:
```csharp
            Debug.Log("[SettingsView] 정보 탭 배치 — 이름과 버전·소개·링크 넷·개발자 표기·라이선스·'사용한 라이브러리' 접힘(" + _libraries.Length + "줄)");
        }

        /// <summary>옛 '문의' 머리와 주소 줄을 숨긴다(SetActive만 — 있는 것만, 멱등). Install이 카드를 찾자마자 부른다.</summary>
        static void HideContactRows(Transform card)
        {
            foreach (var name in ContactRows)
            {
                var t = card.Find(name);
                if (t != null && t.gameObject.activeSelf) t.gameObject.SetActive(false);
            }
        }
```

- [ ] **Step 6: 테스트 통과·컴파일 확인**

```powershell
. "<스크래치>\c5c6unity\c5c6unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.AboutCardSceneTests|OpenMascotAI.Settings.Tests.RowTemplateSceneTests", "-testResults", "$Proj\Logs\c5c6_t0b.xml", "-logFile", "$Proj\Logs\c5c6_t0b.log")
Read-TestRun "$Proj\Logs\c5c6_t0b.xml"
Show-CompileErrors "$Proj\Logs\c5c6_t0b.log"
Select-String -Path "OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs" -Pattern 'HideContactRows|new\[\] \{ "Contact", "email" \}' | ForEach-Object { "$($_.LineNumber): $($_.Line.Trim())" }
```

Expected: `total=3 passed=3 failed=0`(AboutCardScene 1 + RowTemplateScene 2 — 새 씬 테스트는 이 Step 앞에도 통과한다: 지금 씬을 지키는 테스트다), `error CS` 없음(정보 탭 배치가 컴파일된다), 찾기는 세 줄 — `Install` 문서 주석·`Install` 안의 부름(`if (card != null) HideContactRows(card);` — 쓰는 줄 검사보다 앞)·`HideContactRows` 선언이고, `Build` 안에 있던 옛 인라인 목록(`new[] { "Contact", "email" }`)은 없다.

- [ ] **Step 7: 번역 표·게이트(바뀌지 않는다)**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: +0 −0 → 1018개`·`web: +0 −0 → 1702개`(새 글이 없다 — 로그 글만), `OK`, `위반 58건 · 기준치 51건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`.

- [ ] **Step 8: 커밋(0b)**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/AboutCardSceneTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/AboutCardSceneTests.cs.meta
git status --short
git commit -m "fix(client): 정보 탭 옛 '문의' 머리와 주소 줄을 카드를 찾자마자 숨긴다 — 쓰는 줄 하나의 이름이 바뀌어 배치를 건너뛰면 숨기기도 건너뛰어 개인 주소 줄이 되살아나던 것(AboutTabView.HideContactRows가 검사보다 먼저), 정보 카드 줄 이름(배치가 쓰는 줄 여섯·숨기는 연락처 줄 둘)을 MainScene YAML로 맞추는 EditMode 테스트(AboutCardSceneTests — 지금 씬을 지키는 테스트라 처음부터 통과) — C4cd 검토 후속 M1, 캐릭터 앱 C5·C6 Task 0

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고). **여기까지가 Task 0이다** — C4cd 검토 후속만 따로 내보내려면 이 상태에서 멈춘다(화면 확인은 Task 6의 실빌드가 정보 탭 글에 주소 글자('@')가 없는지 본다).

---

### Task 1: C5 하단 줄 규칙과 서버 연결 탭 저장 — 판정(`SettingsFooterModel`)·[서버 설정 적용] 숨김·확인 카드가 펼쳐진 동안 숨김·잠금 탭 숨김

스펙 §9-1 ⑤⑥⑩. 규칙 하나 — 설정 창에서 고친 것은 [확인]으로 저장한다. ① 순수 판정 `Layout/SettingsFooterModel`을 다시 쓴다: 상태 종류는 둘(`None`·`Unsaved` — 옛 `ServerApplyOnly`와 그 글 "'서버 연결' 탭은 [서버 설정 적용]으로 저장해요"를 없앤다), 저장할 것이 없는 탭 이름 표 `NoSaveTabNames`(Lock·Guide·About·Debug — `GUI/UISettingEnums.TabsEnum`의 이름; 이 어셈블리는 GUI를 모르므로 부르는 쪽이 이름을 넘긴다. 잠금 탭이 새로 들어간다 — 잠그기·켤 때 잠그기·비밀번호 바꾸기 모두 바로 저장)·`IsNoSaveTab`·`MissingNoSaveTabs`(기동 자가 점검이 탭 목록과 대조), `Decide(noSaveTab, confirmOpen, dirty)` — 저장할 것이 없는 탭이거나 **인라인 확인 카드가 펼쳐져 있으면** 버튼을 숨긴다(카드에 [취소]가 따로 있다 — 일반 탭 '설정 초기화' 카드에서 [취소]가 두 벌로 보이던 것), 상태 글은 해요체 "저장하지 않은 변경이 있어요"(옛 "저장 안 된 변경 있음"). 언어 바꾸기 확인 판정 `NeedsLanguageRestartConfirm`(저장된 언어와 고친 언어가 둘 다 있고 다를 때 — 커밋 뒤 다시 시작을 정하는 판정과 같다)과 그 카드 글(새 `Settings/ConfirmText` — 제목 '언어 바꾸기'·본문·[저장하고 다시 시작]·[취소])도 지금 만들어 시험한다(카드는 Task 2). ② `Settings/SettingLevels`의 [서버 설정 적용] 줄을 `Hidden`으로 — 서버 연결 카드에서 포트(고급)가 보이는 줄의 꼬리가 되어 그 앞에 "고급" 소제목이 생긴다(C4cd 끝 "고급" 소제목 4곳 → 5곳; 단계 테스트의 옛 예외 `pendingHidden`을 지운다). ③ 화면에 붙인다(판정의 모양이 바뀌어 하단 줄 표시기가 같은 커밋에서 따라가야 컴파일된다): `GUI/Widgets/InlineConfirmCard`에 설정 창 확인 카드를 적어 두는 `Track`과 지금 펼쳐진 것이 있는지 보는 `AnyOpen`(보고 있는 탭의 펼친 카드만 `activeInHierarchy` — 다른 탭·닫힌 창·보기로 숨긴 카드는 아니다; `Create`가 만든 카드는 저절로, 베이크된 '설정 초기화'·잠그기 카드는 `UiRuntimeBootstrap.Tabs`가 적는다), `SettingsSaveStatusView.Refresh`가 `confirmOpen: InlineConfirmCard.AnyOpen()`을 넘긴다(조작 직후·1초마다 다시 잰다 — 카드를 펼치고 접는 것도 마우스 조작이라 바로 반영된다), `SettingController.IsNoSaveTab`은 순수 표로, 서버 연결 탭에서 [확인]을 잠그던 `cycleStatus = true`를 `false`로(서버 칸이 바뀌었으면 [확인]의 커밋 부수효과가 다시 연결한다 — 숨긴 [서버 설정 적용]의 즉시 승격 경로는 씬 onClick 참조라 코드에 남는다), 기동 자가 점검(`SettingsLayoutCheck`)이 숨김 탭 이름 표도 대조한다. 주석 — 서버 칸 저장 경로(`AppSettings`·`SettingController.ServerTab`·`UiRuntimeBootstrap.Tabs`)와 새 하단 줄 글을 인용하는 곳 다섯. ④ 도움말 탭 내장 요약본(`GUI/Guide/GuideViewer.Sections` — 원격 설명서를 받지 못할 때의 본문, C4cd 검토 후속 M2)의 설정 창 저장 방식 글을 새 규칙으로 고친다: 하단 [확인]으로 저장·[취소]는 저장하지 않고 닫기(화면 버튼은 대괄호 — [확인]·[취소]·[표정·모션 설정]·[소리 테스트]·[비밀번호를 잊었나요?]; 탭·칸·카드·표시 이름은 작은따옴표 그대로), 서버 연결 탭도 [확인]으로 저장하고 다시 연결, 잠금·도움말·정보·개발자 도구 탭에는 [확인]·[취소]가 없다, '바로 저장' 표시는 [취소]로 되돌릴 수 없다, 문제 해결의 "…확인하고 적용하세요" → "…확인하고 [확인]을 누르세요". 합니다체·한국어 전용(사용자 결정)·금지어 0 그대로, 트레이 메뉴 절은 손대지 않는다(트레이 이름 단계 C7 — 게이트 예외 둘 그대로). 그 글의 '바로 저장'이 씬 배지 글 상수(`SettingsLayoutSpec.SaveInstantlyBadge`)와 같은 말인지 새 EditMode 테스트(`UiText/GuideSummaryTextTests` — 요약본은 Assembly-CSharp라 테스트가 부를 수 없어 소스 파일을 글로 읽는다)가 본다. 자비스 켜기 줄의 '바로 저장'과 언어 바꾸기 확인 문장은 그 화면이 생기는 Task 2에서 더한다.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/ConfirmText.cs` (+ `.meta`)
- Modify: `…/Layout/SettingsFooterModel.cs`, `…/Settings/SettingLevels.cs`, `…/Settings/SettingsLayoutSpec.cs`(주석), `…/GUI/Widgets/InlineConfirmCard.cs`, `…/GUI/SettingsUi/SettingsSaveStatusView.cs`, `…/GUI/SettingsUi/SettingController.cs`·`.Close.cs`·`.Tabs.cs`·`.ServerTab.cs`, `…/GUI/SettingsUi/SettingsLayoutCheck.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs`, 주석만 `…/Settings/AppSettings.cs`·`…/Settings/SettingsService.cs`·`…/Settings/CharacterViewSnapshot.cs`·`…/GUI/CharacterUi/CharacterCardController.cs`·`…/GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs`, `…/GUI/Guide/GuideViewer.Sections.cs`(도움말 요약본), `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/SettingsFooterModelTests.cs`, `…/Settings/ConfirmTextTests.cs` (+ `.meta`, 새), `…/Settings/SettingLevelsTests.cs`, `…/UiText/PureUiTextDumpTests.cs`, `…/UiText/GuideSummaryTextTests.cs` (+ `.meta`, 새), 주석만 `…/Settings/SettingsServiceTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

하단 줄 판정 — 확인 카드가 펼쳐진 동안 숨김, 서버 연결 탭도 일반 갈래, 저장할 것이 없는 탭 표(잠금 포함)와 대조, 언어 바꾸기 판정:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/SettingsFooterModelTests.cs` — `SettingsFooterModelTests` 근처:

바꾸기 전:
```csharp
    /// 설정창 하단(확인·취소·상태 줄) 판정(C3·C16) — 저장할 것이 없는 탭은 버튼을 숨기고, 서버 탭은 확인을 잠근 이유를 보이며,
    /// 그 밖의 탭은 미저장 변경이 있을 때 확인을 강조하고 "저장 안 된 변경 있음"을 띄운다.
    /// </summary>
    public class SettingsFooterModelTests
    {
        [Test]
        public void OrdinaryTab_Clean_ShowsButtons_NoHighlight_NoStatus()
        {
            var s = SettingsFooterModel.Decide(noSaveTab: false, serverTab: false, dirty: false);
```
바꾼 뒤:
```csharp
    /// 설정창 하단(확인·취소·상태 줄) 판정(C3·C16, 캐릭터 앱 C5 — 스펙 2026-10-16 character-app-ui §9-1) — 저장할 것이 없는 탭(잠금·도움말·정보·개발자 도구)과
    /// 인라인 확인 카드가 펼쳐진 동안은 버튼을 숨기고, 그 밖의 탭(서버 연결 탭 포함 — 옛 '[서버 설정 적용]으로 저장' 갈래는 없앴다)은 미저장 변경이 있을 때
    /// 확인을 강조하고 "저장하지 않은 변경이 있어요"를 띄운다. 언어를 바꾸는 [확인]은 먼저 묻는다.
    /// </summary>
    public class SettingsFooterModelTests
    {
        [Test]
        public void OrdinaryTab_Clean_ShowsButtons_NoHighlight_NoStatus()
        {
            var s = SettingsFooterModel.Decide(noSaveTab: false, confirmOpen: false, dirty: false);
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/SettingsFooterModelTests.cs` — «var s = SettingsFooterModel.Decide(noSav»:

바꾸기 전:
```csharp
            var s = SettingsFooterModel.Decide(noSaveTab: false, serverTab: false, dirty: true);
```
바꾼 뒤:
```csharp
            // 서버 연결 탭도 이 갈래다 — [확인]이 저장하고 다시 연결한다(옛 서버 탭 잠금·안내 줄 없음)
            var s = SettingsFooterModel.Decide(noSaveTab: false, confirmOpen: false, dirty: true);
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/SettingsFooterModelTests.cs` — `ServerTab_LocksOk_AndExplainsWhy_EvenWhenDirty` 근처:

바꾸기 전:
```csharp
        public void ServerTab_LocksOk_AndExplainsWhy_EvenWhenDirty()
        {
            // 서버 탭의 확정 경로는 '서버 설정 적용' — 확인이 잠긴 이유를 버튼 옆에 적는다(강조는 누를 수 없는 버튼에 하지 않는다).
            foreach (var dirty in new[] { false, true })
            {
                var s = SettingsFooterModel.Decide(noSaveTab: false, serverTab: true, dirty: dirty);
                Assert.IsTrue(s.ShowButtons, "취소는 그대로 쓸 수 있다");
                Assert.IsFalse(s.OkInteractable);
                Assert.IsFalse(s.OkHighlighted);
                Assert.AreEqual(SettingsFooterStatus.ServerApplyOnly, s.Status);
            }
        }

        [Test]
        public void NoSaveTab_HidesButtons_ButStillSaysUnsavedWhenOtherTabsChanged()
        {
            var clean = SettingsFooterModel.Decide(noSaveTab: true, serverTab: false, dirty: false);
            Assert.IsFalse(clean.ShowButtons);
            Assert.IsFalse(clean.OkHighlighted);
            Assert.AreEqual(SettingsFooterStatus.None, clean.Status);

            var dirty = SettingsFooterModel.Decide(noSaveTab: true, serverTab: false, dirty: true);
            Assert.IsFalse(dirty.ShowButtons, "가이드·About·디버그·초기화에는 확인·취소가 없다");
            Assert.AreEqual(SettingsFooterStatus.Unsaved, dirty.Status, "다른 탭에서 바꾼 것이 남아 있다는 사실은 알린다");
        }

        [Test]
        public void StatusText_IsEmptyForNone_AndDistinctOtherwise()
        {
            Assert.AreEqual("", SettingsFooterModel.StatusText(SettingsFooterStatus.None));
            var unsaved = SettingsFooterModel.StatusText(SettingsFooterStatus.Unsaved);
            var server = SettingsFooterModel.StatusText(SettingsFooterStatus.ServerApplyOnly);
            Assert.IsNotEmpty(unsaved);
            Assert.IsNotEmpty(server);
            Assert.AreNotEqual(unsaved, server);
```
바꾼 뒤:
```csharp
        public void OpenConfirmCard_HidesButtons_ButStillSaysUnsaved()
        {
            // 인라인 확인 카드에 [취소]가 따로 있다 — 하단 [취소]까지 두 벌로 보이지 않게 숨긴다(스펙 §9-1 ⑥⑩, 일반 탭 '설정 초기화' 카드)
            var clean = SettingsFooterModel.Decide(noSaveTab: false, confirmOpen: true, dirty: false);
            Assert.IsFalse(clean.ShowButtons);
            Assert.IsFalse(clean.OkInteractable, "숨긴 확인은 잠가 둔다");
            Assert.IsFalse(clean.OkHighlighted);
            Assert.AreEqual(SettingsFooterStatus.None, clean.Status);
            var dirty = SettingsFooterModel.Decide(noSaveTab: false, confirmOpen: true, dirty: true);
            Assert.IsFalse(dirty.ShowButtons);
            Assert.AreEqual(SettingsFooterStatus.Unsaved, dirty.Status, "다른 칸에서 바꾼 것이 남아 있다는 사실은 알린다");
        }

        [Test]
        public void NoSaveTab_HidesButtons_ButStillSaysUnsavedWhenOtherTabsChanged()
        {
            var clean = SettingsFooterModel.Decide(noSaveTab: true, confirmOpen: false, dirty: false);
            Assert.IsFalse(clean.ShowButtons);
            Assert.IsFalse(clean.OkHighlighted);
            Assert.AreEqual(SettingsFooterStatus.None, clean.Status);

            var dirty = SettingsFooterModel.Decide(noSaveTab: true, confirmOpen: false, dirty: true);
            Assert.IsFalse(dirty.ShowButtons, "잠금·도움말·정보·개발자 도구에는 확인·취소가 없다");
            Assert.AreEqual(SettingsFooterStatus.Unsaved, dirty.Status, "다른 탭에서 바꾼 것이 남아 있다는 사실은 알린다");
        }

        [Test]
        public void StatusText_IsEmptyForNone_AndHaeyoForUnsaved()
        {
            Assert.AreEqual("", SettingsFooterModel.StatusText(SettingsFooterStatus.None));
            Assert.AreEqual("저장하지 않은 변경이 있어요", SettingsFooterModel.StatusText(SettingsFooterStatus.Unsaved));
            Assert.That(System.Enum.GetValues(typeof(SettingsFooterStatus)).Length, Is.EqualTo(2), "서버 탭 전용 문구 종류는 없앴다");
        }

        [Test]
        public void NoSaveTabs_AreLockHelpAboutAndDeveloperTools()
        {
            // 잠금 탭(잠그기·켤 때 잠그기·비밀번호 바꾸기 — 모두 바로 저장)이 C5에서 더해졌다(스펙 §2-2·§9-1 ⑥). 이름은 TabsEnum 이름 그대로
            foreach (var tab in new[] { "Lock", "Guide", "About", "Debug" })
                Assert.IsTrue(SettingsFooterModel.IsNoSaveTab(tab), tab);
            foreach (var tab in new[] { "Live2D", "Graphic", "Jarvis", "Voice", "Server", "Etc", "Update", "lock", "", null })
                Assert.IsFalse(SettingsFooterModel.IsNoSaveTab(tab), tab ?? "(null)");
        }

        [Test]
        public void MissingNoSaveTabs_NamesThoseNotInTheTabList()
        {
            var tabs = new[] { "Live2D", "Graphic", "Jarvis", "Voice", "Server", "Etc", "Lock", "Update", "Guide", "About", "Debug" };
            Assert.That(SettingsFooterModel.MissingNoSaveTabs(tabs), Is.Empty, "지금 11탭에 다 있다");
            Assert.That(SettingsFooterModel.MissingNoSaveTabs(new[] { "Live2D", "Lock", "Guide" }), Is.EqualTo(new[] { "About", "Debug" }));
            Assert.That(SettingsFooterModel.MissingNoSaveTabs(null), Has.Count.EqualTo(4));
        }

        [Test]
        public void LanguageRestart_AsksOnlyWhenTheSavedLanguageChanges()
        {
            // [확인]이 화면 언어를 바꾸면 앱이 다시 시작한다 — 그때만 먼저 묻는다(스펙 §9-2). 커밋 뒤 다시 시작을 정하는 판정과 같다
            Assert.IsTrue(SettingsFooterModel.NeedsLanguageRestartConfirm("ko", "en"));
            Assert.IsTrue(SettingsFooterModel.NeedsLanguageRestartConfirm("en", "ko"));
            Assert.IsTrue(SettingsFooterModel.NeedsLanguageRestartConfirm("ko", ""), "빈 값으로 바뀌어도 다시 시작한다");
            Assert.IsFalse(SettingsFooterModel.NeedsLanguageRestartConfirm("ko", "ko"));
            Assert.IsFalse(SettingsFooterModel.NeedsLanguageRestartConfirm(null, "en"), "저장된 언어가 없으면 다시 시작하지 않는다");
            Assert.IsFalse(SettingsFooterModel.NeedsLanguageRestartConfirm("ko", null), "고칠 판(Draft)이 없다");
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/ConfirmTextTests.cs`(언어 바꾸기 카드 글 — 한국어·영어; 영어는 테스트 안의 작은 번역 표 — `Settings` 테스트 어셈블리는 C4cd Task 0부터 `OpenMascotAI.Localization`을 참조한다)

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/ConfirmTextTests.cs
// 새로 붙이는 확인 창 문구(Settings/ConfirmText — 스펙 2026-10-16 character-app-ui §9-2, 캐릭터 앱 C5·C6): 스펙 표의 글 그대로(제목 = 하려는 일, 본문 = 바뀌거나
// 지워지는 것과 되돌릴 수 있는지, 버튼 = 동사), 해요체, 옛 이름·기술 낱말 없음. 영어 화면에서도 갈리는지는 이 파일의 작은 번역 표로 본다(번역 표 채움과 같은 글).
// EN: Copy of the new confirmations — exactly the spec table, polite informal style, no old names or tech words; English via a tiny table.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    public class ConfirmTextTests
    {
        [TearDown]
        public void ResetLanguage() => Loc.ResetForTests();

        [Test]
        public void Language_SaysTheRestart_AndVerbButtons()
        {
            // 일반 탭 언어 바꾸기 — [확인]을 눌렀을 때, 고친 언어가 지금과 다를 때만(스펙 §9-2). [취소]는 설정 창에 그대로 남는다
            Assert.That(ConfirmText.LanguageTitle, Is.EqualTo("언어 바꾸기"));
            Assert.That(ConfirmText.Language, Is.EqualTo("언어를 바꾸면 앱이 다시 시작돼요. 지금 저장하고 다시 시작할까요?"));
            Assert.That(ConfirmText.LanguageOk, Is.EqualTo("저장하고 다시 시작"));
            Assert.That(ConfirmText.Cancel, Is.EqualTo("취소"));
        }

        [Test]
        public void Language_English()
        {
            const string table = "{\"entries\":["
                + "{\"ko\":\"언어 바꾸기\",\"en\":\"Change language\",\"ctx\":\"\"},"
                + "{\"ko\":\"언어를 바꾸면 앱이 다시 시작돼요. 지금 저장하고 다시 시작할까요?\",\"en\":\"Changing the language restarts the app. Save and restart now?\",\"ctx\":\"\"},"
                + "{\"ko\":\"저장하고 다시 시작\",\"en\":\"Save and restart\",\"ctx\":\"\"},"
                + "{\"ko\":\"취소\",\"en\":\"Cancel\",\"ctx\":\"\"}]}";
            Assert.That(Loc.Init(Loc.English, table), Is.True);
            Assert.That(ConfirmText.LanguageTitle, Is.EqualTo("Change language"));
            Assert.That(ConfirmText.Language, Is.EqualTo("Changing the language restarts the app. Save and restart now?"));
            Assert.That(ConfirmText.LanguageOk, Is.EqualTo("Save and restart"));
            Assert.That(ConfirmText.Cancel, Is.EqualTo("Cancel"));
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/ConfirmTextTests.cs.meta`

```text
fileFormatVersion: 2
guid: 9dcd17a4573a4615966eb21928c2ad5d
```

[서버 설정 적용] 숨김 — 새 테스트 하나와 옛 예외(`pendingHidden`) 지우기:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs` — `SoundMicTab_BasicRowsAndAdvancedNumbers` 근처:

바꾸기 전:
```csharp
        [Test]
        public void SoundMicTab_BasicRowsAndAdvancedNumbers()
```
바꾼 뒤:
```csharp
        [Test]
        public void ServerApplyButton_IsHidden_SoTheTabSavesWithOk()
        {
            // 저장 방식 단계(캐릭터 앱 C5 — 스펙 §9-1 ⑤): [서버 설정 적용]은 어느 보기에서도 숨긴다 — 서버 연결 탭도 [확인]으로 저장하고 다시 연결한다.
            // 줄은 SettingsLayoutBaker의 카드 서명 행이라 표(SettingsLayoutSpec)에는 남는다. 숨기면 포트(고급)가 보이는 줄의 꼬리라 "고급" 소제목이 생긴다
            var apply = SettingLevels.Find("Monitoring/ConnectionCard/ServerApply");
            Assert.That(apply, Is.Not.Null);
            Assert.That(apply.Level, Is.EqualTo(SettingLevel.Hidden));
            Assert.That(SettingLevels.IsShown(apply.Level, advanced: false) || SettingLevels.IsShown(apply.Level, advanced: true), Is.False);
            var card = SettingsLayoutSpec.CardsOf("Monitoring").First(c => c.Id == "ConnectionCard");
            Assert.That(card.Rows, Does.Contain("ServerApply"), "카드 서명 행 — 지우지 않는다");
            Assert.That(card.Rows[SettingLevels.AdvancedTailStart(SettingLevels.SpecRowLevels("Monitoring", card))], Is.EqualTo("ServerPort"));
        }

        [Test]
        public void SoundMicTab_BasicRowsAndAdvancedNumbers()
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs` — «// 예외 하나: 서버 연결 카드의 [서버 설정 적용](ServerApp»:

바꾸기 전:
```csharp
            // 예외 하나: 서버 연결 카드의 [서버 설정 적용](ServerApply)은 저장 방식 단계(C5)에서 숨김이 될 때까지 기본이라 포트(고급) 뒤에 있다 — C5에서 지운다.
            var pendingHidden = new[] { "Monitoring/ConnectionCard/ServerApply" };
            int withTail = 0;
            foreach (var page in SettingsLayoutSpec.PageIds)
                foreach (var card in SettingsLayoutSpec.CardsOf(page).Where(c => c.Rows != null))
                {
                    var levels = SettingLevels.SpecRowLevels(page, card);
                    for (int i = 0; i < card.Rows.Length; i++)
                        if (pendingHidden.Contains(page + "/" + card.Id + "/" + card.Rows[i])) levels[i] = SettingLevel.Hidden;
```
바꾼 뒤:
```csharp
            // 서버 연결 카드의 [서버 설정 적용](ServerApply)은 포트(고급) 뒤에 있지만 저장 방식 단계(C5)에서 숨김이 되어 꼬리를 막지 않는다(예외 없음).
            int withTail = 0;
            foreach (var page in SettingsLayoutSpec.PageIds)
                foreach (var card in SettingsLayoutSpec.CardsOf(page).Where(c => c.Rows != null))
                {
                    var levels = SettingLevels.SpecRowLevels(page, card);
```

순수 모델 글 내보내기에 "confirm" 자리(언어 바꾸기 카드 글):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «// 일반 탭 안내 줄·잠금 탭과 잠금 화면·서버 그래픽카드 카드(C4c»:

바꾸기 전:
```csharp
// 일반 탭 안내 줄·잠금 탭과 잠금 화면·서버 그래픽카드 카드(C4c)·업데이트 탭 실패 둘과 맨 끝 안내·정보 탭 글(C4d). 이 테스트는 모으기만 한다(검사는 파이썬 검사기 —
```
바꾼 뒤:
```csharp
// 일반 탭 안내 줄·잠금 탭과 잠금 화면·서버 그래픽카드 카드(C4c)·업데이트 탭 실패 둘과 맨 끝 안내·정보 탭 글(C4d)·확인 창 글(C5·C6). 이 테스트는 모으기만 한다(검사는 파이썬 검사기 —
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «Assert.That(wheres, Is.SupersetOf(new[] »:

바꾸기 전:
```csharp
            Assert.That(wheres, Is.SupersetOf(new[] { "tray", "intro", "update", "footer", "status", "version", "access", "chat", "hotkey", "settings" }));
```
바꾼 뒤:
```csharp
            Assert.That(wheres, Is.SupersetOf(new[] { "tray", "intro", "update", "footer", "status", "version", "access", "chat", "hotkey", "settings", "confirm" }));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «foreach (SettingsFooterStatus status in »:

바꾸기 전:
```csharp
            foreach (SettingsFooterStatus status in Enum.GetValues(typeof(SettingsFooterStatus))) Add("footer", SettingsFooterModel.StatusText(status));

            // ── 상태등 풍선·트레이 아이콘 풍선 ──
            foreach (var on in new[] { true, false })
```
바꾼 뒤:
```csharp
            foreach (SettingsFooterStatus status in Enum.GetValues(typeof(SettingsFooterStatus))) Add("footer", SettingsFooterModel.StatusText(status));

            // ── 확인 창(스펙 §9-2 — 제목·본문·버튼, 캐릭터 앱 C5·C6) ──
            Add("confirm", ConfirmText.LanguageTitle);
            Add("confirm", ConfirmText.Language);
            Add("confirm", ConfirmText.LanguageOk);
            Add("confirm", ConfirmText.Cancel);

            // ── 상태등 풍선·트레이 아이콘 풍선 ──
            foreach (var on in new[] { true, false })
```

도움말 내장 요약본이 저장 방식을 화면과 같은 이름으로 말하는지(요약본 소스를 글로 읽는다):

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/GuideSummaryTextTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/UiText/GuideSummaryTextTests.cs
// 도움말 탭 내장 요약본(GUI/Guide/GuideViewer.Sections.cs — Assembly-CSharp라 이 테스트가 부를 수 없어 그 소스 파일을 글로 읽는다)이 설정 창의 저장 방식을
// 화면과 같은 이름으로 말하는지 본다(C4cd 검토 후속 M2, 캐릭터 앱 C5 — 스펙 2026-10-16 character-app-ui §9-1): '바로 저장' 표시 이름은 씬 배지 글
// (Settings/SettingsLayoutSpec.SaveInstantlyBadge)과 같은 말이고(배지 이름을 바꾸면 요약본도 함께 — 여기서 걸린다), 하단 버튼은 화면처럼 대괄호([확인]·[취소] —
// 버튼만 대괄호, 탭·칸·카드·표시 이름은 작은따옴표), 서버 연결 탭도 [확인]으로 저장한다(옛 "…확인하고 적용하세요" — [서버 설정 적용]은 숨겼다).
// EN: Reads the built-in help summary source as text and pins it to the "Saves instantly" badge constant and the bracketed
//     [OK]/[Cancel] save model (no more "apply" for the server tab).
// ──────────────────────────────────────────────────────────────────────────────
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.UiText.Tests
{
    public class GuideSummaryTextTests
    {
        static string SummarySource() =>
            File.ReadAllText(Path.Combine(Application.dataPath, "Scripts", "OpenMascotAI", "GUI", "Guide", "GuideViewer.Sections.cs"));

        [Test]
        public void Summary_NamesTheSaveModel_LikeTheScreen()
        {
            var text = SummarySource();
            StringAssert.Contains("'" + SettingsLayoutSpec.SaveInstantlyBadge + "'", text, "'바로 저장' 표시 이름 = 씬 배지 글(SettingsLayoutSpec.SaveInstantlyBadge)");
            StringAssert.Contains("[확인]", text, "하단 버튼은 화면처럼 대괄호");
            StringAssert.Contains("[취소]", text, "하단 버튼은 화면처럼 대괄호");
            StringAssert.DoesNotContain("적용하세요", text, "서버 연결 탭도 [확인]으로 저장한다 — [서버 설정 적용]은 숨겼다");
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/GuideSummaryTextTests.cs.meta`

```text
fileFormatVersion: 2
guid: 23cac32bb1694285916e263e107e5e6b
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c5c6unity\c5c6unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.SettingsFooterModelTests|OpenMascotAI.Settings.Tests.ConfirmTextTests|OpenMascotAI.Settings.Tests.SettingLevelsTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests|OpenMascotAI.UiText.Tests.GuideSummaryTextTests", "-testResults", "$Proj\Logs\c5c6_t1_red.xml", "-logFile", "$Proj\Logs\c5c6_t1_red.log")
Show-CompileErrors "$Proj\Logs\c5c6_t1_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0103`(`'ConfirmText' 이름이 현재 컨텍스트에 없습니다.` 꼴), `CS0117`(`'SettingsFooterModel'에는 'IsNoSaveTab'에 대한 정의가 포함되어 있지 않습니다.` 꼴 — `'MissingNoSaveTabs'`·`'NeedsLanguageRestartConfirm'`), `CS1739`(`Decide`에 `confirmOpen`이라는 매개 변수가 없다는 꼴). 컴파일러가 첫 오류 묶음(어셈블리 하나)에서 멈추면 다른 이름은 나오지 않을 수 있다 — 위 가운데 하나 이상이 나오고 다른 까닭의 오류가 없으면 된다. (로그에는 같은 오류가 두 벌 — 앞 벌은 글자가 깨진다. 단계 테스트(서버 설정 적용 숨김·꼬리 예외 없음)와 새 `GuideSummaryTextTests`(지금 요약본에는 [확인]이 없고 '적용하세요'가 있다)는 컴파일이 되면 값이 달라 실패하는 쪽이다 — 여기서는 컴파일 실패에 가려진다.)

- [ ] **Step 3: 순수 쪽 구현**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/SettingsFooterModel.cs` — `SettingsFooterStatus` 근처:

바꾸기 전:
```csharp
// 설정창 하단 줄(확인·취소 버튼과 그 옆 상태 문구)의 순수 판정 — 저장할 것이 없는 탭은 버튼을 숨기고(C16), 서버 탭은 확인을 잠근 이유를
// 보이며, 미저장 변경이 있으면 확인을 강조하고 "저장 안 된 변경 있음"을 띄운다(C3). GUI/SettingsUi/SettingsSaveStatusView가 부른다.
// EN: Pure decision for the settings window footer (OK/Cancel visibility, OK lock/highlight and the status line next to them):
//     hidden on tabs with nothing to save, OK locked with a reason on the server tab, highlighted with an "unsaved changes" note
//     when the draft differs. Driven by SettingsSaveStatusView.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout
{
    /// <summary>하단 상태 문구 종류 — 없음 / 저장 안 된 변경 있음 / 서버 탭은 '서버 설정 적용'으로 저장.</summary>
    public enum SettingsFooterStatus { None, Unsaved, ServerApplyOnly }

    /// <summary>하단 줄 한 번의 판정 결과.</summary>
    public readonly struct SettingsFooterState
    {
        /// <summary>확인·취소 버튼을 보일지 — 저장할 것이 없는 탭(가이드·About·디버그·초기화)이면 숨긴다.</summary>
        public readonly bool ShowButtons;
        /// <summary>확인을 누를 수 있는지 — 서버 탭은 잠근다(확정 경로가 '서버 설정 적용').</summary>
```
바꾼 뒤:
```csharp
// 설정창 하단 줄(확인·취소 버튼과 그 옆 상태 문구)의 순수 판정 — 저장 규칙은 하나다: 설정 창에서 고친 것은 [확인]으로 저장하고 [취소]는 되돌린다
// (스펙 2026-10-16 character-app-ui §9-1, 캐릭터 앱 C5). 저장할 것이 없는 탭(잠금·도움말·정보·개발자 도구)과 인라인 확인 카드가 펼쳐진 동안은 버튼을
// 숨기고(확인 카드에 [취소]가 따로 있어 두 벌로 보이던 것 — §9-1 ⑥⑩), 미저장 변경이 있으면 확인을 강조하고 "저장하지 않은 변경이 있어요"를 띄운다(C3).
// 서버 연결 탭도 [확인]으로 저장하고 다시 연결한다 — 옛 '[서버 설정 적용]으로 저장' 갈래(확인 잠금·안내 줄)는 없앴다(§9-1 ⑤). 언어를 바꾸는 [확인]이 앱을
// 다시 시작해 먼저 묻는지(NeedsLanguageRestartConfirm, §9-2)도 여기서 정한다. GUI/SettingsUi/SettingsSaveStatusView·SettingController가 부른다.
// EN: Pure decision for the settings window footer under one save rule (OK saves, Cancel reverts): buttons hide on tabs with nothing
//     to save and while an inline confirm card is open, OK is highlighted with an "unsaved changes" note when the draft differs, and an
//     OK that changes the UI language asks first because the app restarts. The server tab has no separate apply path any more.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout
{
    /// <summary>하단 상태 문구 종류 — 없음 / 저장하지 않은 변경이 있다.</summary>
    public enum SettingsFooterStatus { None, Unsaved }

    /// <summary>하단 줄 한 번의 판정 결과.</summary>
    public readonly struct SettingsFooterState
    {
        /// <summary>확인·취소 버튼을 보일지 — 저장할 것이 없는 탭(잠금·도움말·정보·개발자 도구)이거나 인라인 확인 카드가 펼쳐져 있으면 숨긴다.</summary>
        public readonly bool ShowButtons;
        /// <summary>확인을 누를 수 있는지 — 버튼을 보일 때만(숨길 때는 잠가 둔다).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/SettingsFooterModel.cs` — `Decide` 근처:

바꾸기 전:
```csharp
        /// noSaveTab: 지금 탭에 확인으로 저장할 것이 없는가(가이드·About·디버그·초기화). serverTab: 서버 탭인가.
        /// dirty: 설정창에 저장되지 않은 변경이 있는가(어느 탭에서 바꿨든). 저장할 것이 없는 탭에서도 다른 탭에서 바꾼 것이
        /// 남아 있으면 "저장 안 된 변경 있음"은 보인다 — 버튼이 없어도 닫으면 묻는다는 것을 미리 알린다.
        /// </summary>
        public static SettingsFooterState Decide(bool noSaveTab, bool serverTab, bool dirty)
        {
            if (noSaveTab)
                return new SettingsFooterState(false, false, false, dirty ? SettingsFooterStatus.Unsaved : SettingsFooterStatus.None);
            if (serverTab)
                return new SettingsFooterState(true, false, false, SettingsFooterStatus.ServerApplyOnly);
            return new SettingsFooterState(true, true, dirty, dirty ? SettingsFooterStatus.Unsaved : SettingsFooterStatus.None);
        }

        /// <summary>상태 문구(번역 적용) — None이면 빈 문자열.</summary>
        public static string StatusText(SettingsFooterStatus status)
        {
            switch (status)
            {
                case SettingsFooterStatus.Unsaved: return Loc.T("저장 안 된 변경 있음");
                case SettingsFooterStatus.ServerApplyOnly: return Loc.T("'서버 연결' 탭은 [서버 설정 적용]으로 저장해요");   // 탭 이름(C2)·버튼 이름 대괄호 — 줄째 없애는 것은 C5
                default: return "";
            }
        }
```
바꾼 뒤:
```csharp
        /// [확인]으로 저장할 것이 없는 탭 — GUI/UISettingEnums.TabsEnum의 이름(이 어셈블리는 GUI를 모른다 — 부르는 쪽이 이름을 넘긴다). 잠금(잠그기·켤 때 잠그기·
        /// 비밀번호 바꾸기 — 모두 바로 저장)·도움말·정보·개발자 도구(스펙 §2-2·§9-1 ⑥). 기동 자가 점검(SettingsLayoutCheck)이 이 이름들이 탭 목록에 있는지 본다.
        /// </summary>
        public static readonly IReadOnlyList<string> NoSaveTabNames = new[] { "Lock", "Guide", "About", "Debug" };

        /// <summary>그 탭(TabsEnum 이름)에 [확인]으로 저장할 것이 없는가 — 이름은 대소문자까지 같아야 한다.</summary>
        public static bool IsNoSaveTab(string tabName)
        {
            if (string.IsNullOrEmpty(tabName)) return false;
            foreach (var name in NoSaveTabNames)
                if (string.Equals(name, tabName, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>NoSaveTabNames 가운데 지금 탭 목록(tabNames — TabsEnum 이름들)에 없는 이름(빈 목록 = 일치). 탭 이름을 바꾸고 표를 그대로 두면 하단 줄이 조용히 남는다.</summary>
        public static List<string> MissingNoSaveTabs(IEnumerable<string> tabNames)
        {
            var known = new HashSet<string>(tabNames ?? Array.Empty<string>(), StringComparer.Ordinal);
            var missing = new List<string>();
            foreach (var name in NoSaveTabNames)
                if (!known.Contains(name)) missing.Add(name);
            return missing;
        }

        /// <summary>
        /// noSaveTab: 지금 탭에 [확인]으로 저장할 것이 없는가(NoSaveTabNames). confirmOpen: 그 탭에 인라인 확인 카드(설정 초기화·잠그기·서버 다시 시작·내 목소리 등록
        /// 지우기·자비스 허용 모두 지우기)가 펼쳐져 있는가 — 카드에 [취소]가 따로 있다. dirty: 설정창에 저장되지 않은 변경이 있는가(어느 탭에서 바꿨든).
        /// 버튼을 숨겨도 다른 탭에서 바꾼 것이 남아 있으면 "저장하지 않은 변경이 있어요"는 보인다 — 버튼이 없어도 닫으면 묻는다는 것을 미리 알린다.
        /// </summary>
        public static SettingsFooterState Decide(bool noSaveTab, bool confirmOpen, bool dirty)
        {
            var status = dirty ? SettingsFooterStatus.Unsaved : SettingsFooterStatus.None;
            if (noSaveTab || confirmOpen)
                return new SettingsFooterState(false, false, false, status);
            return new SettingsFooterState(true, true, dirty, status);
        }

        /// <summary>상태 문구(번역 적용) — None이면 빈 문자열.</summary>
        public static string StatusText(SettingsFooterStatus status)
            => status == SettingsFooterStatus.Unsaved ? Loc.T("저장하지 않은 변경이 있어요") : "";

        /// <summary>
        /// [확인]이 화면 언어를 바꿔 앱을 다시 시작하는가 — 그때만 먼저 묻는다(스펙 §9-2, 확인 글은 Settings/ConfirmText.Language). committedLanguage = 지금 저장된
        /// 언어(Current), draftLanguage = [확인]이 저장할 언어(Draft). 둘 다 있고 다르면 true — SettingController가 커밋 뒤 다시 시작을 정하는 판정과 같다
        /// (저장된 언어가 없거나 고칠 판이 없으면 다시 시작하지 않는다).
        /// </summary>
        public static bool NeedsLanguageRestartConfirm(string committedLanguage, string draftLanguage)
            => committedLanguage != null && draftLanguage != null && !string.Equals(committedLanguage, draftLanguage, StringComparison.Ordinal);
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/ConfirmText.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Settings/ConfirmText.cs
// 새로 붙이는 확인 창의 문구(순수 — 스펙 2026-10-16 character-app-ui §9-2, 공통 설계 §5-4: 제목은 하려는 일, 본문은 무엇이 바뀌거나 지워지는지와 되돌릴 수
// 있는지, 버튼은 동사). 캐릭터 앱 C5 — 일반 탭 언어 바꾸기([확인]이 앱을 다시 시작한다 — 묻는 판정은 Layout/SettingsFooterModel.NeedsLanguageRestartConfirm).
// 부르는 곳: GUI/SettingsUi/SettingsSaveStatusView(설정 창 '저장하지 않고 닫을까요?' 카드 껍데기를 복제한 언어 바꾸기 카드).
// EditMode ConfirmTextTests·PureUiTextDumpTests(글 모으기)가 본다.
// EN: Copy for the new confirmations (spec §9-2) — the title says what is about to happen, the body what changes or goes and whether it
//     can be undone, the buttons are verbs. C5: changing the UI language (OK restarts the app).
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Settings
{
    /// <summary>확인 창 문구(번역됨 — 부를 때마다 지금 언어로).</summary>
    public static class ConfirmText
    {
        /// <summary>확인 창의 [취소] — 아무것도 하지 않고 접는다.</summary>
        public static string Cancel => Loc.T("취소");

        // ── 일반 탭 · 언어 바꾸기([확인]을 눌렀을 때, 고친 언어가 지금과 다를 때만) ──
        /// <summary>카드 머리 — 하려는 일.</summary>
        public static string LanguageTitle => Loc.T("언어 바꾸기");
        /// <summary>본문 — 바꾸면 앱이 다시 시작된다.</summary>
        public static string Language => Loc.T("언어를 바꾸면 앱이 다시 시작돼요. 지금 저장하고 다시 시작할까요?");
        /// <summary>확인 버튼 — 저장하고 다시 시작한다([취소]는 설정 창에 그대로 남는다).</summary>
        public static string LanguageOk => Loc.T("저장하고 다시 시작");
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/ConfirmText.cs.meta`

```text
fileFormatVersion: 2
guid: ff480c4998ba4e6f8c88113793ea70a2
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs` — «Row("Monitoring", "ConnectionCard/Server»:

바꾸기 전:
```csharp
            Row("Monitoring", "ConnectionCard/ServerApply", SettingLevel.Basic),                // 저장 방식 단계(C5)에서 Hidden — 그때까지는 서버 칸을 저장하는 유일한 길
```
바꾼 뒤:
```csharp
            Row("Monitoring", "ConnectionCard/ServerApply", SettingLevel.Hidden),               // [서버 설정 적용] — 숨김(스펙 §9-1 ⑤, 캐릭터 앱 C5): 서버 연결 탭도 [확인]으로 저장·다시 연결. 줄은 SettingsLayoutBaker의 카드 서명 행이라 지우지 않는다
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «// 연결 카드의 포트(고급)는 [서버 설정 적용] 바로 위 — 저장 방»:

바꾸기 전:
```csharp
            // 연결 카드의 포트(고급)는 [서버 설정 적용] 바로 위 — 저장 방식 단계(C5)에서 그 버튼이 숨김이 되면 고급 줄이 맨 아래가 된다.
```
바꾼 뒤:
```csharp
            // 연결 카드의 포트(고급)는 [서버 설정 적용] 바로 위 — 그 버튼은 저장 방식 단계(C5)에서 숨김이 되어(Settings/SettingLevels) 고급 줄이 보이는 줄의 맨 아래다
            // (런타임이 그 앞에 "고급" 소제목을 끼운다). 버튼 줄은 SettingsLayoutBaker의 카드 서명 행이라 이 표에 그대로 둔다.
```

- [ ] **Step 4: 화면에 붙이기 — 확인 카드 적어 두기, 하단 줄 표시기, 서버 연결 탭 [확인], 기동 자가 점검**

판정의 모양(`Decide`의 둘째 인자·상태 종류)이 바뀌어 하단 줄 표시기가 이 Step에서 따라가야 Assembly-CSharp가 컴파일된다 — Step 5 전에 이 Step을 다 한다.

설정 창 확인 카드 적어 두기(`Track`·`AnyOpen` — `Create`가 만든 카드는 저절로):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/InlineConfirmCard.cs` — «// EN: Runtime helper that clones the ba»:

바꾸기 전:
```csharp
// EN: Runtime helper that clones the baked inline confirm card (Reset tab) into another settings page, relabels it,
//     drops persistent onClick calls and wires runtime listeners; Show() also scrolls the card into view.
// ──────────────────────────────────────────────────────────────────────────────
using System;
```
바꾼 뒤:
```csharp
// 설정 창의 확인 카드는 모두 적어 두어(Track — Create가 만든 것은 저절로, 베이크된 '설정 초기화'·잠그기 카드는 배선하는 곳이) 펼쳐진 카드가 있는 동안
// 하단 [확인]·[취소]를 숨기게 한다(AnyOpen — 카드에 [취소]가 따로 있다, 스펙 2026-10-16 character-app-ui §9-1 ⑥⑩, 캐릭터 앱 C5).
// EN: Runtime helper that clones the baked inline confirm card (Reset tab) into another settings page, relabels it,
//     drops persistent onClick calls and wires runtime listeners; Show() also scrolls the card into view. Tracks the settings
//     window's confirm cards so the footer can hide its OK/Cancel while one is open.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/InlineConfirmCard.cs` — `OkName` 근처:

바꾸기 전:
```csharp
        /// <summary>확인·취소 버튼 오브젝트 이름.</summary>
        public const string OkName = "ConfirmOk", CancelName = "ConfirmCancel";

        /// <summary>
```
바꾼 뒤:
```csharp
        /// <summary>확인·취소 버튼 오브젝트 이름.</summary>
        public const string OkName = "ConfirmOk", CancelName = "ConfirmCancel";

        // 설정 창의 확인 카드(Track) — 펼쳐진 것이 있으면 하단 [확인]·[취소]를 숨긴다(AnyOpen). 씬을 다시 읽으면 옛 카드는 파괴되어(Unity null) 걸러진다.
        static readonly List<GameObject> s_tracked = new List<GameObject>();

        /// <summary>설정 창의 확인 카드를 적어 둔다(이미 있으면 그대로, 파괴된 옛 카드는 이때 지운다) — 하단 줄이 AnyOpen으로 본다.</summary>
        public static void Track(GameObject card)
        {
            s_tracked.RemoveAll(c => c == null);
            if (card != null && !s_tracked.Contains(card)) s_tracked.Add(card);
        }

        /// <summary>
        /// 적어 둔 확인 카드 가운데 지금 화면에 펼쳐진 것(activeInHierarchy — 보고 있는 탭의 펼친 카드만 그렇다: 다른 탭 페이지·닫힌 창·보기로 숨긴 카드는 아니다)이
        /// 있는가. 하단 줄 표시기(SettingsSaveStatusView)가 조작 직후·1초마다 부른다.
        /// </summary>
        public static bool AnyOpen()
        {
            for (int i = 0; i < s_tracked.Count; i++)
                if (s_tracked[i] != null && s_tracked[i].activeInHierarchy) return true;
            return false;
        }

        /// <summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/InlineConfirmCard.cs` — «cancel.onClick.AddListener(() => { go.Se»:

바꾸기 전:
```csharp
            cancel.onClick.AddListener(() => { go.SetActive(false); onCancel?.Invoke(); });
            return go;
```
바꾼 뒤:
```csharp
            cancel.onClick.AddListener(() => { go.SetActive(false); onCancel?.Invoke(); });
            Track(go);
            return go;
```

베이크된 '설정 초기화'·잠그기 확인 카드도 적어 둔다(서버 칸 저장 경로 주석 포함):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — «confirmGo.SetActive(false);»:

바꾸기 전:
```csharp
            confirmGo.SetActive(false);
            // 확인 카드는 긴 일반 탭의 맨 끝이라 켜기만 하면 보이는 곳 아래에 열려 [초기화]가 아무 일도 안 하는 것처럼 보였다 — 켜고 보이게 스크롤한다
```
바꾼 뒤:
```csharp
            confirmGo.SetActive(false);
            InlineConfirmCard.Track(confirmGo);   // 펼친 동안 하단 [확인]·[취소]를 숨긴다 — 카드의 [취소]와 두 벌로 보였다(스펙 §9-1 ⑥, 캐릭터 앱 C5)
            // 확인 카드는 긴 일반 탭의 맨 끝이라 켜기만 하면 보이는 곳 아래에 열려 [초기화]가 아무 일도 안 하는 것처럼 보였다 — 켜고 보이게 스크롤한다
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — «confirmGo.SetActive(false);»:

바꾸기 전:
```csharp
            confirmGo.SetActive(false);
            var lockBtn = lockOn.GetComponent<Button>();
```
바꾼 뒤:
```csharp
            confirmGo.SetActive(false);
            InlineConfirmCard.Track(confirmGo);   // 하단 줄 규칙(잠금 탭은 원래 저장할 것이 없는 탭이라 버튼이 없다 — 확인 카드도 같은 규칙으로 적어 둔다)
            var lockBtn = lockOn.GetComponent<Button>();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — «/// '서버 설정 적용'·확인이 저장한다), 가림/[보기]·형식 안내 »:

바꾸기 전:
```csharp
        /// '서버 설정 적용'·확인이 저장한다), 가림/[보기]·형식 안내 줄을 붙인다(AccessTokenRow). 행이 없으면(베이커 미실행) 경고만 남긴다.
```
바꾼 뒤:
```csharp
        /// [확인]이 저장하고 다시 연결한다 — 캐릭터 앱 C5), 가림/[보기]·형식 안내 줄을 붙인다(AccessTokenRow). 행이 없으면(베이커 미실행) 경고만 남긴다.
```

하단 줄 표시기 — 확인 카드가 펼쳐진 동안 숨김:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs` — «// 다시 재서 확인 버튼 강조·"저장 안 된 변경 있음"·서버 탭 잠금»:

바꾸기 전:
```csharp
// 다시 재서 확인 버튼 강조·"저장 안 된 변경 있음"·서버 탭 잠금 이유를 그리고(판정은 Layout/SettingsFooterModel), 저장할 것이 없는 탭에서는
// 확인·취소를 숨긴다. ✕·Esc로 닫으려 할 때 미저장 변경이 있으면 "저장하지 않고 닫을까요?" 카드([저장하고 닫기]/[버리기]/[계속 편집])를 띄운다.
// 씬 요소(BottomBar/SaveStatus, UnsavedCloseAlert)는 Editor/SettingsSaveUiBaker가 굽고, UiRuntimeBootstrap.Windows가 SettingPanel에 붙여 Bind한다.
// EN: Footer + close-confirm presenter for the settings window: re-measures unsaved changes after user input (and every second),
//     highlights OK / shows "unsaved changes" / explains the server-tab lock (SettingsFooterModel), hides OK/Cancel on tabs with
//     nothing to save, and shows the "close without saving?" card. Scene parts baked by SettingsSaveUiBaker.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI.CharacterUi;
```
바꾼 뒤:
```csharp
// 다시 재서 확인 버튼 강조·"저장하지 않은 변경이 있어요"를 그리고(판정은 Layout/SettingsFooterModel), 저장할 것이 없는 탭(잠금·도움말·정보·개발자 도구)과
// 인라인 확인 카드가 펼쳐진 동안(GUI/Widgets/InlineConfirmCard.AnyOpen — 카드에 [취소]가 따로 있다)은 확인·취소를 숨긴다(캐릭터 앱 C5, 스펙 2026-10-16
// character-app-ui §9-1 — 서버 연결 탭도 [확인]으로 저장한다). ✕·Esc로 닫으려 할 때 미저장 변경이 있으면 "저장하지 않고 닫을까요?" 카드([저장하고 닫기]/
// [버리기]/[계속 편집])를 띄운다.
// 씬 요소(BottomBar/SaveStatus, UnsavedCloseAlert)는 Editor/SettingsSaveUiBaker가 굽고, UiRuntimeBootstrap.Windows가 SettingPanel에 붙여 Bind한다.
// EN: Footer + close-confirm presenter for the settings window: re-measures unsaved changes after user input (and every second),
//     highlights OK / shows "unsaved changes" (SettingsFooterModel), hides OK/Cancel on tabs with nothing to save and while an inline
//     confirm card is open, and shows the "close without saving?" card. Scene parts baked by SettingsSaveUiBaker.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI.CharacterUi;
using OpenMascotAI.GUI.Widgets;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs` — «serverTab: tab == (int)UISettingEnums.Ta»:

바꾸기 전:
```csharp
                serverTab: tab == (int)UISettingEnums.TabsEnum.Server,
```
바꾼 뒤:
```csharp
                confirmOpen: InlineConfirmCard.AnyOpen(),   // 펼친 확인 카드에 [취소]가 따로 있다 — 하단 [취소]까지 두 벌로 보이지 않게(스펙 §9-1 ⑥⑩)
```

저장할 것이 없는 탭은 순수 표로, 서버 연결 탭도 [확인]으로 저장:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Close.cs` — «// 기존 확인·취소 경로로 잇는다. 저장할 것이 없는 탭(도움말·정보·»:

바꾸기 전:
```csharp
// 기존 확인·취소 경로로 잇는다. 저장할 것이 없는 탭(도움말·정보·개발자 도구)을 정하고, 탭 전환·창 열기/닫기를 하단 줄
// (SettingsSaveStatusView — 확인 강조·"저장 안 된 변경 있음"·서버 탭 잠금 이유)에 알린다.
```
바꾼 뒤:
```csharp
// 기존 확인·취소 경로로 잇는다. 저장할 것이 없는 탭(잠금·도움말·정보·개발자 도구 — 이름 표는 Layout/SettingsFooterModel)을 정하고, 탭 전환·창 열기/닫기를
// 하단 줄(SettingsSaveStatusView — 확인 강조·"저장하지 않은 변경이 있어요"·확인 카드가 펼쳐진 동안 숨김)에 알린다(캐릭터 앱 C5).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Close.cs` — `IsNoSaveTab` 근처:

바꾸기 전:
```csharp
        /// 확인으로 저장할 것이 없는 탭인가(C16) — 도움말·정보·개발자 도구는 하단 확인·취소를 숨긴다. 옛 초기화 탭(자기 확인 카드에 취소가 따로 있어
        /// 취소 버튼이 두 개로 보였다)은 2026-10 탭 재구성으로 '일반' 탭 맨 아래 카드가 됐다 — 인라인 확인 카드가 열린 동안 하단 줄을 숨기는 규칙과
        /// 잠금 탭(잠금 + 비밀번호 — 바로 저장뿐) 숨기기는 저장 방식 단계(C5, 스펙 2026-10-16 character-app-ui §9-1)가 더한다.
        /// </summary>
        public static bool IsNoSaveTab(int tab)
        {
            switch ((UISettingEnums.TabsEnum)tab)
            {
                case UISettingEnums.TabsEnum.Guide:
                case UISettingEnums.TabsEnum.About:
                case UISettingEnums.TabsEnum.Debug:
                    return true;
                default:
                    return false;
            }
        }
```
바꾼 뒤:
```csharp
        /// 확인으로 저장할 것이 없는 탭인가(C16, 캐릭터 앱 C5) — 잠금(잠그기·켤 때 잠그기·비밀번호 바꾸기 — 모두 바로 저장)·도움말·정보·개발자 도구는 하단
        /// 확인·취소를 숨긴다(스펙 2026-10-16 character-app-ui §9-1 ⑥). 이름 표와 판정은 순수 Layout/SettingsFooterModel.IsNoSaveTab(EditMode 테스트 —
        /// 탭 이름은 TabsEnum의 이름). 인라인 확인 카드가 펼쳐진 동안 숨기는 규칙은 하단 줄 표시기가 함께 본다(InlineConfirmCard.AnyOpen).
        /// </summary>
        public static bool IsNoSaveTab(int tab) => OpenMascotAI.Layout.SettingsFooterModel.IsNoSaveTab(((UISettingEnums.TabsEnum)tab).ToString());
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Close.cs` — «/// <summary>확인 카드 [저장하고 닫기] — 확인 버튼과 같은»:

바꾸기 전:
```csharp
        /// <summary>확인 카드 [저장하고 닫기] — 확인 버튼과 같은 경로(서버 탭이어서 확인이 잠겨 있어도 커밋한다 — 서버 주소 변경은 커밋 부수효과가 재접속한다).</summary>
```
바꾼 뒤:
```csharp
        /// <summary>확인 카드 [저장하고 닫기] — 확인 버튼과 같은 경로(서버 주소 변경은 커밋 부수효과가 다시 연결한다).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Tabs.cs` — `OnTabServer` 근처:

바꾸기 전:
```csharp
        /// <summary>서버 탭 — 페이지 전환 후 5초 상태 폴링 시작. cycleStatus=true라 확인 버튼이 잠긴다(서버 탭은 '서버 적용' 버튼이 확정 경로).</summary>
        public void OnTabServer()
        {
            _panelManager.TabUpdate((int)UISettingEnums.TabsEnum.Server);
            StartServerStatusPolling();

            cycleStatus = true;
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 서버 연결 탭 — 페이지 전환 후 5초 상태 폴링 시작. 이 탭도 [확인]으로 저장하고, 서버 칸이 바뀌었으면 커밋 부수효과가 다시 연결한다(캐릭터 앱 C5 —
        /// 옛 '서버 설정 적용' 버튼은 숨김, 그 버튼 때문에 확인을 잠그던 cycleStatus=true는 없앴다). 시작 화면에서 넘겨받은 칸도 이 [확인]으로 저장한다.
        /// </summary>
        public void OnTabServer()
        {
            _panelManager.TabUpdate((int)UISettingEnums.TabsEnum.Server);
            StartServerStatusPolling();

            cycleStatus = false;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Tabs.cs` — «RefreshSaveStatus();        // 서버 탭 잠금 이»:

바꾸기 전:
```csharp
            RefreshSaveStatus();        // 서버 탭 잠금 이유·저장할 것 없는 탭의 버튼 숨김
```
바꾼 뒤:
```csharp
            RefreshSaveStatus();        // 저장할 것 없는 탭·확인 카드가 펼쳐진 탭의 버튼 숨김
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.cs` — «/// <summary>확인 버튼(씬 onClick=OnSettingsA»:

바꾸기 전:
```csharp
        /// <summary>확인 버튼(씬 onClick=OnSettingsApply) — 서버 탭에서는 잠긴다(OkButton).</summary>
```
바꾼 뒤:
```csharp
        /// <summary>확인 버튼(씬 onClick=OnSettingsApply) — 저장할 것이 없는 탭과 인라인 확인 카드가 펼쳐진 동안은 숨는다(SettingsSaveStatusView, 캐릭터 앱 C5).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.cs` — «/// <summary>현재 탭이 서버 탭인지(확인 버튼 잠금 판정용) »:

바꾸기 전:
```csharp
        /// <summary>현재 탭이 서버 탭인지(확인 버튼 잠금 판정용) — OnTab*가 갱신하고 OkButton(!cycleStatus)로 반영한다.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 옛 서버 탭 확인 잠금 표시 — OnTab*가 갱신하고 OkButton(!cycleStatus)로 반영한다. 서버 연결 탭도 [확인]으로 저장하게 되어(캐릭터 앱 C5 — [서버 설정 적용]
        /// 숨김) 늘 false다. 씬에 직렬화된 공개 칸이라 이름은 그대로 둔다.
        /// </summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.cs` — «/// <summary>확인 버튼 활성/비활성(서버 탭에서는 잠근다).<»:

바꾸기 전:
```csharp
        /// <summary>확인 버튼 활성/비활성(서버 탭에서는 잠근다).</summary>
```
바꾼 뒤:
```csharp
        /// <summary>확인 버튼 활성/비활성 — 탭을 바꿀 때 켠다(숨김·잠금은 하단 줄 표시기가 정한다).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.ServerTab.cs` — «// 서버 상태 5초 폴링 시작/종료, 공인 IP 조회(api.ipify»:

바꾸기 전:
```csharp
// 서버 상태 5초 폴링 시작/종료, 공인 IP 조회(api.ipify.org), '서버 적용'(Draft→Current 승격·저장·재접속), LLM 재시작 요청.
```
바꾼 뒤:
```csharp
// 서버 상태 5초 폴링 시작/종료, 공인 IP 조회(api.ipify.org), '서버 적용'(Draft→Current 승격·저장·재접속 — 그 버튼은 캐릭터 앱 C5부터 숨김이라 서버 칸도
// [확인]이 저장하고 다시 연결한다(OnSettingsApply → RunCommitSideEffects); 이 경로는 씬 onClick 참조라 남는다), LLM 재시작 요청.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.ServerTab.cs` — «/// <summary>isApply=false: 저장값을 서버 입력창에»:

바꾸기 전:
```csharp
        /// <summary>isApply=false: 저장값을 서버 입력창에 표시(LoadSettings 경로). true: '서버 적용' 버튼(씬 onClick) — Draft(IP·포트·접속 토큰)를 Current로
        /// 승격·저장하고 즉시 재접속한다(토큰 입력칸 표시는 바인딩 LoadAll이 맡는다).</summary>
```
바꾼 뒤:
```csharp
        /// <summary>isApply=false: 저장값을 서버 입력창에 표시(LoadSettings 경로). true: '서버 적용' 버튼(씬 onClick — 캐릭터 앱 C5부터 그 줄은 숨김, Settings/SettingLevels)
        /// — Draft(IP·포트·접속 토큰)를 Current로 승격·저장하고 즉시 재접속한다(토큰 입력칸 표시는 바인딩 LoadAll이 맡는다). 지금 서버 칸은 [확인]이 저장한다.</summary>
```

기동 자가 점검 — 숨김 탭 이름 표도 탭 목록과 대조(로그 줄 글이 바뀐다):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsLayoutCheck.cs` — «// 본다(C1 검토 후속 M7 — TabsEnum·페이지 이름을 바꾸고»:

바꾸기 전:
```csharp
// 본다(C1 검토 후속 M7 — TabsEnum·페이지 이름을 바꾸고 표를 그대로 두면 조용히 아무것도 열지 않는다).
```
바꾼 뒤:
```csharp
// 본다(C1 검토 후속 M7 — TabsEnum·페이지 이름을 바꾸고 표를 그대로 두면 조용히 아무것도 열지 않는다). 하단 [확인]·[취소]를 숨기는 탭 이름 표
// (Layout/SettingsFooterModel.NoSaveTabNames — 캐릭터 앱 C5)도 같은 줄에서 본다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsLayoutCheck.cs` — `TabTableDrift` 근처:

바꾸기 전:
```csharp
            if (drift.Count == 0) Debug.Log("[SettingsLayout] 탭 별칭·페이지 단계 — 탭과 일치");
            else Debug.LogWarning("[SettingsLayout] 탭 표가 지금 탭과 다름(SettingsTabNames.Aliases·SettingLevels 페이지 단계): " + string.Join(" / ", drift));
        }

        /// <summary>별칭 대상이 TabsEnum에 없거나 페이지 통째 단계의 페이지가 ContentArea에 없는 것(빈 목록 = 일치).</summary>
        static List<string> TabTableDrift(Transform settingRt)
        {
            var drift = new List<string>();
            foreach (var target in SettingsTabNames.MissingAliasTargets(System.Enum.GetNames(typeof(UISettingEnums.TabsEnum))))
                drift.Add("별칭 대상 탭 없음 " + target);   // loc-ignore — 로그용
```
바꾼 뒤:
```csharp
            if (drift.Count == 0) Debug.Log("[SettingsLayout] 탭 별칭·페이지 단계·하단 줄 숨김 탭 — 탭과 일치");
            else Debug.LogWarning("[SettingsLayout] 탭 표가 지금 탭과 다름(SettingsTabNames.Aliases·SettingLevels 페이지 단계·SettingsFooterModel.NoSaveTabNames): " + string.Join(" / ", drift));
        }

        /// <summary>별칭 대상·하단 줄을 숨기는 탭이 TabsEnum에 없거나 페이지 통째 단계의 페이지가 ContentArea에 없는 것(빈 목록 = 일치).</summary>
        static List<string> TabTableDrift(Transform settingRt)
        {
            var drift = new List<string>();
            var tabNames = System.Enum.GetNames(typeof(UISettingEnums.TabsEnum));
            foreach (var target in SettingsTabNames.MissingAliasTargets(tabNames))
                drift.Add("별칭 대상 탭 없음 " + target);   // loc-ignore — 로그용
            foreach (var tab in OpenMascotAI.Layout.SettingsFooterModel.MissingNoSaveTabs(tabNames))
                drift.Add("하단 줄 숨김 탭 없음 " + tab);   // loc-ignore — 로그용
```

주석 — 서버 칸 저장 경로와 새 하단 줄 글(동작은 그대로):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs` — «/// <summary>서버 IP·포트·접속 토큰 문자열. 설정창 '서버»:

바꾸기 전:
```csharp
    /// <summary>서버 IP·포트·접속 토큰 문자열. 설정창 '서버 설정 적용'이 즉시 Current로 승격한다(CarryOverExternalFields 대상 아님).</summary>
```
바꾼 뒤:
```csharp
    /// <summary>
    /// 서버 IP·포트·접속 토큰 문자열. 설정창 서버 연결 탭이 Draft를 편집하고 [확인]이 저장한 뒤 바뀌었으면 다시 연결한다(캐릭터 앱 C5 — 숨긴 '서버 설정 적용'
    /// 버튼의 즉시 승격 경로는 코드에 남아 있다; CarryOverExternalFields 대상 아님).
    /// </summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs` — «/// 서버 탭 입력칸이 Draft를 편집하고 '서버 설정 적용'(또는 »:

바꾸기 전:
```csharp
        /// 서버 탭 입력칸이 Draft를 편집하고 '서버 설정 적용'(또는 확인)이 저장한다. 비밀값이라 로그·디버그 탭·진단에 쓰지 않는다
```
바꾼 뒤:
```csharp
        /// 서버 탭 입력칸이 Draft를 편집하고 [확인]이 저장한다(캐릭터 앱 C5). 비밀값이라 로그·디버그 탭·진단에 쓰지 않는다
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsService.cs` — «/// draft를 확인으로 커밋하면 current가 바뀌는가(C3 "저»:

바꾸기 전:
```csharp
        /// draft를 확인으로 커밋하면 current가 바뀌는가(C3 "저장 안 된 변경 있음"·닫기 확인 카드). 설정창 밖에서 Current에 바로 쓰는 필드
```
바꾼 뒤:
```csharp
        /// draft를 확인으로 커밋하면 current가 바뀌는가(C3 "저장하지 않은 변경이 있어요"·닫기 확인 카드). 설정창 밖에서 Current에 바로 쓰는 필드
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/CharacterViewSnapshot.cs` — «// 설정창 하단의 "저장 안 된 변경 있음"(C3)은 Differs로 »:

바꾸기 전:
```csharp
// 설정창 하단의 "저장 안 된 변경 있음"(C3)은 Differs로 원본과 달라졌는지 묻는다.
```
바꾼 뒤:
```csharp
// 설정창 하단의 "저장하지 않은 변경이 있어요"(C3 — 캐릭터 앱 C5에서 해요체)는 Differs로 원본과 달라졌는지 묻는다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — «/// 설정창 하단의 "저장 안 된 변경 있음"·닫기 확인 카드에 들어간»:

바꾸기 전:
```csharp
        /// 설정창 하단의 "저장 안 된 변경 있음"·닫기 확인 카드에 들어간다(SettingsSaveStatusView). 원래 자리로 돌려놓았으면 false.
```
바꾼 뒤:
```csharp
        /// 설정창 하단의 "저장하지 않은 변경이 있어요"·닫기 확인 카드에 들어간다(SettingsSaveStatusView). 원래 자리로 돌려놓았으면 false.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs` — «/// (확인 강조·"저장 안 된 변경 있음"·서버 탭 잠금 이유·저장할»:

바꾸기 전:
```csharp
        /// (확인 강조·"저장 안 된 변경 있음"·서버 탭 잠금 이유·저장할 것 없는 탭의 버튼 숨김)를 SettingPanel에 붙인다.
```
바꾼 뒤:
```csharp
        /// (확인 강조·"저장하지 않은 변경이 있어요"·저장할 것 없는 탭과 인라인 확인 카드가 펼쳐진 동안의 버튼 숨김 — 캐릭터 앱 C5)를 SettingPanel에 붙인다.
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsServiceTests.cs` — «// 설정창의 "저장 안 된 변경 있음"·닫기 확인 카드가 쓴다. 설정창»:

바꾸기 전:
```csharp
        // 설정창의 "저장 안 된 변경 있음"·닫기 확인 카드가 쓴다. 설정창 밖에서 Current에 바로 쓰는 필드
```
바꾼 뒤:
```csharp
        // 설정창의 "저장하지 않은 변경이 있어요"·닫기 확인 카드가 쓴다. 설정창 밖에서 Current에 바로 쓰는 필드
```

도움말 탭 내장 요약본 — 설정 창 저장 방식 글(C4cd 검토 후속 M2 — 합니다체·한국어 전용 그대로, 트레이 메뉴 절은 그대로):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Guide/GuideViewer.Sections.cs` — «// 트레이 이름 그대로 — 도움말·정보는 C4d가 트레이에서도 바꿨고,»:

바꾸기 전:
```csharp
        // 트레이 이름 그대로 — 도움말·정보는 C4d가 트레이에서도 바꿨고, 나머지(로그·조용한 모드·마스코트 표시 등)는 트레이 이름 단계(C7)가 트레이와 이 절을 함께 고친다.
        /// <summary>내장 요약 섹션 — 표시 순서대로 (제목, 본문). BuildBody·BuildInline이 읽는다.</summary>
```
바꾼 뒤:
```csharp
        // 트레이 이름 그대로 — 도움말·정보는 C4d가 트레이에서도 바꿨고, 나머지(로그·조용한 모드·마스코트 표시 등)는 트레이 이름 단계(C7)가 트레이와 이 절을 함께 고친다.
        // 2026-10-22 갱신(캐릭터 앱 C5 — 스펙 2026-10-16 character-app-ui §9-1): 설정 창 저장 방식 — 하단 [확인]으로 저장·[취소]는 되돌림(서버 연결 탭도
        // [확인]으로 저장하고 다시 연결 — [서버 설정 적용]은 숨겼다), 저장할 것이 없는 탭(잠금·도움말·정보·개발자 도구)에는 [확인]·[취소]가 없다, '바로 저장'은
        // [취소]로 되돌릴 수 없다. 화면 버튼만 대괄호([확인]·[취소]·[표정·모션 설정]·[소리 테스트]·[비밀번호를 잊었나요?]) — 탭·칸·카드·표시 이름은 작은따옴표.
        // '바로 저장'은 씬 배지 글(Settings/SettingsLayoutSpec.SaveInstantlyBadge)과 같은 말이다 — EditMode GuideSummaryTextTests가 이 파일을 글로 읽어 맞춘다.
        /// <summary>내장 요약 섹션 — 표시 순서대로 (제목, 본문). BuildBody·BuildInline이 읽는다.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Guide/GuideViewer.Sections.cs` — «"타이틀바를 끌어 창을 옮기고 모서리를 끌어 크기를 바꿉니다. 하단 '확»:

바꾸기 전:
```csharp
             "타이틀바를 끌어 창을 옮기고 모서리를 끌어 크기를 바꿉니다. 하단 '확인'으로 저장하고, " +
             "'취소'는 저장 없이 닫습니다. 저장하지 않은 변경이 있으면 X나 Esc로 닫을 때 한 번 묻습니다. " +
             "'바로 저장' 표시가 있는 카드는 바꾸는 즉시 저장됩니다.\n" +
             "· 캐릭터 — 캐릭터 가져오기·교체, 크기와 움직임, 감정 이미지(고급). '표정·모션 설정'에서 " +
             "표정·모션을 조정합니다.\n" +
             "· 서버 연결 — 서버 주소·접속 코드(다른 컴퓨터의 서버가 코드를 켰을 때만)와 연결 상태. 포트 번호는 고급입니다.\n" +
             "· 소리·마이크 — 목소리가 나올 장치와 볼륨, 마이크, 내 목소리만 듣기. 소리 나올 장치는 고르는 즉시 바뀌니 " +
             "'소리 테스트'로 확인하세요.\n" +
             "· 일반 — 표시 언어, 시작할 때, 리얼톡(말 거는 정도 — 화면 읽는 해상도는 '높음' 이상 권장), 알림, " +
             "단축키, 맨 아래 '설정 초기화'."),

            ("문제 해결",
             "· 대답이 없을 때 — 서버가 켜져 있는지 확인한 뒤, 설정 > 서버 연결에서 서버 주소를 " +
             "확인하고 적용하세요. 화면 하단 상태등이 연결 상태를 표시합니다.\n" +
             "· 소리가 안 날 때 — 설정 > 소리·마이크의 '소리 나올 장치'를 '소리 테스트'로 확인하고, " +
             "관리 패널 '목소리·듣기'에서 목소리가 켜져 있는지 보세요.\n" +
             "· 마이크가 안 잡힐 때 — 트레이 메뉴의 마이크가 켜져 있는지, 설정 > 소리·마이크의 " +
             "마이크 장치가 맞는지 확인하세요.\n" +
             "· 트레이 아이콘이 안 보일 때 — 캐릭터를 마우스 오른쪽 버튼으로 누르면 같은 메뉴가 " +
             "열립니다. 트레이 등록에 실패하면 프로그램이 작업표시줄에 그대로 남습니다. 재시작하면 " +
             "대부분 복구됩니다.\n" +
             "· 비밀번호를 잊었을 때 — 잠금 화면의 '비밀번호를 잊었나요?'로 설정을 처음 상태로 되돌리는 수밖에 없습니다. " +
```
바꾼 뒤:
```csharp
             "타이틀바를 끌어 창을 옮기고 모서리를 끌어 크기를 바꿉니다. 고친 것은 하단 [확인]으로 저장하고, " +
             "[취소]는 저장하지 않고 닫습니다 — 서버 연결 탭도 [확인]으로 저장하고 서버에 다시 연결합니다. " +
             "저장하지 않은 변경이 있으면 X나 Esc로 닫을 때 한 번 묻습니다. 잠금·도움말·정보·개발자 도구 탭은 " +
             "저장할 것이 없어 [확인]·[취소]가 없습니다.\n" +
             "'바로 저장' 표시가 있는 카드는 바꾸는 즉시 저장되고, [취소]로 되돌릴 수 없습니다.\n" +
             "· 캐릭터 — 캐릭터 가져오기·교체, 크기와 움직임, 감정 이미지(고급). [표정·모션 설정]에서 " +
             "표정·모션을 조정합니다.\n" +
             "· 서버 연결 — 서버 주소·접속 코드(다른 컴퓨터의 서버가 코드를 켰을 때만)와 연결 상태. 포트 번호는 고급입니다.\n" +
             "· 소리·마이크 — 목소리가 나올 장치와 볼륨, 마이크, 내 목소리만 듣기. 소리 나올 장치는 고르는 즉시 바뀌니 " +
             "[소리 테스트]로 확인하세요.\n" +
             "· 일반 — 표시 언어, 시작할 때, 리얼톡(말 거는 정도 — 화면 읽는 해상도는 '높음' 이상 권장), 알림, " +
             "단축키, 맨 아래 '설정 초기화'."),

            ("문제 해결",
             "· 대답이 없을 때 — 서버가 켜져 있는지 확인한 뒤, 설정 > 서버 연결에서 서버 주소를 " +
             "확인하고 [확인]을 누르세요. 화면 하단 상태등이 연결 상태를 표시합니다.\n" +
             "· 소리가 안 날 때 — 설정 > 소리·마이크의 '소리 나올 장치'를 [소리 테스트]로 확인하고, " +
             "관리 패널 '목소리·듣기'에서 목소리가 켜져 있는지 보세요.\n" +
             "· 마이크가 안 잡힐 때 — 트레이 메뉴의 마이크가 켜져 있는지, 설정 > 소리·마이크의 " +
             "마이크 장치가 맞는지 확인하세요.\n" +
             "· 트레이 아이콘이 안 보일 때 — 캐릭터를 마우스 오른쪽 버튼으로 누르면 같은 메뉴가 " +
             "열립니다. 트레이 등록에 실패하면 프로그램이 작업표시줄에 그대로 남습니다. 재시작하면 " +
             "대부분 복구됩니다.\n" +
             "· 비밀번호를 잊었을 때 — 잠금 화면의 [비밀번호를 잊었나요?]로 설정을 처음 상태로 되돌리는 수밖에 없습니다. " +
```

- [ ] **Step 5: 테스트 통과 확인, 남은 옛 자리 찾기**

```powershell
. "<스크래치>\c5c6unity\c5c6unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.SettingsFooterModelTests|OpenMascotAI.Settings.Tests.ConfirmTextTests|OpenMascotAI.Settings.Tests.SettingLevelsTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests|OpenMascotAI.UiText.Tests.GuideSummaryTextTests", "-testResults", "$Proj\Logs\c5c6_t1.xml", "-logFile", "$Proj\Logs\c5c6_t1.log")
Read-TestRun "$Proj\Logs\c5c6_t1.xml"
Show-CompileErrors "$Proj\Logs\c5c6_t1.log"
$CS = Get-ChildItem -Recurse -Filter *.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI, OpenMascotAI_Client/Assets/Tests/EditMode | ForEach-Object { $_.FullName }
Select-String -Path $CS -Pattern 'serverTab:|ServerApplyOnly|cycleStatus = true|Loc\.T\("저장 안 된 변경 있음"\)|\[서버 설정 적용\]으로 저장해요' | ForEach-Object { "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
```

Expected: `total=45 passed=45 failed=0`(SettingsFooterModel 8 + ConfirmText 2 + SettingLevels 33 + PureUiTextDump 1 + GuideSummaryText 1), `error CS` 없음(하단 줄 표시기·설정 창이 새 판정으로 컴파일된다), 찾기는 아무 줄도 없다(서버 탭 갈래·확인 잠금·옛 하단 글이 코드·테스트에 남지 않았다 — 옛 베이커 `Editor/SettingsSaveUiBaker`의 머리 주석은 재실행 금지 베이커의 기록이라 찾기에 걸리지 않는 꼴로 두었다).

- [ ] **Step 6: 번역 표 — `sync` 한 번, 채움 하나**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +4 −2 → 1020개`, `web: +0 −0 → 1702개`(전체 수는 시작 때 표 크기에 따라 다르다 — 더하고 지운 수가 맞으면 된다). 지운 것은 옛 하단 글 둘("저장 안 된 변경 있음"·"'서버 연결' 탭은 [서버 설정 적용]으로 저장해요"), 더한 것은 아래 채움의 넷(새 하단 글과 언어 바꾸기 카드 글 셋 — 카드는 Task 2에서 붙이지만 키는 `Loc.T`가 있는 지금 들어간다). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c5c6_t1_client.json`

```json
{
 "저장하지 않은 변경이 있어요": "Unsaved changes",
 "언어 바꾸기": "Change language",
 "언어를 바꾸면 앱이 다시 시작돼요. 지금 저장하고 다시 시작할까요?": "Changing the language restarts the app. Save and restart now?",
 "저장하고 다시 시작": "Save and restart"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c5c6_t1_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 4개 채움`, `[]`, `OK`, `위반 58건 · 기준치 51건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`(그대로 — 지운 두 글은 기준치에 없었고 새 글은 해요체에 금지어가 없다). 새 위반이 나오면 멈추고 그 문구(또는 채움의 영어)를 고친다.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/SettingsFooterModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/ConfirmText.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/ConfirmText.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/InlineConfirmCard.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Close.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Tabs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.ServerTab.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsLayoutCheck.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsService.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/CharacterViewSnapshot.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/SettingsFooterModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/ConfirmTextTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/ConfirmTextTests.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsServiceTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Guide/GuideViewer.Sections.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/GuideSummaryTextTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/GuideSummaryTextTests.cs.meta OpenMascotAI_Client/Assets/Resources/Localization/en.json
git status --short
git commit -m "feat(client): 설정 창 저장 규칙 하나 — 서버 연결 탭도 [확인]으로 저장하고 다시 연결([서버 설정 적용] 숨김·확인 잠금과 하단 안내 줄·SettingsFooterModel 서버 탭 갈래 없앰), 하단 [확인]·[취소]는 저장할 것이 없는 탭(잠금·도움말·정보·개발자 도구 — 이름 표 NoSaveTabNames, 기동 자가 점검이 대조)과 인라인 확인 카드가 펼쳐진 동안 숨김(InlineConfirmCard.Track·AnyOpen — '설정 초기화' 카드에서 [취소]가 두 벌이던 것), 하단 글 해요체 '저장하지 않은 변경이 있어요', 언어 바꾸기 확인 판정과 글(ConfirmText — 카드는 다음 커밋), 도움말 내장 요약본의 저장 방식 글([확인]·[취소] 대괄호·서버 연결 탭도 [확인]·저장할 것이 없는 탭·'바로 저장'은 [취소]로 되돌릴 수 없음 — 배지 글 상수와 맞추는 EditMode 테스트 GuideSummaryTextTests, C4cd 검토 후속 M2), 번역 표 sync — 스펙 2026-10-16 character-app-ui §9-1·§9-2, 캐릭터 앱 C5

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고 — 씬·프리팹·게이트 파일이 없다).

---

### Task 2: C5 언어 바꾸기 확인과 '바로 저장' 표시 — 언어 카드, 자비스 켜기 줄 배지와 안내 줄, 배지 풍선 도움말

스펙 §9-1 ④⑦·§9-2 마지막 줄·§3-3·§5-1. ① **언어 바꾸기 확인**: [확인]이 화면 언어를 바꾸면 커밋 뒤 앱이 다시 시작되므로 먼저 묻는다(Task 1의 `SettingsFooterModel.NeedsLanguageRestartConfirm` — 저장된 언어(Current)와 고친 언어(Draft)가 둘 다 있고 다를 때만). 카드는 설정 창 '저장하지 않고 닫을까요?' 카드 껍데기(`SettingPanel/UnsavedCloseAlert` — 같은 창 안 모달: 딤·판·머리·본문·버튼 셋·✕)를 처음 물을 때 복제한 `LanguageRestartAlert`(스펙 §9-2 — 버튼 하나를 숨기고 글자를 바꿔 쓴다): 머리 '언어 바꾸기', 본문 "언어를 바꾸면 앱이 다시 시작돼요. 지금 저장하고 다시 시작할까요?", [취소](카드만 접고 설정 창에 그대로 남는다 — ✕도 같다)·[저장하고 다시 시작](폭 200 — 닫기 확인 카드 버튼 136으로는 그 이름이 모자란다; 저장하고 창을 닫으면 앱이 다시 시작된다), [버리기]는 숨긴다. 닫기 확인 카드의 [저장하고 닫기]도 [확인]과 같은 길(`OnSettingsApply`)이라 같은 질문을 지난다. 카드 껍데기가 없는 씬이면 묻지 않고 저장한다(예전 동작). ② **'바로 저장' 표시**: 자비스 탭 '자비스 모드 켜기' 줄은 [확인] 없이 바로 저장하므로(`SetMaster`) 줄 오른쪽, 스위치 바로 왼쪽에 '바로 저장' 배지를 붙인다(새 `GUI/SettingsUi/SaveInstantlyBadges.AddToRow` — 설정 창의 씬 배지(카드 머리 `ImmediateBadge`)를 복제해 모양을 같게, 글은 지금 언어로 다시 쓰고, 줄 라벨은 배지 자리만큼 오른쪽을 비운다). 그 줄 아래 안내는 C4b의 "켜고 끄면 바로 저장돼요. 트레이·우클릭 메뉴에서도 켜고 끌 수 있어요."에서 앞 문장을 빼 "트레이·우클릭 메뉴에서도 켜고 끌 수 있어요."만 남긴다(배지가 같은 말을 한다 — 두 번 말하지 않는다, 스펙 §3-3의 표 그대로). ③ **풍선 도움말**: 배지 여섯(씬 카드 머리 다섯 — 캐릭터·크기·감정 이미지·잠금·비밀번호 바꾸기 — 과 자비스 줄)에 "누르는 즉시 저장돼요. [취소]로 되돌릴 수 없어요."(`SaveInstantlyBadges.InstallHints` — `GUI/Widgets/HoverHint`, 판은 설정 창; '고급 설정 보기' 스위치 다음에 한 번). 배지가 스크롤 목록 안에 있어 스크롤로 가려진 자리에 커서가 와도 풍선이 뜨던 것을 막으려고 `HoverHint`는 대상이 든 스크롤 목록의 보이는 칸 안에서만 띄운다. ④ 도움말 탭 내장 요약본(Task 1이 고친 저장 방식 글)에 이 Task의 두 화면을 더한다 — '바로 저장' 표시가 자비스 탭 '자비스 모드 켜기' 줄에도 붙는다는 것과, 표시 언어를 바꾸고 [확인]을 누르면 다시 시작할지 먼저 묻는다는 것(C4cd 검토 후속 M2의 나머지).

이 Task는 런타임 배선이라 새 EditMode 테스트가 없다 — 글은 Task 1이 시험했고, 언어 카드와 배지는 Task 6의 실빌드(`-confirmpreview language`·자비스 탭 맨 위 그림)와 Task 7 캡처가 본다. 풍선(마우스를 올려야 뜬다)과 실제 언어 바꾸기는 사용자 실측 점검표로.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveInstantlyBadges.cs` (+ `.meta`)
- Modify: `…/GUI/SettingsUi/SettingsSaveStatusView.cs`, `…/GUI/SettingsUi/SettingController.cs`·`.Close.cs`, `…/GUI/SettingsUi/JarvisTabController.cs`, `…/GUI/Widgets/HoverHint.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs`(주석), `…/GUI/Guide/GuideViewer.Sections.cs`(도움말 요약본), `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구)

- [ ] **Step 1: 언어 바꾸기 카드 — 표시기(카드 만들기·띄우기·접기)와 [확인] 앞 관문**

하단 줄 표시기 — 닫기 확인 카드를 복제한 언어 바꾸기 카드(처음 물을 때 만든다), `HideAlert`는 두 카드를 함께 접는다(무인 미리보기도 쓴다):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs` — «// [버리기]/[계속 편집])를 띄운다.»:

바꾸기 전:
```csharp
// [버리기]/[계속 편집])를 띄운다.
// 씬 요소(BottomBar/SaveStatus, UnsavedCloseAlert)는 Editor/SettingsSaveUiBaker가 굽고, UiRuntimeBootstrap.Windows가 SettingPanel에 붙여 Bind한다.
// EN: Footer + close-confirm presenter for the settings window: re-measures unsaved changes after user input (and every second),
//     highlights OK / shows "unsaved changes" (SettingsFooterModel), hides OK/Cancel on tabs with nothing to save and while an inline
//     confirm card is open, and shows the "close without saving?" card. Scene parts baked by SettingsSaveUiBaker.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI.CharacterUi;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Layout;
```
바꾼 뒤:
```csharp
// [버리기]/[계속 편집])를 띄운다. [확인]이 화면 언어를 바꾸면 그 카드 껍데기를 복제한 '언어 바꾸기' 카드([취소]/[저장하고 다시 시작] — [버리기]는 숨김,
// 글은 Settings/ConfirmText)로 먼저 묻는다(§9-2 — 처음 물을 때 만든다).
// 씬 요소(BottomBar/SaveStatus, UnsavedCloseAlert)는 Editor/SettingsSaveUiBaker가 굽고, UiRuntimeBootstrap.Windows가 SettingPanel에 붙여 Bind한다.
// EN: Footer + close-confirm presenter for the settings window: re-measures unsaved changes after user input (and every second),
//     highlights OK / shows "unsaved changes" (SettingsFooterModel), hides OK/Cancel on tabs with nothing to save and while an inline
//     confirm card is open, shows the "close without saving?" card, and asks before an OK that changes the UI language restarts the app.
//     Scene parts baked by SettingsSaveUiBaker.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI.CharacterUi;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Layout;
using OpenMascotAI.Settings;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs` — `KeepName` 근처:

바꾸기 전:
```csharp
        /// <summary>카드 버튼 이름(Alert/Bottom 아래) — 계속 편집·버리기·저장하고 닫기.</summary>
        public const string KeepName = "KeepEditing", DiscardName = "Discard", SaveName = "SaveAndClose";

        /// <summary>미저장 변경을 다시 재는 최소 주기(초) — 사용자 조작이 없을 때의 백업(설정창 밖 기록·드래그 중 값 변화).</summary>
```
바꾼 뒤:
```csharp
        /// <summary>카드 버튼 이름(Alert/Bottom 아래) — 계속 편집·버리기·저장하고 닫기.</summary>
        public const string KeepName = "KeepEditing", DiscardName = "Discard", SaveName = "SaveAndClose";
        /// <summary>언어 바꾸기 확인 카드 — 닫기 확인 카드를 런타임에 복제한 것(SettingPanel 직계, 닫기 확인 카드 바로 뒤 — 둘 다 제목줄 앞).</summary>
        public const string LanguageAlertName = "LanguageRestartAlert";
        /// <summary>언어 바꾸기 카드의 [저장하고 다시 시작] 폭(px) — 닫기 확인 카드 버튼(136)으로는 그 이름이 모자란다. [버리기]를 숨겨 가운데가 빈다.</summary>
        const float LanguageOkWidth = 200f;

        /// <summary>미저장 변경을 다시 재는 최소 주기(초) — 사용자 조작이 없을 때의 백업(설정창 밖 기록·드래그 중 값 변화).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs` — «GameObject _alert;»:

바꾸기 전:
```csharp
        GameObject _alert;
        bool _dirty;
```
바꾼 뒤:
```csharp
        GameObject _alert;
        GameObject _languageAlert;   // 언어 바꾸기 확인 카드(처음 물을 때 _alert를 복제해 만든다)
        bool _dirty;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs` — `AlertVisible` 근처:

바꾸기 전:
```csharp
        /// <summary>닫기 확인 카드가 떠 있는가.</summary>
        public bool AlertVisible => _alert != null && _alert.activeSelf;
```
바꾼 뒤:
```csharp
        /// <summary>닫기 확인 카드나 언어 바꾸기 확인 카드가 떠 있는가.</summary>
        public bool AlertVisible => (_alert != null && _alert.activeSelf) || (_languageAlert != null && _languageAlert.activeSelf);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs` — `HideAlert` 근처:

바꾸기 전:
```csharp
        /// <summary>카드를 접는다(계속 편집).</summary>
        void HideAlert()
        {
            if (_alert != null && _alert.activeSelf) _alert.SetActive(false);
```
바꾼 뒤:
```csharp
        /// <summary>떠 있는 카드(닫기 확인·언어 바꾸기 확인)를 접는다 — 계속 편집. 무인 미리보기(-confirmpreview language)도 이것으로 접는다.</summary>
        public void HideAlert()
        {
            if (_alert != null && _alert.activeSelf) _alert.SetActive(false);
            if (_languageAlert != null && _languageAlert.activeSelf) _languageAlert.SetActive(false);
        }

        /// <summary>
        /// [확인]이 화면 언어를 바꿔 앱이 다시 시작되기 전에 묻는 카드를 띄운다(스펙 §9-2 — SettingController.OnSettingsApply가 부른다). [취소]는 카드만 접고
        /// 설정 창에 그대로 남는다, [저장하고 다시 시작]은 SettingController.ConfirmLanguageRestart로 저장한다. 껍데기(닫기 확인 카드)가 없는 씬이면 false —
        /// 부르는 쪽이 묻지 않고 저장한다(예전 동작). 닫기 확인 카드가 떠 있었으면 접는다([저장하고 닫기]에서 이어 온 경우).
        /// </summary>
        public bool ShowLanguageRestart()
        {
            var card = EnsureLanguageAlert();
            if (card == null) return false;
            if (_alert != null && _alert.activeSelf) _alert.SetActive(false);
            card.SetActive(true);
            return true;
        }

        /// <summary>
        /// 언어 바꾸기 카드를 처음 쓸 때 만든다 — 닫기 확인 카드(같은 창 안 모달 — 딤·판·머리·본문·버튼 셋·✕)를 복제해 머리·본문·버튼 글을 Settings/ConfirmText로 바꾸고,
        /// [버리기]는 숨기며, [저장하고 다시 시작]은 이름이 들어가게 넓힌다. 복제본은 닫기 확인 카드 바로 뒤(둘 다 제목줄 앞 — 제목줄은 딤 위에 남는다).
        /// 원본의 영속 onClick은 이벤트 인스턴스째 바꿔 딸려 오지 않게 한다. 껍데기가 없거나 구조가 다르면 null.
        /// </summary>
        GameObject EnsureLanguageAlert()
        {
            if (_languageAlert != null) return _languageAlert;
            if (_alert == null) return null;
            var go = Instantiate(_alert, _alert.transform.parent, false);
            go.name = LanguageAlertName;
            go.SetActive(false);
            go.transform.SetSiblingIndex(_alert.transform.GetSiblingIndex() + 1);
            var head = go.transform.Find("Alert/Head/Text (TMP)")?.GetComponent<TMP_Text>();
            var main = go.transform.Find("Alert/Main/Text (TMP)")?.GetComponent<TMP_Text>();
            var keep = go.transform.Find("Alert/Bottom/" + KeepName)?.GetComponent<Button>();
            var discard = go.transform.Find("Alert/Bottom/" + DiscardName);
            var save = go.transform.Find("Alert/Bottom/" + SaveName)?.GetComponent<Button>();
            if (head == null || main == null || keep == null || save == null)
            {
                Debug.LogWarning("[SettingsSaveStatus] 언어 바꾸기 카드 — 닫기 확인 카드 구조가 다름(머리·본문·[계속 편집]·[저장하고 닫기]) — 묻지 않고 저장한다");
                Destroy(go);
                return null;
            }
            head.text = ConfirmText.LanguageTitle;
            main.text = ConfirmText.Language;
            SetButtonLabel(keep, ConfirmText.Cancel);
            SetButtonLabel(save, ConfirmText.LanguageOk);
            var saveRt = (RectTransform)save.transform;
            saveRt.sizeDelta = new Vector2(LanguageOkWidth, saveRt.sizeDelta.y);
            if (discard != null) discard.gameObject.SetActive(false);
            keep.onClick = new Button.ButtonClickedEvent();
            keep.onClick.AddListener(HideAlert);
            save.onClick = new Button.ButtonClickedEvent();
            save.onClick.AddListener(() => { HideAlert(); _ctrl?.ConfirmLanguageRestart(); });
            var close = go.transform.Find("Alert/DialogClose")?.GetComponent<Button>();
            if (close != null) { close.onClick = new Button.ButtonClickedEvent(); close.onClick.AddListener(HideAlert); }
            _languageAlert = go;
            return go;
        }

        /// <summary>버튼 안 TMP 라벨 글 바꾸기(결손 허용).</summary>
        static void SetButtonLabel(Button button, string text)
        {
            var label = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
            if (label != null) label.text = text;
```

[확인] — 언어가 바뀌면 먼저 묻고, 저장·닫기는 `CommitAndClose` 하나로:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.cs` — `OnSettingsApply` 근처:

바꾸기 전:
```csharp
        /// 설정을 적용하고 창을 닫습니다.
        /// </summary>
        public void OnSettingsApply()
```
바꾼 뒤:
```csharp
        /// [확인] — 설정을 저장하고 창을 닫는다. 고친 화면 언어가 지금과 다르면 저장 뒤 앱이 다시 시작되므로 먼저 묻는다(언어 바꾸기 카드 — [저장하고 다시 시작]이
        /// ConfirmLanguageRestart로 이어 저장하고, [취소]는 창에 그대로 남는다 — 스펙 2026-10-16 character-app-ui §9-2, 캐릭터 앱 C5). 닫기 확인 카드의
        /// [저장하고 닫기](SaveAndClose)도 이 길이라 같은 질문을 지난다. 카드 껍데기가 없는 씬이면 묻지 않고 저장한다(예전 동작).
        /// </summary>
        public void OnSettingsApply()
        {
            if (settingsOpen && _saveStatus != null
                && OpenMascotAI.Layout.SettingsFooterModel.NeedsLanguageRestartConfirm(
                    OpenMascotAI.Settings.SettingsService.Current?.misc.uiLanguage, OpenMascotAI.Settings.SettingsService.Draft?.misc.uiLanguage)
                && _saveStatus.ShowLanguageRestart())
                return;
            CommitAndClose();
        }

        /// <summary>
        /// 설정을 저장하고 창을 닫는다([확인]·언어 바꾸기 카드의 [저장하고 다시 시작]) — Draft를 Current로 올려 저장하고 부수효과(서버 칸이 바뀌었으면 다시 연결,
        /// 언어가 바뀌었으면 다시 시작 등)를 돈다.
        /// </summary>
        void CommitAndClose()
```

카드의 [저장하고 다시 시작] — 묻지 않고 저장:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Close.cs` — «// 하단 줄(SettingsSaveStatusView — 확인 강조·"»:

바꾸기 전:
```csharp
// 하단 줄(SettingsSaveStatusView — 확인 강조·"저장하지 않은 변경이 있어요"·확인 카드가 펼쳐진 동안 숨김)에 알린다(캐릭터 앱 C5).
// EN: SettingController partial for close confirmation and the footer: close requests (✕, Esc, editor F9) with unsaved changes
//     show a confirm card wired to the existing apply/cancel paths; defines the tabs with nothing to save and forwards tab and
//     open/close events to SettingsSaveStatusView.
```
바꾼 뒤:
```csharp
// 하단 줄(SettingsSaveStatusView — 확인 강조·"저장하지 않은 변경이 있어요"·확인 카드가 펼쳐진 동안 숨김)에 알린다. 언어 바꾸기 확인 카드의
// [저장하고 다시 시작]은 ConfirmLanguageRestart로 저장한다(캐릭터 앱 C5).
// EN: SettingController partial for close confirmation and the footer: close requests (✕, Esc, editor F9) with unsaved changes
//     show a confirm card wired to the existing apply/cancel paths; defines the tabs with nothing to save, forwards tab and
//     open/close events to SettingsSaveStatusView and saves after the change-language confirmation.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Close.cs` — `SaveAndClose` 근처:

바꾸기 전:
```csharp
        /// <summary>확인 카드 [저장하고 닫기] — 확인 버튼과 같은 경로(서버 주소 변경은 커밋 부수효과가 다시 연결한다).</summary>
        public void SaveAndClose()
        {
            if (settingsOpen) OnSettingsApply();
```
바꾼 뒤:
```csharp
        /// <summary>확인 카드 [저장하고 닫기] — 확인 버튼과 같은 경로(서버 주소 변경은 커밋 부수효과가 다시 연결한다, 언어를 바꿨으면 먼저 묻는다).</summary>
        public void SaveAndClose()
        {
            if (settingsOpen) OnSettingsApply();
        }

        /// <summary>
        /// 언어 바꾸기 확인 카드 [저장하고 다시 시작] — 묻지 않고 저장해 창을 닫는다(언어가 바뀌었으니 커밋 뒤 앱이 다시 시작한다, 스펙 §9-2·캐릭터 앱 C5).
        /// 창이 이미 닫혔으면 아무것도 하지 않는다.
        /// </summary>
        public void ConfirmLanguageRestart()
        {
            if (settingsOpen) CommitAndClose();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs` — «/// (확인 강조·"저장하지 않은 변경이 있어요"·저장할 것 없는 탭과»:

바꾸기 전:
```csharp
        /// (확인 강조·"저장하지 않은 변경이 있어요"·저장할 것 없는 탭과 인라인 확인 카드가 펼쳐진 동안의 버튼 숨김 — 캐릭터 앱 C5)를 SettingPanel에 붙인다.
```
바꾼 뒤:
```csharp
        /// (확인 강조·"저장하지 않은 변경이 있어요"·저장할 것 없는 탭과 인라인 확인 카드가 펼쳐진 동안의 버튼 숨김·언어 바꾸기 확인 — 캐릭터 앱 C5)를 SettingPanel에 붙인다.
```

- [ ] **Step 2: '바로 저장' 표시 — 배지 풍선·자비스 켜기 줄 배지, 풍선의 스크롤 목록 가림**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveInstantlyBadges.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/SaveInstantlyBadges.cs
// '바로 저장' 표시(스펙 2026-10-16 character-app-ui §9-1·§5-1, 공통 설계 §6-1, 캐릭터 앱 C5) — [확인] 없이 그 자리에서 저장되는 예외에 붙는 표시. 씬에 구운 배지
// (카드 머리 오른쪽 끝 ImmediateBadge — 캐릭터·크기·감정 이미지·잠금·비밀번호 바꾸기, 옛 SettingsSaveUiBaker가 굽고 C2가 글자를 '바로 저장'으로)마다 풍선 도움말
// ("누르는 즉시 저장돼요. [취소]로 되돌릴 수 없어요." — GUI/Widgets/HoverHint)을 달고(InstallHints), 자비스 탭 '자비스 모드 켜기' 줄 옆에 같은 배지를 붙인다
// (AddToRow — 씬 배지를 복제해 스위치 바로 왼쪽에; 그 줄은 [확인] 없이 바로 저장한다). 씬은 고치지 않는다. 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// 부르는 곳: JarvisTabController(Bind 때 AddToRow)·UiRuntimeBootstrap.Install('고급 설정 보기' 스위치 다음 — InstallHints, 자비스 줄 배지까지 한 번에).
// EN: The "Saves instantly" marker — hover hints on the baked card-header badges ("[Cancel] can't undo it") and the same badge cloned
//     next to the Jarvis mode switch. Runtime only, scene untouched.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>'바로 저장' 표시 — 풍선 도움말 달기와 줄 옆 배지 붙이기(런타임, 씬 무변경).</summary>
    public static class SaveInstantlyBadges
    {
        /// <summary>배지 오브젝트 이름 — Editor/SettingsSaveUiBaker.BadgeName과 같다(씬 계약 — 카드 머리 CardHeader의 자식).</summary>
        public const string BadgeName = "ImmediateBadge";
        /// <summary>풍선 도움말 — 그 자리에서 저장되고 [취소]로 되돌릴 수 없다(관리 패널 '바로 저장' 표시의 풍선과 같은 몫).</summary>
        public const string Tip = "누르는 즉시 저장돼요. [취소]로 되돌릴 수 없어요.";   // loc-key

        // 스위치 줄(자비스 ToggleTemplate — 라벨 + 오른쪽 끝 스위치 56px, 오른쪽 여백 16px) 안 배지 자리 — 스위치 바로 왼쪽 8px
        const float SwitchRight = 16f, SwitchWidth = 56f, Gap = 8f;
        /// <summary>줄 라벨이 배지와 겹치지 않게 오른쪽에 비워 둘 폭(px) — 배지(글 + 좌우 여백 8)가 영어 'Saves instantly'까지 들어가는 폭.</summary>
        const float BadgeReserve = 140f;

        /// <summary>
        /// 설정 창 ContentArea 아래 모든 배지(비활성 페이지 포함 — 씬 배지 다섯과 AddToRow가 붙인 줄 배지)에 풍선 도움말을 단다. 판(layer)은 설정 창
        /// (창 위에 그리고 창을 벗어나지 않는다). 단 수를 돌려주고 로그 한 줄을 남긴다.
        /// </summary>
        public static int InstallHints(RectTransform settingRt)
        {
            var area = settingRt != null ? settingRt.Find("ContentArea") : null;
            if (area == null) { Debug.LogWarning("[SettingsView] '바로 저장' 표시 — ContentArea 없음, 풍선 생략"); return 0; }
            int n = 0;
            foreach (var t in area.GetComponentsInChildren<RectTransform>(true))
            {
                if (t.name != BadgeName) continue;
                if (HoverHint.Attach(t, settingRt, Loc.T(Tip)) != null) n++;
            }
            Debug.Log("[SettingsView] '바로 저장' 표시 풍선 " + n + "곳");
            return n;
        }

        /// <summary>
        /// 스위치 줄(row — 자비스 ToggleTemplate 복제) 오른쪽, 스위치 바로 왼쪽에 '바로 저장' 배지를 붙인다(멱등 — 이미 있으면 그것). 모양은 설정 창의 씬 배지를 복제해
        /// 같게 하고(둥근 강조색 알약 — 가로 묶음·크기 맞춤으로 글 길이를 따른다), 글은 지금 언어로 다시 쓴다(SettingsLayoutSpec.SaveInstantlyBadge). 줄 라벨은 배지
        /// 자리만큼 오른쪽을 비운다. 씬 배지를 찾지 못하면 경고 한 줄과 null(줄은 그대로).
        /// </summary>
        public static RectTransform AddToRow(RectTransform row)
        {
            if (row == null) return null;
            var existing = row.Find(BadgeName) as RectTransform;
            if (existing != null) return existing;
            var source = FindSceneBadge(row);
            if (source == null)
            {
                Debug.LogWarning("[SettingsView] '바로 저장' 배지 원본(카드 머리 " + BadgeName + ") 없음 — " + row.name + " 줄 배지 생략");
                return null;
            }
            var badge = (RectTransform)Object.Instantiate(source.gameObject, row, false).transform;
            badge.name = BadgeName;
            badge.anchorMin = new Vector2(1f, 0.5f);
            badge.anchorMax = new Vector2(1f, 0.5f);
            badge.pivot = new Vector2(1f, 0.5f);
            badge.anchoredPosition = new Vector2(-(SwitchRight + SwitchWidth + Gap), 0f);
            var label = badge.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = Loc.T(SettingsLayoutSpec.SaveInstantlyBadge);
            var rowLabel = row.Find(RowTemplateSource.Label) as RectTransform;
            if (rowLabel != null) rowLabel.sizeDelta = new Vector2(rowLabel.sizeDelta.x - BadgeReserve - Gap, rowLabel.sizeDelta.y);
            badge.gameObject.SetActive(true);
            return badge;
        }

        /// <summary>row가 든 설정 창의 ContentArea에서 첫 씬 배지(비활성 페이지 포함 — 카드 머리 CardHeader의 자식)를 찾는다. 없으면 null.</summary>
        static RectTransform FindSceneBadge(Transform row)
        {
            for (var t = row; t != null; t = t.parent)
            {
                var area = t.Find("ContentArea");
                if (area == null) continue;
                foreach (var r in area.GetComponentsInChildren<RectTransform>(true))
                    if (r.name == BadgeName && r.parent != null && r.parent.name == "CardHeader") return r;
                return null;
            }
            return null;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveInstantlyBadges.cs.meta`

```text
fileFormatVersion: 2
guid: 549c7e2289c044ca8dfb5a513bee787f
```

자비스 탭 켜기 줄 — 배지를 붙이고 안내 줄은 다른 길만:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «// (ChildGroup)가 마스터가 꺼지면 잠그고 흐리게 한다(C4b»:

바꾸기 전:
```csharp
// (ChildGroup)가 마스터가 꺼지면 잠그고 흐리게 한다(C4b 검토 후속, 캐릭터 앱 C4cd Task 0).
```
바꾼 뒤:
```csharp
// (ChildGroup)가 마스터가 꺼지면 잠그고 흐리게 한다(C4b 검토 후속, 캐릭터 앱 C4cd Task 0). '자비스 모드 켜기' 줄은 [확인] 없이 바로 저장해 줄 옆에 '바로 저장'
// 표시를 단다(SaveInstantlyBadges — 캐릭터 앱 C5).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «// 이 줄은 [확인] 없이 바로 저장한다(SetMaster) — 줄 옆»:

바꾸기 전:
```csharp
            // 이 줄은 [확인] 없이 바로 저장한다(SetMaster) — 줄 옆 '바로 저장' 표시는 저장 방식 단계(C5)가 단다. 서버 대화 길이 안내는 고급 '한도' 구역으로 옮겼다.
            NoteText(Loc.T("켜고 끄면 바로 저장돼요. 트레이·우클릭 메뉴에서도 켜고 끌 수 있어요."));
```
바꾼 뒤:
```csharp
            // 이 줄은 [확인] 없이 바로 저장한다(SetMaster) — 줄 옆(스위치 바로 왼쪽)에 '바로 저장' 표시를 단다(캐릭터 앱 C5, 스펙 §3-3·§9-1 ⑦ — 풍선 도움말은
            // UiRuntimeBootstrap이 다른 배지와 함께 SaveInstantlyBadges.InstallHints로). 그래서 아래 안내 줄은 "바로 저장돼요"를 되풀이하지 않고 다른 길만 알린다.
            // 서버 대화 길이 안내는 고급 '한도' 구역으로 옮겼다.
            SaveInstantlyBadges.AddToRow(_masterToggle != null ? (RectTransform)_masterToggle.transform : null);
            NoteText(Loc.T("트레이·우클릭 메뉴에서도 켜고 끌 수 있어요."));
```

풍선 설치(자비스 탭 조립 — `InstallSettingsBindings` — 뒤라 자비스 줄 배지까지 한 번에):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — «SettingsUi.AdvancedViewSwitch.Install(ct»:

바꾸기 전:
```csharp
            SettingsUi.AdvancedViewSwitch.Install(ctx.SettingRt);
            // 숨긴 값 알림(스펙 §4-6) — 고급이 꺼져 있을 때 고급 칸 값이 기본값과 다르면 그 페이지 맨 아래에 한 줄 + [보기]
```
바꾼 뒤:
```csharp
            SettingsUi.AdvancedViewSwitch.Install(ctx.SettingRt);
            // '바로 저장' 표시의 풍선 도움말(스펙 §9-1·§5-1, 캐릭터 앱 C5) — 씬 배지 다섯과 자비스 켜기 줄 배지(JarvisTabController가 Bind 때 붙인다)에 "[취소]로 되돌릴 수 없어요"
            SettingsUi.SaveInstantlyBadges.InstallHints(ctx.SettingRt);
            // 숨긴 값 알림(스펙 §4-6) — 고급이 꺼져 있을 때 고급 칸 값이 기본값과 다르면 그 페이지 맨 아래에 한 줄 + [보기]
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/HoverHint.cs` — «// 쓰는 곳(다음 단계 — 이 단계에서는 부르는 곳이 없다): '바로 »:

바꾸기 전:
```csharp
// 쓰는 곳(다음 단계 — 이 단계에서는 부르는 곳이 없다): '바로 저장' 표시·'고급 설정 보기' 스위치(C2)·표정·모션 창의 원래 파일 경로(C8).
// EN: Hover hint — after the usual hover delay, shows a small text card below (or above) the target inside a layer; SetActive only,
//     no raycast targets; skipped by the simple-view text check. No callers in this phase yet.
```
바꾼 뒤:
```csharp
// 대상이 스크롤 목록 안이면(설정 창 카드 머리의 '바로 저장' 배지 등) 커서가 그 목록의 보이는 칸(viewport) 안에 있을 때만 띄운다 — 스크롤로 가려진 대상의 자리에
// 커서가 와도(아래 줄·제목줄 위) 풍선이 뜨지 않게(캐릭터 앱 C5).
// 쓰는 곳: '고급 설정 보기' 스위치(C2)·숨긴 값 알림 [보기](C2)·'바로 저장' 표시(C5 — SaveInstantlyBadges)·표정·모션 창의 원래 파일 경로(C8).
// EN: Hover hint — after the usual hover delay, shows a small text card below (or above) the target inside a layer; SetActive only,
//     no raycast targets; skipped by the simple-view text check. Inside a scroll list it only shows while the cursor is in the visible viewport.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/HoverHint.cs` — «RectTransform _target, _layer, _tipRt;»:

바꾸기 전:
```csharp
        RectTransform _target, _layer, _tipRt;
        TMP_Text _tipText;
```
바꾼 뒤:
```csharp
        RectTransform _target, _layer, _tipRt;
        RectTransform _clip;   // 대상이 든 스크롤 목록의 보이는 칸(없으면 null) — Attach가 정한다
        TMP_Text _tipText;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/HoverHint.cs` — «hint._layer = layer;»:

바꾸기 전:
```csharp
            hint._layer = layer;
            hint.SetText(text);
```
바꾼 뒤:
```csharp
            hint._layer = layer;
            var scroll = target.GetComponentInParent<ScrollRect>(true);
            hint._clip = scroll != null ? (scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform) : null;
            hint.SetText(text);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/HoverHint.cs` — «if (RectTransformUtility.RectangleContai»:

바꾸기 전:
```csharp
                if (RectTransformUtility.RectangleContainsScreenPoint(_target, Input.mousePosition, cam)) hovered = 0;
```
바꾼 뒤:
```csharp
                if (RectTransformUtility.RectangleContainsScreenPoint(_target, Input.mousePosition, cam)
                    && (_clip == null || RectTransformUtility.RectangleContainsScreenPoint(_clip, Input.mousePosition, cam))) hovered = 0;
```

도움말 탭 내장 요약본 — 자비스 켜기 줄의 '바로 저장'과 언어 바꾸기 확인:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Guide/GuideViewer.Sections.cs` — «// [취소]로 되돌릴 수 없다. 화면 버튼만 대괄호([확인]·[취소]·»:

바꾸기 전:
```csharp
        // [취소]로 되돌릴 수 없다. 화면 버튼만 대괄호([확인]·[취소]·[표정·모션 설정]·[소리 테스트]·[비밀번호를 잊었나요?]) — 탭·칸·카드·표시 이름은 작은따옴표.
```
바꾼 뒤:
```csharp
        // [취소]로 되돌릴 수 없다(자비스 탭 '자비스 모드 켜기' 줄에도 붙는다), 언어를 바꾸는 [확인]은 다시 시작할지 먼저 묻는다(§9-2). 화면 버튼만 대괄호([확인]·[취소]·
        // [표정·모션 설정]·[소리 테스트]·[비밀번호를 잊었나요?]) — 탭·칸·카드·표시 이름은 작은따옴표.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Guide/GuideViewer.Sections.cs` — «"'바로 저장' 표시가 있는 카드는 바꾸는 즉시 저장되고, [취소]로 되»:

바꾸기 전:
```csharp
             "'바로 저장' 표시가 있는 카드는 바꾸는 즉시 저장되고, [취소]로 되돌릴 수 없습니다.\n" +
             "· 캐릭터 — 캐릭터 가져오기·교체, 크기와 움직임, 감정 이미지(고급). [표정·모션 설정]에서 " +
             "표정·모션을 조정합니다.\n" +
             "· 서버 연결 — 서버 주소·접속 코드(다른 컴퓨터의 서버가 코드를 켰을 때만)와 연결 상태. 포트 번호는 고급입니다.\n" +
             "· 소리·마이크 — 목소리가 나올 장치와 볼륨, 마이크, 내 목소리만 듣기. 소리 나올 장치는 고르는 즉시 바뀌니 " +
             "[소리 테스트]로 확인하세요.\n" +
             "· 일반 — 표시 언어, 시작할 때, 리얼톡(말 거는 정도 — 화면 읽는 해상도는 '높음' 이상 권장), 알림, " +
```
바꾼 뒤:
```csharp
             "'바로 저장' 표시가 있는 카드와 줄(자비스 탭 '자비스 모드 켜기')은 바꾸는 즉시 저장되고, [취소]로 되돌릴 수 없습니다.\n" +
             "· 캐릭터 — 캐릭터 가져오기·교체, 크기와 움직임, 감정 이미지(고급). [표정·모션 설정]에서 " +
             "표정·모션을 조정합니다.\n" +
             "· 서버 연결 — 서버 주소·접속 코드(다른 컴퓨터의 서버가 코드를 켰을 때만)와 연결 상태. 포트 번호는 고급입니다.\n" +
             "· 소리·마이크 — 목소리가 나올 장치와 볼륨, 마이크, 내 목소리만 듣기. 소리 나올 장치는 고르는 즉시 바뀌니 " +
             "[소리 테스트]로 확인하세요.\n" +
             "· 일반 — 표시 언어(바꾸고 [확인]을 누르면 앱을 다시 시작할지 먼저 묻습니다), 시작할 때, " +
             "리얼톡(말 거는 정도 — 화면 읽는 해상도는 '높음' 이상 권장), 알림, " +
```

- [ ] **Step 3: 컴파일 확인, 남은 옛 글 찾기**

```powershell
. "<스크래치>\c5c6unity\c5c6unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.SettingsFooterModelTests|OpenMascotAI.Settings.Tests.ConfirmTextTests|OpenMascotAI.Settings.Tests.RowTemplateSceneTests", "-testResults", "$Proj\Logs\c5c6_t2.xml", "-logFile", "$Proj\Logs\c5c6_t2.log")
Read-TestRun "$Proj\Logs\c5c6_t2.xml"
Show-CompileErrors "$Proj\Logs\c5c6_t2.log"
$T2 = @("GUI/SettingsUi/SettingsSaveStatusView.cs", "GUI/SettingsUi/SettingController.cs", "GUI/SettingsUi/SettingController.Close.cs", "GUI/SettingsUi/SaveInstantlyBadges.cs", "GUI/SettingsUi/JarvisTabController.cs", "GUI/Widgets/HoverHint.cs", "GUI/Bootstrap/UiRuntimeBootstrap.cs") | ForEach-Object { "OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/$_" }
Select-String -Path $T2 -Pattern 'Loc\.[TF]\("[^"]*(니다|니까|켜고 끄면 바로 저장돼요)|GetComponent<\w+>\(\) \?\? [\w.]*AddComponent' | ForEach-Object { "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
```

Expected: `total=12 passed=12 failed=0`(SettingsFooterModel 8 + ConfirmText 2 + RowTemplateScene 2 — 언어 판정·카드 글과 자비스 탭 견본 줄 이름; 언어 카드·배지를 부르는 테스트는 없다 — 컴파일 확인이 목적), `error CS` 없음, 찾기는 아무 줄도 없다(합니다체·옛 안내 앞 문장이 든 `Loc` 글과 `GetComponent<…>() ?? AddComponent` 꼴이 남지 않았다).

- [ ] **Step 4: 번역 표 — `sync` 한 번, 채움 하나, 게이트**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +2 −1 → 1021개`, `web: +0 −0 → 1702개`. 지운 것은 옛 자비스 켜기 안내 하나("켜고 끄면 바로 저장돼요. 트레이·우클릭 메뉴에서도 켜고 끌 수 있어요."), 더한 것은 아래 채움의 둘(풍선 도움말·새 안내). '바로 저장'(배지 글)·'언어 바꾸기' 카드 글은 이미 있는 키다. 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c5c6_t2_client.json`

```json
{
 "누르는 즉시 저장돼요. [취소]로 되돌릴 수 없어요.": "Saved as soon as you change it. [Cancel] can't undo it.",
 "트레이·우클릭 메뉴에서도 켜고 끌 수 있어요.": "You can also turn it on or off from the tray or right-click menu."
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c5c6_t2_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 2개 채움`, `[]`, `OK`, `위반 58건 · 기준치 51건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`(그대로).

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveInstantlyBadges.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveInstantlyBadges.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Close.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/HoverHint.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Guide/GuideViewer.Sections.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json
git status --short
git commit -m "feat(client): 언어를 바꾸는 [확인]은 먼저 묻기 — '언어 바꾸기' 카드('저장하지 않고 닫을까요?' 카드 껍데기 복제, [취소]는 설정 창에 남고 [저장하고 다시 시작]은 저장 뒤 앱 다시 시작, [버리기] 숨김 — 닫기 확인 카드의 [저장하고 닫기]도 같은 질문), 자비스 '자비스 모드 켜기' 줄 옆 '바로 저장' 배지(SaveInstantlyBadges — 씬 배지 복제)와 안내 줄은 '트레이·우클릭 메뉴에서도 켜고 끌 수 있어요.'만, 배지 여섯에 풍선 '누르는 즉시 저장돼요. [취소]로 되돌릴 수 없어요.'(HoverHint — 스크롤 목록의 보이는 칸 밖이면 띄우지 않음), 도움말 내장 요약본에 자비스 줄 '바로 저장'·언어 확인(C4cd 검토 후속 M2), 번역 표 sync — 스펙 2026-10-16 character-app-ui §9-1·§9-2·§3-3, 캐릭터 앱 C5

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---

### Task 3: C6 순수 쪽 — 확인 창 글 넷(`ConfirmText`), 위험한 동작 버튼 글자 색, 대화 기록 창 전체 삭제 실패 줄, 새 대화 안내

화면에 붙이기 전에 엔진 없이 시험할 수 있는 것을 먼저 만든다(스펙 §10-4). ① `Settings/ConfirmText`에 확인 없이 지워지던 넷의 글(스펙 §9-2 표 그대로 — 공통 §5-4: 본문은 지워지는 것과 되돌릴 수 있는지, 버튼은 동사): 내 목소리 등록 지우기("내 목소리 등록을 지울까요? 지우면 다시 모든 목소리에 반응해요. 다시 쓰려면 문장 5개를 다시 읽어야 해요." · [등록 지우기]), 자비스 허용 모두 지우기("기억해 둔 허용 {N}개를 지울까요? 다음부터 그 일들도 한 번 더 물어봐요." · [모두 지우기] — 행 버튼과 같은 이름), 만든 표정·모션 지우기("자동으로 만든 표정·모션 파일 {N}개를 지울까요? 연결도 풀려요. 캐릭터 원래 파일은 그대로고, [표정·모션 만들기]로 다시 만들 수 있어요(직접 고른 켜고 끄기는 처음으로 돌아가요)." · [지우기] — 번역 문맥 '만든 표정·모션'(영어 "Delete"; 자비스 기록의 [지우기] "Clear"와 다르다)), 부위 삭제("'{부위}' 부위를 지울까요? 이 부위에 연결한 터치 반응도 함께 사라져요." · [삭제] — 행 버튼과 같은 이름). 빨강은 부르는 쪽이 칠한다(자비스 허용 지우기는 다시 물어볼 뿐이라 빨강이 아니다 — 스펙 표). ② `Layout/UiTheme.DangerLabel(interactable)` — 위험한 동작 버튼 글자는 누를 수 있을 때만 위험색, 꺼졌으면 흐린 색(C4b 검토 M5 — 꺼진 빨간 [지우기]가 눌릴 것처럼 보였다). ③ `Layout/LogDeletePrompt.AllFailedLine(dataTab)` — 대화 기록 창 [전체 삭제] 실패 줄(스펙 §5-2·§9-4: "대화 기록을 지우지 못했어요. 연결이 끊겼거나, 자동 백업이 켜져 있는데 지우기 전 백업을 만들지 못했을 수 있어요(그때는 지우지 않아요). 관리 패널 '데이터' 탭에서 확인해 주세요." — 서버 응답에는 ok만 있어 이유를 모른다; 관리 패널 탭 이름은 부르는 쪽이 `PanelScreens.Data`로 넘긴다). ④ `Server/Protocol/NewConversationRequest.Notice(Started)` — "새 대화를 시작했어요. 이전 대화는 대화 기록 창 왼쪽 목록에 있어요."(트레이 '새 대화 시작'이 확인 없이 바로 시작하므로 이전 대화가 어디 있는지 말한다 — 대화 기록 창 "+ 새 대화"와 같은 문장, 스펙 §5-2·§14-22). 확인 카드 상수 넷은 쓰지 않게 되지만 옛 베이커(재실행 금지)의 대조 원본이라 남기고 주석만 단다. 순수 모델 글 내보내기에 C6 글을 더한다.

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/ConfirmText.cs`, `…/Layout/UiTheme.cs`, `…/Layout/LogDeletePrompt.cs`, `…/Server/Protocol/NewConversationRequest.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/ConfirmTextTests.cs`, `…/Layout/UiThemeTests.cs`, `…/Layout/LogDeletePromptTests.cs`, `…/Server/NewConversationRequestTests.cs`, `…/UiText/PureUiTextDumpTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

확인 창 글 넷(한국어 — 스펙 표 그대로, 영어 — 테스트 안의 작은 번역 표, 옛 이름·기술 낱말·합니다체 없음):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/ConfirmTextTests.cs` — `DeleteConfirmations_FollowTheSpecTable` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        [Test]
        public void DeleteConfirmations_FollowTheSpecTable()
        {
            // 확인 없이 지워지던 넷(스펙 §9-2, 캐릭터 앱 C6) — 본문은 지워지는 것과 되돌릴 수 있는지, 버튼은 동사
            Assert.That(ConfirmText.SpeakerDelete, Is.EqualTo("내 목소리 등록을 지울까요? 지우면 다시 모든 목소리에 반응해요. 다시 쓰려면 문장 5개를 다시 읽어야 해요."));
            Assert.That(ConfirmText.SpeakerDeleteOk, Is.EqualTo("등록 지우기"));
            Assert.That(ConfirmText.AllowClear(3), Is.EqualTo("기억해 둔 허용 3개를 지울까요? 다음부터 그 일들도 한 번 더 물어봐요."));
            Assert.That(ConfirmText.AllowClearOk, Is.EqualTo("모두 지우기"));
            Assert.That(ConfirmText.GeneratedDelete(33), Is.EqualTo(
                "자동으로 만든 표정·모션 파일 33개를 지울까요? 연결도 풀려요. 캐릭터 원래 파일은 그대로고, [표정·모션 만들기]로 다시 만들 수 있어요(직접 고른 켜고 끄기는 처음으로 돌아가요)."));
            Assert.That(ConfirmText.GeneratedDeleteOk, Is.EqualTo("지우기"));
            Assert.That(ConfirmText.GroupDelete("가슴"), Is.EqualTo("'가슴' 부위를 지울까요? 이 부위에 연결한 터치 반응도 함께 사라져요."));
            Assert.That(ConfirmText.GroupDeleteOk, Is.EqualTo("삭제"));
        }

        [Test]
        public void DeleteConfirmations_English()
        {
            // 영어 화면에서도 같은 자리에 같은 뜻 — 번역 표 채움과 같은 글(자리표시자 {0}은 그대로 채운다, 문맥 키 '지우기|만든 표정·모션'은 "Delete")
            const string table = "{\"entries\":["
                + "{\"ko\":\"내 목소리 등록을 지울까요? 지우면 다시 모든 목소리에 반응해요. 다시 쓰려면 문장 5개를 다시 읽어야 해요.\",\"en\":\"Delete your voice enrollment? It will respond to every voice again. To use it again, you'll need to read the 5 sentences again.\",\"ctx\":\"\"},"
                + "{\"ko\":\"등록 지우기\",\"en\":\"Delete enrollment\",\"ctx\":\"\"},"
                + "{\"ko\":\"기억해 둔 허용 {0}개를 지울까요? 다음부터 그 일들도 한 번 더 물어봐요.\",\"en\":\"Clear the remembered approvals ({0})? Jarvis will ask again before doing those things.\",\"ctx\":\"\"},"
                + "{\"ko\":\"지우기\",\"en\":\"Delete\",\"ctx\":\"만든 표정·모션\"},"
                + "{\"ko\":\"지우기\",\"en\":\"Clear\",\"ctx\":\"\"},"
                + "{\"ko\":\"'{0}' 부위를 지울까요? 이 부위에 연결한 터치 반응도 함께 사라져요.\",\"en\":\"Delete the '{0}' part? The touch reactions linked to it go too.\",\"ctx\":\"\"}]}";
            Assert.That(Loc.Init(Loc.English, table), Is.True);
            Assert.That(ConfirmText.SpeakerDelete, Is.EqualTo("Delete your voice enrollment? It will respond to every voice again. To use it again, you'll need to read the 5 sentences again."));
            Assert.That(ConfirmText.SpeakerDeleteOk, Is.EqualTo("Delete enrollment"));
            Assert.That(ConfirmText.AllowClear(2), Is.EqualTo("Clear the remembered approvals (2)? Jarvis will ask again before doing those things."));
            Assert.That(ConfirmText.GeneratedDeleteOk, Is.EqualTo("Delete"), "문맥 키 — 자비스 기록 [지우기]의 Clear와 다르다");
            Assert.That(ConfirmText.GroupDelete("Chest"), Is.EqualTo("Delete the 'Chest' part? The touch reactions linked to it go too."));
        }

        [Test]
        public void Texts_HaveNoOldNamesTechWordsOrFormalEndings()
        {
            var texts = new[]
            {
                ConfirmText.LanguageTitle, ConfirmText.Language, ConfirmText.LanguageOk, ConfirmText.Cancel,
                ConfirmText.SpeakerDelete, ConfirmText.SpeakerDeleteOk, ConfirmText.AllowClear(1), ConfirmText.AllowClearOk,
                ConfirmText.GeneratedDelete(1), ConfirmText.GeneratedDeleteOk, ConfirmText.GroupDelete("그룹 1"), ConfirmText.GroupDeleteOk,
            };
            foreach (var t in texts)
            {
                Assert.That(t, Is.Not.Empty);
                foreach (var old in new[] { "니다", "니까", "화자", "매핑", "슬롯", "oma_", "파츠", "로그", "네/아니오" })
                    Assert.That(t, Does.Not.Contain(old), t);
            }
        }
    }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/UiThemeTests.cs` — `DangerLabel_IsRedOnlyWhenPressable` 근처:

바꾸기 전:
```csharp
            Assert.That(contrast, Is.GreaterThan(4.5f));
        }
```
바꾼 뒤:
```csharp
            Assert.That(contrast, Is.GreaterThan(4.5f));
        }

        [Test]
        public void DangerLabel_IsRedOnlyWhenPressable()
        {
            // 위험한 동작 버튼(지우기·삭제)은 누를 수 있을 때만 빨강 — 꺼진 빨간 [지우기]가 눌릴 것처럼 보였다(C4b 검토 후속 M5, 캐릭터 앱 C6)
            Assert.That(UiTheme.DangerLabel(true), Is.EqualTo(UiTheme.Danger));
            Assert.That(UiTheme.DangerLabel(false), Is.EqualTo(UiTheme.TextSecondary));
            Assert.That(UiTheme.DangerLabel(false), Is.Not.EqualTo(UiTheme.Danger));
        }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/LogDeletePromptTests.cs` — `AllFailedLine_SaysWhatHappened_TheLikelyCauses_AndWhereToLook` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        [Test]
        public void AllFailedLine_SaysWhatHappened_TheLikelyCauses_AndWhereToLook()
        {
            // 전체 삭제 실패 — 말풍선 대사만 있던 것에 창 안 한 줄(스펙 2026-10-16 character-app-ui §5-2·§9-4, 캐릭터 앱 C6). 관리 패널 탭 이름은 부르는 쪽이 넘긴다
            Assert.AreEqual("대화 기록을 지우지 못했어요. 연결이 끊겼거나, 자동 백업이 켜져 있는데 지우기 전 백업을 만들지 못했을 수 있어요(그때는 지우지 않아요). "
                            + "관리 패널 '데이터' 탭에서 확인해 주세요.", LogDeletePrompt.AllFailedLine("데이터"));
            StringAssert.DoesNotContain("로그", LogDeletePrompt.AllFailedLine("데이터"), "창 이름은 '대화 기록'");
        }
    }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Server/NewConversationRequestTests.cs` — `ConfirmCopy_MatchesTheSpec` 근처:

바꾸기 전:
```csharp
        [Test]
        public void ConfirmCopy_MatchesTheSpec()
```
바꾼 뒤:
```csharp
        [Test]
        public void StartedNotice_SaysWhereTheEarlierConversationIs()
        {
            // 트레이 '새 대화 시작'은 확인 없이 바로 시작한다(스펙 2026-10-16 character-app-ui §9-4, 캐릭터 앱 C6) — 대신 안내가 이전 대화의 자리를 말한다.
            // 대화 기록 창 "+ 새 대화"도 같은 문장(스펙 §5-2)
            Assert.That(NewConversationRequest.Notice(NewConversationOutcome.Started),
                Is.EqualTo("새 대화를 시작했어요. 이전 대화는 대화 기록 창 왼쪽 목록에 있어요."));
        }

        [Test]
        public void ConfirmCopy_MatchesTheSpec()
```

순수 모델 글 내보내기에 확인 창 글 넷과 전체 삭제 실패 줄:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «Add("confirm", ConfirmText.LanguageOk);»:

바꾸기 전:
```csharp
            Add("confirm", ConfirmText.LanguageOk);
            Add("confirm", ConfirmText.Cancel);

            // ── 상태등 풍선·트레이 아이콘 풍선 ──
```
바꾼 뒤:
```csharp
            Add("confirm", ConfirmText.LanguageOk);
            Add("confirm", ConfirmText.Cancel);
            Add("confirm", ConfirmText.SpeakerDelete);
            Add("confirm", ConfirmText.SpeakerDeleteOk);
            Add("confirm", ConfirmText.AllowClear(3));
            Add("confirm", ConfirmText.AllowClearOk);
            Add("confirm", ConfirmText.GeneratedDelete(33));
            Add("confirm", ConfirmText.GeneratedDeleteOk);
            Add("confirm", ConfirmText.GroupDelete(Loc.F("그룹 {0}", 1)));   // 부위 이름은 사용자 데이터 — [그룹 추가]가 붙이는 기본 이름 꼴
            Add("confirm", ConfirmText.GroupDeleteOk);
            Add("chat", LogDeletePrompt.AllFailedLine(PanelScreens.Data));   // 대화 기록 창 [전체 삭제] 실패 줄(스펙 §9-4)

            // ── 상태등 풍선·트레이 아이콘 풍선 ──
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c5c6unity\c5c6unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.ConfirmTextTests|OpenMascotAI.Layout.Tests.UiThemeTests|OpenMascotAI.Layout.Tests.LogDeletePromptTests|OpenMascotAI.Server.Protocol.Tests.NewConversationRequestTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c5c6_t3_red.xml", "-logFile", "$Proj\Logs\c5c6_t3_red.log")
Show-CompileErrors "$Proj\Logs\c5c6_t3_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0117`(`'ConfirmText'에는 'SpeakerDelete'에 대한 정의가 포함되어 있지 않습니다.` 꼴 — `'AllowClear'`·`'GeneratedDelete'`·`'GroupDelete'`, `'UiTheme'`의 `'DangerLabel'`, `'LogDeletePrompt'`의 `'AllFailedLine'`). 첫 오류 묶음에서 멈추면 일부만 나온다 — 위 가운데 하나 이상이 나오고 다른 까닭의 오류가 없으면 된다. (새 대화 안내 테스트는 컴파일이 되면 값이 달라 실패하는 쪽이다 — 여기서는 가려진다.)

- [ ] **Step 3: 구현**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/ConfirmText.cs` — «// 부르는 곳: GUI/SettingsUi/SettingsSaveSta»:

바꾸기 전:
```csharp
// 부르는 곳: GUI/SettingsUi/SettingsSaveStatusView(설정 창 '저장하지 않고 닫을까요?' 카드 껍데기를 복제한 언어 바꾸기 카드).
// EditMode ConfirmTextTests·PureUiTextDumpTests(글 모으기)가 본다.
// EN: Copy for the new confirmations (spec §9-2) — the title says what is about to happen, the body what changes or goes and whether it
//     can be undone, the buttons are verbs. C5: changing the UI language (OK restarts the app).
```
바꾼 뒤:
```csharp
// 캐릭터 앱 C6 — 확인 없이 지워지던 넷: 소리·마이크 탭 내 목소리 등록 지우기, 자비스 탭 '다시 묻지 않기'로 허용한 것 모두 지우기, 표정·모션 창 만든 표정·모션
// 지우기와 부위 삭제. 위험한 동작의 확인 버튼은 빨강(부르는 쪽이 칠한다 — 자비스 허용 지우기는 다시 물어볼 뿐이라 빨강이 아니다, 스펙 표 그대로).
// 부르는 곳: GUI/SettingsUi/SettingsSaveStatusView(설정 창 '저장하지 않고 닫을까요?' 카드 껍데기를 복제한 언어 바꾸기 카드)·VoiceTabController·JarvisTabController
// (설정 창 인라인 확인 카드 — GUI/Widgets/InlineConfirmCard)·GUI/CharacterUi/CharacterMappingController(그 창의 확인 카드).
// EditMode ConfirmTextTests·PureUiTextDumpTests(글 모으기)가 본다.
// EN: Copy for the new confirmations (spec §9-2) — the title says what is about to happen, the body what changes or goes and whether it
//     can be undone, the buttons are verbs. C5: changing the UI language (OK restarts the app). C6: deleting the voice enrollment, clearing
//     Jarvis' remembered approvals, deleting the auto-created expressions/motions and deleting a part group.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/ConfirmText.cs` — `LanguageOk` 근처:

바꾸기 전:
```csharp
        public static string LanguageOk => Loc.T("저장하고 다시 시작");
    }
```
바꾼 뒤:
```csharp
        public static string LanguageOk => Loc.T("저장하고 다시 시작");

        // ── 소리·마이크 탭 · 내 목소리 등록 지우기 ──
        /// <summary>본문 — 지우면 다시 모든 목소리에 반응하고, 되살리려면 문장 5개를 다시 읽어야 한다.</summary>
        public static string SpeakerDelete => Loc.T("내 목소리 등록을 지울까요? 지우면 다시 모든 목소리에 반응해요. 다시 쓰려면 문장 5개를 다시 읽어야 해요.");
        /// <summary>확인 버튼(빨강).</summary>
        public static string SpeakerDeleteOk => Loc.T("등록 지우기");

        // ── 자비스 탭 · '다시 묻지 않기'로 허용한 것 모두 지우기 ──
        /// <summary>본문 — count = 지금 기억한 허용 수. 지우면 다음부터 그 일들도 다시 묻는다.</summary>
        public static string AllowClear(int count) => Loc.F("기억해 둔 허용 {0}개를 지울까요? 다음부터 그 일들도 한 번 더 물어봐요.", count);
        /// <summary>확인 버튼(행 버튼과 같은 이름 — 빨강이 아니다).</summary>
        public static string AllowClearOk => Loc.T("모두 지우기");

        // ── 표정·모션 창 · 만든 표정·모션 지우기 ──
        /// <summary>본문 — count = 캐릭터 폴더의 자동 생성 파일(oma_) 수. 연결이 풀리고, 원래 파일은 그대로며 다시 만들 수 있다.</summary>
        public static string GeneratedDelete(int count)
            => Loc.F("자동으로 만든 표정·모션 파일 {0}개를 지울까요? 연결도 풀려요. 캐릭터 원래 파일은 그대로고, [표정·모션 만들기]로 다시 만들 수 있어요(직접 고른 켜고 끄기는 처음으로 돌아가요).", count);
        /// <summary>확인 버튼(빨강 — 영어는 문맥으로 "Delete", 자비스 기록의 [지우기] "Clear"와 다르다).</summary>
        public static string GeneratedDeleteOk => Loc.T("지우기", ctx: "만든 표정·모션");

        // ── 표정·모션 창 · 부위 삭제 ──
        /// <summary>본문 — name = 지울 부위(파츠 그룹) 이름(사용자 데이터). 그 부위에 연결한 터치 반응도 함께 사라진다.</summary>
        public static string GroupDelete(string name) => Loc.F("'{0}' 부위를 지울까요? 이 부위에 연결한 터치 반응도 함께 사라져요.", name);
        /// <summary>확인 버튼(빨강 — 행 버튼과 같은 이름).</summary>
        public static string GroupDeleteOk => Loc.T("삭제");
    }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTheme.cs` — `EmotionAngry` 근처:

바꾸기 전:
```csharp
        public static readonly Color EmotionAngry   = new(1f,     0.373f, 0.341f, 1f);   // #FF5F57 화남
        public static readonly Color EmotionLoading = Accent;                            // #7C5CFF 생각중

        // 타이포 — 크롬 UI 공통 스케일. 예외: 말풍선 응답 텍스트(talkingFontSize 사용자 설정
```
바꾼 뒤:
```csharp
        public static readonly Color EmotionAngry   = new(1f,     0.373f, 0.341f, 1f);   // #FF5F57 화남
        public static readonly Color EmotionLoading = Accent;                            // #7C5CFF 생각중

        /// <summary>
        /// 위험한 동작 버튼(지우기·삭제 — 공통 설계 §6-2 "그 버튼은 빨간색") 글자 색 — 누를 수 있을 때만 위험색, 꺼졌으면 흐린 색. 꺼진 빨간 버튼은
        /// 눌릴 것처럼 보였다(소리·마이크 탭 [지우기] — C4b 검토 후속 M5, 캐릭터 앱 C6).
        /// </summary>
        public static Color DangerLabel(bool interactable) => interactable ? Danger : TextSecondary;

        // 타이포 — 크롬 UI 공통 스케일. 예외: 말풍선 응답 텍스트(talkingFontSize 사용자 설정
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/LogDeletePrompt.cs` — «// EN: State of the log window's delete »:

바꾸기 전:
```csharp
// EN: State of the log window's delete confirmation card (C5): one card serves "delete all", the per-entry "delete" item,
//     and (2026-10-08) deleting a session from the session list; remembers which (and the log or session id), provides the
//     copy (all warn that extracted memories go too), and turns the Delete/Cancel answer into the action to run. Pure.
//     AllMessage is also the baked scene text.
```
바꾼 뒤:
```csharp
// 전체 삭제가 실패하면 창 안에 이유 후보와 할 일을 적은 한 줄(AllFailedLine — 스펙 2026-10-16 character-app-ui §5-2·§9-4, 캐릭터 앱 C6)을 보인다 — 서버 응답에는
// ok만 있어 이유를 모른다(사유 코드는 2단계). 말풍선 대사는 그대로 둔다.
// EN: State of the log window's delete confirmation card (C5): one card serves "delete all", the per-entry "delete" item,
//     and (2026-10-08) deleting a session from the session list; remembers which (and the log or session id), provides the
//     copy (all warn that extracted memories go too), and turns the Delete/Cancel answer into the action to run. Pure.
//     AllMessage is also the baked scene text. AllFailedLine is the in-window line shown when deleting everything fails.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/LogDeletePrompt.cs` — `Message` 근처:

바꾸기 전:
```csharp
        public string Message => IsSession ? Loc.T(SessionMessage) : IsSingle ? Loc.T(OneMessage) : Loc.T(AllMessage);

        /// <summary>툴바 [전체 삭제]로 연다.</summary>
        public void BeginAll() { _pendingId = 0; _pendingSessionId = 0; }
```
바꾼 뒤:
```csharp
        public string Message => IsSession ? Loc.T(SessionMessage) : IsSingle ? Loc.T(OneMessage) : Loc.T(AllMessage);

        /// <summary>
        /// 전체 삭제가 실패했을 때 창 안에 보일 한 줄(스펙 §5-2·§9-4) — 이유 후보 둘(연결이 끊김·자동 백업이 켜져 있는데 지우기 전 백업을 만들지 못함 — 그때는 지우지
        /// 않는다)과 할 일(관리 패널의 그 탭에서 확인). dataTab = 관리 패널 '데이터' 탭 이름(Intro/Model/PanelScreens.Data — 이 어셈블리는 Intro를 모른다).
        /// </summary>
        public static string AllFailedLine(string dataTab)
            => Loc.F("대화 기록을 지우지 못했어요. 연결이 끊겼거나, 자동 백업이 켜져 있는데 지우기 전 백업을 만들지 못했을 수 있어요(그때는 지우지 않아요). 관리 패널 '{0}' 탭에서 확인해 주세요.", dataTab);

        /// <summary>툴바 [전체 삭제]로 연다.</summary>
        public void BeginAll() { _pendingId = 0; _pendingSessionId = 0; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/NewConversationRequest.cs` — `AbsoluteTimeoutSec` 근처:

바꾸기 전:
```csharp
        public const float AbsoluteTimeoutSec = ChatTurnLedger.MaxExtendWindowSec + ChatTurnLedger.PendingTtlSec;

        /// <summary>확인 카드 머리 문구(번역 키 — 베이커가 씬에 굽고 SceneLocalizer가 번역한다).</summary>
        public const string ConfirmTitle = "새 대화 시작";   // loc-key
```
바꾼 뒤:
```csharp
        public const float AbsoluteTimeoutSec = ChatTurnLedger.MaxExtendWindowSec + ChatTurnLedger.PendingTtlSec;

        // 확인 카드 문구 넷 — 트레이·우클릭 '새 대화 시작'은 확인 없이 바로 시작한다(스펙 2026-10-16 character-app-ui §9-4, 2026-10-13 사용자 결정 — 캐릭터 앱 C6).
        // 카드(Dimmers/NewConversationAlert)는 씬에 남아 쓰지 않는다(지우려면 베이크가 필요) — 아래 상수는 그 씬 글자의 원문이고 옛 베이커(ServerFeatureUiBaker·
        // NewConversationCardBaker — 재실행 금지)가 대조한다. 본문의 옛 창 이름 '로그 창'은 정적 게이트 기준치에 남는다(대화 기록 이름 단계 C7).
        /// <summary>확인 카드 머리 문구(번역 키 — 베이커가 씬에 굽고 SceneLocalizer가 번역한다).</summary>
        public const string ConfirmTitle = "새 대화 시작";   // loc-key
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/NewConversationRequest.cs` — `Notice` 근처:

바꾸기 전:
```csharp
        /// <summary>결과 안내 말풍선 문구(사람 이름 없음).</summary>
        public static string Notice(NewConversationOutcome outcome)
        {
            switch (outcome)
            {
                case NewConversationOutcome.Started:
                    return Loc.T("새 대화를 시작했어요.");
```
바꾼 뒤:
```csharp
        /// <summary>결과 안내 말풍선 문구(사람 이름 없음). 시작했으면 이전 대화가 어디 있는지도 말한다 — 트레이·대화 기록 창 "+ 새 대화"가 같은 문장(스펙 §5-2).</summary>
        public static string Notice(NewConversationOutcome outcome)
        {
            switch (outcome)
            {
                case NewConversationOutcome.Started:
                    return Loc.T("새 대화를 시작했어요. 이전 대화는 대화 기록 창 왼쪽 목록에 있어요.");
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c5c6unity\c5c6unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.ConfirmTextTests|OpenMascotAI.Layout.Tests.UiThemeTests|OpenMascotAI.Layout.Tests.LogDeletePromptTests|OpenMascotAI.Server.Protocol.Tests.NewConversationRequestTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c5c6_t3.xml", "-logFile", "$Proj\Logs\c5c6_t3.log")
Read-TestRun "$Proj\Logs\c5c6_t3.xml"
Show-CompileErrors "$Proj\Logs\c5c6_t3.log"
```

Expected: `total=41 passed=41 failed=0`(ConfirmText 5 + UiTheme 9 + LogDeletePrompt 11 + NewConversationRequest 15 + PureUiTextDump 1), `error CS` 없음.

- [ ] **Step 5: 번역 표 — `sync` 한 번, 채움 하나, 게이트**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +8 −1 → 1028개`, `web: +0 −0 → 1702개`. 지운 것은 옛 새 대화 안내 하나("새 대화를 시작했어요."), 더한 것은 아래 채움의 여덟(확인 글 넷 — 본문 넷과 버튼 [등록 지우기]·[지우기](문맥 '만든 표정·모션'), 전체 삭제 실패 줄, 새 대화 안내 — [모두 지우기]·[삭제]·[취소]는 이미 있는 키). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c5c6_t3_client.json`(문맥 키가 있어 목록 모양)

```json
[
 {"ko": "내 목소리 등록을 지울까요? 지우면 다시 모든 목소리에 반응해요. 다시 쓰려면 문장 5개를 다시 읽어야 해요.", "ctx": "", "en": "Delete your voice enrollment? It will respond to every voice again. To use it again, you'll need to read the 5 sentences again."},
 {"ko": "등록 지우기", "ctx": "", "en": "Delete enrollment"},
 {"ko": "기억해 둔 허용 {0}개를 지울까요? 다음부터 그 일들도 한 번 더 물어봐요.", "ctx": "", "en": "Clear the remembered approvals ({0})? Jarvis will ask again before doing those things."},
 {"ko": "자동으로 만든 표정·모션 파일 {0}개를 지울까요? 연결도 풀려요. 캐릭터 원래 파일은 그대로고, [표정·모션 만들기]로 다시 만들 수 있어요(직접 고른 켜고 끄기는 처음으로 돌아가요).", "ctx": "", "en": "Delete the auto-created expression and motion files ({0})? Their links are removed too. The character's own files stay, and you can make them again with [Create expressions/motions] (your own on/off picks go back to the start)."},
 {"ko": "지우기", "ctx": "만든 표정·모션", "en": "Delete"},
 {"ko": "'{0}' 부위를 지울까요? 이 부위에 연결한 터치 반응도 함께 사라져요.", "ctx": "", "en": "Delete the '{0}' part? The touch reactions linked to it go too."},
 {"ko": "대화 기록을 지우지 못했어요. 연결이 끊겼거나, 자동 백업이 켜져 있는데 지우기 전 백업을 만들지 못했을 수 있어요(그때는 지우지 않아요). 관리 패널 '{0}' 탭에서 확인해 주세요.", "ctx": "", "en": "Couldn't delete the chat history. The connection may have dropped, or automatic backup is on and the backup before deleting couldn't be made (then nothing is deleted). Check the '{0}' tab in the control panel."},
 {"ko": "새 대화를 시작했어요. 이전 대화는 대화 기록 창 왼쪽 목록에 있어요.", "ctx": "", "en": "Started a new conversation. Earlier conversations are in the list on the left of the Chat history window."}
]
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c5c6_t3_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 8개 채움`, `[]`, `OK`, `위반 58건 · 기준치 51건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`(그대로 — 새 글은 해요체에 금지어가 없다; 확인 카드 상수 본문의 옛 창 이름 '로그 창'은 기준치에 남는다 — 대화 기록 이름 단계 C7).

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/ConfirmText.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTheme.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/LogDeletePrompt.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/NewConversationRequest.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/ConfirmTextTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/UiThemeTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/LogDeletePromptTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Server/NewConversationRequestTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json
git status --short
git commit -m "feat(client): 확인 창·위험한 동작 순수 쪽 — 확인 없이 지워지던 넷의 글(ConfirmText — 내 목소리 등록 지우기·자비스 허용 모두 지우기·만든 표정·모션 지우기·부위 삭제, 스펙 표 그대로·한국어·영어 테스트), 위험한 동작 버튼은 누를 수 있을 때만 위험색(UiTheme.DangerLabel — C4b 검토 M5), 대화 기록 창 전체 삭제 실패 줄(LogDeletePrompt.AllFailedLine — 이유 후보와 관리 패널 '데이터' 탭), 새 대화 안내에 이전 대화의 자리, 순수 글 내보내기, 번역 표 sync — 스펙 2026-10-16 character-app-ui §9-2·§9-4·§5-2, 캐릭터 앱 C6

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---

### Task 4: C6 런타임 — 확인 카드 넷, 등록 지우기 실패 글(M2)·꺼진 [지우기] 색(M5), 새 대화 확인 빼기, 전체 삭제 실패 줄, 팝업 제목과 ✕, "이 동작만 기억해요"

화면에 붙인다(스펙 §9-2~§9-4). ① `GUI/Widgets/InlineConfirmCard` — 확인 글자를 보통 색으로 둘 수 있게(`danger: false` — 원본인 '설정 초기화' 카드의 확인 글자는 위험색), 카드 안(자비스·내 목소리 카드 — 세로 레이아웃이 자식 높이를 정하지 않는다)에 둘 때 복제본이 안내 글 높이를 따라 제 높이를 맞추게(세로 맞춤), 어디서든 복제 원본을 찾는 `FindSource`, 펼칠 때마다 수가 바뀌는 글을 바꾸는 `SetNotice`, 펼친 카드가 창 안에 다 들어오게 내릴 때(`Reveal`) 카드부터 그다음 목록을 바로 다시 짜고 잰다(무거운 확인에서 찾았다 — 카드 안 카드는 한 번의 레이아웃으로는 부모가 옛 높이로 자리를 잡아 버튼 줄이 창 아래 끝에 걸렸다; 매핑 창 `RebuildLayout`과 같은 차례). ② 소리·마이크 '내 목소리': [지우기]는 그 줄 바로 아래 확인 카드(`SpeakerDeleteConfirmCard`)를 펼치고 [등록 지우기](빨강)에서만 지운다; 지우지 못하면 실패 글을 남기고 마지막 판정도 그대로 둔다 — 버튼만 서버 상태로 되돌린다(C4b 검토 M2: 전에는 상태 재조회가 실패 글을 곧바로 '등록됨'으로 덮고 판정 줄까지 지웠다); [지우기] 글자는 누를 수 있을 때만 위험색(M5 — `UiTheme.DangerLabel`), 확인 카드를 만들지 못하면 [지우기]를 늘 끈다(확인 없이 지우는 배선은 만들지 않는다 — 설정 초기화·서버 다시 시작과 같은 원칙). ③ 자비스 "'다시 묻지 않기'로 허용한 것" [모두 지우기]: 기억한 것이 있을 때만 그 수로 목록 아래 확인 카드(`AllowClearConfirmCard`, 확인 글자 보통 색)를 펼친다(없으면 목록 줄만 다시 칠한다); 최근 실행 기록 [지우기]는 확인 없이(진단용 기록 — 스펙 §9-3). 자비스 확인 패널의 "이 동작만 기억합니다" → "이 동작만 기억해요"(해요체). ④ 표정·모션 창: 확인 카드 한 장(`ConfirmCard/MapConfirm`)을 [폴더 파일로 자동 배정]·[만든 표정·모션 삭제]·부위 [삭제]가 함께 쓴다 — 펼칠 때마다 글·확인 버튼 이름·색(지우기·삭제는 빨강)·할 일을 바꾸고, [취소]는 접기만, 창을 다시 채우면 펼쳐 둔 확인(과 그 일)을 접는다(목록이 바뀐 뒤 옛 자리의 부위를 지우지 않게); 씬의 줄은 높이 고정이라 긴 지우기 글이 잘리지 않게 줄 높이가 글을 따르게 하고, 버튼 최소 폭을 라벨 폭에 맞춘다(무거운 확인에서 찾았다 — 씬의 버튼은 최소 폭이 없어 서너 줄 글 옆에서 영어 'Delete'·'Cancel'이 'D…'로 잘렸다; 이제 글이 남는 폭에서 감긴다); 지울 파일 수는 버튼을 누른 시점의 캐릭터 폴더의 자동 생성 파일(`Live2DAutoSet.IsOwnFile`). 무인 미리보기 `PreviewConfirm`(Task 5가 부른다 — [확인]도 접기만). ⑤ 트레이·우클릭 '새 대화 시작'은 확인 없이 바로 `RequestNewConversation`(사용자 결정 — 지워지는 것이 없다; 안내는 Task 3의 새 문장), `NewConversationPrompt`는 배선을 지우고 이름 상수만 남긴다(옛 베이커가 대조한다 — 카드는 씬에 남아 쓰지 않는다). ⑥ 대화 기록 창 [전체 삭제] 실패: 말풍선 대사(그대로 — 공통 설계 §10)에 더해 대화 목록 끝에 경고 색 한 줄(`ShowDeleteAllFailedNotice` — 빈 화면 안내와 같은 꼴, 두세 줄로 감겨도 잘리지 않게, 목록을 다시 읽으면 사라진다; 만든 줄을 돌려준다 — 대화 목록은 사용자 데이터 표지라 글 쏟기가 건너뛰므로 Task 5의 미리보기가 그 줄의 글을 따로 모은다). ⑦ 팝업 머리 제목이 오른쪽 위 ✕에 닿지 않게(C4a가 넘긴 것 — 영어 실패 알림 "Import character"): 새 `GUI/Widgets/DialogHeadInset`이 `Alert/DialogClose`가 있는 팝업마다 머리 글 좌우를 ✕ 자리만큼 똑같이 비우고(가운데 정렬 유지) 넘치면 칸 안에서 감아 줄인다(자동 크기 — 가장 작게 `UiTheme.FontCaption`); 부트스트랩이 팝업 ✕ 배선 직후 한 번(씬의 팝업 열 곳) — 그 뒤 복제로 만드는 카드(자비스 확인 패널·언어 바꾸기 카드)는 손질을 물려받는다. ⑧ C4cd 검토 후속 M3 — C4cd가 본문을 비운 옛 팝업 둘을 여는 죽은 길을 지운다: `PowerController.TurnResetMenu`·그것만 부르던 `ProgramRebooter.AlertDisplayReset`(옛 초기화 확인 팝업 `AlartDimmerReset`)과 `LockController.OnLockAlertDimmer`(옛 잠금 알림 팝업 `AlartDimmerLock`) — 셋 다 씬·프리팹의 `m_MethodName`에도 코드에도 부르는 곳이 없다(계획 검증 기록). 직렬화 칸(`resetAlert`·`lockAlertDimmer`)과 닫는 길(`OffAlertDisplay`·`OffLockAlertDimmer` — 씬의 프리팹 인스턴스 수정 값이 onClick으로 부른다, `OffLockAlertDimmer`는 잠글 때도)은 남긴다. 같은 Task가 고치는 `UiRuntimeBootstrap.Tray`의 경로 주석(옛 팝업 이름 — `OnLockDimmer`·`InstructionController`·`OnLockPasswordChange`·`AlertDisplayReset`)도 지금 길(설정 창 그 탭 열기 — `OpenTab` → `OpenAtTabRevealing`, 카드는 `InlineConfirmCard.Reveal`)로 고친다(C7에서 이 Task로 옮긴 몫 — 도움말 요약본의 트레이 절은 C7 그대로).

이 Task는 런타임 배선이라 새 EditMode 테스트가 없다 — 글은 Task 3이 시험했고, 카드는 Task 5의 무인 미리보기로 Task 6 실빌드와 Task 7 캡처가 본다. 실제로 지우는 것·실패하는 것(서버가 필요하다)은 사용자 실측 점검표로.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DialogHeadInset.cs` (+ `.meta`)
- Modify: `…/GUI/Widgets/InlineConfirmCard.cs`, `…/GUI/SettingsUi/VoiceTabController.cs`·`.Flow.cs`·`.Status.cs`, `…/GUI/SettingsUi/JarvisTabController.cs`, `…/JarvisHost/JarvisConfirmPanel.cs`, `…/GUI/CharacterUi/CharacterMappingController.cs`·`.AutoGenerate.cs`·`.Motions.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs`, `…/GUI/Widgets/NewConversationPrompt.cs`, `…/GUI/Log/LogController.Deletion.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs`, `…/GUI/Lock/PowerController.cs`, `…/Windows/Process/ProgramRebooter.cs`, `…/GUI/Lock/LockController.Panels.cs`, `…/GUI/Lock/LockController.cs`(주석), `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구)
- Test: 주석만 `OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/JarvisConfirmAllowTests.cs`

- [ ] **Step 1: 인라인 확인 카드 — 보통 색 확인, 카드 안에서 제 높이, 원본 찾기, 글 바꾸기, 펼친 카드까지 내리기 전에 다시 짜기**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/InlineConfirmCard.cs` — «// 펼친 카드가 스크롤 창 밖이면 다 보일 때까지만 스크롤한다(Layo»:

바꾸기 전:
```csharp
// 펼친 카드가 스크롤 창 밖이면 다 보일 때까지만 스크롤한다(Layout/ScrollRevealMath). UiRuntimeBootstrap.Tabs(서버 재부팅)가 쓴다.
```
바꾼 뒤:
```csharp
// 펼친 카드가 스크롤 창 밖이면 다 보일 때까지만 스크롤한다(Layout/ScrollRevealMath). UiRuntimeBootstrap.Tabs(서버 재부팅)·VoiceTabController(내 목소리 등록 지우기)·
// JarvisTabController('다시 묻지 않기' 허용 모두 지우기)가 쓴다(캐릭터 앱 C6 — 뒤 둘은 카드 안, 지우는 줄 바로 아래: 카드의 세로 레이아웃이 자식 높이를 정하지 않으면
// 복제한 카드가 제 높이를 스스로 맞춘다). 되돌릴 수 있는 일(허용 지우기)이면 확인 글자를 보통 색으로(danger: false — 원본의 확인 글자는 위험색).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/InlineConfirmCard.cs` — `Create` 근처:

바꾸기 전:
```csharp
        /// 원본이 없거나 구조(Notice·ConfirmOk·ConfirmCancel)가 다르면 복제본을 지우고 null.
        /// </summary>
        public static GameObject Create(Transform source, Transform parent, int siblingIndex, string name,
            string notice, string okLabel, string cancelLabel, Action onOk, Action onCancel)
```
바꾼 뒤:
```csharp
        /// danger가 false면 확인 글자를 보통 색으로 바꾼다(원본 — 설정 초기화 — 의 확인 글자는 위험색). 부모의 세로 레이아웃이 자식 높이를 정하지 않으면(카드 안 —
        /// 자비스·내 목소리 카드) 복제본이 안내 글 높이를 따라 제 높이를 맞춘다(세로 맞춤). 원본이 없거나 구조(Notice·ConfirmOk·ConfirmCancel)가 다르면 복제본을 지우고 null.
        /// </summary>
        public static GameObject Create(Transform source, Transform parent, int siblingIndex, string name,
            string notice, string okLabel, string cancelLabel, Action onOk, Action onCancel, bool danger = true)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/InlineConfirmCard.cs` — `FindSource` 근처:

바꾸기 전:
```csharp
            ok.onClick = new Button.ButtonClickedEvent();
            cancel.onClick = new Button.ButtonClickedEvent();
            ok.onClick.AddListener(() => { go.SetActive(false); onOk?.Invoke(); });
            cancel.onClick.AddListener(() => { go.SetActive(false); onCancel?.Invoke(); });
            Track(go);
            return go;
```
바꾼 뒤:
```csharp
            if (!danger)
            {
                var okText = ok.GetComponentInChildren<TMP_Text>(true);
                if (okText != null) okText.color = UiTheme.TextPrimary;
            }
            FitHeightIfParentDoesNot(go, parent);
            ok.onClick = new Button.ButtonClickedEvent();
            cancel.onClick = new Button.ButtonClickedEvent();
            ok.onClick.AddListener(() => { go.SetActive(false); onOk?.Invoke(); });
            cancel.onClick.AddListener(() => { go.SetActive(false); onCancel?.Invoke(); });
            Track(go);
            return go;
        }

        /// <summary>
        /// 설정 창 안 어디서든 복제 원본('일반' 탭 '설정 초기화' 확인 카드 — Settings/SettingsLayoutSpec.ConfirmCardSourcePath, 설정 창 루트 기준)을 찾는다 —
        /// from에서 위로 올라가며 그 경로를 품은 루트(설정 창)를 찾는다. 없으면 null.
        /// </summary>
        public static Transform FindSource(Transform from)
        {
            for (var t = from; t != null; t = t.parent)
            {
                var source = t.Find(OpenMascotAI.Settings.SettingsLayoutSpec.ConfirmCardSourcePath);
                if (source != null) return source;
            }
            return null;
        }

        /// <summary>안내 글만 바꾼다(펼칠 때마다 수가 바뀌는 확인 — 자비스 '다시 묻지 않기' 허용 모두 지우기). 카드나 글이 없으면 아무것도 하지 않는다.</summary>
        public static void SetNotice(GameObject card, string notice)
        {
            var text = card != null ? FindByName(card.transform, NoticeName)?.GetComponent<TMP_Text>() : null;
            if (text != null) text.text = notice;
        }

        /// <summary>
        /// 부모의 세로 레이아웃이 자식 높이를 정하지 않으면(카드 안 — 자비스·내 목소리 카드의 세로 레이아웃은 childControlHeight=0이라 줄 높이를 sizeDelta로 둔다)
        /// 복제한 카드에 세로 맞춤을 달아 제 세로 레이아웃(안내 글 높이를 더한다)의 높이를 쓰게 한다. 페이지 목록(높이를 정한다)이면 그대로.
        /// </summary>
        static void FitHeightIfParentDoesNot(GameObject card, Transform parent)
        {
            if (!parent.TryGetComponent(out VerticalLayoutGroup group) || group.childControlHeight) return;
            if (!card.TryGetComponent(out ContentSizeFitter fit)) fit = card.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/InlineConfirmCard.cs` — «/// 방금 켠 카드의 레이아웃을 먼저 확정한다(Canvas.ForceU»:

바꾸기 전:
```csharp
        /// 방금 켠 카드의 레이아웃을 먼저 확정한다(Canvas.ForceUpdateCanvases — 매핑 창 확인 카드와 같은 방식).
```
바꾼 뒤:
```csharp
        /// 방금 켠 카드의 레이아웃을 먼저 확정한다(Canvas.ForceUpdateCanvases — 매핑 창 확인 카드와 같은 방식). 카드 안에 붙어 제 높이를 스스로 맞추는 카드(세로 맞춤 —
        /// 자비스·내 목소리)는 그 한 번으로는 부모가 옛 높이로 자리를 잡아 아래 끝이 짧게 재어지므로(실빌드에서 버튼 줄이 창 아래에 걸렸다) 카드부터, 그다음 목록을
        /// 바로 다시 짜고 잰다(매핑 창 RebuildLayout과 같은 차례).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/InlineConfirmCard.cs` — «Canvas.ForceUpdateCanvases();»:

바꾸기 전:
```csharp
            Canvas.ForceUpdateCanvases();
            var content = sr.content;
```
바꾼 뒤:
```csharp
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(target);       // 카드 제 높이(세로 맞춤)부터
            LayoutRebuilder.ForceRebuildLayoutImmediate(sr.content);   // 그다음 목록 — 카드를 품은 카드의 높이와 아래 줄 자리
            var content = sr.content;
```

- [ ] **Step 2: 소리·마이크 '내 목소리' — 등록 지우기 확인 카드, 실패 글 그대로(M2), 꺼진 [지우기]는 흐린 색(M5)**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs` — «// 소리·마이크 탭 "내 목소리만 듣기" 카드: 등록·등록 지우기(위험»:

바꾸기 전:
```csharp
// 소리·마이크 탭 "내 목소리만 듣기" 카드: 등록·등록 지우기(위험색)·엄격도(기본 보기는 낱말, 고급 보기는 숫자도)·자동 보정·마지막 판정(고급)·실패 코드 '▸ 자세히'.
```
바꾼 뒤:
```csharp
// 소리·마이크 탭 "내 목소리만 듣기" 카드: 등록·등록 지우기(누를 수 있을 때만 위험색 — 지우기 전 그 줄 아래 확인 카드, 캐릭터 앱 C6)·엄격도(기본 보기는 낱말,
// 고급 보기는 숫자도)·자동 보정·마지막 판정(고급)·실패 코드 '▸ 자세히'.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs` — `StatusDetailName` 근처:

바꾸기 전:
```csharp
        /// <summary>상태 줄 아래 '▸ 자세히'(실패 코드) 줄 이름 — 런타임 예약 앞붙이(기동 자가 점검·표지 없는 줄 찾기 밖).</summary>
        const string StatusDetailName = SettingLevels.RuntimeRowPrefix + "SpeakerDetail";

        // ── 파형 행 치수 ──────────────────────────────────────────────────────
```
바꾼 뒤:
```csharp
        /// <summary>상태 줄 아래 '▸ 자세히'(실패 코드) 줄 이름 — 런타임 예약 앞붙이(기동 자가 점검·표지 없는 줄 찾기 밖).</summary>
        const string StatusDetailName = SettingLevels.RuntimeRowPrefix + "SpeakerDetail";
        /// <summary>[지우기] 줄 아래 확인 카드 이름 — 하단 줄 규칙·기동 자가 점검이 아는 꼴("…ConfirmCard", 카드 통째 줄 'Voice/SpeakerCard' 안이라 표지 검사 밖).</summary>
        const string DeleteConfirmName = "SpeakerDeleteConfirmCard";

        // ── 파형 행 치수 ──────────────────────────────────────────────────────
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs` — «// 등록/지우기/보정 버튼 — 활성 상태는 SetButtonsFrom이»:

바꾸기 전:
```csharp
        // 등록/지우기/보정 버튼 — 활성 상태는 SetButtonsFrom이 서버 상태로 정한다
        Button _enrollBtn, _deleteBtn, _calibrateBtn;

        // 파형 — 등록·보정 녹음 중에만 보인다. 마이크가 죽었으면 평평한 선 + −60 dB("무음")에 붙는다.
```
바꾼 뒤:
```csharp
        // 등록/지우기/보정 버튼 — 활성 상태는 SetButtonsFrom이 서버 상태로 정한다
        Button _enrollBtn, _deleteBtn, _calibrateBtn;
        // [지우기] 줄 바로 아래 인라인 확인 카드(InlineConfirmCard — [등록 지우기]에서만 지운다). 만들지 못하면 null — [지우기]를 늘 끈다
        GameObject _deleteConfirm;

        // 파형 — 등록·보정 녹음 중에만 보인다. 마이크가 죽었으면 평평한 선 + −60 dB("무음")에 붙는다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs` — «// 등록 지우기는 위험색(스펙 §3-4 — 캐릭터 카드 [삭제]와 같은»:

바꾸기 전:
```csharp
            // 등록 지우기는 위험색(스펙 §3-4 — 캐릭터 카드 [삭제]와 같은 색). 지우기 전 확인 카드는 확인 창 단계(C6)
            var deleteLabel = _deleteBtn != null ? _deleteBtn.GetComponentInChildren<TMP_Text>(true) : null;
            if (deleteLabel != null) deleteLabel.color = UiTheme.Danger;
```
바꾼 뒤:
```csharp
            // 등록 지우기는 위험색(스펙 §3-4 — 캐릭터 카드 [삭제]와 같은 색)이되 누를 수 있을 때만(꺼지면 흐린 색 — SetButtons, C4b 검토 후속 M5).
            // 누르면 바로 지우지 않고 그 줄 바로 아래 확인 카드를 펼친다(스펙 §9-2, 캐릭터 앱 C6)
            BuildDeleteConfirm();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs` — `BuildDeleteConfirm` 근처:

바꾸기 전:
```csharp
            }
        }
```
바꾼 뒤:
```csharp
            }
        }

        /// <summary>
        /// [지우기] 줄 바로 아래 인라인 확인 카드 — 일반 탭 '설정 초기화' 확인 카드를 복제해 이 카드 안에 둔다(GUI/Widgets/InlineConfirmCard — 카드의 세로 레이아웃이
        /// 줄 높이를 정하지 않아 복제본이 제 높이를 맞춘다, 글은 Settings/ConfirmText). [등록 지우기](빨강)에서만 서버 등록을 지운다(DeleteEnrollmentNow). 만들지 못하면
        /// 확인 없이 지우는 배선은 만들지 않고 [지우기]를 늘 끈다(설정 초기화·서버 다시 시작과 같은 원칙).
        /// </summary>
        void BuildDeleteConfirm()
        {
            var row = _deleteBtn != null ? _deleteBtn.transform.parent : null;
            _deleteConfirm = row != null
                ? OpenMascotAI.GUI.Widgets.InlineConfirmCard.Create(OpenMascotAI.GUI.Widgets.InlineConfirmCard.FindSource(_card), _card, row.GetSiblingIndex() + 1,
                    DeleteConfirmName, ConfirmText.SpeakerDelete, ConfirmText.SpeakerDeleteOk, ConfirmText.Cancel, DeleteEnrollmentNow, null)
                : null;
            if (_deleteConfirm == null)
                Debug.LogError("[VoiceTab] 등록 지우기 확인 카드를 만들지 못함(일반 탭 ResetConfirmCard 결손 — SettingsLayoutBaker 재실행 필요) — [지우기]를 끈다");
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs` — «// 버튼 클릭 → UtteranceSampler 녹음 → 서버 왕복(R»:

바꾸기 전:
```csharp
// 버튼 클릭 → UtteranceSampler 녹음 → 서버 왕복(RequestSpeakerEnroll/Calibrate/Delete) → EndBusy. 흐름 세대 토큰(_flow)으로 늦은 콜백을 버린다.
// 결과 문구는 Settings/SoundMicText — 무슨 일인지 + 할 일, 서버가 준 실패 코드는 상태 줄 아래 '▸ 자세히'로, 엄격도 숫자는 고급 보기에서만(캐릭터 앱 C4b).
```
바꾼 뒤:
```csharp
// 버튼 클릭 → UtteranceSampler 녹음 → 서버 왕복(RequestSpeakerEnroll/Calibrate/Delete) → EndBusy. 흐름 세대 토큰(_flow)으로 늦은 콜백을 버린다.
// 등록 지우기는 확인 카드의 [등록 지우기]에서만 지우고, 지우지 못하면 실패 글과 마지막 판정을 남긴다(캐릭터 앱 C6 — C4b 검토 후속 M2).
// 결과 문구는 Settings/SoundMicText — 무슨 일인지 + 할 일, 서버가 준 실패 코드는 상태 줄 아래 '▸ 자세히'로, 엄격도 숫자는 고급 보기에서만(캐릭터 앱 C4b).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs` — `OnDeleteClicked` 근처:

바꾸기 전:
```csharp
        /// <summary>[지우기] — 서버 등록을 지우고 RuntimeState·판정 표시·상태 문구를 즉시 갱신한다(지우기 전 확인 카드는 확인 창 단계 C6).</summary>
        void OnDeleteClicked()
        {
            if (_busy) return;
            SetButtons(false, false, false);
            _server.RequestSpeakerDelete(ok =>
            {
                if (!ok) SetStatus(SoundMicText.DeleteFailed);
                else RS.SpeakerEnrolled = false;   // 마이크가 재시작되지 않아도 다음 발화부터 임계값을 싣지 않도록 즉시 반영
```
바꾼 뒤:
```csharp
        /// <summary>[지우기] — 바로 지우지 않고 그 줄 아래 확인 카드를 펼친다(스펙 2026-10-16 character-app-ui §9-2, 캐릭터 앱 C6). 지우는 것은 카드의 [등록 지우기].</summary>
        void OnDeleteClicked()
        {
            if (_busy) return;
            ShowDeleteConfirm();
        }

        /// <summary>등록 지우기 확인 카드를 펼친다(보이게 스크롤) — [지우기]와 무인 미리보기(-confirmpreview voice)가 부른다. 펼친 카드(카드가 없으면 null).</summary>
        public GameObject ShowDeleteConfirm()
        {
            if (_deleteConfirm == null) return null;
            OpenMascotAI.GUI.Widgets.InlineConfirmCard.Show(_deleteConfirm);
            return _deleteConfirm;
        }

        /// <summary>
        /// 확인 카드 [등록 지우기] — 서버 등록을 지운다. 지웠으면 RuntimeState·판정 표시·상태 문구를 바로 갱신하고, 지우지 못했으면 실패 글을 남기고 마지막 판정도 그대로
        /// 둔다 — 지운 것이 없다(C4b 검토 후속 M2: 전에는 상태 재조회가 실패 글을 곧바로 '등록됨'으로 덮고 판정 줄까지 지웠다). 그때는 버튼만 서버 상태로 되돌린다.
        /// </summary>
        void DeleteEnrollmentNow()
        {
            if (_busy || _server == null) return;
            SetButtons(false, false, false);
            _server.RequestSpeakerDelete(ok =>
            {
                if (!ok)
                {
                    SetStatus(SoundMicText.DeleteFailed);
                    RefreshButtons();
                    return;
                }
                RS.SpeakerEnrolled = false;   // 마이크가 재시작되지 않아도 다음 발화부터 임계값을 싣지 않도록 즉시 반영
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Status.cs` — `PaintStatus` 근처:

바꾸기 전:
```csharp
        }

        /// <summary>응답 → 상태 문구(연결 필요/모델 없음 — 받을 곳/다시 등록/등록됨/등록 안 됨, SoundMicText.Status)와 버튼 상태. 흐름 진행 중이면 건드리지 않는다.</summary>
        void PaintStatus(AsrStatusResponse s)
```
바꾼 뒤:
```csharp
        }

        /// <summary>서버 /asr/status를 읽어 캐시 반영 후 버튼만 칠한다 — 상태 줄의 글(지우기 실패 글)은 그대로 둔다(C4b 검토 후속 M2). 흐름 진행 중이면 건드리지 않는다.</summary>
        void RefreshButtons()
        {
            if (_server == null) return;
            _server.RequestAsrStatus(s => { if (_busy) return; SpeakerStatusCache.Apply(s); SetButtonsFrom(s); });
        }

        /// <summary>응답 → 상태 문구(연결 필요/모델 없음 — 받을 곳/다시 등록/등록됨/등록 안 됨, SoundMicText.Status)와 버튼 상태. 흐름 진행 중이면 건드리지 않는다.</summary>
        void PaintStatus(AsrStatusResponse s)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Status.cs` — `SetButtons` 근처:

바꾸기 전:
```csharp
        /// <summary>세 버튼의 interactable을 한 번에 설정(참조 결손 허용).</summary>
        void SetButtons(bool enroll, bool delete, bool calibrate)
        {
            if (_enrollBtn != null) _enrollBtn.interactable = enroll;
            if (_deleteBtn != null) _deleteBtn.interactable = delete;
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 세 버튼의 interactable을 한 번에 설정(참조 결손 허용). [지우기]는 확인 카드가 있을 때만 켜고(없으면 확인 없이 지우는 길이 없다), 글자는 누를 수 있을 때만
        /// 위험색 — 꺼진 빨간 [지우기]가 눌릴 것처럼 보였다(UiTheme.DangerLabel, C4b 검토 후속 M5).
        /// </summary>
        void SetButtons(bool enroll, bool delete, bool calibrate)
        {
            if (_enrollBtn != null) _enrollBtn.interactable = enroll;
            if (_deleteBtn != null)
            {
                bool canDelete = delete && _deleteConfirm != null;
                _deleteBtn.interactable = canDelete;
                var label = _deleteBtn.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.color = UiTheme.DangerLabel(canDelete);
            }
```

- [ ] **Step 3: 자비스 — 허용 모두 지우기 확인 카드, 확인 패널 "이 동작만 기억해요"**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «// 표시를 단다(SaveInstantlyBadges — 캐릭터 앱 C5»:

바꾸기 전:
```csharp
// 표시를 단다(SaveInstantlyBadges — 캐릭터 앱 C5).
```
바꾼 뒤:
```csharp
// 표시를 단다(SaveInstantlyBadges — 캐릭터 앱 C5). '다시 묻지 않기'로 허용한 것 [모두 지우기]는 목록 아래 확인 카드를 거친다(캐릭터 앱 C6).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — `AllowClearConfirmName` 근처:

바꾸기 전:
```csharp
        TMP_Text _allowNote;
        Action _onMasterChanged;
```
바꾼 뒤:
```csharp
        TMP_Text _allowNote;
        // 그 목록 [모두 지우기]의 인라인 확인 카드(캐릭터 앱 C6 — 없으면 null: 지우지 않는다)
        GameObject _allowConfirm;
        /// <summary>그 확인 카드 이름 — 하단 줄 규칙이 아는 꼴("…ConfirmCard").</summary>
        const string AllowClearConfirmName = "AllowClearConfirmCard";
        Action _onMasterChanged;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — `BuildAllowClearConfirm` 근처:

바꾸기 전:
```csharp
            Row(Loc.T("최근 실행 기록 (20건)"), Loc.T("지우기"), () => { _log?.Clear(); PaintHistory(); });
            _history = NoteText("—");
            // [모두 지우기] 앞의 확인 카드는 확인 창 단계(C6)
            Row(Loc.T("'다시 묻지 않기'로 허용한 것"), Loc.T("모두 지우기"), () => { _allow?.Clear(); PaintAllow(); });
            _allowNote = NoteText("—");
```
바꾼 뒤:
```csharp
            Row(Loc.T("최근 실행 기록 (20건)"), Loc.T("지우기"), () => { _log?.Clear(); PaintHistory(); });   // 진단용 기록 — 확인 없이(스펙 §9-3)
            _history = NoteText("—");
            // [모두 지우기]는 바로 지우지 않고 목록 아래 확인 카드를 펼친다 — 기억한 수와, 지우면 다음부터 다시 묻는다는 것(스펙 §9-2, 캐릭터 앱 C6)
            Row(Loc.T("'다시 묻지 않기'로 허용한 것"), Loc.T("모두 지우기"), OnAllowClearClicked);
            _allowNote = NoteText("—");
            BuildAllowClearConfirm();
        }

        /// <summary>
        /// 허용 목록 [모두 지우기]의 인라인 확인 카드 — 일반 탭 '설정 초기화' 확인 카드를 복제해 이 카드(자비스 탭 카드) 안, 허용 목록 줄 바로 아래에 둔다(GUI/Widgets/
        /// InlineConfirmCard — 카드의 세로 레이아웃이 줄 높이를 정하지 않아 복제본이 제 높이를 맞춘다; 기록 구역 안이라 그 구역의 고급 표지를 함께 받는다). 글은
        /// Settings/ConfirmText(수는 펼칠 때 넣는다), 확인 글자는 보통 색(지워도 다음부터 다시 물을 뿐 — 스펙 표에 빨강이 아니다). 만들지 못하면 null — 그때 [모두 지우기]는
        /// 지우지 않는다(확인 없이 지우는 배선은 만들지 않는다).
        /// </summary>
        void BuildAllowClearConfirm()
        {
            _allowConfirm = OpenMascotAI.GUI.Widgets.InlineConfirmCard.Create(OpenMascotAI.GUI.Widgets.InlineConfirmCard.FindSource(_card), _card, _card.childCount,
                AllowClearConfirmName, ConfirmText.AllowClear(0), ConfirmText.AllowClearOk, ConfirmText.Cancel,
                () => { _allow?.Clear(); PaintAllow(); }, null, danger: false);
            if (_allowConfirm == null)
                Debug.LogWarning("[JarvisTab] '다시 묻지 않기' 모두 지우기 확인 카드를 만들지 못함(일반 탭 ResetConfirmCard 결손) — [모두 지우기]는 지우지 않는다");
        }

        /// <summary>[모두 지우기] — 기억한 것이 있을 때만 그 수로 확인 카드를 펼친다(없으면 목록 줄만 다시 칠한다 — "아직 없어요").</summary>
        void OnAllowClearClicked()
        {
            int count = _allow != null ? _allow.Count : 0;
            if (count == 0) { PaintAllow(); return; }
            ShowAllowClearConfirm(count);
        }

        /// <summary>허용 모두 지우기 확인 카드를 그 수로 펼친다(보이게 스크롤) — [모두 지우기]와 무인 미리보기(-confirmpreview jarvis — 예시 수)가 부른다. 펼친 카드(없으면 null).</summary>
        public GameObject ShowAllowClearConfirm(int count)
        {
            if (_allowConfirm == null) return null;
            OpenMascotAI.GUI.Widgets.InlineConfirmCard.SetNotice(_allowConfirm, ConfirmText.AllowClear(count));
            OpenMascotAI.GUI.Widgets.InlineConfirmCard.Show(_allowConfirm);
            return _allowConfirm;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisConfirmPanel.cs` — «/// <summary>"다시 묻지 않기" 버튼 아래 범위 안내("이 동»:

바꾸기 전:
```csharp
        /// <summary>"다시 묻지 않기" 버튼 아래 범위 안내("이 동작만 기억합니다") — 기억 버튼이 보일 때만 켠다(C8).</summary>
```
바꾼 뒤:
```csharp
        /// <summary>"다시 묻지 않기" 버튼 아래 범위 안내("이 동작만 기억해요" — 캐릭터 앱 해요체, C6) — 기억 버튼이 보일 때만 켠다(C8).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisConfirmPanel.cs` — «// "이 동작만 기억합니다" — 기억 버튼 아래 작은 안내(C8). 버»:

바꾸기 전:
```csharp
            // "이 동작만 기억합니다" — 기억 버튼 아래 작은 안내(C8). 버튼 라벨을 복제해 폰트를 그대로 쓰고 버튼성은 떼어 낸다.
```
바꾼 뒤:
```csharp
            // "이 동작만 기억해요" — 기억 버튼 아래 작은 안내(C8, 해요체 — 캐릭터 앱 C6). 버튼 라벨을 복제해 폰트를 그대로 쓰고 버튼성은 떼어 낸다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisConfirmPanel.cs` — «_rememberNote.text = Loc.T("이 동작만 기억합니다"»:

바꾸기 전:
```csharp
                _rememberNote.text = Loc.T("이 동작만 기억합니다");
```
바꾼 뒤:
```csharp
                _rememberNote.text = Loc.T("이 동작만 기억해요");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/JarvisConfirmAllowTests.cs` — «// 검토(최종) 1 — rename은 경로+새 이름으로 기억한다("이 »:

바꾸기 전:
```csharp
            // 검토(최종) 1 — rename은 경로+새 이름으로 기억한다("이 동작만 기억합니다"와 맞게, 도구 전체가 아니다).
```
바꾼 뒤:
```csharp
            // 검토(최종) 1 — rename은 경로+새 이름으로 기억한다("이 동작만 기억해요"와 맞게, 도구 전체가 아니다).
```

- [ ] **Step 4: 표정·모션 창 — 확인 카드 한 장을 세 일이 함께 쓰기(만든 것 지우기·부위 삭제 앞의 확인), 버튼 최소 폭**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «Transform _content; TMP_Text _diag; Game»:

바꾸기 전:
```csharp
        Transform _content; TMP_Text _diag; GameObject _confirmCard;   // 스크롤 본문 / 진단 텍스트 / 자동 배정 확인 카드
```
바꾼 뒤:
```csharp
        Transform _content; TMP_Text _diag; GameObject _confirmCard;   // 스크롤 본문 / 진단 텍스트 / 확인 카드(다시 배정·만든 것 지우기·부위 삭제가 함께 쓴다)
        // 확인 카드(ConfirmCard/MapConfirm)의 글·확인 버튼 글자 — 펼칠 때마다 그 일의 것으로 바꾼다(ShowConfirm, 캐릭터 앱 C6). 다시 배정의 글·버튼 이름과 확인 글자의
        // 원래 색은 Bind 때 씬 글(번역된 뒤)에서 기억해 둔다. _confirmAction = 펼친 일의 [확인] 동작(한 번 — 접으면 비운다).
        TMP_Text _confirmText, _confirmOkLabel, _confirmCancelLabel; Color _confirmOkColor; string _autoMapConfirm, _autoMapOk; Action _confirmAction;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «transform.Find("Actions/AutoMapButton")?»:

바꾸기 전:
```csharp
                transform.Find("Actions/AutoMapButton")?.GetComponent<Button>()?.onClick.AddListener(ShowConfirm);
                _content.Find("ConfirmCard/MapConfirm/ConfirmOk")?.GetComponent<Button>()?.onClick.AddListener(OnAutoMap);
                _content.Find("ConfirmCard/MapConfirm/ConfirmCancel")?.GetComponent<Button>()?.onClick.AddListener(() => _confirmCard?.SetActive(false));
```
바꾼 뒤:
```csharp
                transform.Find("Actions/AutoMapButton")?.GetComponent<Button>()?.onClick.AddListener(ShowAutoMapConfirm);
                // 확인 카드 한 장을 세 일이 함께 쓴다 — [확인]은 펼칠 때 받은 일을, [취소]는 접기만(캐릭터 앱 C6)
                _content.Find("ConfirmCard/MapConfirm/ConfirmOk")?.GetComponent<Button>()?.onClick.AddListener(OnConfirmOk);
                _content.Find("ConfirmCard/MapConfirm/ConfirmCancel")?.GetComponent<Button>()?.onClick.AddListener(HideConfirm);
                BindConfirmCopy();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «_confirmCard?.SetActive(false);»:

바꾸기 전:
```csharp
            _confirmCard?.SetActive(false);
```
바꾼 뒤:
```csharp
            HideConfirm();   // 다시 채우면 펼쳐 둔 확인(과 그 일)을 접는다 — 목록이 바뀐 뒤 옛 자리의 부위를 지우지 않게
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — «// Live2DAutoSet.WriteAll/Apply)·"만든 표정·»:

바꾸기 전:
```csharp
// Live2DAutoSet.WriteAll/Apply)·"만든 표정·모션 삭제" 조각. 버튼 리스너는 본체 Bind가 건다.
// EN: Auto-generation partial of the mapping window: re-map from folder files (CharacterAutoMapper), synthesize the
//     oma_* expression/motion set (Live2DMotionCatalog + Live2DAutoSet) and delete it again. Wired from Bind.
```
바꾼 뒤:
```csharp
// Live2DAutoSet.WriteAll/Apply)·"만든 표정·모션 삭제"(확인 카드 → 지우기) 조각과 그 셋(+ 부위 삭제 — .Motions)이 함께 쓰는 확인 카드(ShowConfirm — 글·확인 버튼 이름·
// 색·할 일을 펼칠 때마다 바꾼다, 스펙 2026-10-16 character-app-ui §7·§9-2, 캐릭터 앱 C6). 버튼 리스너는 본체 Bind가 건다.
// EN: Auto-generation partial of the mapping window: re-map from folder files (CharacterAutoMapper), synthesize the
//     oma_* expression/motion set (Live2DMotionCatalog + Live2DAutoSet) and delete it again (after a confirmation), plus the one
//     confirm card the re-map, delete and part-delete actions share. Wired from Bind.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — `ShowConfirm` 근처:

바꾸기 전:
```csharp
        /// <summary>확인 카드는 스크롤 본문의 맨 아래 카드다 — 켜고 나서 본문을 바닥까지 내려 보이게 한다.</summary>
        void ShowConfirm()
        {
            if (_confirmCard == null) return;
            _confirmCard.SetActive(true);
            var sr = transform.Find("Body")?.GetComponent<ScrollRect>();
            if (sr != null) { Canvas.ForceUpdateCanvases(); sr.verticalNormalizedPosition = 0f; }
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 확인 카드를 그 일의 글·확인 버튼 이름으로 펼치고 본문을 바닥까지 내려 보이게 한다(카드는 스크롤 본문의 맨 아래 카드). danger면 확인 글자를 위험색으로(지우기·삭제
        /// — 공통 설계 §6-2), 아니면 원래 색. onOk는 [확인]을 누를 때 한 번(null이면 카드만 접는다 — 무인 미리보기). 카드가 없으면 아무것도 하지 않는다.
        /// </summary>
        void ShowConfirm(string text, string okLabel, bool danger, Action onOk)
        {
            if (_confirmCard == null) return;
            if (_confirmText != null) _confirmText.text = text;
            if (_confirmOkLabel != null)
            {
                _confirmOkLabel.text = okLabel;
                _confirmOkLabel.color = danger ? OpenMascotAI.Layout.UiTheme.Danger : _confirmOkColor;
            }
            _confirmAction = onOk;
            _confirmCard.SetActive(true);
            KeepButtonWidth(_confirmOkLabel);       // 켠 뒤에 잰다 — 한 번도 켜진 적 없는 라벨은 TMP가 깨어나지 않아 폭이 0으로 재어진다
            KeepButtonWidth(_confirmCancelLabel);
            RebuildLayout();   // 글 줄 수가 일마다 다르다 — 카드 높이를 먼저 맞추고 내린다
            var sr = transform.Find("Body")?.GetComponent<ScrollRect>();
            if (sr != null) { Canvas.ForceUpdateCanvases(); sr.verticalNormalizedPosition = 0f; }
        }

        /// <summary>
        /// 확인 카드 버튼의 최소 폭을 라벨 폭에 맞춘다 — 글(남는 폭을 받는다, 한 줄 폭이 매우 크다)과 한 줄에 놓여 줄의 가로 배치가 모자란 폭을 최소 폭까지 줄이는데
        /// 씬의 버튼은 최소 폭이 없어, 서너 줄인 지우기 확인 옆에서 영어 'Delete'·'Cancel'이 'D…'로 잘렸다(C5·C6 실빌드). 이제 글이 남는 폭에서 더 감긴다.
        /// 라벨이 켜진 뒤에 부른다(꺼진 채 한 번도 켜진 적 없는 TMP는 폭을 0으로 잰다).
        /// </summary>
        static void KeepButtonWidth(TMP_Text label)
        {
            var button = label != null ? label.transform.parent : null;   // 라벨은 버튼 바로 아래(베이커 NewButton)
            if (button == null || !button.TryGetComponent(out LayoutElement le)) return;
            le.minWidth = Mathf.Ceil(label.GetPreferredValues(label.text).x) + 28f;   // 좌우 14씩 — 라벨은 버튼에 꽉 차고(씬) 넘치면 말줄임이라 여백을 둔다
        }

        /// <summary>[폴더 파일로 자동 배정] — 확인 카드를 씬의 글·버튼 이름 그대로(Bind 때 기억한 것) 펼친다. [다시 배정]이 OnAutoMap.</summary>
        void ShowAutoMapConfirm() => ShowConfirm(_autoMapConfirm ?? "", _autoMapOk ?? "", false, OnAutoMap);

        /// <summary>확인 카드 [확인] — 펼칠 때 받은 일을 한 번 하고(카드는 먼저 접는다) 비운다.</summary>
        void OnConfirmOk()
        {
            var run = _confirmAction;
            HideConfirm();
            run?.Invoke();
        }

        /// <summary>확인 카드를 접고 펼친 일을 비운다([취소]·다시 채우기·무인 미리보기 다음).</summary>
        public void HideConfirm()
        {
            _confirmAction = null;
            if (_confirmCard != null) _confirmCard.SetActive(false);
        }

        /// <summary>
        /// 확인 카드의 글·확인 버튼 글자를 찾아 다시 배정의 씬 글(번역된 뒤 — SceneLocalizer는 Bind보다 먼저 돈다)과 확인 글자 색을 기억하고(Bind 1회), 긴 글이 잘리지
        /// 않게 줄 높이가 글을 따르게 한다 — 씬의 줄은 높이 40·글 32 고정(넘치면 말줄임)이라 서너 줄인 지우기 확인 글이 잘린다(최소 높이는 그대로 둔다).
        /// </summary>
        void BindConfirmCopy()
        {
            var row = _content.Find("ConfirmCard/MapConfirm");
            _confirmText = row != null ? row.Find("ConfirmText")?.GetComponent<TMP_Text>() : null;
            var ok = row != null ? row.Find("ConfirmOk") : null;
            _confirmOkLabel = ok != null ? ok.GetComponentInChildren<TMP_Text>(true) : null;
            var cancel = row != null ? row.Find("ConfirmCancel") : null;
            _confirmCancelLabel = cancel != null ? cancel.GetComponentInChildren<TMP_Text>(true) : null;
            if (_confirmText != null) _autoMapConfirm = _confirmText.text;
            if (_confirmOkLabel != null) { _autoMapOk = _confirmOkLabel.text; _confirmOkColor = _confirmOkLabel.color; }
            if (row != null && row.TryGetComponent(out LayoutElement rowLe) && rowLe.preferredHeight > 0f)
            { rowLe.minHeight = Mathf.Max(rowLe.minHeight, rowLe.preferredHeight); rowLe.preferredHeight = -1f; }
            if (_confirmText != null)
            {
                if (_confirmText.TryGetComponent(out LayoutElement textLe) && textLe.preferredHeight > 0f)
                { textLe.minHeight = Mathf.Max(textLe.minHeight, textLe.preferredHeight); textLe.preferredHeight = -1f; }
                _confirmText.overflowMode = TextOverflowModes.Overflow;
            }
            if (_confirmText == null || _confirmOkLabel == null) Debug.LogError("[CharacterMapping] 확인 카드 글·확인 버튼 없음(ConfirmCard/MapConfirm) — 베이커 미실행?");
        }

        /// <summary>
        /// [만든 표정·모션 삭제] — 지울 파일 수(버튼을 누른 시점의 캐릭터 폴더의 자동 생성 oma_ 파일)를 말하는 확인 카드를 펼친다([지우기](빨강)가 OnDeleteGenerated,
        /// 스펙 §9-2 — 전에는 확인 없이 바로 지웠다).
        /// </summary>
        void ShowDeleteGeneratedConfirm()
        {
            if (C == null || M == null || M.Kind == CharacterKind.Vrm) return;
            int count = CharacterLibrary.RelativeFiles(C.Entry.Dir).Count(Live2DAutoSet.IsOwnFile);
            ShowConfirm(OpenMascotAI.Settings.ConfirmText.GeneratedDelete(count), OpenMascotAI.Settings.ConfirmText.GeneratedDeleteOk, true, OnDeleteGenerated);
        }

        /// <summary>
        /// 무인 미리보기(-confirmpreview mapdelete·mapgroup, 캐릭터 앱 C6) — 실제 버튼과 같은 확인 카드를 펼치되 [확인]은 카드만 접는다(아무것도 지우지 않는다). 만든 파일·
        /// 부위가 없으면 예시 수(자동 생성 한 벌 — 표정 4·대기 11·터치 6·반응 4·민감 6·머리 2 = 33)·이름([그룹 추가]의 첫 이름)으로 보인다. 펼친 카드(없으면 null).
        /// </summary>
        public RectTransform PreviewConfirm(bool groupDelete)
        {
            if (_confirmCard == null) return null;
            if (groupDelete)
            {
                string name = M != null && M.partGroups != null && M.partGroups.Length > 0 ? M.partGroups[0].name : Loc.F("그룹 {0}", 1);
                ShowConfirm(OpenMascotAI.Settings.ConfirmText.GroupDelete(name), OpenMascotAI.Settings.ConfirmText.GroupDeleteOk, true, null);
            }
            else
            {
                int count = C != null ? CharacterLibrary.RelativeFiles(C.Entry.Dir).Count(Live2DAutoSet.IsOwnFile) : 0;
                ShowConfirm(OpenMascotAI.Settings.ConfirmText.GeneratedDelete(count > 0 ? count : 33), OpenMascotAI.Settings.ConfirmText.GeneratedDeleteOk, true, null);
            }
            return _confirmCard.transform as RectTransform;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — `OnGenerateButton` 근처:

바꾸기 전:
```csharp
        /// <summary>같은 버튼이 상태에 따라 만들기/삭제를 한다 — 라벨은 Populate의 RefreshActionLabels가 맞춘다.</summary>
        void OnGenerateButton() { if (_ownFilesPresent) OnDeleteGenerated(); else OnGenerate(); }

        /// <summary>
        /// 만든 표정·모션 삭제(2026-08-22) — 캐릭터 폴더의 oma_* 파일만 지우고(원작자 파일은 그대로) 매니페스트의 oma_ 연결을 풀어
        /// 만들기를 다시 시험할 수 있게 한다. 파일은 한 번 더 만들면 복원되므로 확인 카드 없이 바로 지운다.
```
바꾼 뒤:
```csharp
        /// <summary>같은 버튼이 상태에 따라 만들기/삭제를 한다 — 삭제는 확인 카드를 거친다(캐릭터 앱 C6). 라벨은 Populate의 RefreshActionLabels가 맞춘다.</summary>
        void OnGenerateButton() { if (_ownFilesPresent) ShowDeleteGeneratedConfirm(); else OnGenerate(); }

        /// <summary>
        /// 만든 표정·모션 삭제(2026-08-22) — 캐릭터 폴더의 oma_* 파일만 지우고(원작자 파일은 그대로) 매니페스트의 oma_ 연결을 풀어
        /// 만들기를 다시 시험할 수 있게 한다. 직접 고른 켜고 끄기도 처음으로 돌아가므로 확인 카드의 [지우기]에서만 부른다(스펙 §9-2, 캐릭터 앱 C6 — 전에는 확인 없이 지웠다).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — «var l = M.partGroups.ToList(); l.RemoveA»:

바꾸기 전:
```csharp
                    var l = M.partGroups.ToList(); l.RemoveAt(index); M.partGroups = l.ToArray(); SaveManifest(); Populate();
```
바꾼 뒤:
```csharp
                    // 바로 지우지 않고 확인 카드로 — 그 부위 이름과 함께 사라지는 터치 반응을 말한다(스펙 2026-10-16 character-app-ui §9-2, 캐릭터 앱 C6)
                    ShowConfirm(OpenMascotAI.Settings.ConfirmText.GroupDelete(M.partGroups[index].name), OpenMascotAI.Settings.ConfirmText.GroupDeleteOk, true,
                        () => RemoveGroup(index));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — `RemoveGroup` 근처:

바꾸기 전:
```csharp
                    RebuildLayout();
                });
            }
        }

        /// <summary>[그룹 추가] — "그룹 n" 이름의 빈 그룹을 덧붙여 저장하고 창을 다시 채운다.</summary>
```
바꾼 뒤:
```csharp
                    RebuildLayout();
                });
            }
        }

        /// <summary>확인 카드 [삭제] — index번째 부위를 지워 저장하고 창을 다시 채운다(범위 밖이면 아무것도 하지 않는다 — 목록이 바뀌면 다시 채우기가 카드를 접는다).</summary>
        void RemoveGroup(int index)
        {
            if (M == null || index < 0 || index >= M.partGroups.Length) return;
            var l = M.partGroups.ToList(); l.RemoveAt(index); M.partGroups = l.ToArray(); SaveManifest(); Populate();
        }

        /// <summary>[그룹 추가] — "그룹 n" 이름의 빈 그룹을 덧붙여 저장하고 창을 다시 채운다.</summary>
```

- [ ] **Step 5: 새 대화 확인 빼기, 전체 삭제 실패 줄, 팝업 제목과 ✕**

트레이·우클릭 '새 대화 시작' — 확인 없이:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs` — «/// - 잠금: LockController.OnLockDimmer (잠»:

바꾸기 전:
```csharp
        /// - 잠금: LockController.OnLockDimmer (잠금 실행/부팅 잠금 메뉴 팝업)
        /// - 가이드/About: InstructionController.OnInstruction / OnInstructionAboutMe
        /// - 비밀번호: LockController.OnLockPasswordChange
        ///   (팝업 3종은 Dimmers째 TotalCanvas 직계라 설정 창 선행 없이 단독 표시된다)
        /// - 설정 초기화: ProgramRebooter.AlertDisplayReset (AlartDimmerReset 확인 팝업)
        /// - 가운데로 불러오기: CharacterDragController.ResetPlacement (스케일 유지)
        /// - 위치·크기 초기화: 로그창 말풍선 우클릭과 같은 델리게이트(배율 1 + 중앙, C12)
        /// - 새 대화 시작: 확인 카드(NewConversationPrompt) → ServerClient.RequestNewConversation(F3)
```
바꾼 뒤:
```csharp
        /// - 잠금·도움말·정보·업데이트: 설정 창의 그 탭을 연다(OpenTab → SettingController.OpenAtTabRevealing — 열려 있으면 탭만 바꾼다, 잠겨 있으면 무동작)
        /// - 비밀번호·설정 초기화: 그 카드가 든 탭을 열고 카드가 보이게 스크롤한다(잠금 탭 '비밀번호 바꾸기'·일반 탭 맨 아래 '설정 초기화' 카드 —
        ///   OpenAtTabRevealing → Widgets.InlineConfirmCard.Reveal). 트레이는 옛 팝업(잠금 메뉴·가이드·About me·비밀번호 변경·초기화 확인)을 열지 않는다
        ///   (2026-10 탭 재구성 — 초기화·잠금 알림 팝업을 여는 죽은 길은 캐릭터 앱 C6에서 지웠다, C4cd 검토 후속 M3)
        /// - 가운데로 불러오기: CharacterDragController.ResetPlacement (스케일 유지)
        /// - 위치·크기 초기화: 로그창 말풍선 우클릭과 같은 델리게이트(배율 1 + 중앙, C12)
        /// - 새 대화 시작: 확인 없이 ServerClient.RequestNewConversation(F3 — 캐릭터 앱 C6, 스펙 2026-10-16 character-app-ui §9-4)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs` — «/// 새 대화 시작(F3) — 미연결이면 바로 안내하고, 응답을 기다리»:

바꾸기 전:
```csharp
        /// 새 대화 시작(F3) — 미연결이면 바로 안내하고, 응답을 기다리는 요청이 있으면 그렇다고 알린 뒤, 확인 카드("지금 대화는 목록에 남고 새 대화를 시작해요…")를
        /// 띄운다. 확인하면 new_conversation을 보내 새 세션을 열고(이전 대화는 로그 창 왼쪽 목록에 남는다), 결과(시작됨·이미 새 대화·실패·시간 초과·늦음·미연결 — 늦음·시간 초과 뒤
        /// 실제 결과가 오면 그것도)는 말풍선 안내로(말하는 중이면 끝난 뒤), 시작됐으면 열린 로그창(오른쪽 로그·왼쪽 대화 목록)을 다시 읽는다. 카드가 없으면(베이커 미실행)
        /// 확인 없이 진행하지 않는다.
```
바꾼 뒤:
```csharp
        /// 새 대화 시작(F3) — 미연결이면 바로 안내하고, 응답을 기다리는 요청이 있으면 그렇다고 알린 뒤, 확인 없이 new_conversation을 보내 새 세션을 연다(이전 대화는
        /// 대화 기록 창 왼쪽 목록에 남아 지워지는 것이 없다 — 대화 기록 창 "+ 새 대화"와 같은 동작, 스펙 2026-10-16 character-app-ui §9-4·2026-10-13 사용자 결정, 캐릭터 앱 C6).
        /// 결과(시작됨 — 이전 대화가 어디 있는지까지·이미 새 대화·실패·시간 초과·늦음·미연결 — 늦음·시간 초과 뒤 실제 결과가 오면 그것도)는 말풍선 안내로(말하는 중이면
        /// 끝난 뒤), 시작됐으면 열린 대화 기록 창(오른쪽 대화·왼쪽 대화 목록)을 다시 읽는다. 옛 확인 카드(Dimmers/NewConversationAlert)는 씬에 남아 쓰지 않는다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs` — «bool shown = NewConversationPrompt.Show(»:

바꾸기 전:
```csharp
            bool shown = NewConversationPrompt.Show(() =>
            {
                bool sent = server.RequestNewConversation(outcome =>
                {
                    queue.EnqueueRepeatable(OpenMascotAI.Server.Protocol.NewConversationRequest.Notice(outcome));
                    if (outcome == OpenMascotAI.Server.Protocol.NewConversationOutcome.Started && gm != null && gm.LogController != null)
                        gm.LogController.ReloadIfOpen();
                });
                if (!sent) queue.EnqueueRepeatable(OpenMascotAI.Server.Protocol.NewConversationRequest.AlreadyPendingNotice);
            });
            if (!shown) Debug.LogError("[UiBootstrap] 새 대화 시작 확인 카드(Dimmers/" + NewConversationPrompt.PopupName + ") 미발견 — ServerFeatureUiBaker 재실행 필요");
```
바꾼 뒤:
```csharp
            bool sent = server.RequestNewConversation(outcome =>
            {
                queue.EnqueueRepeatable(OpenMascotAI.Server.Protocol.NewConversationRequest.Notice(outcome));
                if (outcome == OpenMascotAI.Server.Protocol.NewConversationOutcome.Started && gm != null && gm.LogController != null)
                    gm.LogController.ReloadIfOpen();
            });
            if (!sent) queue.EnqueueRepeatable(OpenMascotAI.Server.Protocol.NewConversationRequest.AlreadyPendingNotice);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/NewConversationPrompt.cs` — `NewConversationPrompt` 근처:

바꾸기 전:
```csharp
// "새 대화 시작"(보고서 F3) 확인 카드(Dimmers/NewConversationAlert, Editor/ServerFeatureUiBaker가 굽는다)의 정적 배선 — 트레이·캐릭터 우클릭 메뉴가
// Show(onOk)로 띄우고, [새 대화 시작]을 누르면 카드를 닫은 뒤 onOk를 한 번 부른다. [취소]·✕·Esc는 아무것도 하지 않고 닫는다
// (✕는 부트스트랩 WirePopupCloses, Esc는 EscapeKeyRouter가 그 ✕를 누른다). 문구는 베이커가 Server.Protocol.NewConversationRequest 상수로 굽고
// 씬 번역기(SceneLocalizer)가 번역한다. UiRuntimeBootstrap.Windows가 부팅 때 Wire(dimmers)를 부른다. 메인 스레드 전용.
// EN: Static wiring for the baked "start a new conversation" confirm card under Dimmers. Show(onOk) opens it; the confirm button
//     closes it and runs onOk once, cancel/✕/Esc just close. Wired once at boot by UiRuntimeBootstrap.Windows.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>새 대화 시작 확인 카드(베이크) — 확인 버튼 배선과 표시.</summary>
    public static class NewConversationPrompt
    {
        /// <summary>Dimmers 아래 카드 오브젝트 이름(베이커와 합의).</summary>
        public const string PopupName = "NewConversationAlert";
        /// <summary>카드 안 확인·취소 버튼 경로(AlartDimmer 프리팹 구조).</summary>
        public const string OkPath = "Alert/Bottom/ok", CancelPath = "Alert/Bottom/cancel";

        static Transform s_dimmers;      // Wire가 받은 Dimmers 루트 — 카드는 매번 여기서 다시 찾는다(씬 재로드 대비)
        static Transform s_wiredPopup;   // 리스너를 건 카드 인스턴스 — 씬이 다시 로드되면 새 인스턴스에 다시 건다
        static Action s_onOk;            // 지금 떠 있는 카드의 확인 동작(한 번만)

        /// <summary>Dimmers 루트를 기억하고 카드의 확인·취소 버튼을 건다. 같은 카드 인스턴스에는 한 번만 건다(재호출 안전).</summary>
        public static void Wire(Transform dimmers)
        {
            s_dimmers = dimmers;
            var popup = Popup();
            if (popup == null) { Debug.LogWarning("[NewConversationPrompt] Dimmers/" + PopupName + " 미발견 — ServerFeatureUiBaker 미실행?"); return; }
            if (popup == s_wiredPopup) return;
            var ok = popup.Find(OkPath)?.GetComponent<Button>();
            var cancel = popup.Find(CancelPath)?.GetComponent<Button>();
            if (ok == null || cancel == null) { Debug.LogError("[NewConversationPrompt] 확인·취소 버튼 미발견 — 카드 구조가 다르다"); return; }
            var popupGo = popup.gameObject;
            ok.onClick.AddListener(() =>
            {
                popupGo.SetActive(false);
                var run = s_onOk;
                s_onOk = null;
                run?.Invoke();
            });
            cancel.onClick.AddListener(() =>
            {
                popupGo.SetActive(false);
                s_onOk = null;
            });
            s_wiredPopup = popup;
        }

        /// <summary>카드를 맨 위에 띄운다 — 확인을 누르면 onOk. 카드가 없거나 배선되지 않았으면(베이커 미실행) 띄우지 않고 false
        /// (확인 없이 진행하지 않는다). 이미 떠 있으면 확인 동작만 바꾼다.</summary>
        public static bool Show(Action onOk)
        {
            var popup = Popup();
            if (popup == null || popup != s_wiredPopup) return false;
            s_onOk = onOk;
            popup.gameObject.SetActive(true);
            popup.SetAsLastSibling();
            return true;
        }

        /// <summary>Dimmers 아래 카드 Transform. Wire 전이거나 오브젝트가 없으면 null.</summary>
        static Transform Popup() => s_dimmers != null ? s_dimmers.Find(PopupName) : null;
```
바꾼 뒤:
```csharp
// "새 대화 시작"(보고서 F3) 확인 카드(Dimmers/NewConversationAlert, Editor/ServerFeatureUiBaker가 굽는다)의 이름 — 트레이·캐릭터 우클릭 '새 대화 시작'은 확인 없이 바로
// 시작해(스펙 2026-10-16 character-app-ui §9-4, 2026-10-13 사용자 결정 — 이전 대화는 대화 기록 창 왼쪽 목록에 남는다, 캐릭터 앱 C6) 이 카드를 쓰지 않는다. 카드는 씬에
// 남고(지우려면 베이크가 필요하다), 옛 베이커(ServerFeatureUiBaker·NewConversationCardBaker — 재실행 금지)가 아래 이름으로 그 카드를 찾아 대조한다. ✕·클릭스루는
// 다른 팝업처럼 UiRuntimeBootstrap.WirePopupCloses가 건다.
// EN: Names of the baked "start a new conversation" card under Dimmers — unused since the tray starts a new conversation without
//     asking; kept for the old bakers that look the card up.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>새 대화 시작 확인 카드(베이크 — 쓰지 않는다)의 오브젝트 이름·버튼 경로.</summary>
    public static class NewConversationPrompt
    {
        /// <summary>Dimmers 아래 카드 오브젝트 이름(베이커와 합의).</summary>
        public const string PopupName = "NewConversationAlert";
        /// <summary>카드 안 확인·취소 버튼 경로(AlartDimmer 프리팹 구조).</summary>
        public const string OkPath = "Alert/Bottom/ok", CancelPath = "Alert/Bottom/cancel";
```

대화 기록 창 [전체 삭제] 실패 줄:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Deletion.cs` — «// 실제 삭제는 LogRpcClient가 서버에 보내고, UI 제거는 »:

바꾸기 전:
```csharp
// 실제 삭제는 LogRpcClient가 서버에 보내고, UI 제거는 ok 콜백(메인 스레드)에서 한다.
// EN: Deletion partial of LogController — the per-entry delete and "delete all" share one confirmation card (C5) whose answer
//     is routed through LogDeletePrompt, plus a session delete mode (2026-10-08); all texts warn that extracted memories are
//     deleted too. Server RPC first, UI removal only on the ok callback.
```
바꾼 뒤:
```csharp
// 실제 삭제는 LogRpcClient가 서버에 보내고, UI 제거는 ok 콜백(메인 스레드)에서 한다. 전체 삭제가 실패하면 말풍선 대사(그대로)에 더해 창 안 맨 아래에 이유 후보와
// 할 일을 적은 한 줄을 보인다(ShowDeleteAllFailedNotice — 글은 Layout/LogDeletePrompt.AllFailedLine, 스펙 2026-10-16 character-app-ui §5-2·§9-4, 캐릭터 앱 C6).
// EN: Deletion partial of LogController — the per-entry delete and "delete all" share one confirmation card (C5) whose answer
//     is routed through LogDeletePrompt, plus a session delete mode (2026-10-08); all texts warn that extracted memories are
//     deleted too. Server RPC first, UI removal only on the ok callback; a failed "delete all" also leaves an in-window line.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Deletion.cs` — `ShowDeleteAllFailedNotice` 근처:

바꾸기 전:
```csharp
                    _actionManager.ErrorCharacterAction(1004, false);
                }
            });
```
바꾼 뒤:
```csharp
                    _actionManager.ErrorCharacterAction(1004, false);   // 말풍선 대사는 그대로(공통 설계 §10)
                    ShowDeleteAllFailedNotice();
                }
            });
        }

        /// <summary>전체 삭제 실패 한 줄(창 안 맨 아래 — ChatRowBuilder.BuildHint 꼴). DeleteAllprefabs가 함께 지운다.</summary>
        private GameObject _deleteFailedNotice;

        /// <summary>
        /// 대화 기록 창 [전체 삭제]가 실패했을 때 창 안 맨 아래에 이유 후보와 할 일을 적은 한 줄을 보인다(스펙 §5-2·§9-4 — 서버 응답에는 ok만 있어 이유를 모른다; 사유 코드는
        /// 2단계). 경고 색, 두세 줄로 감겨도 잘리지 않게 높이는 글을 따른다(최소 48px — 빈 화면 안내와 같다). 다시 실패하면 새로 쓰고, 목록을 다시 읽으면
        /// (LoadFromServer → DeleteAllprefabs) 사라진다. 무인 미리보기(-confirmpreview logfail)도 부른다 — 만든 줄을 돌려준다(대화 목록이 없으면 null): 대화 목록은
        /// 사용자 데이터 표지라 글 쏟기가 건너뛰므로 미리보기가 이 줄의 글을 따로 모은다.
        /// </summary>
        public GameObject ShowDeleteAllFailedNotice()
        {
            if (_deleteFailedNotice != null)
            {
                Destroy(_deleteFailedNotice);
                _deleteFailedNotice = null;
            }
            if (chatContainer == null) return null;
            _deleteFailedNotice = ChatRowBuilder.BuildHint(chatContainer, LogDeletePrompt.AllFailedLine(OpenMascotAI.Intro.PanelScreens.Data), ChatFont());
            _deleteFailedNotice.name = "DeleteFailedNotice";
            if (_deleteFailedNotice.TryGetComponent(out UnityEngine.UI.LayoutElement le)) { le.minHeight = 48f; le.preferredHeight = -1f; }
            if (_deleteFailedNotice.TryGetComponent(out TMP_Text text)) text.color = UiTheme.Warning;
            _deleteFailedNotice.transform.SetAsLastSibling();
            PinScrollToBottom();
            return _deleteFailedNotice;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Deletion.cs` — «_truncatedNotice = null;   // "최근 N건만 표시»:

바꾸기 전:
```csharp
            _truncatedNotice = null;   // "최근 N건만 표시" 안내도 마찬가지
            _windowMarker = null;      // 대화 경계선도 마찬가지(C12)
```
바꾼 뒤:
```csharp
            _truncatedNotice = null;   // "최근 N건만 표시" 안내도 마찬가지
            _deleteFailedNotice = null;   // 전체 삭제 실패 한 줄도 마찬가지(캐릭터 앱 C6)
            _windowMarker = null;      // 대화 경계선도 마찬가지(C12)
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DialogHeadInset.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/DialogHeadInset.cs
// 팝업(알림·확인 카드) 머리 제목이 오른쪽 위 ✕(Alert/DialogClose)에 닿지 않게 하는 런타임 손질(캐릭터 앱 C6 — C4a가 넘긴 것: 영어 실패 알림 제목 "Import character"가
// ✕에 붙어 보였다, 2026-10-17 캡처). 머리 글 칸의 좌우를 ✕ 자리만큼 똑같이 비워 가운데 정렬은 그대로 두고, 그래도 긴 제목(영어 'Auto-assign from folder files' 등)은
// 머리 칸 안에서 두 줄로 감기며 글자를 줄인다(자동 크기 — 가장 작게 UiTheme.FontCaption, 가장 크게 원래 크기). 씬은 고치지 않는다(팝업 프리팹·옛 베이커 재실행 없음).
// 부르는 곳: UiRuntimeBootstrap.Windows(팝업 ✕ 배선 직후 한 번 — 캔버스 아래 'Alert/DialogClose'가 있는 팝업 전부). 그 뒤에 팝업을 복제해 만드는 카드(자비스 확인 패널·
// 언어 바꾸기 카드)는 복제할 때 이 손질을 물려받는다.
// EN: Keeps popup titles clear of the top-right close button — equal side insets on the title text, and long titles wrap and shrink to fit.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using TMPro;
using UnityEngine;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>팝업 머리 제목의 좌우 여백·자동 크기(런타임, 멱등).</summary>
    public static class DialogHeadInset
    {
        /// <summary>✕와 제목 사이 틈(px).</summary>
        const float Gap = 6f;

        /// <summary>root 아래(비활성 포함) 'Alert/DialogClose'가 있는 팝업마다 머리 제목을 손질한다. 손질한 팝업 수를 돌려준다.</summary>
        public static int ApplyAll(Transform root)
        {
            if (root == null) return 0;
            int n = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == "DialogClose" && t.parent != null && t.parent.name == "Alert" && Apply(t.parent)) n++;
            return n;
        }

        /// <summary>
        /// 판(Alert) 하나 — 머리 글(Head/Text (TMP))의 좌우 여백을 ✕의 폭 + 판 오른쪽에서 떨어진 거리 + 틈으로 똑같이 두고(가운데 정렬 유지), 머리 칸에 다 들어가지 않으면
        /// 감기며 글자를 줄인다(가장 크게 = 원래 크기 — 이미 자동 크기면 그 최대). 머리 글이나 ✕가 없으면 false. 다시 불러도 같은 값이다(멱등).
        /// </summary>
        public static bool Apply(Transform alert)
        {
            var close = alert != null ? alert.Find("DialogClose") as RectTransform : null;
            var head = alert != null ? alert.Find("Head/Text (TMP)")?.GetComponent<TMP_Text>() : null;
            if (close == null || head == null) return false;
            float side = close.rect.width + Mathf.Abs(close.anchoredPosition.x) + Gap;
            head.margin = new Vector4(side, head.margin.y, side, head.margin.w);
            if (!head.enableAutoSizing) head.fontSizeMax = head.fontSize;
            head.fontSizeMin = Mathf.Min(UiTheme.FontCaption, head.fontSizeMax);
            head.enableAutoSizing = true;
            head.textWrappingMode = TextWrappingModes.Normal;
            return true;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DialogHeadInset.cs.meta`

```text
fileFormatVersion: 2
guid: 4fac2469a65b4430a06a0071d5f6dae4
```

부트스트랩 — 새 대화 카드 배선을 지우고 팝업 머리 손질(로그 한 줄 "[UiBootstrap] 팝업 머리 ✕ 여백 N곳" — 지금 씬은 10곳):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs` — «// 새 대화 시작 확인 카드(F3) — ✕·클릭스루 등록은 위 Wire»:

바꾸기 전:
```csharp
            // 새 대화 시작 확인 카드(F3) — ✕·클릭스루 등록은 위 WirePopupCloses가(Dimmers 자식 전부), 확인·취소는 여기서.
            OpenMascotAI.GUI.Widgets.NewConversationPrompt.Wire(ctx.Dimmers);
```
바꾼 뒤:
```csharp
            // 새 대화 시작 확인 카드(F3)는 쓰지 않는다 — 트레이 '새 대화 시작'은 확인 없이 바로(스펙 2026-10-16 character-app-ui §9-4, 캐릭터 앱 C6). 카드는 씬에 남는다.
            // 팝업 머리 제목이 오른쪽 위 ✕에 닿지 않게 좌우를 비우고 긴 제목은 한 줄 안에서 줄인다(영어 'Import character'가 ✕에 붙어 보였다 — 캐릭터 앱 C6). 설정 창
            // 닫기 확인 카드·대화 기록 창 삭제 확인 카드도 같은 꼴이라 함께 — 그 카드를 복제하는 언어 바꾸기 카드와 CharacterAlert를 복제하는 자비스 확인 패널은 이보다 뒤에
            // 만들어 손질을 물려받는다.
            int insets = OpenMascotAI.GUI.Widgets.DialogHeadInset.ApplyAll(ctx.CanvasRect);
            Debug.Log("[UiBootstrap] 팝업 머리 ✕ 여백 " + insets + "곳");
```

옛 초기화·잠금 알림 팝업을 여는 죽은 길 지우기(C4cd 검토 후속 M3 — 직렬화 칸과 닫는 길은 남긴다):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/PowerController.cs` — «// 시스템 메뉴(종료·재시작·초기화)의 버튼 → 확인 팝업 배선. 씬 »:

바꾸기 전:
```csharp
// 시스템 메뉴(종료·재시작·초기화)의 버튼 → 확인 팝업 배선. 씬 MonoBehaviour(Windows/PowerController GO)로 코드 참조 없이
// 씬 UnityEvent가 Turn*Menu를 직접 부르며, 실제 동작은 ProgramShutdown/ProgramRebooter의 Alert 팝업이 맡는다.
// EN: Wires the system menu buttons (shutdown / restart / reset) to their confirmation popups on
//     ProgramShutdown and ProgramRebooter; invoked directly by scene UnityEvents.
```
바꾼 뒤:
```csharp
// 시스템 메뉴(종료·재시작)의 버튼 → 확인 팝업 배선. 씬 MonoBehaviour(Windows/PowerController GO)로 코드 참조 없이
// 씬 UnityEvent가 Turn*Menu를 직접 부르며, 실제 동작은 ProgramShutdown/ProgramRebooter의 Alert 팝업이 맡는다. 초기화 팝업을 여는 TurnResetMenu는
// 지웠다(C4cd 검토 후속 M3, 캐릭터 앱 C6 — 설정 초기화는 설정 창 '일반' 탭의 인라인 확인 카드).
// EN: Wires the system menu buttons (shutdown / restart) to their confirmation popups on ProgramShutdown and ProgramRebooter;
//     invoked directly by scene UnityEvents. The reset popup opener was removed (settings reset is an inline card now).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/PowerController.cs` — «/// 시스템 종료, 재시작, 초기화 등 전원 관련 메뉴를 제어하는 컨트»:

바꾸기 전:
```csharp
    /// 시스템 종료, 재시작, 초기화 등 전원 관련 메뉴를 제어하는 컨트롤러입니다.
```
바꾼 뒤:
```csharp
    /// 시스템 종료, 재시작 등 전원 관련 메뉴를 제어하는 컨트롤러입니다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/PowerController.cs` — `TurnResetMenu` 근처:

바꾸기 전:
```csharp
        /// <summary>
        /// 프로그램 설정 초기화 확인 팝업을 띄웁니다.
        /// </summary>
        public void TurnResetMenu()
        {
            _programRebooter.AlertDisplayReset();
            OffSystemMenu();
        }
```
바꾼 뒤:
```csharp
        // 설정 초기화 확인 팝업을 띄우던 TurnResetMenu는 지웠다(C4cd 검토 후속 M3, 캐릭터 앱 C6) — 씬·프리팹·코드 어디서도 부르지 않았고, 설정 초기화는 설정 창
        // '일반' 탭 맨 아래 인라인 확인 카드(트레이 '설정 초기화'는 그 카드로 연다)가 맡는다. 옛 팝업(AlartDimmerReset)은 씬에 남아 쓰지 않는다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/Process/ProgramRebooter.cs` — «/// <summary>초기화 확인 팝업.</summary>»:

바꾸기 전:
```csharp
        /// <summary>초기화 확인 팝업.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 옛 초기화 확인 팝업(AlartDimmerReset) — 여는 길은 없앴다(C4cd 검토 후속 M3, 캐릭터 앱 C6: 설정 초기화는 설정 창 '일반' 탭의 인라인 확인 카드).
        /// 씬이 이 칸과 닫는 길(OffAlertDisplay — 씬 onClick)을 참조하므로 칸은 남긴다.
        /// </summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/Process/ProgramRebooter.cs` — `AlertDisplayReset` 근처:

바꾸기 전:
```csharp
        /// 초기화 확인 팝업을 표시합니다.
        /// </summary>
        public void AlertDisplayReset()
        {
            if (resetAlert != null)
                resetAlert.SetActive(true);
        }

        /// <summary>
        /// 모든 알림 팝업을 닫습니다.
```
바꾼 뒤:
```csharp
        /// 모든 알림 팝업을 닫습니다(씬 onClick이 부른다 — 옛 초기화 팝업을 여는 AlertDisplayReset은 지웠다, C4cd 검토 후속 M3).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/LockController.Panels.cs` — `OnLockAlertDimmer` 근처:

바꾸기 전:
```csharp
        /// <summary>
        /// 잠금 알림 디머를 활성화합니다.
        /// </summary>
        public void OnLockAlertDimmer()
        {
            OffLockDimmer();
            SetActiveSafe(lockAlertDimmer, true);
        }
```
바꾼 뒤:
```csharp
        // 잠금 알림 디머(옛 잠금 확인 팝업 AlartDimmerLock)를 여는 OnLockAlertDimmer는 지웠다(C4cd 검토 후속 M3, 캐릭터 앱 C6) — 씬·프리팹·코드 어디서도
        // 부르지 않았고, 잠그기 확인은 설정 창 '잠금' 탭의 인라인 확인 카드가 맡는다. 닫는 길(아래 — 씬 onClick·잠글 때)은 남긴다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/LockController.cs` — «/// <summary>잠금 알림 디머 — 잠금 켤 때 OffLockAl»:

바꾸기 전:
```csharp
        /// <summary>잠금 알림 디머 — 잠금 켤 때 OffLockAlertDimmer로 반드시 내린다.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>잠금 알림 디머(옛 잠금 확인 팝업 — 여는 길은 없앴다, C4cd 검토 후속 M3) — 잠금 켤 때 OffLockAlertDimmer로 반드시 내린다(씬 onClick도 그 닫는 길을 부른다).</summary>
```

- [ ] **Step 6: 컴파일 확인, 남은 옛 자리 찾기**

```powershell
. "<스크래치>\c5c6unity\c5c6unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.ConfirmTextTests|OpenMascotAI.Layout.Tests.UiThemeTests|OpenMascotAI.Layout.Tests.LogDeletePromptTests|OpenMascotAI.Server.Protocol.Tests.NewConversationRequestTests|OpenMascotAI.Jarvis.Tests.JarvisConfirmAllowTests", "-testResults", "$Proj\Logs\c5c6_t4.xml", "-logFile", "$Proj\Logs\c5c6_t4.log")
Read-TestRun "$Proj\Logs\c5c6_t4.xml"
Show-CompileErrors "$Proj\Logs\c5c6_t4.log"
$T4 = @("GUI/Widgets/InlineConfirmCard.cs", "GUI/SettingsUi/VoiceTabController.cs", "GUI/SettingsUi/VoiceTabController.Flow.cs", "GUI/SettingsUi/VoiceTabController.Status.cs", "GUI/SettingsUi/JarvisTabController.cs", "JarvisHost/JarvisConfirmPanel.cs", "GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs", "GUI/Widgets/NewConversationPrompt.cs", "GUI/Log/LogController.Deletion.cs", "GUI/Widgets/DialogHeadInset.cs", "GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs") | ForEach-Object { "OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/$_" }
$MAP = @("GUI/CharacterUi/CharacterMappingController.cs", "GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs", "GUI/CharacterUi/CharacterMappingController.Motions.cs") | ForEach-Object { "OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/$_" }
Select-String -Path $T4 -Pattern 'Loc\.[TF]\("[^"]*(니다|니까)' | ForEach-Object { "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
Select-String -Path ($T4 + $MAP) -Pattern 'NewConversationPrompt\.(Show|Wire)\(|deleteLabel\.color = UiTheme\.Danger|AddListener\(OnAutoMap\)|GetComponent<\w+>\(\) \?\? [\w.]*AddComponent' | ForEach-Object { "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
$CS = Get-ChildItem -Recurse -Filter *.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI | ForEach-Object { $_.FullName }
Select-String -Path $CS -Pattern '\b(TurnResetMenu|AlertDisplayReset|OnLockAlertDimmer)\(' | ForEach-Object { "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
Select-String -Path OpenMascotAI_Client/Assets/Scenes/MainScene.unity -Pattern 'value: (OffAlertDisplay|OffLockAlertDimmer)$' | ForEach-Object { "$($_.LineNumber): $($_.Line.Trim())" }
```

Expected: `total=48 passed=48 failed=0`(ConfirmText 5 + UiTheme 9 + LogDeletePrompt 11 + NewConversationRequest 15 + JarvisConfirmAllow 8 — 확인 글·색·실패 줄·새 대화 안내와 자비스 허용 목록; 카드 배선을 부르는 테스트는 없다 — 컴파일 확인이 목적), `error CS` 없음, 두 찾기 모두 아무 줄도 없다(첫째 — 이 Task가 고친·만든 파일 가운데 표정·모션 창 밖 파일에 합니다체 `Loc` 글이 없다: 표정·모션 창의 오류 알림 글("…읽을 수 없습니다" 등)은 C8(표정·모션 창 오류 문구) 몫이라 이 찾기에서 뺐다; 둘째 — 새 대화 확인 카드 배선·고정 위험색·확인 없이 다시 배정하던 배선·`?? AddComponent` 꼴이 남지 않았다), 셋째도 아무 줄도 없다(지운 세 함수를 부르는 코드가 없다 — 주석의 이름은 괄호 없이 적었다), 넷째는 두 줄 — 씬이 onClick으로 부르는 닫는 길 `OffAlertDisplay`·`OffLockAlertDimmer`(남긴 까닭).

- [ ] **Step 7: 번역 표 — `sync` 한 번, 채움 하나**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +1 −1 → 1028개`, `web: +0 −0 → 1702개`. 지운 것은 "이 동작만 기억합니다", 더한 것은 "이 동작만 기억해요"(영어는 그대로 'Remembers only this action'). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c5c6_t4_client.json`

```json
{
 "이 동작만 기억해요": "Remembers only this action"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c5c6_t4_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `client: 1개 채움`, `[]`, `OK`.

- [ ] **Step 8: 정적 게이트 기준치 줄이기**

옛 글이 사라져 기준치 1건이 고쳐졌다(합니다체 — "이 동작만 기억합니다"). 이 Step의 `--prune`이 게이트 파일을 CRLF로 다시 쓴다 — 괜찮다(이 계획은 그 파일을 손으로 고치지 않는다; git이 커밋 때 LF로 맞춘다):

```powershell
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
```

Expected: 첫 실행 종료 코드 1 — `고쳐짐(기준치에서 지운다 — --prune): haeyo|ko|hamnida||이 동작만 기억합니다` 한 줄, `위반 57건 · 기준치 51건 · 예외 7건 · 새 위반 0 · 고쳐짐 1`; `--prune` → `기준치 −1 · 예외 −0 → 기준치 50건`; 다시 → `위반 57건 · 기준치 50건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`. 새 위반이 나오면 멈추고 그 문구(또는 채움의 영어)를 고친다.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DialogHeadInset.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DialogHeadInset.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/InlineConfirmCard.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Status.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisConfirmPanel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/NewConversationPrompt.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Deletion.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/PowerController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/Process/ProgramRebooter.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/LockController.Panels.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/LockController.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/JarvisConfirmAllowTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 확인 창과 위험한 동작 — 내 목소리 [지우기]·자비스 허용 [모두 지우기]는 그 줄 아래 확인 카드(InlineConfirmCard — 카드 안에서 제 높이, 펼친 카드까지 내리기 전에 카드·목록을 다시 짠다, 허용 지우기는 보통 색), 표정·모션 창 [만든 표정·모션 삭제]·부위 [삭제]는 창의 확인 카드(한 장을 다시 배정과 함께 — 글·버튼·색·할 일을 펼칠 때마다, 다시 채우면 접기, 버튼 최소 폭은 라벨 폭 — 영어 'Delete'가 'D…'로 잘렸다), 등록 지우기 실패는 실패 글과 판정을 그대로(C4b 검토 M2)·꺼진 [지우기]는 흐린 색(M5), 트레이 '새 대화 시작'은 확인 없이(사용자 결정 — 옛 카드는 씬에 남김), 대화 기록 창 전체 삭제 실패 줄(만든 줄을 돌려준다 — 미리보기가 글을 따로 모은다), 팝업 제목이 ✕에 닿지 않게(DialogHeadInset — 영어 'Import character'), 자비스 확인 패널 '이 동작만 기억해요', 옛 초기화·잠금 알림 팝업을 여는 죽은 길(TurnResetMenu·AlertDisplayReset·OnLockAlertDimmer — 칸과 닫는 길은 남김)과 트레이 경로 주석(C4cd 검토 후속 M3), 번역 표 sync, 정적 게이트 기준치 51 → 50 — 스펙 2026-10-16 character-app-ui §9-2·§9-3·§9-4, 캐릭터 앱 C6

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---

### Task 5: 검사 인자 `-confirmpreview` — 새 확인 창을 무인으로 펼쳐 찍기, `-settingstab`의 하단 줄 상태 한 줄

새 확인 창은 무엇을 지우거나(누르면 지운다) 언어를 바꿔야(앱이 다시 시작된다) 보이므로 무인 확인이 누를 수 없다 — C4b의 `-vadmissing`·C4cd의 `-guidebuiltin`처럼 작은 검사 인자를 더한다(그 실행에서만, 저장하지 않는다). `-confirmpreview 이름,…`(+ `-confirmpreviewdelay 초`(기본 8)·`-confirmpreviewstep 초`(기본 3))은 이름 차례대로 확인 카드를 하나씩 **펼쳐 찍기만 하고 접는다** — 카드의 [확인] 동작은 일어나지 않는다: 이름은 `reset`('설정 초기화')·`lock`(잠그기)·`reboot`(서버 다시 시작 — 고급 카드)·`voice`(내 목소리 등록 지우기)·`jarvis`(자비스 허용 모두 지우기 — 예시 수 3, 고급 구역)·`language`(언어 바꾸기 카드 — 언어는 바꾸지 않는다)·`mapdelete`·`mapgroup`(표정·모션 창 — `CharacterMappingController.PreviewConfirm`: 만든 파일·부위가 없으면 예시 수 33·이름 '그룹 1', [확인]도 접기만)·`logfail`(대화 기록 창 전체 삭제 실패 줄 — 지우기를 요청하지 않는다; 실패 줄은 대화 목록(사용자 데이터 표지 — 글 쏟기가 건너뛴다) 안에 붙으므로 `ShowDeleteAllFailedNotice`가 돌려준 줄의 글을 따로 모은다 — 무거운 확인에서 찾았다). 설정 창 카드는 그 탭을 열고 실제 버튼과 같은 길(`InlineConfirmCard.Show`·`ShowDeleteConfirm`·`ShowAllowClearConfirm`)로 펼쳐 로그 "[DebugArgs] -confirmpreview <이름> shown rect=…"(그 창의 화면 사각형 — 캡처)와 "[DebugArgs] -confirmpreview <이름> 하단 줄 — 버튼 숨김"(확인 카드가 펼쳐진 동안 하단 [확인]·[취소]가 숨었는가 — Task 1의 규칙)을 남기고, `-uitextdump`면 카드의 글을 "confirm/<이름>"으로 모은다(`logfail`은 대화 기록 창 전체). `-settingstab`도 항목마다 "[DebugArgs] -settingstab <항목> 하단 줄 — 버튼 숨김 / 버튼 보임 · [확인] 누를 수 있음"을 남긴다(잠금 탭은 숨김, 서버 연결 탭은 [확인]을 누를 수 있다 — Task 1). 이름 읽기는 순수(`Settings/UiDebugArgs.ConfirmPreview` — 아는 이름만, 소문자로, 적힌 차례, 겹치면 한 번), 걷기는 런타임(`UiRuntimeBootstrap.DebugArgs`).

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.cs`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs` — `ConfirmPreview_KeepsKnownNamesInTheGivenOrder` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        [Test]
        public void ConfirmPreview_KeepsKnownNamesInTheGivenOrder()
        {
            // 확인 카드를 하나씩 펼쳐 무인 캡처·글 쏟기(캐릭터 앱 C5·C6) — 아는 이름만, 적힌 차례, 대소문자·앞뒤 빈칸 무시, 겹치면 한 번
            Assert.That(UiDebugArgs.ConfirmPreview(Args("x", "-confirmpreview", "voice,Language, nope ,voice,mapgroup")),
                Is.EqualTo(new[] { "voice", "language", "mapgroup" }));
            Assert.That(UiDebugArgs.ConfirmPreview(Args("x", "-confirmpreview")), Is.Empty, "값이 없다");
            Assert.That(UiDebugArgs.ConfirmPreview(Args("x", "-confirmpreview", "-uiview", "simple")), Is.Empty, "바로 뒤가 다른 인자");
            Assert.That(UiDebugArgs.ConfirmPreview(Args("x", "-uiview", "simple")), Is.Empty);
            Assert.That(UiDebugArgs.ConfirmPreview(null), Is.Empty);
            Assert.That(UiDebugArgs.ConfirmPreviewNames, Is.EqualTo(new[] { "reset", "lock", "reboot", "voice", "jarvis", "language", "mapdelete", "mapgroup", "logfail" }));
        }
    }
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c5c6unity\c5c6unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.UiDebugArgsTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c5c6_t5_red.xml", "-logFile", "$Proj\Logs\c5c6_t5_red.log")
Show-CompileErrors "$Proj\Logs\c5c6_t5_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0117`(`'UiDebugArgs'에는 'ConfirmPreview'에 대한 정의가 포함되어 있지 않습니다.` 꼴 — `'ConfirmPreviewNames'`).

- [ ] **Step 3: 이름 읽기(순수)**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — «// -guidebuiltin(도움말 탭이 인터넷의 설명서·캐시를 읽지 »:

바꾸기 전:
```csharp
// -guidebuiltin(도움말 탭이 인터넷의 설명서·캐시를 읽지 않고 앱에 든 요약본을 바로 보인다 — 그 탭의 글 쏟기·캡처가 네트워크와 상관없이 같은 글을 보게, 캐릭터 앱 C4d).
// 모두 저장하지 않는다(관리 패널 주소창 ?view=·?lang=과 같은 역할).
// 읽는 곳: GUI/SettingsUi/SettingsViewFilter(-uiview)·GUI/Localize/LocBootstrap(-uilang)·GUI/Localize/UiTextDump(-uitextdump)·Server/ControlPanelFinder(-panelports)·
// Intro/IntroFlowController(-introaction)·GUI/SettingsUi/VadCardView(-vadmissing)·GUI/Guide/GuideDocument(-guidebuiltin).
// EN: Pure readers for the test/screenshot flags -uiview, -uilang, -uitextdump, -panelports, -introaction, -vadmissing and -guidebuiltin (never persisted).
// ──────────────────────────────────────────────────────────────────────────────
using System;
```
바꾼 뒤:
```csharp
// -guidebuiltin(도움말 탭이 인터넷의 설명서·캐시를 읽지 않고 앱에 든 요약본을 바로 보인다 — 그 탭의 글 쏟기·캡처가 네트워크와 상관없이 같은 글을 보게, 캐릭터 앱 C4d),
// -confirmpreview 이름,…(확인 카드를 하나씩 펼쳐 보인다 — 새로 붙인 확인 창과 그 동안 숨는 하단 줄의 무인 캡처·글 쏟기용, 아무것도 누르지 않는다, 캐릭터 앱 C5·C6).
// 모두 저장하지 않는다(관리 패널 주소창 ?view=·?lang=과 같은 역할).
// 읽는 곳: GUI/SettingsUi/SettingsViewFilter(-uiview)·GUI/Localize/LocBootstrap(-uilang)·GUI/Localize/UiTextDump(-uitextdump)·Server/ControlPanelFinder(-panelports)·
// Intro/IntroFlowController(-introaction)·GUI/SettingsUi/VadCardView(-vadmissing)·GUI/Guide/GuideDocument(-guidebuiltin)·GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs(-confirmpreview).
// EN: Pure readers for the test/screenshot flags -uiview, -uilang, -uitextdump, -panelports, -introaction, -vadmissing, -guidebuiltin and
//     -confirmpreview (never persisted).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — «/// <summary>검사·촬영용 인자(-uiview·-uilang·-»:

바꾸기 전:
```csharp
    /// <summary>검사·촬영용 인자(-uiview·-uilang·-uitextdump·-panelports·-introaction·-vadmissing·-guidebuiltin) 읽기 — 값이 틀리거나 없으면 '지정 없음'.</summary>
```
바꾼 뒤:
```csharp
    /// <summary>검사·촬영용 인자(-uiview·-uilang·-uitextdump·-panelports·-introaction·-vadmissing·-guidebuiltin·-confirmpreview) 읽기 — 값이 틀리거나 없으면 '지정 없음'.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — `GuideBuiltInFlag` 근처:

바꾸기 전:
```csharp
        public const string GuideBuiltInFlag = "-guidebuiltin";
        /// <summary>-panelports가 받는 포트 수의 상한(찾기가 오래 걸리지 않게).</summary>
```
바꾼 뒤:
```csharp
        public const string GuideBuiltInFlag = "-guidebuiltin";
        /// <summary>그 실행에서 확인 카드를 하나씩 펼쳐 보인다 — 이름을 쉼표로(ConfirmPreviewNames). 아무것도 누르지 않는다.</summary>
        public const string ConfirmPreviewFlag = "-confirmpreview";

        /// <summary>
        /// -confirmpreview가 받는 이름 — 설정 창 '설정 초기화'·잠그기·서버 다시 시작·내 목소리 등록 지우기·자비스 허용 모두 지우기·언어 바꾸기, 표정·모션 창 만든 것
        /// 지우기·부위 삭제, 대화 기록 창 전체 삭제 실패 줄(캐릭터 앱 C5·C6). 부르는 쪽은 적힌 차례대로 보인다.
        /// </summary>
        public static readonly IReadOnlyList<string> ConfirmPreviewNames = new[] { "reset", "lock", "reboot", "voice", "jarvis", "language", "mapdelete", "mapgroup", "logfail" };
        /// <summary>-panelports가 받는 포트 수의 상한(찾기가 오래 걸리지 않게).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — `GuideBuiltIn` 근처:

바꾸기 전:
```csharp
        public static bool GuideBuiltIn(string[] args) => HasSwitch(args, GuideBuiltInFlag);

        /// <summary>값 없는 켜기 인자가 있는가 — 인자 하나가 이름과 같을 때만(다른 인자의 값 글자 안에 든 것은 아니다). 대소문자 무시.</summary>
        static bool HasSwitch(string[] args, string flag)
```
바꾼 뒤:
```csharp
        public static bool GuideBuiltIn(string[] args) => HasSwitch(args, GuideBuiltInFlag);

        /// <summary>-confirmpreview 값 — 쉼표로 나눈 이름 가운데 아는 것(ConfirmPreviewNames)만, 소문자로, 적힌 차례대로, 겹치면 한 번. 없거나 아는 이름이 없으면 빈 목록.</summary>
        public static IReadOnlyList<string> ConfirmPreview(string[] args)
        {
            var names = new List<string>();
            var v = ValueOf(args, ConfirmPreviewFlag);
            if (string.IsNullOrWhiteSpace(v)) return names;
            foreach (var raw in v.Split(','))
            {
                var name = raw.Trim().ToLowerInvariant();
                if (name.Length == 0 || names.Contains(name)) continue;
                foreach (var known in ConfirmPreviewNames)
                    if (known == name) { names.Add(name); break; }
            }
            return names;
        }

        /// <summary>값 없는 켜기 인자가 있는가 — 인자 하나가 이름과 같을 때만(다른 인자의 값 글자 안에 든 것은 아니다). 대소문자 무시.</summary>
        static bool HasSwitch(string[] args, string flag)
```

- [ ] **Step 4: 걷기(런타임)와 설치**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — «// -characteralert [-characteralertdelay»:

바꾸기 전:
```csharp
// -characteralert [-characteralertdelay <초>](캐릭터 앱 C4a): 캐릭터 실패 알림을 예시 글(캐릭터 가져오기 실패 — 본문 + '▸ 자세히' 이유)로 띄워 접힌 판·펼친 판의 사각형을 남긴다.
// -uitextdump <파일>(스펙 2026-10-16 character-app-ui §10-1 나): 위 항목을 보여 줄 때마다 그 창의 보이는 글을 모아 파일에 다시 쓴다(GUI/Localize/UiTextDump —
```
바꾼 뒤:
```csharp
// -characteralert [-characteralertdelay <초>](캐릭터 앱 C4a): 캐릭터 실패 알림을 예시 글(캐릭터 가져오기 실패 — 본문 + '▸ 자세히' 이유)로 띄워 접힌 판·펼친 판의 사각형을 남긴다.
// -confirmpreview <이름,...> [-confirmpreviewdelay <초>] [-confirmpreviewstep <초>](캐릭터 앱 C5·C6): 확인 카드를 이름 차례대로 하나씩 펼쳐 그 창의 사각형과(설정 창
// 카드면) 하단 줄 상태를 남기고 접는다 — 아무것도 누르지 않는다(이름은 Settings/UiDebugArgs.ConfirmPreviewNames). -settingstab도 항목마다 하단 줄 상태 한 줄을 더 남긴다.
// -uitextdump <파일>(스펙 2026-10-16 character-app-ui §10-1 나): 위 항목을 보여 줄 때마다 그 창의 보이는 글을 모아 파일에 다시 쓴다(GUI/Localize/UiTextDump —
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — «using System.Collections;»:

바꾸기 전:
```csharp
using System.Collections;
using System.Globalization;
```
바꾼 뒤:
```csharp
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — «/// <summary>UiRuntimeBootstrap의 진단 인자 부»:

바꾸기 전:
```csharp
    /// <summary>UiRuntimeBootstrap의 진단 인자 부분(partial) — -settingstab·-logwindow·-mappingwindow·-characteralert·-uitextdump.</summary>
```
바꾼 뒤:
```csharp
    /// <summary>UiRuntimeBootstrap의 진단 인자 부분(partial) — -settingstab·-logwindow·-mappingwindow·-characteralert·-confirmpreview·-uitextdump.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — `PreviewAllowCount` 근처:

바꾸기 전:
```csharp
        }

        /// <summary>
        /// -uitextdump — 지금 보이는 설정 페이지의 글을 "settings/&lt;페이지&gt;"로, 창 틀(메뉴·아래 줄·제목·'고급 설정 보기' 스위치)의 글을 "settings/chrome"으로
```
바꾼 뒤:
```csharp
        }

        /// <summary>-confirmpreview jarvis가 넣는 예시 수(무인 확인용 사본에는 기억한 허용이 없다).</summary>
        const int PreviewAllowCount = 3;

        /// <summary>
        /// 명령행에 -confirmpreview가 있으면 지연(-confirmpreviewdelay, 기본 8초) 뒤 확인 카드를 이름 차례대로 하나씩(-confirmpreviewstep초, 기본 3초 간격) 펼쳐 그 창의 화면
        /// 사각형을 "[DebugArgs] -confirmpreview &lt;이름&gt; shown rect=…"로, 설정 창 카드면 하단 줄 상태를 "[DebugArgs] -confirmpreview &lt;이름&gt; 하단 줄 — …"로 남기고,
        /// -uitextdump면 카드의 글을 "confirm/&lt;이름&gt;"으로 모은 뒤 접는다(캐릭터 앱 C5·C6 — 새로 붙인 확인 창과 그 동안 숨는 하단 줄의 무인 캡처). 아무것도 누르지 않는다 —
        /// 카드의 [확인] 동작은 일어나지 않는다(표정·모션 창 카드는 미리보기라 [확인]도 접기만 한다). 없으면 아무것도 하지 않는다.
        /// </summary>
        static void InstallDebugConfirmPreview(GameManager gm, InstallContext ctx)
        {
            var args = Environment.GetCommandLineArgs();
            var names = UiDebugArgs.ConfirmPreview(args);
            if (names.Count == 0) return;
            if (gm == null || ctx.SettingCtrl == null || ctx.SettingRt == null)
            { Debug.LogWarning("[DebugArgs] -confirmpreview — 설정 컨트롤러/루트 없음"); return; }
            gm.StartCoroutine(WalkConfirmPreviews(gm, ctx, names, ArgFloat(args, "-confirmpreviewdelay", 8f), ArgFloat(args, "-confirmpreviewstep", 3f)));
        }

        /// <summary>delay초 뒤 이름 차례대로 미리보기를 하나씩 돈다(창마다 다른 길 — 하나가 끝난 뒤 다음을 시작한다).</summary>
        static IEnumerator WalkConfirmPreviews(GameManager gm, InstallContext ctx, IReadOnlyList<string> names, float delay, float step)
        {
            yield return new WaitForSecondsRealtime(delay);
            foreach (var name in names)
            {
                switch (name)
                {
                    case "language": yield return gm.StartCoroutine(PreviewLanguageConfirm(ctx, step)); break;
                    case "mapdelete":
                    case "mapgroup": yield return gm.StartCoroutine(PreviewMappingConfirm(ctx, name, step)); break;
                    case "logfail": yield return gm.StartCoroutine(PreviewLogFailure(gm, ctx, step)); break;
                    default: yield return gm.StartCoroutine(PreviewSettingsCard(gm, ctx, name, step)); break;
                }
            }
        }

        /// <summary>
        /// 설정 창의 인라인 확인 카드 하나(reset·lock·reboot·voice·jarvis) — 그 탭을 열고 카드를 펼쳐(카드를 펼치는 실제 길 — 수가 드는 자비스 카드는 예시 수) 사각형·하단 줄
        /// 상태·글을 남기고 접는다([취소]와 같다). 지금 보기에서 숨은 탭이면 건너뛴다.
        /// </summary>
        static IEnumerator PreviewSettingsCard(GameManager gm, InstallContext ctx, string name, float step)
        {
            var settingCtrl = ctx.SettingCtrl;
            var tab = ConfirmPreviewTab(name);
            if (SettingsViewFilter.IsTabHidden((int)tab))
            { Debug.Log("[DebugArgs] -confirmpreview " + name + " — 고급 전용 탭('고급 설정 보기' 꺼짐) — 건너뜀"); yield break; }
            bool opening = !settingCtrl.SettingsOpen;
            settingCtrl.OpenAtTab((int)tab);
            yield return null; yield return null;   // 페이지 전환이 반영될 두 프레임
            if (opening) yield return new WaitForSecondsRealtime(Layout.UiTheme.WindowShowDuration + 0.25f);
            GameObject card;
            if (name == "voice") card = ctx.Host != null && ctx.Host.TryGetComponent(out VoiceTabController voice) ? voice.ShowDeleteConfirm() : null;
            else if (name == "jarvis") card = gm.JarvisTab != null ? gm.JarvisTab.ShowAllowClearConfirm(PreviewAllowCount) : null;
            else card = ShowPathConfirm(ctx.SettingRt, ConfirmPreviewCardPath(name));
            if (card == null) { Debug.LogWarning("[DebugArgs] -confirmpreview " + name + " — 확인 카드 없음"); yield break; }
            yield return null; yield return null;   // 펼친 카드의 레이아웃·스크롤이 반영될 두 프레임
            settingCtrl.RefreshSaveStatus();         // 하단 줄은 조작 직후·1초마다 다시 잰다 — 무인이라 지금 맞춘다
            Debug.Log($"[DebugArgs] -confirmpreview {name} shown rect={ScreenRectOf(ctx.SettingRt)}");
            Debug.Log("[DebugArgs] -confirmpreview " + name + " 하단 줄 — " + FooterState(settingCtrl));
            Localize.UiTextDump.Collect("confirm/" + name, card.transform);
            yield return new WaitForSecondsRealtime(step);
            card.SetActive(false);   // [취소]와 같다 — 아무것도 하지 않고 접는다
            settingCtrl.RefreshSaveStatus();
        }

        /// <summary>미리보기 이름 → 그 확인 카드가 있는 탭.</summary>
        static UISettingEnums.TabsEnum ConfirmPreviewTab(string name)
        {
            switch (name)
            {
                case "reset": return UISettingEnums.TabsEnum.Etc;
                case "lock": return UISettingEnums.TabsEnum.Lock;
                case "reboot": return UISettingEnums.TabsEnum.Server;
                case "voice": return UISettingEnums.TabsEnum.Voice;
                default: return UISettingEnums.TabsEnum.Jarvis;
            }
        }

        /// <summary>경로로 찾는 확인 카드(설정 창 루트 기준) — 설정 초기화(베이크)·잠그기(베이크)·서버 다시 시작(런타임 복제). 그 밖이면 null.</summary>
        static string ConfirmPreviewCardPath(string name)
        {
            switch (name)
            {
                case "reset": return SettingsLayoutSpec.ConfirmCardSourcePath;
                case "lock": return "ContentArea/Lock/Viewport/Content/ConfirmCard";
                case "reboot": return "ContentArea/Monitoring/Viewport/Content/RebootConfirmCard";
                default: return null;
            }
        }

        /// <summary>경로의 확인 카드를 펼친다(보이게 스크롤 — 버튼을 누른 것과 같은 InlineConfirmCard.Show). 없으면 null.</summary>
        static GameObject ShowPathConfirm(RectTransform settingRt, string path)
        {
            var card = path != null ? settingRt.Find(path) : null;
            if (card == null) return null;
            Widgets.InlineConfirmCard.Show(card.gameObject);
            return card.gameObject;
        }

        /// <summary>하단 줄 상태 한 마디(로그용) — 확인·취소가 숨었는가, 보이면 [확인]을 누를 수 있는가(캐릭터 앱 C5 — 무인 확인이 탭·확인 카드마다 본다).</summary>
        static string FooterState(SettingController ctrl)
        {
            var ok = ctrl != null ? ctrl.RightButton : null;
            var cancel = ctrl != null ? ctrl.CancelButton : null;
            bool shown = (ok != null && ok.gameObject.activeInHierarchy) || (cancel != null && cancel.gameObject.activeInHierarchy);
            if (!shown) return "버튼 숨김";   // loc-ignore — 로그용
            return ok != null && ok.interactable ? "버튼 보임 · [확인] 누를 수 있음" : "버튼 보임 · [확인] 잠김";   // loc-ignore — 로그용
        }

        /// <summary>언어 바꾸기 카드 — 설정 창(일반 탭)을 열고 카드를 펼쳐 사각형·글을 남기고 접는다(언어는 바꾸지 않는다 — 카드의 글은 고정 글이다).</summary>
        static IEnumerator PreviewLanguageConfirm(InstallContext ctx, float step)
        {
            var settingCtrl = ctx.SettingCtrl;
            bool opening = !settingCtrl.SettingsOpen;
            settingCtrl.OpenAtTab((int)UISettingEnums.TabsEnum.Etc);
            yield return null; yield return null;
            if (opening) yield return new WaitForSecondsRealtime(Layout.UiTheme.WindowShowDuration + 0.25f);
            if (!ctx.SettingRt.TryGetComponent(out SettingsSaveStatusView view) || !view.ShowLanguageRestart())
            { Debug.LogWarning("[DebugArgs] -confirmpreview language — 언어 바꾸기 카드 없음"); yield break; }
            yield return null; yield return null;
            Debug.Log($"[DebugArgs] -confirmpreview language shown rect={ScreenRectOf(ctx.SettingRt)}");
            Localize.UiTextDump.Collect("confirm/language", ctx.SettingRt.Find(SettingsSaveStatusView.LanguageAlertName));
            yield return new WaitForSecondsRealtime(step);
            view.HideAlert();
        }

        /// <summary>
        /// 표정·모션 창 확인 카드(만든 것 지우기·부위 삭제) — 창이 닫혀 있으면 [표정·모션 설정]과 같은 길로 열고, 미리보기로 펼쳐(CharacterMappingController.PreviewConfirm —
        /// [확인]도 접기만) 사각형·글을 남기고 접는다.
        /// </summary>
        static IEnumerator PreviewMappingConfirm(InstallContext ctx, string name, float step)
        {
            var mapRt = ctx.MappingRt;
            CharacterUi.CharacterMappingController mapCtrl = null;
            if (mapRt == null || !mapRt.TryGetComponent(out mapCtrl))
            { Debug.LogWarning("[DebugArgs] -confirmpreview " + name + " — 표정·모션 창 없음"); yield break; }
            if (!mapRt.gameObject.activeInHierarchy)
            {
                var characterCard = ctx.SettingRt.Find("ContentArea/Menu/Viewport/Content/CharacterCard");
                var buttonTr = characterCard != null ? FindByName(characterCard, "MappingButton") : null;
                var button = buttonTr != null ? buttonTr.GetComponent<Button>() : null;
                if (button == null) { Debug.LogWarning("[DebugArgs] -confirmpreview " + name + " — [표정·모션 설정] 버튼 없음"); yield break; }
                button.onClick.Invoke();
                yield return new WaitForSecondsRealtime(2f);   // 창이 열리고 목록이 채워질 시간
            }
            var shown = mapCtrl.PreviewConfirm(name == "mapgroup");
            if (shown == null) { Debug.LogWarning("[DebugArgs] -confirmpreview " + name + " — 확인 카드 없음"); yield break; }
            yield return null; yield return null;
            Debug.Log($"[DebugArgs] -confirmpreview {name} shown rect={ScreenRectOf(mapRt)}");
            Localize.UiTextDump.Collect("confirm/" + name, shown);
            yield return new WaitForSecondsRealtime(step);
            mapCtrl.HideConfirm();
        }

        /// <summary>대화 기록 창 전체 삭제 실패 줄 — 창을 열고(이미 열렸으면 앞으로) 그 줄만 보여 사각형·글을 남긴다(지우기를 요청하지 않는다).</summary>
        static IEnumerator PreviewLogFailure(GameManager gm, InstallContext ctx, float step)
        {
            var log = gm.LogController;
            if (log == null || ctx.LogRt == null) { Debug.LogWarning("[DebugArgs] -confirmpreview logfail — 대화 기록 창 없음"); yield break; }
            log.OpenOrFocus();
            yield return new WaitForSecondsRealtime(2f);   // 창이 열리고 빈 화면 안내가 그려질 시간
            var notice = log.ShowDeleteAllFailedNotice();
            if (notice == null) { Debug.LogWarning("[DebugArgs] -confirmpreview logfail — 실패 줄 없음(대화 목록 없음)"); yield break; }
            yield return null; yield return null;
            Debug.Log($"[DebugArgs] -confirmpreview logfail shown rect={ScreenRectOf(ctx.LogRt)}");
            Localize.UiTextDump.Collect("confirm/logfail", ctx.LogRt);
            if (notice != null) Localize.UiTextDump.Collect("confirm/logfail", notice.transform);   // 실패 줄은 대화 목록(사용자 데이터 표지 — 글 쏟기가 건너뛴다) 안의 앱 글이라 따로
            yield return new WaitForSecondsRealtime(step);
        }

        /// <summary>
        /// -uitextdump — 지금 보이는 설정 페이지의 글을 "settings/&lt;페이지&gt;"로, 창 틀(메뉴·아래 줄·제목·'고급 설정 보기' 스위치)의 글을 "settings/chrome"으로
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — «Debug.Log($"[DebugArgs] -settingstab {en»:

바꾸기 전:
```csharp
                Debug.Log($"[DebugArgs] -settingstab {entry} shown rect={ScreenRectOf(settingRt)}");
                DumpSettingsPage(settingRt);   // -uitextdump가 있을 때만
```
바꾼 뒤:
```csharp
                Debug.Log($"[DebugArgs] -settingstab {entry} shown rect={ScreenRectOf(settingRt)}");
                Debug.Log("[DebugArgs] -settingstab " + entry + " 하단 줄 — " + FooterState(settingCtrl));   // 잠금 탭은 숨김, 서버 연결 탭은 [확인]을 누를 수 있다(캐릭터 앱 C5)
                DumpSettingsPage(settingRt);   // -uitextdump가 있을 때만
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — «InstallDebugCharacterAlert(gm);   // -ch»:

바꾸기 전:
```csharp
            InstallDebugCharacterAlert(gm);   // -characteralert — 캐릭터 실패 알림('▸ 자세히' 포함) 무인 촬영·글 쏟기용(인자 없으면 무동작, 캐릭터 앱 C4a)
            // 시작 화면 [서버 주소 바꾸기]·[접속 코드 넣기](스펙 2026-10-16 character-app-ui §8-5) — 넘겨받은 칸이 있으면 잠시 뒤 설정 창 '서버 연결' 탭의 그 칸을 연다
```
바꾼 뒤:
```csharp
            InstallDebugCharacterAlert(gm);   // -characteralert — 캐릭터 실패 알림('▸ 자세히' 포함) 무인 촬영·글 쏟기용(인자 없으면 무동작, 캐릭터 앱 C4a)
            InstallDebugConfirmPreview(gm, ctx);   // -confirmpreview — 확인 카드를 하나씩 펼쳐 무인 촬영·글 쏟기(아무것도 누르지 않는다, 인자 없으면 무동작, 캐릭터 앱 C5·C6)
            // 시작 화면 [서버 주소 바꾸기]·[접속 코드 넣기](스펙 2026-10-16 character-app-ui §8-5) — 넘겨받은 칸이 있으면 잠시 뒤 설정 창 '서버 연결' 탭의 그 칸을 연다
```

- [ ] **Step 5: 테스트 통과 확인**

```powershell
. "<스크래치>\c5c6unity\c5c6unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.UiDebugArgsTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c5c6_t5.xml", "-logFile", "$Proj\Logs\c5c6_t5.log")
Read-TestRun "$Proj\Logs\c5c6_t5.xml"
Show-CompileErrors "$Proj\Logs\c5c6_t5.log"
Select-String -Path "OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs" -Pattern 'GetComponent<\w+>\(\) \?\? [\w.]*AddComponent|\.onClick\.Invoke\(\)' | ForEach-Object { "$($_.LineNumber): $($_.Line.Trim())" }
```

Expected: `total=17 passed=17 failed=0`(UiDebugArgs 16 + PureUiTextDump 1), `error CS` 없음, 찾기는 두 줄 — `-mappingwindow`(옛)과 `-confirmpreview`의 `mapdelete`·`mapgroup`(새)이 표정·모션 창을 [표정·모션 설정] 버튼과 같은 길로 여는 `button.onClick.Invoke()`뿐이다(창을 여는 버튼 — 무엇을 지우거나 저장하는 버튼을 누르는 줄은 없다).

- [ ] **Step 6: 번역 표·게이트(바뀌지 않는다)**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: +0 −0 → 1028개`·`web: +0 −0 → 1702개`(새 글은 로그뿐 — 화면 글이 아니다), `OK`, `위반 57건 · 기준치 50건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs
git status --short
git commit -m "feat(client): 검사 인자 -confirmpreview — 새 확인 창(설정 초기화·잠그기·서버 다시 시작·내 목소리 등록 지우기·자비스 허용 모두 지우기·언어 바꾸기·표정·모션 창 만든 것 지우기와 부위 삭제·대화 기록 창 전체 삭제 실패 줄)을 하나씩 펼쳐 무인 캡처·글 쏟기('confirm/이름' — 아무것도 누르지 않는다, 표정·모션 창 미리보기는 [확인]도 접기만), 설정 창 카드는 그동안의 하단 줄 상태도 로그로, -settingstab도 항목마다 하단 줄 상태 한 줄 — 캐릭터 앱 C5·C6

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---

### Task 6: 전체 확인 — EditMode 전체·게이트·Win64 빌드·실빌드(손댄 탭 기본·고급 × 한국어·영어, 새 확인 창 미리보기, 영어 실패 알림)

**Files:** (코드 변경 없음 — 실패가 나오면 고친 커밋을 그 Task의 꼴로 더하고 이 Task를 다시 돈다. 결과 파일·캡처는 스크래치에만)

- [ ] **Step 1: EditMode 전체(스크래치 사본)**

```powershell
. "<스크래치>\c5c6unity\c5c6unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c5c6_full.xml", "-logFile", "$Proj\Logs\c5c6_full.log")
Read-TestRun "$Proj\Logs\c5c6_full.xml"
Show-CompileErrors "$Proj\Logs\c5c6_full.log"
```

Expected: `total=B+15`(Task 0 +1·Task 1 +7·Task 3 +6·Task 5 +1 — C4cd 끝이 3572이면 3587), `failed=1`(준비와 같은 `OrtUnityEnvTest.GetOrtLibPathExists`만), `error CS` 없음.

- [ ] **Step 2: 스크립트 게이트·번역 표·관리 패널 테스트, 씬·프리팹이 그대로인지**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py missing web
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
git diff --stat cbaedd9c -- OpenMascotAI_Client/Assets/Scenes OpenMascotAI_Client/Assets/Prefabs
git diff --name-only cbaedd9c -- OpenMascotAI_Server
```

Expected: `P passed, S skipped`(준비와 같다); `[]`; `[]`; `OK`; `위반 57건 · 기준치 50건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`; 관리 패널 정적 테스트 준비와 같은 수 모두 통과; 씬·프리팹 줄은 아무것도 찍지 않고(이 계획의 커밋이 씬·프리팹을 바꾸지 않았다), 관리 패널 줄은 Task 0a의 두 파일만 찍는다 — `OpenMascotAI_Server/Ui/web/i18n/en.json`·`OpenMascotAI_Server/Ui/web/js/tabs/monitoring/panel_prefs.js`(시작 커밋이 `cbaedd9c`가 아니었으면 준비 Step 5에서 적은 커밋으로 바꿔 돈다).

- [ ] **Step 3: Win64 빌드(끝 상태)**

```powershell
. "<스크래치>\c5c6unity\c5c6unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$Tmp\omac7b", "-logFile", "$Proj\Logs\c5c6_build.log") -TimeoutMin 60
Select-String -Path "$Proj\Logs\c5c6_build.log" -Pattern "\[PlayerBuild\]"
Show-CompileErrors "$Proj\Logs\c5c6_build.log"
Select-String -Path "<스크래치>\c5c6build\OpenMascotAI_Data\boot.config" -Pattern "^force-d3d11-bitblt-model" | ForEach-Object { $_.Line }
```

Expected: `[PlayerBuild] Succeeded errors=0 …`, `error CS` 없음, `force-d3d11-bitblt-model=` 줄(없으면 실빌드를 띄우지 말고 머리글의 'PC가 멈췄으면' 순서대로 — 준비 Step 6과 같다).

- [ ] **Step 4: 실빌드 준비 — 확인, 변수**

준비 Step 7의 확인 ①·②를 다시 본다(사용자 앱이 꺼져 있다, 스크래치 포트가 비었다, 다른 Unity·앱이 돌지 않는다). 매 실행 투명 창 검사가 돈다. 도움말 탭은 `-guidebuiltin`으로 원격 문서를 받지 않는다. 이 Task의 실행은 `--shots`로 '후' 캡처를 함께 남긴다(Task 7이 본다). 확인 창 미리보기(`-confirmpreview`)는 고급 보기로 돈다 — 서버 다시 시작 카드(고급 카드)·자비스 허용 목록(고급 구역)이 기본 보기에는 없다; 나머지 카드는 두 보기에서 같다.

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $B = "<스크래치>\c5c6build"; $O = "<스크래치>\c5c6out"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$PP = @("-panelports", "47990-47993", "-guidebuiltin")
$A = "$O\after"
$TS = @("-settingstab", "Server,Etc,Etcb,Lock,Voice,Jarvis,Guide,About", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$TSA = @("-settingstab", "Server,Serverb,Jarvisb", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$CP = @("-confirmpreview", "reset,lock,reboot,voice,jarvis,language,mapdelete,mapgroup,logfail", "-confirmpreviewdelay", "10", "-confirmpreviewstep", "3")
$AL = @("-characteralert", "-characteralertdelay", "10")
$OK = @("[SettingsLayout] 설정 카드 순서 — 스펙과 일치", "[SettingsLayout] 단계 표 대상 — 씬과 일치", "[SettingsLayout] 탭 별칭·페이지 단계·하단 줄 숨김 탭 — 탭과 일치", "소제목 5곳(뒤 줄이 모두 숨어 감춘 곳 0)", "[SettingsView] '바로 저장' 표시 풍선 6곳", "[UiBootstrap] 팝업 머리 ✕ 여백 10곳", "[UiBootstrap] 잠금 탭 — 인라인 확인 배선 완료", "[UiBootstrap] 서버 탭 '서버 재부팅' — 확인 카드 배선 완료", "[UiBootstrap] '설정 초기화' 카드 배선 완료 (일반 탭 맨 아래, 인라인 확인 카드)", "[UiBootstrap] 화자 카드 배선 완료", "[UiBootstrap] 자비스 배선 완료 — 호스트 설치 + 설정 탭 조립")
$BAD = @("단계 표지가 없는 설정 줄", "단계 표에 없는 코드 줄 Id", "탭 표가 지금 탭과 다름", "설정 카드 순서가 스펙(SettingsLayoutSpec)과 다름", "단계 표(SettingLevels)에 있는데 씬에 없는 줄", "위젯 결손", "카드 구성 결손", "페이지 구성 결손", "[VoiceTab]", "[JarvisTab]", "[SettingsSaveStatus]", "[CharacterMapping]", "'바로 저장' 배지 원본", "'바로 저장' 표시 — ContentArea 없음", "새 대화 시작 확인 카드", "-confirmpreview — 설정 컨트롤러", "확인 카드 없음", "표정·모션 창 없음", "버튼 없음", "대화 기록 창 없음", "실패 줄 없음", "언어 바꾸기 카드 없음", "건너뜀")
$FOOT = @("[DebugArgs] -settingstab Server 하단 줄 — 버튼 보임 · [확인] 누를 수 있음", "[DebugArgs] -settingstab Etc 하단 줄 — 버튼 보임 · [확인] 누를 수 있음", "[DebugArgs] -settingstab Lock 하단 줄 — 버튼 숨김", "[DebugArgs] -settingstab Voice 하단 줄 — 버튼 보임 · [확인] 누를 수 있음", "[DebugArgs] -settingstab Jarvis 하단 줄 — 버튼 보임 · [확인] 누를 수 있음", "[DebugArgs] -settingstab Guide 하단 줄 — 버튼 숨김", "[DebugArgs] -settingstab About 하단 줄 — 버튼 숨김")
$CFOOT = @("[DebugArgs] -confirmpreview reset 하단 줄 — 버튼 숨김", "[DebugArgs] -confirmpreview lock 하단 줄 — 버튼 숨김", "[DebugArgs] -confirmpreview reboot 하단 줄 — 버튼 숨김", "[DebugArgs] -confirmpreview voice 하단 줄 — 버튼 숨김", "[DebugArgs] -confirmpreview jarvis 하단 줄 — 버튼 숨김")
```

`$OK`의 "소제목 5곳"은 Task 1이 [서버 설정 적용]을 숨겨 서버 연결 카드의 포트(고급) 앞에 "고급" 소제목이 하나 더 생긴 것이다(C4cd 끝 4 — 준비 Step 8에서 적은 수 + 1). "'바로 저장' 표시 풍선 6곳"은 씬 배지 다섯 + 자비스 켜기 줄, "팝업 머리 ✕ 여백 10곳"은 지금 씬에서 `Alert/DialogClose`가 있는 팝업 열 곳이다. 로그의 몇몇 줄은 옛 이름을 그대로 쓴다('서버 재부팅'·'화자 카드' — 로그라 화면 글이 아니다).

- [ ] **Step 5: 실빌드 — 손댄 탭 기본 보기(한국어·영어) 금지어 0건, 하단 줄 규칙, 자비스 켜기 줄**

```powershell
& $PY "<스크래치>\c5c6run.py" $B $A s_ko --shots --expect 9 --seconds 170 --log-has @OK @FOOT --log-lacks @BAD -- -uitextdump "$A\s_ko.json" @PP @TS
& $PY "<스크래치>\c5c6check.py" $R "$A\s_ko.json" --zero settings/Monitoring settings/Etc settings/Lock settings/Voice settings/Jarvis settings/Guide settings/About --where-has "settings/Jarvis=자비스 모드 켜기" "settings/Jarvis=바로 저장" "settings/Jarvis=트레이·우클릭 메뉴에서도 켜고 끌 수 있어요." "settings/Monitoring=서버 주소" "settings/Voice=내 목소리" "settings/Guide=고친 것은 하단 [확인]으로 저장하고" "settings/Guide=서버 연결 탭도 [확인]으로 저장하고 서버에 다시 연결합니다." "settings/Guide=저장할 것이 없어 [확인]·[취소]가 없습니다." "settings/Guide='바로 저장' 표시가 있는 카드와 줄(자비스 탭 '자비스 모드 켜기')은" "settings/Guide=[확인]을 누르면 앱을 다시 시작할지 먼저 묻습니다" "settings/Guide=[소리 테스트]" --where-lacks "settings/Monitoring=서버 설정 적용" "settings/chrome=서버 설정 적용" "settings/Jarvis=켜고 끄면 바로 저장돼요" "settings/Guide=적용하세요" "settings/About=@" --absent "'서버 연결' 탭은 [서버 설정 적용]으로 저장해요" "저장 안 된 변경 있음"
& $PY "<스크래치>\c5c6run.py" $B $A s_en --shots --expect 9 --seconds 170 --log-has @OK @FOOT --log-lacks @BAD -- -uilang en -uitextdump "$A\s_en.json" @PP @TS
& $PY "<스크래치>\c5c6check.py" $R "$A\s_en.json" --zero settings/Monitoring settings/Etc settings/Lock settings/Voice settings/Jarvis settings/Guide settings/About --where-has "settings/Jarvis=Turn on Jarvis Mode" "settings/Jarvis=Saves instantly" "settings/Jarvis=You can also turn it on or off from the tray or right-click menu." --where-lacks "settings/Jarvis=Saves instantly when you switch it" "settings/Guide=적용하세요" "settings/About=@" --absent "The 'Server connection' tab saves with [Apply]"
```

Expected: 모든 실행의 `투명 창 검사` 줄이 `통과`(오름 +0.25 미만)이고, 두 실행 모두 `shown 9개`(시작 화면 + 서버 연결·일반 둘·잠금·소리·마이크·자비스·도움말·정보)·`Exception 줄 0개`·종료 코드 0 — 로그에 기동 자가 점검 "일치" 셋(숨김 탭 이름 표 포함)·"고급" 소제목 5곳·배지 풍선 6곳·팝업 머리 10곳·확인 카드 배선 셋·화자 카드·자비스 배선과, **하단 줄 상태**: 서버 연결·일반·소리·마이크·자비스는 "버튼 보임 · [확인] 누를 수 있음"(서버 연결 탭의 [확인]이 더는 잠기지 않는다), 잠금·도움말·정보는 "버튼 숨김"이 있고(`Etcb` 줄도 '보임'이다 — 확인 카드를 펼치지 않았다), 표지 없는 줄·결손·확인 카드 결손·옛 새 대화 카드 오류 줄은 없다; c5c6check 둘 모두 종료 코드 0 — **`settings/Monitoring`·`settings/Etc`·`settings/Lock`·`settings/Voice`·`settings/Jarvis`·`settings/Guide`·`settings/About`의 금지어 0건**(손댄 탭의 기본 보기 — '전'은 준비 Step 8의 수), 자비스 탭에 켜기 줄·'바로 저장' 배지 글·새 안내 줄이 있고 옛 안내 앞 문장이 없으며, 하단 줄에 [서버 설정 적용] 안내가 없다(옛 글 "저장 안 된 변경 있음"도 없다); 도움말 탭 내장 요약본(`-guidebuiltin` — 영어 화면도 한국어 본문)에 새 저장 방식 글이 있고 "적용하세요"가 없으며, 정보 탭 글에 주소 글자('@')가 없다(Task 0b — 옛 주소 줄은 숨어 있다).

- [ ] **Step 6: 실빌드 — 고급 보기(한국어·영어): 서버 연결 카드 꼬리, 자비스 허용 목록**

```powershell
& $PY "<스크래치>\c5c6run.py" $B $A a_ko --shots --expect 4 --seconds 150 --log-has @OK "[DebugArgs] -settingstab Server 하단 줄 — 버튼 보임 · [확인] 누를 수 있음" --log-lacks @BAD -- -uiview advanced -uitextdump "$A\a_ko.json" @PP @TSA
& $PY "<스크래치>\c5c6check.py" $R "$A\a_ko.json" --where-has "settings/Monitoring=포트 번호" "settings/Monitoring=고급" "settings/Jarvis='다시 묻지 않기'로 허용한 것" "settings/Jarvis=모두 지우기" --where-lacks "settings/Monitoring=서버 설정 적용"
& $PY "<스크래치>\c5c6run.py" $B $A a_en --shots --expect 4 --seconds 150 --log-has @OK --log-lacks @BAD -- -uiview advanced -uilang en -uitextdump "$A\a_en.json" @PP @TSA
& $PY "<스크래치>\c5c6check.py" $R "$A\a_en.json" --where-has "settings/Monitoring=Port" "settings/Monitoring=Advanced" "settings/Jarvis=Allowed with 'Don't ask again'" "settings/Jarvis=Clear all"
```

Expected: 모든 실행의 `투명 창 검사` `통과`, 두 실행 모두 `shown 4개`(시작 화면 + 서버 연결 위·아래·자비스 아래)·`Exception 줄 0개`·종료 코드 0, c5c6check 둘 모두 종료 코드 0 — 서버 연결 탭 고급 보기에 '포트 번호'와 그 앞 "고급" 소제목이 있고 [서버 설정 적용]이 없다(그림 `a_ko_03_settingstab_Serverb.png` — 연결 카드 맨 아래가 "고급" 소제목 → '포트 번호'), 자비스 고급 '기록' 구역에 허용 목록 줄과 [모두 지우기]가 있다(확인 카드는 접혀 있다). 고급 보기의 금지어(기술 이름 — 검사 대상이 아니다, 스펙 §5-1)는 수만 보고에 적는다.

- [ ] **Step 7: 실빌드 — 새 확인 창 미리보기(한국어·영어, 고급 보기)**

```powershell
& $PY "<스크래치>\c5c6run.py" $B $A c_ko --shots --expect 10 --seconds 200 --log-has @OK @CFOOT --log-lacks @BAD -- -uiview advanced -uitextdump "$A\c_ko.json" @PP @CP
& $PY "<스크래치>\c5c6check.py" $R "$A\c_ko.json" --zero confirm/ --where confirm/reset confirm/lock confirm/reboot confirm/voice confirm/jarvis confirm/language confirm/mapdelete confirm/mapgroup confirm/logfail --where-has "confirm/reset=설정을 처음 상태로 되돌릴까요?" "confirm/lock=화면을 잠글까요?" "confirm/reboot=서버를 다시 시작할까요?" "confirm/voice=내 목소리 등록을 지울까요? 지우면 다시 모든 목소리에 반응해요." "confirm/voice=등록 지우기" "confirm/jarvis=기억해 둔 허용 3개를 지울까요?" "confirm/jarvis=모두 지우기" "confirm/language=언어 바꾸기" "confirm/language=언어를 바꾸면 앱이 다시 시작돼요." "confirm/language=저장하고 다시 시작" "confirm/mapdelete=자동으로 만든 표정·모션 파일 33개를 지울까요?" "confirm/mapdelete=지우기" "confirm/mapgroup=부위를 지울까요? 이 부위에 연결한 터치 반응도 함께 사라져요." "confirm/mapgroup=삭제" "confirm/logfail=대화 기록을 지우지 못했어요." "confirm/logfail=관리 패널 '데이터' 탭에서 확인해 주세요." --where-lacks "confirm/language=버리기"
& $PY "<스크래치>\c5c6run.py" $B $A c_en --shots --expect 10 --seconds 200 --log-has @OK @CFOOT --log-lacks @BAD -- -uiview advanced -uilang en -uitextdump "$A\c_en.json" @PP @CP
& $PY "<스크래치>\c5c6check.py" $R "$A\c_en.json" --zero confirm/ --where-has "confirm/voice=Delete your voice enrollment?" "confirm/voice=Delete enrollment" "confirm/jarvis=Clear the remembered approvals (3)?" "confirm/jarvis=Clear all" "confirm/language=Change language" "confirm/language=Save and restart" "confirm/mapdelete=Delete the auto-created expression and motion files (33)?" "confirm/mapdelete=Delete" "confirm/mapgroup=part? The touch reactions linked to it go too." "confirm/logfail=Couldn't delete the chat history." --where-lacks "confirm/language=Discard"
```

Expected: 모든 실행의 `투명 창 검사` `통과`, 두 실행 모두 `shown 10개`(시작 화면 + 미리보기 아홉 — `[DebugArgs] -confirmpreview <이름> shown`)·`Exception 줄 0개`·종료 코드 0 — 로그에 설정 창 카드 다섯 모두 "하단 줄 — 버튼 숨김"(확인 카드가 펼쳐진 동안 하단 [확인]·[취소]가 숨었다 — 잠금 탭은 원래 숨김)이 있고 카드 결손·건너뜀 줄은 없다; c5c6check 둘 모두 종료 코드 0 — **`confirm/…` 자리의 금지어 0건**(새 확인 창과 대화 기록 창 — 실패 줄을 띄운 창 전체), 아홉 자리가 모두 있고 각 카드의 본문·버튼 글이 스펙 표대로이며, 언어 바꾸기 카드에 [버리기]가 없다. 표정·모션 창 미리보기의 수·이름은 지금 캐릭터의 것이다 — 만든 파일 수(없으면 예시 33 — 자동 생성 한 벌의 수)와 첫 부위 이름(부위가 없을 때만 '그룹 1' — 확인용 빌드의 기본 캐릭터는 부위가 있어 'Head'가 나온다), 그래서 부위 글은 이름 뒤 글로 본다; 수가 33이 아니면 그 수를 적고 넘어간다. 대화 기록 창의 실패 줄은 대화 목록 안(사용자 데이터 표지 — 글 쏟기가 건너뛴다)에 붙으므로 미리보기가 그 줄의 글을 따로 모은다(Task 5 — `ShowDeleteAllFailedNotice`가 돌려준 줄). 그림은 Task 7 Step 1이 본다.

- [ ] **Step 8: 실빌드 — 영어 실패 알림 제목과 ✕(한국어·영어)**

```powershell
& $PY "<스크래치>\c5c6run.py" $B $A al_ko --shots --expect 3 --seconds 150 --log-has "[UiBootstrap] 팝업 머리 ✕ 여백 10곳" --log-lacks @BAD -- -uitextdump "$A\al_ko.json" @PP @AL
& $PY "<스크래치>\c5c6check.py" $R "$A\al_ko.json" --zero alert/ --where-has "alert/character=캐릭터 가져오기"
& $PY "<스크래치>\c5c6run.py" $B $A al_en --shots --expect 3 --seconds 150 --log-has "[UiBootstrap] 팝업 머리 ✕ 여백 10곳" --log-lacks @BAD -- -uilang en -uitextdump "$A\al_en.json" @PP @AL
& $PY "<스크래치>\c5c6check.py" $R "$A\al_en.json" --zero alert/ --where-has "alert/character=Import character"
```

Expected: 모든 실행의 `투명 창 검사` `통과`(이 실행에는 `-settingstab`이 없다 — 첫 `[DebugArgs] -characteralert shown` 줄에서 잰다), 두 실행 모두 `shown 3개`(시작 화면 + 접힌 알림 + 펼친 알림)·`Exception 줄 0개`·종료 코드 0, c5c6check 둘 모두 종료 코드 0(알림 글 금지어 0 — C4a 끝 그대로). 그림 `al_en_02_characteralert.png`는 Task 7 Step 1이 '전' `bal_en_02_…`과 나란히 본다(제목과 ✕ 사이 틈).

- [ ] **Step 9: 정리**

스크래치 빌드만 끈다(경로로 골라 사용자 앱을 끄지 않게):

```powershell
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c5c6build*" } | Stop-Process
Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue
```

Expected: 마지막 줄이 비어 있다. 빌드 폴더의 `settings.json`·로그는 Task 7 끝에 지운다.

---

### Task 7: '전'·'후' 캡처 보기(같은 머리 두 번·잘린 글 찾기 포함), 금지어 수(보고용), 정리, 사용자 실측 점검표

스펙 §10-5·§11: 화면이 바뀌는 단계마다 '후' 세트를 찍는다 — 이 단계는 설정 창 서버 연결(기본·고급 아래)·일반(위·아래)·잠금·소리·마이크·자비스(기본 위·고급 아래)·도움말·정보 × 한국어·영어, 새 확인 창 아홉(고급 보기 × 한국어·영어), 영어·한국어 실패 알림. 캡처는 창 사각형만(`--shots`) — 화면에 사용자의 다른 창이 비칠 수 있으므로 캡처·글 쏟기 파일은 스크래치에만 두고 커밋하지 않으며 보고에도 옮기지 않는다.

**Files:** (코드 변경 없음 — 결과는 보고만)

- [ ] **Step 1: '전'·'후' 나란히 보기 — 같은 머리가 잇달아 두 번 나오지 않는다, 바뀐·새 줄의 글이 잘리거나 갈라지지 않는다**

`<스크래치>\c5c6out\before\`(준비 Step 8)와 `<스크래치>\c5c6out\after\`(Task 6)의 같은 자리 그림을 열어 본다(번호는 `shown` 차례 — '전' `b_ko_02_settingstab_Server.png` ↔ '후' `s_ko_02_settingstab_Server.png` 꼴). 글 쏟기는 한 화면의 같은 글을 하나로 모으므로(`Layout/UiTextDumpModel`) 겹친 머리는 그림으로만 보인다 — **손댄 모든 탭·창의 맨 위 그림(서버 연결·일반·잠금·소리·마이크·자비스·도움말·정보, 언어 바꾸기 카드·표정·모션 창·대화 기록 창 — 한국어·영어)에서 같은 글의 머리가 잇달아 두 번 나오지 않는다.** 그리고 C4cd가 그림에서 찾은 것(옛 칸에서 새 이름이 글자 사이로 갈라졌다)처럼 **바뀐·새 줄의 글이 칸에서 잘리거나 갈라지지 않는다**(한국어·영어 모두):
- 서버 연결(`…_02_settingstab_Server`): 하단 줄에 [확인]·[취소]가 보이고 [확인]이 흐리지 않다(전에는 흐린 [확인]과 안내 줄 "'서버 연결' 탭은 [서버 설정 적용]으로 저장해요"가 있었다 — 이제 없다). 고급(`a_…_03_settingstab_Serverb` — 페이지 맨 아래까지 내린 그림): 맨 위 '포트 번호' 줄 바로 아래가 다음 카드 '서버 상태 확인'이고 [서버 설정 적용] 줄이 없다(전 `ba_ko_03_…`은 맨 위가 [서버 설정 적용]). 그 위의 "고급" 소제목은 그림 밖이라 글 쏟기(`settings/Monitoring=고급`)로 본다.
- 잠금(`…_Lock`): 하단 [확인]·[취소]가 없다(전에는 있었다). 도움말·정보(`…_Guide`·`…_About`): 하단 버튼 없음(전과 같다). 도움말 요약본의 '설정 창' 절에 새 저장 방식 글([확인]·[취소] 대괄호·서버 연결 탭도 [확인]·잠금·도움말·정보·개발자 도구에는 [확인]·[취소]가 없다·'바로 저장' 카드와 줄은 [취소]로 되돌릴 수 없다)이 그림 안에 있으면 본다(글이 길어 아래가 잘릴 수 있다 — 그 절이 그림 밖이면 글 쏟기의 `--where-has`로 대신한다). 정보 탭에 '문의' 머리·주소 줄이 없다(Task 0b).
- 일반(`…_Etc`·`…_Etcb`)·소리·마이크(`…_Voice`): 하단 [확인]·[취소]가 보인다(확인 카드를 펼치지 않았다). 소리·마이크 '내 목소리' 카드의 [지우기]는 기본 보기 그림(`…_Voice` — 맨 위는 스피커·마이크 카드)에는 없고 확인 창 그림 `c_…_05_confirmpreview_voice`에 보인다 — 확인용 빌드는 서버가 꺼져 등록이 없어 꺼져 있으니 글자가 흐린 색이다(전에는 꺼진 채 빨강 — C4b 검토 M5).
- 자비스(`…_Jarvis`): 카드 머리 '자비스 모드' → 회색 "말로 컴퓨터 일을 시켜요." → '자비스 모드 켜기' 줄(오른쪽에 둥근 '바로 저장' 배지, 그 오른쪽에 스위치 — 배지가 스위치·줄 이름과 겹치지 않고 줄 이름이 한 줄이다: 영어 'Turn on Jarvis Mode'·'Saves instantly'도) → 회색 "트레이·우클릭 메뉴에서도 켜고 끌 수 있어요."(전 `b_…_Jarvis`는 배지 없이 "켜고 끄면 바로 저장돼요. 트레이·…"). 배지 모양이 다른 탭 카드 머리의 배지(예: 잠금 탭 카드 머리)와 같다. 고급 '기록' 구역("'다시 묻지 않기'로 허용한 것" 줄과 [모두 지우기], 그 아래 "아직 없어요" 꼴의 목록 글)은 확인 창 그림 `c_…_06_confirmpreview_jarvis`에 보인다(`a_…_04_settingstab_Jarvisb`는 페이지 맨 아래 — 파일 색인·캐릭터 말투, 전과 같다).
- 확인 창(`c_…` — 고급 보기, 번호는 미리보기 차례 `c_ko_02_confirmpreview_reset.png`~`c_ko_10_confirmpreview_logfail.png`):
  - `reset`(일반 탭 맨 아래)·`lock`(잠금)·`reboot`(서버 연결 맨 아래)·`voice`·`jarvis`: 펼친 확인 카드가 보이고 **하단 [확인]·[취소]가 없다**(카드의 [취소] 한 벌만 — 전에는 '설정 초기화' 카드에서 두 벌이었다). `voice`: '내 목소리' 카드 안, [지우기] 줄 바로 아래 카드 — 글 "내 목소리 등록을 지울까요? …"가 카드 안에서 감겨 끝까지 보이고(잘리지 않는다), 아래 줄(엄격도)과 겹치지 않는다, [등록 지우기]는 빨강, **카드의 버튼 줄까지 창 안에 다 보인다**(창 아래 끝에 걸리지 않는다 — `jarvis`도). `jarvis`: 기록 구역의 허용 목록 아래 카드 "기억해 둔 허용 3개를 지울까요? …", [모두 지우기]는 보통 색(빨강이 아니다).
  - `language`: 설정 창을 덮는 모달 — 머리 '언어 바꾸기', 본문 두 문장, 버튼 [취소]·[저장하고 다시 시작] 둘(가운데 [버리기] 자리는 비었다 — 버튼 글이 버튼 안에 들어간다, 영어 'Save and restart'도), 오른쪽 위 ✕와 머리 글 사이에 틈.
  - `mapdelete`·`mapgroup`: 표정·모션 창 맨 아래 확인 카드 — 글이 줄 안에서 감겨 끝까지 보이고(씬의 줄 높이 40에서 잘리지 않는다; 글자 색은 씬 카드의 원래 빨강 그대로), [지우기]·[삭제]는 빨강, [취소]는 그대로, **버튼 글이 버튼 안에 다 들어간다**(영어 'Delete'·'Cancel'이 서너 줄 글 옆에서 'D…'로 줄지 않는다 — 글이 남는 폭에서 감긴다). 부위 이름은 기본 캐릭터의 첫 부위('Head').
  - `logfail`: 대화 목록 끝(목록이 짧으면 마지막 줄 — 확인용 빌드는 "서버 연결을 기다리는 중…" — 바로 아래)의 주황 글("대화 기록을 지우지 못했어요. …" — 서너 줄로 감겨 잘리지 않는다).
- 실패 알림(`al_en_02_characteralert.png` ↔ 전 `bal_en_02_…`): 제목 "Import character"와 오른쪽 위 ✕ 사이에 틈이 있다(전에는 닿아 보였다); 제목은 가운데 정렬 그대로 — 좌우를 ✕ 자리(48px)씩 비운 칸에 다 들어가지 않으면 글자가 조금 작아지거나 두 줄로 감긴다(이 판은 폭 300이라 영어 제목은 작아질 수 있다 — 잘리거나 ✕와 겹치지 않으면 된다). 한국어(`al_ko_02_…`)도 제목 "캐릭터 가져오기"와 ✕ 사이에 틈.

이상하면(겹침·잘림·글자 사이 갈라짐·빈 네모 글자·같은 머리 두 번·하단 버튼이 남음) 무엇이 어디서 그런지 보고에 적는다 — 고칠 것이면 그 Task 꼴의 커밋으로 고치고 Task 6을 다시 돈다.

- [ ] **Step 2: 금지어 수 — '전'과 견주기(보고용)**

준비·Task 6의 글 쏟기 파일로(새 셸이어도 돌게 변수를 다시 정한다):

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
foreach ($n in "b_ko", "b_en", "ba_ko", "bal_en") { & $PY "<스크래치>\c5c6check.py" $R "<스크래치>\c5c6out\before\$n.json" }
foreach ($n in "s_ko", "s_en", "a_ko", "a_en", "c_ko", "c_en", "al_ko", "al_en") { & $PY "<스크래치>\c5c6check.py" $R "<스크래치>\c5c6out\after\$n.json" }
```

Expected: 모두 종료 코드 0(표지 없는 줄 0). 보고에 아래 꼴의 표를 적는다(자리별 수는 c5c6check의 `자리별:` 줄 — 기본 보기와 새 확인 창이 끝 기준):

| 모음 | 전(C4cd 끝 — 준비 Step 8) | 후(C5·C6) | 비고 |
|---|---|---|---|
| 서버 연결·일반·잠금·도움말·정보 기본 한국어·영어 | … | 0 · 0 | 하단 줄 안내 "'서버 연결' 탭은 [서버 설정 적용]으로 저장해요"가 사라졌다(금지어는 아니었다) |
| 소리·마이크·자비스 기본 한국어·영어 | … | 0 · 0 | 자비스 켜기 줄 배지·안내 줄 |
| 새 확인 창(`confirm/…` 아홉) 한국어·영어 | (없음 — 확인 없이 지웠다) | 0 · 0 | 대화 기록 창 전체(실패 줄을 띄운 창) 포함, 표정·모션 창은 확인 카드만 |
| 실패 알림(`alert/character`) 한국어·영어 | 0 | 0 · 0 | 제목 좌우 여백만 바뀌었다 |
| 고급 한국어·영어(`a_…`) | … | … | 기술 이름 — 검사 대상 아님 |
| 정적 게이트 | 51 + 예외 7 | 50 + 예외 7 | 기준치 −1("이 동작만 기억합니다") |

표정·모션 창의 나머지 글(파일 이름·'매핑' 등 — C4a 끝 29건)은 이 단계의 끝 기준이 아니다(C8 몫 — 이 단계는 그 창에 확인 카드만 더했다).

- [ ] **Step 3: 정리**

스크래치 빌드가 남았으면 끄고(Task 6 Step 9와 같다), 빌드 폴더의 확인용 설정·사본 제품의 레지스트리(실빌드의 키와 사본 프로젝트 EditMode 실행이 남긴 에디터 키)·LocalLow를 지운다(이름 끝이 `OpenMascotAI C5C6 Check`인 것만 — 사용자 앱의 `…\OpenMascotAI` 키·폴더는 있는지만 본다):

```powershell
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c5c6build*" } | Stop-Process
Remove-Item "<스크래치>\c5c6build\settings.json" -ErrorAction SilentlyContinue
Remove-Item "HKCU:\Software\MelissaIndustry\OpenMascotAI C5C6 Check" -Recurse -ErrorAction SilentlyContinue
Remove-Item "HKCU:\Software\Unity\UnityEditor\MelissaIndustry\OpenMascotAI C5C6 Check" -Recurse -ErrorAction SilentlyContinue
Remove-Item "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI C5C6 Check" -Recurse -ErrorAction SilentlyContinue
Test-Path "<스크래치>\c5c6build\settings.json", "HKCU:\Software\MelissaIndustry\OpenMascotAI C5C6 Check", "HKCU:\Software\Unity\UnityEditor\MelissaIndustry\OpenMascotAI C5C6 Check", "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI C5C6 Check"
Test-Path "HKCU:\Software\MelissaIndustry\OpenMascotAI", "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI"
Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue
```

Expected: 첫 `Test-Path` 넷 모두 `False`; 둘째 줄은 사용자 앱의 것 — 있으면 `True`(지우지 않았다 — 있는지만 본다; 이 PC에서 사용자 앱을 쓰지 않았으면 `False`일 수 있다); 마지막 줄은 비어 있다. 정션 `%TEMP%\omac7`·`%TEMP%\omac7b`는 다음 단계가 쓸 수 있으니 그대로 둔다(지울 때는 `cmd /c rmdir "%TEMP%\omac7"` — 정션만 지워지고 스크래치 사본은 남는다). 캡처·글 쏟기 파일은 커밋하지 않는다. `git status --short`에 이 계획의 커밋 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

- [ ] **Step 4: 사용자 실측 점검표(보고에 그대로 싣는다)**

이 단계는 설정 창의 저장 방식(하단 줄·서버 연결 탭·언어·'바로 저장' 표시)과 확인 창·위험한 동작(내 목소리·자비스 허용·표정·모션 창·트레이 새 대화·대화 기록 창·팝업 제목)이 바뀐다. 무인 확인(Task 6)은 아무것도 누르지 않고 서버가 꺼진 채 보므로, 누르고 저장하고 지우는 것과 서버가 켜진 상태는 사용자가 실제 앱(빌드)에서 본다:

0. 관리 패널 홈 '켜는 방법' 카드(Task 0a): 안내가 "캐릭터 앱은 따로 켭니다 — 캐릭터 앱 설정 '일반' 탭의 'Windows를 켜면 함께 켜기' 칸을 켜 두면 Windows에 로그인할 때 함께 켜집니다"(조사 '을'이 이름에 붙지 않는다 — 영어 화면은 전과 같다). 캐릭터 앱 정보 탭(Task 0b): 배너 → 이름과 버전 → 소개 → 링크 넷 → 개발자 표기 → 라이선스 → '▸ 사용한 라이브러리'이고, 옛 '문의' 머리와 주소 줄이 없다(전과 같은 모습). 도움말 탭(인터넷이 될 때도 원격 문서를 받지 못하면 보이는 요약본): '설정 창' 절이 새 저장 방식([확인]·[취소], 서버 연결 탭도 [확인], 저장할 것이 없는 탭, '바로 저장' 카드와 자비스 줄, 언어를 바꾸면 다시 시작할지 묻는다)을, '문제 해결' 절이 "…서버 주소를 확인하고 [확인]을 누르세요"를 말한다.
1. 서버 연결 탭: [서버 설정 적용] 버튼이 없다. 서버 주소·접속 코드(고급 보기면 포트도)를 바꾸고 아래 [확인] → 창이 닫히고 다시 연결된다(상태등이 잠깐 끊겼다 이어진다). 이 탭에서도 하단 [확인]을 누를 수 있고, 하단에 "'서버 연결' 탭은 …" 줄이 없다. 시작 화면의 [서버 주소 바꾸기]·[접속 코드 넣기]로 넘어와 고친 칸도 [확인]으로 저장된다. 고급 보기의 연결 카드 맨 아래는 "고급" 소제목 → '포트 번호'.
2. 잠금 탭: 하단 [확인]·[취소]가 없다(다른 탭에서 바꾼 것이 있으면 "저장하지 않은 변경이 있어요"만 보인다). [잠그기]·'앱을 켤 때 잠그기'·비밀번호 바꾸기는 전과 같이 바로 저장되고, 잠금 동작도 전과 같다.
3. 확인 카드와 하단 줄: 일반 탭 맨 아래 '설정 초기화' [초기화] → 확인 카드가 펼쳐진 동안 하단 [확인]·[취소]가 숨고(취소 버튼이 카드의 것 한 벌), 카드의 [취소]로 접으면 다시 보인다. 서버 연결 탭(고급) [서버 다시 시작]·잠금 탭 [잠그기]의 카드도 같다(실제로 다시 시작·잠그지 않아도 된다 — 카드만 보고 [취소]).
4. 언어(일반 탭): 언어를 English로 바꾸고 [확인] → '언어 바꾸기' 카드("언어를 바꾸면 앱이 다시 시작돼요. 지금 저장하고 다시 시작할까요?"). [취소] → 카드만 접히고 설정 창에 그대로(언어 칸은 English인 채 — 아직 저장되지 않았다). 다시 [확인] → [저장하고 다시 시작] → 앱이 다시 시작되고 영어 화면. ✕로 닫으려다 '저장하지 않고 닫을까요?' 카드에서 [저장하고 닫기]를 눌러도 같은 카드가 먼저 뜬다. 언어를 바꾸지 않은 [확인]은 묻지 않는다. 다시 한국어로 되돌릴 때도 같은 카드(영어 'Change language'·'Save and restart').
5. '바로 저장' 표시: 자비스 탭 '자비스 모드 켜기' 줄 오른쪽에 '바로 저장' 배지(스위치와 겹치지 않고 줄 이름이 잘리지 않는다 — 영어도), 그 아래 "트레이·우클릭 메뉴에서도 켜고 끌 수 있어요."; 스위치를 켜고 끈 뒤 [취소]로 닫아도 그 값이 남는다(바로 저장). 배지에 마우스를 올리면 잠시 뒤 풍선 "누르는 즉시 저장돼요. [취소]로 되돌릴 수 없어요." — 캐릭터·크기·감정 이미지(캐릭터 탭)·잠금·비밀번호 바꾸기(잠금 탭) 카드 머리 배지도 같다. 목록을 스크롤해 배지가 위로 가려진 자리(제목줄 근처)에 마우스를 두면 풍선이 뜨지 않는다.
6. 내 목소리(소리·마이크 — 서버가 켜진 채, 목소리를 등록해 둔 상태): [지우기](빨강) → 그 줄 바로 아래 확인 카드 "내 목소리 등록을 지울까요? 지우면 다시 모든 목소리에 반응해요. 다시 쓰려면 문장 5개를 다시 읽어야 해요." [취소]/[등록 지우기](빨강); [취소]는 아무것도 지우지 않는다; [등록 지우기] → 지워지고 상태가 '등록 안 됨'으로. 등록이 없으면 [지우기]가 흐린 색이다(빨갛지 않다 — M5). 가능하면(M2): 카드를 펼친 채 서버를 끄고 [등록 지우기] → "등록을 지우지 못했어요…" 꼴의 실패 글이 남고 '등록됨'으로 덮이지 않으며, 고급 보기의 마지막 판정 줄도 그대로다.
7. 자비스 고급 '기록' 구역: "'다시 묻지 않기'로 허용한 것" [모두 지우기] → 기억한 허용이 있으면 그 수와 함께 확인 카드("기억해 둔 허용 N개를 지울까요? 다음부터 그 일들도 한 번 더 물어봐요." [취소]/[모두 지우기] — 빨강 아님), [모두 지우기] → 목록이 "아직 없어요"; 기억한 것이 없으면 카드 없이 그대로. '최근 실행 기록 (20건)' [지우기]는 확인 없이 지운다(진단용 — 스펙 §9-3).
8. 자비스 확인 패널: 확인이 필요한 일을 시키면 뜨는 확인 창의 '다시 묻지 않기' 아래 작은 글이 "이 동작만 기억해요".
9. 표정·모션 창(Live2D 캐릭터): [표정·모션 만들기]로 만든 뒤 [만든 표정·모션 삭제] → 창 맨 아래 확인 카드 "자동으로 만든 표정·모션 파일 N개를 지울까요? 연결도 풀려요. …" [지우기](빨강)/[취소] — [취소]는 지우지 않고, [지우기]는 전처럼 지운다(N은 실제 파일 수). 부위 그룹의 [삭제] → "'그룹 이름' 부위를 지울까요? 이 부위에 연결한 터치 반응도 함께 사라져요." [삭제](빨강). [폴더 파일로 자동 배정] → 전과 같은 확인 글과 [다시 배정](빨강 아님). 확인 카드를 펼쳐 둔 채 다른 칸을 바꿔 창이 다시 채워지면 카드가 접힌다. 긴 글(특히 영어)이 카드 안에서 잘리지 않는다.
10. 트레이·우클릭 '새 대화 시작' → 확인 카드 없이 바로 시작, 말풍선 "새 대화를 시작했어요. 이전 대화는 대화 기록 창 왼쪽 목록에 있어요."; 대화 기록 창이 열려 있으면 다시 읽어 왼쪽 목록에 이전 대화가 있다.
11. 대화 기록 창 [전체 삭제]가 실패하면(만들기 — 서버의 자동 백업이 켜져 있고 백업 폴더에 쓸 수 없게 하거나, 확인 카드에서 [삭제] 직전에 서버를 끈다) 말풍선 대사(전과 같다)와 함께 창 맨 아래 주황 글 "대화 기록을 지우지 못했어요. 연결이 끊겼거나, 자동 백업이 켜져 있는데 지우기 전 백업을 만들지 못했을 수 있어요(그때는 지우지 않아요). 관리 패널 '데이터' 탭에서 확인해 주세요." — 관리 패널에 '데이터' 탭이 있다; 목록을 다시 읽으면(창을 닫았다 열기) 사라진다.
12. 영어 화면: 팝업 제목이 오른쪽 위 ✕에 닿지 않는다 — 캐릭터 가져오기 실패('Import character'), 표정·모션 창 알림('Auto-assign from folder files'·'Create expressions/motions' — 긴 제목은 글자가 줄거나 두 줄로 감긴다), 설정 창 닫기 확인('Notice'), 언어 바꾸기('Change language'). 확인 카드 글·버튼이 잘리지 않는다.
13. 알고 있는 과도기(다음 단계): 표정·모션 창의 '바로 저장' 표시·맨 위 안내·오류 글 해요체(C8 — 그 창의 오류 알림은 아직 '…없습니다' 꼴), 트레이·창 이름('로그'·'조용한 모드'·'마스코트 표시' 등 — C7)과 대화 기록 창 삭제 확인 카드의 '로그 창' 글(C7), 언어를 다시 시작 없이 바꾸기(2단계), 기본 비밀번호가 화면에 보이는 것·'비밀번호를 잊었나요?'로 잠금이 풀리는 것(2단계 잠금 보안), 시작 화면의 'VAD 모델 내려받는 중'(C9), 대화 기록 삭제 실패의 정확한 이유(서버 사유 코드 — 2단계).

---

## 이 계획에서 정한 것(스펙이 정하지 않은 부분)

- **Task 나눔(준비 + 8개)**: 준비('전' 세트) → C4cd 검토 후속(0 — 커밋 둘: 0a 관리 패널 '켜는 방법' 조사, 0b 정보 탭 연락처 줄) → C5 하단 줄 규칙·서버 연결 탭 저장(1) → C5 언어 바꾸기 확인·'바로 저장' 표시(2) → C6 순수 쪽(3) → C6 런타임(4) → 검사 인자 `-confirmpreview`(5) → 전체 확인(6) → '전'·'후' 캡처·표·정리·점검표(7). C5와 C6를 한 계획으로 묶었다 — 무거운 Unity 확인(빌드·실빌드·캡처)을 한 번에 돌리려고(조정자 지시). Task 1은 순수 판정과 그것을 부르는 하단 줄 표시기·서버 탭 배선을 한 커밋에 둔다 — 판정의 모양(`Decide`의 둘째 인자·상태 종류)이 바뀌어 GUI 호출이 같은 커밋에서 따라가야 Assembly-CSharp가 컴파일되고, 그래야 Task 1의 EditMode가 돈다(계획을 쓰며 무대를 '순수 → 런타임'으로 나눴다가 이 까닭으로 다시 나눴다 — 계획 검증 기록). 각 Task의 커밋은 컴파일되고 앱이 일관되게 동작한다(서버 연결 탭의 [서버 설정 적용]을 숨기는 커밋이 그 탭의 [확인]도 푼다).
- **C4cd 검토 후속의 자리(조정자 지시)**: 화면과 상관없는 둘은 Task 0(커밋 둘 — 따로 내보낼 수 있다), 화면을 고치는 둘은 그 화면의 Task에 — M2(도움말 요약본의 저장 방식 글)는 Task 1(하단 줄·서버 연결 탭)과 Task 2(자비스 줄 '바로 저장'·언어 확인 — 각 커밋의 요약본이 그 커밋의 화면과 맞게), M3(옛 팝업을 여는 죽은 길과 트레이 경로 주석)는 같은 파일(`UiRuntimeBootstrap.Tray`)을 고치는 Task 4. 경로 주석은 원래 트레이 이름 단계(C7) 몫이었으나 Task 4로 옮겼다 — 도움말 요약본의 트레이 절과 트레이 이름은 C7 그대로(게이트 예외 둘도).
- **0a 조사(I1)**: 이름 뒤에 고정 낱말('칸')을 두어 조사가 이름의 받침에 기대지 않게 했다(관리 패널 기기 연결 탭 "'{1}' 칸에 넣으세요"와 같은 꼴) — 조사를 고르는 함수(을/를)를 두지 않은 것은 이름이 번역 표를 거쳐 영어가 되면 쓸모가 없고, 지금 '{N}'+조사 자리는 모두 값에 맞기 때문이다(조정자 대조 — 일반 검사 테스트도 두지 않는다). 영어는 그대로(옛 키의 영어를 새 키에 `fill web`).
- **0b 연락처 줄(M1)**: 숨기기를 `Build`에서 `Install`의 맨 앞(카드를 찾은 직후, 쓰는 줄 검사 앞)으로 옮기고 목록을 이름 상수 하나(`ContactRows`)로 — 배치가 생략돼도 주소 줄은 숨는다. 줄 이름 테스트(`Settings/AboutCardSceneTests`)는 Assembly-CSharp의 `AboutTabView`를 부를 수 없어 같은 이름을 테스트에 적고 MainScene YAML(`RowTemplateSceneTests`와 같은 읽기 — 정보 카드와 자식은 씬에 직접 있는 오브젝트다)과 맞춘다. 라이브러리 줄 넷은 없으면 건너뛰는 줄이라 고정하지 않았다. 지금 씬을 지키는 테스트라 빨강 단계가 없다(계획에 그렇게 적었다).
- **도움말 요약본(M2) 테스트의 자리**: 요약본(`GUI/Guide/GuideViewer.Sections`)은 Assembly-CSharp라 EditMode 테스트가 부를 수 없다 — 가장 가벼운 맞춤은 그 소스 파일을 글로 읽어 '바로 저장' 배지 글 상수(`SettingsLayoutSpec.SaveInstantlyBadge` — 순수 Settings)를 품는지 보는 EditMode 테스트다(`UiText/GuideSummaryTextTests` — 이 테스트 어셈블리는 Settings를 이미 참조한다; MainScene·`package-release.ps1`을 글로 읽는 테스트와 같은 길). `scripts/ui` 파이썬 정적 테스트는 C# 상수를 다시 정규식으로 읽어야 해서 두 곳에 같은 글이 생긴다 — 쓰지 않았다. 같은 테스트가 버튼 대괄호([확인]·[취소])와 옛 "…적용하세요"가 없는지도 봐서 Task 1에 빨강 단계가 생긴다. 대괄호는 화면 버튼에만 — [확인]·[취소]·[표정·모션 설정]·[소리 테스트]·[비밀번호를 잊었나요?](잠금 화면 버튼); 탭·칸·카드·표시 이름('캐릭터' 탭·'소리 나올 장치'·'설정 초기화'·'바로 저장'·'고급 설정 보기' 등)과 트레이 메뉴 항목은 작은따옴표 그대로. 'X나 Esc'는 키·글리프 이름이라 그대로 두었다.
- **M3 죽은 길**: 지운 셋(`TurnResetMenu`·`AlertDisplayReset`·`OnLockAlertDimmer`)은 씬·프리팹 어디에도(프리팹 인스턴스 수정 값 포함) 이름이 없고 코드에서 부르는 곳은 `TurnResetMenu → AlertDisplayReset` 하나뿐이었다. 직렬화 칸 둘과 닫는 길 둘(`OffAlertDisplay`·`OffLockAlertDimmer`)은 씬의 프리팹 인스턴스 수정 값(`value: OffAlertDisplay`·`value: OffLockAlertDimmer` — onClick)이 부르므로 남겼다(Task 4의 찾기가 그 두 줄을 보인다).
- **"인라인 확인 카드가 펼쳐져 있다"의 판정(Task 1)**: 설정 창의 확인 카드를 `InlineConfirmCard`가 적어 두고(`Track` — `Create`로 만든 카드는 저절로, 베이크된 '설정 초기화'·잠그기 카드는 배선하는 곳이), 하단 줄 표시기가 `AnyOpen`(적어 둔 카드 가운데 `activeInHierarchy` — 보고 있는 탭의 펼친 카드만; 다른 탭 페이지·닫힌 창·보기로 숨긴 카드는 아니다)을 넘긴다. 다시 재는 시점은 표시기의 기존 규칙(마우스·키 조작 직후·1초마다) 그대로 — 카드를 펼치고 접는 것도 버튼 클릭이라 바로 반영된다(새 이벤트를 만들지 않았다). 파괴된 옛 카드(씬을 다시 읽은 뒤)는 적을 때 걸러진다.
- **저장할 것이 없는 탭의 표(Task 1)**: 순수 어셈블리의 이름 표(`SettingsFooterModel.NoSaveTabNames` — Lock·Guide·About·Debug, `TabsEnum`의 이름)로 두고 `SettingController.IsNoSaveTab(int)`는 그 표를 부른다 — 이 어셈블리는 GUI를 모르므로 이름으로 잇고, 탭 이름을 바꾸고 표를 그대로 두면 하단 줄이 조용히 남으므로 기동 자가 점검(`SettingsLayoutCheck`)이 탭 목록과 대조한다(그 로그 줄 글이 "탭 별칭·페이지 단계·하단 줄 숨김 탭 — 탭과 일치"로 바뀐다). 잠금 탭(잠그기·켤 때 잠그기·비밀번호 바꾸기 — 모두 바로 저장)이 새로 들어간다(스펙 §3-7·§9-1 ⑥).
- **서버 연결 탭 저장(Task 1)**: [서버 설정 적용] 줄은 단계 표에서 `Hidden`(씬에서 지우지 않는다 — `SettingsLayoutBaker`의 카드 서명 행이고 씬을 바꾸지 않는다), 그 탭에서 [확인]을 잠그던 `cycleStatus`는 늘 `false`(씬에 직렬화된 공개 칸이라 이름은 그대로), 숨긴 버튼의 즉시 승격 경로(`ServerSettingApply(true)`)는 씬 onClick 참조라 코드에 남는다. 다시 연결은 [확인]의 기존 커밋 부수효과(`RunCommitSideEffects`)가 한다. 그 줄이 숨어 서버 연결 카드의 포트(고급)가 보이는 줄의 꼬리가 되므로 "고급" 소제목이 하나 늘어난다(4 → 5 — 단계 테스트의 옛 예외 `pendingHidden`을 지웠다).
- **하단 상태 글(Task 1)**: "저장 안 된 변경 있음" → "저장하지 않은 변경이 있어요"(해요체 — 공통 §5). 옛 글을 인용하던 주석 다섯도 맞췄다(옛 베이커 `SettingsSaveUiBaker`의 머리 주석은 재실행 금지 베이커의 기록이라 그대로).
- **'바로 저장' 표시 — 자비스 켜기 줄(Task 2, 조정자 질문)**: 배지가 C4b 안내 줄의 앞 문장 "켜고 끄면 바로 저장돼요."를 대신한다 — 같은 말을 두 번 하지 않도록 안내 줄은 다른 길 "트레이·우클릭 메뉴에서도 켜고 끌 수 있어요."만 남겼다(스펙 §3-3 표의 바뀐 뒤 글 그대로). 배지 모양은 새로 만들지 않고 설정 창의 씬 배지(카드 머리 `ImmediateBadge`)를 복제해 같게 하고, 자리는 스위치 바로 왼쪽(줄 라벨 칸을 148px 줄인다 — 영어 'Saves instantly'까지 들어가는 폭). 풍선 글은 스펙 §5-1의 "누르는 즉시 저장돼요. [취소]로 되돌릴 수 없어요."(관리 패널 '바로 저장' 표시의 풍선과 같은 몫)이고 배지 여섯 모두에 단다. 배지가 스크롤 목록 안이라 `HoverHint`에 '보이는 칸 안에서만' 판정을 더했다(스크롤로 가려진 배지 자리 — 제목줄 근처 — 에서 풍선이 뜨던 것).
- **언어 바꾸기 확인(Task 2)**: 스펙 §9-2대로 닫기 확인 카드 껍데기를 복제한다(처음 물을 때 한 번 — 씬 무변경). [저장하고 다시 시작]은 폭 200(그 이름이 136에 들어가지 않는다), [버리기]는 숨긴다(가운데 자리가 빈다). 닫기 확인 카드의 [저장하고 닫기]도 [확인]과 같은 관문(`OnSettingsApply`)을 지나므로 언어가 바뀌었으면 같은 질문이 이어진다. 판정은 커밋 뒤 다시 시작을 정하는 판정과 같은 조건(둘 다 있고 다를 때 — 저장된 언어가 없으면 다시 시작하지 않으니 묻지 않는다). 껍데기가 없는 씬이면 묻지 않고 저장한다(예전 동작). 다시 시작 없이 바로 바꾸기는 2단계.
- **확인 카드의 자리와 색(Task 4)**: 내 목소리 — '내 목소리' 카드 안, [지우기] 줄 바로 아래; 자비스 — 허용 목록 줄 아래(기록 구역 — 그 구역의 고급 표지를 함께 받아 기본 보기에는 없다); 표정·모션 창 — 그 창의 확인 카드 한 장을 다시 배정·만든 것 지우기·부위 삭제가 함께 쓴다(새 카드를 굽지 않는다 — 씬 무변경; 펼칠 때마다 글·확인 버튼 이름·색·할 일을 바꾸고, 다시 배정의 씬 글·버튼 이름은 번역된 뒤의 글을 Bind 때 기억해 둔다). 카드 안(세로 레이아웃이 자식 높이를 정하지 않는다)에서는 복제 카드에 세로 맞춤을 달아 제 높이를 쓰게 했고, 표정·모션 창 확인 줄은 씬의 고정 높이(40)를 풀어 긴 지우기 글이 잘리지 않게 했다. 확인 글자 색은 스펙 표대로 — 등록 지우기·만든 것 지우기·부위 삭제는 빨강, 허용 지우기·다시 배정은 보통 색. 펼친 카드까지 내릴 때(`InlineConfirmCard.Reveal`)는 카드부터, 그다음 목록을 바로 다시 짜고 잰다 — 무거운 확인의 첫 실빌드에서 카드 안 카드(내 목소리·자비스)의 버튼 줄이 창 아래 끝에 걸려 더했다(한 번의 레이아웃으로는 세로 맞춤 카드의 제 높이가 부모 자리 잡기보다 늦다; 매핑 창 `RebuildLayout`과 같은 차례). 표정·모션 창 확인 카드의 버튼은 펼칠 때마다 최소 폭을 라벨 폭에 맞춘다 — 같은 실빌드에서 영어 'Delete'·'Cancel'이 서너 줄 글 옆에서 'D…'로 잘렸다(씬의 버튼은 최소 폭이 없어 줄의 가로 배치가 0 가까이 줄였다; 이제 글이 남는 폭에서 감긴다). 그 카드의 글자 색(빨강)은 씬 카드의 원래 색 그대로 두었다(C8 — 그 창의 표시를 다루는 단계).
- **확인 카드를 만들지 못하면(Task 4)**: 확인 없이 지우는 배선을 만들지 않는다 — 내 목소리 [지우기]는 늘 꺼지고, 허용 [모두 지우기]는 지우지 않으며 경고 한 줄을 남긴다(설정 초기화·서버 다시 시작과 같은 원칙).
- **허용 지우기 확인은 기억한 것이 있을 때만(Task 4)**: 0개면 카드 없이 목록 줄만 다시 칠한다("0개를 지울까요?"를 묻지 않는다).
- **만든 표정·모션 지우기의 수(Task 4)**: 버튼을 누른 시점의 캐릭터 폴더의 자동 생성 파일 수(`Live2DAutoSet.IsOwnFile` — 원래 파일은 세지 않는다).
- **C4b 검토 M2·M5(Task 4)**: 지우기 실패 — 실패 글과 마지막 판정을 그대로 두고 버튼만 서버 상태로 되돌린다(새 `RefreshButtons` — 상태 글은 건드리지 않는다; 전에는 지우기 결과와 상관없이 판정을 지우고 상태를 다시 읽어 '등록됨'으로 덮었다). 꺼진 [지우기] — 위험색은 누를 수 있을 때만(`UiTheme.DangerLabel` — 순수, 테스트), 꺼지면 흐린 색.
- **새 대화(Task 3·4)**: 트레이·우클릭 '새 대화 시작'은 확인 없이(사용자 결정 2026-10-13 — 이전 대화는 목록에 남아 지워지는 것이 없다), 안내는 이전 대화의 자리를 말한다(대화 기록 창 "+ 새 대화"도 같은 `NewConversationRequest.Notice`를 써 같은 문장 — 스펙 §14-22). 옛 확인 카드(`Dimmers/NewConversationAlert`)는 씬에 남기고(지우려면 베이크 — 스펙 §9-4 "이번엔 하지 않음") 그 배선만 지웠다; `NewConversationPrompt`는 옛 베이커가 대조하는 이름 상수만 남는다. 확인 카드 문구 상수 넷도 그 대조 원본이라 남긴다(본문의 '로그 창'은 기준치에 남는다 — C7).
- **대화 기록 창 전체 삭제 실패 줄(Task 3·4)**: 대화 목록 끝에 경고 색 한 줄(목록이 짧으면 마지막 줄 바로 아래; 빈 화면 안내와 같은 꼴 — `ChatRowBuilder.BuildHint`, 두세 줄로 감겨도 잘리지 않게 높이는 글을 따른다), 다시 실패하면 새로 쓰고 목록을 다시 읽으면 사라진다. `ShowDeleteAllFailedNotice`는 만든 줄을 돌려준다 — 대화 목록은 사용자 데이터 표지(`UiTextRole.Kind.UserData` — 대화 내용)라 글 쏟기가 그 아래를 건너뛰므로, 미리보기(Task 5)가 그 줄의 글을 따로 모아 금지어 검사를 받게 한다(무거운 확인의 첫 실빌드에서 그 줄이 그림에는 있고 글 쏟기에는 없었다 — 표지는 그대로 두었다: 대화 내용은 검사 밖이어야 한다). 말풍선 대사 1004는 그대로(공통 §10). 관리 패널 탭 이름은 `PanelScreens.Data`('데이터')를 넘긴다.
- **팝업 제목과 ✕(Task 4 — C4a가 넘긴 것)**: 씬을 고치지 않고 런타임에 손질한다(`DialogHeadInset`) — 머리 글 좌우를 ✕ 자리(폭 + 판 오른쪽에서 떨어진 거리 + 틈 6 = 48px)만큼 똑같이 비워 가운데 정렬을 지키고, 칸에 들어가지 않는 제목은 감기며 줄인다(자동 크기 — 가장 작게 `UiTheme.FontCaption` 13, 가장 크게 원래 크기). 대상은 씬에서 `Alert/DialogClose`가 있는 팝업 열 곳(부트스트랩이 팝업 ✕ 배선 직후 한 번)과 그 뒤 복제로 만드는 카드(자비스 확인 패널·언어 바꾸기 카드 — 손질을 물려받는다).
- **검사 인자 `-confirmpreview`(Task 5)**: 새 확인 창은 무엇을 지우거나 앱을 다시 시작해야 보이므로, 카드를 펼쳐 찍기만 하고 접는 인자를 더했다(C4b `-vadmissing`·C4cd `-guidebuiltin`과 같은 꼴 — 그 실행에서만). 설정 창 카드는 실제 버튼과 같은 길로 펼치고 하단 줄 상태를 로그로 남긴다; 표정·모션 창 미리보기는 [확인]도 접기만 한다(만든 파일·부위가 없으면 예시 — 자동 생성 한 벌의 수 33(표정 4·대기 11·터치 6·반응 4·민감 6·머리 2)·[그룹 추가]의 첫 이름 '그룹 1' — 확인용 빌드의 기본 캐릭터는 부위가 있어 첫 부위 이름 'Head'가 나오므로 실빌드 확인은 부위 글을 이름 뒤 글로 본다); 대화 기록 창은 실패 줄만 띄우고 지우기를 요청하지 않는다(그 줄의 글은 따로 모은다 — 위 '실패 줄'). 실빌드는 고급 보기로 찍는다(서버 다시 시작 카드·자비스 허용 목록이 기본 보기에는 없다 — 나머지 카드는 두 보기에서 같다). `-settingstab`도 항목마다 하단 줄 상태 한 줄을 남긴다(잠금 탭 숨김·서버 연결 탭 [확인] 누를 수 있음을 무인으로 본다).
- **금지어 끝 기준의 범위(Task 6)**: 손댄 설정 탭(서버 연결·일반·잠금·소리·마이크·자비스·도움말·정보)의 기본 보기, 새 확인 창 아홉(`confirm/…` — 대화 기록 창은 실패 줄을 띄운 창 전체), 실패 알림 — 한국어·영어 0건. 표정·모션 창은 새 확인 카드만 센다 — 그 창의 나머지 글(파일 이름·'매핑' — C4a 끝 29건)은 스펙 §11의 8(C8 — 표정·모션 설정 창의 표시 이름·출처 표시·오류 문구) 몫이고 이 단계는 그 창에 확인만 더했다.
- **확인 도구**: C4cd의 셋을 그대로 옮겨 이름·정션(`omac7`·`omac7b`)·제품 이름(`OpenMascotAI C5C6 Check`)·지켜볼 로그 줄(`WATCH`)을 바꾸고, `c5c6run.py`의 투명 창 검사 시점 하나를 넓혔다(첫 `-settingstab` 줄 → 첫 `[DebugArgs] … shown` 줄 — `-confirmpreview`·`-characteralert`만 쓰는 실행도 매 실행 투명 창 검사를 받게; 조정자 지시 '모든 실빌드에 투명 창 검사'). 그 밖은 글자 그대로다(`tools/derive_tools.py`).
- **영어(채움)**: 이 앱 번역 표의 관례(' — ' 대신 ' - ')와 이미 있는 같은 말([Cancel]·Chat history·Create expressions/motions·Clear all·Delete·control panel·Saves instantly)에 맞췄다. 만든 표정·모션 [지우기]는 문맥 키('만든 표정·모션' — "Delete"; 문맥 없는 '지우기'는 자비스 기록의 "Clear").
- **새 `.meta` GUID 6개**(Task 0 하나 — `AboutCardSceneTests`, Task 1 셋 — `ConfirmText`·`ConfirmTextTests`·`GuideSummaryTextTests`, Task 2 하나 — `SaveInstantlyBadges`, Task 4 하나 — `DialogHeadInset`)는 시작 상태와 실제 작업 트리의 `.meta`(라이브러리 폴더 빼고) GUID 1,885개와 겹치지 않는 것을 골랐다(스크래치 `tools/guid_check.py`).

## 이 단계가 하지 않는 것(다음 단계·후속)

- **C7(트레이·'대화 기록' 이름)**: 트레이 '로그'·'조용한 모드'·'마스코트 표시'·'30분/1시간 조용히'와 같은 이름이 든 글(도움말 요약본의 트레이 절 — 이 계획은 그 절을 손대지 않았다), 대화 기록 창 삭제 확인 카드의 '로그 창' 글(기준치), 도움말 요약본 트레이 절의 예외 둘, 옛 새 대화 확인 카드 상수 본문의 '로그 창'.
- **C8(표정·모션 설정 창)**: 창 제목 옆 '바로 저장' 표시와 맨 위 한 줄, 표시 이름·출처 표시·고급 카드, 오류 알림 글 해요체(지금 "…읽을 수 없습니다" 꼴 — Task 4의 찾기에서 일부러 뺐다), 그 창의 나머지 금지어. 이 단계는 그 창의 확인 카드만 바꿨다.
- **C9**: 시작 화면의 'VAD 모델 내려받는 중', 금지어 0건 전체 게이트·번역 정리, C4b 검토가 넘긴 나머지(다시 열었을 때의 받기 실패 이유, 예외 원문, 받기 실패의 할 일, 말 시작·끝 감지 파일 카드의 링크 색·배치).
- **2단계**: 언어를 다시 시작 없이 바꾸기(이 단계는 다시 시작 앞의 확인만), 대화 기록 삭제 실패의 사유 코드(서버 `log_delete_all_result`에 읽기 전용 `code` — 지금은 이유 후보 둘을 적는다), 잠금 보안(기본 비밀번호가 화면에 보이는 것·'비밀번호를 잊었나요?'로 잠금이 풀리는 것).
- `PowerController.TurnRebooterMenu`·`TurnShutdownMenu`와 `ProgramRebooter.AlertDisplayReboot`도 씬·코드에서 부르는 곳이 없다(계획을 쓰며 찾았다) — 검토 M3의 범위(본문을 비운 옛 팝업 둘을 여는 길)가 아니라 손대지 않았다.
- 씬의 옛 새 대화 확인 카드(`Dimmers/NewConversationAlert`)를 지우는 것(베이크가 필요하다 — 스펙 §9-4 "이번엔 하지 않음"), 쓰지 않는 옛 팝업(`AlartDimmerReset`·`AlartDimmerLock`·`InstructionDimmer`·`InstructionAboutMe`·`LockPasswordChange`) 정리.
- 확인을 붙이지 않는 것(스펙 §9-3): 새 대화 시작, 종료·앱 다시 시작, 자비스 예약·메모 [삭제](이미 두 번 누르기), 자비스 최근 실행 기록 [지우기](진단용), '바로 저장' 칸.
- '설정 초기화'·서버 다시 시작·잠그기 확인 카드의 글(C4c·C4cd의 글 그대로 — 이 단계는 그 카드가 펼쳐진 동안 하단 줄을 숨길 뿐).
- 관리 패널(덩어리 1)은 Task 0a의 홈 '켜는 방법' 카드 안내 한 줄 말고는 고치지 않는다('바로 저장' 이름은 이미 같다 — 스펙 §13). 말풍선 대사(공통 §10)는 고치지 않는다. 금지된 재제안(방화벽 자동 등록, 캐릭터 앱이 서버 켜기, venv·설치 스크립트, 도움말 원본을 깃북으로, PC 음성 웨이크워드, 유휴 30fps, 감정 카드 그림자, 트레이·위성 배치 되돌리기, 여러 기기 동시 출력 대책, 네이버·카카오·공식 검색 API, 이미지 정체 파악의 비전·유료 검색)은 이 단계와 상관이 없다.

## 계획 검증 기록(2026-10-22 — 가벼운 확인·무거운 확인)

- **시작 상태**: C4cd 계획 재생의 끝 트리(`c4cdplan/trial/`)에 실제로 구운 씬(`c4cdplan/realbake/` — 흉내 베이크가 아닌 실제 베이크의 YAML, 글 칸 너비 단계 포함)을 얹어 시작했다(`trial/`은 `snap/t8`·무대 원본과 견줘 드리프트가 없었다 — 다른 것은 게이트 파일의 기준치뿐: 계획의 `--prune`이 줄인다). 계획을 쓰는 동안 C4cd 구현이 들어와(HEAD `cbaedd9c`) 이 시작 상태를 `git ls-tree cbaedd9c`와 블롭 해시로 견줬다 — 파일 3,577개 가운데 줄끝만 다른 넷(`.ps1`·`.cmd` 셋 — `git archive`처럼 CRLF — 과 게이트 파일 — 작업 트리처럼 CRLF) 말고 모두 같다(C4cd 실제 구현이 다시 그린 정보 탭 배너 넷 — PNG 둘·SVG 둘 — 은 HEAD의 것으로 바꾼 뒤; HEAD에만 있는 것은 C4cd 계획 문서 하나). 그래서 시작 상태는 `git archive cbaedd9c` + 게이트 파일 CRLF와 같다. 번역 표 `report` `OK`·`missing client` `[]`(캐릭터 앱 1018개·관리 패널 1702개), 정적 게이트 `위반 58건 · 기준치 51건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`.
- **C4cd 검토 후속 대조**(조정자가 적은 자리를 HEAD `cbaedd9c`에서 그대로 찾았다): I1 — `panel_prefs.js` 32줄의 "'{1}'을 켜 두면"과 관리 패널 번역 표의 그 키(영어 그대로 옮겼다), 그 카드를 보는 관리 패널 테스트는 옛 한국어 글을 적지 않는다(`t(CLIENT_SCREENS.etcTab)`·`t(CLIENT_SCREENS.autostart)` 꼴만); M1 — `AboutTabView.Install`의 쓰는 줄 검사(맞지 않으면 경고와 null)가 `Build`의 연락처 숨기기보다 앞, 정보 카드의 직계 자식 13개(배너·제목·라이선스·접힘 머리·라이브러리 넷·문의·개발자·주소·링크·카드 머리 — `tools/scene_tree_sim.py`가 EditMode 테스트와 같은 읽기로 하나뿐인 카드를 찾았다); M2 — 요약본 '설정 창' 절과 '문제 해결'의 "…확인하고 적용하세요"·'소리 테스트'·'표정·모션 설정'·'비밀번호를 잊었나요?'(잠금 화면 버튼 — `LockController.Recovery`); M3 — 세 함수의 자리와, 씬·프리팹에서 이름을 찾지 못한 것(닫는 길 둘은 씬 77222·67941줄 근처의 프리팹 인스턴스 수정 값으로 남아 있다), 트레이 경로 주석의 옛 이름 넷.
- **앞 단계가 넘긴 것 대조**: C4cd 계획 '이 단계가 하지 않는 것'의 C5(잠금 탭 하단 [확인]·[취소] 숨김, 서버 연결 탭 [서버 설정 적용], 줄 옆 '바로 저장' 표시)·C6([지우기]·[모두 지우기] 앞의 확인, 확인 창 문구)와 C4b 검토가 C6로 넘긴 둘(지우기 실패 줄 — M2, 꺼진 빨간 [지우기] — M5), C4a가 넘긴 영어 알림 제목과 ✕, 자비스 확인 패널 글을 HEAD `cbaedd9c`에서 그대로 찾았다 — `SettingsFooterModel`의 `ServerApplyOnly`와 그 글, `SettingController.OnTabServer`의 `cycleStatus = true`, `SettingLevels`의 `ConnectionCard/ServerApply`(기본 — "C5에서 Hidden" 주석)와 단계 테스트의 `pendingHidden` 예외, `SettingController.IsNoSaveTab`(도움말·정보·개발자 도구 — 잠금 없음), `JarvisTabController`의 안내 "켜고 끄면 바로 저장돼요. …"와 "[모두 지우기] 앞의 확인 카드는 확인 창 단계(C6)" 주석, `VoiceTabController`의 고정 위험색과 "지우기 전 확인 카드는 확인 창 단계(C6)" 주석, `VoiceTabController.Flow.OnDeleteClicked`(실패해도 `ClearVerdict`·`RefreshStatus`를 불러 실패 글을 상태 글로 덮는다 — M2), `UiRuntimeBootstrap.Tray`의 `NewConversationPrompt.Show`, `LogController.Deletion`의 실패 처리(말풍선 대사뿐), `JarvisConfirmPanel`의 "이 동작만 기억합니다"(게이트 기준치의 `haeyo|ko|hamnida||이 동작만 기억합니다`), 팝업 판(`Alert`)의 ✕(`DialogClose` — 오른쪽 위 앵커, 폭 36, 판 끝에서 6)와 머리 글(`Head/Text (TMP)` — 머리 칸 전체로 늘어난다)의 배치(씬 열 곳 같은 꼴 — 스크래치 `tools/alert_rects.py`). '바로 저장' 씬 배지는 다섯(카드 머리 `ImmediateBadge`), 자비스 탭 조립(`InstallSettingsBindings` → `WireJarvis` → `Bind`)은 '고급 설정 보기' 스위치 설치보다 앞이라 풍선 설치 때 자비스 줄 배지가 이미 있다.
- **재생**(`replay.py --skip-pytest`, 위 시작 상태에 준비·Task 1부터 차례로 — 파일을 바이트 그대로 읽고 쓴다): 편집 131곳·새 파일 12개(`.meta` 6 포함)·채움 5번(웹 채움 1 포함) — 모든 '바꾸기 전'이 그 시점에 줄 단위로도 글 조각으로도 정확히 한 번 나왔고(앞뒤 빈 줄로 시작·끝나는 블록 없음) 역슬래시-u가 든 블록은 없다(도우미 셋을 포함한 계획 전체에도 없다 — `tools/bs_u_scan.py`). 번역 표: 캐릭터 앱 1018(시작) → 1018(Task 0a·0b) → 1020(Task 1 +4 −2) → 1021(Task 2 +2 −1) → 1028(Task 3 +8 −1) → 1028(Task 4 +1 −1) → 1028(Task 5), 관리 패널 1702(Task 0a +1 −1 — 그 밖은 그대로). 정적 게이트 기준치 51 + 예외 7(C4cd 끝 — Task 0·1·2·3 그대로) → 50(Task 4 — '이 동작만 기억합니다'가 고쳐짐) → 50(Task 5), 예외는 7 그대로. Task 끝마다 `report` `OK`·게이트 새 위반 0, Task 1·2·4·5 끝의 찾기(옛 자리·옛 글·`?? AddComponent`) 계획의 Expected와 같다. 이 계획은 게이트 파일을 손으로 고치지 않아 줄끝 단계가 없다(재생도 게이트 파일을 CRLF 그대로 두고 `--prune`만 돈다).
- **끝 상태 대조**(컴파일 대신이 아니다): 재생 끝 상태가 무대 원본(새 파일·고친 파일 62개)과 파일 단위로 같다(`tools/final_cmp.py`), 같은 파일을 여러 Task가 고친 곳은 앞 Task의 줄이 뒤 사본에 있다(`tools/carry_check.py` — 알린 여섯 곳은 모두 뒤 Task가 일부러 고친 줄이다: Task 2가 언어 바꾸기 확인을 더하며 고친 주석(`SettingsSaveStatusView` 머리 두 줄, `SettingController.Close` 머리와 [저장하고 닫기] 설명, `UiRuntimeBootstrap.Windows` 주석 — 이 주석은 Task 4 사본에도 Task 2의 글로 이어진다)·도움말 요약본의 두 줄('바로 저장' 문장과 머리 주석 — 자비스 줄과 언어 확인을 더했다)과 Task 4가 늘린 `JarvisTabController` 머리 주석 한 줄), 이 계획이 만들거나 고치거나 부르는 형식 51개의 `형식.멤버` 참조가 모두 선언을 찾는다 — 끝 상태뿐 아니라 Task 하나하나가 끝난 상태마다(`tools/xref.py` — 무대를 나눈 뒤 다시 돌렸다), 고친·새 C# 파일 55개의 괄호 짝이 맞다(`tools/cs_balance.py`). **무대 다시 나누기**: 처음에는 순수 쪽(Task 1·3)과 런타임(Task 2·4)으로 나눴는데, 그러면 하단 줄 판정의 모양을 바꾸는 커밋에서 그 판정을 부르는 GUI(`SettingsSaveStatusView`)가 컴파일되지 않아 그 Task의 EditMode가 돌 수 없다 — 그래서 C5를 '하단 줄 규칙(순수 + 그 배선)'과 '언어 확인·바로 저장 표시'로 나눴다(끝 상태는 바이트까지 같다 — `tools/restage_v2.py`).
- **테스트 수**(파일에서 센 것 — `tools/nunit_count.py`): Task 0 — `AboutCardSceneTests` 1(새, +1); Task 1 — `SettingsFooterModelTests` 5 → 8, `ConfirmTextTests` 2(새), `SettingLevelsTests` 32 → 33, `GuideSummaryTextTests` 1(새)(+7; `PureUiTextDumpTests` 1 그대로·`SettingsServiceTests` 주석만); Task 3 — `ConfirmTextTests` 2 → 5, `UiThemeTests` 8 → 9, `LogDeletePromptTests` 10 → 11, `NewConversationRequestTests` 14 → 15(+6); Task 5 — `UiDebugArgsTests` 15 → 16(+1); Task 2·4 0(`JarvisConfirmAllowTests` 주석만). 합계 +15.
- **씬**: 이 계획은 씬·프리팹을 바꾸지 않는다 — 새 확인 카드·배지·언어 카드는 모두 이미 있는 것을 런타임에 복제하고(복제 원본: '설정 초기화' 확인 카드 `SettingsLayoutSpec.ConfirmCardSourcePath`, 닫기 확인 카드 `SettingPanel/UnsavedCloseAlert`, 카드 머리 배지 `ImmediateBadge`), 표정·모션 창은 그 창의 확인 카드를 함께 쓴다. 새 확인 카드 이름은 기동 자가 점검이 건너뛰는 꼴("…ConfirmCard")이고 내 목소리 카드는 카드 통째 줄(`Voice/SpeakerCard`)이라 표지 검사 밖, 자비스 카드는 구역 표지를 받는다.
- **기본 화면 금지어 어림**: 새 글(확인 글 넷·언어 카드·실패 줄·새 대화 안내·풍선·안내 줄)은 정적 게이트(번역 표 전체)가 금지어 0을 본다(각 Task 끝 새 위반 0). 실빌드 글 쏟기도 0이다(아래 무거운 확인 — 대화 기록 창 실패 줄은 따로 모아 센다).
- **개인정보**: 계획 글에 실제 주소·이 PC의 사설 주소·장치 이름이 없다(예시 주소는 `192.0.2.x`).
- **무거운 확인**(2026-10-22 — 이 계획의 명령 그대로: 스크래치 사본 `%TEMP%\omac7`(Unity 6000.3.5f2)·빌드 `%TEMP%\omac7b`, affinity 0xF·BelowNormal, Unity·실빌드는 한 번에 하나, '실제 저장소' 자리에는 계획을 그 Step 앞까지 재생한 트리(시작 상태 + 실제 클라이언트의 추적 밖 파일 1048개 — 첫 복사와 함께 실제 클라이언트에서 읽기만 했다)를 두었다; 사용자 앱·관리 패널 포트·`data/`·사용자 설정은 건드리지 않았다):
  - **준비**: 첫 복사 robocopy 1(복사함)·1분. EditMode 기준선 B = **3572**(통과 3569·실패 1 `OrtUnityEnvTest.GetOrtLibPathExists`·건너뜀 2, 4분). 스크립트 277 통과·3 건너뜀, `missing` `[]`·`[]`, `report` `OK`(pending 0 · keep 71), 게이트 `위반 58건 · 기준치 51건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`, 관리 패널 정적 테스트 209 통과. 시작 빌드 `Succeeded errors=0`(5분)·`force-d3d11-bitblt-model=`. '전' 세트 `b_ko`·`b_en` shown 9·`ba_ko` 4·`bal_en` 3, 투명 창 검사 0.417 → 0.423(+0.006 — `bal_en`은 0.474, +0.057) 모두 통과, Exception 0, c5c6check 다섯 0, 금지어 0, "고급" 소제목 4곳.
  - **Task 0**: 0a `client: +0 −0 → 1018개`·`web: +1 −1 → 1702개`, `web: 1개 채움`, 관리 패널 209 통과, 게이트 그대로. 0b 새 씬 테스트는 Step 5 앞(옛 `AboutTabView` 그대로)에서도 `total=3 passed=3`(처음부터 통과를 실제로 돌려 봤다)·Step 6도 3/3, 찾기 세 줄, `sync` +0 −0.
  - **Task 1~5**: 1 — 빨강은 컴파일 실패(`CS0103` ConfirmText·`CS1739` confirmOpen·`CS0117` IsNoSaveTab·MissingNoSaveTabs·NeedsLanguageRestartConfirm — 다른 까닭의 오류 없음), 초록 45/45, 찾기 없음, `+4 −2 → 1020개`; 2 — 12/12, 찾기 없음, `+2 −1 → 1021개`; 3 — 빨강 `CS0117`(ConfirmText 넷·`UiTheme.DangerLabel`·`LogDeletePrompt.AllFailedLine`), 초록 41/41, `+8 −1 → 1028개`; 4 — 48/48, 찾기 1~3 없음·4는 두 줄(씬 67941·77222), `+1 −1 → 1028개`, 게이트 첫 실행 1(고쳐짐 1) → `--prune` → 기준치 50; 5 — 빨강 `CS0117`(ConfirmPreview·ConfirmPreviewNames), 초록 17/17, 찾기 두 줄(`onClick.Invoke` 97·278), `sync` +0 −0. 모두 계획의 Expected와 같다.
  - **Task 6**: EditMode 전체 **3587**(= B + 15, 실패 1은 준비와 같은 Ort뿐, 3분), 스크립트·번역 표·게이트(`위반 57건 · 기준치 50건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`)·관리 패널 209 — 준비와 같다; 씬·프리팹은 바뀐 것이 없고 서버 쪽은 0a의 두 파일뿐(확인 트리에는 git이 없어 같은 비교를 파일 대조로 — `tools/v_diff.py`); 빌드 `Succeeded errors=0`(1분)·`force-d3d11-bitblt-model=`. 실빌드 여덟(셋째 통과 — 아래): `s_ko`·`s_en` shown 9, `a_ko`·`a_en` 4, `c_ko`·`c_en` 10, `al_ko`·`al_en` 3; 투명 창 검사 모두 통과(설정·확인 창 실행 0.417 → 0.423, +0.006; 알림 실행 0.474, +0.057), Exception 0, 로그의 일치·배선·하단 줄 상태 줄 모두 있음(서버 연결·일반·소리·마이크·자비스 "버튼 보임 · [확인] 누를 수 있음", 잠금·도움말·정보 "버튼 숨김", 확인 카드 다섯이 펼쳐진 동안 "버튼 숨김", "고급" 소제목 5곳, 풍선 6곳, 팝업 머리 10곳), c5c6check 여덟 모두 0 — 금지어 0(기본 보기·확인 창·알림, 한국어·영어; 고급 보기도 0).
  - **실빌드에서 찾아 고친 것**(그래서 Task 3~6을 세 번 돌렸다 — 위 수는 셋째 통과): 첫 통과 — ① `c_ko`·`c_en` c5c6check 1: 표정·모션 부위 이름이 기본 캐릭터의 첫 부위 'Head'(계획은 '그룹 1'을 기대했다) → 부위 글을 이름 뒤 글로 보게 계획 글을 고쳤다; 대화 기록 창 실패 줄이 그림에는 있는데 글 쏟기에는 없었다(대화 목록의 사용자 데이터 표지 아래) → `ShowDeleteAllFailedNotice`가 줄을 돌려주고 미리보기가 그 줄을 따로 모은다(Task 4·5, 실패 줄이 없으면 실패로 — `$BAD`에 '실패 줄 없음'). ② 그림: 카드 안 확인 카드(내 목소리·자비스)의 버튼 줄이 창 아래 끝에 걸렸다 → `InlineConfirmCard.Reveal`이 카드·목록을 다시 짜고 잰다; 영어 표정·모션 확인 카드의 버튼이 서너 줄 글 옆에서 'D…'·'…'로 잘렸다 → 버튼 최소 폭을 라벨 폭에(Task 4). 둘째 통과 — [Cancel]이 아직 'Can…': 꺼진 채 한 번도 켜진 적 없는 TMP 라벨은 폭을 0으로 잰다 → 카드를 켠 뒤에 잰다. 셋째 통과 — 모두 맞다. 정리 Step에는 사본 프로젝트의 EditMode 실행이 남기는 에디터 키(`HKCU\Software\Unity\UnityEditor\MelissaIndustry\OpenMascotAI C5C6 Check`)를 더했다.
  - **Task 7**: 그림(셋째 통과)을 '전'과 나란히 봤다 — 같은 머리가 잇달아 두 번 나오는 곳 없음, 바뀐·새 줄의 글이 잘리거나 갈라진 곳 없음(위 고친 뒤 — 영어 'Turn on Jarvis Mode'·'Saves instantly'·'Save and restart'·'Delete enrollment'·'Import character'도 칸 안). 고치지 않고 적어 두는 것(이 단계의 변경이 아니다): 언어 바꾸기 카드는 닫기 확인 카드 껍데기의 반투명 판이라 아래 '설정 초기화' 머리가 판 왼쪽 아래에 비쳐 보인다(옛 팝업 모양 그대로); 표정·모션 창 확인 카드의 글자는 씬 카드의 원래 빨강(C8); 자비스 고급 '파일 색인' 줄 둘의 말줄임은 '전'과 같다. 금지어 수 표는 '전'·'후' 모두 0. 정리 — 확인용 설정·사본 제품의 키 둘(실빌드·에디터)·LocalLow를 지웠고(`Test-Path` 넷 `False`) 사용자 앱의 키·폴더는 있는지만 봤다(`True`), 스크래치 포트에 듣는 것 없음. 앞 단계 확인 사본들(`OpenMascotAI C1 Check`~`C4cd Check`)의 에디터 키는 이 계획이 만든 것이 아니라 그대로 두었다.
- **다시 돌려 보는 도구**(검토용, 저장소 밖): 스크래치 `c5c6plan/` — `start/`(HEAD `cbaedd9c`와 같은 시작 상태 + 게이트 파일 CRLF)·`stage/tN/`(Task별 고친 파일 원본 — `stage_backup_v1/`은 다시 나누기 전)·`part/`(Task 1의 하단 줄 쪽만 고친 네 파일)·`new/`·`fills/`·`tmpl/`(계획 조각)·`tasks.json`·`guids.txt`·`numbers.json`·`build.py`(→ `plan.md`)·`replay.py`(→ `trial/`·`snap/tN/`)·`tools/setup_start.py`(시작 상태 만들기)·`tools/head_cmp.py`(HEAD 대조)·`tools/overlay.py`(무대 덮기 → `final/`)·`tools/quick.py`(번역·게이트 흉내)·`tools/stage_diff.py`·`tools/restage_v2.py`·`tools/derive_tools.py`(C4cd 도구 → C5·C6 도구)·`tools/alert_heads.py`·`tools/alert_rects.py`(팝업 머리·✕ 대조)·`tools/bs_u_scan.py`·`tools/final_cmp.py`·`tools/carry_check.py`·`tools/xref.py`·`tools/guid_check.py`·`tools/cs_balance.py`·`tools/nunit_count.py`·`tools/plan/`(계획 글의 도우미 `c5c6unity.ps1`·`c5c6run.py`·`c5c6check.py`). 무거운 확인: `vbase/`(시작 상태 + 추적 밖 파일)·`vwork/`(그 Step 앞까지 재생)·`vreplay.py`·`vhelp.ps1`·`h_chains.ps1`·`h_*.ps1`(계획 블록에서 만든 실행 — `tools/mk_heavy.py`)·`tools/make_vbase.py`·`tools/v_diff.py`·`tools/scene_components.py`·`tools/patch_heavy_v1.py`·`tools/patch_heavy_v2.py`(실빌드에서 찾아 고친 것), 그림·글 쏟기 `c5c6out/before/`·`after/`(첫·둘째 통과는 `after_v1/`·`after_v2/`), 로그 `c5c6unity/OpenMascotAI_Client/Logs/c5c6_*`.
