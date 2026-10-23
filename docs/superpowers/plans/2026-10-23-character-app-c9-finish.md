# 캐릭터 앱 사용자 중심 UI C9 — 마무리: 금지어·옛 이름 0건과 번역 정리, 앞 단계가 넘긴 손질, '후' 캡처 전체 검토·실측 점검표·덩어리 3 넘길 목록 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 캐릭터 앱(`OpenMascotAI_Client`) 덩어리 2의 마지막 단계(스펙 §11의 9 — C9 마무리: "`en.json`·번역 게이트, 수집기 전체로 금지어 0건, '후' 캡처 검토, 실측 점검표, 덩어리 3(설명서)에 넘길 목록"). **0. C7·C8 검토 후속(Task 0 — 이 계획의 첫 커밋)** — 표정·모션 창 풍선이 창 레이아웃에 끌려 들어가던 것(I-1)·에디터 플레이 모드에서 표정·모션 목록이 비던 것과 같은 꼴 넷(I-2 — 런타임 코드를 지키는 테스트)·영어 트레이 '&'(I-3)·3D 기본 제공 움직임 52개의 한국어 이름표(I-5)·글 쏟기의 가로 넘침 표시(M-2 — Task 8이 이 표시로 넘친 글 0을 본다)·글 높이 맞춤 정렬(M-1)·트레이 '대화 기록' 열기/앞으로(M-3)·자비스 탭 이름(M-4)·표정·모션 창 Esc(M-5)·저장 실패 글(M-6)·'목록 밖' 풍선(M-7)·같은 이름(M-8)·실패 줄 덮어쓰기(M-9)·낡은 주석(M-11)·배지 풍선과 할 일 없는 실패·영어 복수형(M-12)·개발자 도구 진단 참조(M-13); 같은 파일·주제의 셋은 그 Task로(I-4·M-10 → Task 6, M-12 다시 배정 확인 → Task 3, M-12 새 대화 '연결 없음' → Task 1). **A. 금지어·옛 이름 0건과 번역 정리(정적 게이트 기준치 14 → 0, 예외 5 → 3)** — 대화 실패 안내(순수 글 내보내기 `chat`의 금지어 8건이 모두 여기서 나왔다)의 '관리 패널 모니터링 탭의 LLM 로그' → '관리 패널 홈에서 서버 상태'(스펙 §5-2 — 관리 패널 1~8단계 뒤의 실제 이름 '홈', 시작 화면 원인 화면과 같은 꼴; 화면 이름은 `Intro/Model/PanelScreens.Home`을 부르는 쪽이 넘긴다 — Task 1), 서버 값 비교용 '감정분석'은 관리 패널 번역 표에만(번역 도구 `SERVER_TABLES` — C4cd 검토 후속 M4) · 허용 목록 keep 근거를 지금 자리(개발자 도구 '캐릭터' 카드 진단)로 · 용어 사전(`terms.json` glossary — 사람용)에 이 설계의 새 이름(스펙 §10-3 — Task 2), 시작 화면 씬의 자리 글 셋('VAD 모델 내려받는 중'·'재시도'·'그래도 시작' → 런타임과 같은 '말 감지 파일 받는 중'·'다시 시도'·'서버 없이 시작')·쓰지 않는 옛 안내 팝업 머리 둘('가이드'·'About me' → 탭 이름 '도움말'·'정보')·설정 창 닫기 확인 카드 머리('알림' → '설정 창 닫기' — 언어 바꾸기 카드처럼 하려던 일)·말 시작·끝 감지 파일 카드 동의 줄(링크 태그·주소가 번역 키에 들어 'onnx'가 예외 둘로 남았다 → 씬은 보이는 글만, 링크는 런타임이 강조색으로 감싼다 — 어두운 카드 위 #0000EE가 흐리던 것도 함께)·표정·모션 창 [폴더 파일로 다시 배정] 확인의 '되돌릴 수 없어요'를 글자 표와 베이크로(시작 화면 씬은 `SettingsLayoutBaker`가 메인 씬 다음에 더해 열어 글만 — Task 3), 대화 기록 삭제 확인 카드 머리 '알림' → 그 카드를 연 버튼·메뉴 이름과 한 건·세션 글(Task 6). 남는 예외 셋(그래픽 고급 '수직 동기화(VSync)' 두 언어·관리 패널 '문제가 생겼습니다' 카드 이름)은 근거가 그대로다. **B. 앞 단계가 넘긴 손질** — 내 목소리 카드 "서버 연결 필요"·"취소됨"을 문장으로, 받기 실패 두 줄(쓰기 권한·디스크 공간)과 받기 취소에 할 일(C4b M8), 잠금 폼 오류 셋에 할 일(C4cd M6), 새 대화 '연결 없음'에 할 일(C7·C8 M-12), 자비스 확인 글의 조사 "'{0}'을(를)"(Task 1); 받기 실패 이유가 탭을 다시 열면 사라지던 것(C4b M1)·녹음 쪽 예기치 않은 예외의 영어 원문(C4b M4)·말 감지 파일 카드 위쪽 빈 칸(Task 4); 설정 창 가운데 카드가 반투명하게 보이던 것(판의 첫 자식 그림자가 판 위에 그려져 판이 딤과 같은 색이었다 → 그림자를 끄고 딤을 더 어둡게)·잠긴 하위 칸의 스위치도 흐리게·정보 탭 링크 넷이 줄 전체로 벌어지고 개발자 표기가 링크 줄에 붙던 것과 펼친 '사용한 라이브러리' 링크 넷의 순수 파랑(씬 글 `<color=blue>` — 런타임에 강조색)·자비스 고급 '도구 허용' 긴 줄 여섯(한국어 넷·영어 둘)의 말줄임·`InlineConfirmCard.AnyOpen`을 설정 창 안으로(C5·C6 M1)·자비스 배지 풍선을 `AddToRow` 안에서(C5·C6 M9)(Task 5); '↗'가 글꼴에 없어 기본 스프라이트의 파란 컬러 이모지로 그려지던 것(TMP 설정의 일반 대체 글꼴 GalmuriMono9 SDF — 글꼴 에셋은 고치지 않는다)·대화 기록 창 영어 'Show chat only' → 'Chat only'·대화 기록 삭제 확인 카드도 불투명 판·무인 미리보기 `-confirmpreview close`·`logdelete`·`-hangulbreak` 로그와 에디터(C7·C8 M-10)(Task 6); 화면 읽는 해상도 해석 규칙 하나로(C4cd M5)·쓰지 않는 옛 팝업으로 가는 죽은 길(`PowerController.TurnShutdownMenu`·`TurnRebooterMenu`, `ProgramRebooter.AlertDisplayReboot`와 따라 죽은 `ProgramShutdown.AlertDisplay`)·주석 셋과 영어 둘(C4cd M7)·정보 탭 줄 이름 대조 테스트가 `AboutTabView` 코드의 이름도 본다(C5·C6 M5)(Task 7). **C. 확인과 넘길 것** — 전체 확인(Task 8: EditMode·순수 글 내보내기 **모든 자리 금지어 0**·게이트·빌드·실빌드 '후' 세트 — 설정 창 11탭 기본·고급, 말 감지 파일 없을 때, 시작 화면 원인 둘, 대화 기록 창, 표정·모션 창 기본·고급, 확인 카드 열하나와 닫기 확인 둘, 실패 알림, 우클릭 메뉴 × 한국어·영어 — 기본 보기 금지어 0·넘친 글 0(가로 넘침 포함)), '후' 캡처 전체 검토·금지어 수 표·정리·**C1~C9 사용자 실측 점검표 한 장(화면별)**·**덩어리 3 넘길 목록**(Task 9). 끝 기준: 정적 게이트 `위반 3건 · 기준치 0건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`, 번역 표 1048 → 1097개(`pending 0 · keep 71`), 순수 글 내보내기·실빌드 기본 보기 금지어 0건·넘친 글 0건.

**Architecture:** Task 0의 판정·글은 순수 어셈블리(EditMode): `Layout/UiTextDumpModel.IsOverflowing`(가로 넘침)·`Layout/TextFitRules.GroupAlignment`·`Layout/TrayMenuModel.NativeLabel`·`Settings/SettingsTabNames`(`EnglishScreenNames`·`SpokenNames`·`NotFoundResult`)·`Characters/Ui/MappingNames`(`BuiltinNames`·`TryBuiltinName`·`OrphanTipFor`·`FileName`)·`Characters/Ui/MappingWindowModel`(`SaveBadgeTip`)·`Characters/Ui/CharacterUiModel`(저장 실패 본문 셋), 런타임은 이미 있는 곳(`GUI/Widgets/HoverHint`·`TextHeightFit`, `GUI/Localize/UiTextDump`, `GUI/CharacterUi/CharacterMappingController`(+`.Motions`·`.AutoGenerate`), `Windows/Tray/TrayIconService`, `GUI/Bootstrap/UiRuntimeBootstrap.Tray`·`.Core`, `JarvisHost/JarvisHost.Tools`, `GUI/SettingsUi/DebugTabController`·`SaveInstantlyBadges`·`SaveController`, `Characters/CharacterLoader.Wire`, `GUI/CharacterUi/EmotionImageCardController`)이고, 런타임 어셈블리의 꼴은 소스 글로 지킨다(`Tests/EditMode/Layout/RuntimeCodeGuardTests` — 새 테스트 파일, 주석을 뺀 코드에서 찾는다: 주석에 같은 글이 남으면 코드를 되돌려도 초록이 된다 — C5·C6 교훈). Task 1~7의 판정·문구도 순수 어셈블리(EditMode): `Server/Protocol/ChatTurnNotices`(화면 이름을 받는 실패 안내)·`Server/Protocol/NewConversationRequest`·`Settings/LockText`·`Settings/SoundMicText`(문장·`Canceled`·`AgreeLink`)·`Settings/SettingsLayoutSpec`(글자 표 — 옛 안내 팝업 머리 둘·닫기 확인 카드 머리·동의 줄, 새 표 `IntroTexts`·상수 `CloseCardTitle`·`Intro*Label`)·`Settings/SettingsViewRules.VoiceDetectionStatusVisible`·`Layout/UiTheme`(`SwitchTrack`·`SwitchKnob`·`ModalDim`)·`Layout/AboutText`(`Gap`·`AccentLinkColor`)·`Layout/LogDeletePrompt.Title`·`Settings/UiDebugArgs`(`close`·`logdelete`)·`Settings/GeneralTabModel`(`PixelHeights`·`PixelHeightOf`). 런타임(Assembly-CSharp): `GUI/SettingsUi/VadCardView`(동의 링크·받기 줄 줄이기·진행 칸 규칙)·`Server/Downloads/AudioModelDownloader`(`HasResultLine`·할 일 글)·`AudioBridge/UtteranceSampler`(`StartRefused`)·`GUI/Widgets/ModalCardLook`(새)·`GUI/SettingsUi/SettingsSaveStatusView`·`GUI/Widgets/ToggleSwitchVisual`·`GUI/Widgets/InlineConfirmCard`·`GUI/SettingsUi/SaveInstantlyBadges`·`GUI/SettingsUi/AboutTabView`·`GUI/SettingsUi/JarvisTabController`·`GUI/Log/LogController`(+`.Deletion`·`.Sessions`)·`GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs`·`Windows/Watchers/DesktopObserver`·옛 길 셋(`GUI/Lock/PowerController`·`Windows/Process/ProgramRebooter`·`ProgramShutdown`). TextMeshPro 설정 에셋 한 줄(`m_fallbackFontAssets` — Task 6). **씬은 손으로 고치지 않는다** — 글자 표(`SettingsLayoutSpec.SceneTexts`·`IntroTexts`)를 고치고 스크래치 사본에서 `SettingsLayoutBaker.Bake → SettingTabOrderBaker.Bake`로 한 번 굽는다(Task 3 — 메인 씬 넷·시작 화면 씬 셋; 시작 화면 씬을 통째로 다시 만드는 옛 `IntroSceneBaker`는 돌리지 않는다). 옛 베이커(머리 주석에 '재실행 금지')는 돌리지 않고, 대조하는 상수만 새 글과 같게 둔다(`SettingsSaveUiBaker.AlertHead`). 클라이언트 밖은 번역 도구 셋(`scripts/i18n/i18n_scan.py`·`test_i18n_scan.py`·`allowlist.txt`)·용어 사전(`scripts/ui/terms.json`의 glossary — 검사 규칙 banned·allow는 그대로)·게이트 파일(도구 `--prune`)·스펙 문서 §7(Task 0 — 표정·모션 창 표의 기본 제공 이름표·'목록 밖' 풍선·저장 실패 글)뿐이고 관리 패널(`OpenMascotAI_Server/`)은 고치지 않는다. 실빌드 확인은 확인용 빌드(제품 이름 `OpenMascotAI C9 Check`)·스크래치 포트 47546·`-panelports 47994-47997`·`-uitextdump`·`-settingstab`·`-vadmissing`·`-logwindow`·`-mappingwindow`·`-confirmpreview`·`-characteralert`·`-contextmenu`로 모든 화면의 기본·고급 × 한국어·영어 글과 넘친 글을 모은다. 스펙: `docs/superpowers/specs/2026-10-16-character-app-ui-design.md` §5·§10·§11 C9·§14-26, 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §5·§7.

**Tech Stack:** Unity 6000.3.5f2(C# — 순수 asmdef `OpenMascotAI.Layout`·`OpenMascotAI.Settings`·`OpenMascotAI.Server.Protocol`·`OpenMascotAI.Intro`·`OpenMascotAI.Jarvis` + Assembly-CSharp의 GUI, IL2CPP Win64, TextMeshPro — `com.unity.ugui` 2.0), NUnit EditMode, Python 3.13(conda `ProjectLucia` — `scripts/i18n` 번역 도구, `scripts/ui` 정적 게이트, 확인 도구 `c9run.py`·`c9check.py`), PIL(캡처).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. **C7·C8 계획(`docs/superpowers/plans/2026-10-22-character-app-c7c8-tray-chatlog-mapping.md`)을 구현한 끝 커밋 `e1485be4`(C7·C8 여덟 커밋 `aba78e37^..e1485be4`) 또는 그 뒤의 커밋에서 시작한다.** 확인: `Test-Path OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingNames.cs, OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TextFitRules.cs`가 모두 `True`(C7·C8이 끝났다)이고 `Test-Path OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/ModalCardLook.cs, OpenMascotAI_Client/Assets/Tests/EditMode/Layout/RuntimeCodeGuardTests.cs`가 모두 `False`(이 계획을 아직 하지 않았다 — `True`면 누가 이미 한 것이니 멈추고 보고한다). 시작 전에 `git status --short`에 이 문서(아직 커밋하지 않았다면 `?? docs/superpowers/plans/<이 문서>.md`)와 추적하지 않는 `result.json`(있다면) 말고는 없어야 한다(다른 일의 미커밋 변경이 이 계획의 커밋에 섞이지 않게 — 관리 패널 쪽 일이 `scripts/ui`·`scripts/i18n`을 고치는 중이면 그 커밋이 끝날 때까지 기다린다). 이 계획이 고치는 클라이언트 밖 파일은 `docs/superpowers/specs/2026-10-16-character-app-ui-design.md`(Task 0 — §7), `scripts/i18n/i18n_scan.py`·`scripts/i18n/test_i18n_scan.py`·`scripts/i18n/allowlist.txt`·`scripts/ui/terms.json`(Task 2)과 `scripts/ui/client_copy_gate.json`(Task 1~3의 도구 `--prune`)뿐이다 — 정적 게이트의 코드(`check_client_copy.py`·`check_simple_view.py`)와 관리 패널은 고치지 않는다(관리 패널 번역 표도 바뀌지 않는다 — 모든 Task `web: +0 −0`).
- 이 계획의 모든 '바꾸기 전' 글은 커밋 `e1485be4`의 작업 트리 글(이 계획이 고치는 파일은 그 커밋과 바이트까지 같다 — 계획 검증 기록; 정적 게이트 파일만 작업 트리처럼 CRLF일 수 있다 — 아래)에 Task 0부터 차례로 적용하며 그 시점에 파일 안에서 줄 단위로도 글 조각으로도 정확히 한 번 나오는 것을 스크립트로 확인했다(아래 계획 검증 기록). **그 뒤 다른 일이 같은 파일을 고쳤으면 '바꾸기 전'이 맞지 않을 수 있다 — 실행 전에 각 Task의 '바꾸기 전'을 실제 글에서 한 번 더 확인하고, 맞지 않으면 짐작해 고치지 말고 그 자리의 실제 글을 보고 '바꾸기 전'만 실제 글로 맞춘다(바꾼 뒤의 뜻은 그대로) — 판단이 서지 않으면 멈추고 보고한다.** 같은 파일의 편집은 적힌 순서대로(위에서 아래로) 한다 — 뒤 편집의 '바꾸기 전'은 앞 편집이 끝난 글 기준이다. 새 파일은 처음부터 끝까지 블록 그대로 쓴다(고친 파일을 통째로 다시 쓰지 않는다).
- **줄끝**: 저장소는 LF(`.gitattributes` `* text=auto eol=lf` — `.ps1`·`.bat`·`.cmd`만 CRLF)이고 이 계획의 블록도 LF다. 이 PC에서 정적 게이트 `scripts/ui/check_client_copy.py --prune`은 `scripts/ui/client_copy_gate.json`을 **CRLF로 다시 쓴다**(파이썬 `write_text`) — 이 계획은 그 파일을 **손으로 고치지 않는다**(도구 `--prune`만 — Task 1~3) — 그래서 줄끝을 맞추는 단계가 없다. 계획에 없는 까닭으로 그 파일을 손으로 고쳐야 하게 되면 고치기 바로 앞에 `& $PY -c "import pathlib; p = pathlib.Path('scripts/ui/client_copy_gate.json'); p.write_bytes(p.read_bytes().replace(b'\r\n', b'\n'))"`로 LF로 되돌린 뒤 고친다(Edit 도구는 CRLF 파일에서 LF 블록을 찾지 못한다). `git add` 때 'CRLF will be replaced by LF' 꼴의 경고가 나올 수 있다 — 괜찮다. 다른 파일은 도구가 LF로 쓴다(번역 도구는 `newline="\n"`). Git Bash의 `grep`은 CR을 숨겨 줄끝 확인에 쓰지 않는다 — `git ls-files --eol <경로>`로 본다.
- 표기: "편집 `경로`" = Edit 도구로 '바꾸기 전'을 '바꾼 뒤'로(여러 줄이면 묶음 전체가 한 번에 맞아야 한다), "새 파일 `경로`" = Write 도구로 그 내용 그대로, "채움 `이름`" = 저장소 밖(스크래치 폴더)에 그 이름으로 Write한 뒤 번역 도구 `fill client`에 넘긴다, "커밋 메시지 `이름`" = 저장소 밖(스크래치 폴더)에 그 이름으로 Write한 뒤 `git commit -F`로 넘긴다(메시지 안의 큰따옴표·줄바꿈이 셸을 거치지 않게 — C7·C8 구현 메모).
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY` — PowerShell `$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"`) — 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`. **번역 도구(`scripts/i18n/i18n_scan.py`)·정적 게이트(`scripts/ui/check_client_copy.py`)는 환경 변수 `PYTHONIOENCODING=utf-8`을 주고 돌린다**(이 PC의 cp949 콘솔에서 '−' 출력 때 멈춘다 — PowerShell `$env:PYTHONIOENCODING = "utf-8"`를 한 번 해 둔다). 관리 패널 테스트는 `OpenMascotAI_Server` 폴더에서 돈다(그 폴더의 `pytest.ini`).
- **번역 표(`OpenMascotAI_Client/Assets/Resources/Localization/en.json`)는 도구로만 바꾼다**(손 편집 금지). 글이 코드·씬에서 바뀔 수 있는 자리(Task 1~7 — 베이크가 있는 Task 3은 베이크한 씬을 옮긴 뒤)마다 `sync`를 한 번 돈다(남은 옛 항목을 지우고 새 키를 빈 영어로 넣는다) — 그다음 `fill client`로 영어를 채운다(이미 있는 키의 영어를 바꿀 때도 `fill`이 덮어쓴다 — Task 5·6·7). 확인은 `missing client`가 `[]`, `report`가 `OK`. 채움 파일은 `{"한국어 원문": "영어"}` 모양, 한국어·기호를 글자 그대로(이스케이프 없이 — 여러 줄 글의 줄바꿈만 JSON `\n`, 글 안의 큰따옴표만 `\"`) 쓴다. 영어는 이 앱의 번역 표 관례대로 ' — ' 대신 ' - '를 쓰고, 버튼·창 이름은 번역 표에 이미 있는 영어와 같게([Enroll]·[Calibrate]·[Download]·Close settings — 관리 패널 홈은 `Home`).
- 파일은 Edit·Write 도구로 고친다. **셸 heredoc으로 코드를 쓰지 않는다**(이 환경의 셸은 역슬래시를 바꿔 쓴다). 이 환경의 Write/Edit는 역슬래시-u 이스케이프(`\` 뒤 `u`와 16진 넷)를 풀어 저장한 사고가 있었다 — 이 계획의 코드 블록에는 그 꼴이 없다. C#의 `\n`·`\"`·`\\`는 그대로 쓴다. '↗'·'…'·'—'·'·'는 글자 그대로다. **빈 줄처럼 보이는 줄에 공백이 든 '바꾸기 전'**(Task 7의 `ProgramShutdown.cs` — 메서드 사이 줄이 공백 여덟 칸)은 그 공백까지 맞아야 한다 — Edit 도구가 맞추지 못하면 그 줄의 공백을 실제 파일에서 보고 맞춘다.
- 클라이언트 규칙(`OpenMascotAI_Client/CLAUDE.md`): 네임스페이스 = 폴더, 순수 로직은 asmdef에 두고 EditMode 테스트, MonoBehaviour·런타임 UI는 Assembly-CSharp(이 계획의 런타임 칸은 이미 있는 것을 고르거나 복제하고, 새 오브젝트는 정보 탭의 빈 줄 하나뿐이다 — 글 없는 칸). 화면에 보이는 새 한국어는 `Loc.T`/`Loc.F`, 상수로 두는 문구는 선언 줄에 `// loc-key`, 화면에 안 보이는 한국어(로그·오브젝트 이름)는 `Debug.Log*` 안이거나 `// loc-ignore`. `Assets/Tests`는 번역 검사 밖이다. **IL2CPP**: `Process.Start`(UseShellExecute)·새 P/Invoke·런타임 리플렉션을 쓰지 않는다(이 계획은 셋 다 쓰지 않는다).
- **새 `.cs`에는 `.meta`를 계획에 적힌 GUID로 함께 만든다**(Write 도구, 아래 블록 그대로 — 스크립트 `.meta`는 Unity 6 꼴 두 줄, 끝 줄바꿈 없음). Unity 검사는 스크래치 사본에서 돌리므로 Unity가 만든 `.meta`는 실제 저장소로 오지 않는다. 커밋의 `git add`에 `.meta`를 함께 넣는다.
- **씬(`Assets/Scenes/MainScene.unity`·`Assets/Scenes/IntroScene.unity`)은 베이커로만 바꾼다**(Task 3): 글자 표를 고친 뒤 스크래치 사본에서 `SettingsLayoutBaker.Bake` → `SettingTabOrderBaker.Bake`(그 베이커의 머리 주석이 정한 순서 — 시작 화면 씬은 `SettingsLayoutBaker.Bake`가 메인 씬을 저장한 뒤 더해 열어 글만 바꾼다)를 돌리고, 바뀐 파일이 두 씬뿐인지 해시로 본 뒤 그것만 실제 저장소로 옮기고, 한 번 더 구워 같은지(멱등) 본다. **옛 행·탭 베이커(머리 주석에 '재실행 금지' — `SettingsSaveUiBaker`·`LogDeleteConfirmBaker`·`AlertSkinBaker`·`IntroSceneBaker` 등)는 돌리지 않는다.** 글자 표는 글(`m_text`)만 바꾸고 글자 크기는 건드리지 않는다. **투명 창: 보이고 숨기는 것은 `SetActive`만**(알파 0 프레임 금지 — 받기 줄의 제목 자리·그림자·빈 줄 모두; 딤 색 바꾸기는 불투명에 가까운 0.8이라 해당하지 않는다). 말풍선 대사(`Live2D/ActionManager.cs`), 말풍선·입력창 머리 기준 배치, 대화 중 대기·터치 모션 쉬기, 트레이·위성 배치(7묶음 순서), '새 대화 시작'(확인 없이 — 사용자 결정), R7 말풍선 줄, 영어 이름 "Lucia"는 손대지 않는다.
- **Unity는 실제 프로젝트가 아니라 스크래치 사본에서만 돌린다**(에디터가 실제 프로젝트를 열고 있어도 되게, 실제 `Library`를 건드리지 않게). 준비가 사본(`%TEMP%\omac9` 정션)·빌드 폴더(`%TEMP%\omac9b` 정션)·도우미 스크립트를 만든다(C7·C8의 `omac8`·`omac8b`와 따로 — 남아 있어도 쓰지 않는다). 무거운 실행(Unity·빌드·실빌드)은 **한 번에 하나**, CPU를 제한한다 — **`ProcessorAffinity = 0xF`(논리 프로세서 4개)**, `PriorityClass = BelowNormal`, 모든 Unity 실행(테스트·베이크·빌드)에, Unity가 띄우는 컴파일러·IL2CPP 자식 프로세스까지(`Invoke-ScratchUnity`가 띄울 때 셸의 제한을 물려주게 한다). 이 PC는 무거운 부하에서 멈춘다(2026-10-22 하루에 세 번 — IL2CPP 빌드 중 두 번과 부팅 직후 유휴 때 한 번; 매달 펌웨어 치명 오류 이력). Unity가 도는 동안 pytest·브라우저·다른 빌드도 겹쳐 돌리지 않는다(Task의 파이썬 명령은 Unity 명령이 끝난 뒤에). 실빌드 앱도 한 번에 하나다(앞 실행이 끝나 꺼진 뒤 다음). 다른 무거운 작업(다른 에이전트의 빌드·테스트·브라우저 확인)이 돌고 있으면 기다린다. Unity를 기다릴 때는 띄운 그 PID로만(`Invoke-ScratchUnity`가 `Unity PID …` 줄을 찍는다 — 이름으로 기다리지 않는다: 사용자의 Unity 에디터가 열려 있을 수 있다). **PC가 멈췄으면(무엇을 하던 중이든) 다시 켠 뒤**: ① 스크래치 사본을 통째로 지운다 — 정션을 거치지 말고 대상 폴더 `<스크래치>\c9unity`를 지운다(도우미 `c9unity.ps1`도 그 안이라 함께 지워진다); ② 스크래치 빌드 폴더 `<스크래치>\c9build`를 비운다; ③ 준비의 Step 1~3(폴더·정션 — 이미 있으면 그대로, 도우미, 첫 복사)을 다시 한다; ④ 멈춘 그 Step을 처음부터 다시 한다(Step 첫 줄의 `Sync-Scratch`가 사본을 그때의 실제 저장소로 맞춘다 — 커밋한 앞 Task는 다시 하지 않는다; 베이크 Step에서 멈췄으면 실제 저장소의 씬 둘이 `git status`에 바뀌어 보이는지 보고, 바뀌었으면 `git diff --stat`로 그 Task의 베이크가 옮긴 것인지 확인한 뒤 판단이 서지 않으면 멈추고 보고한다). 실제 프로젝트·저장소는 건드리지 않는다. 까닭: 멈출 때 쓰던 파일은 크기만 남고 내용이 0이 될 수 있고(NTFS는 파일 내용을 저널링하지 않는다), Unity의 증분 빌드·캐시는 크기·시각이 같으면 그 파일을 다시 쓰지 않는다 — 2026-10-22에 빌드 폴더의 `boot.config`가 그렇게 비어 확인용 빌드가 플립 모델로 떠 주 모니터 전체를 검게 덮었다. 그래서 빌드마다 `boot.config`의 `force-d3d11-bitblt-model=` 줄을 보고, 실빌드마다 투명 창 검사(주 모니터의 거의 검은 비율)가 돈다.
- **사용자의 실제 서버·관리 패널·데이터는 건드리지 않는다.** 실빌드 확인은 확인용 빌드(제품 이름 `OpenMascotAI C9 Check` — PlayerPrefs·LocalLow를 사용자 앱과 따로 쓴다)의 `settings.json`에 스크래치 포트 47546을 쓰고(아무도 듣지 않는다 — 서버가 꺼진 화면; 원인 R2는 문서용 주소 `192.0.2.1`), 관리 패널은 검사 인자 `-panelports 47994-47997`로 아무도 듣지 않는 스크래치 포트만 보게 한다(관리 패널의 포트 3990~4009·`OpenMascotAI_Server/data/`·사용자의 LocalLow `MelissaIndustry\OpenMascotAI`·레지스트리 `MelissaIndustry\OpenMascotAI`·`Builds` 폴더는 건드리지 않는다 — 관리 패널을 띄워야 보이는 시작 화면 L2는 사용자 점검표로). 가짜 서버는 쓰지 않는다. 무인 확인은 **아무것도 누르지 않는다** — 확인 카드는 `-confirmpreview`가 펼쳐 찍고 접기만 하고(대화 기록 [전체 삭제] 확인은 [취소]와 같은 길로 접는다 — 아무것도 지우지 않는다), 우클릭 메뉴는 `-contextmenu`가 띄워 찍고 닫기만 하며, 말 감지 파일 카드는 `-vadmissing`이 없는 화면으로 보이기만 한다([받기]·[등록]·[보정]·잠금 폼은 누르지 않는다 — 손으로 봐야 할 것은 사용자 실측 점검표로). 사용자의 캐릭터 앱이 켜져 있으면 확인용 빌드가 단일 인스턴스 가드로 끝나므로 멈추고 사용자에게 잠시 꺼 달라고 보고한다(대신 끄지 않는다).
- Expected의 EditMode 수는 준비에서 잰 기준선(`B` — 시작 커밋에서; C7·C8 끝은 3632, 알려진 실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`(서드파티) 포함)에 더한 값이다 — 이 계획이 더하는 EditMode 테스트는 52개(Task 0 +29, Task 1 +5, Task 2 +0, Task 3 +6, Task 4 +1, Task 5 +4, Task 6 +4, Task 7 +3). `scripts/i18n`·`scripts/ui` 테스트 수는 준비 Step 5에서 잰 수(`P passed, S skipped` — C7·C8 끝 `277 passed, 3 skipped`)에 Task 2가 하나를 더한다(`278 passed, 3 skipped`), 관리 패널 `tests/manager/test_web_ui_static.py`는 준비에서 잰 수(209) 그대로. 정적 게이트 기준치 14(시작) → 14(Task 0 그대로) → 4(Task 1) → 3(Task 2) → 0(Task 3 — 예외 5 → 3).
- **빨강 단계의 컴파일 오류 글**: Unity 로그에는 같은 컴파일 오류가 한국어 메시지가 깨진 꼴(계획 확인 때 본 꼴: `error CS0117: 'UiTextDumpModel'?먮뒗 'IsOverflowing'??????뺤쓽媛 …`)과 바른 꼴로 두 번 적히기도 한다 — 도우미 `Show-CompileErrors`는 자리·번호가 같으면 바른 꼴 하나만 보인다. 그래도 Expected에 적은 한국어 메시지는 뜻을 보인 것이니 오류 번호(`CS0117`·`CS0103`·`CS0122`·`CS1501`…)와 그 줄의 형식·멤버 이름으로 맞춘다.
- 추적하지 않는 `result.json`(저장소 루트 — 있다면)과 다른 일의 파일은 건드리지 않는다. `git add`는 각 Task에 적은 파일만. 푸시하지 않는다.
- 커밋 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.
- **개인정보**: 이 계획과 커밋에는 실제 주소·장치 이름·이 PC의 사설 주소를 쓰지 않는다(예시 주소는 문서용 `192.0.2.x`). 캡처·글 쏟기·로그 파일은 스크래치에만 둔다 — 화면에 사용자의 다른 창이 찍힐 수 있으므로 커밋하지 않고 보고에도 옮기지 않는다.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `Layout/UiTextDumpModel.cs`·`GUI/Localize/UiTextDump.cs` | 글 쏟기의 넘친 글에 줄바꿈 없는 글의 가로 넘침도(`IsOverflowing` — Task 0, C7·C8 M-2) |
| `Layout/TextFitRules.cs`·`GUI/Widgets/TextHeightFit.cs` | 글 높이 맞춤 묶음이 글의 세로 정렬대로(`GroupAlignment` — Task 0, M-1) |
| `GUI/Widgets/HoverHint.cs` | 풍선 카드는 판의 레이아웃 묶음 밖·평문·가짜 null(Task 0 — I-1·M-13·I-2) |
| `GUI/CharacterUi/CharacterMappingController.cs`·`.Motions.cs`·`.AutoGenerate.cs`·`GUI/Bootstrap/UiRuntimeBootstrap.Core.cs` | 부위 줄 버튼(가짜 null — I-2)·기본 제공 줄 이름표·'목록 밖' 풍선(I-5·M-7)·채우기 실패 줄(M-9)·제목 배지 풍선(M-12)·Esc는 확인 카드부터(`AllowClose` — M-5)(Task 0) |
| `Characters/CharacterLoader.Wire.cs`·`GUI/SettingsUi/SaveController.cs` | 런타임의 남은 'GetComponent…() ??'(Task 0 — I-2) |
| `Layout/TrayMenuModel.cs`·`Windows/Tray/TrayIconService.cs`·`GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs` | 네이티브 메뉴 글 '&&'(`NativeLabel` — I-3)·트레이 '대화 기록' 열기/앞으로(M-3)·낡은 주석(M-11)(Task 0) |
| `Settings/SettingsTabNames.cs`·`JarvisHost/JarvisHost.Tools.cs` | 자비스 탭 이름 — 짧은 이름·영어 화면 이름·못 찾으면 실패와 탭 목록(Task 0 — M-4) |
| `Characters/Ui/MappingNames.cs`·`MappingWindowModel.cs`·`CharacterUiModel.cs`·`GUI/CharacterUi/EmotionImageCardController.cs`·`GUI/SettingsUi/SaveInstantlyBadges.cs` | 3D 기본 제공 움직임 이름표(`BuiltinNames` — I-5)·알려진 확장자·같은 이름(M-8)·'목록 밖' 풍선(M-7)·배지 풍선 글·할 일(M-12)·저장 실패 본문 셋(M-6)(Task 0); 자비스 배지 풍선(Task 5 — M9) |
| `GUI/SettingsUi/DebugTabController.cs`·`Layout/StatusLightLabels.cs`·`Notifications/DoNotDisturbRules.cs`·`GUI/Widgets/StatusLights.cs`·`Layout/ContextMenuModel.cs` | 진단 약한 참조(M-13)·옛 트레이 이름 주석(M-11)(Task 0) |
| `docs/superpowers/specs/2026-10-16-character-app-ui-design.md` | §7 표·목록 — 기본 제공 이름표·'목록 밖' 풍선·저장 실패 글(Task 0) |
| `Server/Protocol/ChatTurnNotices.cs`·`Server/ServerClient.Protocol.cs` | 대화 실패 안내 — '관리 패널 {홈}에서 서버 상태를 확인해 주세요.'(화면 이름은 부르는 쪽이 `Intro/Model/PanelScreens.Home`으로 넘긴다)(Task 1) |
| `Server/Protocol/NewConversationRequest.cs` | 새 대화 '연결 없음'에 할 일(Task 1 — C7·C8 M-12) |
| `Settings/SoundMicText.cs`·`GUI/SettingsUi/VoiceTabController.Flow.cs` | 내 목소리 카드 "서버에 연결되면 등록 상태가 보여요."·멈춘 뒤 `Canceled`(Task 1); 동의 줄 링크 `VadTermsUrl`·`AgreeLink`(Task 3); `too_short` 주석(Task 7 — M7) |
| `Server/Downloads/AudioModelDownloader.cs` | 받기 실패 두 줄·받기 취소에 할 일(Task 1 — M8); 지난 받기의 실패·취소 글이 남았는가 `HasResultLine`(Task 4 — M1) |
| `Settings/LockText.cs` | 잠금 폼 오류 셋 "무슨 일 + 할 일"(Task 1 — M6) |
| `Jarvis/JarvisDispatcher.cs` | 단축키·키 확인 글 "'{0}'을(를)"(Task 1) |
| `scripts/i18n/i18n_scan.py`·`scripts/i18n/test_i18n_scan.py`·`scripts/i18n/allowlist.txt`·`scripts/ui/terms.json` | 서버 GPU 용도 키('감정분석')는 관리 패널 표에만(`SERVER_TABLES` — M4), keep 근거를 지금 자리로, 용어 사전 새 이름 아홉(스펙 §10-3 — 사람용 glossary, 검사 규칙은 그대로)(Task 2) |
| `Settings/SettingsLayoutSpec.cs`·`Editor/SettingsLayoutBaker.cs`·`Editor/SettingsSaveUiBaker.cs` | 글자 표 — 옛 안내 팝업 머리 둘·설정 창 닫기 확인 카드 머리(`CloseCardTitle`)·동의 줄 보이는 글만, 새 표 `IntroTexts`와 시작 화면 씬 굽기(`ApplyIntroTexts` — 메인 씬 저장 뒤 더해 열기), 옛 베이커의 대조 상수 `AlertHead`(Task 3) |
| `GUI/SettingsUi/VadCardView.cs` | 동의 줄 링크를 런타임에 강조색으로(Task 3); 받기 줄 줄이기(꺼진 제목 자리 끄기·세로 맞춤)·진행 칸 규칙(Task 4) |
| `Settings/SettingsViewRules.cs`·`AudioBridge/UtteranceSampler.cs` | 받기 진행 칸을 다시 열 때 보일지 `VoiceDetectionStatusVisible`(Task 4 — M1); 녹음 시작 거부 까닭 `StartRefused`·예기치 않은 예외는 `RecorderUnavailable`(Task 4 — M4) |
| `Layout/UiTheme.cs`·`GUI/Widgets/ToggleSwitchVisual.cs` | 잠긴 스위치 색 `SwitchTrack`·`SwitchKnob`과 가운데 카드 딤 `ModalDim`, 스위치가 잠김을 폴링(Task 5) |
| `GUI/Widgets/ModalCardLook.cs` (새)·`GUI/SettingsUi/SettingsSaveStatusView.cs` | 창 안 가운데 확인 카드를 불투명 판으로(딤 0.8·판 위 그림자 끄기), 설정 창 카드에 적용·확인 카드는 이 창 안만 센다·무인 미리보기 `ShowClosePreview`(Task 5) |
| `GUI/Widgets/InlineConfirmCard.cs`·`GUI/SettingsUi/SaveInstantlyBadges.cs` | `AnyOpen(window)`(Task 5 — C5·C6 M1); 자비스 줄 배지 풍선을 `AddToRow`가 단다(Task 5 — M9) |
| `Layout/AboutText.cs`·`GUI/SettingsUi/AboutTabView.cs` | 정보 탭 링크 사이 `Gap`(앞뒤 두 칸)·링크 줄과 개발자 표기 사이 빈 줄·펼친 라이브러리 링크 넷의 씬 색(순수 파랑)을 강조색으로(`AccentLinkColor` — 씬은 그대로)(Task 5) |
| `GUI/SettingsUi/JarvisTabController.cs` | 자비스 고급 '도구 허용' 긴 줄 넷 줄이기·배지 주석(Task 5) |
| `Layout/LogDeletePrompt.cs`·`GUI/Log/LogController.cs`·`.Deletion.cs`·`.Sessions.cs` | 대화 기록 삭제 확인 카드 머리 = 그 카드를 연 버튼·메뉴 이름(`Title`)·메뉴 항목도 같은 상수·한 건('대화 한 건 삭제')과 세션 글(C7·C8 I-4)·카드 불투명 판·낡은 주석(M-11)(Task 6) |
| `Assets/TextMesh Pro/Resources/TMP Settings.asset` | 일반 대체 글꼴 `m_fallbackFontAssets` — GalmuriMono9 SDF(‘↗’를 글 색 단색으로 — 손 편집 한 줄: 베이커가 아니라 TextMeshPro 설정 에셋)(Task 6) |
| `Settings/UiDebugArgs.cs`·`GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` | 무인 미리보기 `-confirmpreview close`·`logdelete`, `-hangulbreak` 로그는 인자·확인 실행 때만·에디터에서는 바꾸지 않는다(C7·C8 M-10)(Task 6) |
| `Settings/GeneralTabModel.cs`·`Windows/Watchers/DesktopObserver.cs`·`GUI/UISettingEnums.cs` | 화면 읽는 해상도 해석 규칙 하나(`PixelHeights`·`PixelHeightOf`)·옛 enum 지움(Task 7 — M5)·주석(M7) |
| `GUI/Lock/PowerController.cs`·`Windows/Process/ProgramRebooter.cs`·`ProgramShutdown.cs` | 쓰지 않는 옛 팝업으로 가는 죽은 길 지우기(Task 7) |
| `GUI/SettingsUi/WidgetAdapters.cs` | `DropdownTextWidget` 주석(Task 7 — M7) |
| `Assets/Tests/EditMode/…` | 새 `Layout/RuntimeCodeGuardTests`(+`.meta`)와 고친 `Layout/UiTextDumpModelTests`·`Layout/TextFitRulesTests`·`Layout/TrayMenuModelTests`·`Settings/SettingsTabNamesTests`·`Characters/MappingNamesTests`·`Characters/MappingWindowModelTests`·`Characters/CharacterUiModelTests`(Task 0); 고친 `Server/ChatTurnNoticesTests`·`Server/NewConversationRequestTests`·`Settings/LockTextTests`·`Settings/SoundMicTextTests`·`Jarvis/ConfirmMessageTests`·`UiText/PureUiTextDumpTests`(Task 1); 고친 `Settings/SettingsLayoutSpecTests`·`Settings/SoundMicTextTests`·`UiText/SceneTextSourcesTests`(Task 3); `Settings/SettingsViewRulesTests`(Task 4); `Layout/UiThemeTests`·`Layout/AboutTextTests`(Task 5); `Layout/LogDeletePromptTests`·`Settings/HangulLineBreakTests`·`Settings/UiDebugArgsTests`(Task 6); `Settings/GeneralTabModelTests`·`Settings/AboutCardSceneTests`(Task 7) |
| `Assets/Scenes/MainScene.unity`·`Assets/Scenes/IntroScene.unity` | 베이커(`SettingsLayoutBaker` → `SettingTabOrderBaker`)가 굽는다(손 편집 없음 — Task 3) |
| `Assets/Resources/Localization/en.json`·`scripts/ui/client_copy_gate.json` | 도구가 고친다(Task 0·1·2·3·5·6·7 — 게이트는 Task 1~3의 `--prune`만) |

(경로의 `Settings/…`·`Server/…`·`Layout/…`·`GUI/…`·`Jarvis/…`·`JarvisHost/…`·`Characters/…`·`Notifications/…`·`AudioBridge/…`·`Windows/…`·`Editor/…`는 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/…` 아래, `Tests/…`는 `OpenMascotAI_Client/Assets/Tests/EditMode/…` 아래. 새 `.cs`마다 `.meta`가 함께 있다.)

---

### 준비: 스크래치 Unity 사본·도우미·기준선과 '전' 세트(이 계획이 바꾸는 화면)

Unity 검사는 실제 프로젝트가 아니라 스크래치 사본에서 돌린다(작업 환경). 사본은 한 번 만들고, 검사 때마다 실제 저장소의 `Assets`·`Packages`·`ProjectSettings`를 사본에 맞춘 뒤(`/MIR` — 바뀐 파일만 복사) Unity를 배치로 한 번 돌린다. 스크래치패드 경로가 길어 Unity·IL2CPP가 260자를 넘을 수 있으므로 `%TEMP%\omac9`(사본)·`%TEMP%\omac9b`(빌드) 정션으로 짧게 부른다. 확인 도구는 C7·C8의 셋(`c7c8unity.ps1`·`c7c8run.py`·`c7c8check.py` — C7·C8 계획 준비 Step 2의 블록)을 그대로 쓰고 이름·정션·제품 이름·스크래치 포트·주석만 바꿨으며(시작 화면 씬 `$Intro`를 더했다 — Task 3이 굽는다), `c9check.py`에는 파일 전체 검사 둘(`--zero-all` — 모든 자리의 금지어 0, `--no-overflow-all` — 넘친 글 0)을 더했다. '전' 세트는 **이 계획이 바꾸는 화면**만 한국어(시작 화면 원인 둘 포함)·영어로 남긴다 — 소리·마이크 탭(내 목소리 카드 상태 줄, `-vadmissing`의 말 감지 파일 카드), 서버 연결·업데이트 탭과 시작 화면의 '↗', 정보 탭, 자비스 고급 '도구 허용'·'파일 색인'(잠긴 하위 칸), 가운데 확인 카드(언어 바꾸기 — 닫기 확인 카드와 같은 껍데기)·내 목소리 지우기 확인, 대화 기록 창. 모든 화면의 '후' 세트는 Task 8이 찍고 Task 9가 이 '전'과 나란히 본다(바뀌지 않는 화면은 C7·C8 끝 그대로다 — '후'만 본다). '전'의 글 쏟기는 줄바꿈 없는 글의 가로 넘침을 세지 않는다 — 그 표시는 Task 0이 더한다(그래서 Task 8은 '전'과 견주지 않고 넘친 글 0을 본다).

**Files:** 저장소 변경 없음(스크래치만).

- [ ] **Step 1: 스크래치 폴더와 정션**

`<스크래치>`는 이 세션의 스크래치패드 폴더다(시스템 안내의 Scratchpad directory). PowerShell:

```powershell
$S = "<스크래치>\c9unity"; $SB = "<스크래치>\c9build"
New-Item -ItemType Directory -Force $S, $SB | Out-Null
if (-not (Test-Path "$env:TEMP\omac9")) { cmd /c mklink /J "$env:TEMP\omac9" "$S" }
if (-not (Test-Path "$env:TEMP\omac9b")) { cmd /c mklink /J "$env:TEMP\omac9b" "$SB" }
Get-Item "$env:TEMP\omac9", "$env:TEMP\omac9b" | Select-Object FullName, LinkType, Target
```

Expected: 둘 다 `LinkType`이 `Junction`이고 `Target`이 `<스크래치>\c9unity`·`<스크래치>\c9build`. (이미 다른 곳을 가리키면 `cmd /c rmdir "%TEMP%\omac9"`로 정션만 지우고 다시 만든다.)

- [ ] **Step 2: 도우미 스크립트와 확인 도구**

`<스크래치>\c9unity\c9unity.ps1`을 아래 내용으로 만든다(Write 도구 — 저장소 밖이라 커밋하지 않는다). C7·C8 도우미와 같은 꼴(사본 맞추기·Unity 한 번(CPU 제한, 자식 프로세스까지)·결과 XML·컴파일 오류·베이크 로그·바뀐 파일 보기·베이크한 파일 하나 옮기기·멱등 보기)이고 정션 `omac9`·제품 이름 `OpenMascotAI C9 Check`·시작 화면 씬 `$Intro`(Task 3)만 다르다.

```powershell
# c9unity.ps1 — 캐릭터 앱 C9 계획의 Unity 검사 도우미(스크래치 전용 — C7·C8의 c7c8unity.ps1과 같고 정션·제품 이름·시작 화면 씬·주석만 C9). 쓰는 법: . "<스크래치>\c9unity\c9unity.ps1"
# 실제 저장소의 클라이언트를 스크래치 사본에 맞추고(Sync-Scratch), Unity를 배치로 한 번 돌리며(Invoke-ScratchUnity — CPU 제한: 논리 프로세서 4개·낮은 우선순위,
# 자식 프로세스까지), 결과 XML을 읽는다(Read-TestRun).
# C9는 한 번 굽는다(Task 3 — 메인 씬의 옛 안내 팝업 머리 둘·설정 창 닫기 확인 카드 머리·말 감지 파일 카드 동의 줄, 시작 화면 씬의 자리 글 셋):
# 사본에서 SettingsLayoutBaker.Bake → SettingTabOrderBaker.Bake를 돌리고, 바뀐 파일을 보고(Show-BakeChanges) 두 씬(메인·시작 화면)만 실제 저장소로
# 옮긴 뒤(Copy-BakedFile) 다시 구워 같은지(Test-FileSame — 멱등) 본다.
$Repo   = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$Live   = "$Repo\OpenMascotAI_Client"
# %TEMP%는 8.3 짧은 이름(사용자 이름이 길면 "…~1" 꼴)일 수 있다 — Unity에 짧은 이름 경로를 주면 에디터의 Resources.Load가 null을 돌려
# GraphicsPresetDesignTests 등 9개가 실패한다(2026-10-16 확인). 그래서 긴 이름으로 바꾼 정션 경로를 Unity에 준다.
$Tmp    = (Get-Item $env:TEMP).FullName
$Proj   = "$Tmp\omac9\OpenMascotAI_Client"     # 정션 경로(긴 이름) — Unity에는 늘 이 경로를 준다
$Unity  = "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe"
$Scene  = "Assets\Scenes\MainScene.unity"
$Intro  = "Assets\Scenes\IntroScene.unity"   # 시작 화면 씬 — Task 3의 베이크가 자리 글 셋을 바꾼다(SettingsLayoutSpec.IntroTexts)

function Sync-Scratch {
  foreach ($d in "Assets", "Packages", "ProjectSettings") {
    robocopy "$Live\$d" "$Proj\$d" /MIR /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy 실패($d): 종료 코드 $LASTEXITCODE" }
  }
  # ReleaseLayoutTests가 <프로젝트>\..\scripts\package-release.ps1을 읽는다 — 저장소와 같은 자리(사본 옆)에 둔다
  robocopy "$Repo\scripts" "$Tmp\omac9\scripts" package-release.ps1 /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
  if ($LASTEXITCODE -ge 8) { throw "robocopy 실패(scripts): 종료 코드 $LASTEXITCODE" }
  # 사본은 제품 이름을 따로 쓴다 — 같으면 사본의 Unity(EditMode의 TestResults.xml)와 확인용 빌드가 사용자 앱의 LocalLow 폴더(persistentDataPath)와
  # PlayerPrefs 레지스트리 키를 함께 쓴다. exe 이름·창 고르기·단일 인스턴스 뮤텍스는 제품 이름을 쓰지 않는다.
  $ps = "$Proj\ProjectSettings\ProjectSettings.asset"
  $t = [IO.File]::ReadAllText($ps)
  $u = $t -replace '(?m)^  productName: OpenMascotAI$', '  productName: OpenMascotAI C9 Check'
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
  # 같은 오류가 한국어 메시지가 깨진 꼴('??' 섞임 — 컴파일러 출력을 다른 코드 페이지로 읽은 줄)과 바른 꼴로 두 번 적힐 수 있다 — 자리·번호가 같으면 바른 꼴 하나만
  $all = @(Select-String -Path $Log -Encoding UTF8 -Pattern "error CS" | ForEach-Object { $_.Line })
  $seen = @{}
  @(foreach ($l in @($all | Where-Object { $_ -notmatch '\?\?' }) + $all) {
    $key = $l.Split(':')[0] + '|' + [regex]::Match($l, 'error CS\d+').Value
    if (-not $seen.ContainsKey($key)) { $seen[$key] = $true; $l }
  }) | Select-Object -First 20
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
$f = "<스크래치>\c9unity\c9unity.ps1"
Set-Content -Path $f -Value (Get-Content -Raw -Encoding UTF8 $f) -Encoding UTF8 -NoNewline
. $f; Read-TestRun "$Proj\Logs\없음.xml"
```

Expected: `결과 XML 없음 — 컴파일 실패일 수 있다(로그의 error CS를 본다)`(글자가 깨지지 않는다).

확인 도구 둘도 지금 만든다(Write — 커밋하지 않는다, 이 준비와 Task 8·9가 쓴다). `<스크래치>\c9run.py` — 빌드 폴더 exe 옆에 확인용 `settings.json`(서버 주소 비움·포트 47546 — 아무도 듣지 않는 스크래치 포트, 자비스·파일 색인·업데이트 확인 끔, 칸 하나씩 `--set`)을 쓰고 인자를 주어 띄운 뒤 로그의 `shown rect=` 줄(`[DebugArgs]`·`[IntroDump]`)마다 그 사각형만 캡처하고(`--shots`), 기대한 줄 수를 보면 끈다. 로그에 있어야 할 글·없어야 할 글(`--log-has`·`--log-lacks`)과 투명 창(주 모니터의 거의 검은 비율 — 그림은 저장하지 않는다)도 본다. 화면을 누르거나 글을 치지 않는다:

```python
# c9run.py — 캐릭터 앱 C9 실빌드 확인·'전'·'후' 캡처(스크래치 전용, 커밋하지 않는다 — C7·C8의 c7c8run.py와 같고 스크래치 포트만 47546으로 바꿨다:
# C7·C8 확인 도구가 같은 때에 다른 사본에서 돌아도 겹치지 않게). 투명 창 검사의 '메인 화면' 시점은 첫 [DebugArgs] shown 줄(-contextmenu·-mappingwindow만 쓰는 실행도 검사를 받는다).
# 스크래치 빌드 폴더의 exe 옆에 확인용 settings.json을 쓰고(서버 주소 비움·포트 47546(스크래치 포트 — 사용자의 서버 3545가 아니다)·자비스·업데이트 확인 끔,
# '고급 설정 보기' 저장값은 --advanced, 칸 하나씩 --set — 사용자 설정은 건드리지 않는다), 인자를 주어 띄운 뒤 로그의
# "[DebugArgs] … shown rect=x0,y0,x1,y1" 줄마다 그 사각형만 캡처한다(--shots — 창 밖 바탕화면은 찍지 않는다).
# 끝나는 조건: 기대한 "shown" 줄 수(--expect)를 다 보거나 --seconds가 지나면 프로세스를 끈다. 로그에 있어야 할 글(--log-has)·없어야 할 글(--log-lacks)을 보고,
# 마지막에 확인할 로그 줄을 요약한다(주소가 든 줄은 옮기지 않는다 — 요약은 표식 줄만).
# 투명 창 검사(늘 — 창 사각형 캡처로는 보이지 않는다): 띄우기 전과 메인 화면이 뜬 뒤(첫 "[DebugArgs] … shown" 줄) 주 모니터 전체를 잡아
# 거의 검은 픽셀의 비율(1/8로 줄여 채널 최댓값 < 12)을 재고, BLACK_RISE 이상 오르면 실패한다 — 투명 창이 깨지면(예: 플립 모델 스왑체인) 앱이 주 모니터를
# 검게 덮는다(2026-10-22 — 빌드 중 PC가 멈춰 비어 버린 boot.config). 화면 그림은 저장하지 않는다(사용자의 다른 창이 비친다 — 비율만 쓴다).
# 사용: python c9run.py <빌드 폴더> <출력 폴더> <이름> [--lang ko|en] [--advanced] [--set 경로=JSON값 …] [--expect N] [--seconds S] [--shots]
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
         "[CharacterMapping]", "[DebugTab]", "[UiBootstrap] 글 높이 맞춤", "[UiBootstrap] 팝업 머리", "[UiBootstrap] 잠금 탭", "[UiBootstrap] 서버 탭", "[UiBootstrap] '설정 초기화'",
         "[UiBootstrap] 화자 카드", "[UiBootstrap] 자비스 배선", "[UiBootstrap] 새 대화")
BLACK_MAX = 12      # 채널 최댓값이 이보다 작으면 '거의 검정'
BLACK_RISE = 0.25   # 띄우기 전보다 거의 검은 비율이 이만큼 이상 오르면 투명 창이 깨진 것으로 본다


def black_ratio(image_grab):
    """주 모니터(ImageGrab.grab()의 기본 — 주 모니터만)의 거의 검은 픽셀 비율. 1/8로 줄여(8×8 평균) 센다. 그림은 메모리에서만 쓰고 저장하지 않는다."""
    small = image_grab.grab().convert("RGB").reduce(8)
    px = list(small.get_flattened_data() if hasattr(small, "get_flattened_data") else small.getdata())   # Pillow 12+ — getdata는 경고(Pillow 14에서 빠진다)를 stderr에 낸다
    return sum(1 for r, g, b in px if max(r, g, b) < BLACK_MAX) / max(1, len(px))


def write_settings(build, lang, advanced, sets):
    """확인용 settings.json — 서버 주소 비움(이 컴퓨터)·포트 47546(아무도 듣지 않는 스크래치 포트), 자비스·파일 색인·업데이트 확인 끔."""
    data = {
        "version": 6,
        "server": {"ip": "", "port": "47546", "accessToken": ""},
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

`<스크래치>\c9check.py` — 글 쏟기 파일의 자리별 수·표지 없는 줄·있어야 할/없어야 할 글·자리, 자리별로 있어야 할 글(`--where-has 자리=글`)과 없어야 할 글(`--where-lacks 자리=글` — 부분 일치, `--where-lacks-exact 자리=글` — 글 통째로), 금지어 위반과 `--zero 자리`(앞부분이 같은 자리의 금지어 위반이 0)·`--zero-all`(파일의 모든 자리 — 기본 보기·창·확인 카드·알림·우클릭 메뉴 파일에만 쓴다), 넘친 글(글 쏟기의 `overflow` — TMP 넘침·말줄임, Task 0 뒤에는 줄바꿈 없는 글의 가로 넘침도): 늘 목록을 보이고, `--no-overflow 자리`·`--no-overflow-path 조각`·`--no-overflow-all`(파일 어디에도 없어야 한다), `--overflow-new 다른파일`:

```python
# c9check.py — 캐릭터 앱 C9 글 쏟기 파일 확인(스크래치 전용, 커밋하지 않는다 — C7·C8의 c7c8check.py에 파일 전체 검사 둘(--zero-all·--no-overflow-all)을 더했다).
# 글 쏟기(-uitextdump) 파일을 읽어 자리별 글 수, 단계 표지 없는 줄("unclassified"), 있어야 할 글·없어야 할 글, 있어야 할 자리·없어야 할 자리,
# 금지어 검사(scripts/ui/check_simple_view.py) 결과를 자리·규칙별로 센다. 실패(표지 없는 줄이 있거나, 있어야 할 글·자리가 없거나, 없어야 할 글·자리가
# 있거나, --zero 자리의 금지어 위반이 0이 아니면) 종료 코드 1. --where-has 자리=글 은 그 자리(예: settings/Menu)의 글 가운데 하나가 그 글을 품어야 한다
# (부분 일치). --where-lacks 자리=글 은 그 반대 — 그 자리의 어느 글도 그 글을 품지 않아야 한다. --where-lacks-exact 자리=글 은 그 자리에 글 통째로 같은 것이
# 없어야 한다(예: 빈 목록 표시 '—' — 부분 일치면 '앱 — …' 같은 줄까지 걸린다). --zero 자리 … 는 그 자리(앞부분 일치)의 금지어 위반이 0이어야 한다.
# 넘친 글(캐릭터 앱 C7·C8 — 글 쏟기의 "overflow": "경로 | 글", TMP 넘침·말줄임): 늘 자리별 수와 목록을 보이고, --no-overflow 자리 … 는 그 자리(앞부분 일치)에
# 넘친 글이 없어야 하며, --overflow-new 다른파일 은 이 파일에만 있는 넘친 글(같은 언어·자리·경로가 다른 파일에 없는 것 — 예: 현대 규칙 실행에만 넘친 글)을
# 보이고 하나라도 있으면 실패한다. --no-overflow-path 조각 … 는 경로에 그 조각이 든 넘친 글이 없어야 한다(예: DndHint — 영어 안내가 끝까지 보인다).
# 캐릭터 앱 C9: --zero-all 은 파일의 모든 자리에서 금지어 위반이 0이어야 하고(기본 보기·창·확인 카드·알림·우클릭 메뉴 — 고급 보기 파일에는 쓰지 않는다),
# --no-overflow-all 은 파일 어디에도 넘친 글이 없어야 한다(C7·C8 끝에 남았던 넘침 — 자비스 '도구 허용' 긴 줄·'Show chat only' — 을 C9가 고쳤다).
# 사용: python c9check.py <저장소 루트> <파일> [--present 글 …] [--absent 글 …] [--where 자리 …] [--no-where 자리 …] [--where-has 자리=글 …]
#                         [--where-lacks 자리=글 …] [--where-lacks-exact 자리=글 …] [--zero 자리 …] [--zero-all] [--no-overflow 자리 …] [--no-overflow-all]
#                         [--no-overflow-path 조각 …] [--overflow-new 다른파일]
import argparse
import collections
import json
import sys
from pathlib import Path


def overflow_items(items):
    """(lang, where, 경로) → 글 — 글 쏟기의 넘친 글 항목."""
    out = {}
    for i in items:
        o = i.get("overflow")
        if o:
            path, _, text = o.partition(" | ")
            out[(i.get("lang", ""), i.get("where", ""), path)] = text
    return out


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
    p.add_argument("--where-lacks-exact", nargs="*", default=[])
    p.add_argument("--zero", nargs="*", default=[])
    p.add_argument("--zero-all", action="store_true")
    p.add_argument("--no-overflow", nargs="*", default=[])
    p.add_argument("--no-overflow-all", action="store_true")
    p.add_argument("--no-overflow-path", nargs="*", default=[])
    p.add_argument("--overflow-new", default=None)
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
    for pair in a.where_lacks_exact:
        w, _, t = pair.partition("=")
        if t in by_where.get(w, set()):
            print(f"  {w}에 없어야 할 글(통째로)이 있다: {t!r}")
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
    if a.zero_all and vs:
        for v in vs:
            print(f"  금지어(파일 전체): {v.where} {v.lang} [{v.rule_id}] {v.match!r} — {v.snippet!r}")
        bad = True
    ovf = overflow_items(items)
    print(f"넘친 글 {len(ovf)}개 —", dict(collections.Counter(w for _l, w, _p in ovf).most_common()))
    for (lang, where, path), text in sorted(ovf.items()):
        print(f"  넘침 {lang} {where} {path} — {text[:70]!r}")
    for z in a.no_overflow:
        hit = [k for k in ovf if k[1].startswith(z)]
        if hit:
            print(f"  {z}에 넘친 글이 있다: {len(hit)}개")
            bad = True
    if a.no_overflow_all and ovf:
        print(f"  넘친 글이 있다(파일 전체): {len(ovf)}개")
        bad = True
    for piece in a.no_overflow_path:
        hit = [k for k in ovf if piece in k[2]]
        for k in hit:
            print(f"  넘치면 안 되는 글이 넘쳤다: {k[0]} {k[1]} {k[2]}")
        if hit:
            bad = True
    if a.overflow_new:
        other = overflow_items(json.loads(Path(a.overflow_new).read_text(encoding="utf-8")))
        new = sorted(k for k in ovf if k not in other)
        gone = sorted(k for k in other if k not in ovf)
        print(f"이 파일에만 넘친 글 {len(new)}개 · 다른 파일에만 {len(gone)}개")
        for k in new:
            print(f"  새로 넘침 {k[0]} {k[1]} {k[2]} — {ovf[k][:70]!r}")
        for k in gone:
            print(f"  넘침 풀림 {k[0]} {k[1]} {k[2]}")
        if new:
            bad = True
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
```

- [ ] **Step 3: 첫 복사(한 번만)**

실제 클라이언트 폴더를 통째로(빌드 산출물·임시 폴더 빼고, `Library` 포함 — 처음 가져오기를 줄인다) 사본으로 복사한다. 수 GB라 몇십 초 걸린다. 에디터가 실제 프로젝트를 열고 있으면 `Library`의 잠긴 파일 몇 개가 실패로 남을 수 있다(종료 코드 8 이상) — Unity가 다시 만드므로 괜찮다.

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
robocopy $Live $Proj /E /XD Temp Logs Builds Build obj .vs UserSettings /XF *.csproj *.sln *.log /NFL /NDL /NJH /NJS /NP /R:1 /W:1
Test-Path "$Proj\Assets\Scripts\OpenMascotAI\Layout\TextFitRules.cs", "$Proj\Assets\StreamingAssets\Vad\silero_vad.onnx", "$Proj\Assets\Fonts\GalmuriMono9 SDF.asset", "$Proj\CharacterPacks\DefaultVrma\idle"
Select-String -Path "$Proj\Assets\TextMesh Pro\Resources\TMP Settings.asset" -Pattern "m_UseModernHangulLineBreakingRules|m_fallbackFontAssets" | ForEach-Object { $_.Line }
Select-String -Path "$Proj\Assets\Fonts\GalmuriMono9 SDF.asset.meta" -Pattern "^guid:" | ForEach-Object { $_.Line }
```

Expected: `True` 넷(둘째 — 말 시작·끝 감지 파일이 사본에도 있다: 확인용 빌드가 시작할 때 그 파일을 인터넷에서 내려받지 않는다. 셋째 — 화면 글꼴 폴더 `Assets/Fonts`는 저장소 밖(.gitignore)이지만 이 PC의 실제 프로젝트에 있다: Task 6이 일반 대체 글꼴로 쓴다. 넷째 — 3D 기본 제공 움직임 폴더 `CharacterPacks/DefaultVrma`도 저장소 밖이지만 실제 프로젝트에 있다: Task 0의 이름표 1:1 테스트가 읽는다(`Sync-Scratch`는 `Assets`·`Packages`·`ProjectSettings`만 맞추므로 이 첫 복사가 가져온 것이 남는다). `False`면 멈추고 보고한다), 그 뒤 두 줄 `  m_fallbackFontAssets: []`(지금은 일반 대체 글꼴이 없다 — Task 6이 더한다)·`  m_UseModernHangulLineBreakingRules: 1`(C7·C8), 마지막 줄 `guid: 6c6db18049df8b849946d2a5dd4dcded`(Task 6의 블록이 쓰는 GUID — 다르면 멈추고 보고한다). robocopy의 종료 코드는 0~7이 성공이다(1 = 파일을 복사함 — 실행 도구가 "exit code 1"을 실패로 보여도 괜찮다).

- [ ] **Step 4: EditMode 기준선(스크래치 사본, 시작 커밋 그대로)**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c9_base.xml", "-logFile", "$Proj\Logs\c9_base.log")
Read-TestRun "$Proj\Logs\c9_base.xml"
Select-String -Path "$Proj\Logs\c9_base.log" -Pattern "Saving results to"
```

Expected: `Saving results to` 두 줄 — 테스트 러너가 늘 남기는 사본(`…\LocalLow\MelissaIndustry\OpenMascotAI C9 Check\TestResults.xml` — 끝이 `\OpenMascotAI\TestResults.xml`이면 사본의 제품 이름이 바뀌지 않은 것이니 멈추고 `Sync-Scratch`를 본다)과 `-testResults`의 `c9_base.xml`. `failed=1`이고 실패 줄은 `FAILED …OrtUnityEnvTest.GetOrtLibPathExists`(서드파티 기존) 하나. `total`을 이 계획의 기준선 `B`로 적어 둔다(C7·C8 끝 3632 — `passed=3629 failed=1 skipped=2`; 그 뒤 다른 일이 테스트를 더했으면 그만큼 크다). 실패가 `GraphicsPresetDesignTests`·`FrameLimitMigrationRulesTests`(9개)나 `ReleaseLayoutTests.PackageScript_*`(3개)로 더 나오면 사본 환경 문제다 — 앞의 것은 Unity에 8.3 짧은 이름 경로를 준 것(`$Proj`가 `~1` 꼴인지 본다), 뒤의 것은 `Sync-Scratch`가 `scripts\package-release.ps1`을 사본 옆에 두지 않은 것. 첫 실행은 사본의 가져오기·컴파일 때문에 오래 걸린다(시간 초과 40분, 넘으면 `-TimeoutMin 90`으로 한 번 더).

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

Expected: 마지막 줄은 이 계획의 시작 커밋 — 계획을 쓸 때는 `e1485be4`(C7·C8 끝), 그 뒤의 커밋(예: C7·C8 검토 후속)에서 시작하면 그 커밋 — 을 `<시작 커밋>`으로 적어 둔다(Task 8 Step 2가 씬·TMP 설정·스크립트의 바뀐 파일을 이 커밋과 견준다). 모두 통과 — 수를 `P passed, S skipped`로 적어 둔다(C7·C8 끝 `277 passed, 3 skipped` — playwright가 없는 환경이라 건너뜀이 있다; Task 2가 하나를 더한다); `report` `OK`(번역 표 캐릭터 앱 1048개·관리 패널 1702개 — `pending 0개 · keep 71개`); 정적 게이트 `위반 19건 · 기준치 14건 · 예외 5건`(C7·C8 끝 — 남은 기준치 14건은 대화 실패 안내 열·'감정분석' 하나·'VAD 모델 내려받는 중' 둘·'가이드' 하나, 예외 다섯은 '수직 동기화(VSync)' 둘·관리 패널 '문제가 생겼습니다' 하나·동의 줄 링크 글 둘; 관리 패널 쪽 일이 `scripts/ui/terms.json`을 바꿨거나 C7·C8 검토 후속이 글을 고쳤으면 수가 다를 수 있다: 그때는 그 수를 출발점으로 적고, 아래 Task의 '고쳐짐' 항목이 같은지만 본다); 관리 패널 정적 테스트 모두 통과(`N passed` — 수를 적어 둔다, C7·C8 끝 209). 그 앞 줄은 `i/lf … w/crlf …` 또는 `w/lf`다 — 어느 쪽이어도 된다(이 계획은 그 파일을 손으로 고치지 않는다). 관리 패널 테스트가 실패하면 그쪽 일이 끝나지 않은 것이니 이 계획을 시작하지 않는다.

- [ ] **Step 6: 시작 상태 Win64 빌드(스크래치 사본 → 스크래치 빌드 폴더)**

빌드 출력도 짧은 정션으로(IL2CPP 산출물 경로 260자). 확인용 빌드의 제품 이름은 `Sync-Scratch`가 사본에서만 `OpenMascotAI C9 Check`로 바꿔 둔다(exe 이름은 그대로 `OpenMascotAI.exe`).

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
Select-String -Path "$Proj\ProjectSettings\ProjectSettings.asset" -Pattern "^  productName:"
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$Tmp\omac9b", "-logFile", "$Proj\Logs\c9_start_build.log") -TimeoutMin 60
Select-String -Path "$Proj\Logs\c9_start_build.log" -Encoding UTF8 -Pattern "\[PlayerBuild\]"
Show-CompileErrors "$Proj\Logs\c9_start_build.log"
Test-Path "<스크래치>\c9build\OpenMascotAI_Data\StreamingAssets\Vad\silero_vad.onnx"
Select-String -Path "<스크래치>\c9build\OpenMascotAI_Data\boot.config" -Pattern "^force-d3d11-bitblt-model" | ForEach-Object { $_.Line }
```

Expected: `productName: OpenMascotAI C9 Check`, `[PlayerBuild] Succeeded errors=0 …`, `error CS` 없음, `True`(빌드에 말 시작·끝 감지 파일이 들어 있다); 그 뒤 줄 `force-d3d11-bitblt-model=`(투명 창 전제 — 플립 모델이 아닌 비트블트 스왑체인. 없으면 확인용 빌드가 화면 전체를 검게 덮는다: 빌드 중 PC가 멈추면 `boot.config`가 크기만 남고 내용이 0이 될 수 있고, 증분 다시 빌드는 크기·시각이 같은 그 파일을 다시 쓰지 않는다 — 그때는 실빌드를 띄우지 말고 머리글의 'PC가 멈췄으면' 순서대로 사본을 지우고 빌드 폴더를 비운 뒤 이 Step을 처음부터 다시 한다). 빌드 폴더 `<스크래치>\c9build`에 `OpenMascotAI.exe`가 있다.

- [ ] **Step 7: 실빌드 준비 — 확인, 변수**

먼저 확인한다: ① 사용자의 캐릭터 앱이 켜져 있지 않아야 한다 — `Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Select-Object Id, Path`에 `c9build`가 아닌 경로가 보이면 멈추고 사용자에게 잠시 꺼 달라고 보고한다(사용자 앱을 대신 끄지 않는다). 다른 Unity(`Get-Process Unity`)가 돌고 있으면 끝날 때까지 기다린다. ② 스크래치 포트 47546·47994~47997을 다른 프로그램이 쓰지 않는다: `Get-NetTCPConnection -LocalPort 47546, 47994, 47995, 47996, 47997 -State Listen -ErrorAction SilentlyContinue`가 비어 있어야 한다(무엇이 있으면 멈추고 보고한다 — 그 프로그램을 끄지 않는다). 무인 확인은 아무것도 누르지 않는다(작업 환경). 앱은 바탕화면 위에 1~3분씩 뜬다(누르지 않는다). 실행은 한 번에 하나다 — `c9run.py`는 끝날 때 앱을 끈다. `c9run.py`는 매 실행 투명 창 검사 줄(`투명 창 검사: … — 통과`)을 찍고, 주 모니터의 거의 검은 비율이 +0.25 이상 오르면 그 실행을 실패로 한다 — 실패하면 그 빌드로 더 띄우지 말고 `boot.config`(Step 6)부터 본다. 매 실행의 첫 `shown`은 시작 화면 원인 화면(`[IntroDump] intro/…` — 서버 꺼짐 L1 `LocalOff`, 문서용 주소면 R2. 이 줄은 검사 인자 `-uitextdump`가 있을 때만 찍힌다 — 그래서 이 계획의 실행은 모두 글 쏟기를 함께 하고, `--expect`는 이 줄을 센 수다)이고, 30초 뒤 메인 화면이 뜬 다음 검사 인자가 돈다. `-settingstab`의 항목은 탭 이름(캐릭터 = `Live2D`, 그래픽 = `Graphic`, 자비스 = `Jarvis`, 소리·마이크 = `Voice`, 서버 연결 = `Server`, 일반 = `Etc`, 잠금 = `Lock`, 업데이트 = `Update`, 도움말 = `Guide`, 정보 = `About`, 개발자 도구 = `Debug`) 뒤에 `m`(가운데로 스크롤)·`b`(맨 아래로)를 붙인 것이다. 글 쏟기의 자리 이름은 페이지 이름이다(캐릭터 = `settings/Menu`, 서버 연결 = `settings/Monitoring` — 옛 이름 그대로, 하단 줄·탭 목록·제목줄 = `settings/chrome`, 대화 기록 창 = `log`, 표정·모션 창 = `mapping`, 시작 화면 = `intro/<원인>`).

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $B = "<스크래치>\c9build"; $O = "<스크래치>\c9out"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$PP = @("-panelports", "47994-47997", "-guidebuiltin")
$W = "$O\before"
$TALL = 'windows=[{\"id\":\"Win_Setting\",\"hasSize\":true,\"w\":920,\"h\":2000},{\"id\":\"Win_Log\",\"hasSize\":true,\"w\":820,\"h\":2000},{\"id\":\"Win_CharMap\",\"hasSize\":true,\"w\":760,\"h\":2000}]'
$R2 = "server.ip=s:192.0.2.1"
$TB = @("-settingstab", "Voice,Server,Update,About", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$TBA = @("-settingstab", "Jarvis,Jarvism,Jarvisb,Voiceb", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$TV = @("-vadmissing", "-settingstab", "Voice,Voiceb", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$LW = @("-logwindow", "-logwindowdelay", "10", "-logwindowsettle", "4")
$CPB = @("-confirmpreview", "voice,language", "-confirmpreviewdelay", "10", "-confirmpreviewstep", "3")
```

`$TALL`은 확인용 `settings.json`에 설정 창·대화 기록 창·표정·모션 창의 크기(너비는 그대로·높이 2000)를 넣는다 — 앱이 열 때 화면 높이에 맞게 줄인다(위아래 여백 40px). 작은따옴표 안의 `\"`는 Windows PowerShell 5.1이 파이썬에 큰따옴표를 넘기는 꼴이다. `$R2`는 원인 R2(다른 PC에 닿지 못함 — 문서용 주소, 아무 기계도 아니다)를 띄우는 확인용 설정 칸이다.

- [ ] **Step 8: 실빌드 '전' 세트 — 한국어(이 계획이 바꾸는 화면)**

확인용 설정은 서버 포트 47546(아무도 듣지 않는다)이라 시작 화면이 원인 화면 '서버가 꺼져 있어요'를 보이다 30초 뒤 스스로 넘어가고(그 화면도 매 실행의 첫 그림 — '켜는 방법 보기 ↗'의 '전'), 그 뒤 검사 인자가 돈다. 이 빌드에는 `-confirmpreview close`·`logdelete`가 없다(이 계획이 더한다) — 가운데 카드의 '전'은 같은 껍데기의 언어 바꾸기 카드로, 대화 기록 삭제 확인 카드는 '후'만 본다.

```powershell
& $PY "<스크래치>\c9run.py" $B $W bs_ko --set $TALL --shots --expect 5 --seconds 180 -- -uitextdump "$W\bs_ko.json" @PP @TB
& $PY "<스크래치>\c9run.py" $B $W bsa_ko --set $TALL --shots --expect 5 --seconds 180 -- -uiview advanced -uitextdump "$W\bsa_ko.json" @PP @TBA
& $PY "<스크래치>\c9run.py" $B $W bv_ko --set $TALL --shots --expect 3 --seconds 150 -- -uitextdump "$W\bv_ko.json" @PP @TV
& $PY "<스크래치>\c9run.py" $B $W bc_ko --shots --expect 3 --seconds 150 -- -uiview advanced -uitextdump "$W\bc_ko.json" @PP @CPB
& $PY "<스크래치>\c9run.py" $B $W bl_ko --set $TALL --shots --expect 2 --seconds 120 -- -uitextdump "$W\bl_ko.json" @PP @LW
& $PY "<스크래치>\c9run.py" $B $W bi_ko --set $R2 --shots --expect 1 --seconds 150 -- -uitextdump "$W\bi_ko.json" @PP
& $PY "<스크래치>\c9check.py" $R "$W\bs_ko.json" --where settings/Voice settings/Monitoring settings/Update settings/About --where-has "settings/Voice=서버 연결 필요" "settings/About=    ·    "
& $PY "<스크래치>\c9check.py" $R "$W\bsa_ko.json" --where settings/Jarvis settings/Voice --where-has "settings/Jarvis=마스코트 자신"
& $PY "<스크래치>\c9check.py" $R "$W\bv_ko.json" --where settings/Voice --where-has "settings/Voice=사용 조건에 동의해요"
& $PY "<스크래치>\c9check.py" $R "$W\bi_ko.json" --present "방화벽 여는 방법 ↗"
```

Expected: 모든 실행의 `투명 창 검사` 줄이 `통과`(오름 +0.25 미만 — `bi_ko`는 메인 화면 전에 끝나 `메인 화면 그림 없음`이어도 된다)이고, `bs_ko`·`bsa_ko`는 `shown 5개`(시작 화면 1 + 탭 넷), `bv_ko`는 `shown 3개`(시작 화면 + 소리·마이크 위·아래), `bc_ko`는 `shown 3개`(시작 화면 + 확인 카드 둘), `bl_ko`는 `shown 2개`, `bi_ko`는 `shown 1개`(원인 R2 '서버 PC에 닿지 못했어요'), 모든 실행 `Exception 줄 0개`, c9check 넷 모두 종료 코드 0(지금 글: 내 목소리 카드 "서버 연결 필요", 정보 탭 링크 사이 네 칸, 자비스 '마스코트 자신 …', 말 감지 파일 카드 동의 글 — 링크 태그는 글 쏟기가 걷어 낸다, R2의 '방화벽 여는 방법 ↗'). `bsa_ko`의 넘친 글(`넘침 ko settings/Jarvis …` 넷 — '도구 허용'·'파일 색인' 긴 줄)과 금지어 수는 보고에 적는다(Task 9의 표 '전' 칸). `<스크래치>\c9out\before\`의 그림(`bs_ko_02_settingstab_Voice.png` 꼴 — 창 사각형만)은 Task 9에서 '후'와 나란히 본다 — 이 '전'에서 볼 것: 내 목소리 카드 상태 줄 "서버 연결 필요"(`bs_ko_02`), 서버 연결 탭·업데이트 탭의 '↗'가 파란 그림 글자(`bs_ko_03`·`bs_ko_04` — 시작 화면 그림 `…_01_intro_…`는 열지 않는다: 시작 화면은 창이 화면 전체라 바탕화면이 함께 찍힐 수 있다; 시작 화면의 '↗'는 사용자 점검표), 정보 탭 링크 넷이 줄 전체로 벌어지고 '개발: …'가 바로 붙음(`bs_ko_05`), 자비스 고급 '도구 허용' 줄 끝 '…'와 '파일 색인' 하위 두 칸의 스위치가 진한 채(확인용 설정은 색인 끔 — `bsa_ko_02~04`), 말 감지 파일 카드 위쪽 빈 칸과 #0000EE 링크(`bv_ko_02`·`bv_ko_03`), 언어 바꾸기 카드 가장자리로 뒤 글이 비침(`bc_ko_03_confirmpreview_language`), 내 목소리 지우기 확인 카드가 아래 줄과 겹치지 않는지(`bc_ko_02_confirmpreview_voice` — C5·C6 사용자 실측이 아직 못 본 것).

- [ ] **Step 9: 실빌드 '전' 세트 — 영어(같은 화면, 대화 기록 창 툴바 포함)**

```powershell
& $PY "<스크래치>\c9run.py" $B $W bs_en --set $TALL --shots --expect 5 --seconds 180 -- -uilang en -uitextdump "$W\bs_en.json" @PP @TB
& $PY "<스크래치>\c9run.py" $B $W bsa_en --set $TALL --shots --expect 5 --seconds 180 -- -uiview advanced -uilang en -uitextdump "$W\bsa_en.json" @PP @TBA
& $PY "<스크래치>\c9run.py" $B $W bv_en --set $TALL --shots --expect 3 --seconds 150 -- -uilang en -uitextdump "$W\bv_en.json" @PP @TV
& $PY "<스크래치>\c9run.py" $B $W bc_en --shots --expect 3 --seconds 150 -- -uiview advanced -uilang en -uitextdump "$W\bc_en.json" @PP @CPB
& $PY "<스크래치>\c9run.py" $B $W bl_en --set $TALL --shots --expect 2 --seconds 120 -- -uilang en -uitextdump "$W\bl_en.json" @PP @LW
& $PY "<스크래치>\c9check.py" $R "$W\bl_en.json" --where log --where-has "log=Show chat only"
```

Expected: 모든 실행의 `투명 창 검사` `통과`, `shown` 수는 한국어와 같고, `Exception 줄 0개`, c9check 종료 코드 0. 넘친 글은 `bsa_en`의 자비스 긴 줄 둘과 `bl_en`의 'Show chat only'(그림 `bl_en_02_logwindow`에서 'Show chat…')다 — 보고에 적는다(Task 8이 '후'에서 0인지 본다).

- [ ] **Step 10: 정리**

스크래치 빌드만 끈다(경로로 골라 사용자 앱을 끄지 않게):

```powershell
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c9build*" } | Stop-Process
Get-NetTCPConnection -LocalPort 47546, 47994, 47995, 47996, 47997 -State Listen -ErrorAction SilentlyContinue
```

Expected: 마지막 줄이 비어 있다. 빌드 폴더의 확인용 `settings.json`은 Task 9 끝에 지운다.

---

### Task 0: C7·C8 검토 후속 — 표정·모션 창 풍선이 창 레이아웃에 끌려 들어가던 것(I-1)·에디터 플레이 모드에서 목록이 비던 것(I-2)·영어 트레이 '&'(I-3)·3D 기본 제공 움직임 한국어 이름표(I-5)·글 쏟기의 가로 넘침 표시(M-2)와 작은 것들

C7·C8 품질 검토(664cef41..e1485be4 — 판정 Fix needed, Critical 없음, 조정자가 I-1~I-4를 코드에서 확인)가 넘긴 것을 이 계획의 첫 커밋으로 고친다. **글 쏟기의 가로 넘침 표시(M-2)를 여기 둔다** — Task 8이 이 표시로 넘친 글 0을 확인한다(준비의 '전' 세트는 이 표시가 없는 시작 빌드라 가로 넘침을 세지 않는다 — Task 8 Step 5의 규칙). 같은 파일·주제의 셋은 그 Task로 보냈다(이 계획에서 정한 것): I-4(대화 기록 한 건·세션 삭제 확인 글)·M-10(`-hangulbreak`)·대화 기록 창 주석 셋(M-11) → Task 6, [폴더 파일로 다시 배정] 확인의 '되돌릴 수 없어요'(M-12 — 씬 글이라 글자 표와 베이크) → Task 3, 새 대화 '연결 없음'의 할 일(M-12) → Task 1.
- **I-1** — 풍선 도움말(`GUI/Widgets/HoverHint`)이 풍선 카드를 판의 레이아웃 묶음 밖으로 두지 않아, 표정·모션 창 판(`CharacterMappingPanel` 루트 — 세로 묶음이 있다)에서 모션 이름·표정 목록·'바로 저장' 배지에 0.5초 머물면 풍선이 묶음의 마지막 자식이 되어 창 폭 띠로 붙고 본문이 줄어 버튼이 뛰었다. 풍선 카드에 `LayoutElement.ignoreLayout`. 풍선 글은 서식 태그를 읽지 않는다(`richText = false` — 원래 파일 경로, M-13). 마우스를 올려야 보이는 일이라 무인 캡처가 잡지 못한다 — 소스 글을 지키는 EditMode 테스트(`RuntimeCodeGuardTests` — 런타임 어셈블리는 테스트가 참조하지 못한다; 주석을 뺀 코드에서 찾는다(`CodeOnly`) — 주석에 같은 글이 남으면 코드를 되돌려도 초록이 된다, C5·C6 교훈)와 사용자 실측 점검표.
- **I-2** — 표정·모션 창 부위 줄 버튼 폭 맞추기(`CharacterMappingController.Motions.FitRowButtons`)가 `GetComponent…() ?? AddComponent`로, 에디터 플레이 모드의 GetComponent 가짜 null을 지나쳐 없는 가로 배치를 만지다 예외가 났고 채우기(`Populate`)의 catch가 목록을 모두 비웠다(자동 부위가 있는 모든 캐릭터 — 실빌드는 진짜 null이라 지나갔다). `TryGetComponent`로. 같은 꼴이 런타임 코드에 넷 더 있다(`CharacterLoader.Wire` 둘·`SaveController` 하나·`HoverHint` 하나) — 함께 고치고, 런타임 코드(에디터 폴더 밖)에 이 꼴이 없는지 소스 글로 지키는 테스트를 둔다(에디터 폴더의 베이커는 에디트 모드에서 돌아 이 꼴이 동작했다 — 구운 씬 `ResetGap`의 `LayoutElement`가 증거 — 보지 않는다).
- **I-3** — 영어 트레이 "Lock & password"의 '&'가 Win32 메뉴의 단축키 밑줄로 먹혀 "Lock  password"로 보였다. 네이티브 메뉴에 넣을 때만 '&' → '&&'(순수 `TrayMenuModel.NativeLabel` — 영어 번역 표로 트레이 라벨 모두를 보는 테스트, 새 P/Invoke 없음).
- **I-5** — 3D 기본 제공 움직임 줄(앱이 싣는 `CharacterPacks/DefaultVrma` 52개)이 영어 파일 이름("arms_folded_idle")으로 사용자 데이터 표지를 달고 기본 화면 글 검사 밖에 있었다(스펙 §5-2 위반 — 조정자 결정: C9에서 고친다). 한국어 이름표(`MappingNames.BuiltinNames` — 키 = 그 폴더 기준 상대 경로, 이름은 파일 이름에서 짐작했다 — 사용자 실측에서 동작과 다른 이름이 나오면 그 이름만 작은 후속 커밋으로 고친다: 자동 생성 이름표와 같은 방식, 스펙 §15)를 두고, 표의 이름은 앱 글이라 표지를 달지 않는다(키는 풍선). 실제 폴더와 1:1인지 EditMode가 본다(폴더가 없으면 건너뛴다 — 저장소 밖). 영어는 번역 표 채움(51개 — '발 구르며 화내기 (아래 3단계)'는 자동 생성 이름표와 같은 키라 이미 있다).
- **M-2** — 글 쏟기(`GUI/Localize/UiTextDump`)의 넘친 글 표시가 줄바꿈 없는 글의 가로 넘침을 못 봤다(TMP는 줄바꿈 없음 + 넘침 모드에서 표시를 세우지 않는다 — 메인 씬 글의 3분의 1가량이 이 꼴). 순수 판정 `UiTextDumpModel.IsOverflowing`(한 줄 폭이 칸 폭을 반 픽셀 넘게 넘으면 — 크기 자동 맞춤 글은 빼고).
- **M-1** — 글 높이 맞춤(`TextHeightFit`)이 칸에 단 세로 묶음의 정렬을 기본값(위)으로 두어, 가운데 정렬이던 짧은 안내('켜진 모션이 없어서…')가 칸 맨 위에 붙었다 — 글의 세로 정렬을 묶음 자리로(순수 `TextFitRules.GroupAlignment`).
- **M-3** — 트레이 '대화 기록'이 토글(`OnLogs`)이라 다른 창 뒤에 열려 있던 창을 누르면 닫히기만 했다 — '설정'과 같은 `OpenOrFocus`(스펙 §6 묶음 '창 열기').
- **M-4** — 자비스 `open_tab`이 모르는 탭 이름에 null을 돌려 "'open_tab'은(는) 제가 할 수 없는 동작이에요"로 보고됐다(실패 예: "서버"·"소리"·"비밀번호"·"일반탭"·영어 "General"). 짧은 이름·옛 한국어 탭 이름(`SettingsTabNames.SpokenNames`)·영어 화면 이름(`EnglishScreenNames` — 번역 표와 같은지 테스트가 본다)을 받고, 공백·'·'·대소문자와 끝의 '탭'을 무시하고 견준다. 그래도 못 찾으면 실패(not_done)로 넘긴 값과 탭 이름 목록(`NotFoundResult` — 숨은 개발자 도구는 보일 때만).
- **M-5** — 표정·모션 창은 Esc 한 번에 확인 카드째 닫혔다(설정 창만 '첫 Esc는 카드만' — C5·C6 검토 후속 I2). 그 창의 닫기 전 확인(`WindowChrome.BeforeClose`)을 같은 순수 규칙(`SettingsFooterModel.CloseStep`)으로 — `CharacterMappingController.AllowClose`.
- **M-6** — 캐릭터 설정 파일 저장 실패 알림 한 문장이 세 경우를 다 덮어, 저장에 실패하면 되돌리는 감정 이미지 [기본으로]에도 "앱을 다시 켜면 이번 변경이 사라져요"라 했고 할 일이 없었다 — 경우마다(바꾼 것을 둔 채·되돌림·이미지는 바꿈) 무슨 일·결과·할 일. 스펙 §7 표 문장도.
- **M-7** — '목록 밖' 줄의 풍선이 늘 "폴더에서 찾지 못했지만…"이었다(로드 검증이 없는 파일을 이미 거르므로 대개는 폴더에 있지만 목록 후보 규칙 밖) — 폴더에 있는지로 가르고(`MappingNames.OrphanTipFor`), 영어 'Not in folder' → 'Not in list'.
- **M-8** — 표시 이름이 첫 '.'에서 잘라 같은 폴더의 "wave.v1"·"wave.v2"가 둘 다 "wave"가 됐다 — 알려진 확장자만 떼고, 이름도 폴더도 같으면 파일 이름을 통째로.
- **M-9** — 다시 배정·지우기·만들기 뒤 다시 채우기(`Populate`)가 실패 줄을 쓴 뒤 부르는 쪽이 성공 줄로 덮었다 — 실패면 결과 줄을 쓰지 않는다(`_fillFailed`).
- **M-11** — 낡은 주석: 트레이 설치(`UiRuntimeBootstrap.Tray` — 탭만 바꾼다·옛 새 대화 길), `TrayMenuModel`의 잠금 중 활성 항목, 옛 트레이 이름을 말하던 주석(`StatusLightLabels`·`DoNotDisturbRules`·`StatusLights`·`TrayIconService`·`ContextMenuModel`). F10 기능 이름으로 쓰인 '조용한 모드'(서버 클라이언트 코드)는 그대로다.
- **M-12** — 표정·모션 창 제목 배지의 풍선 "[취소]로 되돌릴 수 없어요"는 그 창의 [취소](확인 카드의 것)와 헷갈린다 → 그 창의 글(`MappingWindowModel.SaveBadgeTip` — `SaveInstantlyBadges.AddToTitle`의 풍선 인자); 할 일이 없던 실패 둘(`NothingToBuild`·`PreviewFailed`)에 할 일; 영어 복수형("1 expressions") → "expressions: {0}" 꼴(채움).
- **M-13** — 개발자 도구 '캐릭터' 카드 진단이 바뀌기 전 캐릭터를 붙잡고 있었다(`DebugTabController._diagFor` → 약한 참조). (선택 둘 — 이름표 대조 테스트가 소스 리터럴만 본다·요약본 테스트의 `@$"`·'+' 사이 주석 — 은 지금 해당하는 글이 없어 하지 않는다.)

**Files:**
- Modify: `…/Layout/UiTextDumpModel.cs`, `…/GUI/Localize/UiTextDump.cs`, `…/Layout/TextFitRules.cs`, `…/GUI/Widgets/TextHeightFit.cs`, `…/GUI/Widgets/HoverHint.cs`, `…/GUI/CharacterUi/CharacterMappingController.cs`·`.Motions.cs`·`.AutoGenerate.cs`, `…/Characters/CharacterLoader.Wire.cs`, `…/GUI/SettingsUi/SaveController.cs`, `…/Layout/TrayMenuModel.cs`, `…/Windows/Tray/TrayIconService.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs`·`.Core.cs`, `…/Settings/SettingsTabNames.cs`, `…/JarvisHost/JarvisHost.Tools.cs`, `…/Characters/Ui/MappingNames.cs`, `…/Characters/Ui/MappingWindowModel.cs`, `…/Characters/Ui/CharacterUiModel.cs`, `…/GUI/CharacterUi/EmotionImageCardController.cs`, `…/GUI/SettingsUi/SaveInstantlyBadges.cs`, `…/GUI/SettingsUi/DebugTabController.cs`, `…/Layout/StatusLightLabels.cs`, `…/Notifications/DoNotDisturbRules.cs`, `…/GUI/Widgets/StatusLights.cs`, `…/Layout/ContextMenuModel.cs`, `docs/superpowers/specs/2026-10-16-character-app-ui-design.md`(§7 표·목록), `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/RuntimeCodeGuardTests.cs`(새, +`.meta`), `…/Layout/UiTextDumpModelTests.cs`, `…/Layout/TextFitRulesTests.cs`, `…/Layout/TrayMenuModelTests.cs`, `…/Settings/SettingsTabNamesTests.cs`, `…/Characters/MappingNamesTests.cs`, `…/Characters/MappingWindowModelTests.cs`, `…/Characters/CharacterUiModelTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/RuntimeCodeGuardTests.cs` — 런타임 코드의 꼴을 소스 글로 지킨다(I-2 'GetComponent…() ??' 없음, I-1·M-13 풍선 카드 — 둘 다 주석을 뺀 코드에서: 도우미 `CodeOnly`와 그 약속 테스트):

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Layout/RuntimeCodeGuardTests.cs
// 런타임 코드(Assembly-CSharp — EditMode 테스트가 참조하지 못한다)의 꼴을 소스 글로 지킨다(캐릭터 앱 C9 — C7·C8 검토 후속):
// ① 'GetComponent…() ??' 금지(I-2 — 에디터 플레이 모드의 GetComponent는 없는 컴포넌트에 가짜 null을 돌려줘 '??'가 넘어가고, 표정·모션 창이 목록을 모두 비웠다.
//    TryGetComponent로 쓴다. 에디터 폴더의 베이커는 에디트 모드에서 돌아 이 꼴이 동작했으므로 — 구운 씬이 증거 — 보지 않는다),
// ② 풍선 도움말(GUI/Widgets/HoverHint)의 풍선 카드는 판의 레이아웃 묶음 밖이고 글은 서식 태그를 읽지 않는다(I-1 — 표정·모션 창 판의 세로 묶음에 끌려 들어갔다,
//    M-13 — 원래 파일 경로를 서식 태그를 켠 채 그렸다). 마우스를 올려야 보이는 일이라 무인 캡처가 잡지 못한다 — 사용자 실측 점검표에도 있다.
// 둘 다 주석을 뺀 코드에서 찾는다(CodeOnly) — 주석에 같은 글이 남으면 코드를 되돌려도 초록이 된다(C5·C6 검토 후속 I1 — 도움말 요약본 테스트와 같은 교훈).
// EN: Source-text guards for runtime code the EditMode tests cannot reference — no 'GetComponent…() ??' outside Editor code, and the
//     hover-hint card stays outside the panel's layout group with rich text off. Both look at the code with comments removed.
// ──────────────────────────────────────────────────────────────────────────────
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    public class RuntimeCodeGuardTests
    {
        static string ScriptsRoot => Path.Combine(Application.dataPath, "Scripts", "OpenMascotAI");

        static readonly Regex NullCoalescedGetComponent =
            new Regex(@"\b(GetComponent|GetComponentInChildren|GetComponentInParent)\s*<[^>]+>\s*\([^()]*\)\s*\?\?");

        /// <summary>
        /// C# 소스에서 주석(//·///·/* */)을 뺀 글 — 글자열·문자 리터럴은 그대로 두고(주소의 "//"는 주석이 아니다; verbatim @"…"은 ""를 따옴표로 읽는다),
        /// 줄바꿈은 남긴다(줄 번호가 그대로).
        /// </summary>
        static string CodeOnly(string src)
        {
            var sb = new StringBuilder(src.Length);
            int i = 0, n = src.Length;
            while (i < n)
            {
                char c = src[i];
                char next = i + 1 < n ? src[i + 1] : ' ';
                if (c == '/' && next == '/')
                {
                    while (i < n && src[i] != '\n') i++;   // 줄 끝까지 — 줄바꿈은 남긴다
                    continue;
                }
                if (c == '/' && next == '*')
                {
                    i += 2;
                    while (i < n && !(src[i] == '*' && i + 1 < n && src[i + 1] == '/'))
                    {
                        if (src[i] == '\n') sb.Append('\n');
                        i++;
                    }
                    i = System.Math.Min(n, i + 2);
                    continue;
                }
                if (c == '"' || c == '\'')
                {
                    bool verbatim = c == '"' && i > 0 && (src[i - 1] == '@' || (src[i - 1] == '$' && i > 1 && src[i - 2] == '@'));
                    int start = i++;
                    while (i < n)
                    {
                        if (!verbatim && src[i] == '\\') { i += 2; continue; }
                        if (src[i] == c)
                        {
                            if (verbatim && i + 1 < n && src[i + 1] == '"') { i += 2; continue; }
                            i++;
                            break;
                        }
                        if (!verbatim && src[i] == '\n') break;   // 닫히지 않은 글 — 그 줄에서 멈춘다
                        i++;
                    }
                    i = System.Math.Min(n, i);
                    sb.Append(src, start, i - start);
                    continue;
                }
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        [Test]
        public void CodeOnly_DropsComments_KeepsStringsAndLines()
        {
            // 도우미의 약속 — 주석의 글은 빠지고(되돌린 코드를 주석이 덮지 못한다), 글자열 안의 "//"는 남고, 줄 수는 그대로
            const string src = "a = 1; // _tipText.richText = false;\n/// AddComponent<LayoutElement>().ignoreLayout = true\nb = \"https://x\"; /* c = 2;\nd */ e = '/';";
            var code = CodeOnly(src);
            StringAssert.DoesNotContain("richText", code, "줄 끝 주석(//)");
            StringAssert.DoesNotContain("ignoreLayout", code, "문서 주석(///)");
            StringAssert.DoesNotContain("c = 2", code, "묶음 주석(/* */)");
            StringAssert.Contains("b = \"https://x\";", code, "글자열 안의 // 는 주석이 아니다");
            StringAssert.Contains("e = '/';", code);
            Assert.That(code.Split('\n').Length, Is.EqualTo(src.Split('\n').Length), "줄 번호가 그대로");
        }

        [Test]
        public void RuntimeCode_HasNoGetComponentNullCoalescing()
        {
            var hits = Directory.GetFiles(ScriptsRoot, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Replace('\\', '/').Contains("/Editor/"))
                .SelectMany(f => CodeOnly(File.ReadAllText(f)).Split('\n').Select((line, i) => (file: f, no: i + 1, line)))
                .Where(x => NullCoalescedGetComponent.IsMatch(x.line))
                .Select(x => Path.GetFileName(x.file) + ":" + x.no + "  " + x.line.Trim())
                .ToList();
            Assert.That(hits, Is.Empty, "'GetComponent…() ??' 대신 TryGetComponent — 에디터 플레이 모드의 가짜 null:\n" + string.Join("\n", hits));
        }

        [Test]
        public void HoverHint_TipIsOutsideTheLayoutGroup_AndPlainText()
        {
            var code = CodeOnly(File.ReadAllText(Path.Combine(ScriptsRoot, "GUI", "Widgets", "HoverHint.cs")));   // 주석에 남은 같은 글로는 통과하지 않는다
            int at = code.IndexOf("bool EnsureTip()", System.StringComparison.Ordinal);
            Assert.That(at, Is.GreaterThanOrEqualTo(0), "HoverHint.EnsureTip — 이름을 바꿨다면 이 테스트도 함께 고친다");
            var ensure = code.Substring(at);
            StringAssert.Contains("AddComponent<LayoutElement>().ignoreLayout = true", ensure, "풍선 카드는 판의 레이아웃 묶음 밖(I-1)");
            StringAssert.Contains("_tipText.richText = false", ensure, "풍선 글은 서식 태그를 읽지 않는다(M-13)");
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/RuntimeCodeGuardTests.cs.meta`:

```
fileFormatVersion: 2
guid: 1685641c7c8744598e675b606df83df9
```

글 쏟기의 가로 넘침 판정(M-2):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/UiTextDumpModelTests.cs` — `ToJson_EscapesQuotesBackslashesAndControls` 근처:

바꾸기 전:
```csharp
        [Test]
        public void ToJson_EscapesQuotesBackslashesAndControls()
```
바꾼 뒤:
```csharp
        [Test]
        public void IsOverflowing_SeesTheHorizontalOverflowOfNoWrapText()
        {
            // TMP 표시(넘침·말줄임)는 그대로 넘침
            Assert.That(UiTextDumpModel.IsOverflowing(true, false, true, false, 10f, 100f), Is.True, "TMP 넘침");
            Assert.That(UiTextDumpModel.IsOverflowing(false, true, false, false, 10f, 100f), Is.True, "말줄임");
            // 줄바꿈 없는 글 — TMP가 표시를 세우지 않아도 한 줄 폭이 칸 폭을 넘으면 넘침(캐릭터 앱 C9 — C7·C8 검토 후속 M-2)
            Assert.That(UiTextDumpModel.IsOverflowing(false, false, wraps: false, autoSize: false, preferredWidth: 126f, rectWidth: 104f), Is.True);
            Assert.That(UiTextDumpModel.IsOverflowing(false, false, false, false, 100.4f, 100f), Is.False, "반 픽셀까지는 반올림");
            Assert.That(UiTextDumpModel.IsOverflowing(false, false, wraps: true, autoSize: false, preferredWidth: 300f, rectWidth: 100f), Is.False, "줄바꿈 글의 넘침은 TMP 표시가 본다");
            Assert.That(UiTextDumpModel.IsOverflowing(false, false, false, autoSize: true, preferredWidth: 300f, rectWidth: 100f), Is.False, "크기 자동 맞춤 글은 TMP가 줄여 그린다");
        }

        [Test]
        public void ToJson_EscapesQuotesBackslashesAndControls()
```

글 높이 맞춤 묶음의 세로 자리(M-1):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TextFitRulesTests.cs` — `GroupAlignment_KeepsTheTextsVerticalAlignment` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        [Test]
        public void GroupAlignment_KeepsTheTextsVerticalAlignment()
        {
            // 가운데 정렬이던 짧은 안내 글이 묶음의 기본값(위)으로 칸 맨 위에 붙었다(캐릭터 앱 C9 — C7·C8 검토 후속 M-1)
            Assert.That(TextFitRules.GroupAlignment(textTop: false, textBottom: false), Is.EqualTo(FitAlign.Middle), "가운데·기준선 등");
            Assert.That(TextFitRules.GroupAlignment(textTop: true, textBottom: false), Is.EqualTo(FitAlign.Top));
            Assert.That(TextFitRules.GroupAlignment(textTop: false, textBottom: true), Is.EqualTo(FitAlign.Bottom));
        }
    }
```

트레이 네이티브 메뉴 글(I-3 — 영어 번역 표를 그대로 읽는다):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — `NativeLabel_DoublesAmpersands_ForEveryEnglishTrayLabel` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        [Test]
        public void NativeLabel_DoublesAmpersands_ForEveryEnglishTrayLabel()
        {
            // Win32 메뉴는 '&'를 단축키 밑줄로 먹는다 — 영어 "Lock & password"가 "Lock  password"로 보였다(캐릭터 앱 C9 — C7·C8 검토 후속 I-3)
            Assert.That(TrayMenuModel.NativeLabel("Lock & password"), Is.EqualTo("Lock && password"));
            Assert.That(TrayMenuModel.NativeLabel("잠금·비밀번호"), Is.EqualTo("잠금·비밀번호"));
            Assert.That(TrayMenuModel.NativeLabel(null), Is.EqualTo(""));
            // 번역 표(Resources/Localization/en.json)를 그대로 읽어 영어 트레이 라벨 모두를 본다
            var table = System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath, "Resources", "Localization", "en.json"));
            try
            {
                Assert.That(OpenMascotAI.Localization.Loc.Init(OpenMascotAI.Localization.Loc.English, table), Is.True, "영어 번역 표(Resources/Localization/en.json)를 읽지 못했다");
                var labels = TrayMenuModel.Build(DummyActions()).Where(i => i.Kind != TrayItemKind.Separator).Select(i => i.Label).ToList();
                labels.AddRange(TrayMenuModel.SnoozeOptions.Select(m => TrayMenuModel.SnoozeLabel(m, 12)));
                Assert.That(labels.Any(l => l.Contains("&")), Is.True, "'&'가 든 영어 라벨(Lock & password)이 없다 — 이 테스트가 볼 것이 없다");
                foreach (var label in labels)
                {
                    var native = TrayMenuModel.NativeLabel(label);
                    Assert.That(native.Replace("&&", ""), Does.Not.Contain("&"), label);
                    Assert.That(native.Replace("&&", "&"), Is.EqualTo(label), label);
                }
            }
            finally
            {
                OpenMascotAI.Localization.Loc.ResetForTests();   // 다른 테스트는 한국어 원문을 본다
            }
        }
    }
```

자비스 탭 이름 — 짧은 이름·영어 화면 이름·못 찾은 결과(M-4):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsTabNamesTests.cs` — `Merged_SpokenAndEnglishNamesOpenTheirTab` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        // ── 사용자가 말하는 이름(캐릭터 앱 C9 — C7·C8 검토 후속 M-4: 자비스 모델은 사용자 말을 그대로 넘긴다) ──
        [TestCase("서버", 4)]
        [TestCase("소리", 3)]
        [TestCase("마이크", 3)]
        [TestCase("비밀번호", 6)]
        [TestCase("일반탭", 5)]             // 끝의 '탭' — 띄어 쓰지 않아도
        [TestCase("서버연결", 4)]           // 공백 없이
        [TestCase("소리 마이크", 3)]        // '·' 대신 공백
        [TestCase("설정 초기화", 5)]
        [TestCase("General", 5)]            // 영어 화면 이름 — 한국어 화면(테스트는 한국어 원문)에서도
        [TestCase("general tab", 5)]
        [TestCase("Sound & mic", 3)]
        [TestCase("Developer tools", 10)]
        public void Merged_SpokenAndEnglishNamesOpenTheirTab(string entry, int expected)
        {
            Assert.That(SettingsTabNames.TryResolve(entry, Merged, out var index), Is.True, entry);
            Assert.That(index, Is.EqualTo(expected), entry);
        }

        [TestCase("비밀번호", "PasswordCard")]
        [TestCase("비밀번호 탭", "PasswordCard")]
        [TestCase("초기화", "ResetCard")]
        [TestCase("서버", null)]
        public void Merged_SpokenOldTabsRevealTheirCard(string entry, string card)
        {
            Assert.That(SettingsTabNames.RevealCardOf(entry, Merged), Is.EqualTo(card), entry);
        }

        [Test]
        public void SpokenNames_AllPointAtCurrentTabs()
        {
            foreach (var kv in SettingsTabNames.SpokenNames)
                Assert.That(System.Array.IndexOf(Merged, kv.Value), Is.GreaterThanOrEqualTo(0), kv.Key + " → " + kv.Value);
            foreach (var tab in Merged)
                Assert.That(SettingsTabNames.EnglishScreenNames.ContainsKey(tab), Is.True, tab + " — 영어 화면 이름이 없다");
        }

        [Test]
        public void EnglishScreenNames_MatchTheTranslationTable()
        {
            // 영어 화면 이름 표는 번역 표(Resources/Localization/en.json)의 나브 라벨 영어와 같아야 한다 — 번역을 고치면 여기도
            var table = System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath, "Resources", "Localization", "en.json"));
            try
            {
                Assert.That(OpenMascotAI.Localization.Loc.Init(OpenMascotAI.Localization.Loc.English, table), Is.True, "영어 번역 표를 읽지 못했다");
                foreach (var kv in SettingsTabNames.ScreenNames)
                    Assert.That(SettingsTabNames.EnglishScreenNames[kv.Key], Is.EqualTo(OpenMascotAI.Localization.Loc.T(kv.Value)), kv.Key);
                Assert.That(SettingsTabNames.TryResolve("General", Merged, out var index) && index == 5, Is.True, "영어 화면에서도 같다");
            }
            finally
            {
                OpenMascotAI.Localization.Loc.ResetForTests();   // 다른 테스트는 한국어 원문을 본다
            }
        }

        [Test]
        public void NotFoundResult_NamesTheValueAndTheTabs()
        {
            Assert.That(SettingsTabNames.TryResolve("볼륨", Merged, out _), Is.False);
            var result = SettingsTabNames.NotFoundResult("볼륨", Merged, developerShown: false);
            StringAssert.StartsWith("'볼륨' 탭을 찾지 못했어요 — 탭 이름: 캐릭터, 그래픽, 자비스, 소리·마이크, 서버 연결, 일반", result);
            StringAssert.DoesNotContain("개발자 도구", result, "숨은 탭은 알려 주지 않는다");
            StringAssert.Contains("개발자 도구", SettingsTabNames.NotFoundResult("볼륨", Merged, developerShown: true));
            StringAssert.StartsWith("탭 이름이 비어 있어요", SettingsTabNames.NotFoundResult(" ", Merged, developerShown: false));
        }
    }
```

표정·모션 창 표시 이름 — 확장자·같은 이름·'목록 밖' 풍선·기본 제공 이름표(M-8·M-7·I-5):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingNamesTests.cs` — «// 한국어 이름, 출처 표시 줄 라벨.»:

바꾸기 전:
```csharp
// 한국어 이름, 출처 표시 줄 라벨.
```
바꾼 뒤:
```csharp
// 한국어 이름, 출처 표시 줄 라벨. 캐릭터 앱 C9(C7·C8 검토 후속): 3D 기본 제공 움직임 이름표가 실제 DefaultVrma 폴더와 1:1(폴더가 없으면 건너뛴다 — I-5),
// '목록 밖' 풍선이 폴더에 있는지로 갈린다(M-7), 알려진 확장자만 떼고 같은 폴더 겹침은 파일 이름 통째로(M-8).
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingNamesTests.cs` — `DisplayNames_KeepDotsInTheName_AndUseTheFileNameWhenTheFolderAlsoMatches` 근처:

바꾸기 전:
```csharp
            Assert.That(MappingNames.Stem(".hidden"), Is.EqualTo(".hidden"), "첫 글자가 점이면 확장자가 아니다");
        }
```
바꾼 뒤:
```csharp
            Assert.That(MappingNames.Stem(".hidden"), Is.EqualTo(".hidden"), "첫 글자가 점이면 확장자가 아니다");
            // 알려진 확장자만 뗀다 — 이름 안의 '.'은 그대로(캐릭터 앱 C9 — C7·C8 검토 후속 M-8)
            Assert.That(MappingNames.Stem("motion/wave.v1.motion3.json"), Is.EqualTo("wave.v1"));
            Assert.That(MappingNames.Stem("Hiyori.EXP3.JSON"), Is.EqualTo("Hiyori"), "확장자는 대소문자 무시");
            Assert.That(MappingNames.Stem("notes.txt"), Is.EqualTo("notes.txt"), "모르는 확장자는 그대로");
            Assert.That(MappingNames.FileName(@"a\b\wave.vrma"), Is.EqualTo("wave.vrma"));
        }

        [Test]
        public void DisplayNames_KeepDotsInTheName_AndUseTheFileNameWhenTheFolderAlsoMatches()
        {
            // 같은 폴더의 "wave.v1"·"wave.v2"가 둘 다 "wave"가 되던 것(C7·C8 검토 후속 M-8)
            Assert.That(MappingNames.DisplayNames(new[] { "motion/wave.v1.motion3.json", "motion/wave.v2.motion3.json" }), Is.EqualTo(new[] { "wave.v1", "wave.v2" }));
            // 이름도 폴더도 같으면(확장자만 다르다) 파일 이름을 통째로
            Assert.That(MappingNames.DisplayNames(new[] { "a/wave.motion3.json", "a/WAVE.vrma", "b/wave.vrma" }),
                Is.EqualTo(new[] { "wave.motion3.json (a)", "WAVE.vrma (a)", "wave (b)" }));
        }

        [Test]
        public void OrphanTip_SaysWhetherTheFileIsInTheFolder()
        {
            // '목록 밖' 줄은 대개 폴더에 있지만 목록 후보 규칙 밖인 파일이다(로드 검증이 없는 파일을 거른다 — C7·C8 검토 후속 M-7)
            StringAssert.StartsWith("폴더에 있지만 이 목록의 후보가 아닌 파일이에요", MappingNames.OrphanTipFor(inFolder: true));
            StringAssert.StartsWith("폴더에서 찾지 못했지만", MappingNames.OrphanTipFor(inFolder: false));
        }

        [Test]
        public void BuiltinNames_MatchTheShippedDefaultVrma_OneToOne()
        {
            // 3D 기본 제공 움직임은 앱이 싣는 글 — 한국어 이름표가 실제 폴더(CharacterPacks/DefaultVrma — 저장소 밖)의 키와 1:1이어야 한다(C7·C8 검토 후속 I-5)
            var packRoot = CharacterPaths.PackRootDefault();
            if (!Directory.Exists(CharacterPaths.DefaultVrmaRoot(packRoot))) Assert.Ignore("DefaultVrma 폴더가 없다(저장소 밖 — CharacterPacks): " + packRoot);
            var keys = OpenMascotAI.Characters.Vrm.Motion.DefaultVrmaScan.ScanKeys(packRoot, null);
            Assert.That(keys.Count, Is.EqualTo(52), "idle 18·react 9·touch 25");
            foreach (var key in keys)
                Assert.That(MappingNames.TryBuiltinName(key, out _), Is.True, key + " — 이름표에 없다");
            Assert.That(MappingNames.BuiltinNames.Count, Is.EqualTo(keys.Count), "이름표에 폴더 밖 키가 있다");
            Assert.That(MappingNames.BuiltinNames.Values.Distinct().Count(), Is.EqualTo(MappingNames.BuiltinNames.Count), "이름이 겹친다");
            Assert.That(MappingNames.TryBuiltinName("idle/angry/arms_folded_idle.vrma", out var name) && name == "팔짱 끼고 서 있기", Is.True);
            Assert.That(MappingNames.TryBuiltinName("idle/happy/my_own.vrma", out _), Is.False, "사용자가 넣은 파일은 이름표 밖");
        }
```

할 일이 없던 실패와 제목 배지 풍선(M-12):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingWindowModelTests.cs` — `DiagnosticsCard_PointsAtTheDeveloperTab_AndNamesTheBuiltinFolderFor3D` 근처:

바꾸기 전:
```csharp
        [Test]
        public void DiagnosticsCard_PointsAtTheDeveloperTab_AndNamesTheBuiltinFolderFor3D()
```
바꾼 뒤:
```csharp
        [Test]
        public void Failures_AndTheBadgeTip_SayWhatToDo()
        {
            // 할 일이 없던 실패 둘과 제목 배지 풍선(캐릭터 앱 C9 — C7·C8 검토 후속 M-12)
            StringAssert.EndsWith("[" + SettingsLayoutSpec.MappingAutoMapLabel + "]으로 연결할 수 있어요.", MappingWindowModel.NothingToBuild);
            StringAssert.EndsWith("확인해 주세요.", MappingWindowModel.PreviewFailed);
            StringAssert.DoesNotContain("[취소]", MappingWindowModel.SaveBadgeTip, "이 창의 [취소]는 확인 카드의 것");
            StringAssert.Contains("되돌리려면", MappingWindowModel.SaveBadgeTip);
        }

        [Test]
        public void DiagnosticsCard_PointsAtTheDeveloperTab_AndNamesTheBuiltinFolderFor3D()
```

저장 실패 본문 셋(M-6):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs` — «// 스펙 §7(캐릭터 앱 C8) — 본문은 무슨 일인지와 그 결과, 파»:

바꾸기 전:
```csharp
            // 스펙 §7(캐릭터 앱 C8) — 본문은 무슨 일인지와 그 결과, 파일 이름·경로는 '▸ 자세히'
            Assert.AreEqual("캐릭터 설정 파일을 저장하지 못했어요. 앱을 다시 켜면 이번 변경이 사라져요.", CharacterUiModel.ManifestSaveFailedBody);
```
바꾼 뒤:
```csharp
            // 스펙 §7(캐릭터 앱 C8·C9) — 본문은 무슨 일인지·그 결과·할 일, 경우마다(C7·C8 검토 후속 M-6), 파일 이름·경로는 '▸ 자세히'
            Assert.AreEqual("캐릭터 설정 파일을 저장하지 못했어요. 지금 바꾼 것은 앱을 다시 켜면 사라져요 — 잠시 뒤 다시 바꾸면 그때 함께 저장돼요.", CharacterUiModel.ManifestSaveFailedBody);
            Assert.AreEqual("캐릭터 설정 파일을 저장하지 못해 바꾸지 않았어요. 잠시 뒤 다시 해 주세요.", CharacterUiModel.ManifestSaveRevertedBody);
            StringAssert.DoesNotContain("사라져요", CharacterUiModel.ManifestSaveRevertedBody, "되돌렸으니 사라질 변경이 없다");
            StringAssert.StartsWith("이미지는 바꿨지만", CharacterUiModel.ManifestSaveImageBody);
            StringAssert.Contains("다음에 설정이 저장될 때 함께 적혀요", CharacterUiModel.ManifestSaveImageBody);
            foreach (var body in new[] { CharacterUiModel.ManifestSaveFailedBody, CharacterUiModel.ManifestSaveRevertedBody, CharacterUiModel.ManifestSaveImageBody })
                StringAssert.DoesNotContain("니다", body, "해요체");
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Characters.Tests.CharacterUiModelTests|OpenMascotAI.Characters.Tests.MappingNamesTests|OpenMascotAI.Characters.Tests.MappingWindowModelTests|OpenMascotAI.Layout.Tests.RuntimeCodeGuardTests|OpenMascotAI.Layout.Tests.TextFitRulesTests|OpenMascotAI.Layout.Tests.TrayMenuModelTests|OpenMascotAI.Layout.Tests.UiTextDumpModelTests|OpenMascotAI.Settings.Tests.SettingsTabNamesTests", "-testResults", "$Proj\Logs\c9_t0_red.xml", "-logFile", "$Proj\Logs\c9_t0_red.log")
Read-TestRun "$Proj\Logs\c9_t0_red.xml"
Show-CompileErrors "$Proj\Logs\c9_t0_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0117`(`'UiTextDumpModel'에는 'IsOverflowing'에 대한 정의가 포함되어 있지 않습니다.`·`'TextFitRules'…'GroupAlignment'`·`'TrayMenuModel'…'NativeLabel'`·`'SettingsTabNames'…'SpokenNames'`·`'MappingNames'…'FileName'`·`'MappingWindowModel'…'SaveBadgeTip'`·`'CharacterUiModel'…'ManifestSaveRevertedBody'`)·`CS0103`(`'FitAlign' 이름이 현재 컨텍스트에 없습니다.`). 첫 오류 묶음에서 멈추면 일부만 나온다 — 위 가운데 하나 이상이 나오고 다른 까닭의 오류가 없으면 된다.

- [ ] **Step 3: 구현**

순수 판정·글 — 가로 넘침(M-2), 묶음 자리(M-1), 트레이 네이티브 글(I-3, 주석 M-11), 탭 이름(M-4):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTextDumpModel.cs` — «// 칸을 넘친 글(TMP 넘침·말줄임 — 캐릭터 앱 C7·C8: 한글 »:

바꾸기 전:
```csharp
// 칸을 넘친 글(TMP 넘침·말줄임 — 캐릭터 앱 C7·C8: 한글 줄바꿈 규칙을 바꾼 전후의 잘림·넘침 비교)도 같은 꼴로 text를 비우고 "overflow"에 "경로 | 글"을 적는다.
```
바꾼 뒤:
```csharp
// 칸을 넘친 글(TMP 넘침·말줄임 — 캐릭터 앱 C7·C8: 한글 줄바꿈 규칙을 바꾼 전후의 잘림·넘침 비교, 줄바꿈 없는 글의 가로 넘침 — C9 IsOverflowing)도 같은 꼴로
// text를 비우고 "overflow"에 "경로 | 글"을 적는다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTextDumpModel.cs` — `StripTags` 근처:

바꾸기 전:
```csharp
        }

        /// <summary>서식 태그(&lt;b&gt;·&lt;color=…&gt;·&lt;link&gt; 등)를 걷고 앞뒤 공백을 지운다. null이면 "".</summary>
        public static string StripTags(string text)
```
바꾼 뒤:
```csharp
        }

        /// <summary>가로 넘침으로 보지 않는 폭 차이(px) — 반올림.</summary>
        public const float OverflowSlackPx = 0.5f;

        /// <summary>
        /// 글이 칸을 넘쳤는가 — TMP의 넘침(isTextOverflowing)·말줄임(isTextTruncated) 표시, 또는 줄바꿈 없는 글의 한 줄 폭(preferredWidth)이 칸 폭을 넘을 때.
        /// TMP는 줄바꿈 없음 + 넘침(Overflow) 모드에서 가로로 넘쳐도 표시를 세우지 않는다(메인 씬 글의 3분의 1가량이 이 꼴 — 캐릭터 앱 C9, C7·C8 검토 후속 M-2).
        /// 크기 자동 맞춤 글은 TMP가 줄여 그리고 선호 폭은 가장 큰 크기로 재므로 가로 폭을 보지 않는다. 실빌드 글 쏟기(GUI/Localize/UiTextDump)가 부른다.
        /// </summary>
        public static bool IsOverflowing(bool tmpOverflowing, bool tmpTruncated, bool wraps, bool autoSize, float preferredWidth, float rectWidth)
            => tmpOverflowing || tmpTruncated || (!wraps && !autoSize && preferredWidth > rectWidth + OverflowSlackPx);

        /// <summary>서식 태그(&lt;b&gt;·&lt;color=…&gt;·&lt;link&gt; 등)를 걷고 앞뒤 공백을 지운다. null이면 "".</summary>
        public static string StripTags(string text)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TextFitRules.cs` — `GroupAlignment` 근처:

바꾸기 전:
```csharp
    }
```
바꾼 뒤:
```csharp

        /// <summary>
        /// 칸에 단 세로 묶음이 글을 어디에 둘지 — 글의 세로 정렬을 그대로(위 정렬이면 위, 아래 정렬이면 아래, 그 밖(가운데·기준선 등)은 가운데). 칸이 처음 높이(바닥)보다
        /// 짧은 글을 담으면 묶음이 글 자리를 정하는데, 묶음의 기본값(위)이면 가운데 정렬이던 짧은 안내 글('켜진 모션이 없어서…')이 칸 맨 위로 붙었다(캐릭터 앱 C9 —
        /// C7·C8 검토 후속 M-1). 런타임(TextHeightFit)이 이 값을 묶음의 childAlignment로 바꾼다.
        /// </summary>
        public static FitAlign GroupAlignment(bool textTop, bool textBottom)
            => textTop ? FitAlign.Top : textBottom ? FitAlign.Bottom : FitAlign.Middle;
    }

    /// <summary>글 높이 맞춤 묶음이 글을 두는 세로 자리.</summary>
    public enum FitAlign { Top, Middle, Bottom }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs` — «/// 잠금 중에는 재시작·종료만 남기고 전부 비활성 — 트레이/우클릭 »:

바꾸기 전:
```csharp
        /// 잠금 중에는 재시작·종료만 남기고 전부 비활성 — 트레이/우클릭 메뉴가 잠금 우회
        /// 통로가 되면 안 된다(액션 쪽 unlocked() 가드는 심층 방어로 그대로 둔다).</summary>
```
바꾼 뒤:
```csharp
        /// 잠금 중에는 앱 다시 시작·종료·캐릭터 보이기만 남기고 전부 비활성 — 트레이/우클릭 메뉴가 잠금 우회
        /// 통로가 되면 안 된다(캐릭터 보이기는 숨은 창의 유일한 복구 경로라 남긴다; 액션 쪽 unlocked() 가드는 심층 방어로 그대로 둔다).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs` — `NativeLabel` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        /// <summary>
        /// Win32 메뉴(트레이)에 넣을 글 — '&amp;'를 '&amp;&amp;'로 바꾼다. Win32 메뉴는 '&amp;'를 다음 글자의 단축키 밑줄로 먹어 영어 "Lock &amp; password"가
        /// "Lock  password"로 보였다(캐릭터 앱 C9 — C7·C8 검토 후속 I-3). 우클릭 메뉴(TMP)는 글 그대로 그린다. null이면 빈 글.
        /// </summary>
        public static string NativeLabel(string label) => string.IsNullOrEmpty(label) ? string.Empty : label.Replace("&", "&&");
    }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs` — «// 받고(모델이 '일반'·'소리·마이크'를 넘겨도 그 탭), 자비스 결»:

바꾸기 전:
```csharp
// 받고(모델이 '일반'·'소리·마이크'를 넘겨도 그 탭), 자비스 결과 글은 그 이름으로 말한다(ScreenNameOf — 'Etc'가 아니라 '일반').
// EN: Pure resolver for settings tab names shared by Jarvis open_tab and the -settingstab debug flag. Old-name aliases apply only
```
바꾼 뒤:
```csharp
// 받고(모델이 '일반'·'소리·마이크'를 넘겨도 그 탭), 자비스 결과 글은 그 이름으로 말한다(ScreenNameOf — 'Etc'가 아니라 '일반').
// 모델은 사용자 말을 그대로 넘기므로 영어 화면 이름(EnglishScreenNames — 한국어 화면에서도)·짧은 이름과 옛 한국어 이름(SpokenNames — '서버'·'소리'·'비밀번호')도
// 받고, 화면 이름·짧은 이름은 공백·'·'·대소문자와 끝의 '탭'을 무시하고 견준다. 못 찾으면 NotFoundResult가 넘긴 값과 탭 이름 목록을 말한다(캐릭터 앱 C9 —
// C7·C8 검토 후속 M-4: 전에는 "'open_tab'은(는) 제가 할 수 없는 동작이에요"로 보고됐다).
// EN: Pure resolver for settings tab names shared by Jarvis open_tab and the -settingstab debug flag. Old-name aliases apply only
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs` — `EnglishScreenNames` 근처:

바꾸기 전:
```csharp
        /// 항목(탭 이름·옛 이름·숫자·화면 이름, 앞뒤 공백 무시, 대소문자 무시) → 탭 자리. tabNames는 자리 순서의 지금 탭 이름(TabsEnum 이름).
        /// 지금 이름이 먼저, 그다음 별칭(지금 목록에 없는 옛 이름만), 그다음 0 이상 탭 수 미만의 숫자, 그다음 화면 이름(ScreenNames — 한국어 원문이나 지금 언어의
        /// 번역, 끝의 ' 탭'·' tab'은 뗀다 — 캐릭터 앱 C7). 못 읽으면 false(index -1).
```
바꾼 뒤:
```csharp
        /// TabsEnum 이름 → 영어 화면 이름(번역 표의 나브 라벨 영어와 같다 — EditMode가 en.json과 견준다). 모델이 한국어 화면에서도 영어 이름("General")을 넘긴다
        /// (캐릭터 앱 C9 — C7·C8 검토 후속 M-4). 지금 언어의 번역(Loc.T)만 보던 때는 한국어 화면에서 영어 이름을 찾지 못했다.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> EnglishScreenNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Live2D"] = "Character",
            ["Graphic"] = "Graphics",
            ["Jarvis"] = "Jarvis",
            ["Voice"] = "Sound & mic",
            ["Server"] = "Server connection",
            ["Etc"] = "General",
            ["Lock"] = "Lock",
            ["Update"] = "Update",
            ["Guide"] = "Help",
            ["About"] = "About",
            ["Debug"] = "Developer tools",
        };

        /// <summary>
        /// 사용자가 말하는 짧은 이름·옛 한국어 탭 이름(스펙 §2-1 '지금 탭' 칸) → 탭(TabsEnum 이름). 모델은 사용자 말을 그대로 넘긴다("서버 열어 줘" — 캐릭터 앱 C9,
        /// C7·C8 검토 후속 M-4). 지금 이름·별칭·숫자·화면 이름으로 찾지 못했을 때만 보고, 공백·'·'·대소문자와 끝의 '탭'을 무시하고 견준다.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> SpokenNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["서버"] = "Server", ["소리"] = "Voice", ["마이크"] = "Voice", ["음성"] = "Voice", ["사운드"] = "Voice", ["비밀번호"] = "Lock",   // loc-ignore — 입력 값 매칭
            ["기타"] = "Etc", ["초기화"] = "Etc", ["설정 초기화"] = "Etc", ["가이드"] = "Guide", ["디버그"] = "Debug",   // loc-ignore — 입력 값 매칭
        };

        /// <summary>짧은 이름 가운데 합친 탭의 한 카드가 된 옛 탭(AliasRevealCards의 한국어 짝 — 비밀번호 → 잠금 탭 '비밀번호 바꾸기', 초기화 → 일반 탭 맨 아래).</summary>
        static readonly IReadOnlyDictionary<string, string> SpokenRevealCards = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["비밀번호"] = SettingsLayoutSpec.PasswordCardId, ["초기화"] = SettingsLayoutSpec.ResetCardId, ["설정 초기화"] = SettingsLayoutSpec.ResetCardId,   // loc-ignore — 입력 값 매칭
        };

        /// <summary>
        /// 항목(탭 이름·옛 이름·숫자·화면 이름·짧은 이름, 앞뒤 공백 무시, 대소문자 무시) → 탭 자리. tabNames는 자리 순서의 지금 탭 이름(TabsEnum 이름).
        /// 지금 이름이 먼저, 그다음 별칭(지금 목록에 없는 옛 이름만), 그다음 0 이상 탭 수 미만의 숫자, 그다음 화면 이름(ScreenNames — 한국어 원문·지금 언어의
        /// 번역·영어, 캐릭터 앱 C7), 그다음 짧은 이름(SpokenNames — C9). 화면 이름·짧은 이름은 끝의 '탭'·' tab'을 떼고 공백·'·'를 무시한다. 못 읽으면 false(index -1).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs` — `IndexOfScreenName` 근처:

바꾸기 전:
```csharp
            index = found;
            return found >= 0;
        }

        /// <summary>화면 이름(한국어 원문 또는 지금 언어의 번역 — 끝의 ' 탭'·' tab'은 뗀다)으로 찾은 탭 자리. 없으면 -1.</summary>
        static int IndexOfScreenName(IReadOnlyList<string> tabNames, string v)
        {
            var name = StripTabWord(v);
            foreach (var kv in ScreenNames)
                if (string.Equals(name, kv.Value, StringComparison.OrdinalIgnoreCase) || string.Equals(name, Loc.T(kv.Value), StringComparison.OrdinalIgnoreCase))
                    return IndexOfName(tabNames, kv.Key);
            return -1;
        }

        /// <summary>끝의 ' 탭'(한국어)·' tab'(영어, 대소문자 무시)을 뗀다 — "일반 탭"·"General tab".</summary>
        static string StripTabWord(string v)
        {
            if (v.EndsWith(" 탭", StringComparison.Ordinal)) return v.Substring(0, v.Length - 2).TrimEnd();   // loc-ignore — 입력 값 매칭
            if (v.EndsWith(" tab", StringComparison.OrdinalIgnoreCase)) return v.Substring(0, v.Length - 4).TrimEnd();
            return v;
```
바꾼 뒤:
```csharp
            if (found < 0) found = IndexOfSpokenName(tabNames, v);
            index = found;
            return found >= 0;
        }

        /// <summary>화면 이름(한국어 원문·지금 언어의 번역·영어 — 끝의 '탭'·' tab'은 떼고 공백·'·'는 무시한다)으로 찾은 탭 자리. 없으면 -1.</summary>
        static int IndexOfScreenName(IReadOnlyList<string> tabNames, string v)
        {
            var name = Squash(StripTabWord(v));
            foreach (var kv in ScreenNames)
                if (name == Squash(kv.Value) || name == Squash(Loc.T(kv.Value))
                    || (EnglishScreenNames.TryGetValue(kv.Key, out var english) && name == Squash(english)))
                    return IndexOfName(tabNames, kv.Key);
            return -1;
        }

        /// <summary>짧은 이름(SpokenNames — 끝의 '탭'은 떼고 공백·'·'는 무시한다)으로 찾은 탭 자리. 없으면 -1.</summary>
        static int IndexOfSpokenName(IReadOnlyList<string> tabNames, string v)
        {
            var name = Squash(StripTabWord(v));
            foreach (var kv in SpokenNames)
                if (name == Squash(kv.Key)) return IndexOfName(tabNames, kv.Value);
            return -1;
        }

        /// <summary>견줄 꼴 — 공백·'·'를 빼고 소문자로("서버 연결"·"서버연결" → 같다, "Sound & mic" → "sound&amp;mic").</summary>
        static string Squash(string s)
        {
            var chars = new System.Text.StringBuilder((s ?? "").Length);
            foreach (char c in s ?? "")
                if (!char.IsWhiteSpace(c) && c != '·') chars.Append(char.ToLowerInvariant(c));
            return chars.ToString();
        }

        /// <summary>끝의 '탭'(한국어 — 띄어 쓰지 않아도: "일반탭")·' tab'(영어, 대소문자 무시)을 뗀다 — "일반 탭"·"General tab".</summary>
        static string StripTabWord(string v)
        {
            if (v.EndsWith("탭", StringComparison.Ordinal) && v.Length > 1) return v.Substring(0, v.Length - 1).TrimEnd();   // loc-ignore — 입력 값 매칭
            if (v.EndsWith(" tab", StringComparison.OrdinalIgnoreCase)) return v.Substring(0, v.Length - 4).TrimEnd();
            return v;
        }

        /// <summary>
        /// 자비스 open_tab이 탭을 찾지 못했을 때의 도구 결과(모델 전용 — 화면에 보이지 않는다): 넘긴 값과 열 수 있는 탭의 화면 이름(개발자 도구는 보일 때만 —
        /// developerShown). 전에는 null을 돌려 "'open_tab'은(는) 제가 할 수 없는 동작이에요"로 보고됐다(캐릭터 앱 C9 — C7·C8 검토 후속 M-4). 부르는 쪽이 NotDone 표지로 감싼다.
        /// </summary>
        public static string NotFoundResult(string entry, IReadOnlyList<string> tabNames, bool developerShown)
        {
            var names = new List<string>();
            foreach (var name in tabNames ?? Array.Empty<string>())
                if (developerShown || !string.Equals(name, "Debug", StringComparison.OrdinalIgnoreCase)) names.Add(ScreenNameOf(name));
            var v = (entry ?? "").Trim();
            var head = v.Length == 0 ? "탭 이름이 비어 있어요" : "'" + v + "' 탭을 찾지 못했어요";   // loc-ignore 도구 결과(LLM 전용)
            return head + " — 탭 이름: " + string.Join(", ", names);   // loc-ignore 도구 결과(LLM 전용)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs` — «if (!Aliases.TryGetValue(v, out var targ»:

바꾸기 전:
```csharp
            if (!Aliases.TryGetValue(v, out var target) || IndexOfName(tabNames, target) < 0) return null;
            return AliasRevealCards.TryGetValue(v, out var card) ? card : null;
```
바꾼 뒤:
```csharp
            if (Aliases.TryGetValue(v, out var target))
                return IndexOfName(tabNames, target) >= 0 && AliasRevealCards.TryGetValue(v, out var card) ? card : null;
            // 짧은 이름('비밀번호'·'초기화 탭' — 캐릭터 앱 C9, C7·C8 검토 후속 M-4)도 그 카드로
            var name = Squash(StripTabWord(v));
            foreach (var kv in SpokenRevealCards)
                if (name == Squash(kv.Key) && SpokenNames.TryGetValue(kv.Key, out var tab) && IndexOfName(tabNames, tab) >= 0) return kv.Value;
            return null;
```

표정·모션 창의 이름표와 글 — 기본 제공 움직임 이름표·알려진 확장자·같은 이름·'목록 밖' 풍선(I-5·M-8·M-7), 배지 풍선·할 일(M-12), 저장 실패 본문 셋(M-6):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingNames.cs` — «// 3D 표준 표정 키는 한국어 이름(VrmPresetNames). 줄»:

바꾸기 전:
```csharp
// 3D 표준 표정 키는 한국어 이름(VrmPresetNames). 줄 끝의 출처 표시('캐릭터'·'자동 생성'·'기본 제공'·'목록 밖')는 같은 라벨 안의 흐린 색 글자(RowLabel —
```
바꾼 뒤:
```csharp
// 3D 표준 표정 키는 한국어 이름(VrmPresetNames), 3D 기본 제공 움직임(앱이 싣는 DefaultVrma 52개)도 한국어 이름표(BuiltinNames — 캐릭터 앱 C9, C7·C8 검토
// 후속 I-5: 전에는 영어 파일 이름이 사용자 데이터 표지를 달고 보였다). 확장자는 표정·모션 파일의 것만 뗀다("wave.v1.vrma" → "wave.v1" — M-8).
// 줄 끝의 출처 표시('캐릭터'·'자동 생성'·'기본 제공'·'목록 밖')는 같은 라벨 안의 흐린 색 글자(RowLabel —
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingNames.cs` — `AuthorWord` 근처:

바꾸기 전:
```csharp
        /// <summary>출처 표시 — 캐릭터 폴더에 있던 파일.</summary>
        public static string AuthorWord => Loc.T("캐릭터");
        /// <summary>출처 표시 — [표정·모션 만들기]로 만든 파일(oma_).</summary>
        public static string ProgramWord => Loc.T("자동 생성");
        /// <summary>출처 표시 — 앱에 들어 있는 3D 기본 세트.</summary>
        public static string BuiltinWord => Loc.T("기본 제공");
        /// <summary>출처 표시 — 폴더에서 찾지 못했지만 연결돼 있는 파일(옛 '연결됨' 배지).</summary>
        public static string OrphanWord => Loc.T("목록 밖");
        /// <summary>'목록 밖' 줄의 풍선 도움말 첫 줄(스펙 §7) — 다음 줄에 원래 경로.</summary>
        public static string OrphanTip => Loc.T("폴더에서 찾지 못했지만 연결돼 있는 파일이에요");
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 3D 기본 제공 움직임(앱이 싣는 CharacterPacks/DefaultVrma — 키 = 그 폴더 기준 상대 경로, Characters/Vrm/Motion/DefaultVrmaScan.KeyOf) → 한국어 이름(번역 키).
        /// 앱이 싣는 글이라 한국어 화면에 영어 파일 이름("arms_folded_idle")을 보이지 않는다(스펙 §5-2 — 캐릭터 앱 C9, C7·C8 검토 후속 I-5). 이름은 파일 이름에서
        /// 짐작했다 — 실제 동작과 맞는지는 사용자 실측 때 본다(자동 생성 이름표와 같은 방식, 스펙 §15). 서로 겹치지 않는다(자동 생성 이름표와 같은 이름 하나 — 아래 3단계
        /// '발 구르며 화내기' — 는 2D·3D 목록이 갈려 함께 보이지 않는다). 표에 없는 키(사용자가 폴더에 넣은 파일)는 폴더·확장자를 뺀 이름. EditMode가 실제 폴더와 1:1인지 본다.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> BuiltinNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["idle/angry/arms_folded_idle.vrma"] = "팔짱 끼고 서 있기", ["idle/angry/foot_tap.vrma"] = "발끝 톡톡",   // loc-key — 대기 angry
            ["idle/angry/huff.vrma"] = "콧방귀", ["idle/angry/turn_away.vrma"] = "홱 돌아서기",   // loc-key
            ["idle/happy/body_sway.vrma"] = "몸 흔들흔들", ["idle/happy/hands_behind.vrma"] = "뒷짐 지기",   // loc-key — 대기 happy
            ["idle/happy/hum_nod.vrma"] = "흥얼거리며 끄덕", ["idle/happy/light_step.vrma"] = "가벼운 발걸음",   // loc-key
            ["idle/neutral/hair_fix.vrma"] = "머리 매만지기", ["idle/neutral/look_around.vrma"] = "두리번거리기",   // loc-key — 대기 neutral
            ["idle/neutral/neck_roll.vrma"] = "목 돌리기", ["idle/neutral/stretch.vrma"] = "기지개",   // loc-key
            ["idle/neutral/sway.vrma"] = "살랑이기", ["idle/neutral/yawn.vrma"] = "하품",   // loc-key
            ["idle/sad/head_low.vrma"] = "고개 숙이기", ["idle/sad/self_hug.vrma"] = "몸 감싸 안기",   // loc-key — 대기 sad
            ["idle/sad/shoulder_droop.vrma"] = "어깨 처지기", ["idle/sad/sigh.vrma"] = "한숨 쉬기",   // loc-key
            ["react/angry/arms_cross.vrma"] = "팔짱 끼기", ["react/angry/foot_stomp.vrma"] = "발 쿵쿵",   // loc-key — 반응 angry
            ["react/happy/bounce_joy.vrma"] = "신나서 통통", ["react/happy/hands_together.vrma"] = "두 손 모으기",   // loc-key — 반응 happy
            ["react/loading/chin_touch.vrma"] = "턱 만지며 생각", ["react/loading/sway_wait.vrma"] = "흔들흔들 기다리기",   // loc-key — 반응 loading
            ["react/loading/think_tilt.vrma"] = "갸웃하며 생각",   // loc-key
            ["react/sad/head_drop.vrma"] = "고개 떨구기", ["react/sad/shoulders_sag.vrma"] = "어깨 축 늘어뜨리기",   // loc-key — 반응 sad
            ["touch/arm/arm_wave.vrma"] = "팔 흔들기", ["touch/arm/hold_hand.vrma"] = "손잡기",   // loc-key — 터치 arm
            ["touch/arm/pull_away.vrma"] = "팔 빼기", ["touch/arm/show_arm.vrma"] = "팔 내보이기",   // loc-key
            ["touch/body/startle.vrma"] = "깜짝 놀라기", ["touch/body/step_back.vrma"] = "뒤로 물러서기",   // loc-key — 터치 body
            ["touch/body/tickle_twist.vrma"] = "간지러워 몸 비틀기", ["touch/body/wave_off.vrma"] = "손사래",   // loc-key
            ["touch/chest/s0_cover_flinch.vrma"] = "움찔하며 가리기 (가슴 1단계)", ["touch/chest/s1_shrink_back.vrma"] = "움츠리며 물러서기 (가슴 2단계)",   // loc-key — 터치 chest
            ["touch/chest/s2_swat_angry.vrma"] = "쳐 내며 화내기 (가슴 3단계)",   // loc-key
            ["touch/general/bow.vrma"] = "꾸벅 인사", ["touch/general/head_tilt.vrma"] = "고개 갸웃",   // loc-key — 터치 general
            ["touch/general/nod.vrma"] = "끄덕이기", ["touch/general/wave.vrma"] = "손 흔들기",   // loc-key
            ["touch/head/flinch.vrma"] = "움찔", ["touch/head/headpat.vrma"] = "쓰다듬 받기",   // loc-key — 터치 head
            ["touch/head/lean_into.vrma"] = "손에 기대기", ["touch/head/shy_turn.vrma"] = "부끄러워 고개 돌리기",   // loc-key
            ["touch/leg/knee_fold.vrma"] = "무릎 굽히기", ["touch/leg/look_down.vrma"] = "내려다보기",   // loc-key — 터치 leg
            ["touch/leg/weight_off.vrma"] = "다리 힘 빼기",   // loc-key
            ["touch/lower/s0_hands_guard.vrma"] = "손으로 가리기 (아래 1단계)", ["touch/lower/s1_crouch_shy.vrma"] = "부끄러워 웅크리기 (아래 2단계)",   // loc-key — 터치 lower
            ["touch/lower/s2_stomp_angry.vrma"] = "발 구르며 화내기 (아래 3단계)",   // loc-key
        };

        /// <summary>출처 표시 — 캐릭터 폴더에 있던 파일.</summary>
        public static string AuthorWord => Loc.T("캐릭터");
        /// <summary>출처 표시 — [표정·모션 만들기]로 만든 파일(oma_).</summary>
        public static string ProgramWord => Loc.T("자동 생성");
        /// <summary>출처 표시 — 앱에 들어 있는 3D 기본 세트.</summary>
        public static string BuiltinWord => Loc.T("기본 제공");
        /// <summary>출처 표시 — 이 목록의 후보가 아닌데 켜져(연결돼) 있는 파일(옛 '연결됨' 배지).</summary>
        public static string OrphanWord => Loc.T("목록 밖");
        /// <summary>
        /// '목록 밖' 줄의 풍선 도움말 첫 줄(스펙 §7) — 다음 줄에 원래 경로. 로드 검증이 폴더에 없는 파일을 이미 거르므로 대개는 폴더에 있지만 이 목록의 후보 규칙 밖인
        /// 파일이다 — 폴더에 있는지(inFolder)로 가른다(캐릭터 앱 C9 — C7·C8 검토 후속 M-7: 전에는 늘 '폴더에서 찾지 못했지만'이었다).
        /// </summary>
        public static string OrphanTipFor(bool inFolder)
            => inFolder ? Loc.T("폴더에 있지만 이 목록의 후보가 아닌 파일이에요. 끄면 이 목록에서 빠져요.") : Loc.T("폴더에서 찾지 못했지만 연결돼 있는 파일이에요");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingNames.cs` — `Stem` 근처:

바꾸기 전:
```csharp
        /// <summary>폴더와 확장자(첫 '.' 뒤 전부 — .exp3.json·.motion3.json·.vrma)를 뗀 이름, 대소문자 그대로. 빈 값은 "".</summary>
        public static string Stem(string relPath)
        {
            var n = CharacterPaths.NormalizeRelative(relPath);
            var name = n.Substring(n.LastIndexOf('/') + 1);
            int dot = name.IndexOf('.');
            return dot > 0 ? name.Substring(0, dot) : name;
```
바꾼 뒤:
```csharp
        /// <summary>떼는 확장자 — 표정·모션 파일의 것만. 그 밖의 '.'은 이름의 일부다("wave.v1.vrma"·"wave.v2.vrma"가 둘 다 "wave"가 되던 것 — 캐릭터 앱 C9, C7·C8 검토 후속 M-8).</summary>
        static readonly string[] KnownExtensions = { ".exp3.json", ".motion3.json", ".vrma" };

        /// <summary>폴더와 알려진 확장자(.exp3.json·.motion3.json·.vrma — 대소문자 무시)를 뗀 이름, 대소문자 그대로. 다른 확장자는 그대로 둔다. 빈 값은 "".</summary>
        public static string Stem(string relPath)
        {
            var name = FileName(relPath);
            foreach (var ext in KnownExtensions)
                if (name.Length > ext.Length && name.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) return name.Substring(0, name.Length - ext.Length);
            return name;
        }

        /// <summary>폴더를 뗀 파일 이름(확장자 그대로).</summary>
        public static string FileName(string relPath)
        {
            var n = CharacterPaths.NormalizeRelative(relPath);
            return n.Substring(n.LastIndexOf('/') + 1);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingNames.cs` — `TryBuiltinName` 근처:

바꾸기 전:
```csharp
            return slash > 0 ? n.Substring(0, slash) : "";
        }
```
바꾼 뒤:
```csharp
            return slash > 0 ? n.Substring(0, slash) : "";
        }

        /// <summary>3D 기본 제공 움직임 키가 이름표(BuiltinNames)에 있으면 번역된 이름과 true — 없으면(사용자가 폴더에 넣은 파일) false.</summary>
        public static bool TryBuiltinName(string key, out string name)
        {
            name = null;
            if (string.IsNullOrEmpty(key) || !BuiltinNames.TryGetValue(CharacterPaths.NormalizeRelative(key), out var ko)) return false;
            name = Loc.T(ko);
            return true;
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingNames.cs` — «/// (대소문자 무시) 폴더를 괄호로 붙인다("hiyori_m01 (m»:

바꾸기 전:
```csharp
        /// (대소문자 무시) 폴더를 괄호로 붙인다("hiyori_m01 (motion)") — 폴더 없이 놓인 파일은 이름 그대로. 표 이름은 겹쳐도 그대로(출처 표시가 가른다).
```
바꾼 뒤:
```csharp
        /// (대소문자 무시) 폴더를 괄호로 붙인다("hiyori_m01 (motion)") — 폴더 없이 놓인 파일은 이름 그대로. 같은 폴더에서도 겹치면(확장자만 다른 파일) 파일 이름을
        /// 통째로 쓴다(C7·C8 검토 후속 M-8). 표 이름은 겹쳐도 그대로(출처 표시가 가른다).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingNames.cs` — «for (int i = 0; i < names.Count; i++)»:

바꾸기 전:
```csharp
            for (int i = 0; i < names.Count; i++)
            {
                if (fromTable[i] || counts[names[i]] < 2) continue;
                var folder = Folder(list[i]);
                if (folder.Length > 0) names[i] = names[i] + " (" + folder + ")";
```
바꾼 뒤:
```csharp
            var stems = new List<string>(names);   // 괄호를 붙이기 전 이름 — 같은 폴더 겹침을 이것으로 본다
            for (int i = 0; i < names.Count; i++)
            {
                if (fromTable[i] || counts[stems[i]] < 2) continue;
                var folder = Folder(list[i]);
                bool sameFolder = false;
                for (int j = 0; j < names.Count && !sameFolder; j++)
                    sameFolder = j != i && !fromTable[j] && string.Equals(stems[j], stems[i], StringComparison.OrdinalIgnoreCase)
                                 && string.Equals(Folder(list[j]), folder, StringComparison.OrdinalIgnoreCase);
                var shown = sameFolder ? FileName(list[i]) : stems[i];
                names[i] = folder.Length > 0 ? shown + " (" + folder + ")" : shown;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingWindowModel.cs` — `SaveNote` 근처:

바꾸기 전:
```csharp
        /// <summary>맨 위 한 줄 — 바로 저장되고, 처음부터 다시 하는 길은 [폴더 파일로 다시 배정].</summary>
        public const string SaveNote = "바꾸면 바로 저장돼요. 연결을 처음부터 다시 하려면 [폴더 파일로 다시 배정]을 쓰세요.";   // loc-key

        // ── 버튼(제목은 실패 알림의 제목으로도 쓴다 — 하려던 일) ──
```
바꾼 뒤:
```csharp
        /// <summary>맨 위 한 줄 — 바로 저장되고, 처음부터 다시 하는 길은 [폴더 파일로 다시 배정].</summary>
        public const string SaveNote = "바꾸면 바로 저장돼요. 연결을 처음부터 다시 하려면 [폴더 파일로 다시 배정]을 쓰세요.";   // loc-key
        /// <summary>
        /// 제목 줄 '바로 저장' 배지의 풍선 — 설정 창 배지의 "[취소]로 되돌릴 수 없어요"는 이 창에서 헷갈린다(이 창의 [취소]는 확인 카드의 것 — 캐릭터 앱 C9,
        /// C7·C8 검토 후속 M-12). 무엇이 저장되고 어떻게 되돌리는지만.
        /// </summary>
        public const string SaveBadgeTip = "바꾸는 즉시 캐릭터 설정 파일에 저장돼요. 되돌리려면 다시 바꿔 주세요.";   // loc-key

        // ── 버튼(제목은 실패 알림의 제목으로도 쓴다 — 하려던 일) ──
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingWindowModel.cs` — `NothingToBuild` 근처:

바꾸기 전:
```csharp
        /// <summary>만들 수 있는 것이 없었다(움직일 부분을 찾지 못함).</summary>
        public const string NothingToBuild = "이 캐릭터에서는 표정·모션을 만들 수 없었어요. 움직일 수 있는 부분을 찾지 못했어요.";   // loc-key
        /// <summary>만든 파일을 하나도 쓰지 못했다.</summary>
        public const string WriteFailed = "만든 파일을 캐릭터 폴더에 저장하지 못했어요. 폴더 쓰기 권한과 디스크 공간을 확인해 주세요.";   // loc-key
        /// <summary>모션 미리보기 실패 알림의 제목.</summary>
        public const string PreviewTitle = "미리보기";   // loc-key
        /// <summary>모션 미리보기 실패(옛 '로드되지 않은 모션입니다: {0}'·'모션 파일을 읽을 수 없습니다: {0}' — 파일은 자세히).</summary>
        public const string PreviewFailed = "이 움직임을 불러오지 못해 미리 보여 줄 수 없어요.";   // loc-key
```
바꾼 뒤:
```csharp
        /// <summary>만들 수 있는 것이 없었다(움직일 부분을 찾지 못함) — 할 일은 캐릭터의 원래 파일을 연결하는 길(캐릭터 앱 C9 — C7·C8 검토 후속 M-12: 전에는 할 일이 없었다).</summary>
        public const string NothingToBuild = "이 캐릭터에서는 표정·모션을 만들 수 없었어요. 움직일 수 있는 부분을 찾지 못했어요. 캐릭터 폴더의 표정·모션 파일은 [폴더 파일로 다시 배정]으로 연결할 수 있어요.";   // loc-key
        /// <summary>만든 파일을 하나도 쓰지 못했다.</summary>
        public const string WriteFailed = "만든 파일을 캐릭터 폴더에 저장하지 못했어요. 폴더 쓰기 권한과 디스크 공간을 확인해 주세요.";   // loc-key
        /// <summary>모션 미리보기 실패 알림의 제목.</summary>
        public const string PreviewTitle = "미리보기";   // loc-key
        /// <summary>모션 미리보기 실패(옛 '로드되지 않은 모션입니다: {0}'·'모션 파일을 읽을 수 없습니다: {0}' — 파일은 자세히). 할 일은 그 파일을 보는 것(C9 — 검토 후속 M-12).</summary>
        public const string PreviewFailed = "이 움직임을 불러오지 못해 미리 보여 줄 수 없어요. '▸ 자세히'의 파일이 그대로 있는지 확인해 주세요.";   // loc-key
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs` — `ManifestSaveFailedBody` 근처:

바꾸기 전:
```csharp
        /// 캐릭터 설정 파일 저장 실패 알림 본문(스펙 2026-10-16 character-app-ui §7 — 캐릭터 앱 C8): 무슨 일인지와 그 결과. 파일 이름·경로·캐릭터 이름은 '▸ 자세히'
        /// (ManifestSaveFailedDetail). 부르는 곳: 표정·모션 창·캐릭터 카드·감정 이미지 카드(CharacterAlert.Show(제목, 본문, 자세히)).
        /// </summary>
        public static string ManifestSaveFailedBody => Loc.T("캐릭터 설정 파일을 저장하지 못했어요. 앱을 다시 켜면 이번 변경이 사라져요.");
```
바꾼 뒤:
```csharp
        /// 캐릭터 설정 파일 저장 실패 알림 본문(스펙 2026-10-16 character-app-ui §7 — 캐릭터 앱 C8): 무슨 일인지·그 결과·할 일. 파일 이름·경로·캐릭터 이름은 '▸ 자세히'
        /// (ManifestSaveFailedDetail). 바꾼 것을 메모리에 둔 채 저장만 못 한 경우 — 다음에 저장이 되면 함께 적힌다(표정·모션 창·캐릭터 카드 텍스처 품질).
        /// 되돌린 경우는 ManifestSaveRevertedBody, 감정 이미지를 바꾼 경우는 ManifestSaveImageBody(캐릭터 앱 C9 — C7·C8 검토 후속 M-6: 전에는 한 문장이 세 경우를 다 덮어
        /// 되돌린 [기본으로]에도 "사라져요"라 했고 할 일이 없었다). 부르는 곳: CharacterAlert.Show(제목, 본문, 자세히).
        /// </summary>
        public static string ManifestSaveFailedBody => Loc.T("캐릭터 설정 파일을 저장하지 못했어요. 지금 바꾼 것은 앱을 다시 켜면 사라져요 — 잠시 뒤 다시 바꾸면 그때 함께 저장돼요.");

        /// <summary>저장에 실패해 바꾼 것을 되돌린 경우의 본문(감정 이미지 [기본으로]) — 사라질 변경이 없다.</summary>
        public static string ManifestSaveRevertedBody => Loc.T("캐릭터 설정 파일을 저장하지 못해 바꾸지 않았어요. 잠시 뒤 다시 해 주세요.");

        /// <summary>감정 이미지를 바꿨지만(이미지 파일은 이미 캐릭터 폴더에) 설정 파일에 적지 못한 경우의 본문 — 다음 저장 때 함께 적힌다.</summary>
        public static string ManifestSaveImageBody => Loc.T("이미지는 바꿨지만 캐릭터 설정 파일에 적지 못했어요. 다음에 설정이 저장될 때 함께 적혀요 — 그 전에 앱을 다시 켜면 전 이미지로 돌아가요.");
```

런타임 — 글 쏟기가 가로 넘침을 적는다(M-2), 글 높이 맞춤 묶음 자리(M-1), 풍선 카드는 묶음 밖·평문(I-1·M-13, 가짜 null I-2):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Localize/UiTextDump.cs` — «// 말줄임)은 "overflow"로 함께 적는다(캐릭터 앱 C7·C8 »:

바꾸기 전:
```csharp
// 말줄임)은 "overflow"로 함께 적는다(캐릭터 앱 C7·C8 — 한글 줄바꿈 규칙 전후·문구 전후 쏟기를 견주어 새로 잘리거나 넘친 글을 찾는다).
```
바꾼 뒤:
```csharp
// 말줄임, 줄바꿈 없는 글의 가로 넘침 — Layout/UiTextDumpModel.IsOverflowing, 캐릭터 앱 C9: TMP는 가로 넘침에 표시를 세우지 않는다)은 "overflow"로 함께 적는다
// (캐릭터 앱 C7·C8 — 한글 줄바꿈 규칙 전후·문구 전후 쏟기를 견주어 새로 잘리거나 넘친 글을 찾는다).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Localize/UiTextDump.cs` — «if (t.isTextOverflowing || t.isTextTrunc»:

바꾸기 전:
```csharp
                if (t.isTextOverflowing || t.isTextTruncated) s_model.AddOverflow(lang, where, PathOf(t.transform, root), t.text);
```
바꾼 뒤:
```csharp
                // TMP 표시(넘침·말줄임) + 줄바꿈 없는 글의 가로 넘침(TMP가 표시하지 않는다 — C7·C8 검토 후속 M-2)
                bool wraps = t.textWrappingMode == TextWrappingModes.Normal || t.textWrappingMode == TextWrappingModes.PreserveWhitespace;
                if (UiTextDumpModel.IsOverflowing(t.isTextOverflowing, t.isTextTruncated, wraps, t.enableAutoSizing, t.preferredWidth, t.rectTransform.rect.width))
                    s_model.AddOverflow(lang, where, PathOf(t.transform, root), t.text);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/TextHeightFit.cs` — «group.childForceExpandHeight = false;»:

바꾸기 전:
```csharp
                group.childForceExpandHeight = false;
            }
```
바꾼 뒤:
```csharp
                group.childForceExpandHeight = false;
                // 글의 세로 정렬을 묶음 자리로(캐릭터 앱 C9 — C7·C8 검토 후속 M-1: 기본값 위 정렬이라 가운데 정렬이던 짧은 안내 글이 칸 맨 위로 붙었다)
                var align = TextFitRules.GroupAlignment(text.verticalAlignment == VerticalAlignmentOptions.Top, text.verticalAlignment == VerticalAlignmentOptions.Bottom);
                group.childAlignment = align == FitAlign.Top ? TextAnchor.UpperLeft : align == FitAlign.Bottom ? TextAnchor.LowerLeft : TextAnchor.MiddleLeft;
            }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/HoverHint.cs` — «// 쓰는 곳: '고급 설정 보기' 스위치(C2)·숨긴 값 알림 [보기]»:

바꾸기 전:
```csharp
// 쓰는 곳: '고급 설정 보기' 스위치(C2)·숨긴 값 알림 [보기](C2)·'바로 저장' 표시(C5 — SaveInstantlyBadges)·표정·모션 창의 원래 파일 경로(C8).
// EN: Hover hint — after the usual hover delay, shows a small text card below (or above) the target inside a layer; SetActive only,
```
바꾼 뒤:
```csharp
// 쓰는 곳: '고급 설정 보기' 스위치(C2)·숨긴 값 알림 [보기](C2)·'바로 저장' 표시(C5 — SaveInstantlyBadges)·표정·모션 창의 원래 파일 경로(C8).
// 풍선 카드는 판의 레이아웃 묶음 밖이다(LayoutElement.ignoreLayout — 표정·모션 창 판(CharacterMappingPanel)은 루트에 세로 묶음이 있어 풍선이 묶음의 마지막 자식이
// 되면 창 폭 띠로 붙고 본문이 줄어 버튼이 뛰었다, 캐릭터 앱 C9 — C7·C8 검토 후속 I-1). 풍선 글은 서식 태그를 읽지 않는다(원래 파일 경로 글 — richText 끔).
// EN: Hover hint — after the usual hover delay, shows a small text card below (or above) the target inside a layer; SetActive only,
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/HoverHint.cs` — «/// 풍선 카드를 처음 쓸 때 판 아래에 만든다 — 상태등 풍선과 같은»:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
        /// 풍선 카드를 처음 쓸 때 판 아래에 만든다 — 상태등 풍선과 같은 둥근 카드·Surface 색, 글자는 작은 글씨·본문 색, 레이캐스트 대상 없음, 판의 레이아웃 묶음 밖
        /// (ignoreLayout — 판에 세로 묶음이 있어도 끌려 들어가지 않는다). 한글 글꼴은 대상 안의 글에서(없으면 판 안의 글에서) 빌린다. 못 만들면 false(다시 시도하지 않는다).
        /// </summary>
        bool EnsureTip()
        {
            if (_tipRt != null) return true;
            if (_buildFailed) return false;
            var source = _target.GetComponentInChildren<TMP_Text>(true);
            if (source == null) source = _layer.GetComponentInChildren<TMP_Text>(true);   // '??'는 쓰지 않는다 — 에디터의 컴포넌트 가짜 null(C7·C8 검토 후속 I-2)
            if (source == null || source.font == null) { _buildFailed = true; return false; }

            var go = new GameObject(TipName, typeof(RectTransform));
            go.SetActive(false);
            _tipRt = (RectTransform)go.transform;
            _tipRt.SetParent(_layer, false);
            go.AddComponent<LayoutElement>().ignoreLayout = true;   // 판의 레이아웃 묶음 밖(C7·C8 검토 후속 I-1 — 표정·모션 창 판의 세로 묶음)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/HoverHint.cs` — «_tipText.raycastTarget = false;»:

바꾸기 전:
```csharp
            _tipText.raycastTarget = false;
            return true;
```
바꾼 뒤:
```csharp
            _tipText.raycastTarget = false;
            _tipText.richText = false;   // 풍선 글은 평문 — 파일 경로에 '<'가 들어도 태그로 읽지 않는다(C7·C8 검토 후속 M-13)
            return true;
```

표정·모션 창 — 부위 줄 버튼(I-2)·기본 제공 줄 이름표와 '목록 밖' 풍선(I-5·M-7), 채우기 실패 줄(M-9)·제목 배지 풍선(M-12), Esc는 확인 카드부터(M-5):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — «// 파일에서 온 이름은 사용자 데이터 표지(UiTextRole — 기본»:

바꾸기 전:
```csharp
// 파일에서 온 이름은 사용자 데이터 표지(UiTextRole — 기본 화면 글 검사 밖). 후보·정렬·토글 규칙은 Characters/Ui/CharacterUiModel(순수)에 있다.
```
바꾼 뒤:
```csharp
// 파일에서 온 이름은 사용자 데이터 표지(UiTextRole — 기본 화면 글 검사 밖). 3D 기본 제공 줄은 이름표(MappingNames.BuiltinNames — 앱 글이라 표지 없이 글 검사가 본다,
// 캐릭터 앱 C9 — C7·C8 검토 후속 I-5). 후보·정렬·토글 규칙은 Characters/Ui/CharacterUiModel(순수)에 있다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — «var names = MappingNames.DisplayNames(ke»:

바꾸기 전:
```csharp
                var names = MappingNames.DisplayNames(keys);   // 폴더·확장자를 뺀 이름(겹치면 폴더 괄호) — 키는 풍선
                for (int i = 0; i < keys.Count; i++)
                {
                    var k = keys[i];
                    bool on = !CharacterUiModel.Contains(M.builtinDisabled, k);
                    AddBuiltinRow(list, k, names[i], on, o =>
```
바꾼 뒤:
```csharp
                var names = MappingNames.DisplayNames(keys);   // 이름표에 없는 키(사용자가 넣은 파일)의 이름 — 폴더·확장자를 뺀 이름(겹치면 폴더 괄호), 키는 풍선
                for (int i = 0; i < keys.Count; i++)
                {
                    var k = keys[i];
                    bool on = !CharacterUiModel.Contains(M.builtinDisabled, k);
                    bool fromTable = MappingNames.TryBuiltinName(k, out var builtinName);   // 앱이 싣는 52개는 한국어 이름표(I-5)
                    AddBuiltinRow(list, k, fromTable ? builtinName : names[i], fromTable, on, o =>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — «SetRowLabel(lbl, names[i], SourceWordOf(»:

바꾸기 전:
```csharp
                SetRowLabel(lbl, names[i], SourceWordOf(file, vrm, orphan), orphan ? MappingNames.OrphanTip + "\n" + file : file,
```
바꾼 뒤:
```csharp
                // '목록 밖' 풍선은 폴더에 있는지로 가른다(대개는 폴더에 있지만 이 목록의 후보 규칙 밖 — C7·C8 검토 후속 M-7)
                SetRowLabel(lbl, names[i], SourceWordOf(file, vrm, orphan), orphan ? MappingNames.OrphanTipFor(CharacterUiModel.Contains(_filesArr, file)) + "\n" + file : file,
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — `AddBuiltinRow` 근처:

바꾸기 전:
```csharp
        /// <summary>3D 기본 제공 클립 행(스펙 §5-2·§7 — 옛 '[내장]') — 체크는 builtinDisabled의 반대이고, 토글·미리보기 모두 가능하다. name = 키에서 뺀 표시 이름(키는 풍선).</summary>
        void AddBuiltinRow(Transform list, string key, string name, bool on, Action<bool> onToggle)
        {
            if (list == null || _motionRowPrefab == null) return;
            var row = Instantiate(_motionRowPrefab, list); row.name = "builtin_" + key;
            OpenMascotAI.GUI.Localize.SceneLocalizer.Apply(row);   // 프리팹 에셋이라 씬 스윕을 못 받았다
            var lbl = row.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>();
            SetRowLabel(lbl, name, MappingNames.BuiltinWord, key, fromFileName: true);   // 앱에 든 파일의 이름(번역하지 않는다 — 글 검사 밖)
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 3D 기본 제공 클립 행(스펙 §5-2·§7 — 옛 '[내장]') — 체크는 builtinDisabled의 반대이고, 토글·미리보기 모두 가능하다. name = 표시 이름(키는 풍선).
        /// fromTable = 이름표(MappingNames.BuiltinNames)의 앱 글 — 아니면(사용자가 넣은 파일의 이름) 사용자 데이터 표지를 단다.
        /// </summary>
        void AddBuiltinRow(Transform list, string key, string name, bool fromTable, bool on, Action<bool> onToggle)
        {
            if (list == null || _motionRowPrefab == null) return;
            var row = Instantiate(_motionRowPrefab, list); row.name = "builtin_" + key;
            OpenMascotAI.GUI.Localize.SceneLocalizer.Apply(row);   // 프리팹 에셋이라 씬 스윕을 못 받았다
            var lbl = row.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>();
            SetRowLabel(lbl, name, MappingNames.BuiltinWord, key, fromFileName: !fromTable);   // 이름표 이름은 앱 글(번역 — 글 검사가 본다), 그 밖은 파일 이름
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — «/// 한국어 줄은 전과 같은 폭. 베이커 FitButtonToLabel»:

바꾸기 전:
```csharp
        /// 한국어 줄은 전과 같은 폭. 베이커 FitButtonToLabel과 같은 꼴(flexible 0을 명시 — -1이면 가로 배치 값으로 떨어진다), 프리팹은 다시 굽지 않는다.
        /// </summary>
```
바꾼 뒤:
```csharp
        /// 한국어 줄은 전과 같은 폭. 베이커 FitButtonToLabel과 같은 꼴(flexible 0을 명시 — -1이면 가로 배치 값으로 떨어진다), 프리팹은 다시 굽지 않는다.
        /// 있는 컴포넌트는 TryGetComponent로 찾는다 — 'GetComponent ?? AddComponent'는 에디터의 가짜 null을 지나쳐 없는 가로 배치를 만지다 예외가 났고, 창을 채우던
        /// Populate가 목록을 모두 비웠다(에디터 PlayMode에서 자동 부위가 있는 모든 캐릭터 — 캐릭터 앱 C9, C7·C8 검토 후속 I-2; 실빌드는 진짜 null이라 지나갔다).
        /// </summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — «var le = b.GetComponent<LayoutElement>()»:

바꾸기 전:
```csharp
                var le = b.GetComponent<LayoutElement>() ?? b.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = -1f; le.minWidth = 72f; le.flexibleWidth = 0f; le.flexibleHeight = 0f;
                var hlg = b.GetComponent<HorizontalLayoutGroup>() ?? b.gameObject.AddComponent<HorizontalLayoutGroup>();
```
바꾼 뒤:
```csharp
                if (!b.TryGetComponent(out LayoutElement le)) le = b.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = -1f; le.minWidth = 72f; le.flexibleWidth = 0f; le.flexibleHeight = 0f;
                if (!b.TryGetComponent(out HorizontalLayoutGroup hlg)) hlg = b.gameObject.AddComponent<HorizontalLayoutGroup>();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «bool _suppress, _wired, _previewing; int»:

바꾸기 전:
```csharp
        bool _suppress, _wired, _previewing; int _pickingGroup = -1; Coroutine _previewCo;
        // 런타임 덧붙임(캐릭터 앱 C8) — 맨 위 한 줄·상태 줄(버튼 위 안내를 복제한 글), 고급 카드 둘, 풍선을 그릴 창, '고급 설정 보기' 구독 여부
```
바꾼 뒤:
```csharp
        bool _suppress, _wired, _previewing; int _pickingGroup = -1; Coroutine _previewCo;
        // 지난 Populate가 목록을 채우다 실패했는가 — 그때는 상태 줄에 실패 줄이 있으니 부르는 쪽이 결과 줄로 덮지 않는다(캐릭터 앱 C9 — C7·C8 검토 후속 M-9)
        bool _fillFailed;
        // 런타임 덧붙임(캐릭터 앱 C8) — 맨 위 한 줄·상태 줄(버튼 위 안내를 복제한 글), 고급 카드 둘, 풍선을 그릴 창, '고급 설정 보기' 구독 여부
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «OpenMascotAI.GUI.SettingsUi.SaveInstantl»:

바꾸기 전:
```csharp
            OpenMascotAI.GUI.SettingsUi.SaveInstantlyBadges.AddToTitle(titleBar, settingRt, (RectTransform)transform);
```
바꾼 뒤:
```csharp
            // 풍선은 이 창의 글 — 설정 창 배지의 '[취소]로 되돌릴 수 없어요'는 이 창(확인 카드의 [취소])에서 헷갈렸다(캐릭터 앱 C9 — C7·C8 검토 후속 M-12)
            OpenMascotAI.GUI.SettingsUi.SaveInstantlyBadges.AddToTitle(titleBar, settingRt, (RectTransform)transform, Loc.T(MappingWindowModel.SaveBadgeTip));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «SetStatus("");    // 지난 결과 한 줄도 — 결과를 알리»:

바꾸기 전:
```csharp
            SetStatus("");    // 지난 결과 한 줄도 — 결과를 알리는 쪽은 다시 채운 뒤에 쓴다
```
바꾼 뒤:
```csharp
            SetStatus("");    // 지난 결과 한 줄도 — 결과를 알리는 쪽은 다시 채운 뒤에 쓴다(채우기가 실패했으면 쓰지 않는다 — _fillFailed)
            _fillFailed = false;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «SetStatus(Loc.T(MappingWindowModel.FillF»:

바꾸기 전:
```csharp
                SetStatus(Loc.T(MappingWindowModel.FillFailed), warn: true);   // 원문(예외)은 앱 기록(위 LogException — 개발자 도구 '앱 기록')
            }
```
바꾼 뒤:
```csharp
                SetStatus(Loc.T(MappingWindowModel.FillFailed), warn: true);   // 원문(예외)은 앱 기록(위 LogException — 개발자 도구 '앱 기록')
                _fillFailed = true;   // 부르는 쪽(다시 배정·지우기·만들기)이 이 줄을 결과 줄로 덮지 않게(M-9)
            }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — `AllowClose` 근처:

바꾸기 전:
```csharp
            if (_confirmCard != null) _confirmCard.SetActive(false);
        }
```
바꾼 뒤:
```csharp
            if (_confirmCard != null) _confirmCard.SetActive(false);
        }

        /// <summary>
        /// 창 닫기 요청(✕·Esc — WindowChrome.BeforeClose)의 다음 걸음: Esc는 펼친 확인 카드를 먼저 접고 창은 남긴다, ✕는 그대로 닫는다(다시 열면 카드는 접혀 있다).
        /// 설정 창과 같은 규칙(Layout/SettingsFooterModel.CloseStep — C5·C6 검토 후속 I2; 캐릭터 앱 C9, C7·C8 검토 후속 M-5: 전에는 Esc 한 번에 카드째 닫혔다). 닫아도 되면 true.
        /// </summary>
        public bool AllowClose(bool fromEscape)
        {
            bool open = _confirmCard != null && _confirmCard.activeSelf;
            if (OpenMascotAI.Layout.SettingsFooterModel.CloseStep(alertVisible: false, confirmOpen: open, fromEscape) != OpenMascotAI.Layout.SettingsCloseStep.FoldConfirm) return true;
            HideConfirm();
            return false;
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — «// 되돌림은 눈에 보이는 변화가 적어(드롭다운이 조용히 바뀔 뿐) 성공»:

바꾸기 전:
```csharp
            // 되돌림은 눈에 보이는 변화가 적어(드롭다운이 조용히 바뀔 뿐) 성공 표시가 필요하다 — 상태 줄(기본 보기에서도 보인다, 캐릭터 앱 C8 — 옛 진단 칸 맨 앞)
            SetStatus(MappingWindowModel.WithSaveResult(Loc.T(MappingWindowModel.AutoMapDone), saved), warn: !saved);
```
바꾼 뒤:
```csharp
            // 되돌림은 눈에 보이는 변화가 적어(드롭다운이 조용히 바뀔 뿐) 성공 표시가 필요하다 — 상태 줄(기본 보기에서도 보인다, 캐릭터 앱 C8 — 옛 진단 칸 맨 앞).
            // 다시 채우기가 실패했으면 그 줄('목록을 채우지 못했어요…')을 남긴다(캐릭터 앱 C9 — C7·C8 검토 후속 M-9)
            if (!_fillFailed) SetStatus(MappingWindowModel.WithSaveResult(Loc.T(MappingWindowModel.AutoMapDone), saved), warn: !saved);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — «// 결과는 상태 줄(캐릭터 앱 C8), 풀린 연결·지우기 기록(개발자 »:

바꾸기 전:
```csharp
            // 결과는 상태 줄(캐릭터 앱 C8), 풀린 연결·지우기 기록(개발자 글)은 진단으로 — 개발자 도구 '캐릭터' 카드가 보인다
            SetStatus(MappingWindowModel.WithSaveResult(MappingWindowModel.DeleteGeneratedDone(deleted), saved), warn: !saved);
```
바꾼 뒤:
```csharp
            // 결과는 상태 줄(캐릭터 앱 C8 — 다시 채우기가 실패했으면 그 줄을 남긴다, C9 M-9), 풀린 연결·지우기 기록(개발자 글)은 진단으로 — 개발자 도구 '캐릭터' 카드가 보인다
            if (!_fillFailed) SetStatus(MappingWindowModel.WithSaveResult(MappingWindowModel.DeleteGeneratedDone(deleted), saved), warn: !saved);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — «// 결과는 상태 줄(스펙 §7 문장 — 기본 보기에서도 보인다), 연결»:

바꾸기 전:
```csharp
            // 결과는 상태 줄(스펙 §7 문장 — 기본 보기에서도 보인다), 연결·역할 맵·카탈로그 기록(개발자 글)은 진단으로 — 개발자 도구 '캐릭터' 카드가 보인다(캐릭터 앱 C8)
            SetStatus(MappingWindowModel.WithSaveResult(MappingWindowModel.GenerateDone(result.Expressions.Count, result.Idle.Count, result.Touch.Count,
                result.SensitiveChest.Count + result.SensitiveLower.Count, result.HeadTouch.Count), saved), warn: !saved);
```
바꾼 뒤:
```csharp
            // 결과는 상태 줄(스펙 §7 문장 — 기본 보기에서도 보인다; 다시 채우기가 실패했으면 그 줄을 남긴다, C9 M-9), 연결·역할 맵·카탈로그 기록(개발자 글)은 진단으로 —
            // 개발자 도구 '캐릭터' 카드가 보인다(캐릭터 앱 C8)
            if (!_fillFailed)
                SetStatus(MappingWindowModel.WithSaveResult(MappingWindowModel.GenerateDone(result.Expressions.Count, result.Idle.Count, result.Touch.Count,
                    result.SensitiveChest.Count + result.SensitiveLower.Count, result.HeadTouch.Count), saved), warn: !saved);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveInstantlyBadges.cs` — `AddToTitle` 근처:

바꾸기 전:
```csharp
        /// 재어진다, C5·C6 교훈). 제목 글 칸은 배지 자리만큼 오른쪽을 비운다. layer = 풍선을 그릴 창. 원본이 없으면 경고 한 줄과 null.
        /// </summary>
        public static RectTransform AddToTitle(RectTransform titleBar, RectTransform settingRt, RectTransform layer)
```
바꾼 뒤:
```csharp
        /// 재어진다, C5·C6 교훈). 제목 글 칸은 배지 자리만큼 오른쪽을 비운다. layer = 풍선을 그릴 창. tip = 풍선 글(번역한 글 — 비면 설정 창과 같은 Tip; 표정·모션 창은
        /// 그 창의 글을 넘긴다 — 그 창의 [취소]는 확인 카드의 것이라 '[취소]로 되돌릴 수 없어요'가 헷갈렸다, 캐릭터 앱 C9 — C7·C8 검토 후속 M-12). 원본이 없으면 경고 한 줄과 null.
        /// </summary>
        public static RectTransform AddToTitle(RectTransform titleBar, RectTransform settingRt, RectTransform layer, string tip = null)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveInstantlyBadges.cs` — «HoverHint.Attach(badge, layer, Loc.T(Tip»:

바꾸기 전:
```csharp
            HoverHint.Attach(badge, layer, Loc.T(Tip));
```
바꾼 뒤:
```csharp
            HoverHint.Attach(badge, layer, tip ?? Loc.T(Tip));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Core.cs` — «if (mapCtrl != null) mapCtrl.Bind(ctx.Ch»:

바꾸기 전:
```csharp
                if (mapCtrl != null) mapCtrl.Bind(ctx.CharHost, emotial, ctx.Drag);
```
바꾼 뒤:
```csharp
                if (mapCtrl != null)
                {
                    mapCtrl.Bind(ctx.CharHost, emotial, ctx.Drag);
                    // Esc는 펼친 확인 카드를 먼저 접는다 — 설정 창과 같은 규칙(C5·C6 검토 후속 I2; 캐릭터 앱 C9, C7·C8 검토 후속 M-5: 전에는 Esc 한 번에 카드째 닫혔다)
                    if (ctx.MappingRt.TryGetComponent(out WindowChrome mapChrome)) mapChrome.BeforeClose = fromEscape => mapCtrl.AllowClose(fromEscape);
                }
```

감정 이미지 카드의 저장 실패 두 경우(M-6):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/EmotionImageCardController.cs` — «if (!saved)»:

바꾸기 전:
```csharp
            if (!saved)
                CharacterAlert.Show(Loc.T("저장 실패"), Loc.F("{0}\n이미지는 바뀌었고 다음에 저장할 때 함께 기록돼요.", CharacterUiModel.ManifestSaveFailedBody),
                    CharacterUiModel.ManifestSaveFailedDetail(m.displayName, dir));   // 캐릭터 이름·파일 경로는 '▸ 자세히'(캐릭터 앱 C8)
```
바꾼 뒤:
```csharp
            if (!saved)   // 이미지는 바뀌었고 다음 저장 때 적힌다 — 그 경우의 본문(캐릭터 앱 C9 — C7·C8 검토 후속 M-6), 캐릭터 이름·파일 경로는 '▸ 자세히'(C8)
                CharacterAlert.Show(Loc.T("저장 실패"), CharacterUiModel.ManifestSaveImageBody, CharacterUiModel.ManifestSaveFailedDetail(m.displayName, dir));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/EmotionImageCardController.cs` — «CharacterAlert.Show(Loc.T("저장 실패"), Char»:

바꾸기 전:
```csharp
                CharacterAlert.Show(Loc.T("저장 실패"), CharacterUiModel.ManifestSaveFailedBody, CharacterUiModel.ManifestSaveFailedDetail(m.displayName, dir));
```
바꾼 뒤:
```csharp
                // 되돌렸으니 "사라져요"가 아니다 — 되돌린 경우의 본문(캐릭터 앱 C9 — C7·C8 검토 후속 M-6)
                CharacterAlert.Show(Loc.T("저장 실패"), CharacterUiModel.ManifestSaveRevertedBody, CharacterUiModel.ManifestSaveFailedDetail(m.displayName, dir));
```

런타임의 나머지 가짜 null 셋(I-2):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.Wire.cs` — «var mouth = root.GetComponent<CubismMout»:

바꾸기 전:
```csharp
            var mouth = root.GetComponent<CubismMouthController>() ?? root.AddComponent<CubismMouthController>();
```
바꾼 뒤:
```csharp
            if (!root.TryGetComponent(out CubismMouthController mouth)) mouth = root.AddComponent<CubismMouthController>();   // '??' 대신 — 에디터의 컴포넌트 가짜 null(캐릭터 앱 C9, C7·C8 검토 후속 I-2)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.Wire.cs` — «c.Expression = root.GetComponent<CubismE»:

바꾸기 전:
```csharp
            c.Expression = root.GetComponent<CubismExpressionController>() ?? root.AddComponent<CubismExpressionController>();
```
바꾼 뒤:
```csharp
            if (!root.TryGetComponent(out CubismExpressionController expression)) expression = root.AddComponent<CubismExpressionController>();   // '??' 대신(I-2)
            c.Expression = expression;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveController.cs` — «_gpuPool.Add(go.GetComponent<GpuVramItem»:

바꾸기 전:
```csharp
                _gpuPool.Add(go.GetComponent<GpuVramItemUI>() ?? go.AddComponent<GpuVramItemUI>());
```
바꾼 뒤:
```csharp
                if (!go.TryGetComponent(out GpuVramItemUI item)) item = go.AddComponent<GpuVramItemUI>();   // '??' 대신 — 에디터의 컴포넌트 가짜 null(캐릭터 앱 C9, C7·C8 검토 후속 I-2)
                _gpuPool.Add(item);
```

트레이 — 네이티브 메뉴 글(I-3)·'대화 기록'은 열기/앞으로(M-3)·낡은 주석(M-11):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/Tray/TrayIconService.cs` — «// 문구도 띄울 때마다 묻는다 — "30분 조용히 (12분 남음)"처럼»:

바꾸기 전:
```csharp
                    // 문구도 띄울 때마다 묻는다 — "30분 조용히 (12분 남음)"처럼 바뀌는 항목(F13). Unity API를 부르지 않는 순수 델리게이트다.
                    AppendMenu(menu, flags, (IntPtr)item.CommandId, item.DisplayLabel ?? string.Empty);
```
바꾼 뒤:
```csharp
                    // 문구도 띄울 때마다 묻는다 — "먼저 말 걸기 30분 쉬기 (12분 남음)"처럼 바뀌는 항목(F13). Unity API를 부르지 않는 순수 델리게이트다.
                    // Win32 메뉴는 '&'를 단축키 표시로 먹으므로 '&&'로 넣는다(영어 "Lock & password" — 캐릭터 앱 C9, C7·C8 검토 후속 I-3).
                    AppendMenu(menu, flags, (IntPtr)item.CommandId, TrayMenuModel.NativeLabel(item.DisplayLabel));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs` — «/// - 설정: SettingController.OpenOrFocus(»:

바꾸기 전:
```csharp
        /// - 설정: SettingController.OpenOrFocus(열려 있으면 앞으로 가져오기만 — 토글로 닫으며 편집을 버리던 동작 제거, C3) / 대화 기록: LogController.OnLogs
        /// - 마이크: StreamingSampleMic.OnButtonPressed, 상태 = IsRunning
        /// - 리얼톡: SettingController.OnClickRealTalk, 상태 = RuntimeState.IsRealTalk
        /// - 생각 모드: ToggleManager.IsThink, 상태 = RuntimeState.IsThink
        /// - 잠금·비밀번호·도움말·정보·업데이트: 설정 창의 그 탭을 연다(OpenTab → SettingController.OpenAtTabRevealing — 열려 있으면 탭만 바꾼다, 잠겨 있으면 무동작).
        ///   '잠금·비밀번호'는 합친 잠금 탭(잠그기·앱을 켤 때 잠그기·비밀번호 바꾸기) 맨 위 — 옛 '잠금'·'비밀번호 관리' 두 항목을 하나로(스펙 2026-10-16 character-app-ui §6, 캐릭터 앱 C7)
        /// - 설정 초기화…: 일반 탭을 열고 맨 아래 '설정 초기화' 카드가 보이게 스크롤한다(OpenAtTabRevealing → Widgets.InlineConfirmCard.Reveal).
        ///   트레이는 옛 팝업(잠금 메뉴·가이드·About me·비밀번호 변경·초기화 확인)을 열지 않는다
        ///   (2026-10 탭 재구성 — 초기화·잠금 알림 팝업을 여는 죽은 길은 캐릭터 앱 C6에서 지웠다, C4cd 검토 후속 M3)
        /// - 가운데로 불러오기: CharacterDragController.ResetPlacement (스케일 유지)
        /// - 위치·크기 초기화: 대화 기록 창 말풍선 우클릭과 같은 델리게이트(배율 1 + 중앙, C12)
        /// - 새 대화 시작: 확인 없이 ServerClient.RequestNewConversation(F3 — 캐릭터 앱 C6, 스펙 2026-10-16 character-app-ui §9-4)
```
바꾼 뒤:
```csharp
        /// - 설정: SettingController.OpenOrFocus(열려 있으면 앞으로 가져오기만 — 토글로 닫으며 편집을 버리던 동작 제거, C3) / 대화 기록: LogController.OpenOrFocus(같은 꼴 —
        ///   토글 OnLogs였을 때는 다른 창 뒤에 열려 있던 대화 기록 창이 누르면 닫히기만 했다, 캐릭터 앱 C9 — C7·C8 검토 후속 M-3; 스펙 §6 묶음 '창 열기')
        /// - 마이크: StreamingSampleMic.OnButtonPressed, 상태 = IsRunning
        /// - 리얼톡: SettingController.OnClickRealTalk, 상태 = RuntimeState.IsRealTalk
        /// - 생각 모드: ToggleManager.IsThink, 상태 = RuntimeState.IsThink
        /// - 잠금·비밀번호·도움말·정보·업데이트: 설정 창의 그 탭을 연다(OpenTab → SettingController.OpenAtTabRevealing — 열려 있으면 맨 앞으로 가져와 탭을 바꾼다, 잠겨 있으면 무동작).
        ///   '잠금·비밀번호'는 합친 잠금 탭(잠그기·앱을 켤 때 잠그기·비밀번호 바꾸기) 맨 위 — 옛 '잠금'·'비밀번호 관리' 두 항목을 하나로(스펙 2026-10-16 character-app-ui §6, 캐릭터 앱 C7)
        /// - 설정 초기화…: 일반 탭을 열고 맨 아래 '설정 초기화' 카드가 보이게 스크롤한다(OpenAtTabRevealing → Widgets.InlineConfirmCard.Reveal).
        ///   트레이는 옛 팝업(잠금 메뉴·가이드·About me·비밀번호 변경·초기화 확인)을 열지 않는다
        ///   (2026-10 탭 재구성 — 초기화·잠금 알림 팝업을 여는 죽은 길은 캐릭터 앱 C6에서 지웠다, C4cd 검토 후속 M3)
        /// - 가운데로 불러오기: CharacterDragController.ResetPlacement (스케일 유지)
        /// - 위치·크기 초기화: 대화 기록 창 말풍선 우클릭과 같은 델리게이트(배율 1 + 중앙, C12)
        /// - 새 대화 시작: 확인 없이 BeginNewConversation — 대화 기록 창 "+ 새 대화"와 같은 NewConversationRequest.Preflight·Send(F3 — 캐릭터 앱 C6, 스펙 2026-10-16
        ///   character-app-ui §9-4, C5·C6 검토 후속 M8)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs` — «OpenLogs = () => { if (unlocked() && log»:

바꾸기 전:
```csharp
                OpenLogs = () => { if (unlocked() && logCtrl != null) logCtrl.OnLogs(); },
```
바꾼 뒤:
```csharp
                // 대화 기록도 같은 꼴(C9 — C7·C8 검토 후속 M-3): 토글이면 다른 창 뒤에 열려 있던 창이 닫히기만 했다
                OpenLogs = () => { if (unlocked() && logCtrl != null) logCtrl.OpenOrFocus(); },
```

자비스 `open_tab` — 못 찾으면 실패와 탭 이름 목록(M-4):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs` — «if (!TryParseTab(value, out var tab)) re»:

바꾸기 전:
```csharp
                        if (!TryParseTab(value, out var tab)) return null;
```
바꾼 뒤:
```csharp
                        // 모르는 탭 이름은 실패(not_done) — 넘긴 값과 탭 이름 목록을 돌려준다(전에는 null이라 "'open_tab'은(는) 제가 할 수 없는 동작이에요"로 보고됐다,
                        // 캐릭터 앱 C9 — C7·C8 검토 후속 M-4; 짧은 이름·영어 화면 이름은 SettingsTabNames가 받는다)
                        if (!TryParseTab(value, out var tab))
                            return JarvisMascotActions.NotDone(SettingsTabNames.NotFoundResult(value, Enum.GetNames(typeof(UISettingEnums.TabsEnum)),
                                !SettingsViewFilter.IsTabHidden((int)UISettingEnums.TabsEnum.Debug)));
```

개발자 도구 진단은 약한 참조(M-13):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/DebugTabController.cs` — «// '캐릭터' 카드의 진단 줄(캐릭터 앱 C8)과 마지막으로 그린 상태»:

바꾸기 전:
```csharp
        // '캐릭터' 카드의 진단 줄(캐릭터 앱 C8)과 마지막으로 그린 상태(같은 캐릭터·같은 줄 수·같은 마지막 줄이면 다시 만들지 않는다)
        TMP_Text _charDiag; LoadedCharacter _diagFor; int _diagLoadCount = -1, _diagRebuildCount = -1; string _diagLastRebuild;
```
바꾼 뒤:
```csharp
        // '캐릭터' 카드의 진단 줄(캐릭터 앱 C8)과 마지막으로 그린 상태(같은 캐릭터·같은 줄 수·같은 마지막 줄이면 다시 만들지 않는다). 그린 캐릭터는 약한 참조 —
        // 캐릭터를 바꾼 뒤 탭이 다시 보일 때까지 옛 캐릭터 기록을 붙잡지 않는다(캐릭터 앱 C9 — C7·C8 검토 후속 M-13)
        TMP_Text _charDiag; readonly System.WeakReference<LoadedCharacter> _diagFor = new System.WeakReference<LoadedCharacter>(null);
        int _diagLoadCount = -1, _diagRebuildCount = -1; string _diagLastRebuild;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/DebugTabController.cs` — «if (ReferenceEquals(cur, _diagFor) && lo»:

바꾸기 전:
```csharp
            if (ReferenceEquals(cur, _diagFor) && load == _diagLoadCount && rebuild == _diagRebuildCount && ReferenceEquals(last, _diagLastRebuild)) return;
            _diagFor = cur; _diagLoadCount = load; _diagRebuildCount = rebuild; _diagLastRebuild = last;
```
바꾼 뒤:
```csharp
            _diagFor.TryGetTarget(out var drawnFor);   // 지난번에 그린 캐릭터(사라졌으면 null)
            if (ReferenceEquals(cur, drawnFor) && load == _diagLoadCount && rebuild == _diagRebuildCount && ReferenceEquals(last, _diagLastRebuild)) return;
            _diagFor.SetTarget(cur); _diagLoadCount = load; _diagRebuildCount = rebuild; _diagLastRebuild = last;
```

옛 트레이 이름을 말하던 주석(M-11):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/StatusLightLabels.cs` — «/// 방해 금지 줄(보고서 F13) — 리얼톡 캡처·알림 발화를 쉬는 »:

바꾸기 전:
```csharp
        /// 방해 금지 줄(보고서 F13) — 리얼톡 캡처·알림 발화를 쉬는 까닭. snoozed면 트레이 "30분·1시간 조용히"의 남은 분, quietHours면 정해 둔 시간대,
```
바꾼 뒤:
```csharp
        /// 방해 금지 줄(보고서 F13) — 리얼톡 캡처·알림 발화를 쉬는 까닭. snoozed면 트레이 '먼저 말 걸기 30분·1시간 쉬기'의 남은 분, quietHours면 정해 둔 시간대,
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Notifications/DoNotDisturbRules.cs` — «// 방해 금지(보고서 F13)의 순수 판정 — 일시 방해 금지(트레이 »:

바꾸기 전:
```csharp
// 방해 금지(보고서 F13)의 순수 판정 — 일시 방해 금지(트레이 "30분·1시간 조용히", UTC 만료) → 정해 둔 시간대(현지 시각, 자정 넘김 허용) →
```
바꾼 뒤:
```csharp
// 방해 금지(보고서 F13)의 순수 판정 — 일시 방해 금지(트레이 '먼저 말 걸기 30분·1시간 쉬기', UTC 만료) → 정해 둔 시간대(현지 시각, 자정 넘김 허용) →
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Notifications/DoNotDisturbRules.cs` — «/// <summary>트레이 "30분·1시간 조용히" 중.</summa»:

바꾸기 전:
```csharp
        /// <summary>트레이 "30분·1시간 조용히" 중.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>트레이 '먼저 말 걸기 30분·1시간 쉬기' 중.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Notifications/DoNotDisturbRules.cs` — «/// 트레이 "30분·1시간 조용히" 토글 — 같은 길이로 켜 둔 일시»:

바꾸기 전:
```csharp
        /// 트레이 "30분·1시간 조용히" 토글 — 같은 길이로 켜 둔 일시 방해 금지가 아직 살아 있으면 끄고(0·0), 아니면(꺼져 있거나 다른 길이·만료) 지금부터
```
바꾼 뒤:
```csharp
        /// 트레이 '먼저 말 걸기 30분·1시간 쉬기' 토글 — 같은 길이로 켜 둔 일시 방해 금지가 아직 살아 있으면 끄고(0·0), 아니면(꺼져 있거나 다른 길이·만료) 지금부터
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/StatusLights.cs` — «// 서버 등 라벨에는 끊긴 원인 한 줄(ServerClient.Caus»:

바꾸기 전:
```csharp
// 서버 등 라벨에는 끊긴 원인 한 줄(ServerClient.CauseLine — "서버: 연결 끊김 — 서버가 꺼져 있어요", 캐릭터 앱 C3)과 조용한 모드(F10)·외부 전송(F5)·
```
바꾼 뒤:
```csharp
// 서버 등 라벨에는 끊긴 원인 한 줄(ServerClient.CauseLine — "서버: 연결 끊김 — 서버가 꺼져 있어요", 캐릭터 앱 C3)과 목소리 끄기(F10)·외부 전송(F5)·
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/StatusLights.cs` — «// 서버 등 라벨 캐시 — 커서가 머무는 동안 매 프레임 문자열을 이어»:

바꾸기 전:
```csharp
        // 서버 등 라벨 캐시 — 커서가 머무는 동안 매 프레임 문자열을 이어 붙이지 않게 입력(연결·조용한 모드·외부 전송 줄·원인 줄)이 바뀔 때만 다시 만든다.
```
바꾼 뒤:
```csharp
        // 서버 등 라벨 캐시 — 커서가 머무는 동안 매 프레임 문자열을 이어 붙이지 않게 입력(연결·목소리 끄기·외부 전송 줄·원인 줄)이 바뀔 때만 다시 만든다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/StatusLights.cs` — «/// <summary>등 번호(배치 순서)의 호버 라벨 — 이번 프레임»:

바꾸기 전:
```csharp
        /// <summary>등 번호(배치 순서)의 호버 라벨 — 이번 프레임 상태로 만든다. 리얼톡 등은 방해 금지 줄(F13), 서버 등은 조용한 모드·외부 전송·단축키 실패 줄을
```
바꾼 뒤:
```csharp
        /// <summary>등 번호(배치 순서)의 호버 라벨 — 이번 프레임 상태로 만든다. 리얼톡 등은 방해 금지 줄(F13), 서버 등은 목소리 끄기·외부 전송·단축키 실패 줄을
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/StatusLights.cs` — «/// <summary>서버 등 라벨 — 연결 상태(잠시 막힘이면 남은 »:

바꾸기 전:
```csharp
        /// <summary>서버 등 라벨 — 연결 상태(잠시 막힘이면 남은 초, 끊겼으면 원인 한 줄) + 조용한 모드·외부 전송·단축키 실패 줄(StatusLightLabels.ServerDetail).
```
바꾼 뒤:
```csharp
        /// <summary>서버 등 라벨 — 연결 상태(잠시 막힘이면 남은 초, 끊겼으면 원인 한 줄) + 목소리 끄기·외부 전송·단축키 실패 줄(StatusLightLabels.ServerDetail).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/ContextMenuModel.cs` — «// 문구도 지금 상태로("30분 조용히 (12분 남음)", F13) —»:

바꾸기 전:
```csharp
                // 문구도 지금 상태로("30분 조용히 (12분 남음)", F13) — LabelSource가 없으면 Label 그대로.
```
바꾼 뒤:
```csharp
                // 문구도 지금 상태로("먼저 말 걸기 30분 쉬기 (12분 남음)", F13) — LabelSource가 없으면 Label 그대로.
```

스펙 §7 — 기본 제공 이름표·'목록 밖' 풍선·저장 실패 글(I-5·M-7·M-6):

편집 `docs/superpowers/specs/2026-10-16-character-app-ui-design.md` — «| "[내장] idle/…" · "[연결됨] …" | '기본 제공' · »:

바꾸기 전:
```markdown
| "[내장] idle/…" · "[연결됨] …" | '기본 제공' · '목록 밖'(풍선: "폴더에서 찾지 못했지만 연결돼 있는 파일이에요") |
```
바꾼 뒤:
```markdown
| "[내장] idle/…" · "[연결됨] …" | '기본 제공'(이름은 한국어 이름표 — "팔짱 끼고 서 있기", 키는 풍선 — C9) · '목록 밖'(풍선: 폴더에 있으면 "폴더에 있지만 이 목록의 후보가 아닌 파일이에요. 끄면 이 목록에서 빠져요.", 없으면 "폴더에서 찾지 못했지만 연결돼 있는 파일이에요" — C9) |
```

편집 `docs/superpowers/specs/2026-10-16-character-app-ui-design.md` — «| 저장 실패(`CharacterUiModel.ManifestSaveFa»:

바꾸기 전:
```markdown
| 저장 실패(`CharacterUiModel.ManifestSaveFailedMessage` — "… lucia.character.json …") · "⚠ 매니페스트 저장 실패 …" | "캐릭터 설정 파일을 저장하지 못했어요. 앱을 다시 켜면 이번 변경이 사라져요." ▸ 자세히(경로) |
```
바꾼 뒤:
```markdown
| 저장 실패(`CharacterUiModel.ManifestSaveFailedMessage` — "… lucia.character.json …") · "⚠ 매니페스트 저장 실패 …" | 경우마다(C9): 바꾼 것을 둔 채 "캐릭터 설정 파일을 저장하지 못했어요. 지금 바꾼 것은 앱을 다시 켜면 사라져요 — 잠시 뒤 다시 바꾸면 그때 함께 저장돼요." · 되돌린 [기본으로] "캐릭터 설정 파일을 저장하지 못해 바꾸지 않았어요. 잠시 뒤 다시 해 주세요." · 감정 이미지 "이미지는 바꿨지만 캐릭터 설정 파일에 적지 못했어요. 다음에 설정이 저장될 때 함께 적혀요 — 그 전에 앱을 다시 켜면 전 이미지로 돌아가요." ▸ 자세히(경로) |
```

편집 `docs/superpowers/specs/2026-10-16-character-app-ui-design.md` — «이름은 실측 때 동작을 보고 맞춘다(§15).»:

바꾸기 전:
```markdown
  이름은 실측 때 동작을 보고 맞춘다(§15).
- 확인 카드: 이 창에는 이미 '폴더 파일로 다시 배정' 확인 카드(`ConfirmCard/MapConfirm`, 본문 맨 아래)가 있다. 같은 카드를 문구·확인 동작만 바꿔
```
바꾼 뒤:
```markdown
  이름은 실측 때 동작을 보고 맞춘다(§15).
- 기본 제공 움직임 이름표(캐릭터 앱 C9 — C7·C8 검토 후속 I-5): 3D 캐릭터의 기본 제공 줄도 앱이 싣는 글이라 영어 파일 이름("arms_folded_idle")을 보이지 않는다.
  `CharacterPacks/DefaultVrma`의 52개(대기 18·반응 9·터치 25 — 키는 그 폴더 기준 상대 경로)에 한국어 이름표(`Characters/Ui/MappingNames.BuiltinNames`)를 두고,
  표에 없는 파일(사용자가 그 폴더에 넣은 것)만 파일 이름(사용자 데이터)으로 보인다. 이름은 파일 이름에서 짐작했다 — 실측 때 동작을 보고 맞춘다(§15).
- 확인 카드: 이 창에는 이미 '폴더 파일로 다시 배정' 확인 카드(`ConfirmCard/MapConfirm`, 본문 맨 아래)가 있다. 같은 카드를 문구·확인 동작만 바꿔
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
Test-Path "$Proj\CharacterPacks\DefaultVrma\idle\angry\arms_folded_idle.vrma"
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Characters.Tests.CharacterUiModelTests|OpenMascotAI.Characters.Tests.MappingNamesTests|OpenMascotAI.Characters.Tests.MappingWindowModelTests|OpenMascotAI.Layout.Tests.RuntimeCodeGuardTests|OpenMascotAI.Layout.Tests.TextFitRulesTests|OpenMascotAI.Layout.Tests.TrayMenuModelTests|OpenMascotAI.Layout.Tests.UiTextDumpModelTests|OpenMascotAI.Settings.Tests.SettingsTabNamesTests", "-testResults", "$Proj\Logs\c9_t0.xml", "-logFile", "$Proj\Logs\c9_t0.log")
Read-TestRun "$Proj\Logs\c9_t0.xml"
Show-CompileErrors "$Proj\Logs\c9_t0.log"
```

Expected: 첫 줄 `True`(기본 제공 움직임 폴더가 사본에 있다 — 준비 Step 3의 첫 복사가 실제 클라이언트 폴더를 통째로 가져왔다; `False`면 이름표 1:1 테스트가 건너뜀으로 나온다 — 멈추고 보고한다); `total=169 passed=169 failed=0`(CharacterUiModelTests 36 + MappingNamesTests 9 + MappingWindowModelTests 8 + TextFitRulesTests 6 + TrayMenuModelTests 31 + UiTextDumpModelTests 6 + SettingsTabNamesTests 70 + RuntimeCodeGuardTests 3), `error CS` 없음(표정·모션 창·트레이·자비스·글 쏟기 런타임까지 컴파일된다).

- [ ] **Step 5: 물리는지 확인(지킴 테스트 둘 — 스크래치 사본만)**

사본의 `SaveController.cs` 한 줄을 옛 꼴(`GetComponent…() ?? AddComponent`)로 되돌리고, `HoverHint.cs`의 평문 한 줄(`_tipText.richText = false;`)을 주석으로 만든다 — 주석에 같은 글이 남아도 두 지킴 테스트는 빨개져야 한다. 실제 저장소는 건드리지 않는다 — 다음 `Sync-Scratch`가 사본을 되돌린다:

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
$f = "$Proj\Assets\Scripts\OpenMascotAI\GUI\SettingsUi\SaveController.cs"
$src = [IO.File]::ReadAllText($f).Replace("if (!go.TryGetComponent(out GpuVramItemUI item)) item = go.AddComponent<GpuVramItemUI>();", "var item = go.GetComponent<GpuVramItemUI>() ?? go.AddComponent<GpuVramItemUI>();")
[IO.File]::WriteAllText($f, $src, (New-Object Text.UTF8Encoding $false))
$h = "$Proj\Assets\Scripts\OpenMascotAI\GUI\Widgets\HoverHint.cs"
$hs = [IO.File]::ReadAllText($h).Replace("_tipText.richText = false;", "// _tipText.richText = false;")
[IO.File]::WriteAllText($h, $hs, (New-Object Text.UTF8Encoding $false))
Select-String -Path $f -Encoding UTF8 -Pattern "GetComponent<GpuVramItemUI>\(\) \?\?" | ForEach-Object { $_.Line.Trim() }
Select-String -Path $h -Encoding UTF8 -Pattern "// _tipText\.richText = false;" | ForEach-Object { $_.Line.Trim() }
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.RuntimeCodeGuardTests", "-testResults", "$Proj\Logs\c9_t0_bite.xml", "-logFile", "$Proj\Logs\c9_t0_bite.log")
Read-TestRun "$Proj\Logs\c9_t0_bite.xml"
Sync-Scratch
(Get-FileHash $f).Hash -eq (Get-FileHash "$Live\Assets\Scripts\OpenMascotAI\GUI\SettingsUi\SaveController.cs").Hash
(Get-FileHash $h).Hash -eq (Get-FileHash "$Live\Assets\Scripts\OpenMascotAI\GUI\Widgets\HoverHint.cs").Hash
```

Expected: `Select-String`이 바꾼 두 줄(되돌린 `GetComponent…() ??` 줄, 주석이 된 평문 줄)을 찍는다; `total=3 passed=1 failed=2`, `FAILED OpenMascotAI.Layout.Tests.RuntimeCodeGuardTests.RuntimeCode_HasNoGetComponentNullCoalescing`·`FAILED OpenMascotAI.Layout.Tests.RuntimeCodeGuardTests.HoverHint_TipIsOutsideTheLayoutGroup_AndPlainText`(주석에 남은 `_tipText.richText = false`로는 통과하지 않는다 — 도우미 약속 테스트 `CodeOnly_DropsComments_KeepsStringsAndLines`는 초록); 마지막 두 줄 `True`(사본이 실제 저장소의 글로 돌아왔다).

- [ ] **Step 6: 번역 표 — `sync` 한 번, 채움 하나, 게이트**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: client: +58 −4 → 1102개`, `web: +0 −0 → 1702개`. 더한 것은 기본 제공 움직임 이름 51(아래 채움의 '팔짱 끼고 서 있기'…)과 새 글 일곱(제목 배지 풍선·할 일을 더한 실패 둘·저장 실패 본문 셋·'목록 밖' 풍선의 폴더에 있는 경우), 지운 것은 바뀐 옛 글 넷(할 일이 없던 실패 둘·옛 저장 실패 본문·감정 이미지 저장 실패 틀 "{0}\n이미지는 바뀌었고 다음에 저장할 때 함께 기록돼요."). 자비스 탭 이름의 새 글(`SpokenNames`·`NotFoundResult`)은 모델에만 가는 글이라 `// loc-ignore`다. 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c9_t0_client.json`(영어 — 기본 제공 이름표는 자동 생성 이름표의 영어 꼴 "(chest, stage 1)"을 따른다; '목록 밖'·만들기·지우기 결과 셋은 이미 있는 키의 영어를 바꾼다 — 'Not in list'·복수형 "expressions: {0}"):

```json
{
  "바꾸는 즉시 캐릭터 설정 파일에 저장돼요. 되돌리려면 다시 바꿔 주세요.": "Saved to the character settings file as soon as you change it. To undo, change it back.",
  "이 캐릭터에서는 표정·모션을 만들 수 없었어요. 움직일 수 있는 부분을 찾지 못했어요. 캐릭터 폴더의 표정·모션 파일은 [폴더 파일로 다시 배정]으로 연결할 수 있어요.": "Couldn't create expressions/motions for this character. No movable parts were found. You can link the expression and motion files in the character folder with [Reassign from folder files].",
  "이 움직임을 불러오지 못해 미리 보여 줄 수 없어요. '▸ 자세히'의 파일이 그대로 있는지 확인해 주세요.": "Couldn't load this motion, so it can't be previewed. Check that the file under '▸ Details' is still there.",
  "캐릭터 설정 파일을 저장하지 못했어요. 지금 바꾼 것은 앱을 다시 켜면 사라져요 — 잠시 뒤 다시 바꾸면 그때 함께 저장돼요.": "Couldn't save the character settings file. What you just changed will be lost when the app restarts - change something again in a moment and it will be saved too.",
  "캐릭터 설정 파일을 저장하지 못해 바꾸지 않았어요. 잠시 뒤 다시 해 주세요.": "Couldn't save the character settings file, so nothing was changed. Please try again in a moment.",
  "이미지는 바꿨지만 캐릭터 설정 파일에 적지 못했어요. 다음에 설정이 저장될 때 함께 적혀요 — 그 전에 앱을 다시 켜면 전 이미지로 돌아가요.": "The image was changed, but it couldn't be written to the character settings file. It will be written the next time settings are saved - if the app restarts before then, the previous image comes back.",
  "폴더에 있지만 이 목록의 후보가 아닌 파일이에요. 끄면 이 목록에서 빠져요.": "This file is in the folder but isn't a candidate for this list. Turn it off to remove it from this list.",
  "목록 밖": "Not in list",
  "만들었어요 — 표정 {0}개 · 대기 모션 {1}개 · 터치 반응 {2}개 · 민감 부위 반응 {3}개 · 머리 쓰다듬기 {4}개": "Created - expressions: {0} · idle motions: {1} · touch reactions: {2} · sensitive-area reactions: {3} · head pats: {4}",
  "만든 표정·모션 파일 {0}개를 지웠어요.": "Deleted created expression/motion files: {0}.",
  "팔짱 끼고 서 있기": "Standing with arms folded",
  "발끝 톡톡": "Tapping toes",
  "콧방귀": "Huff",
  "홱 돌아서기": "Turn away",
  "몸 흔들흔들": "Swaying body",
  "뒷짐 지기": "Hands behind back",
  "흥얼거리며 끄덕": "Hum and nod",
  "가벼운 발걸음": "Light steps",
  "머리 매만지기": "Fixing hair",
  "두리번거리기": "Look around",
  "목 돌리기": "Neck roll",
  "기지개": "Stretch",
  "살랑이기": "Gentle sway",
  "하품": "Yawn",
  "고개 숙이기": "Head down",
  "몸 감싸 안기": "Hugging self",
  "어깨 처지기": "Drooping shoulders",
  "한숨 쉬기": "Sigh",
  "팔짱 끼기": "Cross arms",
  "발 쿵쿵": "Stomp",
  "신나서 통통": "Bounce for joy",
  "두 손 모으기": "Hands together",
  "턱 만지며 생각": "Thinking, hand on chin",
  "흔들흔들 기다리기": "Swaying while waiting",
  "갸웃하며 생각": "Thinking with a tilt",
  "고개 떨구기": "Drop head",
  "어깨 축 늘어뜨리기": "Sagging shoulders",
  "팔 흔들기": "Wave arm",
  "손잡기": "Hold hand",
  "팔 빼기": "Pull arm away",
  "팔 내보이기": "Show arm",
  "깜짝 놀라기": "Startle",
  "뒤로 물러서기": "Step back",
  "간지러워 몸 비틀기": "Ticklish twist",
  "손사래": "Wave off",
  "움찔하며 가리기 (가슴 1단계)": "Flinch and cover (chest, stage 1)",
  "움츠리며 물러서기 (가슴 2단계)": "Shrink and step back (chest, stage 2)",
  "쳐 내며 화내기 (가슴 3단계)": "Swat away angrily (chest, stage 3)",
  "꾸벅 인사": "Bow",
  "고개 갸웃": "Tilt head",
  "끄덕이기": "Nod",
  "손 흔들기": "Wave",
  "움찔": "Flinch",
  "쓰다듬 받기": "Getting a head pat",
  "손에 기대기": "Lean into the hand",
  "부끄러워 고개 돌리기": "Turn away shyly",
  "무릎 굽히기": "Bend knees",
  "내려다보기": "Look down",
  "다리 힘 빼기": "Relax legs",
  "손으로 가리기 (아래 1단계)": "Cover with hands (lower, stage 1)",
  "부끄러워 웅크리기 (아래 2단계)": "Crouch shyly (lower, stage 2)"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c9_t0_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 61개 채움`, `[]`, `OK`(번역 표 1102개), `위반 19건 · 기준치 14건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`(그대로 — 새 글에 금지어가 없다; 이 Task는 `--prune`할 것이 없다).

- [ ] **Step 7: 커밋**

커밋 메시지 `c9_t0_msg.txt`:

```text
fix(client): C7·C8 검토 후속 — 표정·모션 창 풍선 카드는 판의 레이아웃 묶음 밖·평문(I-1·M-13 — 판 세로 묶음에 끌려 들어가 본문이 뛰었다), 런타임의 'GetComponent…() ??'는 TryGetComponent로(I-2 — 에디터 플레이 모드의 가짜 null로 부위 줄 버튼에서 예외가 나 목록이 모두 비었다, 런타임 코드에 이 꼴이 없는지 소스 글로 지키는 RuntimeCodeGuardTests), 트레이 네이티브 메뉴는 '&'를 '&&'로(I-3 — 영어 'Lock & password', TrayMenuModel.NativeLabel), 3D 기본 제공 움직임 52개 한국어 이름표(I-5 — MappingNames.BuiltinNames, 실제 DefaultVrma와 1:1 테스트, 영어 채움), 글 쏟기가 줄바꿈 없는 글의 가로 넘침도 적는다(M-2 — UiTextDumpModel.IsOverflowing), 글 높이 맞춤 묶음은 글의 세로 정렬대로(M-1), 트레이 '대화 기록'은 열기/앞으로(M-3 — OpenOrFocus), 자비스 open_tab이 짧은 이름·옛 한국어 탭 이름·영어 화면 이름을 받고 못 찾으면 실패와 탭 이름 목록(M-4), 표정·모션 창 Esc는 확인 카드부터(M-5 — AllowClose·CloseStep), 저장 실패 본문을 경우마다(M-6 — 되돌림·이미지), '목록 밖' 풍선은 폴더에 있는지로(M-7), 알려진 확장자만 떼고 같은 폴더 겹침은 파일 이름 통째로(M-8), 다시 채우기 실패 줄을 결과 줄로 덮지 않는다(M-9), 낡은 주석(M-11), 표정·모션 창 제목 배지 풍선은 그 창의 글·할 일이 없던 실패 둘·영어 복수형(M-12), 개발자 도구 진단은 약한 참조(M-13), 스펙 §7 표·목록, 번역 표 sync — 캐릭터 앱 C9

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTextDumpModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Localize/UiTextDump.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TextFitRules.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/TextHeightFit.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/HoverHint.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.Wire.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/Tray/TrayIconService.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Core.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingNames.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingWindowModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/EmotionImageCardController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveInstantlyBadges.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/DebugTabController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/StatusLightLabels.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Notifications/DoNotDisturbRules.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/StatusLights.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/ContextMenuModel.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/RuntimeCodeGuardTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/RuntimeCodeGuardTests.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Layout/UiTextDumpModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TextFitRulesTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsTabNamesTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingNamesTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingWindowModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json docs/superpowers/specs/2026-10-16-character-app-ui-design.md
git status --short
git commit -F "<스크래치>\c9_t0_msg.txt"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---
### Task 1: 글 손질 — 대화 실패 안내의 '관리 패널 홈'(기준치 열), 내 목소리 카드 상태 둘·받기 실패와 취소·잠금 오류·새 대화 '연결 없음'에 할 일, 자비스 확인 글의 조사

정적 게이트 기준치 열넷 가운데 열이 대화 실패 안내(`Server/Protocol/ChatTurnNotices.ServerError`의 두 글 — 'LLM'·'모니터링'·옛 탭 이름 '모니터링 탭', 순수 글 내보내기 `chat`의 금지어 8건도 모두 여기서 나왔다)다. 관리 패널 1~8단계 뒤 '모니터링 탭의 LLM 로그'는 없는 이름이다 — 모니터링 탭은 홈이 됐고 대화 모델 기록은 고급 '기록·진단'이다. 할 일은 시작 화면 원인 화면과 같은 꼴로 **'관리 패널 홈에서 서버 상태를 확인해 주세요.'**(스펙 §5-2·§14-26). 화면 이름은 부르는 쪽이 `Intro/Model/PanelScreens.Home`으로 넘긴다(이 어셈블리는 Intro를 모른다 — 관리 패널이 이름을 바꾸면 한 곳만; 문구 게이트 ④가 관리 패널 번역 표와 대조한다).

앞 단계 검토가 넘긴 글 손질(같은 순수 글 파일들):
- 내 목소리 카드 상태 줄 "서버 연결 필요"·"취소됨" → 문장(`Settings/SoundMicText.NotConnected` "서버에 연결되면 등록 상태가 보여요.", 새 `Canceled` "멈췄어요. 다시 하려면 [등록]이나 [보정]을 눌러 주세요." — `VoiceTabController.CancelFlow`가 쓴다, C4b 검토).
- 말 감지 파일 받기 실패 두 줄과 받기 취소에 할 일(`Server/Downloads/AudioModelDownloader` — "저장할 권한이 없어요 — 폴더 권한을 확인해 주세요"·"디스크 공간이 모자라요 — 비운 뒤 다시 받아 주세요"·진행 칸 낱말 둘 "취소됨"·"중단됨" 대신 "받기를 취소했어요 — [받기]로 다시 받을 수 있어요", C4b 검토 후속 M8).
- 잠금 폼 오류 셋 "무슨 일 + 할 일"(`Settings/LockText` — 공통 §5-4, C4cd 검토 후속 M6).
- 새 대화 '연결 없음'에 할 일(`Server/Protocol/NewConversationRequest` — "…서버에 연결된 뒤 다시 해 주세요.", C7·C8 검토 후속 M-12 — 같은 순수 글 어셈블리라 이 Task).
- 자비스 단축키·키 확인 글의 조사 "'{0}'를" → "'{0}'을(를)"(`Jarvis/JarvisDispatcher` — 키 이름은 받침을 알 수 없다, 같은 파일의 다른 확인 글과 같다 — C4cd 검토).

**Files:**
- Modify: `…/Server/Protocol/ChatTurnNotices.cs`, `…/Server/ServerClient.Protocol.cs`, `…/Settings/SoundMicText.cs`, `…/GUI/SettingsUi/VoiceTabController.Flow.cs`, `…/Server/Downloads/AudioModelDownloader.cs`, `…/Settings/LockText.cs`, `…/Server/Protocol/NewConversationRequest.cs`, `…/Jarvis/JarvisDispatcher.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구 `--prune`)
- Test: `…/Server/ChatTurnNoticesTests.cs`, `…/Settings/SoundMicTextTests.cs`, `…/Settings/LockTextTests.cs`, `…/Server/NewConversationRequestTests.cs`, `…/Jarvis/ConfirmMessageTests.cs`, `…/UiText/PureUiTextDumpTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

대화 실패 안내 — 관리 패널 홈(화면 이름은 받은 그대로, 옛 이름 없음):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Server/ChatTurnNoticesTests.cs` — `ChatTurnNoticesTests` 근처:

바꾸기 전:
```csharp
    /// <summary>채팅 턴 말풍선 문구(C1) — 전송 직후 "생각 중…"과 서버 error op의 사람 말 안내.</summary>
    public class ChatTurnNoticesTests
    {
```
바꾼 뒤:
```csharp
    /// <summary>
    /// 채팅 턴 말풍선 문구(C1) — 전송 직후 "생각 중…"과 서버 error op의 사람 말 안내. 어디를 보면 되는지는 관리 패널 홈의 서버 상태(스펙 2026-10-16
    /// character-app-ui §5-2 — 캐릭터 앱 C9, 옛 '모니터링 탭의 LLM 로그'는 이제 없는 이름).
    /// </summary>
    public class ChatTurnNoticesTests
    {
        /// <summary>관리 패널 홈 탭 이름(부르는 쪽이 Intro/Model/PanelScreens.Home으로 넘긴다 — 이 테스트 어셈블리는 Intro를 모른다).</summary>
        const string Home = "홈";

```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Server/ChatTurnNoticesTests.cs` — `ServerError_EmptyMessage_StillPointsToLog` 근처:

바꾸기 전:
```csharp
            var text = ChatTurnNotices.ServerError("LLM 서버가 아직 준비되지 않았습니다");
            StringAssert.StartsWith("답을 만들지 못했어요: LLM 서버가 아직 준비되지 않았습니다", text);
            StringAssert.Contains("모니터링 탭의 LLM 로그", text);
        }

        [Test]
        public void ServerError_EmptyMessage_StillPointsToLog()
        {
            foreach (var m in new[] { null, "", "   \n " })
            {
                var text = ChatTurnNotices.ServerError(m);
                StringAssert.StartsWith("답을 만들지 못했어요.", text);
                StringAssert.Contains("모니터링 탭의 LLM 로그", text);
                StringAssert.DoesNotContain(":", text.Split('\n')[0], "사유가 없으면 콜론을 붙이지 않는다");
```
바꾼 뒤:
```csharp
            var text = ChatTurnNotices.ServerError("LLM 서버가 아직 준비되지 않았습니다", Home);
            Assert.AreEqual("답을 만들지 못했어요: LLM 서버가 아직 준비되지 않았습니다\n관리 패널 홈에서 서버 상태를 확인해 주세요.", text);
        }

        [Test]
        public void ServerError_EmptyMessage_StillPointsToTheHomeTab()
        {
            foreach (var m in new[] { null, "", "   \n " })
            {
                var text = ChatTurnNotices.ServerError(m, Home);
                Assert.AreEqual("답을 만들지 못했어요. 관리 패널 홈에서 서버 상태를 확인해 주세요.", text);
                StringAssert.DoesNotContain(":", text.Split('\n')[0], "사유가 없으면 콜론을 붙이지 않는다");
            }
        }

        [Test]
        public void ServerError_NamesTheScreenItIsGiven_AndNoOldNames()
        {
            // 화면 이름은 부르는 쪽이 준 이름 그대로(관리 패널이 이름을 바꾸면 PanelScreens 한 곳만) — 옛 이름(모니터링 탭·LLM 로그)은 남지 않는다
            foreach (var m in new[] { "", "timeout" })
            {
                var text = ChatTurnNotices.ServerError(m, "Home");
                StringAssert.Contains("관리 패널 Home에서", text);
                foreach (var old in new[] { "모니터링", "LLM", "로그" })
                    StringAssert.DoesNotContain(old, text, "옛 이름: " + old);
```

내 목소리 카드 상태 둘(문장):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs` — «Assert.That(SoundMicText.Status(null, Mo»:

바꾸기 전:
```csharp
            Assert.That(SoundMicText.Status(null, Model, Downloads), Is.EqualTo("서버 연결 필요"));
```
바꾼 뒤:
```csharp
            Assert.That(SoundMicText.Status(null, Model, Downloads), Is.EqualTo("서버에 연결되면 등록 상태가 보여요."), "낱말이 아니라 문장(옛 '서버 연결 필요' — 캐릭터 앱 C9)");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs` — `Hints_NameTheControlPanelScreen` 근처:

바꾸기 전:
```csharp
        [Test]
        public void Hints_NameTheControlPanelScreen()
```
바꾼 뒤:
```csharp
        [Test]
        public void Canceled_IsASentenceWithWhatToDo()
        {
            // 진행 중인 등록·보정을 멈춘 뒤의 상태 줄(옛 "취소됨" — 낱말이었다, C4b 검토 후속 — 캐릭터 앱 C9)
            Assert.That(SoundMicText.Canceled, Is.EqualTo("멈췄어요. 다시 하려면 [등록]이나 [보정]을 눌러 주세요."));
            StringAssert.Contains("[" + SpeakerCardButtons.LabelEnroll + "]", SoundMicText.Canceled, "버튼 이름은 화면의 [등록] 그대로");
        }

        [Test]
        public void Hints_NameTheControlPanelScreen()
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs` — «SoundMicText.Enrolling, SoundMicText.Cal»:

바꾸기 전:
```csharp
                SoundMicText.Enrolling, SoundMicText.Calibrating, SoundMicText.EnrollDone(0.5f, false), SoundMicText.CalibrateDone(0.5f, 0.5f, false),
```
바꾼 뒤:
```csharp
                SoundMicText.Enrolling, SoundMicText.Canceled, SoundMicText.Calibrating, SoundMicText.EnrollDone(0.5f, false), SoundMicText.CalibrateDone(0.5f, 0.5f, false),
```

잠금 오류 셋(두 문장 — 할 일로 끝난다):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/LockTextTests.cs` — «// (한국어 — 번역은 문구 게이트). 기본 비밀번호 안내는 비밀번호 »:

바꾸기 전:
```csharp
// (한국어 — 번역은 문구 게이트). 기본 비밀번호 안내는 비밀번호 값 한 곳(LockPasswordHasher.DefaultPassword)을 넣는다.
```
바꾼 뒤:
```csharp
// (한국어 — 번역은 문구 게이트). 오류 셋은 할 일까지 말한다(C4cd 검토 후속 M6, 캐릭터 앱 C9). 기본 비밀번호 안내는 비밀번호 값 한 곳(LockPasswordHasher.DefaultPassword)을 넣는다.
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/LockTextTests.cs` — «Assert.That(LockText.EmptyField, Is.Equa»:

바꾸기 전:
```csharp
            Assert.That(LockText.EmptyField, Is.EqualTo("빈 칸이 있어요."));
            Assert.That(LockText.WrongPassword, Is.EqualTo("비밀번호가 맞지 않아요."));
            Assert.That(LockText.Mismatch, Is.EqualTo("새 비밀번호 두 칸이 서로 달라요."));
```
바꾼 뒤:
```csharp
            Assert.That(LockText.EmptyField, Is.EqualTo("빈 칸이 있어요. 세 칸을 모두 채워 주세요."));
            Assert.That(LockText.WrongPassword, Is.EqualTo("비밀번호가 맞지 않아요. 다시 넣어 주세요."));
            Assert.That(LockText.Mismatch, Is.EqualTo("새 비밀번호 두 칸이 서로 달라요. 같은 비밀번호를 넣어 주세요."));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/LockTextTests.cs` — `DefaultPasswordHint_TakesTheOneValue` 근처:

바꾸기 전:
```csharp
        [Test]
        public void DefaultPasswordHint_TakesTheOneValue()
```
바꾼 뒤:
```csharp
        [Test]
        public void Errors_SayWhatHappened_ThenWhatToDo()
        {
            // 공통 설계 §5-4 — 오류는 "무슨 일인지. 무엇을 하면 되는지."(C4cd 검토 후속 M6 — 전에는 무슨 일인지만 말했다)
            foreach (var error in new[] { LockText.EmptyField, LockText.WrongPassword, LockText.Mismatch })
            {
                var sentences = error.Split(new[] { ". " }, System.StringSplitOptions.None);
                Assert.That(sentences.Length, Is.EqualTo(2), "두 문장: " + error);
                StringAssert.EndsWith("주세요.", error, "할 일로 끝난다: " + error);
            }
        }

        [Test]
        public void DefaultPasswordHint_TakesTheOneValue()
```

새 대화 '연결 없음'(할 일까지):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Server/NewConversationRequestTests.cs` — `NotConnectedNotice_SaysWhatToDo` 근처:

바꾸기 전:
```csharp
            StringAssert.Contains("최신 버전", NewConversationRequest.Notice(NewConversationOutcome.TimedOut));
        }
```
바꾼 뒤:
```csharp
            StringAssert.Contains("최신 버전", NewConversationRequest.Notice(NewConversationOutcome.TimedOut));
        }

        [Test]
        public void NotConnectedNotice_SaysWhatToDo()
        {
            // 무슨 일 + 할 일(캐릭터 앱 C9 — C7·C8 검토 후속 M-12)
            Assert.That(NewConversationRequest.Notice(NewConversationOutcome.NotConnected),
                Is.EqualTo("서버에 연결되어 있지 않아 새 대화를 시작하지 못했어요. 서버에 연결된 뒤 다시 해 주세요."));
        }
```

자비스 확인 글의 조사:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/ConfirmMessageTests.cs` — `UnknownTool_FallsBackToNameAndArgs` 근처:

바꾸기 전:
```csharp
        }

        [Test]
        public void UnknownTool_FallsBackToNameAndArgs()
```
바꾼 뒤:
```csharp
        }

        /// <summary>단축키·키 이름은 사용자 값이라 받침을 알 수 없다 — 같은 파일의 다른 확인 글처럼 '을(를)'(C4cd 검토 후속, 캐릭터 앱 C9 — 전에는 "'alt+tab'를").</summary>
        [Test]
        public void HotkeyAndKey_UseTheParticleThatFitsAnyName()
        {
            var hotkey = JarvisDispatcher.BuildConfirmMessage("send_hotkey", A("keys", "alt+tab"));
            var toWindow = JarvisDispatcher.BuildConfirmMessage("send_hotkey", A("keys", "ctrl+s", "window", "메모장"));
            var key = JarvisDispatcher.BuildConfirmMessage("press_key", A("key", "enter"));
            StringAssert.Contains("'alt+tab'을(를)", hotkey);
            StringAssert.Contains("'ctrl+s'을(를)", toWindow);
            StringAssert.Contains("'메모장' 창에", toWindow);
            StringAssert.Contains("'enter'을(를)", key);
            foreach (var msg in new[] { hotkey, toWindow, key })
                StringAssert.DoesNotContain("'를", msg, "받침을 모르는 이름 뒤에 '를'만 붙이지 않는다");
        }

        [Test]
        public void UnknownTool_FallsBackToNameAndArgs()
```

순수 글 내보내기(스펙 §10-1 가 — 새 상태 줄과 화면 이름을 받는 실패 안내):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «Add("settings", SoundMicText.Enrolling);»:

바꾸기 전:
```csharp
            Add("settings", SoundMicText.Enrolling);
            Add("settings", SoundMicText.Calibrating);
```
바꾼 뒤:
```csharp
            Add("settings", SoundMicText.Enrolling);
            Add("settings", SoundMicText.Canceled);   // 등록·보정을 멈춘 뒤(옛 "취소됨" — 캐릭터 앱 C9)
            Add("settings", SoundMicText.Calibrating);
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «Add("chat", ChatTurnNotices.ServerError(»:

바꾸기 전:
```csharp
            Add("chat", ChatTurnNotices.ServerError(""));
            Add("chat", ChatTurnNotices.ServerError("model not loaded"));
```
바꾼 뒤:
```csharp
            Add("chat", ChatTurnNotices.ServerError("", PanelScreens.Home));   // 어디를 보면 되는지 — 관리 패널 홈의 서버 상태(캐릭터 앱 C9)
            Add("chat", ChatTurnNotices.ServerError("model not loaded", PanelScreens.Home));
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Jarvis.Tests.ConfirmMessageTests|OpenMascotAI.Server.Protocol.Tests.ChatTurnNoticesTests|OpenMascotAI.Server.Protocol.Tests.NewConversationRequestTests|OpenMascotAI.Settings.Tests.LockTextTests|OpenMascotAI.Settings.Tests.SoundMicTextTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c9_t1_red.xml", "-logFile", "$Proj\Logs\c9_t1_red.log")
Read-TestRun "$Proj\Logs\c9_t1_red.xml"
Show-CompileErrors "$Proj\Logs\c9_t1_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS1501`(`인수 2개를 사용하는 'ServerError' 메서드에 대한 오버로드가 없습니다.`)·`CS0117`(`'SoundMicText'에는 'Canceled'에 대한 정의가 포함되어 있지 않습니다.`). 첫 오류 묶음에서 멈추면 일부만 나온다 — 위 가운데 하나 이상이 나오고 다른 까닭의 오류가 없으면 된다.

- [ ] **Step 3: 구현**

대화 실패 안내와 부르는 곳(관리 패널 홈 이름을 넘긴다):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/ChatTurnNotices.cs` — «// EN: Speech-bubble copy for a chat tur»:

바꾸기 전:
```csharp
// EN: Speech-bubble copy for a chat turn (C1): the "thinking…" status shown right after sending (so the bubble's ✕ can cancel it)
//     and the human-readable wrapper for the server's error frame (one-line reason + where to look) with its display time. Pure.
```
바꾼 뒤:
```csharp
// 어디를 보면 되는지는 관리 패널 홈의 서버 상태다(스펙 2026-10-16 character-app-ui §5-2·§14-26, 캐릭터 앱 C9 — 옛 '모니터링 탭의 LLM 로그'는 이제 없는 이름이다:
// 모니터링 탭은 홈이 됐고 대화 모델 기록은 고급 '기록·진단'이다). 홈 이름은 부르는 쪽이 Intro/Model/PanelScreens.Home으로 넘긴다(이 어셈블리는 Intro를 모른다).
// EN: Speech-bubble copy for a chat turn (C1): the "thinking…" status shown right after sending (so the bubble's ✕ can cancel it)
//     and the human-readable wrapper for the server's error frame (one-line reason + where to look — the control panel's Home) with its
//     display time. Pure.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/ChatTurnNotices.cs` — `ServerError` 근처:

바꾸기 전:
```csharp
        /// 서버 error op 말풍선 — "답을 만들지 못했어요: {사유}" + 관리 패널 모니터링 탭의 LLM 로그 안내. 사유가 비면 사유 없이 같은 안내.
        /// </summary>
        public static string ServerError(string serverMessage)
        {
            var reason = Reason(serverMessage);
            return reason.Length == 0
                ? Loc.T("답을 만들지 못했어요. 관리 패널 모니터링 탭의 LLM 로그를 확인해 주세요.")
                : Loc.F("답을 만들지 못했어요: {0}\n관리 패널 모니터링 탭의 LLM 로그를 확인해 주세요.", reason);
```
바꾼 뒤:
```csharp
        /// 서버 error op 말풍선 — "답을 만들지 못했어요: {사유}" + 관리 패널 홈에서 서버 상태를 보라는 안내(스펙 §5-2). 사유가 비면 사유 없이 같은 안내.
        /// homeScreen = 관리 패널 홈 탭 이름(Intro/Model/PanelScreens.Home — 번역된 이름, 문구 게이트 ④가 관리 패널 번역과 대조한다).
        /// </summary>
        public static string ServerError(string serverMessage, string homeScreen)
        {
            var reason = Reason(serverMessage);
            return reason.Length == 0
                ? Loc.F("답을 만들지 못했어요. 관리 패널 {0}에서 서버 상태를 확인해 주세요.", homeScreen)
                : Loc.F("답을 만들지 못했어요: {0}\n관리 패널 {1}에서 서버 상태를 확인해 주세요.", reason, homeScreen);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Protocol.cs` — «string text = ChatTurnNotices.ServerErro»:

바꾸기 전:
```csharp
            string text = ChatTurnNotices.ServerError(message);
```
바꾼 뒤:
```csharp
            string text = ChatTurnNotices.ServerError(message, OpenMascotAI.Intro.PanelScreens.Home);   // 어디를 보면 되는지 — 관리 패널 홈의 서버 상태(캐릭터 앱 C9)
```

내 목소리 카드 상태 둘과 멈춘 뒤의 줄:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs` — `NotConnected` 근처:

바꾸기 전:
```csharp
        /// <summary>서버에 붙지 않았다(/asr/status 응답 없음).</summary>
        public static string NotConnected => Loc.T("서버 연결 필요");
```
바꾼 뒤:
```csharp
        /// <summary>서버에 붙지 않았다(/asr/status 응답 없음) — 문장으로(옛 "서버 연결 필요", C4b 검토 후속 — 캐릭터 앱 C9).</summary>
        public static string NotConnected => Loc.T("서버에 연결되면 등록 상태가 보여요.");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs` — `Enrolling` 근처:

바꾸기 전:
```csharp
        public static string Enrolling => Loc.T("등록하는 중이에요… 서버에 녹음을 보내고 있어요");
        /// <summary>보정 녹음을 서버가 재는 동안.</summary>
```
바꾼 뒤:
```csharp
        public static string Enrolling => Loc.T("등록하는 중이에요… 서버에 녹음을 보내고 있어요");
        /// <summary>진행 중인 등록·보정을 멈췄다([취소]·탭 옮기기·창 닫기) — 문장으로(옛 "취소됨", C4b 검토 후속 — 캐릭터 앱 C9).</summary>
        public static string Canceled => Loc.T("멈췄어요. 다시 하려면 [등록]이나 [보정]을 눌러 주세요.");
        /// <summary>보정 녹음을 서버가 재는 동안.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs` — `CancelFlow` 근처:

바꾸기 전:
```csharp
        /// <summary>진행 중인 등록·보정을 즉시 접는다(멱등). 설정창 닫기 직전·탭 전환에서 불린다.</summary>
        public void CancelFlow()
        {
            if (!_busy) return;
            EndBusy(Loc.T("취소됨"));
```
바꾼 뒤:
```csharp
        /// <summary>진행 중인 등록·보정을 즉시 접는다(멱등). 설정창 닫기 직전·탭 전환에서 불린다. 상태 줄은 문장으로(SoundMicText.Canceled — 옛 "취소됨", 캐릭터 앱 C9).</summary>
        public void CancelFlow()
        {
            if (!_busy) return;
            EndBusy(SoundMicText.Canceled);
```

받기 실패 두 줄·받기 취소의 할 일:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs` — `FailureLabel` 근처:

바꾸기 전:
```csharp
        /// 원문(handle.Error)은 DebugLog에 남는다.
        /// </summary>
        private static string FailureLabel(FileDownloadService.Handle handle)
        {
            switch (handle.Kind)
            {
                case Intro.DownloadFailureKind.Integrity: return Loc.T("받은 파일이 손상됐어요 — 다시 받아 주세요");
                case Intro.DownloadFailureKind.WriteDenied: return Loc.T("쓰기 권한이 없어 저장하지 못했어요");
                case Intro.DownloadFailureKind.DiskFull: return Loc.T("디스크 공간이 모자라요");
```
바꾼 뒤:
```csharp
        /// 원문(handle.Error)은 DebugLog에 남는다. 쓰기 권한·디스크 공간 두 줄에도 할 일을 붙였다(C4b 검토 후속 M8, 캐릭터 앱 C9 — 앱 폴더·사용자 폴더 둘 다
        /// 쓸 수 없을 때만 쓰기 권한 실패가 난다, Intro/VadModelLocation).
        /// </summary>
        private static string FailureLabel(FileDownloadService.Handle handle)
        {
            switch (handle.Kind)
            {
                case Intro.DownloadFailureKind.Integrity: return Loc.T("받은 파일이 손상됐어요 — 다시 받아 주세요");
                case Intro.DownloadFailureKind.WriteDenied: return Loc.T("저장할 권한이 없어요 — 폴더 권한을 확인해 주세요");
                case Intro.DownloadFailureKind.DiskFull: return Loc.T("디스크 공간이 모자라요 — 비운 뒤 다시 받아 주세요");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs` — «/// <summary>사용자 중지 — 요청 Abort·코루틴 정지 뒤 »:

바꾸기 전:
```csharp
        /// <summary>사용자 중지 — 요청 Abort·코루틴 정지 뒤 부분 파일을 지우고 UI를 "취소됨"으로 되돌린다.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>사용자 중지 — 요청 Abort·코루틴 정지 뒤 부분 파일을 지우고 UI를 "받기를 취소했어요"로 되돌린다.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs` — `CancelAndReset` 근처:

바꾸기 전:
```csharp
        /// <summary>취소 후 정리 — 받던 위치(앱 폴더 또는 사용자 폴더)의 부분 파일 삭제 + 진행 UI를 초기 상태로.</summary>
        private void CancelAndReset(string fullPath, DownloadUI ui)
        {
            if (!string.IsNullOrEmpty(fullPath)) FileDownloadService.SafeDeleteFile(fullPath);

            SafeSetProgress(ui, 0f, Loc.T("취소됨"), Loc.T("중단됨"));
```
바꾼 뒤:
```csharp
        /// <summary>취소 후 정리 — 받던 위치(앱 폴더 또는 사용자 폴더)의 부분 파일 삭제 + 진행 UI를 초기 상태로. 진행 칸 글은 낱말 둘("취소됨"·"중단됨") 대신
        /// 문장 하나(캐릭터 앱 C9 — 내 목소리 카드의 "취소됨"과 같은 손질).</summary>
        private void CancelAndReset(string fullPath, DownloadUI ui)
        {
            if (!string.IsNullOrEmpty(fullPath)) FileDownloadService.SafeDeleteFile(fullPath);

            SafeSetProgress(ui, 0f, "", Loc.T("받기를 취소했어요 — [받기]로 다시 받을 수 있어요"));
```

잠금 오류 셋·새 대화 '연결 없음'·자비스 확인 글의 조사:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/LockText.cs` — «// 문제와 '비밀번호를 잊었나요?'로 잠금이 풀리는 문제는 2단계(공통»:

바꾸기 전:
```csharp
// 문제와 '비밀번호를 잊었나요?'로 잠금이 풀리는 문제는 2단계(공통 §9 잠금 보안)라 문구만 다듬는다 — 동작은 그대로다.
// 쓰는 곳: GUI/Lock/LockController(·Recovery)·GUI/Bootstrap/UiRuntimeBootstrap.Tabs(기본 비밀번호 안내).
```
바꾼 뒤:
```csharp
// 문제와 '비밀번호를 잊었나요?'로 잠금이 풀리는 문제는 2단계(공통 §9 잠금 보안)라 문구만 다듬는다 — 동작은 그대로다.
// 오류 셋(빈 칸·맞지 않음·두 칸이 다름)은 무슨 일인지 + 할 일(공통 설계 §5-4 — C4cd 검토 후속 M6, 캐릭터 앱 C9).
// 쓰는 곳: GUI/Lock/LockController(·Recovery)·GUI/Bootstrap/UiRuntimeBootstrap.Tabs(기본 비밀번호 안내).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/LockText.cs` — `EmptyField` 근처:

바꾸기 전:
```csharp
        /// <summary>비밀번호 바꾸기 — 빈 칸이 있을 때(옛 "입력칸은 비어있으면 안됩니다.").</summary>
        public static string EmptyField => Loc.T("빈 칸이 있어요.");
        /// <summary>비밀번호가 맞지 않을 때 — 잠금 화면과 비밀번호 바꾸기가 같이 쓴다(옛 "비밀번호가 틀렸습니다.").</summary>
        public static string WrongPassword => Loc.T("비밀번호가 맞지 않아요.");
        /// <summary>비밀번호 바꾸기 — 새 비밀번호 두 칸이 다를 때(옛 "확인용 비밀번호가 일치하지 않습니다.").</summary>
        public static string Mismatch => Loc.T("새 비밀번호 두 칸이 서로 달라요.");
```
바꾼 뒤:
```csharp
        /// <summary>비밀번호 바꾸기 — 빈 칸이 있을 때(옛 "입력칸은 비어있으면 안됩니다." — 할 일까지, C4cd 검토 후속 M6).</summary>
        public static string EmptyField => Loc.T("빈 칸이 있어요. 세 칸을 모두 채워 주세요.");
        /// <summary>비밀번호가 맞지 않을 때 — 잠금 화면과 비밀번호 바꾸기가 같이 쓴다(옛 "비밀번호가 틀렸습니다." — 할 일까지, M6).</summary>
        public static string WrongPassword => Loc.T("비밀번호가 맞지 않아요. 다시 넣어 주세요.");
        /// <summary>비밀번호 바꾸기 — 새 비밀번호 두 칸이 다를 때(옛 "확인용 비밀번호가 일치하지 않습니다." — 할 일까지, M6).</summary>
        public static string Mismatch => Loc.T("새 비밀번호 두 칸이 서로 달라요. 같은 비밀번호를 넣어 주세요.");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/NewConversationRequest.cs` — «default:»:

바꾸기 전:
```csharp
                default:
                    return Loc.T("서버에 연결되어 있지 않아 새 대화를 시작하지 못했어요.");
```
바꾼 뒤:
```csharp
                default:   // 연결 없음 — 할 일까지(캐릭터 앱 C9 — C7·C8 검토 후속 M-12: 전에는 무슨 일만 말했다)
                    return Loc.T("서버에 연결되어 있지 않아 새 대화를 시작하지 못했어요. 서버에 연결된 뒤 다시 해 주세요.");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/JarvisDispatcher.cs` — «// C17(검토 최종 5) — window 인자가 있으면 어느 창에 보»:

바꾸기 전:
```csharp
                    // C17(검토 최종 5) — window 인자가 있으면 어느 창에 보내는지 함께 보인다.
                    var win = args.GetString("window");
                    return string.IsNullOrWhiteSpace(win)
                        ? Loc.F("단축키 '{0}'를 보낼까요?", args.GetString("keys"))
                        : Loc.F("'{0}' 창에 단축키 '{1}'를 보낼까요?", win, args.GetString("keys"));
                }
                case "press_key": return Loc.F("키 '{0}'를 누를까요?", args.GetString("key"));
```
바꾼 뒤:
```csharp
                    // C17(검토 최종 5) — window 인자가 있으면 어느 창에 보내는지 함께 보인다. 키 이름(alt+tab·enter…)은 받침을 알 수 없어 '을(를)'
                    // (같은 파일의 다른 확인 글과 같다 — C4cd 검토 후속, 캐릭터 앱 C9: 전에는 "'alt+tab'를"처럼 조사가 틀렸다).
                    var win = args.GetString("window");
                    return string.IsNullOrWhiteSpace(win)
                        ? Loc.F("단축키 '{0}'을(를) 보낼까요?", args.GetString("keys"))
                        : Loc.F("'{0}' 창에 단축키 '{1}'을(를) 보낼까요?", win, args.GetString("keys"));
                }
                case "press_key": return Loc.F("키 '{0}'을(를) 누를까요?", args.GetString("key"));
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Jarvis.Tests.ConfirmMessageTests|OpenMascotAI.Server.Protocol.Tests.ChatTurnNoticesTests|OpenMascotAI.Server.Protocol.Tests.NewConversationRequestTests|OpenMascotAI.Settings.Tests.LockTextTests|OpenMascotAI.Settings.Tests.SoundMicTextTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c9_t1.xml", "-logFile", "$Proj\Logs\c9_t1.log")
Read-TestRun "$Proj\Logs\c9_t1.xml"
Show-CompileErrors "$Proj\Logs\c9_t1.log"
```

Expected: `total=52 passed=52 failed=0`(ConfirmMessageTests 13 + ChatTurnNoticesTests 7 + NewConversationRequestTests 18 + LockTextTests 4 + SoundMicTextTests 9 + PureUiTextDumpTests 1), `error CS` 없음(소리·마이크 탭·서버 클라이언트까지 컴파일된다).

- [ ] **Step 5: 번역 표 — `sync` 한 번, 채움 하나, 게이트 `--prune`**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +14 −14 → 1102개`, `web: +0 −0 → 1702개`. 지운 것은 옛 글 열넷(대화 실패 안내 둘·"서버 연결 필요"·"쓰기 권한이 없어 저장하지 못했어요"·"디스크 공간이 모자라요"·"취소됨"·"중단됨"·잠금 오류 셋·새 대화 '연결 없음'·조사 셋), 더한 것은 아래 채움의 열넷. 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c9_t1_client.json`(영어 — 버튼 이름은 번역 표의 [Enroll]·[Calibrate]·[Download], 관리 패널 홈은 `{0}`에 들어가는 번역된 이름):

```json
{
  "답을 만들지 못했어요. 관리 패널 {0}에서 서버 상태를 확인해 주세요.": "Couldn't make a reply. Check the server status on the control panel {0}.",
  "답을 만들지 못했어요: {0}\n관리 패널 {1}에서 서버 상태를 확인해 주세요.": "Couldn't make a reply: {0}\nCheck the server status on the control panel {1}.",
  "빈 칸이 있어요. 세 칸을 모두 채워 주세요.": "Some fields are empty. Fill in all three.",
  "비밀번호가 맞지 않아요. 다시 넣어 주세요.": "Wrong password. Enter it again.",
  "새 비밀번호 두 칸이 서로 달라요. 같은 비밀번호를 넣어 주세요.": "The two new passwords don't match. Enter the same password in both.",
  "서버에 연결되면 등록 상태가 보여요.": "Your enrollment status shows once the server is connected.",
  "멈췄어요. 다시 하려면 [등록]이나 [보정]을 눌러 주세요.": "Stopped. To try again, press [Enroll] or [Calibrate].",
  "저장할 권한이 없어요 — 폴더 권한을 확인해 주세요": "No permission to save - check folder permissions",
  "디스크 공간이 모자라요 — 비운 뒤 다시 받아 주세요": "Not enough disk space - free some up and try again",
  "받기를 취소했어요 — [받기]로 다시 받을 수 있어요": "Download canceled - press [Download] to try again",
  "단축키 '{0}'을(를) 보낼까요?": "Send the shortcut '{0}'?",
  "'{0}' 창에 단축키 '{1}'을(를) 보낼까요?": "Send the shortcut '{1}' to the '{0}' window?",
  "키 '{0}'을(를) 누를까요?": "Press the key '{0}'?",
  "서버에 연결되어 있지 않아 새 대화를 시작하지 못했어요. 서버에 연결된 뒤 다시 해 주세요.": "Couldn't start a new conversation because the server isn't connected. Try again once the server is connected."
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c9_t1_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 14개 채움`, `[]`, `OK`; 첫 게이트는 종료 코드 1과 '고쳐짐' 열 줄 — 대화 실패 안내 두 글 × `banned|en|acronym`·`banned|en|g-server-names-en`·`banned|ko|acronym`·`banned|ko|g-monitoring-ko`·`old-name|ko|old-monitoring-tab`(요약 `위반 9건 · 기준치 14건 · 예외 5건 · 새 위반 0 · 고쳐짐 10`); `--prune` 뒤 `위반 9건 · 기준치 4건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`. 새 위반이 있으면 줄이지 말고 그 글을 고친다.

- [ ] **Step 6: 커밋**

커밋 메시지 `c9_t1_msg.txt`:

```text
fix(client): 대화 실패 안내는 '관리 패널 홈에서 서버 상태를 확인해 주세요.'(옛 '모니터링 탭의 LLM 로그' — 없는 이름, 화면 이름은 부르는 쪽이 PanelScreens.Home으로), 내 목소리 카드 상태 둘을 문장으로('서버에 연결되면 등록 상태가 보여요.'·멈춘 뒤 SoundMicText.Canceled — C4b 검토), 말 감지 파일 받기 실패 두 줄·받기 취소에 할 일(C4b 검토 후속 M8), 잠금 오류 셋 무슨 일 + 할 일(C4cd 검토 후속 M6), 새 대화 '연결 없음'에 할 일(C7·C8 검토 후속 M-12), 자비스 단축키·키 확인 글의 조사 "'{0}'을(를)", 번역 표 sync, 정적 게이트 기준치 14 → 4 — 스펙 2026-10-16 character-app-ui §5-2·§14-26, 캐릭터 앱 C9

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/ChatTurnNotices.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Protocol.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/LockText.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/NewConversationRequest.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/JarvisDispatcher.cs OpenMascotAI_Client/Assets/Tests/EditMode/Server/ChatTurnNoticesTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/LockTextTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Server/NewConversationRequestTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/ConfirmMessageTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -F "<스크래치>\c9_t1_msg.txt"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고). `client_copy_gate.json`이 CRLF로 다시 쓰였다는 경고가 나올 수 있다(작업 환경 — 괜찮다).

---
### Task 2: 번역 도구·용어 사전 — '감정분석'은 관리 패널 표에만(기준치 하나), keep 근거를 지금 자리로, 새 이름 아홉

정적 게이트 기준치 `banned|ko|g-emotion-ko||감정분석` 하나는 캐릭터 앱 번역 표에 남은 죽은 키다. 번역 도구(`scripts/i18n/i18n_scan.py`)의 `SERVER_TABLES`가 서버 파일 `OpenMascotAI_Server/Core/hardware/gpu_roles.py`의 GPU 용도 이름을 클라 표와 관리 패널 표 둘 다에 넣는데, 지금 캐릭터 앱은 서버 값을 쉬운 이름으로 바꿔 보인다(`Layout/GpuCardFormat.RoleName` — '감정분석'은 비교용 원문일 뿐, C4cd). 그 키는 관리 패널 표에만 넣는다(C4cd 검토 후속 M4 — 표는 비운다; 다시 두 표에 넣을 서버 파일이 생기면 거기 적는다). 테스트 하나를 더한다(scripts 테스트 277 passed, 3 skipped → 278 passed, 3 skipped).

함께: 허용 목록(`scripts/i18n/allowlist.txt`)의 keep 열하나의 근거 "매핑 창 진단 카드(1단계 영어화 범위 밖)"가 옛 자리다 — C8이 진단을 개발자 도구 '캐릭터' 카드로 옮겼다(개발자 글이라 번역하지 않는다). 근거 글만 바꾼다(keep 수 71 그대로). 용어 사전(`scripts/ui/terms.json`의 glossary — 사람이 보는 표, 검사 규칙 banned·allow는 그대로)에 이 설계의 새 이름 아홉(스펙 §10-3): 말 시작·끝 감지 파일·고급 설정 보기·바로 저장(옛 '즉시 적용')·소리·마이크·서버 연결·일반·목소리 끄기·먼저 말 걸기 쉬기·캐릭터 보이기.

**Files:**
- Modify: `scripts/i18n/i18n_scan.py`, `scripts/i18n/allowlist.txt`, `scripts/ui/terms.json`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구 `--prune`)
- Test: `scripts/i18n/test_i18n_scan.py`

- [ ] **Step 1: 실패하는 테스트 작성**

편집 `scripts/i18n/test_i18n_scan.py` — «assert not hasattr(s, "SERVER_UI_EXTRA_F»:

바꾸기 전:
```python
    assert not hasattr(s, "SERVER_UI_EXTRA_FILES")


# ── 평가 ────────────────────────────────────────────────────────────────────
def _rs(files, violations=None, code_paths=()):
    return s.RepoScan(files=files, violations=violations or {}, errors=[], code_paths=set(code_paths))
```
바꾼 뒤:
```python
    assert not hasattr(s, "SERVER_UI_EXTRA_FILES")


def test_gpu_role_names_go_to_the_web_table_only():
    # 캐릭터 앱은 서버의 GPU 용도 값('감정분석')을 Layout/GpuCardFormat.RoleName으로 쉬운 이름으로 바꿔 보인다 — 그 서버 키는 관리 패널 표에만
    # (캐릭터 앱 C9 — C4cd 검토 후속 M4: 클라 표에 죽은 키로 남아 정적 게이트 기준치를 지우지 못하게 했다)
    assert s.SERVER_TABLES.get("OpenMascotAI_Server/Core/hardware/gpu_roles.py", ("web",)) == ("web",)
    assert all("client" not in tables for tables in s.SERVER_TABLES.values()), "서버 파일의 키를 캐릭터 앱 표에 넣지 않는다"


# ── 평가 ────────────────────────────────────────────────────────────────────
def _rs(files, violations=None, code_paths=()):
    return s.RepoScan(files=files, violations=violations or {}, errors=[], code_paths=set(code_paths))
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY -m pytest scripts/i18n/test_i18n_scan.py -q -p no:cacheprovider -k gpu_role_names_go_to_the_web_table_only
```

Expected: `1 failed` — `AssertionError`(`('client', 'web') == ('web',)`).

- [ ] **Step 3: 구현**

번역 도구 — 서버 파일의 키는 관리 패널 표에만:

편집 `scripts/i18n/i18n_scan.py` — «# 서버 파일 → 키가 들어갈 표(기본 web). GPU 용도 이름은 클»:

바꾸기 전:
```python
# 서버 파일 → 키가 들어갈 표(기본 web). GPU 용도 이름은 클라 GPU 카드와 웹 모니터링 양쪽에 보인다.
SERVER_TABLES = {"OpenMascotAI_Server/Core/hardware/gpu_roles.py": ("client", "web")}
```
바꾼 뒤:
```python
# 서버 파일 → 키가 들어갈 표(기본 web). 비어 있다 — GPU 용도 이름(gpu_roles.py의 '감정분석')은 예전에 클라 GPU 카드도 표에서 번역했지만, 지금 캐릭터 앱은 서버 값을
# 쉬운 이름으로 바꿔 보이므로(Layout/GpuCardFormat.RoleName — '감정분석'은 비교용 원문일 뿐) 그 키는 관리 패널 표에만 넣는다(캐릭터 앱 C9 — C4cd 검토 후속 M4:
# 클라 표에 남은 죽은 키 '감정분석'이 정적 게이트 기준치 banned|ko|g-emotion-ko를 지우지 못하게 했다). 다시 두 표에 넣을 서버 파일이 생기면 여기에 적는다.
SERVER_TABLES: dict[str, tuple[str, ...]] = {}
```

허용 목록 keep 근거(지금 자리 — 개발자 도구 '캐릭터' 카드):

편집 `scripts/i18n/allowlist.txt` — «keep OpenMascotAI_Client/Assets/Scripts/»:

바꾸기 전:
```
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DAutoSet.cs   # 만들기·지우기 결과 요약 — 매핑 창 진단 카드(1단계 영어화 범위 밖, 스펙 §9)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DMotionCatalog.cs   # 파라미터 설명·생성 노트 — 매핑 창 진단 카드(1단계 영어화 범위 밖, 스펙 §9)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DParamResolver.cs   # 모델 파라미터 이름 매칭 토큰
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DSensitiveRegions.cs   # 자동 영역 진단 한 줄 — 매핑 창 진단 카드(1단계 영어화 범위 밖, 스펙 §9)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterAutoMapper.cs   # 파일 이름 매칭 키워드
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.Checklist.cs   # 체크리스트 변환 진단 — 매핑 창 진단 카드(1단계 영어화 범위 밖, 스펙 §9)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.Sensitive.cs   # 민감 부위·파츠 그룹 보충 진단 — 매핑 창 진단 카드(1단계 영어화 범위 밖, 스펙 §9)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.Wire.cs   # 파라미터 배선 진단(CharacterHost.SummaryKeys가 매칭) — 매핑 창 진단 카드(1단계 영어화 범위 밖, 스펙 §9)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterManifest.cs   # 매니페스트 검증 경고·읽기 오류 — 매핑 창 진단 카드(1단계 영어화 범위 밖, 스펙 §9)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/DefaultVrmaScan.cs   # 기본 모션 스캔 진단 — 매핑 창 진단 카드(1단계 영어화 범위 밖, 스펙 §9)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/VrmMotionSet.cs   # 모션 세트 로드 진단 — 매핑 창 진단 카드(1단계 영어화 범위 밖, 스펙 §9)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/VrmaClip.cs   # VRMA 로드 오류(모션 세트 진단으로 감) — 매핑 창 진단 카드(1단계 영어화 범위 밖, 스펙 §9)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/VrmDriver.cs   # 표정 키 진단 — 매핑 창 진단 카드(1단계 영어화 범위 밖, 스펙 §9)
```
바꾼 뒤:
```
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DAutoSet.cs   # 만들기·지우기 결과 요약 — 개발자 도구 '캐릭터' 카드 진단(개발자 글이라 번역하지 않는다 — 캐릭터 앱 C8)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DMotionCatalog.cs   # 파라미터 설명·생성 노트 — 개발자 도구 '캐릭터' 카드 진단(개발자 글이라 번역하지 않는다 — 캐릭터 앱 C8)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DParamResolver.cs   # 모델 파라미터 이름 매칭 토큰
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DSensitiveRegions.cs   # 자동 영역 진단 한 줄 — 개발자 도구 '캐릭터' 카드 진단(개발자 글이라 번역하지 않는다 — 캐릭터 앱 C8)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterAutoMapper.cs   # 파일 이름 매칭 키워드
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.Checklist.cs   # 체크리스트 변환 진단 — 개발자 도구 '캐릭터' 카드 진단(개발자 글이라 번역하지 않는다 — 캐릭터 앱 C8)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.Sensitive.cs   # 민감 부위·파츠 그룹 보충 진단 — 개발자 도구 '캐릭터' 카드 진단(개발자 글이라 번역하지 않는다 — 캐릭터 앱 C8)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.Wire.cs   # 파라미터 배선 진단(CharacterHost.SummaryKeys가 매칭) — 개발자 도구 '캐릭터' 카드 진단(개발자 글이라 번역하지 않는다 — 캐릭터 앱 C8)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterManifest.cs   # 매니페스트 검증 경고·읽기 오류 — 개발자 도구 '캐릭터' 카드 진단(개발자 글이라 번역하지 않는다 — 캐릭터 앱 C8)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/DefaultVrmaScan.cs   # 기본 모션 스캔 진단 — 개발자 도구 '캐릭터' 카드 진단(개발자 글이라 번역하지 않는다 — 캐릭터 앱 C8)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/VrmMotionSet.cs   # 모션 세트 로드 진단 — 개발자 도구 '캐릭터' 카드 진단(개발자 글이라 번역하지 않는다 — 캐릭터 앱 C8)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/VrmaClip.cs   # VRMA 로드 오류(모션 세트 진단으로 감) — 개발자 도구 '캐릭터' 카드 진단(개발자 글이라 번역하지 않는다 — 캐릭터 앱 C8)
keep OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/VrmDriver.cs   # 표정 키 진단 — 개발자 도구 '캐릭터' 카드 진단(개발자 글이라 번역하지 않는다 — 캐릭터 앱 C8)
```

용어 사전(사람용 glossary — 검사 규칙은 그대로):

편집 `scripts/ui/terms.json` — «{"ko": "말 시작·끝 감지", "en": "voice detecti»:

바꾸기 전:
```json
    {"ko": "말 시작·끝 감지", "en": "voice detection", "replaces_ko": ["VAD"], "replaces_en": ["VAD"]}
```
바꾼 뒤:
```json
    {"ko": "말 시작·끝 감지", "en": "voice detection", "replaces_ko": ["VAD"], "replaces_en": ["VAD"]},
    {"ko": "말 시작·끝 감지 파일", "en": "voice detection file", "replaces_ko": ["VAD 모델"], "replaces_en": ["VAD model"], "note": "캐릭터 앱 소리·마이크 탭 카드·시작 화면 받기 줄('말 감지 파일 받는 중')"},
    {"ko": "고급 설정 보기", "en": "Show advanced", "replaces_ko": [], "replaces_en": [], "note": "캐릭터 앱 설정 창 메뉴 맨 아래 스위치(관리 패널과 같은 이름)"},
    {"ko": "바로 저장", "en": "Saves instantly", "replaces_ko": ["즉시 적용"], "replaces_en": ["Applies instantly"], "note": "[확인] 없이 그 자리에서 저장되는 예외의 표시"},
    {"ko": "소리·마이크", "en": "Sound & mic", "replaces_ko": ["음성 탭", "사운드 탭"], "replaces_en": ["Voice tab", "Sound tab"]},
    {"ko": "서버 연결", "en": "Server connection", "replaces_ko": ["서버 탭"], "replaces_en": ["Server tab"]},
    {"ko": "일반", "en": "General", "replaces_ko": ["기타 탭"], "replaces_en": ["Etc tab"]},
    {"ko": "목소리 끄기", "en": "Mute voice", "replaces_ko": ["조용한 모드"], "replaces_en": ["Quiet mode"]},
    {"ko": "먼저 말 걸기 쉬기", "en": "Pause talking first", "replaces_ko": ["30분 조용히", "1시간 조용히"], "replaces_en": ["Quiet for 30 min", "Quiet for 1 hour"], "note": "트레이 '먼저 말 걸기 30분 쉬기'·'먼저 말 걸기 1시간 쉬기'"},
    {"ko": "캐릭터 보이기", "en": "Show character", "replaces_ko": ["마스코트 표시"], "replaces_en": ["Show mascot"]}
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
& $PY -m pytest scripts/i18n/test_i18n_scan.py -q -p no:cacheprovider
```

Expected: `37 passed`(번역 도구 테스트 파일 — 새 테스트 하나 포함). 스크립트 테스트 전체는 Step 5의 `sync`·`--prune` 뒤에 돈다 — 그 전에는 저장소를 보는 게이트 테스트 둘(`test_i18n_gate.py::test_no_stale_entries[client]` — 번역 표에 남은 '감정분석', `test_check_client_copy.py::test_repository_matches_the_baseline` — 기준치에 남은 '감정분석')이 빨갛다(계획 확인).

- [ ] **Step 5: 번역 표 — `sync` 한 번, 게이트 `--prune`**

```powershell
& $PY scripts/i18n/i18n_scan.py sync
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: `client: +0 −1 → 1101개`(지운 것은 '감정분석' 하나 — 관리 패널 표에는 남는다), `web: +0 −0 → 1702개`, `[]`, `OK`(`pending 0개 · keep 71개`); 첫 게이트는 종료 코드 1과 '고쳐짐' 한 줄 `banned|ko|g-emotion-ko||감정분석`(요약 `위반 8건 · 기준치 4건 · 예외 5건 · 새 위반 0 · 고쳐짐 1`); `--prune` 뒤 `위반 8건 · 기준치 3건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`; 스크립트 테스트 전체 `278 passed, 3 skipped`(준비 Step 5에서 적은 `P passed`에 하나 더 — 건너뜀 수는 그대로). 남은 기준치 셋은 시작 화면 씬의 'VAD 모델 내려받는 중'(두 줄)과 옛 안내 팝업 머리 '가이드'다 — Task 3이 베이크로 고친다.

- [ ] **Step 6: 커밋**

커밋 메시지 `c9_t2_msg.txt`:

```text
fix(i18n): 서버 GPU 용도 이름('감정분석')은 관리 패널 번역 표에만(SERVER_TABLES 비움 — 캐릭터 앱은 Layout/GpuCardFormat.RoleName으로 쉬운 이름을 보인다, C4cd 검토 후속 M4), 허용 목록 keep 근거를 지금 자리(개발자 도구 '캐릭터' 카드 진단 — C8)로, 용어 사전 glossary에 새 이름 아홉(말 시작·끝 감지 파일·고급 설정 보기·바로 저장·소리·마이크·서버 연결·일반·목소리 끄기·먼저 말 걸기 쉬기·캐릭터 보이기 — 검사 규칙은 그대로), 번역 표 sync, 정적 게이트 기준치 4 → 3 — 스펙 2026-10-16 character-app-ui §10-3, 캐릭터 앱 C9

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

```bash
git add scripts/i18n/i18n_scan.py scripts/i18n/test_i18n_scan.py scripts/i18n/allowlist.txt scripts/ui/terms.json OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -F "<스크래치>\c9_t2_msg.txt"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---
### Task 3: 씬 글자 표와 베이크 — 시작 화면 씬의 자리 글 셋('VAD 모델 내려받는 중' — 기준치 둘), 옛 안내 팝업 머리 둘('가이드' — 기준치 하나), 설정 창 닫기 확인 카드 머리, 말 감지 파일 카드 동의 줄(예외 둘), 다시 배정 확인의 '되돌릴 수 없어요'

남은 기준치 셋과 예외 둘이 모두 씬 글이다. 씬은 손으로 고치지 않는다 — 글자 표를 고치고 스크래치 사본에서 `SettingsLayoutBaker.Bake → SettingTabOrderBaker.Bake`로 한 번 굽는다.
- **시작 화면 씬(`Assets/Scenes/IntroScene.unity`)의 자리 글 셋** — 런타임(`Intro/IntroView`)이 보일 때마다 덮어쓰는 글이지만 씬의 옛 글이 번역 표와 문구 게이트에 남았다('VAD 모델 내려받는 중' — 금지어 약어, '재시도'·'그래도 시작' — 스펙 §5-2의 옛 이름). 런타임과 같은 글로(새 표 `SettingsLayoutSpec.IntroTexts`, 상수 `IntroDownloadLabel`·`IntroRetryLabel`·`IntroContinueLabel` — 같은 번역 키, `UiText/SceneTextSourcesTests`가 런타임 글과 맞춘다). `SettingsLayoutBaker`가 메인 씬을 저장한 뒤 시작 화면 씬을 더해 열어(Additive) 글만 바꾼다(`ApplyIntroTexts` — 옛 글도 새 글도 아니면 예외, 멱등). 시작 화면 씬을 통째로 다시 만드는 옛 `IntroSceneBaker`는 돌리지 않는다.
- **쓰지 않는 옛 안내 팝업 머리 둘**('가이드'·'About me' — `Dimmers/InstructionDimmer`·`InstructionAboutMe`) — 트레이·설정 창의 '도움말'·'정보'는 설정 창 탭을 연다(여는 곳이 없다). 팝업을 지우려면 옛 베이커가 필요해 머리만 탭 이름으로(이 계획에서 정한 것).
- **설정 창 '저장하지 않고 닫을까요?' 카드 머리** '알림' → '설정 창 닫기'(새 상수 `CloseCardTitle` — 그 카드를 복제한 '언어 바꾸기' 카드처럼 하려던 일; 옛 `SettingsSaveUiBaker`(재실행 금지)가 대조하는 상수 `AlertHead`도 같은 글로).
- **말 시작·끝 감지 파일 카드 동의 줄** — 링크 태그·주소·#0000EE가 든 글 통째가 번역 키라 'onnx'가 문구 게이트 예외 둘(`engine-names` 한국어·영어)로 남았고, 링크 색 #0000EE가 어두운 카드에서 흐렸다(C4b 검토). 씬은 보이는 글만(`VadAgreeLabel` — 받기 프리팹의 기본 글과 같다), 링크·강조색 밑줄은 런타임(`GUI/SettingsUi/VadCardView`가 설치 때 `Settings/SoundMicText.AgreeLink(보이는 글, UiTheme.Accent)`로 감싼다 — 주소는 상수 `VadTermsUrl`, `TMPLinkManager`가 그 주소를 연다).
- **표정·모션 창 [폴더 파일로 다시 배정] 확인 글**에 '되돌릴 수 없어요'(스펙 §5-4 — C7·C8 검토 후속 M-12; 런타임은 씬 글을 읽어 그 카드에 쓴다 — 비교용 원문은 C8이 구운 글). 확인 카드의 줄 높이는 C8이 글을 따르게 했다 — 무인 미리보기 이름은 더하지 않고 사용자 점검표로 본다(이 계획에서 정한 것).

**Files:**
- Modify: `…/Settings/SettingsLayoutSpec.cs`, `…/Settings/SoundMicText.cs`, `…/GUI/SettingsUi/VadCardView.cs`, `…/Editor/SettingsLayoutBaker.cs`, `…/Editor/SettingsSaveUiBaker.cs`(대조 상수만 — 돌리지 않는다), `OpenMascotAI_Client/Assets/Scenes/MainScene.unity`·`IntroScene.unity`(베이크), `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구 `--prune`)
- Test: `…/Settings/SettingsLayoutSpecTests.cs`, `…/Settings/SoundMicTextTests.cs`, `…/UiText/SceneTextSourcesTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

글자 표 — 옛 안내 팝업 머리·닫기 확인 카드 머리·동의 줄(보이는 글만)·시작 화면 씬 표, 그리고 베이크 뒤 두 씬에 새 글이 있고 옛 글이 없는지:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — «Assert.That(SettingsLayoutSpec.SceneText»:

바꾸기 전:
```csharp
            Assert.That(SettingsLayoutSpec.SceneTexts.Count, Is.EqualTo(5 + 30 + 8 + 32 + 17 + 3 + 10),
                "배지 5 + 캐릭터·그래픽 30 + 소리·마이크·자비스 8 + 서버 연결·일반·잠금과 옛 팝업 둘 32(C4c) + 업데이트·정보·개발자 도구 17(C4d)"
                + " + 방해 금지 안내·대화 기록 지우기 확인·옛 새 대화 카드 3(C7) + 표정·모션 창 10(C8)");
```
바꾼 뒤:
```csharp
            Assert.That(SettingsLayoutSpec.SceneTexts.Count, Is.EqualTo(5 + 30 + 8 + 32 + 17 + 3 + 10 + 3),
                "배지 5 + 캐릭터·그래픽 30 + 소리·마이크·자비스 8 + 서버 연결·일반·잠금과 옛 팝업 둘 32(C4c) + 업데이트·정보·개발자 도구 17(C4d)"
                + " + 방해 금지 안내·대화 기록 지우기 확인·옛 새 대화 카드 3(C7) + 표정·모션 창 10(C8) + 쓰지 않는 옛 안내 팝업 머리 2·설정 창 닫기 확인 카드 머리 1(C9)");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — «// 동의 줄은 링크 태그와 주소를 그대로 두고 보이는 글만 바꾼다(TM»:

바꾸기 전:
```csharp
            // 동의 줄은 링크 태그와 주소를 그대로 두고 보이는 글만 바꾼다(TMPLinkManager가 그 주소를 연다)
            var agree = c4b.Single(t => t.Path.EndsWith("DownLoadAgreeText"));
            Assert.That(agree.To, Does.StartWith("<link=\"https://huggingface.co/deepghs/silero-vad-onnx\">").And.Contains("사용 조건에 동의해요").And.EndsWith("</link>"));
            Assert.That(agree.From, Does.StartWith("<link=\"https://huggingface.co/deepghs/silero-vad-onnx\">"), "옛 글과 같은 주소");
```
바꾼 뒤:
```csharp
            // 동의 줄은 보이는 글만 씬에 둔다 — 링크(주소·강조색 밑줄)는 런타임(VadCardView — SoundMicText.AgreeLink)이 감싼다(캐릭터 앱 C9: 옛 글은 주소와 #0000EE가 든
            // 링크 통째가 번역 키라 'onnx'가 문구 게이트 예외로 남았다). 옛 글은 C4b가 구운 링크 글
            var agree = c4b.Single(t => t.Path.EndsWith("DownLoadAgreeText"));
            Assert.That(agree.To, Is.EqualTo(SettingsLayoutSpec.VadAgreeLabel).And.EqualTo("사용 조건에 동의해요"));
            Assert.That(agree.From, Does.StartWith("<link=\"https://huggingface.co/deepghs/silero-vad-onnx\">").And.Contains("사용 조건에 동의해요"), "옛 글 = C4b가 구운 링크 글");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — «// 옛 탭 이름·배지·창 제목 — 씬에서 그 글자만 쓰던 곳(나브 라벨»:

바꾸기 전:
```csharp
            // 옛 탭 이름·배지·창 제목 — 씬에서 그 글자만 쓰던 곳(나브 라벨·배지·제목)이 모두 바뀌었다(정확히 같은 글만 본다 — '가이드'·'About me'·'로그'는
            // 다른 곳(옛 팝업 머리·개발자 도구 카드)에도 있어 여기서 보지 않는다)
```
바꾼 뒤:
```csharp
            // 옛 탭 이름·배지·창 제목 — 씬에서 그 글자만 쓰던 곳(나브 라벨·배지·제목)이 모두 바뀌었다(정확히 같은 글만 본다 — '로그'는 다른 곳(개발자 도구
            // 카드)에도 있어 여기서 보지 않는다. 옛 팝업 머리에 남았던 '가이드'·'About me'는 캐릭터 앱 C9가 바꿨다 — Scenes_CarryTheC9Texts_AndNoOldOnes가 본다)
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — `SceneTexts_OldGuidePopupHeads_TakeTheTabNames` 근처:

바꾸기 전:
```csharp
        }

        // ── 프리팹 글자(캐릭터 앱 C3 — C1 검토 후속 I1) ──────────────────────────
        [Test]
```
바꾼 뒤:
```csharp
        }

        // ── 옛 안내 팝업 머리·받기 동의 줄·시작 화면 씬(캐릭터 앱 C9 — 스펙 2026-10-16 §5-2·§11의 9) ──────────────────────────
        [Test]
        public void SceneTexts_OldGuidePopupHeads_TakeTheTabNames()
        {
            // 쓰지 않는 옛 안내 팝업 둘(트레이·설정 창의 '도움말'·'정보'는 설정 창 탭을 연다) — 머리만 지금 탭 이름으로('가이드'는 문구 게이트의 옛 이름이었다)
            var heads = SettingsLayoutSpec.SceneTexts.Where(t => t.Path.StartsWith("Dimmers/Instruction")).ToList();
            Assert.That(heads.Select(t => (t.Path, t.From, t.To)), Is.EqualTo(new[]
            {
                ("Dimmers/InstructionDimmer/Alert/Head/Text (TMP)", "가이드", SettingsLayoutSpec.TabHelp),
                ("Dimmers/InstructionAboutMe/Alert/Head/Text (TMP)", "About me", SettingsLayoutSpec.TabAbout),
            }));
        }

        [Test]
        public void SceneTexts_CloseCardHead_SaysWhatYouWereDoing()
        {
            // 설정 창 '저장하지 않고 닫을까요?' 카드 머리 — 옛 '알림' 대신 하려던 일(그 카드를 복제한 '언어 바꾸기' 카드와 같은 꼴, 캐릭터 앱 C9)
            var head = SettingsLayoutSpec.SceneTexts.Single(t => t.Path == "SettingPanel/UnsavedCloseAlert/Alert/Head/Text (TMP)");
            Assert.That((head.From, head.To), Is.EqualTo(("알림", "설정 창 닫기")));
            Assert.That(head.To, Is.EqualTo(SettingsLayoutSpec.CloseCardTitle));
        }

        [Test]
        public void IntroTexts_UseTheRuntimeWords_AndNoOldNames()
        {
            // 시작 화면 씬의 자리 글 셋 — 런타임이 쓰는 글과 같게(UiText/SceneTextSourcesTests가 맞춘다), 옛 이름·약어 없이(스펙 §5-2)
            var intro = SettingsLayoutSpec.IntroTexts;
            Assert.That(intro.Select(t => t.Path), Is.EqualTo(new[]
                { "IntroRoot/DownloadLabel", "IntroRoot/ButtonRow/RetryButton/Label", "IntroRoot/ButtonRow/ContinueButton/Label" }));
            Assert.That(intro.Select(t => t.From), Is.EqualTo(new[] { "VAD 모델 내려받는 중", "재시도", "그래도 시작" }));
            foreach (var (path, _, to) in intro)
                foreach (var old in new[] { "VAD", "모델", "내려받", "재시도", "그래도" })
                    StringAssert.DoesNotContain(old, to, path);
        }

        [Test]
        public void Scenes_CarryTheC9Texts_AndNoOldOnes()
        {
            // SettingsLayoutBaker가 굽는다 — 메인 씬의 옛 안내 팝업 머리 둘·설정 창 닫기 확인 카드 머리·동의 줄(보이는 글만)·표정·모션 창 다시 배정 확인 글
            // ('되돌릴 수 없어요' — 스펙 §5-4, C7·C8 검토 후속 M-12), 시작 화면 씬의 자리 글 셋
            StringAssert.EndsWith("되돌릴 수 없어요.", SettingsLayoutSpec.MappingRemapConfirm);
            var main = AllSceneStrings();
            foreach (var t in new[] { SettingsLayoutSpec.TabHelp, SettingsLayoutSpec.TabAbout, SettingsLayoutSpec.CloseCardTitle, SettingsLayoutSpec.VadAgreeLabel, SettingsLayoutSpec.MappingRemapConfirm })
                Assert.That(main, Has.Member(t), "메인 씬에 없는 글 — SettingsLayoutBaker → SettingTabOrderBaker 실행: " + t);
            var leftMain = main.Where(t => t == "가이드" || t == "About me" || t.Contains("silero-vad-onnx")
                                           || t == "폴더의 표정·모션 파일을 이름에 맞춰 다시 배정할까요? 지금 직접 고른 연결은 모두 처음으로 돌아가요.").ToArray();
            Assert.That(leftMain, Is.Empty, "옛 글이 메인 씬에 남아 있다: " + string.Join(", ", leftMain));
            var intro = AssetTexts(Path.Combine("Scenes", "IntroScene.unity"));
            foreach (var (path, from, to) in SettingsLayoutSpec.IntroTexts)
            {
                Assert.That(intro, Has.Member(to), "시작 화면 씬에 없는 글 — SettingsLayoutBaker 실행: " + path);
                Assert.That(intro, Has.No.Member(from), "옛 글이 시작 화면 씬에 남아 있다: " + path);
            }
        }

        // ── 프리팹 글자(캐릭터 앱 C3 — C1 검토 후속 I1) ──────────────────────────
        [Test]
```

동의 링크(주소·색은 번역 키 밖):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs` — `Hints_NameTheControlPanelScreen` 근처:

바꾸기 전:
```csharp
        [Test]
        public void Hints_NameTheControlPanelScreen()
```
바꾼 뒤:
```csharp
        [Test]
        public void AgreeLink_WrapsTheVisibleLabel_AddressAndColorStayOutOfTheKey()
        {
            // 받기 줄의 동의 글(캐릭터 앱 C9) — 번역 키는 보이는 글뿐(SettingsLayoutSpec.VadAgreeLabel), 주소·색은 런타임이 감싼다(TMPLinkManager가 그 주소를 연다)
            var link = SoundMicText.AgreeLink(SettingsLayoutSpec.VadAgreeLabel, "7C5CFF");
            Assert.That(link, Is.EqualTo("<link=\"https://huggingface.co/deepghs/silero-vad-onnx\"><color=#7C5CFF><u>사용 조건에 동의해요</u></color></link>"));
            Assert.That(SettingsLayoutSpec.VadAgreeLabel, Does.Not.Contain("<").And.Not.Contain("onnx"), "번역 키에 태그·주소가 없다(옛 키는 'onnx'로 문구 게이트 예외였다)");
            StringAssert.Contains(SoundMicText.VadTermsUrl, link);
            StringAssert.DoesNotContain("0000EE", link, "어두운 카드에서 흐리던 옛 파랑");
        }

        [Test]
        public void Hints_NameTheControlPanelScreen()
```

시작 화면 씬 표의 새 글 = 런타임이 쓰는 글:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/SceneTextSourcesTests.cs` — «// 같은 원문이어야 한다(캐릭터 앱 C7 — 대화 기록 [전체 삭제] »:

바꾸기 전:
```csharp
// 같은 원문이어야 한다(캐릭터 앱 C7 — 대화 기록 [전체 삭제] 확인·쓰지 않는 옛 새 대화 카드).
// EN: The baked placeholder text and the runtime text written over it must be the same source string (the scene table cannot
//     reference the other pure assemblies, so both keep the literal and this test pins them together).
// ──────────────────────────────────────────────────────────────────────────────
```
바꾼 뒤:
```csharp
// 같은 원문이어야 한다(캐릭터 앱 C7 — 대화 기록 [전체 삭제] 확인·쓰지 않는 옛 새 대화 카드). 시작 화면 씬의 자리 글(SettingsLayoutSpec.IntroTexts — 캐릭터 앱 C9)도
// 그 자리에 런타임(Intro/IntroView)이 쓰는 글과 같은 원문이다.
// EN: The baked placeholder text and the runtime text written over it must be the same source string (the scene table cannot
//     reference the other pure assemblies, so both keep the literal and this test pins them together).
// ──────────────────────────────────────────────────────────────────────────────
using System.Linq;
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/SceneTextSourcesTests.cs` — `PanelScreenNames_InTheAccessCodeHint_FollowPanelScreens` 근처:

바꾸기 전:
```csharp
        [Test]
        public void PanelScreenNames_InTheAccessCodeHint_FollowPanelScreens()
```
바꾼 뒤:
```csharp
        [Test]
        public void IntroScenePlaceholders_MatchTheRuntimeText()
        {
            // 시작 화면 씬의 자리 글(캐릭터 앱 C9) — Intro/IntroView가 보일 때마다 다시 쓰는 글과 같은 원문(옛 'VAD 모델 내려받는 중'·'재시도'·'그래도 시작')
            Assert.That(SettingsLayoutSpec.IntroDownloadLabel, Is.EqualTo(IntroFlowModel.VadDownloadLabel), "받기 줄 왼쪽 글 — IntroView.ShowDownload");
            Assert.That(SettingsLayoutSpec.IntroRetryLabel, Is.EqualTo(IntroFlowModel.RetryLabel), "[다시 시도] — IntroView.SetRetryLabel");
            Assert.That(SettingsLayoutSpec.IntroContinueLabel, Is.EqualTo(IntroFlowModel.ContinueLabel(IntroFailure.Server)), "[서버 없이 시작] — IntroView.SetContinueLabel");
            Assert.That(SettingsLayoutSpec.IntroTexts.Select(t => t.To),
                Is.EqualTo(new[] { SettingsLayoutSpec.IntroDownloadLabel, SettingsLayoutSpec.IntroRetryLabel, SettingsLayoutSpec.IntroContinueLabel }));
        }

        [Test]
        public void PanelScreenNames_InTheAccessCodeHint_FollowPanelScreens()
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Settings.Tests.SoundMicTextTests|OpenMascotAI.UiText.Tests.SceneTextSourcesTests", "-testResults", "$Proj\Logs\c9_t3_red.xml", "-logFile", "$Proj\Logs\c9_t3_red.log")
Read-TestRun "$Proj\Logs\c9_t3_red.xml"
Show-CompileErrors "$Proj\Logs\c9_t3_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0117`(`'SettingsLayoutSpec'에는 'IntroTexts'에 대한 정의가 포함되어 있지 않습니다.`·`…'CloseCardTitle'…`·`'SoundMicText'에는 'AgreeLink'…`·`…'VadTermsUrl'…`·`'SettingsLayoutSpec'에는 'IntroDownloadLabel'…`); 시작 화면 표를 도는 줄의 `CS8130`(`암시적으로 형식화된 분해 변수 'path'의 형식을 유추할 수 없습니다.`)·`CS8183`은 같은 까닭(없는 `IntroTexts`)에서 따라 나온다. 첫 오류 묶음에서 멈추면 일부만 나온다 — 위 가운데 하나 이상이 나오고 다른 까닭의 오류가 없으면 된다.

- [ ] **Step 3: 구현**

글자 표(메인 씬 다섯 자리 — 동의 줄·옛 팝업 머리 둘·닫기 카드 머리·다시 배정 확인, 시작 화면 씬 표 `IntroTexts`):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «// 방해 금지 안내·대화 기록 지우기 확인·쓰지 않는 옛 새 대화 카드»:

바꾸기 전:
```csharp
// 방해 금지 안내·대화 기록 지우기 확인·쓰지 않는 옛 새 대화 카드 본문·표정·모션 창 카드 머리·버튼·안내·부위 줄 프리팹 빈칸 안내)도 여기 둔다.
```
바꾼 뒤:
```csharp
// 방해 금지 안내·대화 기록 지우기 확인·쓰지 않는 옛 새 대화 카드 본문·표정·모션 창 카드 머리·버튼·안내·부위 줄 프리팹 빈칸 안내)도 여기 둔다. 캐릭터 앱 C9는 쓰지 않는
// 옛 안내 팝업 머리 둘('가이드'·'About me')·설정 창 닫기 확인 카드 머리('알림')·말 시작·끝 감지 파일 카드의 동의 줄(보이는 글만 — 링크는 런타임)과 시작 화면 씬
// (IntroScene)의 자리 글 셋(IntroTexts — 이 베이커가 굽는 두 번째 씬)을 더했다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `VadAgreeLinkText` 근처:

바꾸기 전:
```csharp
        /// <summary>사용 조건 동의 줄 — 링크(TMP link 태그, 주소는 그대로)의 보이는 글만 해요체로.</summary>
        public const string VadAgreeLinkText = "<link=\"https://huggingface.co/deepghs/silero-vad-onnx\"><color=#0000EE><u>사용 조건에 동의해요</u></color></link>";   // loc-key
        /// <summary>받기 프리팹(DownLoad)의 동의 줄 기본 글 — 씬의 인스턴스는 링크 글(VadAgreeLinkText)로 덮어쓴다.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 사용 조건 동의 줄의 보이는 글 — 받기 프리팹(DownLoad)의 기본 글이자 씬 인스턴스의 글(번역 키). 링크(TMP link 태그·주소·강조색 밑줄)는 런타임이 감싼다
        /// (GUI/SettingsUi/VadCardView — Settings/SoundMicText.AgreeLink, 캐릭터 앱 C9: 주소가 번역 키 안에 있어 'onnx'가 문구 게이트 예외로 남았고, 링크 색 #0000EE가
        /// 어두운 카드에서 흐렸다 — C4b 검토 후속).
        /// </summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `MappingRemapConfirm` 근처:

바꾸기 전:
```csharp
        public const string MappingRemapConfirm = "폴더의 표정·모션 파일을 이름에 맞춰 다시 배정할까요? 지금 직접 고른 연결은 모두 처음으로 돌아가요.";   // loc-key
```
바꾼 뒤:
```csharp
        public const string MappingRemapConfirm = "폴더의 표정·모션 파일을 이름에 맞춰 다시 배정할까요? 지금 직접 고른 연결은 모두 처음으로 돌아가고 되돌릴 수 없어요.";   // loc-key
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «/// (창 새 이름), C8은 표정·모션 창의 카드 머리·버튼·안내·확»:

바꾸기 전:
```csharp
        /// (창 새 이름), C8은 표정·모션 창의 카드 머리·버튼·안내·확인 카드 글(스펙 §7).
```
바꾼 뒤:
```csharp
        /// (창 새 이름), C8은 표정·모션 창의 카드 머리·버튼·안내·확인 카드 글(스펙 §7). C9는 말 시작·끝 감지 파일 카드의 동의 줄을 보이는 글만으로(링크는 런타임 —
        /// VadAgreeLabel), 쓰지 않는 옛 안내 팝업 머리 둘('가이드'·'About me' → 탭 이름 '도움말'·'정보')과 설정 창 닫기 확인 카드 머리('알림' → '설정 창 닫기').
        /// 표정·모션 창 [폴더 파일로 다시 배정] 확인 글에 '되돌릴 수 없어요'(스펙 §5-4 — C7·C8 검토 후속 M-12). 시작 화면 씬의 글은 아래 IntroTexts.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «(PagePath("Voice", "VadCard/VadDownLoad/»:

바꾸기 전:
```csharp
            (PagePath("Voice", "VadCard/VadDownLoad/DownLoadAgree/DownLoadAgreeText"), OldVadAgreeLinkText, VadAgreeLinkText),
```
바꾼 뒤:
```csharp
            (PagePath("Voice", "VadCard/VadDownLoad/DownLoadAgree/DownLoadAgreeText"), OldVadAgreeLinkText, VadAgreeLabel),   // 보이는 글만 — 링크는 런타임(캐릭터 앱 C9)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `OldEmotionImageHint` 근처:

바꾸기 전:
```csharp
        };

        /// <summary>옛 감정 이미지 안내 글(비교용 원문 — 합니다체).</summary>
        const string OldEmotionImageHint = "말풍선과 채팅 로그 프로필에 함께 쓰입니다. PNG/JPG, 투명 배경 권장. 비어 있으면 기본 이미지.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 말 시작·끝 감지 파일 안내(비교용 원문 — 합니다체·금지어).</summary>
        const string OldVadAnnounce = "VAD 모델이 존재하지 않습니다.\n다운로드를 진행 할 수 있습니다.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 사용 조건 동의 줄(비교용 원문 — 합니다체, 씬 글 끝의 줄바꿈은 베이커가 비교 때 떼어 낸다).</summary>
        const string OldVadAgreeLinkText = "<link=\"https://huggingface.co/deepghs/silero-vad-onnx\"><color=#0000EE><u>모델의 사용 조항에 동의합니다.</u></color></link>";   // loc-ignore — 옛 글자는 비교용 원문
```
바꾼 뒤:
```csharp
            // ── 쓰지 않는 옛 안내 팝업 머리 둘(캐릭터 앱 C9 — 트레이·설정 창의 '도움말'·'정보'는 설정 창 탭을 연다: 두 팝업을 여는 곳이 없다. 머리만 탭 이름으로) ──
            ("Dimmers/InstructionDimmer/Alert/Head/Text (TMP)", "가이드", TabHelp),   // loc-ignore — 옛 글자는 비교용 원문
            ("Dimmers/InstructionAboutMe/Alert/Head/Text (TMP)", "About me", TabAbout),
            // ── 설정 창 '저장하지 않고 닫을까요?' 카드 머리(캐릭터 앱 C9 — 옛 '알림' 대신 하려던 일: 그 카드를 복제한 '언어 바꾸기' 카드와 같은 꼴) ──
            ("SettingPanel/UnsavedCloseAlert/Alert/Head/Text (TMP)", "알림", CloseCardTitle),   // loc-ignore — 옛 글자는 비교용 원문
        };

        /// <summary>
        /// 설정 창 '저장하지 않고 닫을까요?' 카드 머리 — 하려던 일(설정 창을 닫기). 옛 SettingsSaveUiBaker(재실행 금지)의 AlertHead도 같은 글이다(캐릭터 앱 C9).
        /// </summary>
        public const string CloseCardTitle = "설정 창 닫기";   // loc-key

        /// <summary>옛 감정 이미지 안내 글(비교용 원문 — 합니다체).</summary>
        const string OldEmotionImageHint = "말풍선과 채팅 로그 프로필에 함께 쓰입니다. PNG/JPG, 투명 배경 권장. 비어 있으면 기본 이미지.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 말 시작·끝 감지 파일 안내(비교용 원문 — 합니다체·금지어).</summary>
        const string OldVadAnnounce = "VAD 모델이 존재하지 않습니다.\n다운로드를 진행 할 수 있습니다.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 사용 조건 동의 줄(비교용 원문 — 캐릭터 앱 C4b가 구운 링크 글: 주소·#0000EE가 번역 키 안에 있었다).</summary>
        const string OldVadAgreeLinkText = "<link=\"https://huggingface.co/deepghs/silero-vad-onnx\"><color=#0000EE><u>사용 조건에 동의해요</u></color></link>";   // loc-ignore — 옛 글자는 비교용 원문
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `OldMappingRemapConfirm` 근처:

바꾸기 전:
```csharp
        /// <summary>옛 다시 배정 확인 카드 본문(비교용 원문 — 합니다체).</summary>
        const string OldMappingRemapConfirm = "폴더의 표정·모션 파일을 이름 기준으로 다시 배정할까요? 지금 지정한 연결은 모두 초기화됩니다.";   // loc-ignore — 옛 글자는 비교용 원문
```
바꾼 뒤:
```csharp
        /// <summary>옛 다시 배정 확인 카드 본문(비교용 원문 — 캐릭터 앱 C8이 구운 글: 되돌릴 수 없다는 말이 없었다, 스펙 §5-4 — C9 C7·C8 검토 후속 M-12).</summary>
        const string OldMappingRemapConfirm = "폴더의 표정·모션 파일을 이름에 맞춰 다시 배정할까요? 지금 직접 고른 연결은 모두 처음으로 돌아가요.";   // loc-ignore — 옛 글자는 비교용 원문
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `AlertDefaultBody` 근처:

바꾸기 전:
```csharp
        /// <summary>알림 팝업 프리팹(AlartDimmer Variant)의 본문 기본 글 — 씬의 인스턴스가 덮어써 화면에는 나오지 않는다.</summary>
        public const string AlertDefaultBody = "종료할까요?";   // loc-key

        /// <summary>카드 머리의 '즉시 적용' 배지 글자 경로(GUI/TotalCanvas 기준).</summary>
```
바꾼 뒤:
```csharp
        /// <summary>알림 팝업 프리팹(AlartDimmer Variant)의 본문 기본 글 — 씬의 인스턴스가 덮어써 화면에는 나오지 않는다.</summary>
        public const string AlertDefaultBody = "종료할까요?";   // loc-key

        /// <summary>
        /// 시작 화면 씬(Assets/Scenes/IntroScene.unity) 글자 바꾸기(캐릭터 앱 C9): (Canvas 기준 경로, 옛 글자, 새 글자). 셋 다 런타임(Intro/IntroView)이 보일 때마다 다시 쓰는
        /// 자리 글이지만 씬의 옛 글이 번역 표와 문구 게이트에 남았다('VAD 모델 내려받는 중' — 금지어 약어, '재시도'·'그래도 시작' — 스펙 §5-2의 옛 이름). 비우지 않고
        /// 런타임이 쓰는 글과 같은 글로 둔다(IntroDownloadLabel·IntroRetryLabel·IntroContinueLabel — 같은 번역 키, UiText/SceneTextSourcesTests가 맞춘다).
        /// SettingsLayoutBaker.Bake가 메인 씬을 저장한 뒤 이 씬을 더해 열어 글만 바꾼다 — 씬을 통째로 다시 만드는 옛 IntroSceneBaker는 돌리지 않는다.
        /// </summary>
        public static readonly IReadOnlyList<(string Path, string From, string To)> IntroTexts = new[]
        {
            ("IntroRoot/DownloadLabel", "VAD 모델 내려받는 중", IntroDownloadLabel),   // loc-ignore — 옛 글자는 비교용 원문
            ("IntroRoot/ButtonRow/RetryButton/Label", "재시도", IntroRetryLabel),   // loc-ignore
            ("IntroRoot/ButtonRow/ContinueButton/Label", "그래도 시작", IntroContinueLabel),   // loc-ignore
        };

        /// <summary>시작 화면 받기 줄 왼쪽 글 — Intro/Model/IntroFlowModel.VadDownloadLabel과 같은 글(스펙 §5-2 '말 감지 파일 받는 중').</summary>
        public const string IntroDownloadLabel = "말 감지 파일 받는 중";   // loc-key
        /// <summary>시작 화면 [다시 시도] — Intro/Model/IntroFlowModel.RetryLabel과 같은 글.</summary>
        public const string IntroRetryLabel = "다시 시도";   // loc-key
        /// <summary>시작 화면 [서버 없이 시작] — Intro/Model/IntroFlowModel.ContinueLabel(서버 실패)과 같은 글.</summary>
        public const string IntroContinueLabel = "서버 없이 시작";   // loc-key

        /// <summary>카드 머리의 '즉시 적용' 배지 글자 경로(GUI/TotalCanvas 기준).</summary>
```

동의 링크(주소 상수·감싸기):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs` — «// 상태 줄·등록·보정·지우기 결과(무슨 일인지 + 할 일 — 서버가 »:

바꾸기 전:
```csharp
// 상태 줄·등록·보정·지우기 결과(무슨 일인지 + 할 일 — 서버가 준 실패 코드는 '▸ 자세히'로)·고급 보기의 마지막 판정 줄, 말 시작·끝 감지 파일 카드의 '있음' 줄.
```
바꾼 뒤:
```csharp
// 상태 줄·등록·보정·지우기 결과(무슨 일인지 + 할 일 — 서버가 준 실패 코드는 '▸ 자세히'로)·고급 보기의 마지막 판정 줄, 말 시작·끝 감지 파일 카드의 '있음' 줄과
// 받기 줄의 동의 링크(AgreeLink — 주소·색은 번역 키 밖, 캐릭터 앱 C9).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs` — `VoiceDetectionFilePresent` 근처:

바꾸기 전:
```csharp
        public static string VoiceDetectionFilePresent => Loc.T("말 시작·끝 감지 파일: 있음");
    }
```
바꾼 뒤:
```csharp
        public static string VoiceDetectionFilePresent => Loc.T("말 시작·끝 감지 파일: 있음");

        /// <summary>말 시작·끝 감지 파일의 사용 조건 주소(Hugging Face 모델 카드) — 받기 줄의 동의 글이 이 링크로 연다(GUI/Widgets/TMPLinkManager).</summary>
        public const string VadTermsUrl = "https://huggingface.co/deepghs/silero-vad-onnx";

        /// <summary>
        /// 받기 줄의 동의 글 — 보이는 글(label — 번역된 Settings/SettingsLayoutSpec.VadAgreeLabel)을 사용 조건 주소 링크로 감싸고 colorHex(밑줄 글 색 — 부르는 쪽이
        /// 강조색 UiTheme.Accent)로 칠한다. 주소와 색은 번역 키에 넣지 않는다(캐릭터 앱 C9 — 옛 씬 글은 주소와 #0000EE가 든 링크 통째가 번역 키라 'onnx'가 문구 게이트
        /// 예외로 남았고 그 색이 어두운 카드에서 흐렸다, C4b 검토 후속).
        /// </summary>
        public static string AgreeLink(string label, string colorHex)
            => "<link=\"" + VadTermsUrl + "\"><color=#" + colorHex + "><u>" + label + "</u></color></link>";
    }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VadCardView.cs` — «// UiRuntimeBootstrap.Install이 설정 창 보기 거»:

바꾸기 전:
```csharp
// UiRuntimeBootstrap.Install이 설정 창 보기 거르기(SettingsViewFilter.Install) 뒤에 Install을 부른다. 메인스레드 전용.
// EN: Visibility of the 'voice detection file' card on the Sound & mic tab — download row whenever the file is missing, otherwise the
//     card hides in the simple view and shows one 'present' line in the advanced view. Re-applied on page enable, view change and a
//     successful download; -vadmissing forces the missing view for unattended checks.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Server.Downloads;
using OpenMascotAI.Settings;
```
바꾼 뒤:
```csharp
// 받기 줄의 동의 글은 씬에 보이는 글만 있다(번역됨) — 사용 조건 링크와 강조색 밑줄은 설치 때 여기서 감싼다(Settings/SoundMicText.AgreeLink — 캐릭터 앱 C9: 옛 씬 글은
// 주소·#0000EE가 든 링크 통째였다).
// UiRuntimeBootstrap.Install이 설정 창 보기 거르기(SettingsViewFilter.Install) 뒤에 Install을 부른다. 메인스레드 전용.
// EN: Visibility of the 'voice detection file' card on the Sound & mic tab — download row whenever the file is missing, otherwise the
//     card hides in the simple view and shows one 'present' line in the advanced view. Re-applied on page enable, view change and a
//     successful download; -vadmissing forces the missing view for unattended checks.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Server.Downloads;
using OpenMascotAI.Settings;
using TMPro;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VadCardView.cs` — `PresentRowName` 근처:

바꾸기 전:
```csharp
        /// <summary>'있음' 줄 이름(카드 직계 자식).</summary>
        public const string PresentRowName = "VadPresent";

        Transform _card;
```
바꾼 뒤:
```csharp
        /// <summary>'있음' 줄 이름(카드 직계 자식).</summary>
        public const string PresentRowName = "VadPresent";
        /// <summary>받기 줄(받기 프리팹 DownLoad) 안 동의 글 경로 — 씬 글은 보이는 글만(SettingsLayoutSpec.VadAgreeLabel), 링크는 Build가 감싼다.</summary>
        const string AgreeTextPath = "DownLoadAgree/DownLoadAgreeText";

        Transform _card;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VadCardView.cs` — «if (_present != null) SettingsViewFilter»:

바꾸기 전:
```csharp
            if (_present != null) SettingsViewFilter.TagCodeRow(_present, SettingLevels.Ids.VoiceVadPresent);
            SettingsViewFilter.ViewChanged -= OnViewChanged;
```
바꾼 뒤:
```csharp
            if (_present != null) SettingsViewFilter.TagCodeRow(_present, SettingLevels.Ids.VoiceVadPresent);
            // 동의 글 — 보이는 글(번역됨)을 사용 조건 링크·강조색 밑줄로 감싼다(TMPLinkManager가 그 주소를 연다, 캐릭터 앱 C9). 멱등 — 늘 번역 표의 글에서 새로 짠다
            var agree = _download.transform.Find(AgreeTextPath)?.GetComponent<TMP_Text>();
            if (agree != null) agree.text = SoundMicText.AgreeLink(Loc.T(SettingsLayoutSpec.VadAgreeLabel), ColorUtility.ToHtmlStringRGB(UiTheme.Accent));
            else Debug.LogWarning("[SettingsView] 말 시작·끝 감지 파일 카드 — 동의 글(" + AgreeTextPath + ") 없음, 사용 조건 링크 생략");
            SettingsViewFilter.ViewChanged -= OnViewChanged;
```

베이커 — 메인 씬을 저장한 뒤 시작 화면 씬의 자리 글(`ApplyIntroTexts`), 옛 베이커가 대조하는 머리 상수:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — «// 빈 카드 삭제, 머리글 교체, 행·카드 순서 정렬(기본 카드의 고급»:

바꾸기 전:
```csharp
// 빈 카드 삭제, 머리글 교체, 행·카드 순서 정렬(기본 카드의 고급 줄은 맨 아래), SelfCheck, 저장.
```
바꾼 뒤:
```csharp
// 빈 카드 삭제, 머리글 교체, 행·카드 순서 정렬(기본 카드의 고급 줄은 맨 아래), SelfCheck, 저장. 메인 씬을 저장한 뒤 시작 화면 씬(IntroScene)을 더해 열어 그 씬의
// 자리 글(IntroTexts — 캐릭터 앱 C9)만 바꾸고 저장한 뒤 닫는다(씬을 통째로 다시 만드는 옛 IntroSceneBaker는 돌리지 않는다).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — «//     order siblings), self-checks and »:

바꾸기 전:
```csharp
//     order siblings), self-checks and saves MainScene. Idempotent. Run SettingTabOrderBaker right after it.
```
바꾼 뒤:
```csharp
//     order siblings), self-checks and saves MainScene, then opens IntroScene additively to replace its placeholder texts.
//     Idempotent. Run SettingTabOrderBaker right after it.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — `ScenePath` 근처:

바꾸기 전:
```csharp
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string HeaderName = "CardHeader";
```
바꾼 뒤:
```csharp
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        /// <summary>시작 화면 씬 — 자리 글(SettingsLayoutSpec.IntroTexts)만 바꾼다(캐릭터 앱 C9).</summary>
        const string IntroScenePath = "Assets/Scenes/IntroScene.unity";
        const string HeaderName = "CardHeader";
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — `ApplyIntroTexts` 근처:

바꾸기 전:
```csharp
            Debug.Log("[SettingsLayoutBaker] OK — " + string.Join(" | ",
                SettingsLayoutSpec.PageIds.Select(p => p + ": " + string.Join(" → ", Cards(pages[p]).Select(c => c.name)))));
```
바꾼 뒤:
```csharp
            ApplyIntroTexts();   // 시작 화면 씬의 자리 글(캐릭터 앱 C9) — 메인 씬을 저장한 뒤에(실패하면 예외 — 메인 씬은 이미 저장됐다)
            Debug.Log("[SettingsLayoutBaker] OK — " + string.Join(" | ",
                SettingsLayoutSpec.PageIds.Select(p => p + ": " + string.Join(" → ", Cards(pages[p]).Select(c => c.name)))));
        }

        /// <summary>
        /// 시작 화면 씬 글자(SettingsLayoutSpec.IntroTexts, 캐릭터 앱 C9) — 시작 화면 씬을 더해 열어(Additive) Canvas 아래 자리 글을 바꾸고, 바뀐 것이 있으면 저장한 뒤
        /// 닫는다. 지금 글이 옛 글자도 새 글자도 아니면 예외(씬 드리프트 — 저장하지 않는다), 이미 새 글자면 저장하지 않는다(멱등). 끝에 같은 씬에서 새 글자인지 본다.
        /// </summary>
        static void ApplyIntroTexts()
        {
            var intro = EditorSceneManager.OpenScene(IntroScenePath, OpenSceneMode.Additive);
            try
            {
                Transform canvas = null;
                foreach (var root in intro.GetRootGameObjects())
                    if (root.name == "Canvas") canvas = root.transform;
                if (canvas == null) throw new Exception("시작 화면 씬에 Canvas 없음 — " + IntroScenePath);
                int changed = 0;
                foreach (var (path, from, to) in SettingsLayoutSpec.IntroTexts)
                {
                    var tmp = TextAt(canvas, path, from, to);
                    if (tmp.text.Trim() == to) continue;
                    tmp.text = to;
                    MarkDirty(tmp);
                    changed++;
                    Debug.Log($"[SettingsLayoutBaker] 시작 화면 글자: {path} «{from}» → «{to}»");
                }
                if (changed > 0)
                {
                    EditorSceneManager.MarkSceneDirty(intro);
                    if (!EditorSceneManager.SaveScene(intro)) throw new Exception("시작 화면 씬 저장 실패");
                }
                foreach (var (path, _, to) in SettingsLayoutSpec.IntroTexts)
                    if (TextAt(canvas, path, to, to).text.Trim() != to) throw new Exception($"SelfCheck 실패: 시작 화면 {path} 글 ≠ «{to}»");
                Debug.Log("[SettingsLayoutBaker] 시작 화면 글자 " + SettingsLayoutSpec.IntroTexts.Count + "곳 — OK(이번에 바꾼 곳 " + changed + ")");
            }
            finally { EditorSceneManager.CloseScene(intro, true); }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsSaveUiBaker.cs` — `AlertHead` 근처:

바꾸기 전:
```csharp
        /// <summary>닫기 확인 카드 머리 문구(번역 키).</summary>
        public const string AlertHead = "알림";
```
바꾼 뒤:
```csharp
        /// <summary>닫기 확인 카드 머리 문구(번역 키) — 씬은 지금 SettingsLayoutSpec.CloseCardTitle을 굽는다(캐릭터 앱 C9 — 옛 '알림'; 이 베이커는 재실행하지 않지만 대조 값을 맞춰 둔다).</summary>
        public const string AlertHead = "설정 창 닫기";
```

- [ ] **Step 4: 베이크 전 테스트(씬을 읽는 둘만 빨갛다)**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Settings.Tests.SoundMicTextTests|OpenMascotAI.UiText.Tests.SceneTextSourcesTests", "-testResults", "$Proj\Logs\c9_t3_pre.xml", "-logFile", "$Proj\Logs\c9_t3_pre.log")
Read-TestRun "$Proj\Logs\c9_t3_pre.xml"
Show-CompileErrors "$Proj\Logs\c9_t3_pre.log"
```

Expected: `total=53 passed=51 failed=2` — `FAILED …SettingsLayoutSpecTests.MainScene_CarriesCharacterAndGraphicsTexts`(동의 줄의 새 글이 아직 씬에 없다)와 `FAILED …SettingsLayoutSpecTests.Scenes_CarryTheC9Texts_AndNoOldOnes`(아직 굽지 않았다)뿐, `error CS` 없음(베이커·소리·마이크 탭까지 컴파일된다).

- [ ] **Step 5: 베이크(스크래치 사본) — `SettingsLayoutBaker` → `SettingTabOrderBaker`**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
$code = Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake", "-logFile", "$Proj\Logs\c9_bake_layout.log")
"exit=$code"; Show-CompileErrors "$Proj\Logs\c9_bake_layout.log"
Show-BakeLog "$Proj\Logs\c9_bake_layout.log" "SettingsLayoutBaker"
```

Expected: `exit=0`, `error CS` 없음, `Exception` 줄 없음, 그리고 이 줄들:
- `[SettingsLayoutBaker] SelfCheck 통과 — 탭 합치기·씬 글자 108곳·창 제목 2곳·설정 초기화 카드·3D 보기 카드·버튼 옮기기 1곳·글 칸 너비 1곳·프리팹 글자 4곳`(씬 글자 표가 셋 늘었다 — 바뀐 다섯 가운데 둘은 이미 있던 줄의 글을 바꿨다)
- `[SettingsLayoutBaker] 시작 화면 글자: IntroRoot/DownloadLabel «VAD 모델 내려받는 중» → «말 감지 파일 받는 중»`·`…RetryButton/Label «재시도» → «다시 시도»`·`…ContinueButton/Label «그래도 시작» → «서버 없이 시작»` 세 줄과 `[SettingsLayoutBaker] 시작 화면 글자 3곳 — OK(이번에 바꾼 곳 3)`
- `[SettingsLayoutBaker] OK — Menu: … | …`(카드 순서는 모든 페이지가 시작 상태와 같다)

`SelfCheck 실패: …`나 `…(씬 드리프트)`·`시작 화면 씬에 Canvas 없음` 예외가 나오면 그 씬은 저장되지 않았다 — 메시지가 가리키는 표(Step 3)를 고치고 `Sync-Scratch`부터 다시 한다(드리프트는 다른 일이 그 글을 바꾼 것이니 멈추고 보고한다). 이어서:

```powershell
$code = Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingTabOrderBaker.Bake", "-logFile", "$Proj\Logs\c9_bake_tabs.log")
"exit=$code"; Show-BakeLog "$Proj\Logs\c9_bake_tabs.log" "SettingTabOrderBaker"
Show-BakeChanges
```

Expected: `exit=0`, `[SettingTabOrderBaker] OK — Nav_Live2D=캐릭터 / …`(11탭 그대로), `Show-BakeChanges`: `바뀜: Assets\Scenes\IntroScene.unity`·`바뀜: Assets\Scenes\MainScene.unity` 두 줄. 다른 파일이 보이면 옮기지 말고 무엇인지 본다.

- [ ] **Step 6: 구운 두 씬을 실제 저장소로, 멱등 확인**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Copy-BakedFile $Scene
Copy-BakedFile $Intro
git diff --stat -- OpenMascotAI_Client/Assets/Scenes/MainScene.unity OpenMascotAI_Client/Assets/Scenes/IntroScene.unity
Sync-Scratch
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake", "-logFile", "$Proj\Logs\c9_bake_layout2.log") | Out-Null
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingTabOrderBaker.Bake", "-logFile", "$Proj\Logs\c9_bake_tabs2.log") | Out-Null
Show-BakeLog "$Proj\Logs\c9_bake_layout2.log" "SettingsLayoutBaker" | Select-String "SelfCheck|시작 화면 글자"
Test-FileSame $Scene
Test-FileSame $Intro
```

Expected: `Copy-BakedFile` 둘 모두 `True`; `git diff --stat`에 두 파일뿐 — 메인 씬은 글자 표 다섯 자리의 글(옛 팝업 머리 둘·닫기 카드 머리의 `m_text`, 다시 배정 확인 글 `m_text`, 동의 줄의 프리팹 인스턴스 덮어쓰기 값 `value:` — Unity는 긴 글을 여러 줄로 감아 쓰므로 그 이어진 줄도 바뀐다; 계획 확인 때의 실제 베이크는 `6 insertions(+), 6 deletions(-)` — 동의 줄 두 줄이 한 줄로, 다시 배정 확인 글 한 줄이 두 줄로; 다른 일이 씬을 바꿨으면 줄 수는 다를 수 있다, 바뀐 자리가 다섯인지를 본다), 시작 화면 씬은 세 자리의 `m_text`(계획 확인 때 `3 insertions(+), 3 deletions(-)`). `git diff`로 보아 오브젝트·컴포넌트·위치 줄이 바뀌었으면 멈춘다(커밋하지 않는다). 두 번째 굽기에는 `SelfCheck 통과` 줄과 `시작 화면 글자 3곳 — OK(이번에 바꾼 곳 0)`만 있고(`시작 화면 글자: …` 줄이 없다 — 이미 새 글), `Test-FileSame` 둘 모두 `True`(멱등).

- [ ] **Step 7: 베이크 뒤 테스트**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Settings.Tests.SoundMicTextTests|OpenMascotAI.UiText.Tests.SceneTextSourcesTests", "-testResults", "$Proj\Logs\c9_t3.xml", "-logFile", "$Proj\Logs\c9_t3.log")
Read-TestRun "$Proj\Logs\c9_t3.xml"
```

Expected: `total=53 passed=53 failed=0`(SettingsLayoutSpecTests 39 + SoundMicTextTests 10 + SceneTextSourcesTests 4).

- [ ] **Step 8: 번역 표 — `sync` 한 번, 채움 하나, 게이트 `--prune`**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +2 −6 → 1097개`, `web: +0 −0 → 1702개`. 지운 것은 옛 글 여섯(시작 화면 씬의 'VAD 모델 내려받는 중'·'재시도'·'그래도 시작', '가이드', 동의 줄의 링크 글 통째, C8의 다시 배정 확인 글 — '알림'은 다른 알림 팝업이 아직 쓴다), 더한 것은 둘('설정 창 닫기'·새 다시 배정 확인 글 — '말 감지 파일 받는 중'·'다시 시도'·'서버 없이 시작'·'도움말'·'정보'·'사용 조건에 동의해요'는 이미 있는 키). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c9_t3_client.json`(영어 — 닫기 카드 머리는 하단 줄 [Close settings]와 같은 이름):

```json
{
  "설정 창 닫기": "Close settings",
  "폴더의 표정·모션 파일을 이름에 맞춰 다시 배정할까요? 지금 직접 고른 연결은 모두 처음으로 돌아가고 되돌릴 수 없어요.": "Reassign the folder's expression and motion files by name? Every link you picked yourself goes back to the start, and this can't be undone."
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c9_t3_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 2개 채움`, `[]`, `OK`; 첫 게이트는 종료 코드 1과 '고쳐짐' 세 줄 — `banned|en|acronym||VAD 모델 내려받는 중`·`banned|ko|acronym||VAD 모델 내려받는 중`·`old-name|ko|old-guide||가이드` — 와 '없어진 예외' 두 줄(동의 줄 링크 글의 `banned|en|engine-names`·`banned|ko|engine-names`)(요약 `위반 3건 · 기준치 3건 · 예외 5건 · 새 위반 0 · 고쳐짐 5`); `--prune` 뒤 **`위반 3건 · 기준치 0건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`** — 기준치 0. 남는 예외 셋은 근거가 그대로다(그래픽 고급 '수직 동기화(VSync)' 두 언어 — 게임 사양을 아는 사람이 찾는 이름, 관리 패널 '문제가 생겼습니다' 카드 이름 — 관리 패널의 것).

- [ ] **Step 9: 커밋**

커밋 메시지 `c9_t3_msg.txt`:

```text
feat(client): 씬 글자 표와 베이크 — 시작 화면 씬의 자리 글 셋을 런타임과 같은 글로('말 감지 파일 받는 중'·'다시 시도'·'서버 없이 시작' — 새 표 SettingsLayoutSpec.IntroTexts, SettingsLayoutBaker가 메인 씬 다음에 시작 화면 씬을 더해 열어 글만 — ApplyIntroTexts, 옛 IntroSceneBaker는 돌리지 않는다), 쓰지 않는 옛 안내 팝업 머리 둘을 탭 이름('도움말'·'정보'), 설정 창 닫기 확인 카드 머리 '설정 창 닫기'(CloseCardTitle — 옛 SettingsSaveUiBaker의 대조 상수도), 말 시작·끝 감지 파일 카드 동의 줄은 보이는 글만 씬에 두고 링크·강조색 밑줄은 런타임이 감싼다(SoundMicText.AgreeLink·VadCardView — 주소가 번역 키에 들어 'onnx'가 예외로 남았고 #0000EE가 어두운 카드에서 흐렸다), [폴더 파일로 다시 배정] 확인 글에 '되돌릴 수 없어요'(C7·C8 검토 후속 M-12), 베이크(SettingsLayoutBaker → SettingTabOrderBaker, 두 씬), 번역 표 sync, 정적 게이트 기준치 3 → 0·예외 5 → 3 — 스펙 2026-10-16 character-app-ui §5-2·§5-4·§11의 9, 캐릭터 앱 C9

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VadCardView.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsSaveUiBaker.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/SceneTextSourcesTests.cs OpenMascotAI_Client/Assets/Scenes/MainScene.unity OpenMascotAI_Client/Assets/Scenes/IntroScene.unity OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -F "<스크래치>\c9_t3_msg.txt"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---
### Task 4: 소리·마이크 탭 — 받기 실패 이유가 탭을 다시 열면 사라지던 것, 녹음 쪽 예기치 않은 예외의 영어 원문, 말 감지 파일 카드 위쪽 빈 칸

C4b 검토가 넘긴 셋(런타임 — 씬 무변경):
- **받기 실패 이유 유지(M1)** — 받기가 실패하거나 취소되면 진행 칸에 그 글(Task 1의 할 일 글)이 남지만, 소리·마이크 탭을 다시 열면 카드가 진행 칸을 '파일이 없으면 숨김'(옛 `OnTabVoice` 규칙)으로 덮어 이유가 사라졌다. 순수 규칙 `Settings/SettingsViewRules.VoiceDetectionStatusVisible(파일 있음, 받는 중, 지난 결과 글 있음)` — 받는 중이면 건드리지 않고(null), 파일이 있으면 보이고, 없으면 지난 실패·취소 글이 있을 때만. 받기 쪽이 그 글이 있는지 들고 있다(`AudioModelDownloader.HasResultLine` — 실패·취소·정보 없음 때 켜고 새 받기를 시작하면 끈다).
- **녹음 쪽 예기치 않은 예외(M4)** — 내 목소리 [등록]·[보정]의 녹음(`AudioBridge/UtteranceSampler.Begin`)이 시작을 거부하는 까닭(말 감지 파일 없음·마이크 사용 중 — 번역한 안내)과 그 밖의 예외(ONNX 로드 실패 등 — 영어 원문)를 같은 `e.Message`로 카드에 띄웠다. 거부는 새 내부 예외 `StartRefused`(와 이미 있는 `MicStartException`)로 가르고, 그 밖의 예외는 화면에 원문 대신 이미 있는 `SoundMicText.RecorderUnavailable`(할 일이 든 글 — 원문은 로그에만).
- **말 감지 파일 카드 위쪽 빈 칸** — 받기 줄(받기 프리팹 `DownLoad` — 자식을 세로 묶음이 쌓지만 줄 높이는 290px로 고정)의 글이 꺼진 제목 자리(`DownLoadSubject` 50px — 카드 머리와 같은 말이라 쓰지 않는다)와 숨은 진행 칸 몫이 빈 칸으로 남아 카드 위가 크게 비었다(C5·C6 캡처 `bv_ko_02`). 설치 때 제목 자리를 끄고(투명 창 — `SetActive`만) 줄 높이가 보이는 자식을 따르게 세로 맞춤(`ContentSizeFitter` PreferredSize)을 단다(`VadCardView.CompactDownloadRow` — 카드의 세로 묶음이 그 높이를 읽는다; 세로 묶음이 없는 구조면 줄이지 않고 경고 한 줄 — 높이가 0이 되지 않게, 멱등).

**Files:**
- Modify: `…/Settings/SettingsViewRules.cs`, `…/Server/Downloads/AudioModelDownloader.cs`, `…/GUI/SettingsUi/VadCardView.cs`, `…/AudioBridge/UtteranceSampler.cs`
- Test: `…/Settings/SettingsViewRulesTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsViewRulesTests.cs` — `VoiceDetectionStatusVisible_KeepsTheFailureLineWhenThePageReopens` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        // 그 카드의 받기 진행 칸(캐릭터 앱 C9 — C4b 검토 후속 M1) — 받는 중이면 건드리지 않고(null), 파일이 있으면 보이고, 없으면 실패·취소 글이 남아 있을 때만
        [Test]
        public void VoiceDetectionStatusVisible_KeepsTheFailureLineWhenThePageReopens()
        {
            Assert.That(SettingsViewRules.VoiceDetectionStatusVisible(fileExists: false, downloading: true, hasResultLine: true), Is.Null, "받는 중 — 진행 칸은 받기가 맡는다");
            Assert.That(SettingsViewRules.VoiceDetectionStatusVisible(fileExists: false, downloading: false, hasResultLine: true), Is.True, "실패·취소 글이 남는다(전에는 사라졌다)");
            Assert.That(SettingsViewRules.VoiceDetectionStatusVisible(fileExists: false, downloading: false, hasResultLine: false), Is.False, "처음에는 [받기]를 누르기 전까지 숨김");
            Assert.That(SettingsViewRules.VoiceDetectionStatusVisible(fileExists: true, downloading: false, hasResultLine: false), Is.True, "파일이 있으면(옛 규칙 그대로)");
        }
    }
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsViewRulesTests", "-testResults", "$Proj\Logs\c9_t4_red.xml", "-logFile", "$Proj\Logs\c9_t4_red.log")
Read-TestRun "$Proj\Logs\c9_t4_red.xml"
Show-CompileErrors "$Proj\Logs\c9_t4_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0117`(`'SettingsViewRules'에는 'VoiceDetectionStatusVisible'에 대한 정의가 포함되어 있지 않습니다.`).

- [ ] **Step 3: 구현**

진행 칸 규칙과 지난 결과 글:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsViewRules.cs` — «// 소리·마이크 탭 '말 시작·끝 감지 파일' 카드가 보일지(캐릭터 앱»:

바꾸기 전:
```csharp
// 소리·마이크 탭 '말 시작·끝 감지 파일' 카드가 보일지(캐릭터 앱 C4b).
```
바꾼 뒤:
```csharp
// 소리·마이크 탭 '말 시작·끝 감지 파일' 카드가 보일지(캐릭터 앱 C4b)와 그 카드의 받기 진행 칸을 다시 열 때 보일지(실패·취소 글이 남게 — 캐릭터 앱 C9).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsViewRules.cs` — `VoiceDetectionCardVisible` 근처:

바꾸기 전:
```csharp
        public static bool VoiceDetectionCardVisible(bool fileExists, bool advanced) => !fileExists || advanced;
    }
```
바꾼 뒤:
```csharp
        public static bool VoiceDetectionCardVisible(bool fileExists, bool advanced) => !fileExists || advanced;

        /// <summary>
        /// 그 카드의 받기 진행 칸(진행 막대·퍼센트·남은 시간 자리의 실패·취소 글)을 페이지를 다시 열 때 보일지(캐릭터 앱 C9 — C4b 검토 후속 M1: 전에는 탭을 다시 열면
        /// 받기 실패 이유가 사라졌다). 받는 중이면 null — 진행 칸은 받기가 맡는다(부르는 쪽이 건드리지 않는다). 파일이 있으면 보인다(옛 OnTabVoice와 같다 — 기본 보기에서는
        /// 카드째 숨는다), 없으면 지난 받기가 남긴 실패·취소 글이 있을 때만(처음에는 [받기]를 누르기 전까지 숨김).
        /// </summary>
        public static bool? VoiceDetectionStatusVisible(bool fileExists, bool downloading, bool hasResultLine)
            => downloading ? (bool?)null : fileExists || hasResultLine;
    }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs` — `IsDownloadBusy` 근처:

바꾸기 전:
```csharp
        /// <summary>VAD 다운로드 진행 중 여부 — PanelManager의 UI 잠금 판정용.</summary>
        public bool IsDownloadBusy => _handle is { Done: false };

        /// <summary>IsDownloadBusy가 바뀔 때 발화(시작 true / 완료·실패·취소 false). 메인 스레드.
```
바꾼 뒤:
```csharp
        /// <summary>VAD 다운로드 진행 중 여부 — PanelManager의 UI 잠금 판정용.</summary>
        public bool IsDownloadBusy => _handle is { Done: false };

        /// <summary>
        /// 지난 받기가 진행 칸에 실패·취소 글을 남겼는가 — 받기를 시작하거나 다 받으면 지운다. 소리·마이크 탭을 다시 열 때 그 글을 숨기지 않게 카드(GUI/SettingsUi/VadCardView)가
        /// 본다(캐릭터 앱 C9 — C4b 검토 후속 M1: 전에는 탭을 다시 열면 받기 실패 이유가 사라졌다).
        /// </summary>
        public bool HasResultLine { get; private set; }

        /// <summary>IsDownloadBusy가 바뀔 때 발화(시작 true / 완료·실패·취소 false). 메인 스레드.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs` — «SafeSetUIError(_vadUI, Loc.T("실패"), Loc.»:

바꾸기 전:
```csharp
                    SafeSetUIError(_vadUI, Loc.T("실패"), Loc.T("받을 파일 정보가 없어요"));
                    return;
                }

                _vadCoroutine = StartCoroutine(DownloadVadSetRoutine(downloadList));
```
바꾼 뒤:
```csharp
                    SafeSetUIError(_vadUI, Loc.T("실패"), Loc.T("받을 파일 정보가 없어요"));
                    HasResultLine = true;
                    return;
                }

                HasResultLine = false;   // 새 받기 — 지난 실패·취소 글은 진행 글이 덮는다
                _vadCoroutine = StartCoroutine(DownloadVadSetRoutine(downloadList));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs` — «SafeSetUIError(_vadUI, Loc.T("실패"), Fail»:

바꾸기 전:
```csharp
                    SafeSetUIError(_vadUI, Loc.T("실패"), FailureLabel(handle));
                    _vadCoroutine = null;
```
바꾼 뒤:
```csharp
                    SafeSetUIError(_vadUI, Loc.T("실패"), FailureLabel(handle));
                    HasResultLine = true;   // 탭을 다시 열어도 이 글이 남는다(VadCardView — C4b 검토 후속 M1)
                    _vadCoroutine = null;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs` — «SafeSetProgress(ui, 0f, "", Loc.T("받기를 취»:

바꾸기 전:
```csharp
            SafeSetProgress(ui, 0f, "", Loc.T("받기를 취소했어요 — [받기]로 다시 받을 수 있어요"));
            SafeSetUIButton(ui, Loc.T(OpenMascotAI.Settings.SettingsLayoutSpec.VadDownloadButton));
```
바꾼 뒤:
```csharp
            SafeSetProgress(ui, 0f, "", Loc.T("받기를 취소했어요 — [받기]로 다시 받을 수 있어요"));
            HasResultLine = true;
            SafeSetUIButton(ui, Loc.T(OpenMascotAI.Settings.SettingsLayoutSpec.VadDownloadButton));
```

카드 — 진행 칸 규칙·받기 줄 줄이기:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VadCardView.cs` — «// 바뀔 때(SettingsViewFilter.ViewChanged),»:

바꾸기 전:
```csharp
// 바뀔 때(SettingsViewFilter.ViewChanged), 받기가 성공해 끝날 때(AudioModelDownloader.DownloadBusyChanged). 받는 중·실패 글이 있는 동안 진행 칸은 건드리지 않는다.
```
바꾼 뒤:
```csharp
// 바뀔 때(SettingsViewFilter.ViewChanged), 받기가 성공해 끝날 때(AudioModelDownloader.DownloadBusyChanged). 받는 중이면 진행 칸은 건드리지 않고, 지난 받기의 실패·취소 글이
// 남아 있으면 페이지를 다시 열어도 진행 칸을 보인다(SettingsViewRules.VoiceDetectionStatusVisible — 캐릭터 앱 C9, C4b 검토 후속 M1: 전에는 탭을 다시 열면 그 이유가 사라졌다).
// 받기 줄(받기 프리팹 — 높이 290px 고정)은 설치 때 줄인다 — 글이 꺼진 제목 자리를 끄고 줄 높이가 보이는 자식을 따르게 한다(캐릭터 앱 C9: 그 자리와 숨은 진행 칸 몫이
// 빈 칸으로 남아 카드 위가 크게 비었다).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VadCardView.cs` — «using TMPro;»:

바꾸기 전:
```csharp
using TMPro;
using UnityEngine;

namespace OpenMascotAI.GUI.SettingsUi
```
바꾼 뒤:
```csharp
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VadCardView.cs` — `AgreeTextPath` 근처:

바꾸기 전:
```csharp
        /// <summary>받기 줄(받기 프리팹 DownLoad) 안 동의 글 경로 — 씬 글은 보이는 글만(SettingsLayoutSpec.VadAgreeLabel), 링크는 Build가 감싼다.</summary>
        const string AgreeTextPath = "DownLoadAgree/DownLoadAgreeText";

        Transform _card;
```
바꾼 뒤:
```csharp
        /// <summary>받기 줄(받기 프리팹 DownLoad) 안 동의 글 경로 — 씬 글은 보이는 글만(SettingsLayoutSpec.VadAgreeLabel), 링크는 Build가 감싼다.</summary>
        const string AgreeTextPath = "DownLoadAgree/DownLoadAgreeText";
        /// <summary>받기 줄의 꺼진 제목 자리(글이 꺼진 빈 칸 — 머리 '말 시작·끝 감지 파일'과 같은 말이라 쓰지 않는다).</summary>
        const string SubjectName = "DownLoadSubject";

        Transform _card;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VadCardView.cs` — «else Debug.LogWarning("[SettingsView] 말 »:

바꾸기 전:
```csharp
            else Debug.LogWarning("[SettingsView] 말 시작·끝 감지 파일 카드 — 동의 글(" + AgreeTextPath + ") 없음, 사용 조건 링크 생략");
            SettingsViewFilter.ViewChanged -= OnViewChanged;
```
바꾼 뒤:
```csharp
            else Debug.LogWarning("[SettingsView] 말 시작·끝 감지 파일 카드 — 동의 글(" + AgreeTextPath + ") 없음, 사용 조건 링크 생략");
            CompactDownloadRow(_download.transform as RectTransform);
            SettingsViewFilter.ViewChanged -= OnViewChanged;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VadCardView.cs` — `Refresh` 근처:

바꾸기 전:
```csharp
        /// 받기 줄(없을 때)·'있음' 줄(있을 때 — 고급 표지가 기본 보기에서 숨긴다)·카드(SettingsViewRules)를 맞춘다. withStatus면 진행 칸도 옛 OnTabVoice처럼
        /// (파일이 없으면 받기를 누르기 전까지 숨김) — 받는 중이면 진행 칸은 건드리지 않는다.
        /// </summary>
        void Refresh(bool withStatus)
        {
            if (_card == null) return;
            bool exists = FileExists;
            SettingLevelTag.SetContext(_download, !exists);
            if (withStatus && _status != null && !_downloader.IsDownloadBusy) SettingLevelTag.SetContext(_status, exists);
            if (_present != null) SettingLevelTag.SetContext(_present, exists);
            SettingLevelTag.SetContext(_card.gameObject, SettingsViewRules.VoiceDetectionCardVisible(exists, SettingsViewFilter.Advanced));
```
바꾼 뒤:
```csharp
        /// 받기 줄(없을 때)·'있음' 줄(있을 때 — 고급 표지가 기본 보기에서 숨긴다)·카드(SettingsViewRules)를 맞춘다. withStatus면 진행 칸도(SettingsViewRules.
        /// VoiceDetectionStatusVisible — 파일이 없으면 받기를 누르기 전까지 숨기되 지난 받기의 실패·취소 글은 남긴다, 받는 중이면 건드리지 않는다).
        /// </summary>
        void Refresh(bool withStatus)
        {
            if (_card == null) return;
            bool exists = FileExists;
            SettingLevelTag.SetContext(_download, !exists);
            if (withStatus && _status != null)
            {
                bool? show = SettingsViewRules.VoiceDetectionStatusVisible(exists, _downloader.IsDownloadBusy, _downloader.HasResultLine);
                if (show.HasValue) SettingLevelTag.SetContext(_status, show.Value);
            }
            if (_present != null) SettingLevelTag.SetContext(_present, exists);
            SettingLevelTag.SetContext(_card.gameObject, SettingsViewRules.VoiceDetectionCardVisible(exists, SettingsViewFilter.Advanced));
        }

        /// <summary>
        /// 받기 줄(받기 프리팹 — 자식을 세로 묶음이 쌓지만 줄 높이는 290px로 고정: 꺼진 제목 자리 50px·안내 80px·진행 칸 70px·동의 줄 50px·[받기] 40px)을 줄인다
        /// (캐릭터 앱 C9 — C4b 검토 후속: 글이 꺼진 제목 자리와 숨은 진행 칸 몫이 빈 칸으로 남아 카드 위가 크게 비었다). 제목 자리는 끈다(머리와 같은 말이라 쓰지 않는다 —
        /// 세로 묶음은 꺼진 자식을 건너뛴다), 줄 높이는 보이는 자식을 따르게 세로 맞춤을 단다(카드의 세로 묶음이 이 줄의 높이를 읽는다 — 진행 칸이 보이면 그만큼 커진다).
        /// 세로 묶음이 없는 구조면 줄이지 않는다(세로 맞춤만 달면 높이가 0이 된다 — 경고 한 줄). 멱등.
        /// </summary>
        static void CompactDownloadRow(RectTransform row)
        {
            if (row == null) return;
            if (!row.TryGetComponent(out VerticalLayoutGroup _))
            {
                Debug.LogWarning("[SettingsView] 말 시작·끝 감지 파일 카드 — 받기 줄에 세로 묶음이 없어 줄이지 않는다");
                return;
            }
            var subject = row.Find(SubjectName);
            if (subject != null && subject.gameObject.activeSelf) subject.gameObject.SetActive(false);
            if (!row.TryGetComponent(out ContentSizeFitter fit)) fit = row.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
```

녹음 시작 거부와 예기치 않은 예외:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/AudioBridge/UtteranceSampler.cs` — `NoVadMessage` 근처:

바꾸기 전:
```csharp
        // 말 시작·끝 감지 파일이 없어 등록 녹음을 시작할 수 없을 때 — 같은 탭 맨 아래 카드에서 받는다
        const string NoVadMessage = "말 시작·끝 감지 파일이 없어요 — 아래 카드에서 받아 주세요";   // loc-key

        MicrophoneRecord _mic;        // Awake에서 자기 GO에 붙인 전용 마이크(메인 마이크와 별개 인스턴스)
```
바꾼 뒤:
```csharp
        // 말 시작·끝 감지 파일이 없어 등록 녹음을 시작할 수 없을 때 — 같은 탭 맨 아래 카드에서 받는다
        const string NoVadMessage = "말 시작·끝 감지 파일이 없어요 — 아래 카드에서 받아 주세요";   // loc-key

        /// <summary>
        /// 시작을 거부하는 까닭 — 번역한 안내 글을 싣고, Begin의 catch가 그 글을 그대로 카드에 띄운다(마이크를 열지 못한 MicrophoneRecord.MicStartException도 같다).
        /// 그 밖의 예외(ONNX 로드 실패 등 — 영어 원문)는 화면에 원문 대신 SoundMicText.RecorderUnavailable을 띄우고 원문은 로그에만 남긴다(캐릭터 앱 C9 — C4b 검토 후속 M4:
        /// 전에는 예기치 않은 예외의 영어 원문이 상태 줄에 그대로 나왔다).
        /// </summary>
        sealed class StartRefused : Exception
        {
            public StartRefused(string message) : base(message) { }
        }

        MicrophoneRecord _mic;        // Awake에서 자기 GO에 붙인 전용 마이크(메인 마이크와 별개 인스턴스)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/AudioBridge/UtteranceSampler.cs` — «if (!RuntimeState.IsExistedVad) throw ne»:

바꾸기 전:
```csharp
                if (!RuntimeState.IsExistedVad) throw new InvalidOperationException(Loc.T(NoVadMessage));
                string device = ResolveDevice(micDevice);
                if (Microphone.IsRecording(device)) throw new InvalidOperationException(Loc.T(MicBusyMessage));
```
바꾼 뒤:
```csharp
                if (!RuntimeState.IsExistedVad) throw new StartRefused(Loc.T(NoVadMessage));
                string device = ResolveDevice(micDevice);
                if (Microphone.IsRecording(device)) throw new StartRefused(Loc.T(MicBusyMessage));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/AudioBridge/UtteranceSampler.cs` — «if (Microphone.IsRecording(device)) thro»:

바꾸기 전:
```csharp
                if (Microphone.IsRecording(device)) throw new InvalidOperationException(Loc.T(MicBusyMessage));
```
바꾼 뒤:
```csharp
                if (Microphone.IsRecording(device)) throw new StartRefused(Loc.T(MicBusyMessage));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/AudioBridge/UtteranceSampler.cs` — «onError?.Invoke(e.Message);»:

바꾸기 전:
```csharp
                onError?.Invoke(e.Message);
```
바꾼 뒤:
```csharp
                // 거부 까닭(번역한 안내 — StartRefused·MicStartException)은 그대로, 예기치 않은 예외는 원문 대신 할 일이 든 글(원문은 위 로그에만 — C4b 검토 후속 M4)
                onError?.Invoke(e is StartRefused || e is MicStartException ? e.Message : SoundMicText.RecorderUnavailable);
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsViewRulesTests", "-testResults", "$Proj\Logs\c9_t4.xml", "-logFile", "$Proj\Logs\c9_t4.log")
Read-TestRun "$Proj\Logs\c9_t4.xml"
Show-CompileErrors "$Proj\Logs\c9_t4.log"
```

Expected: `total=18 passed=18 failed=0`, `error CS` 없음(카드·녹음 쪽까지 컴파일된다). 카드 모습(위쪽 빈 칸이 없어졌는지)은 Task 8의 `-vadmissing` 그림이, 다시 열 때 실패 이유가 남는지는 사용자 실측 점검표가 본다(받기를 실패시키려면 인터넷을 끊어야 한다).

- [ ] **Step 5: 번역 표·게이트(바뀌지 않는다)**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: +0 −0 → 1097개`, `web: +0 −0 → 1702개`(새 글은 로그 줄뿐), `OK`, `위반 3건 · 기준치 0건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`(그대로).

- [ ] **Step 6: 커밋**

커밋 메시지 `c9_t4_msg.txt`:

```text
fix(client): 소리·마이크 탭 — 받기 실패·취소 이유가 탭을 다시 열어도 남는다(SettingsViewRules.VoiceDetectionStatusVisible·AudioModelDownloader.HasResultLine — C4b 검토 후속 M1), 녹음 시작 거부(StartRefused)와 예기치 않은 예외를 갈라 예외의 영어 원문 대신 할 일이 든 글(RecorderUnavailable — M4), 말 시작·끝 감지 파일 카드 받기 줄의 꺼진 제목 자리를 끄고 줄 높이가 보이는 자식을 따르게(위쪽 빈 칸 — VadCardView.CompactDownloadRow), 씬 무변경 — 캐릭터 앱 C9

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsViewRules.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VadCardView.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/AudioBridge/UtteranceSampler.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsViewRulesTests.cs
git status --short
git commit -F "<스크래치>\c9_t4_msg.txt"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---
### Task 5: 설정 창 손질 — 가운데 확인 카드를 불투명 판으로, 잠긴 하위 칸의 스위치도 흐리게, 정보 탭 링크 줄·라이브러리 링크 색, 자비스 '도구 허용' 긴 줄, 확인 카드는 이 창 안만 세기(C5·C6 M1), 자비스 배지 풍선(C5·C6 M9)

C5·C6 캡처·검토와 C4cd 계획 확인이 넘긴 설정 창의 모습 손질(런타임 — 씬 무변경):
- **가운데 확인 카드가 반투명처럼 보이던 것** — 설정 창 '저장하지 않고 닫을까요?'·'언어 바꾸기' 카드(C5C6 캡처 `c_ko_06`): 판의 첫 자식인 그림자(`Alert/DialogShadow` — 판보다 사방 24px 넓은 검정 0.5)가 판 **위에** 그려져 판을 절반쯤 어둡게 했고, 그 색이 딤(검정 0.55) 아래 창과 거의 같아 경계가 사라져 뒤 글이 비쳐 보였다. 새 런타임 `GUI/Widgets/ModalCardLook.Apply(딤 루트)` — 딤을 `UiTheme.ModalDim`(검정 0.8 — 창이 여전히 비쳐 보여 어느 창의 카드인지 안다)으로, 판 위 그림자는 끈다(`SetActive` — 딤 위 카드에 그림자가 필요 없다; 바탕화면 위 팝업의 그림자는 그대로). 닫기 확인 카드에 적용하면 그것을 복제하는 언어 바꾸기 카드가 물려받는다; 대화 기록 삭제 확인 카드는 Task 6. 무인 확인은 Task 6의 새 미리보기 이름 `close`와 Task 8 그림.
- **잠긴 하위 칸의 스위치** — 위 스위치가 꺼져 잠긴 하위 칸(자비스 묻기 세부·파일 색인 둘)은 글만 회색이고 스위치는 진해 눌릴 것처럼 보였다(C4cd 계획 확인). 순수 색 `UiTheme.SwitchTrack(켜짐, 누를 수 있음)`·`SwitchKnob(누를 수 있음)`(잠기면 판 색 쪽으로 섞어 흐리게 — 불투명 그대로), `GUI/Widgets/ToggleSwitchVisual`이 잠김도 폴링해 칠한다(`Paint` — 잠김만 바뀌면 노브는 그대로).
- **정보 탭 링크 줄** — 링크 사이 '    ·    '(앞뒤 네 칸)으로 링크 넷이 줄 전체로 벌어졌고 개발자 표기가 링크 줄에 바로 붙었다(C4cd 계획 확인). `Layout/AboutText.Gap` 앞뒤 두 칸(테스트가 보게 public), `GUI/SettingsUi/AboutTabView`가 링크 줄과 개발자 표기 사이에 글 없는 빈 줄(10px — 런타임 예약 앞붙이 이름, 멱등)을 둔다. 펼친 '▸ 사용한 라이브러리' 링크 넷(ONNX Runtime Unity·UniVRM·silero-vad·Live2D Cubism)은 씬 글이 `<color=blue>`(TMP 이름 색 — 순수 파랑, 어두운 카드에서 #0000EE보다도 읽기 어렵다)라 `AboutTabView`가 배치 때 강조색으로 칠한다(순수 `AboutText.AccentLinkColor` — 색 태그 무엇이든 `UiTheme.Accent`로; 위 링크 줄·받기 동의 링크와 같은 색·같은 길, 씬·번역 표·게이트는 그대로 — 이 계획에서 정한 것). 다섯째 링크 줄 `github`(GitHub : OpenMascotAI)는 이미 런타임 링크 줄(`AboutText.LinksLine` — 강조색)이 글 전체를 다시 써 그 씬 글이 화면에 나오지 않는다. 접힌 채라 무인 캡처에는 없다 — 기동 로그 '강조색 링크 4줄'(Task 8 `$OK`)과 사용자 점검표.
- **자비스 고급 '도구 허용' 긴 줄** — 한국어 넷·영어 둘이 말줄임으로 잘렸다(C7·C8 실빌드 — 두 줄바꿈 규칙에서 같고 '전'에도 있다). 줄 폭(한국어 590px·영어 566px 안 — 계획을 쓸 때 글꼴 폭으로 쟀다)에 들게 줄인다: '마스코트 자신 — …' → '캐릭터 앱 — 보이기·숨기기, 모드·위치·캐릭터 바꾸기, 종료·재시작'(옛 이름 '마스코트'도 함께), '확인 패널에 "네, 다시 묻지 않기" 버튼 표시 — …' → '"네, 다시 묻지 않기" 버튼 보이기 — 끄면 기억한 허용도 안 써요', '파일 이름 색인 사용 — …' → '파일 이름 색인 — "찾아줘"에 바로 답해요 (기본: 내 폴더 전체)', '범위를 모든 드라이브로 넓히기 — 고정 드라이브 전체 (첫 색인 오래 걸림)' → '범위를 모든 드라이브로 넓히기 (첫 색인이 오래 걸려요)'; 영어는 채움으로(PowerShell 줄 영어도 줄인다 — 한국어 글은 그대로).
- **확인 카드는 이 창 안만(C5·C6 검토 후속 M1)** — `InlineConfirmCard.AnyOpen()`이 적어 둔 카드를 모두 세어 설정 창 밖 카드(다른 창이 `Create`로 만든 것)까지 셌다. `AnyOpen(Transform window)`로 그 창 안만(설정 창 표시기 `SettingsSaveStatusView`가 자기 창을 넘긴다), 창을 열 때 접는 카드도 이 창 안 것만.
- **자비스 배지 풍선(C5·C6 검토 후속 M9)** — 자비스 '자비스 모드 켜기' 줄 배지의 풍선이 부르는 차례(자비스 탭 Bind가 `InstallHints`보다 먼저)에 기대어 붙었다. `SaveInstantlyBadges.AddToRow`가 그 자리에서 단다(판 = 설정 창 루트 — `SettingsRootOf`).
- 무인 미리보기 `-confirmpreview close`의 그림이 볼 닫기 확인 카드 펼치기(`SettingsSaveStatusView.ShowClosePreview` — 바꾼 것이 없어도 카드를 띄운다, 누르지 않는다)도 여기 둔다(이름 배선은 Task 6).

**Files:**
- Create: `…/GUI/Widgets/ModalCardLook.cs`(+`.meta`)
- Modify: `…/Layout/UiTheme.cs`, `…/Layout/AboutText.cs`, `…/GUI/Widgets/ToggleSwitchVisual.cs`, `…/GUI/SettingsUi/SettingsSaveStatusView.cs`, `…/GUI/Widgets/InlineConfirmCard.cs`, `…/GUI/SettingsUi/SaveInstantlyBadges.cs`, `…/GUI/SettingsUi/AboutTabView.cs`, `…/GUI/SettingsUi/JarvisTabController.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구)
- Test: `…/Layout/UiThemeTests.cs`, `…/Layout/AboutTextTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

잠긴 스위치 색·가운데 카드 딤:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/UiThemeTests.cs` — `SwitchColors_DimWhenLocked_AndStayOpaque` 근처:

바꾸기 전:
```csharp
            Assert.That(UiTheme.DangerLabel(false), Is.Not.EqualTo(UiTheme.Danger));
        }
```
바꾼 뒤:
```csharp
            Assert.That(UiTheme.DangerLabel(false), Is.Not.EqualTo(UiTheme.Danger));
        }

        [Test]
        public void SwitchColors_DimWhenLocked_AndStayOpaque()
        {
            // 잠긴 하위 칸(자비스 묻기 세부·파일 색인)은 글만 회색이고 스위치는 진했다(C4cd 계획 확인 — 캐릭터 앱 C9)
            Assert.That(UiTheme.SwitchTrack(true, true), Is.EqualTo(UiTheme.Accent));
            Assert.That(UiTheme.SwitchTrack(false, true), Is.EqualTo(UiTheme.TrackOff));
            Assert.That(UiTheme.SwitchKnob(true), Is.EqualTo(Color.white), "누를 수 있으면 씬에 구운 색 그대로");
            foreach (bool on in new[] { true, false })
            {
                var live = UiTheme.SwitchTrack(on, true);
                var locked = UiTheme.SwitchTrack(on, false);
                Assert.That(locked.a, Is.EqualTo(1f).Within(0.001f), "불투명 그대로");
                Assert.That(locked, Is.Not.EqualTo(live), on ? "켜짐도 흐려진다" : "꺼짐도 흐려진다");
                Assert.That(locked.maxColorComponent, Is.LessThanOrEqualTo(live.maxColorComponent + 0.001f), "흐려질 뿐 밝아지지 않는다");
            }
            Assert.That(UiTheme.SwitchKnob(false), Is.Not.EqualTo(Color.white));
        }

        [Test]
        public void ModalDim_IsDarkEnoughToHideTheWindowBehind()
        {
            // 설정 창 가운데 확인 카드 뒤 딤 — 0.55에서는 뒤 글이 카드 가장자리 너머로 비쳤다(C5C6 캡처 — 캐릭터 앱 C9)
            Assert.That(UiTheme.ModalDim.a, Is.GreaterThanOrEqualTo(0.75f));
            Assert.That(UiTheme.ModalDim.a, Is.LessThan(1f), "창은 여전히 비쳐 보여야 어느 창의 카드인지 안다");
            Assert.That(UiTheme.ModalDim.maxColorComponent, Is.EqualTo(0f).Within(0.001f), "검은 딤");
        }
```

정보 탭 링크 사이·라이브러리 링크 색:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/AboutTextTests.cs` — «// 보이는 글(태그를 걷은 글)에 금지어·주소가 없다(개인 연락처는 '»:

바꾸기 전:
```csharp
// 보이는 글(태그를 걷은 글)에 금지어·주소가 없다(개인 연락처는 '문의' 링크 안에만), 소개 한 줄은 해요체.
```
바꾼 뒤:
```csharp
// 보이는 글(태그를 걷은 글)에 금지어·주소가 없다(개인 연락처는 '문의' 링크 안에만), 소개 한 줄은 해요체, 링크 사이는 가운뎃점 앞뒤 두 칸(캐릭터 앱 C9),
// 펼친 라이브러리 링크 줄의 씬 색(순수 파랑)은 강조색으로(캐릭터 앱 C9).
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/AboutTextTests.cs` — «Assert.That(Visible(line), Is.EqualTo("사»:

바꾸기 전:
```csharp
            Assert.That(Visible(line), Is.EqualTo("사용설명서    ·    GitHub    ·    새 버전 받기    ·    문의"));
```
바꾼 뒤:
```csharp
            Assert.That(Visible(line), Is.EqualTo("사용설명서  ·  GitHub  ·  새 버전 받기  ·  문의"));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/AboutTextTests.cs` — `LinksLine_GapKeepsTheFourLinksTogether` 근처:

바꾸기 전:
```csharp
            Assert.That(Visible(AboutText.LinksLine("en")), Is.EqualTo("Manual    ·    GitHub    ·    Get the new version    ·    Contact"));
```
바꾼 뒤:
```csharp
            Assert.That(Visible(AboutText.LinksLine("en")), Is.EqualTo("Manual  ·  GitHub  ·  Get the new version  ·  Contact"));
        }

        [Test]
        public void LinksLine_GapKeepsTheFourLinksTogether()
        {
            // 앞뒤 네 칸이던 때는 링크 넷이 줄 전체 폭으로 벌어졌다(C4cd 계획 확인 — 캐릭터 앱 C9) — 가운뎃점 앞뒤 두 칸
            Assert.That(AboutText.Gap, Is.EqualTo("  ·  "));
            Assert.That(Regex.Matches(Visible(AboutText.LinksLine("ko")), Regex.Escape(AboutText.Gap)).Count, Is.EqualTo(3));
        }

        [Test]
        public void AccentLinkColor_RepaintsTheBakedLibraryLink()
        {
            // 씬 글 그대로(MainScene 정보 카드 UniVRM 줄) — TMP 이름 색 blue는 어두운 카드에서 읽기 어렵다(C9 계획 확인)
            const string baked = "- <link=\"https://github.com/vrm-c/UniVRM\"><color=blue><u>UniVRM </u></color></link>(MIT)";
            var line = AboutText.AccentLinkColor(baked, "4DA3FF");
            Assert.That(line, Is.EqualTo("- <link=\"https://github.com/vrm-c/UniVRM\"><color=#4DA3FF><u>UniVRM </u></color></link>(MIT)"));
            Assert.That(Visible(line), Is.EqualTo(Visible(baked)), "보이는 글은 그대로");
            Assert.That(AboutText.AccentLinkColor(line, "4DA3FF"), Is.EqualTo(line), "여러 번 불러도 같다(배치는 멱등)");
            Assert.That(AboutText.AccentLinkColor("<color=#0000EE>x</color>", "4DA3FF"), Is.EqualTo("<color=#4DA3FF>x</color>"), "16진 색도");
            Assert.That(AboutText.AccentLinkColor("- ONNX (MIT)", "4DA3FF"), Is.EqualTo("- ONNX (MIT)"), "색 태그가 없으면 그대로");
            Assert.That(AboutText.AccentLinkColor(null, "4DA3FF"), Is.Null);
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.AboutTextTests|OpenMascotAI.Layout.Tests.UiThemeTests", "-testResults", "$Proj\Logs\c9_t5_red.xml", "-logFile", "$Proj\Logs\c9_t5_red.log")
Read-TestRun "$Proj\Logs\c9_t5_red.xml"
Show-CompileErrors "$Proj\Logs\c9_t5_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0117`(`'UiTheme'에는 'SwitchTrack'에 대한 정의가 포함되어 있지 않습니다.`·`…'ModalDim'…`)·`CS0117`(`'AboutText'에는 'Gap'에 대한 정의가 포함되어 있지 않습니다.` — 다른 어셈블리의 private 상수는 '없다'로 나온다 ·`'AboutText'에는 'AccentLinkColor'…`). 첫 오류 묶음에서 멈추면 일부만 나온다.

- [ ] **Step 3: 구현**

순수 색·링크 사이·라이브러리 링크 색:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTheme.cs` — `DangerLabel` 근처:

바꾸기 전:
```csharp
        public static Color DangerLabel(bool interactable) => interactable ? Danger : TextSecondary;

        // 타이포 — 크롬 UI 공통 스케일. 예외: 말풍선 응답 텍스트(talkingFontSize 사용자 설정
        // 8~72pt)·자막(SubTitle)·인트로 씬(전체 화면 자체 스케일)·TalkingPanel/TextInput 글리프.
```
바꾼 뒤:
```csharp
        public static Color DangerLabel(bool interactable) => interactable ? Danger : TextSecondary;

        /// <summary>
        /// 스위치 트랙 색 — 누를 수 있으면 켜짐 Accent·꺼짐 TrackOff, 잠겼으면(위 스위치가 꺼져 하위 칸이 잠김 — 자비스 묻기 세부·파일 색인) 그 색을 판 색(Surface) 쪽으로
        /// SwitchDimMix만큼 섞어 흐리게 한다(불투명 그대로). 글만 회색이고 스위치는 진한 채라 눌릴 것처럼 보였다(C4cd 계획 확인 — 캐릭터 앱 C9). 그리는 쪽은 ToggleSwitchVisual.
        /// </summary>
        public static Color SwitchTrack(bool on, bool interactable)
        {
            var color = on ? Accent : TrackOff;
            return interactable ? color : Color.Lerp(color, Surface, SwitchDimMix);
        }

        /// <summary>스위치 노브 색 — 누를 수 있으면 흰색(씬에 구운 색), 잠겼으면 흐린 글 색.</summary>
        public static Color SwitchKnob(bool interactable) => interactable ? Color.white : TextSecondary;

        /// <summary>잠긴 스위치 트랙을 판 색 쪽으로 섞는 비율(0 = 그대로, 1 = 판 색).</summary>
        public const float SwitchDimMix = 0.6f;

        /// <summary>
        /// 창 안 가운데 확인 카드(설정 창 '저장하지 않고 닫을까요?'·'언어 바꾸기')가 떠 있는 동안 창 전체를 덮는 딤 — 뒤 글이 거의 보이지 않게 어둡게(캐릭터 앱 C9 —
        /// C5C6 캡처: 씬 값 0.55에서는 카드 가장자리 너머로 칸 이름 첫 글자·'설정 초기화' 머리가 비쳐 카드가 반투명처럼 보였다). 그리는 쪽은 SettingsSaveStatusView.
        /// </summary>
        public static readonly Color ModalDim = new(0f, 0f, 0f, 0.8f);

        // 타이포 — 크롬 UI 공통 스케일. 예외: 말풍선 응답 텍스트(talkingFontSize 사용자 설정
        // 8~72pt)·자막(SubTitle)·인트로 씬(전체 화면 자체 스케일)·TalkingPanel/TextInput 글리프.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/AboutText.cs` — «// '▸ 사용한 라이브러리' 머리는 DetailToggleModel.F»:

바꾸기 전:
```csharp
// '▸ 사용한 라이브러리' 머리는 DetailToggleModel.FoldHeader + LibrariesLabel. 쓰는 곳: GUI/SettingsUi/AboutTabView.
// EN: Runtime copy for the About tab — title with version, one-line intro and the four links (manual, GitHub, releases, contact)
//     as TMP link tags; the developer credit and license lines are baked scene text.
// ──────────────────────────────────────────────────────────────────────────────
```
바꾼 뒤:
```csharp
// '▸ 사용한 라이브러리' 머리는 DetailToggleModel.FoldHeader + LibrariesLabel, 펼친 라이브러리 링크 줄(씬 글)의 색은 AccentLinkColor(캐릭터 앱 C9).
// 쓰는 곳: GUI/SettingsUi/AboutTabView.
// EN: Runtime copy for the About tab — title with version, one-line intro and the four links (manual, GitHub, releases, contact)
//     as TMP link tags; the developer credit and license lines are baked scene text.
// ──────────────────────────────────────────────────────────────────────────────
using System.Text.RegularExpressions;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/AboutText.cs` — `Gap` 근처:

바꾸기 전:
```csharp
        /// <summary>링크 사이 — 가운뎃점 앞뒤로 넉넉히(관리 패널은 링크 사이 28px).</summary>
        const string Gap = "    ·    ";
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 링크 사이 — 가운뎃점 앞뒤로 두 칸(관리 패널은 링크 사이 28px). 앞뒤 네 칸이던 때는 링크 넷이 줄 전체 폭으로 벌어져 한 묶음으로 보이지 않았다
        /// (C4cd 계획 확인 — 캐릭터 앱 C9).
        /// </summary>
        public const string Gap = "  ·  ";
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/AboutText.cs` — `ColorTag` 근처:

바꾸기 전:
```csharp
            => "<link=\"" + url + "\"><color=#" + ColorUtility.ToHtmlStringRGB(UiTheme.Accent) + "><u>" + label + "</u></color></link>";
    }
```
바꾼 뒤:
```csharp
            => "<link=\"" + url + "\"><color=#" + ColorUtility.ToHtmlStringRGB(UiTheme.Accent) + "><u>" + label + "</u></color></link>";

        /// <summary>TMP 색 태그 하나(이름 색·16진 색 모두) — AccentLinkColor가 바꾼다.</summary>
        static readonly Regex ColorTag = new Regex("<color=[^>]*>");

        /// <summary>
        /// 펼친 '▸ 사용한 라이브러리' 링크 줄(씬 글 — GUI/SettingsUi/AboutTabView.LibraryRows)의 색 태그를 colorHex(강조색 — 위 링크 줄·받기 동의 링크와
        /// 같은 색)로 바꾼다. 씬 글은 TMP 이름 색 blue(순수 파랑 — 어두운 카드에서 읽기 어렵다)라 런타임에 칠한다(캐릭터 앱 C9 계획 확인 — 씬은 그대로;
        /// 한글이 없는 줄이라 번역 표·문구 게이트 밖). 색 태그가 없으면 그대로, 여러 번 불러도 같다.
        /// </summary>
        public static string AccentLinkColor(string sceneText, string colorHex)
            => string.IsNullOrEmpty(sceneText) ? sceneText : ColorTag.Replace(sceneText, "<color=#" + colorHex + ">");
    }
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/ModalCardLook.cs` — 창 안 가운데 확인 카드 모양:

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/ModalCardLook.cs
// 창 안 가운데 확인 카드(창 전체를 덮는 딤 + 가운데 판 — 설정 창 '저장하지 않고 닫을까요?'·'언어 바꾸기', 대화 기록 창 삭제 확인)의 모양 손질(캐릭터 앱 C9 —
// C5C6 캡처: 카드가 반투명처럼 보이고 뒤 글이 비쳤다). 판의 첫 자식인 그림자(Alert/DialogShadow — 판보다 사방 24px 넓은 부드러운 그림자, 검정 0.5)가 판 위에
// 그려져 판을 절반쯤 어둡게 했고, 그 색이 딤(검정 0.55) 아래 창과 거의 같아 판의 경계가 사라졌다 — 판 둘레 그림자 띠 너머로 칸 이름 첫 글자·카드 머리가 비쳤다.
// 딤은 더 어둡게(Layout/UiTheme.ModalDim), 그림자는 끈다(딤 위 카드에는 그림자가 필요 없다 — 바탕화면 위에 뜨는 팝업의 그림자는 그대로 둔다).
// 씬은 고치지 않는다(색과 SetActive만 — 투명 창 알파 0 프레임 금지와 상관없는 불투명 딤). 멱등.
// 부르는 곳: GUI/SettingsUi/SettingsSaveStatusView.Bind(닫기 확인 카드 — 언어 바꾸기 카드는 그것을 복제해 물려받는다), GUI/Log/LogController(대화 기록 삭제 확인 카드).
// EN: Look of an in-window modal card — a darker full-window dim and no shadow drawn over the card body (the shadow is the panel's
//     first child, so it darkened the panel to the dim's colour and the card looked see-through).
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>창 안 가운데 확인 카드 모양(런타임, 멱등).</summary>
    public static class ModalCardLook
    {
        /// <summary>판 위에 그려지는 그림자 — 딤 루트 기준 경로(알림 팝업 프리팹 AlartDimmer 구조).</summary>
        public const string ShadowPath = "Alert/DialogShadow";

        /// <summary>
        /// dimRoot(창 전체를 덮는 딤 — Image가 붙은 카드 루트)의 딤 색을 UiTheme.ModalDim으로 바꾸고 판 위 그림자를 끈다. 딤 Image가 없으면 아무것도 하지 않고 false.
        /// </summary>
        public static bool Apply(GameObject dimRoot)
        {
            var dim = dimRoot != null ? dimRoot.GetComponent<Image>() : null;
            if (dim == null) return false;
            dim.color = UiTheme.ModalDim;
            var shadow = dimRoot.transform.Find(ShadowPath);
            if (shadow != null && shadow.gameObject.activeSelf) shadow.gameObject.SetActive(false);
            return true;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/ModalCardLook.cs.meta`:

```
fileFormatVersion: 2
guid: 3289d22ab949478ba9f3b220dceec8aa
```

닫기 확인 카드에 적용·확인 카드는 이 창 안만·무인 미리보기 펼치기:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs` — «// 글은 Settings/ConfirmText)로 먼저 묻는다(§9-2»:

바꾸기 전:
```csharp
// 글은 Settings/ConfirmText)로 먼저 묻는다(§9-2 — 처음 물을 때 만든다).
```
바꾼 뒤:
```csharp
// 글은 Settings/ConfirmText)로 먼저 묻는다(§9-2 — 처음 물을 때 만든다). 두 카드는 불투명 판으로 보이게 딤을 더 어둡게 하고 판 위 그림자를 끈다(Bind 때 한 번 —
// GUI/Widgets/ModalCardLook, 캐릭터 앱 C9: 반투명처럼 보여 뒤 글이 비쳤다). 인라인 확인 카드는 이 창 안의 것만 센다(C5·C6 검토 후속 M1).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs` — «_alert.SetActive(false);»:

바꾸기 전:
```csharp
                _alert.SetActive(false);
                WireAlertButton(KeepName, HideAlert);
```
바꾼 뒤:
```csharp
                _alert.SetActive(false);
                ModalCardLook.Apply(_alert);   // 불투명 판으로 — 언어 바꾸기 카드는 이 카드를 복제해 물려받는다(캐릭터 앱 C9)
                WireAlertButton(KeepName, HideAlert);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs` — «switch (SettingsFooterModel.CloseStep(Al»:

바꾸기 전:
```csharp
            switch (SettingsFooterModel.CloseStep(AlertVisible, InlineConfirmCard.AnyOpen(), fromEscape))
```
바꾼 뒤:
```csharp
            switch (SettingsFooterModel.CloseStep(AlertVisible, InlineConfirmCard.AnyOpen(transform), fromEscape))
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs` — `FoldConfirmCards` 근처:

바꾸기 전:
```csharp
        /// 적어 둔 인라인 확인 카드(InlineConfirmCard.Tracked)를 접는다 — onlyShown이면 지금 화면에 펼쳐진 것만(Esc), 아니면 펼쳐 둔 것 모두(창을 열 때 — 다른 탭에 펼쳐 둔
        /// 카드도). 단계 표지가 있는 카드는 상황으로 접는다(SettingLevelTag.SetContext — 그냥 SetActive(false)면 보기를 '고급'으로 바꿀 때 기억해 둔 상황으로 되살아난다).
        /// </summary>
        void FoldConfirmCards(bool onlyShown)
        {
            foreach (var card in InlineConfirmCard.Tracked)
            {
```
바꾼 뒤:
```csharp
        /// 적어 둔 인라인 확인 카드(InlineConfirmCard.Tracked) 가운데 이 창(설정 창) 안의 것을 접는다 — onlyShown이면 지금 화면에 펼쳐진 것만(Esc), 아니면 펼쳐 둔 것 모두
        /// (창을 열 때 — 다른 탭에 펼쳐 둔 카드도). 단계 표지가 있는 카드는 상황으로 접는다(SettingLevelTag.SetContext — 그냥 SetActive(false)면 보기를 '고급'으로 바꿀 때
        /// 기억해 둔 상황으로 되살아난다). 다른 창의 카드는 건드리지 않는다(C5·C6 검토 후속 M1 — 캐릭터 앱 C9).
        /// </summary>
        void FoldConfirmCards(bool onlyShown)
        {
            foreach (var card in InlineConfirmCard.Tracked)
            {
                if (!card.transform.IsChildOf(transform)) continue;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs` — «confirmOpen: InlineConfirmCard.AnyOpen()»:

바꾸기 전:
```csharp
                confirmOpen: InlineConfirmCard.AnyOpen(),   // 펼친 확인 카드에 [취소]가 따로 있다 — 하단 [취소]까지 두 벌로 보이지 않게(스펙 §9-1 ⑥⑩)
```
바꾼 뒤:
```csharp
                confirmOpen: InlineConfirmCard.AnyOpen(transform),   // 펼친 확인 카드에 [취소]가 따로 있다 — 하단 [취소]까지 두 벌로 보이지 않게(스펙 §9-1 ⑥⑩)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs` — `ShowClosePreview` 근처:

바꾸기 전:
```csharp
            _alert.SetActive(true);
        }
```
바꾼 뒤:
```csharp
            _alert.SetActive(true);
        }

        /// <summary>
        /// 무인 미리보기(-confirmpreview close — 캐릭터 앱 C9): 바꾼 것이 없어도 '저장하지 않고 닫을까요?' 카드를 띄운다(누르지 않는다 — 접는 것은 HideAlert). 카드가 없는 씬이면 false.
        /// </summary>
        public bool ShowClosePreview()
        {
            if (_alert == null) return false;
            ShowAlert();
            return true;
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/InlineConfirmCard.cs` — «// 표시기가 적어 둔 카드(Tracked)를 접는다(C5·C6 검토 후»:

바꾸기 전:
```csharp
// 표시기가 적어 둔 카드(Tracked)를 접는다(C5·C6 검토 후속 I2 — 펼친 채 창을 닫으면 다음에 열 때도 펼쳐져 하단 [확인]·[취소]가 숨은 채였다).
```
바꾼 뒤:
```csharp
// 표시기가 적어 둔 카드(Tracked)를 접는다(C5·C6 검토 후속 I2 — 펼친 채 창을 닫으면 다음에 열 때도 펼쳐져 하단 [확인]·[취소]가 숨은 채였다). 둘 다 그 창 안의
// 카드만 본다(AnyOpen의 창 인자 — C5·C6 검토 후속 M1, 캐릭터 앱 C9).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/InlineConfirmCard.cs` — `AnyOpen` 근처:

바꾸기 전:
```csharp
        /// 적어 둔 확인 카드 가운데 지금 화면에 펼쳐진 것(activeInHierarchy — 보고 있는 탭의 펼친 카드만 그렇다: 다른 탭 페이지·닫힌 창·보기로 숨긴 카드는 아니다)이
        /// 있는가. 하단 줄 표시기(SettingsSaveStatusView)가 조작 직후·1초마다 부른다.
        /// </summary>
        public static bool AnyOpen()
        {
            for (int i = 0; i < s_tracked.Count; i++)
                if (s_tracked[i] != null && s_tracked[i].activeInHierarchy) return true;
            return false;
        }
```
바꾼 뒤:
```csharp
        /// 적어 둔 확인 카드 가운데 window 안(그 창 루트의 자손 — null이면 어느 창이든)에서 지금 화면에 펼쳐진 것(activeInHierarchy — 보고 있는 탭의 펼친 카드만
        /// 그렇다: 다른 탭 페이지·닫힌 창·보기로 숨긴 카드는 아니다)이 있는가. 하단 줄 표시기(SettingsSaveStatusView)가 설정 창 루트를 넘겨 조작 직후·1초마다 부른다 —
        /// 다른 창이 Create로 만든 카드는 세지 않는다(C5·C6 검토 후속 M1 — 캐릭터 앱 C9: 전에는 적어 둔 카드를 모두 셌다).
        /// </summary>
        public static bool AnyOpen(Transform window)
        {
            for (int i = 0; i < s_tracked.Count; i++)
                if (IsOpenIn(s_tracked[i], window)) return true;
            return false;
        }

        /// <summary>card가 window 안(null이면 어디든)에서 지금 화면에 펼쳐져 있는가.</summary>
        static bool IsOpenIn(GameObject card, Transform window)
            => card != null && card.activeInHierarchy && (window == null || card.transform.IsChildOf(window));
```

잠긴 스위치 칠하기:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/ToggleSwitchVisual.cs` — «// EN: Draws a uGUI Toggle as a track+kn»:

바꾸기 전:
```csharp
// EN: Draws a uGUI Toggle as a track+knob switch. Baked into scene/prefabs with serialized refs;
//     reacts to onValueChanged and polls isOn in LateUpdate to catch SetIsOnWithoutNotify.
```
바꾼 뒤:
```csharp
// 잠긴 스위치(interactable이 꺼짐 — 위 스위치가 꺼진 하위 칸)는 트랙·노브를 흐리게 칠한다(Layout/UiTheme.SwitchTrack·SwitchKnob — 캐릭터 앱 C9: 글만 회색이고
// 스위치는 진했다). Toggle의 색 전환은 옛 체크 상자 배경을 칠해 스위치에는 닿지 않는다 — 잠김도 LateUpdate가 폴링한다.
// EN: Draws a uGUI Toggle as a track+knob switch. Baked into scene/prefabs with serialized refs;
//     reacts to onValueChanged and polls isOn (and interactable, to dim a locked switch) in LateUpdate.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/ToggleSwitchVisual.cs` — «bool _lastOn;                 // LateUpd»:

바꾸기 전:
```csharp
        bool _lastOn;                 // LateUpdate 폴링이 비교할 직전 isOn
        // 6차 F13: 창이 넓어져 스위치를 키웠다(구 38×20 / 노브 14). 이 값들은 씬의
```
바꾼 뒤:
```csharp
        bool _lastOn;                 // LateUpdate 폴링이 비교할 직전 isOn
        bool _lastInteractable = true; // LateUpdate 폴링이 비교할 직전 누를 수 있음(잠긴 스위치를 흐리게 — 캐릭터 앱 C9)
        Image _knobImage;             // 노브 색(잠기면 흐리게) — _knob에서 처음 칠할 때 찾는다
        // 6차 F13: 창이 넓어져 스위치를 키웠다(구 38×20 / 노브 14). 이 값들은 씬의
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/ToggleSwitchVisual.cs` — `Paint` 근처:

바꾸기 전:
```csharp
            if (_toggle != null && _toggle.isOn != _lastOn) Refresh(false);
```
바꾼 뒤:
```csharp
            if (_toggle == null) return;
            if (_toggle.isOn != _lastOn) Refresh(false);
            else if (_toggle.IsInteractable() != _lastInteractable) Paint();   // 잠김만 바뀌면 색만(노브 슬라이드는 그대로)
        }

        /// <summary>트랙·노브 색 — 켜짐·꺼짐 × 누를 수 있음·잠김(UiTheme.SwitchTrack·SwitchKnob). 참조 결손이면 아무것도 하지 않는다.</summary>
        void Paint()
        {
            if (_toggle == null || _track == null) return;
            bool live = _toggle.IsInteractable();
            _lastInteractable = live;
            _track.color = UiTheme.SwitchTrack(_toggle.isOn, live);
            if (_knobImage == null && _knob != null) _knobImage = _knob.GetComponent<Image>();
            if (_knobImage != null) _knobImage.color = UiTheme.SwitchKnob(live);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/ToggleSwitchVisual.cs` — «_track.color = on ? UiTheme.Accent : UiT»:

바꾸기 전:
```csharp
            _track.color = on ? UiTheme.Accent : UiTheme.TrackOff;
```
바꾼 뒤:
```csharp
            Paint();
```

자비스 배지 풍선은 `AddToRow`가:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveInstantlyBadges.cs` — «// (AddToRow — 씬 배지를 복제해 스위치 바로 왼쪽에; 그 줄»:

바꾸기 전:
```csharp
// (AddToRow — 씬 배지를 복제해 스위치 바로 왼쪽에; 그 줄은 [확인] 없이 바로 저장한다), 표정·모션 설정 창 제목 줄 오른쪽 끝에도 같은 배지와 풍선을 붙인다(AddToTitle —
```
바꾼 뒤:
```csharp
// (AddToRow — 씬 배지를 복제해 스위치 바로 왼쪽에, 풍선도 그 자리에서 단다: 전에는 부르는 차례(자비스 탭 Bind가 InstallHints보다 먼저)에 기대어 붙었다 — C5·C6 검토
// 후속 M9, 캐릭터 앱 C9; 그 줄은 [확인] 없이 바로 저장한다), 표정·모션 설정 창 제목 줄 오른쪽 끝에도 같은 배지와 풍선을 붙인다(AddToTitle —
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveInstantlyBadges.cs` — `AddToRow` 근처:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
        /// 스위치 줄(row — 자비스 ToggleTemplate 복제) 오른쪽, 스위치 바로 왼쪽에 '바로 저장' 배지를 붙이고 풍선 도움말을 단다(판 = 그 줄이 든 설정 창 루트 — InstallHints와
        /// 같은 판, 멱등 — 이미 있으면 그것). 모양은 설정 창의 씬 배지를 복제해 같게 하고(둥근 강조색 알약 — 가로 묶음·크기 맞춤으로 글 길이를 따른다), 글은 지금 언어로
        /// 다시 쓴다(SettingsLayoutSpec.SaveInstantlyBadge). 줄 라벨은 배지 자리만큼 오른쪽을 비운다. 씬 배지를 찾지 못하면 경고 한 줄과 null(줄은 그대로).
        /// </summary>
        public static RectTransform AddToRow(RectTransform row)
        {
            if (row == null) return null;
            var existing = row.Find(BadgeName) as RectTransform;
            if (existing != null) return existing;
            var root = SettingsRootOf(row);
            var source = root != null ? FindSceneBadge(root) : null;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveInstantlyBadges.cs` — «badge.gameObject.SetActive(true);»:

바꾸기 전:
```csharp
            badge.gameObject.SetActive(true);
            return badge;
```
바꾼 뒤:
```csharp
            badge.gameObject.SetActive(true);
            HoverHint.Attach(badge, root as RectTransform, Loc.T(Tip));   // 판 = 설정 창(InstallHints와 같다 — 다시 달아도 같은 값)
            return badge;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveInstantlyBadges.cs` — `SettingsRootOf` 근처:

바꾸기 전:
```csharp
            for (var t = row; t != null; t = t.parent)
            {
                var area = t.Find("ContentArea");
                if (area == null) continue;
                foreach (var r in area.GetComponentsInChildren<RectTransform>(true))
                    if (r.name == BadgeName && r.parent != null && r.parent.name == "CardHeader") return r;
                return null;
            }
```
바꾼 뒤:
```csharp
            var root = SettingsRootOf(row);
            var area = root != null ? root.Find("ContentArea") : null;
            if (area == null) return null;
            foreach (var r in area.GetComponentsInChildren<RectTransform>(true))
                if (r.name == BadgeName && r.parent != null && r.parent.name == "CardHeader") return r;
            return null;
        }

        /// <summary>from(또는 그 조상) 가운데 ContentArea를 직계 자식으로 둔 첫 오브젝트 — 설정 창 루트(SettingPanel). 없으면 null.</summary>
        static Transform SettingsRootOf(Transform from)
        {
            for (var t = from; t != null; t = t.parent)
                if (t.Find("ContentArea") != null) return t;
```

정보 탭 빈 줄·라이브러리 링크 넷을 강조색으로(기동 로그에 '강조색 링크 4줄'):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs` — «// → 개발자 표기(name) → 라이선스 두 줄(License) → »:

바꾸기 전:
```csharp
// → 개발자 표기(name) → 라이선스 두 줄(License) → '▸ 사용한 라이브러리'(Use License 줄을 접힘 머리로 — 누르면 라이브러리 넷이 펼쳐진다. 펼친 줄은 엔진·부품 이름이라
// 화면 글 검사 밖 UiTextRole.Detail, 관리 패널의 접힌 '사용한 라이브러리와 모델'과 같다). 옛 '문의' 머리와 주소 줄(email)은 숨긴다 — 개인 연락처는 '문의' 링크로만.
```
바꾼 뒤:
```csharp
// → 빈 줄(런타임 칸 — 캐릭터 앱 C9: 개발자 표기가 링크 줄에 바로 붙었다)
// → 개발자 표기(name) → 라이선스 두 줄(License) → '▸ 사용한 라이브러리'(Use License 줄을 접힘 머리로 — 누르면 라이브러리 넷이 펼쳐진다. 펼친 줄은 엔진·부품 이름이라
// 화면 글 검사 밖 UiTextRole.Detail, 관리 패널의 접힌 '사용한 라이브러리와 모델'과 같다; 링크 색은 씬 글의 순수 파랑 대신 강조색 — AboutText.AccentLinkColor,
// 캐릭터 앱 C9). 옛 '문의' 머리와 주소 줄(email)은 숨긴다 — 개인 연락처는 '문의' 링크로만.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs` — `IntroName` 근처:

바꾸기 전:
```csharp
        public const string IntroName = SettingLevels.RuntimeRowPrefix + "AboutIntro";
        /// <summary>접히는 라이브러리 줄(씬의 링크 줄 넷 — 이름 그대로).</summary>
```
바꾼 뒤:
```csharp
        public const string IntroName = SettingLevels.RuntimeRowPrefix + "AboutIntro";
        /// <summary>링크 줄과 개발자 표기 사이 빈 줄 이름(카드 직계 자식 — 런타임 예약 앞붙이, 캐릭터 앱 C9).</summary>
        public const string GapName = SettingLevels.RuntimeRowPrefix + "AboutGap";
        /// <summary>그 빈 줄 높이(px) — 카드 세로 레이아웃의 줄 사이(2px)에 더해진다.</summary>
        const float GapHeight = 10f;
        /// <summary>접히는 라이브러리 줄(씬의 링크 줄 넷 — 이름 그대로).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs` — «int at = profile.GetSiblingIndex() + 1;»:

바꾸기 전:
```csharp
            int at = profile.GetSiblingIndex() + 1;
            foreach (var t in new Transform[] { title.transform, intro.transform, links.transform, developer.transform, license.transform, fold.transform })
                t.SetSiblingIndex(at++);
            var libs = new System.Collections.Generic.List<GameObject>();
            foreach (var name in LibraryRows)
            {
                var row = card.Find(name);
                if (row == null) continue;
                row.SetSiblingIndex(at++);
                UiTextRole.Mark(row.gameObject, UiTextRole.Kind.Detail);   // 엔진·부품 이름 — 펼쳐도 기본 화면 글 검사 밖(관리 패널 data-detail과 같다)
```
바꾼 뒤:
```csharp
            var gap = EnsureGap(card);   // 개발자 표기가 링크 줄에 바로 붙었다(C4cd 계획 확인 — 캐릭터 앱 C9)
            int at = profile.GetSiblingIndex() + 1;
            foreach (var t in new Transform[] { title.transform, intro.transform, links.transform, gap, developer.transform, license.transform, fold.transform })
                t.SetSiblingIndex(at++);
            var libs = new System.Collections.Generic.List<GameObject>();
            string accent = ColorUtility.ToHtmlStringRGB(UiTheme.Accent);
            int accented = 0;
            foreach (var name in LibraryRows)
            {
                var row = card.Find(name);
                if (row == null) continue;
                row.SetSiblingIndex(at++);
                UiTextRole.Mark(row.gameObject, UiTextRole.Kind.Detail);   // 엔진·부품 이름 — 펼쳐도 기본 화면 글 검사 밖(관리 패널 data-detail과 같다)
                if (row.TryGetComponent(out TMP_Text rowText))
                {
                    rowText.text = AboutText.AccentLinkColor(rowText.text, accent);   // 씬 글의 순수 파랑 → 위 링크 줄과 같은 강조색(C9 계획 확인)
                    if (rowText.text.Contains("<color=#" + accent + ">")) accented++;
                }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs` — `EnsureGap` 근처:

바꾸기 전:
```csharp
            Debug.Log("[SettingsView] 정보 탭 배치 — 이름과 버전·소개·링크 넷·개발자 표기·라이선스·'사용한 라이브러리' 접힘(" + _libraries.Length + "줄)");
```
바꾼 뒤:
```csharp
            Debug.Log("[SettingsView] 정보 탭 배치 — 이름과 버전·소개·링크 넷·개발자 표기·라이선스·'사용한 라이브러리' 접힘(" + _libraries.Length
                      + "줄 — 강조색 링크 " + accented + "줄)");
        }

        /// <summary>
        /// 링크 줄과 개발자 표기 사이 빈 줄 — 글 없는 칸 하나(높이 GapHeight). 카드 세로 레이아웃은 줄 높이를 정하지 않아(자식 높이 그대로) 칸의 높이가 그대로 틈이 된다.
        /// 이미 있으면 그것을 쓴다(멱등).
        /// </summary>
        static Transform EnsureGap(Transform card)
        {
            var gap = card.Find(GapName);
            if (gap != null) return gap;
            var go = new GameObject(GapName, typeof(RectTransform), typeof(LayoutElement));
            go.layer = card.gameObject.layer;
            go.transform.SetParent(card, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(0f, GapHeight);
            var element = go.GetComponent<LayoutElement>();
            element.minHeight = GapHeight;
            element.preferredHeight = GapHeight;
            return go.transform;
```

자비스 '도구 허용' 긴 줄 넷과 배지 주석:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «// 이 줄은 [확인] 없이 바로 저장한다(SetMaster) — 줄 옆»:

바꾸기 전:
```csharp
            // 이 줄은 [확인] 없이 바로 저장한다(SetMaster) — 줄 옆(스위치 바로 왼쪽)에 '바로 저장' 표시를 단다(캐릭터 앱 C5, 스펙 §3-3·§9-1 ⑦ — 풍선 도움말은
            // UiRuntimeBootstrap이 다른 배지와 함께 SaveInstantlyBadges.InstallHints로). 그래서 아래 안내 줄은 "바로 저장돼요"를 되풀이하지 않고 다른 길만 알린다.
```
바꾼 뒤:
```csharp
            // 이 줄은 [확인] 없이 바로 저장한다(SetMaster) — 줄 옆(스위치 바로 왼쪽)에 '바로 저장' 표시와 풍선 도움말을 단다(캐릭터 앱 C5, 스펙 §3-3·§9-1 ⑦ — 풍선은
            // AddToRow가 그 자리에서 단다: 캐릭터 앱 C9, C5·C6 검토 후속 M9). 그래서 아래 안내 줄은 "바로 저장돼요"를 되풀이하지 않고 다른 길만 알린다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «ToggleRow(Loc.T("마스코트 자신 — 창 보이기·숨기기, 모드»:

바꾸기 전:
```csharp
            ToggleRow(Loc.T("마스코트 자신 — 창 보이기·숨기기, 모드 전환, 위치 옮기기, 캐릭터 바꾸기, 종료·재시작"),
```
바꾼 뒤:
```csharp
            ToggleRow(Loc.T("캐릭터 앱 — 보이기·숨기기, 모드·위치·캐릭터 바꾸기, 종료·재시작"),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «ToggleRow(Loc.T("확인 패널에 \"네, 다시 묻지 않기\" »:

바꾸기 전:
```csharp
            ToggleRow(Loc.T("확인 패널에 \"네, 다시 묻지 않기\" 버튼 표시 — 끄면 기억한 허용도 적용하지 않음"),
```
바꾼 뒤:
```csharp
            ToggleRow(Loc.T("\"네, 다시 묻지 않기\" 버튼 보이기 — 끄면 기억한 허용도 안 써요"),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «ToggleRow(Loc.T("파일 이름 색인 사용 — \"찾아줘\"가 »:

바꾸기 전:
```csharp
            ToggleRow(Loc.T("파일 이름 색인 사용 — \"찾아줘\"가 미리 만든 색인에서 즉시 답해요 (기본: 내 폴더 전체)"),
                () => A.jarvis.fileIndexOn, v => A.jarvis.fileIndexOn = v, onChanged: _fileIndexGroup.SetEnabled);
            AddChild(_fileIndexGroup, Loc.T("범위를 모든 드라이브로 넓히기 — 고정 드라이브 전체 (첫 색인 오래 걸림)"),
```
바꾼 뒤:
```csharp
            ToggleRow(Loc.T("파일 이름 색인 — \"찾아줘\"에 바로 답해요 (기본: 내 폴더 전체)"),
                () => A.jarvis.fileIndexOn, v => A.jarvis.fileIndexOn = v, onChanged: _fileIndexGroup.SetEnabled);
            AddChild(_fileIndexGroup, Loc.T("범위를 모든 드라이브로 넓히기 (첫 색인이 오래 걸려요)"),
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.AboutTextTests|OpenMascotAI.Layout.Tests.UiThemeTests", "-testResults", "$Proj\Logs\c9_t5.xml", "-logFile", "$Proj\Logs\c9_t5.log")
Read-TestRun "$Proj\Logs\c9_t5.xml"
Show-CompileErrors "$Proj\Logs\c9_t5.log"
```

Expected: `total=18 passed=18 failed=0`(AboutTextTests 7 + UiThemeTests 11), `error CS` 없음(설정 창 표시기·위젯·정보·자비스 탭까지 컴파일된다).

- [ ] **Step 5: 번역 표 — `sync` 한 번, 채움 하나, 게이트**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +4 −4 → 1097개`, `web: +0 −0 → 1702개`. 지운 것은 자비스 '도구 허용' 옛 줄 넷, 더한 것은 새 줄 넷. 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c9_t5_client.json`(영어 — 566px 안; PowerShell 줄은 한국어가 그대로라 이미 있는 키의 영어만 줄인다):

```json
{
  "캐릭터 앱 — 보이기·숨기기, 모드·위치·캐릭터 바꾸기, 종료·재시작": "This app - show/hide, modes, position, character, quit",
  "\"네, 다시 묻지 않기\" 버튼 보이기 — 끄면 기억한 허용도 안 써요": "Show \"Don't ask again\" - off ignores saved choices",
  "파일 이름 색인 — \"찾아줘\"에 바로 답해요 (기본: 내 폴더 전체)": "File index - instant \"find\" (default: user folder)",
  "범위를 모든 드라이브로 넓히기 (첫 색인이 오래 걸려요)": "All fixed drives (first indexing is slow)",
  "PowerShell·명령 실행·실행 파일 쓰기(파일 보호 포함)": "PowerShell, commands, writing .exe files (incl. protected)"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c9_t5_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 5개 채움`, `[]`, `OK`, `위반 3건 · 기준치 0건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`(그대로).

- [ ] **Step 6: 커밋**

커밋 메시지 `c9_t5_msg.txt`:

```text
fix(client): 설정 창 손질 — 가운데 확인 카드를 불투명 판으로(판 위에 그려지던 첫 자식 그림자를 끄고 딤을 0.8로 — ModalCardLook·UiTheme.ModalDim, C5C6 캡처: 뒤 글이 비쳤다), 잠긴 하위 칸의 스위치도 흐리게(UiTheme.SwitchTrack·SwitchKnob·ToggleSwitchVisual이 잠김도 폴링), 정보 탭 링크 사이 두 칸(AboutText.Gap)과 개발자 표기 앞 빈 줄, 펼친 '사용한 라이브러리' 링크 넷의 씬 색(순수 파랑)을 강조색으로(AboutText.AccentLinkColor — 위 링크 줄·동의 링크와 같은 색, 씬은 그대로), 자비스 고급 '도구 허용' 긴 줄 넷(한국어)·둘(영어)을 줄 폭에 들게, 확인 카드는 설정 창 안만 센다(InlineConfirmCard.AnyOpen(window) — C5·C6 검토 후속 M1), 자비스 배지 풍선은 AddToRow가 그 자리에서(M9), 무인 미리보기용 닫기 확인 펼치기(ShowClosePreview), 번역 표 sync — 캐릭터 앱 C9

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/ModalCardLook.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/ModalCardLook.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTheme.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/AboutText.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/ToggleSwitchVisual.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/InlineConfirmCard.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveInstantlyBadges.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/UiThemeTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/AboutTextTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json
git status --short
git commit -F "<스크래치>\c9_t5_msg.txt"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---
### Task 6: 대화 기록 창과 글리프 — 삭제 확인 카드 머리·한 건과 세션 글(C7·C8 검토 후속 I-4)·불투명 판, 'Show chat only' 영어, '↗'를 글 색 단색으로, 무인 미리보기 `close`·`logdelete`, `-hangulbreak` 로그·에디터(M-10)

- **삭제 확인 카드 머리** — 대화 기록 창의 확인 카드(`LogPanel/AllDeleteAlert` — 툴바 [전체 삭제]·말풍선 우클릭·왼쪽 목록 우클릭이 함께 쓴다) 머리가 알림 팝업 프리팹의 '알림'이었다. 그 카드를 연 버튼·메뉴 이름으로(`Layout/LogDeletePrompt.Title` — `AllTitle` '전체 삭제'·`OneTitle`·`SessionTitle` '이 대화 삭제'; 메뉴 항목도 같은 상수를 쓴다 — 실패 알림 제목과 같은 규칙). 카드는 Task 5의 불투명 판(`ModalCardLook`)으로.
- **한 건과 세션 글(I-4)** — 기록 한 건은 로그 한 줄(내 말과 그 답 — `LogController.Rows`가 한 항목에 두 말풍선을 쌓는다)인데 한 건 삭제 확인이 "이 대화를 지울까요?"라 왼쪽 목록의 세션 삭제("이 대화를 목록에서 지울까요?")와 겹쳤고, 영어는 메뉴 "Delete this entry"·카드 "Delete this conversation?"로 어긋났으며, 세션 쪽 '목록에서 지울까요'는 영구 삭제를 가볍게 들리게 했다. 한 건 = **'대화 한 건 삭제'**(메뉴·카드 머리 — 옛 '대화 삭제', 영어 그대로 "Delete this entry") + "이 대화 한 건(내 말과 그 답)을 지울까요?\n여기서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요.", 세션 = "이 대화를 지울까요?\n이 대화의 모든 말과 거기서 뽑아낸 기억이 지워지고 되돌릴 수 없어요."(런타임 글 — 베이크 없음). 대화 기록 창 주석 셋(옛 트레이 '로그'·옛 새 대화 길·합니다체 인용 — C7·C8 검토 후속 M-11)도 같은 파일이라 여기서.
- **'Show chat only'** — 대화 기록 창 툴바 영어 'Show chat only'가 'Show chat…'으로 잘렸다(C7·C8 실빌드). 영어만 'Chat only'(한국어 '대화만 보기' 그대로 — 채움; 설명서 영어 이름은 덩어리 3 목록에).
- **'↗'** — 서버 연결·업데이트 탭과 시작 화면의 바깥 링크 표시 '↗'가 본문 글꼴(Galmuri11)에 없어 TMP 기본 스프라이트(컬러 이모지 — 파란 그림 글자)로 그려졌다. TMP 설정의 일반 대체 글꼴(`m_fallbackFontAssets`)에 GalmuriMono9 SDF(그 글자가 있는 단색 글꼴 — 글 색을 따른다)를 둔다. 손 편집 한 줄(베이커가 없는 설정 값 — C7·C8 Task 1의 한글 줄바꿈 줄과 같은 꼴). 글꼴 에셋은 고치지 않는다(`Assets/Fonts`는 저장소 밖 — 준비 Step 3이 GUID를 확인했다). 기본 스프라이트에 있던 다른 그림 글자 열하나(↔↕↖↘↙↩↪☎♀♂♨)도 이제 GalmuriMono9로 단색이 된다 — UI 글에는 '↗'뿐이다(계획을 쓸 때 셌다). 곁효과 하나: 접힘 표시는 글꼴(대체 글꼴 포함)이 ▸·▾를 그리면 그것을, 아니면 ▶·▼를 쓰는데(`DetailToggle.DrawsSmallGlyphs`) 이 대체 글꼴이 ▸·▾를 그려 '▸ 자세히'·'▸ 사용한 라이브러리' 등이 원래 뜻한 작은 삼각형이 된다(전에는 큰 ▶·▼ — 계획 확인 캡처). '→'로 바꾸는 안은 관리 패널이 '↗'를 쓰므로 하지 않는다(이 계획에서 정한 것).
- **무인 미리보기 둘** — `-confirmpreview close`(설정 창 '저장하지 않고 닫을까요?' — Task 5의 `ShowClosePreview`로 띄워 찍고 접기만)·`logdelete`(대화 기록 [전체 삭제] 확인 — 툴바 [전체 삭제]와 같은 길로 띄우고 [취소]와 같은 길로 접는다, 아무것도 지우지 않는다)를 이름 표(`Settings/UiDebugArgs.ConfirmPreviewNames`)와 배선(`UiRuntimeBootstrap.DebugArgs`)에.
- **`-hangulbreak`(M-10)** — 인자가 없어도 매 기동 TMP 설정을 읽고 `[DebugArgs]` 로그 한 줄을 남겼다. 로그는 인자가 있거나 확인 실행(`-uitextdump` — Task 8이 이 줄로 실빌드의 현대 규칙을 본다)일 때만, 에디터에서는 바꾸지 않는다(에셋의 메모리 값이 플레이 모드 뒤에도 남는다 — `#if UNITY_EDITOR`).

**Files:**
- Modify: `…/Layout/LogDeletePrompt.cs`, `…/GUI/Log/LogController.cs`·`.Deletion.cs`·`.Sessions.cs`, `OpenMascotAI_Client/Assets/TextMesh Pro/Resources/TMP Settings.asset`(한 줄), `…/Settings/UiDebugArgs.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구)
- Test: `…/Layout/LogDeletePromptTests.cs`, `…/Settings/HangulLineBreakTests.cs`, `…/Settings/UiDebugArgsTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

카드 머리 = 연 버튼·메뉴 이름, 한 건과 세션 글:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/LogDeletePromptTests.cs` — «StringAssert.Contains("이 대화에서 뽑아낸 기억도 함께»:

바꾸기 전:
```csharp
            StringAssert.Contains("이 대화에서 뽑아낸 기억도 함께 지워", LogDeletePrompt.OneMessage);
```
바꾼 뒤:
```csharp
            StringAssert.Contains("여기서 뽑아낸 기억도 함께 지워", LogDeletePrompt.OneMessage);
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/LogDeletePromptTests.cs` — `Title_IsTheButtonOrMenuThatOpenedTheCard` 근처:

바꾸기 전:
```csharp
            }
        }
```
바꾼 뒤:
```csharp
            }
        }

        [Test]
        public void Title_IsTheButtonOrMenuThatOpenedTheCard()
        {
            // 카드 머리 = 그 카드를 연 버튼·메뉴 이름(캐릭터 앱 C9 — 옛 머리는 알림 팝업 프리팹의 '알림')
            Assert.That((LogDeletePrompt.AllTitle, LogDeletePrompt.OneTitle, LogDeletePrompt.SessionTitle), Is.EqualTo(("전체 삭제", "대화 한 건 삭제", "이 대화 삭제")));
            var p = new LogDeletePrompt();
            p.BeginAll();
            Assert.AreEqual(LogDeletePrompt.AllTitle, p.Title);
            p.BeginOne(3);
            Assert.AreEqual(LogDeletePrompt.OneTitle, p.Title);
            p.BeginSession(9);
            Assert.AreEqual(LogDeletePrompt.SessionTitle, p.Title);
            p.Answer(false);
            Assert.AreEqual(LogDeletePrompt.AllTitle, p.Title, "답한 뒤에는 전체 삭제 카드");
        }

        [Test]
        public void OneAndSession_SayWhatIsDeleted()
        {
            // 한 건 = 로그 한 줄(내 말과 그 답), 세션 = 그 대화의 모든 말 — 글로 가른다(캐릭터 앱 C9 — C7·C8 검토 후속 I-4)
            StringAssert.StartsWith("이 대화 한 건(내 말과 그 답)을 지울까요?", LogDeletePrompt.OneMessage);
            StringAssert.Contains("이 대화의 모든 말", LogDeletePrompt.SessionMessage);
            StringAssert.DoesNotContain("목록에서", LogDeletePrompt.SessionMessage, "영구 삭제를 가볍게 들리게 하지 않는다");
            Assert.That(LogDeletePrompt.OneMessage.Split('\n')[0], Is.Not.EqualTo(LogDeletePrompt.SessionMessage.Split('\n')[0]));
        }
```

TMP 설정의 일반 대체 글꼴:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/HangulLineBreakTests.cs` — «// (SettingsLayoutSpec.FitTexts)가 안내 글 여»:

바꾸기 전:
```csharp
// (SettingsLayoutSpec.FitTexts)가 안내 글 여덟 곳만 가리키는지 본다. 설정 파일은 YAML 글로 읽는다(이 테스트 어셈블리는 TextMeshPro를 참조하지 않는다).
// EN: Pins the modern Hangul line-breaking flag in TMP Settings, the spaced anisotropic label and the hint-box fit table.
```
바꾼 뒤:
```csharp
// (SettingsLayoutSpec.FitTexts)가 안내 글 여덟 곳만 가리키는지 본다. 같은 설정 파일의 일반 대체 글꼴(캐릭터 앱 C9 — 바깥 링크 표시 '↗'를 단색 글자로)도 본다.
// 설정 파일은 YAML 글로 읽는다(이 테스트 어셈블리는 TextMeshPro를 참조하지 않는다).
// EN: Pins the modern Hangul line-breaking flag in TMP Settings, the spaced anisotropic label, the hint-box fit table and the
//     general fallback font (so the external-link arrow draws as a plain glyph).
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/HangulLineBreakTests.cs` — `MonoFontGuid` 근처:

바꾸기 전:
```csharp
                "한글을 띄어쓰기에서 끊는다(현대 규칙) — 0이면 한글 글자 사이 어디서나 끊는다");
        }
```
바꾼 뒤:
```csharp
                "한글을 띄어쓰기에서 끊는다(현대 규칙) — 0이면 한글 글자 사이 어디서나 끊는다");
        }

        /// <summary>GalmuriMono9 SDF(Assets/Fonts — 저장소 밖 글꼴 폴더, 씬의 글꼴 참조와 같은 꼴)의 GUID.</summary>
        const string MonoFontGuid = "6c6db18049df8b849946d2a5dd4dcded";

        [Test]
        public void TmpSettings_FallBackToTheMonoFont_ForTheLinkArrow()
        {
            // '↗'(바깥 링크 — 관리 패널과 같은 표시)는 본문 글꼴 Galmuri11에 없어 기본 스프라이트(컬러 이모지 — 파란 화살표)로 그려졌다(C4cd 계획 확인).
            // 일반 대체 글꼴로 GalmuriMono9(단색 — 글 색을 따른다)를 둔다(캐릭터 앱 C9). 글꼴 에셋은 고치지 않는다.
            var yaml = File.ReadAllText(Path.Combine(Application.dataPath, "TextMesh Pro", "Resources", "TMP Settings.asset")).Replace("\r\n", "\n");
            StringAssert.Contains("\n  m_fallbackFontAssets:\n  - {fileID: 11400000, guid: " + MonoFontGuid + ", type: 2}\n", yaml);
        }
```

새 미리보기 이름:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs` — `ConfirmPreview_TakesTheCloseAndChatDeleteCards` 근처:

바꾸기 전:
```csharp
            Assert.That(UiDebugArgs.ConfirmPreviewNames, Is.EqualTo(new[] { "reset", "lock", "reboot", "voice", "jarvis", "language", "mapdelete", "mapgroup", "logfail", "resetclose" }));
```
바꾼 뒤:
```csharp
            Assert.That(UiDebugArgs.ConfirmPreviewNames, Is.EqualTo(new[] { "reset", "lock", "reboot", "voice", "jarvis", "language", "mapdelete", "mapgroup", "logfail", "resetclose", "close", "logdelete" }));
        }

        [Test]
        public void ConfirmPreview_TakesTheCloseAndChatDeleteCards()
        {
            // 설정 창 '저장하지 않고 닫을까요?' 카드와 대화 기록 창 [전체 삭제] 확인 카드(카드 머리·불투명 판 — 캐릭터 앱 C9)
            Assert.That(UiDebugArgs.ConfirmPreview(Args("x", "-confirmpreview", "close,LOGDELETE,language")), Is.EqualTo(new[] { "close", "logdelete", "language" }));
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.LogDeletePromptTests|OpenMascotAI.Settings.Tests.HangulLineBreakTests|OpenMascotAI.Settings.Tests.UiDebugArgsTests", "-testResults", "$Proj\Logs\c9_t6_red.xml", "-logFile", "$Proj\Logs\c9_t6_red.log")
Read-TestRun "$Proj\Logs\c9_t6_red.xml"
Show-CompileErrors "$Proj\Logs\c9_t6_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0117`(`'LogDeletePrompt'에는 'AllTitle'에 대한 정의가 포함되어 있지 않습니다.`·`…'OneTitle'…`·`…'SessionTitle'…`)·`CS1061`(`'LogDeletePrompt'에는 'Title'에 대한 정의가 포함되어 있지 않고, … 확장 메서드 'Title'이(가) 없습니다.`).

- [ ] **Step 3: 구현**

삭제 확인 상태 — 머리·한 건과 세션 글:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/LogDeletePrompt.cs` — «// 로그창 삭제 확인 카드의 상태(C5) — 툴바 [전체 삭제]와 우클»:

바꾸기 전:
```csharp
// 로그창 삭제 확인 카드의 상태(C5) — 툴바 [전체 삭제]와 우클릭 '대화 삭제'가 같은 확인 카드(LogPanel/AllDeleteAlert)를 쓴다.
// 세 번째 모드 = 세션 삭제(2026-10-08) — 로그 창 왼쪽 대화 목록의 우클릭 '이 대화 삭제'도 같은 카드다.
// 어느 쪽으로 열렸는지(한 건이면 그 로그 id, 세션이면 그 세션 id)와 카드 문구를 들고, [삭제]/[취소] 응답을 할 일로 바꾼다. 순수.
// 서버는 로그를 지울 때 그 대화에서 추출한 기억도 지운다(직접 적은 기억은 남는다) — 세 문구 모두 그 사실을 알린다.
```
바꾼 뒤:
```csharp
// 로그창 삭제 확인 카드의 상태(C5) — 툴바 [전체 삭제]와 말풍선 우클릭 '대화 한 건 삭제'(옛 '대화 삭제')가 같은 확인 카드(LogPanel/AllDeleteAlert)를 쓴다.
// 세 번째 모드 = 세션 삭제(2026-10-08) — 로그 창 왼쪽 대화 목록의 우클릭 '이 대화 삭제'도 같은 카드다.
// 어느 쪽으로 열렸는지(한 건이면 그 로그 id, 세션이면 그 세션 id)와 카드 문구·머리(그 카드를 연 버튼·메뉴 이름 — 캐릭터 앱 C9)를 들고, [삭제]/[취소] 응답을
// 할 일로 바꾼다. 순수.
// 서버는 로그를 지울 때 그 대화에서 추출한 기억도 지운다(직접 적은 기억은 남는다) — 세 문구 모두 그 사실을 알린다. 한 건(로그 한 줄 = 내 말과 그 답 —
// LogController.Rows가 한 항목에 두 말풍선을 쌓는다)과 세션(그 대화의 모든 말)은 글로 가른다(캐릭터 앱 C9 — C7·C8 검토 후속 I-4: 둘 다 '이 대화를 지울까요?'로
// 읽혔고, 세션 쪽 '목록에서 지울까요'는 영구 삭제를 가볍게 들리게 했다).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/LogDeletePrompt.cs` — `OneMessage` 근처:

바꾸기 전:
```csharp
        /// <summary>한 건 삭제 문구(번역 키).</summary>
        public const string OneMessage = "이 대화를 지울까요?\n이 대화에서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요.";   // loc-key
        /// <summary>세션 삭제 문구(번역 키) — 대화 기록 창 왼쪽 목록의 '이 대화 삭제'(스펙 2026-10-08 §6-2).</summary>
        public const string SessionMessage = "이 대화를 목록에서 지울까요?\n이 대화와 거기서 뽑아낸 기억이 지워지고 되돌릴 수 없어요.";   // loc-key
```
바꾼 뒤:
```csharp
        /// <summary>한 건 삭제 문구(번역 키) — 지우는 것은 로그 한 줄(내 말과 그 답)이다.</summary>
        public const string OneMessage = "이 대화 한 건(내 말과 그 답)을 지울까요?\n여기서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요.";   // loc-key
        /// <summary>세션 삭제 문구(번역 키) — 대화 기록 창 왼쪽 목록의 '이 대화 삭제'(스펙 2026-10-08 §6-2). 그 대화의 모든 말이 지워진다.</summary>
        public const string SessionMessage = "이 대화를 지울까요?\n이 대화의 모든 말과 거기서 뽑아낸 기억이 지워지고 되돌릴 수 없어요.";   // loc-key

        /// <summary>전체 삭제 카드 머리 — 툴바 [전체 삭제] 버튼 이름(씬 글과 같은 번역 키).</summary>
        public const string AllTitle = "전체 삭제";   // loc-key
        /// <summary>한 건 삭제 카드 머리 — 말풍선 우클릭 메뉴 '대화 한 건 삭제'(LogController가 그 항목 이름으로도 쓴다 — 옛 '대화 삭제'는 세션 '이 대화 삭제'와 헷갈렸다, I-4).</summary>
        public const string OneTitle = "대화 한 건 삭제";   // loc-key
        /// <summary>세션 삭제 카드 머리 — 왼쪽 대화 목록 우클릭 메뉴 '이 대화 삭제'(LogController.Sessions가 그 항목 이름으로도 쓴다).</summary>
        public const string SessionTitle = "이 대화 삭제";   // loc-key
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/LogDeletePrompt.cs` — `Title` 근처:

바꾸기 전:
```csharp
        /// <summary>
        /// 전체 삭제가 실패했을 때 창 안에 보일 한 줄(스펙 §5-2·§9-4) — 이유 후보 둘(연결이 끊김·자동 백업이 켜져 있는데 지우기 전 백업을 만들지 못함 — 그때는 지우지
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 지금 카드 머리(현재 언어) — 카드를 연 버튼·메뉴 이름(하려던 일 — 캐릭터 앱 C9: 옛 머리는 알림 팝업 프리팹의 '알림'이었다. 실패 알림 제목과 같은 규칙).
        /// </summary>
        public string Title => IsSession ? Loc.T(SessionTitle) : IsSingle ? Loc.T(OneTitle) : Loc.T(AllTitle);

        /// <summary>
        /// 전체 삭제가 실패했을 때 창 안에 보일 한 줄(스펙 §5-2·§9-4) — 이유 후보 둘(연결이 끊김·자동 백업이 켜져 있는데 지우기 전 백업을 만들지 못함 — 그때는 지우지
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/LogDeletePrompt.cs` — «/// <summary>우클릭 '대화 삭제'로 연다. id가 유효하지 않»:

바꾸기 전:
```csharp
        /// <summary>우클릭 '대화 삭제'로 연다. id가 유효하지 않으면(0 이하) 열지 않고 false.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>우클릭 '대화 한 건 삭제'로 연다. id가 유효하지 않으면(0 이하) 열지 않고 false.</summary>
```

대화 기록 창 — 메뉴 이름·카드 머리·불투명 판·주석:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.cs` — «// 로그창(채팅 뷰) 컨트롤러의 본체 조각 — 직렬화 필드·매니저 참조»:

바꾸기 전:
```csharp
// 로그창(채팅 뷰) 컨트롤러의 본체 조각 — 직렬화 필드·매니저 참조·열기/닫기 토글(OnLogs)·우클릭 컨텍스트 메뉴(복사·대화 삭제·위치·크기 초기화, C12)·
// 툴바 검색 칸(BindSearchField·Search — Enter로 서버 log_query에 q, 지우면 전체, C12)·채팅 뷰 재배선(RebindChatView).
// 씬 MonoBehaviour(GameManager.LogController)로, 트레이 '로그'가 OnLogs를 부르고
```
바꾼 뒤:
```csharp
// 로그창(채팅 뷰) 컨트롤러의 본체 조각 — 직렬화 필드·매니저 참조·열기/닫기 토글(OnLogs)·우클릭 컨텍스트 메뉴(복사·대화 한 건 삭제·위치·크기 초기화, C12)·
// 툴바 검색 칸(BindSearchField·Search — Enter로 서버 log_query에 q, 지우면 전체, C12)·채팅 뷰 재배선(RebindChatView).
// 씬 MonoBehaviour(GameManager.LogController)로, 트레이 '대화 기록'이 OpenOrFocus를 부르고(캐릭터 앱 C9 — 옛 '로그'·토글 OnLogs, C7·C8 검토 후속 M-3·M-11)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.cs` — «/// <summary>삭제 확인 팝업 — 툴바 [전체 삭제](Alert»:

바꾸기 전:
```csharp
        /// <summary>삭제 확인 팝업 — 툴바 [전체 삭제](AlertDisplay)와 우클릭 '대화 삭제'(DeletePrefabs)가 함께 쓰고 DeleteAllLogs가 끈다(C5).</summary>
```
바꾼 뒤:
```csharp
        /// <summary>삭제 확인 팝업 — 툴바 [전체 삭제](AlertDisplay)와 우클릭 '대화 한 건 삭제'(DeletePrefabs)가 함께 쓰고 DeleteAllLogs가 끈다(C5).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.cs` — «private GameObject _deleteTarget;       »:

바꾸기 전:
```csharp
        private GameObject _deleteTarget;          // 한 건 삭제로 연 카드의 대상 행(성공 시 Destroy)
        private TMP_Text _deleteMessage;           // AllDeleteAlert/Alert/Main/Text (TMP)

        // 매니저 참조
```
바꾼 뒤:
```csharp
        private GameObject _deleteTarget;          // 한 건 삭제로 연 카드의 대상 행(성공 시 Destroy)
        private TMP_Text _deleteMessage;           // AllDeleteAlert/Alert/Main/Text (TMP)
        private TMP_Text _deleteTitle;             // AllDeleteAlert/Alert/Head/Text (TMP) — 카드를 연 버튼·메뉴 이름(캐릭터 앱 C9 — 옛 '알림')

        // 매니저 참조
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.cs` — «/// [4차 F4] 우클릭 컨텍스트 메뉴 구성·표시 — 복사(누른 말풍»:

바꾸기 전:
```csharp
        /// [4차 F4] 우클릭 컨텍스트 메뉴 구성·표시 — 복사(누른 말풍선의 원문, C12) · 대화 삭제 · 위치·크기 초기화.
```
바꾼 뒤:
```csharp
        /// [4차 F4] 우클릭 컨텍스트 메뉴 구성·표시 — 복사(누른 말풍선의 원문, C12) · 대화 한 건 삭제 · 위치·크기 초기화.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.cs` — «items.Add((OpenMascotAI.Localization.Loc»:

바꾸기 전:
```csharp
            items.Add((OpenMascotAI.Localization.Loc.T("대화 삭제"), (System.Action)DeletePrefabs));
```
바꾼 뒤:
```csharp
            items.Add((OpenMascotAI.Localization.Loc.T(LogDeletePrompt.OneTitle), (System.Action)DeletePrefabs));   // 확인 카드 머리도 이 이름(캐릭터 앱 C9)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Deletion.cs` — «// LogController의 삭제 조각 — 우클릭 '대화 삭제'(De»:

바꾸기 전:
```csharp
// LogController의 삭제 조각 — 우클릭 '대화 삭제'(DeletePrefabs, RightClickVariable 기준)와 툴바 [전체 삭제](AlertDisplay)가 같은 확인 카드
// (LogPanel/AllDeleteAlert)를 띄우고, 카드의 [삭제]/[취소](씬 영속 호출 DeleteAllLogs(bool))가 Layout/LogDeletePrompt 상태로 할 일을 정한다(C5).
// 서버는 로그와 함께 그 대화에서 추출한 기억도 지우므로(직접 적은 기억은 남는다) 두 문구 모두 그 사실을 알린다. 생성된 행 전부 제거(DeleteAllprefabs).
// 세 번째 모드 = 세션 삭제(2026-10-08) — 왼쪽 대화 목록의 '이 대화 삭제'도 같은 카드를 세션 문구로 띄우고, [삭제]는 LogController.Sessions의 DeleteSessionNow로 간다.
```
바꾼 뒤:
```csharp
// LogController의 삭제 조각 — 우클릭 '대화 한 건 삭제'(DeletePrefabs, RightClickVariable 기준)와 툴바 [전체 삭제](AlertDisplay)가 같은 확인 카드
// (LogPanel/AllDeleteAlert)를 띄우고, 카드의 [삭제]/[취소](씬 영속 호출 DeleteAllLogs(bool))가 Layout/LogDeletePrompt 상태로 할 일을 정한다(C5).
// 서버는 로그와 함께 그 대화에서 추출한 기억도 지우므로(직접 적은 기억은 남는다) 두 문구 모두 그 사실을 알린다. 생성된 행 전부 제거(DeleteAllprefabs).
// 세 번째 모드 = 세션 삭제(2026-10-08) — 왼쪽 대화 목록의 '이 대화 삭제'도 같은 카드를 세션 문구로 띄우고, [삭제]는 LogController.Sessions의 DeleteSessionNow로 간다.
// 카드 머리는 연 버튼·메뉴 이름이고(LogDeletePrompt.Title), 카드는 불투명 판으로 보인다(ModalCardLook — 캐릭터 앱 C9).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Deletion.cs` — «/// 우클릭 '대화 삭제' — 바로 지우지 않고 확인 카드("이 대화에»:

바꾸기 전:
```csharp
        /// 우클릭 '대화 삭제' — 바로 지우지 않고 확인 카드("이 대화에서 추출한 기억도 함께 지워지며 되돌릴 수 없습니다")를 띄운다(C5).
```
바꾼 뒤:
```csharp
        /// 우클릭 '대화 한 건 삭제' — 바로 지우지 않고 확인 카드(LogDeletePrompt.OneMessage — "여기서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요")를 띄운다(C5).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Deletion.cs` — «/// <summary>확인 카드를 현재 모드(한 건/전체/세션)의 문구»:

바꾸기 전:
```csharp
        /// <summary>확인 카드를 현재 모드(한 건/전체/세션)의 문구로 띄운다 — 같은 카드를 세 경로가 함께 쓴다.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 확인 카드를 현재 모드(한 건/전체/세션)의 머리·문구로 띄운다 — 같은 카드를 세 경로가 함께 쓴다. 머리는 카드를 연 버튼·메뉴 이름(옛 프리팹 글 '알림' 대신 —
        /// 캐릭터 앱 C9), 딤은 불투명 판으로 보이게(GUI/Widgets/ModalCardLook — 설정 창 가운데 카드와 같다, 멱등).
        /// </summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Deletion.cs` — «if (_deleteMessage != null) _deleteMessa»:

바꾸기 전:
```csharp
            if (_deleteMessage != null) _deleteMessage.text = _deletePrompt.Message;
```
바꾼 뒤:
```csharp
            if (_deleteTitle == null)
            {
                var h = alertDisplay.transform.Find("Alert/Head/Text (TMP)");
                _deleteTitle = h != null ? h.GetComponent<TMP_Text>() : null;
            }
            if (_deleteMessage != null) _deleteMessage.text = _deletePrompt.Message;
            if (_deleteTitle != null) _deleteTitle.text = _deletePrompt.Title;
            ModalCardLook.Apply(alertDisplay);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Sessions.cs` — «// (BeginNewConversationFromPane — 트레이와 »:

바꾸기 전:
```csharp
// (BeginNewConversationFromPane — 트레이와 같은 ServerClient.RequestNewConversation)·우클릭 메뉴(이름 바꾸기 = 검색 칸 복제 입력칸, 이 대화 삭제 =
```
바꾼 뒤:
```csharp
// (BeginNewConversationFromPane — 트레이와 같은 흐름 NewConversationRequest.Preflight·Send, C5·C6 검토 후속 M8)·우클릭 메뉴(이름 바꾸기 = 검색 칸 복제 입력칸, 이 대화 삭제 =
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Sessions.cs` — «(Loc.T("이 대화 삭제"), () => ConfirmDeleteSe»:

바꾸기 전:
```csharp
                (Loc.T("이 대화 삭제"), () => ConfirmDeleteSession(id)),
```
바꾼 뒤:
```csharp
                (Loc.T(OpenMascotAI.Layout.LogDeletePrompt.SessionTitle), () => ConfirmDeleteSession(id)),   // 확인 카드 머리도 이 이름(캐릭터 앱 C9)
```

TMP 설정의 일반 대체 글꼴(한 줄 → 두 줄 — 들여쓰기 두 칸 그대로):

편집 `OpenMascotAI_Client/Assets/TextMesh Pro/Resources/TMP Settings.asset` — «m_fallbackFontAssets: []»:

바꾸기 전:
```
  m_fallbackFontAssets: []
```
바꾼 뒤:
```
  m_fallbackFontAssets:
  - {fileID: 11400000, guid: 6c6db18049df8b849946d2a5dd4dcded, type: 2}
```

무인 미리보기 이름·배선, `-hangulbreak` 로그·에디터:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — `ConfirmPreviewNames` 근처:

바꾸기 전:
```csharp
        /// 첫 Esc는 카드만 접고, 다시 열면 카드가 접혀 있다). 부르는 쪽은 적힌 차례대로 보인다.
        /// </summary>
        public static readonly IReadOnlyList<string> ConfirmPreviewNames = new[] { "reset", "lock", "reboot", "voice", "jarvis", "language", "mapdelete", "mapgroup", "logfail", "resetclose" };
```
바꾼 뒤:
```csharp
        /// 첫 Esc는 카드만 접고, 다시 열면 카드가 접혀 있다), 설정 창 '저장하지 않고 닫을까요?' 카드(close — 바꾼 것이 없어도 띄운다)와 대화 기록 창 [전체 삭제] 확인
        /// 카드(logdelete — 카드 머리·불투명 판, 캐릭터 앱 C9). 부르는 쪽은 적힌 차례대로 보인다.
        /// </summary>
        public static readonly IReadOnlyList<string> ConfirmPreviewNames = new[] { "reset", "lock", "reboot", "voice", "jarvis", "language", "mapdelete", "mapgroup", "logfail", "resetclose", "close", "logdelete" };
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — `ApplyHangulBreakArg` 근처:

바꾸기 전:
```csharp
        /// 인자가 없어도 지금 규칙을 한 줄 남긴다 — 실빌드에 에셋 값(캐릭터 앱 C7·C8 Task 1 — 현대 규칙)이 실렸는지 로그로 확인한다.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplyHangulBreakArg()
        {
            var modern = UiDebugArgs.ModernHangulBreak(Environment.GetCommandLineArgs());
            if (modern.HasValue) TMPro.TMP_Settings.useModernHangulLineBreakingRules = modern.Value;
            Debug.Log("[DebugArgs] 한글 줄바꿈 규칙: " + (TMPro.TMP_Settings.useModernHangulLineBreakingRules ? "modern" : "legacy")
                      + (modern.HasValue ? " (-hangulbreak)" : " (TMP Settings)"));
```
바꾼 뒤:
```csharp
        /// 지금 규칙 한 줄은 인자가 있거나 확인 실행(-uitextdump)일 때만 남긴다 — 확인 실행은 이 줄로 실빌드에 에셋 값(캐릭터 앱 C7·C8 Task 1 — 현대 규칙)이 실렸는지
        /// 본다. 에디터에서는 바꾸지 않는다 — 에셋의 메모리 값이 플레이 모드가 끝난 뒤에도 남는다(캐릭터 앱 C9 — C7·C8 검토 후속 M-10: 전에는 평소 기동에도 매번 로그를 남겼다).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplyHangulBreakArg()
        {
            var modern = UiDebugArgs.ModernHangulBreak(Environment.GetCommandLineArgs());
#if UNITY_EDITOR
            if (modern.HasValue) Debug.Log("[DebugArgs] -hangulbreak는 실빌드 전용 — 에디터에서는 TMP Settings 그대로");
#else
            if (modern.HasValue) TMPro.TMP_Settings.useModernHangulLineBreakingRules = modern.Value;
            if (modern.HasValue || OpenMascotAI.GUI.Localize.UiTextDump.Enabled)
                Debug.Log("[DebugArgs] 한글 줄바꿈 규칙: " + (TMPro.TMP_Settings.useModernHangulLineBreakingRules ? "modern" : "legacy")
                          + (modern.HasValue ? " (-hangulbreak)" : " (TMP Settings)"));
#endif
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — «case "resetclose": yield return gm.Start»:

바꾸기 전:
```csharp
                    case "resetclose": yield return gm.StartCoroutine(PreviewResetClose(ctx, step)); break;   // C5·C6 검토 후속 I2
                    default: yield return gm.StartCoroutine(PreviewSettingsCard(gm, ctx, name, step)); break;
```
바꾼 뒤:
```csharp
                    case "resetclose": yield return gm.StartCoroutine(PreviewResetClose(ctx, step)); break;   // C5·C6 검토 후속 I2
                    case "close": yield return gm.StartCoroutine(PreviewCloseConfirm(ctx, step)); break;      // 캐릭터 앱 C9
                    case "logdelete": yield return gm.StartCoroutine(PreviewLogDelete(gm, ctx, step)); break;  // 캐릭터 앱 C9
                    default: yield return gm.StartCoroutine(PreviewSettingsCard(gm, ctx, name, step)); break;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — `PreviewCloseConfirm` 근처:

바꾸기 전:
```csharp
            view.HideAlert();
        }
```
바꾼 뒤:
```csharp
            view.HideAlert();
        }

        /// <summary>
        /// 설정 창 '저장하지 않고 닫을까요?' 카드(캐릭터 앱 C9 — 머리 '설정 창 닫기'·불투명 판) — 설정 창(일반 탭)을 열고 바꾼 것이 없어도 카드를 띄워 사각형·글을 남기고 접는다
        /// (SettingsSaveStatusView.ShowClosePreview·HideAlert — 카드의 버튼은 누르지 않는다).
        /// </summary>
        static IEnumerator PreviewCloseConfirm(InstallContext ctx, float step)
        {
            var settingCtrl = ctx.SettingCtrl;
            bool opening = !settingCtrl.SettingsOpen;
            settingCtrl.OpenAtTab((int)UISettingEnums.TabsEnum.Etc);
            yield return null; yield return null;
            if (opening) yield return new WaitForSecondsRealtime(Layout.UiTheme.WindowShowDuration + 0.25f);
            if (!ctx.SettingRt.TryGetComponent(out SettingsSaveStatusView view) || !view.ShowClosePreview())
            { Debug.LogWarning("[DebugArgs] -confirmpreview close — 닫기 확인 카드 없음"); yield break; }
            yield return null; yield return null;
            Debug.Log($"[DebugArgs] -confirmpreview close shown rect={ScreenRectOf(ctx.SettingRt)}");
            Localize.UiTextDump.Collect("confirm/close", ctx.SettingRt.Find(SettingsSaveStatusView.AlertName));
            yield return new WaitForSecondsRealtime(step);
            view.HideAlert();
        }

        /// <summary>
        /// 대화 기록 창 [전체 삭제] 확인 카드(캐릭터 앱 C9 — 머리 '전체 삭제'·불투명 판) — 창을 열고(이미 열렸으면 앞으로) 툴바 [전체 삭제]와 같은 길(LogController.AlertDisplay —
        /// 카드만 띄운다)로 띄워 사각형·글을 남기고 [취소]와 같은 길(DeleteAllLogs(false) — 아무것도 지우지 않고 접는다)로 접는다. 카드의 [삭제]는 누르지 않는다.
        /// </summary>
        static IEnumerator PreviewLogDelete(GameManager gm, InstallContext ctx, float step)
        {
            var log = gm.LogController;
            if (log == null || ctx.LogRt == null) { Debug.LogWarning("[DebugArgs] -confirmpreview logdelete — 대화 기록 창 없음"); yield break; }
            log.OpenOrFocus();
            yield return new WaitForSecondsRealtime(2f);   // 창이 열리고 빈 화면 안내가 그려질 시간
            log.AlertDisplay();
            yield return null; yield return null;
            Debug.Log($"[DebugArgs] -confirmpreview logdelete shown rect={ScreenRectOf(ctx.LogRt)}");
            Localize.UiTextDump.Collect("confirm/logdelete", ctx.LogRt.Find("AllDeleteAlert"));
            yield return new WaitForSecondsRealtime(step);
            log.DeleteAllLogs(false);   // [취소] — 할 일 없음(LogDeletePrompt.Answer(false))
        }
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.LogDeletePromptTests|OpenMascotAI.Settings.Tests.HangulLineBreakTests|OpenMascotAI.Settings.Tests.UiDebugArgsTests", "-testResults", "$Proj\Logs\c9_t6.xml", "-logFile", "$Proj\Logs\c9_t6.log")
Read-TestRun "$Proj\Logs\c9_t6.xml"
Show-CompileErrors "$Proj\Logs\c9_t6.log"
```

Expected: `total=37 passed=37 failed=0`(LogDeletePromptTests 14 + HangulLineBreakTests 4 + UiDebugArgsTests 19), `error CS` 없음(대화 기록 창·검사 인자까지 컴파일된다). TMP 설정은 사본의 Unity가 다시 직렬화하지 않는다(가져오기만 — `Sync-Scratch`가 다음에 실제 글로 맞춘다).

- [ ] **Step 5: 번역 표 — `sync` 한 번, 채움 하나, 게이트**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +3 −3 → 1097개`, `web: +0 −0 → 1702개`. 지운 것은 '대화 삭제'와 옛 한 건·세션 확인 글, 더한 것은 '대화 한 건 삭제'와 새 글 둘('전체 삭제'·'이 대화 삭제'는 이미 있는 키). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c9_t6_client.json`(영어 — 'Chat only'는 이미 있는 키의 영어를 바꾼다, 한 건 메뉴는 옛 영어 "Delete this entry" 그대로):

```json
{
  "대화만 보기": "Chat only",
  "대화 한 건 삭제": "Delete this entry",
  "이 대화 한 건(내 말과 그 답)을 지울까요?\n여기서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요.": "Delete this entry (your message and its reply)?\nMemories drawn from it are deleted too, and this can't be undone.",
  "이 대화를 지울까요?\n이 대화의 모든 말과 거기서 뽑아낸 기억이 지워지고 되돌릴 수 없어요.": "Delete this conversation?\nEverything said in it and the memories drawn from it are deleted, and this can't be undone."
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c9_t6_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 4개 채움`, `[]`, `OK`, `위반 3건 · 기준치 0건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`(그대로).

- [ ] **Step 6: 커밋**

커밋 메시지 `c9_t6_msg.txt`:

```text
feat(client): 대화 기록 창 — 삭제 확인 카드 머리는 그 카드를 연 버튼·메뉴 이름(LogDeletePrompt.Title — 옛 '알림')·불투명 판(ModalCardLook), 한 건(내 말과 그 답 — 메뉴 '대화 한 건 삭제')과 세션(이 대화의 모든 말) 확인 글을 가른다(C7·C8 검토 후속 I-4), 영어 툴바 'Chat only'(잘린 'Show chat…'), TMP 설정 일반 대체 글꼴 GalmuriMono9 SDF('↗'가 컬러 이모지 대신 글 색 단색으로 — 글꼴 에셋은 그대로), 무인 미리보기 -confirmpreview close·logdelete(누르지 않는다), -hangulbreak 로그는 인자·확인 실행 때만·에디터에서는 바꾸지 않는다(M-10), 대화 기록 창 낡은 주석(M-11), 번역 표 sync — 캐릭터 앱 C9

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/LogDeletePrompt.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Deletion.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Sessions.cs "OpenMascotAI_Client/Assets/TextMesh Pro/Resources/TMP Settings.asset" OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/LogDeletePromptTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/HangulLineBreakTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json
git status --short
git commit -F "<스크래치>\c9_t6_msg.txt"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---
### Task 7: 코드 정리 — 화면 읽는 해상도 해석 규칙 하나(C4cd M5), 쓰지 않는 옛 팝업으로 가는 죽은 길, 주석 셋과 영어 둘(C4cd M7), 정보 탭 이름 대조가 코드도 본다(C5·C6 M5)

- **해석 규칙 하나(C4cd 검토 후속 M5)** — 리얼톡 '화면 읽는 해상도' 저장값을 설정 창 드롭다운은 `Settings/GeneralTabModel.PixelIndexOf`(대소문자 무시, 모르면 High)로, 캡처(`Windows/Watchers/DesktopObserver`)는 `Enum.TryParse(… RealtimePixelEnums)`로 따로 읽어 '5' 같은 숫자 글을 세로 5px로 받았다. 같은 규칙 하나로 — `GeneralTabModel.PixelHeights`·`PixelHeightOf`(드롭다운과 같은 자리 → 세로 픽셀), 옛 enum `GUI/UISettingEnums.RealtimePixelEnums`는 지운다(부르는 곳이 그 하나였다).
- **죽은 길** — 쓰지 않는 옛 팝업(시스템 메뉴의 종료·재시작 확인)으로 가는 길: `GUI/Lock/PowerController.TurnShutdownMenu`·`TurnRebooterMenu`(씬·프리팹·코드 어디서도 부르지 않는다 — C5C6 계획이 찾았다)와 그것만 부르던 `Windows/Process/ProgramRebooter.AlertDisplayReboot`·`ProgramShutdown.AlertDisplay`를 지운다. `PowerController`의 메뉴 칸(`systemMenu`)과 여닫기, 팝업 칸과 닫는 길은 씬이 참조하므로 남긴다(지우면 씬에 빈 칸·빈 스크립트가 남는다).
- **주석 셋과 영어 둘(C4cd 검토 후속 M7)** — 녹음이 너무 짧다는 코드(`Settings/SoundMicText`)의 주석이 '잘라 잰다'고 잘못 적었다(서버는 자르기 전 길이를 잰다 — 2초), `GeneralTabModel`의 옛 저장값 올림 주석, `GUI/SettingsUi/WidgetAdapters`의 옵션 글 어댑터 주석('리얼톡 픽셀처럼' — 지금은 쓰지 않는다); 영어 둘 — 잠금 탭 기본 비밀번호 안내·업데이트 [지금 업데이트] 안내(채움).
- **정보 탭 이름 대조(C5·C6 검토 후속 M5)** — `Settings/AboutCardSceneTests`의 이름 표(카드 경로·쓰는 줄·숨기는 줄)가 `AboutTabView` 코드가 실제로 찾는 이름과 같은지, 그 소스를 글로 읽어(주석 밖 글자열만 — C7·C8 요약본 테스트 `Literals`와 같은 생각) 본다. 도우미 자체의 약속(주석은 빠진다)도 테스트로.

`ProgramShutdown.cs`의 '바꾸기 전'에는 공백만 든 줄(메서드 사이 — 공백 여덟 칸)이 있다(작업 환경 — Edit 도구가 맞추지 못하면 그 줄의 공백을 실제 파일에서 보고 맞춘다).

**Files:**
- Modify: `…/Settings/GeneralTabModel.cs`, `…/Windows/Watchers/DesktopObserver.cs`, `…/GUI/UISettingEnums.cs`, `…/GUI/Lock/PowerController.cs`, `…/Windows/Process/ProgramRebooter.cs`, `…/Windows/Process/ProgramShutdown.cs`, `…/Settings/SoundMicText.cs`(주석), `…/GUI/SettingsUi/WidgetAdapters.cs`(주석), `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구)
- Test: `…/Settings/GeneralTabModelTests.cs`, `…/Settings/AboutCardSceneTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

해석 규칙 하나:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/GeneralTabModelTests.cs` — «// 선택지 글은 쉬운 말(낮음·보통·높음·최고 — 씬), 저장값은 옛 »:

바꾸기 전:
```csharp
            // 선택지 글은 쉬운 말(낮음·보통·높음·최고 — 씬), 저장값은 옛 이름 그대로 — 저장 파일·DesktopObserver(UISettingEnums.RealtimePixelEnums)가 바뀌지 않는다
```
바꾼 뒤:
```csharp
            // 선택지 글은 쉬운 말(낮음·보통·높음·최고 — 씬), 저장값은 옛 이름 그대로 — 저장 파일이 바뀌지 않는다
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/GeneralTabModelTests.cs` — `PixelHeight_FollowsTheSameRuleAsTheDropdown` 근처:

바꾸기 전:
```csharp
            Assert.That(GeneralTabModel.PixelIndexOf("ultra"), Is.EqualTo(3), "대소문자 무시");
        }
```
바꾼 뒤:
```csharp
            Assert.That(GeneralTabModel.PixelIndexOf("ultra"), Is.EqualTo(3), "대소문자 무시");
        }

        [Test]
        public void PixelHeight_FollowsTheSameRuleAsTheDropdown()
        {
            // 캡처 세로 픽셀도 드롭다운과 같은 해석 하나(캐릭터 앱 C9, C4cd 검토 후속 M5 — 옛 DesktopObserver는 Enum.TryParse라 대소문자를 가리고 숫자 글을 받았다)
            Assert.That(GeneralTabModel.PixelHeights, Is.EqualTo(new[] { 180, 360, 720, 1080 }));
            Assert.That(GeneralTabModel.PixelHeightOf("Low"), Is.EqualTo(180));
            Assert.That(GeneralTabModel.PixelHeightOf("ultra"), Is.EqualTo(1080), "대소문자 무시 — 드롭다운과 같다");
            Assert.That(GeneralTabModel.PixelHeightOf("5"), Is.EqualTo(720), "숫자 글은 저장값이 아니다(옛 해석은 세로 5px로 읽었다)");
            Assert.That(GeneralTabModel.PixelHeightOf(null), Is.EqualTo(720));
            Assert.That(GeneralTabModel.PixelHeightOf("높음"), Is.EqualTo(720), "화면 글은 저장값이 아니다");
        }
```

정보 탭 이름 대조가 코드도:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/AboutCardSceneTests.cs` — «// EN: Guards, in MainScene's YAML, that»:

바꾸기 전:
```csharp
// EN: Guards, in MainScene's YAML, that the About card keeps the child names AboutTabView looks up (the rows it lays out and the
//     old contact rows it must hide).
```
바꾼 뒤:
```csharp
// 이 테스트의 이름 표가 AboutTabView가 실제로 찾는 이름과 같은지도 그 소스를 글로 읽어 본다 — 주석 밖 글자열만(C5·C6 검토 후속 M5, 캐릭터 앱 C9: 전에는 같은 이름을
// 두 곳에 적기만 해서 AboutTabView 쪽 이름이 바뀌어도 초록이었다; C7·C8의 요약본 테스트 Literals와 같은 생각).
// EN: Guards, in MainScene's YAML, that the About card keeps the child names AboutTabView looks up (the rows it lays out and the
//     old contact rows it must hide), and that those names are the ones AboutTabView's code actually uses.
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/AboutCardSceneTests.cs` — `AboutTabView_LooksUpTheSameNames` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        [Test]
        public void AboutTabView_LooksUpTheSameNames()
        {
            // 이 테스트의 이름 표(카드 경로·쓰는 줄·숨기는 줄)가 AboutTabView 코드가 찾는 이름과 같다 — 소스의 주석 밖 글자열로 본다(C5·C6 검토 후속 M5)
            var src = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts", "OpenMascotAI", "GUI", "SettingsUi", "AboutTabView.cs"));
            var literals = CodeLiterals(src);
            Assert.That(literals, Has.Member("ContentArea/About"), "카드를 찾는 경로 앞 토막(설정 창 → 정보 페이지)");
            Assert.That(literals, Has.Member("Viewport/Content/Card"), "카드를 찾는 경로 뒤 토막(페이지 → 카드)");
            Assert.That("ContentArea/About" + "/" + "Viewport/Content/Card", Is.EqualTo(CardPath));
            foreach (var row in RequiredRows.Concat(ContactRows))
                Assert.That(literals, Has.Member(row), "AboutTabView 코드가 찾지 않는 이름 — 이 표와 AboutTabView를 함께 고친다: " + row);
        }

        [Test]
        public void CodeLiterals_SkipComments()
        {
            // 도우미의 약속 — 줄 주석(//·///)에 든 글자열은 빠지고, 글자열 안의 //는 주석이 아니다
            const string src = "a(\"x\"); // \"y\"\n/// \"z\"\nb(\"http://w\", \"v\"); // \"u\"\n";
            Assert.That(CodeLiterals(src), Is.EqualTo(new[] { "x", "http://w", "v" }));
        }

        /// <summary>
        /// C# 소스의 일반 글자열 리터럴("…")의 안쪽 글 — 줄마다 리터럴 밖의 첫 // 뒤(줄 주석 — ///도)는 건너뛴다. 이스케이프는 풀지 않는다(이름 대조용 — 찾는 이름에는
        /// 이스케이프가 없다). /* */ 주석·verbatim·보간 글자열은 다루지 않는다(AboutTabView에는 없다).
        /// </summary>
        static List<string> CodeLiterals(string src)
        {
            var literal = new Regex("\"(?:[^\"\\\\]|\\\\.)*\"");
            var found = new List<string>();
            foreach (var line in src.Replace("\r\n", "\n").Split('\n'))
            {
                int at = 0;
                while (at < line.Length)
                {
                    int quote = line.IndexOf('"', at);
                    int comment = line.IndexOf("//", at, System.StringComparison.Ordinal);
                    if (quote < 0 || (comment >= 0 && comment < quote)) break;   // 남은 줄은 주석이거나 글자열이 없다
                    var m = literal.Match(line, quote);
                    if (!m.Success || m.Index != quote) break;
                    found.Add(m.Value.Substring(1, m.Length - 2));
                    at = m.Index + m.Length;
                }
            }
            return found;
        }
    }
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.AboutCardSceneTests|OpenMascotAI.Settings.Tests.GeneralTabModelTests", "-testResults", "$Proj\Logs\c9_t7_red.xml", "-logFile", "$Proj\Logs\c9_t7_red.log")
Read-TestRun "$Proj\Logs\c9_t7_red.xml"
Show-CompileErrors "$Proj\Logs\c9_t7_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0117`(`'GeneralTabModel'에는 'PixelHeights'에 대한 정의가 포함되어 있지 않습니다.`·`…'PixelHeightOf'…`).

- [ ] **Step 3: 구현**

해석 규칙 하나와 부르는 곳, 옛 enum:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/GeneralTabModel.cs` — «// 리얼톡 '화면 읽는 해상도' 드롭다운의 자리 ↔ 저장값(선택지 글은»:

바꾸기 전:
```csharp
// 리얼톡 '화면 읽는 해상도' 드롭다운의 자리 ↔ 저장값(선택지 글은 씬에 굽는 쉬운 말 낮음·보통·높음·최고 — 저장값은 옛 영어 이름 Low·Medium·High·Ultra 그대로,
// Windows/Watchers/DesktopObserver가 그 이름을 UISettingEnums.RealtimePixelEnums로 읽는다), '화면 보는 간격' 값 글("10초" — 옛 "10.0s").
// 쓰는 곳: GUI/SettingsUi/GeneralTabLines(안내 줄 둘)·GUI/SettingsUi/SettingsBindingInstaller(해상도 드롭다운·간격 값 글).
```
바꾼 뒤:
```csharp
// 리얼톡 '화면 읽는 해상도' 드롭다운의 자리 ↔ 저장값(선택지 글은 씬에 굽는 쉬운 말 낮음·보통·높음·최고 — 저장값은 옛 영어 이름 Low·Medium·High·Ultra 그대로)과
// 저장값 → 캡처 축소 이미지의 세로 픽셀(PixelHeightOf — 드롭다운과 같은 해석 규칙 하나: 캐릭터 앱 C9, C4cd 검토 후속 M5 — 전에는 DesktopObserver가 따로
// Enum.TryParse로 읽어 대소문자·숫자 글을 다르게 받았다), '화면 보는 간격' 값 글("10초" — 옛 "10.0s").
// 쓰는 곳: GUI/SettingsUi/GeneralTabLines(안내 줄 둘)·GUI/SettingsUi/SettingsBindingInstaller(해상도 드롭다운·간격 값 글)·Windows/Watchers/DesktopObserver(세로 픽셀).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/GeneralTabModel.cs` — `PixelValues` 근처:

바꾸기 전:
```csharp
        /// <summary>'화면 읽는 해상도' 저장값(desktop.realTalkPixel) — 드롭다운 자리 순서. UISettingEnums.RealtimePixelEnums 이름과 같다.</summary>
        public static readonly string[] PixelValues = { "Low", "Medium", "High", "Ultra" };
        /// <summary>모르는 저장값일 때의 자리 — "High"(AppSettings 기본값, 정규화가 Low·Medium을 High로 올린다).</summary>
```
바꾼 뒤:
```csharp
        /// <summary>'화면 읽는 해상도' 저장값(desktop.realTalkPixel) — 드롭다운 자리 순서.</summary>
        public static readonly string[] PixelValues = { "Low", "Medium", "High", "Ultra" };
        /// <summary>그 자리의 캡처 축소 이미지 세로 픽셀(PixelValues와 같은 순서 — Low 180은 글자를 읽지 못하는 수준, 스펙 2026-09-08 §7).</summary>
        public static readonly int[] PixelHeights = { 180, 360, 720, 1080 };
        /// <summary>
        /// 모르는 저장값일 때의 자리 — "High"(AppSettings 기본값). 옛 저장 파일의 Low·Medium은 설정 파일 v4 올림 때 한 번 High로 올렸고(AppSettings.UpgradeSchema·
        /// 옛 레지스트리 이전 LegacyMigration) 그 뒤 사용자가 다시 고른 Low·Medium은 그대로 둔다(C4cd 검토 후속 M7 — 옛 주석은 '정규화가 늘 올린다'고 잘못 적었다).
        /// </summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/GeneralTabModel.cs` — `IntervalLabel` 근처:

바꾸기 전:
```csharp
            => index >= 0 && index < PixelValues.Length ? PixelValues[index] : PixelValues[DefaultPixelIndex];

        /// <summary>'화면 보는 간격' 값 글 — 초를 반올림한 정수 + 단위("10초", 영어 "10 sec"). 옛 "10.0s"(스펙 §5-1 — 숫자에는 단위).</summary>
        public static string IntervalLabel(float seconds)
```
바꾼 뒤:
```csharp
            => index >= 0 && index < PixelValues.Length ? PixelValues[index] : PixelValues[DefaultPixelIndex];

        /// <summary>저장값 → 캡처 축소 이미지의 세로 픽셀 — 드롭다운과 같은 해석(PixelIndexOf: 대소문자 무시, 모르는 값·null이면 "High" 720). DesktopObserver가 쓴다.</summary>
        public static int PixelHeightOf(string value) => PixelHeights[PixelIndexOf(value)];

        /// <summary>'화면 보는 간격' 값 글 — 초를 반올림한 정수 + 단위("10초", 영어 "10 sec"). 옛 "10.0s"(스펙 §5-1 — 숫자에는 단위).</summary>
        public static string IntervalLabel(float seconds)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/Watchers/DesktopObserver.cs` — `UpdateRealtimePixelSetting` 근처:

바꾸기 전:
```csharp
        /// 실시간 해상도 설정이 변경되었을 때 호출하여 _lowResSize를 갱신합니다.
        /// </summary>
        public void UpdateRealtimePixelSetting()
        {
            if (System.Enum.TryParse(S.Current.desktop.realTalkPixel, out UISettingEnums.RealtimePixelEnums result))
            {
                _lowResSize = (int)result;
            }
            else
            {
                _lowResSize = (int)UISettingEnums.RealtimePixelEnums.High; // 기본값 (스펙 2026-09-08 §7: Low·Medium은 판독 불가 수준)
            }
```
바꾼 뒤:
```csharp
        /// 실시간 해상도 설정이 변경되었을 때 호출하여 _lowResSize를 갱신합니다. 저장값 해석은 설정 창 드롭다운과 같은 규칙 하나(GeneralTabModel.PixelHeightOf —
        /// 대소문자 무시, 모르는 값이면 High 720: 스펙 2026-09-08 §7 — Low·Medium은 판독 불가 수준; 캐릭터 앱 C9, C4cd 검토 후속 M5).
        /// </summary>
        public void UpdateRealtimePixelSetting()
        {
            _lowResSize = GeneralTabModel.PixelHeightOf(S.Current.desktop.realTalkPixel);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UISettingEnums.cs` — `RealtimePixelEnums` 근처:

바꾸기 전:
```csharp
        /// <summary>
        /// 리얼타임 픽셀 품질 옵션 (해상도 등)
        /// </summary>
        // 값 = 리얼톡 캡처 축소 이미지의 세로 픽셀. DesktopObserver가 desktop.realTalkPixel 문자열을
        // Enum.TryParse해 쓰며, 실패 시 High(720)가 기본이다.
        public enum RealtimePixelEnums
        {
            /// <summary>세로 180px — 판독 불가 수준(호환용).</summary>
            Low = 180,
            /// <summary>세로 360px.</summary>
            Medium = 360,
            /// <summary>세로 720px — 기본값.</summary>
            High = 720,
            /// <summary>세로 1080px.</summary>
            Ultra = 1080,
        }
```
바꾼 뒤:
```csharp
        // 리얼톡 캡처 해상도 enum(RealtimePixelEnums — 저장값 이름 = 세로 픽셀)은 지웠다(캐릭터 앱 C9, C4cd 검토 후속 M5): 저장값 해석은 설정 창 드롭다운과
        // DesktopObserver가 같은 규칙 하나(Settings/GeneralTabModel.PixelValues·PixelHeights·PixelHeightOf)를 쓴다.
```

죽은 길:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/PowerController.cs` — `Awake` 근처:

바꾸기 전:
```csharp
// 시스템 메뉴(종료·재시작)의 버튼 → 확인 팝업 배선. 씬 MonoBehaviour(Windows/PowerController GO)로 코드 참조 없이
// 씬 UnityEvent가 Turn*Menu를 직접 부르며, 실제 동작은 ProgramShutdown/ProgramRebooter의 Alert 팝업이 맡는다. 초기화 팝업을 여는 TurnResetMenu는
// 지웠다(C4cd 검토 후속 M3, 캐릭터 앱 C6 — 설정 초기화는 설정 창 '일반' 탭의 인라인 확인 카드).
// EN: Wires the system menu buttons (shutdown / restart) to their confirmation popups on ProgramShutdown and ProgramRebooter;
//     invoked directly by scene UnityEvents. The reset popup opener was removed (settings reset is an inline card now).
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Windows;
using UnityEngine;

using OpenMascotAI.Windows.Process;
namespace OpenMascotAI.GUI.Lock
{
    /// <summary>
    /// 시스템 종료, 재시작 등 전원 관련 메뉴를 제어하는 컨트롤러입니다.
    /// 각 기능에 대한 확인 팝업을 띄우는 역할을 합니다.
    /// </summary>
    public class PowerController : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        /// <summary>종료/재시작/초기화 버튼이 든 메뉴 패널 — 확인 팝업을 띄우면 닫는다.</summary>
        [Tooltip("시스템 메뉴(종료, 재시작, 초기화 버튼이 있는) 패널")]
        [SerializeField] private GameObject systemMenu;

        #endregion

        #region Private Fields (비공개 필드)

        private ProgramShutdown _programShutdown;
        private ProgramRebooter _programRebooter;

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>GameManager에서 종료/재시작 컴포넌트 참조를 받는다(GameManager가 먼저 초기화돼 있어야 한다).</summary>
        private void Awake()
        {
            // GameManager를 통해 필요한 컴포넌트 참조 가져오기
            _programShutdown = GameManager.Instance.ProgramShutdown;
            _programRebooter = GameManager.Instance.ProgramRebooter;
        }
```
바꾼 뒤:
```csharp
// 옛 시스템 메뉴(종료·재시작·초기화 버튼이 든 패널) 열고 닫기 — 씬 MonoBehaviour(Windows/PowerController GO). 지금은 씬의 어느 버튼도 이 컴포넌트를 부르지 않고
// 메뉴 칸(systemMenu)도 비어 있다: 종료·재시작은 트레이·우클릭 메뉴와 자비스가 ProgramShutdown·ProgramRebooter를 직접 부른다. 옛 팝업을 여는 길
// (TurnResetMenu — C4cd 검토 후속 M3, 캐릭터 앱 C6; TurnShutdownMenu·TurnRebooterMenu — 캐릭터 앱 C9, C5C6 계획이 찾은 죽은 길)은 지웠다. 씬이 이 컴포넌트와
// 칸을 참조하므로 클래스는 남긴다(지우면 씬에 빈 스크립트가 남는다).
// EN: Opens/closes the old system menu panel. No scene button calls it any more; the old popup openers were removed.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.GUI.Lock
{
    /// <summary>
    /// 옛 시스템 메뉴 패널 열고 닫기(씬 컴포넌트 — 지금은 부르는 곳이 없다).
    /// </summary>
    public class PowerController : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        /// <summary>종료/재시작/초기화 버튼이 든 옛 메뉴 패널(씬에서 비어 있다).</summary>
        [Tooltip("시스템 메뉴(종료, 재시작, 초기화 버튼이 있는) 패널")]
        [SerializeField] private GameObject systemMenu;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/PowerController.cs` — `TurnShutdownMenu` 근처:

바꾸기 전:
```csharp
        /// <summary>
        /// 프로그램 종료 확인 팝업을 띄웁니다.
        /// </summary>
        public void TurnShutdownMenu()
        {
            _programShutdown.AlertDisplay();
            OffSystemMenu();
        }

        /// <summary>
        /// 프로그램 재시작 확인 팝업을 띄웁니다.
        /// </summary>
        public void TurnRebooterMenu()
        {
            _programRebooter.AlertDisplayReboot();
            OffSystemMenu();
        }

        // 설정 초기화 확인 팝업을 띄우던 TurnResetMenu는 지웠다(C4cd 검토 후속 M3, 캐릭터 앱 C6) — 씬·프리팹·코드 어디서도 부르지 않았고, 설정 초기화는 설정 창
        // '일반' 탭 맨 아래 인라인 확인 카드(트레이 '설정 초기화'는 그 카드로 연다)가 맡는다. 옛 팝업(AlartDimmerReset)은 씬에 남아 쓰지 않는다.
```
바꾼 뒤:
```csharp
        // 옛 팝업을 여는 길 셋은 지웠다 — 설정 초기화 팝업(TurnResetMenu — C4cd 검토 후속 M3, 캐릭터 앱 C6: 설정 초기화는 설정 창 '일반' 탭 맨 아래 인라인 확인 카드)과
        // 종료·재시작 확인 팝업(TurnShutdownMenu·TurnRebooterMenu — 캐릭터 앱 C9: 씬·프리팹·코드 어디서도 부르지 않았다). 옛 팝업들은 씬에 남아 쓰지 않는다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/Process/ProgramRebooter.cs` — «/// <summary>재시작 확인 팝업(없으면 확인 없이 동작).</s»:

바꾸기 전:
```csharp
        /// <summary>재시작 확인 팝업(없으면 확인 없이 동작).</summary>
```
바꾼 뒤:
```csharp
        /// <summary>옛 재시작 확인 팝업 — 여는 길은 없앴다(캐릭터 앱 C9). 씬이 이 칸과 닫는 길(OffAlertDisplay)을 참조하므로 칸은 남긴다.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/Process/ProgramRebooter.cs` — `AlertDisplayReboot` 근처:

바꾸기 전:
```csharp
        /// 재시작 확인 팝업을 표시합니다.
        /// </summary>
        public void AlertDisplayReboot()
        {
            if (rebootAlert != null)
                rebootAlert.SetActive(true);
        }

        /// <summary>
        /// 모든 알림 팝업을 닫습니다(씬 onClick이 부른다 — 옛 초기화 팝업을 여는 AlertDisplayReset은 지웠다, C4cd 검토 후속 M3).
```
바꾼 뒤:
```csharp
        /// 모든 알림 팝업을 닫습니다(씬 onClick이 부른다 — 옛 팝업을 여는 AlertDisplayReset(C4cd 검토 후속 M3)·AlertDisplayReboot(캐릭터 앱 C9 — 부르던 곳은 쓰지 않는
        /// PowerController.TurnRebooterMenu뿐이었다)는 지웠다).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/Process/ProgramShutdown.cs` — «// 종료 확인 팝업과 실제 종료(MonoBehaviour) — 프리팹의»:

바꾸기 전:
```csharp
// 종료 확인 팝업과 실제 종료(MonoBehaviour) — 프리팹의 UnityEvent 영속 콜(QuitGame)과 트레이 종료 메뉴가 부른다.
// 에디터에서는 플레이 모드 정지, 빌드에서는 Application.Quit.
// EN: Quit-confirmation popup and the actual quit (EditorApplication stop in the editor, Application.Quit in
//     builds). Invoked from prefab UnityEvents and the tray menu.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Windows.Process
{
    /// <summary>
    /// 프로그램 종료 기능을 담당하는 클래스입니다.
    /// 종료 확인 팝업을 띄우고, 실제 애플리케이션 종료를 처리합니다.
    /// </summary>
    public class ProgramShutdown : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        /// <summary>종료 확인 팝업(없으면 AlertDisplay는 아무 일도 하지 않는다).</summary>
```
바꾼 뒤:
```csharp
// 실제 종료(MonoBehaviour) — 프리팹의 UnityEvent 영속 콜(QuitGame — 옛 종료 확인 팝업의 [예]·[아니오])과 트레이 종료 메뉴가 부른다. 그 팝업을 여는 AlertDisplay는
// 지웠다(캐릭터 앱 C9 — 부르던 곳은 쓰지 않는 PowerController.TurnShutdownMenu뿐이었다).
// 에디터에서는 플레이 모드 정지, 빌드에서는 Application.Quit.
// EN: The actual quit (EditorApplication stop in the editor, Application.Quit in builds) and closing the old quit popup.
//     Invoked from prefab UnityEvents and the tray menu.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Windows.Process
{
    /// <summary>
    /// 프로그램 종료 기능을 담당하는 클래스입니다 — 실제 애플리케이션 종료와 옛 종료 확인 팝업 닫기.
    /// </summary>
    public class ProgramShutdown : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        /// <summary>옛 종료 확인 팝업 — QuitGame(false)가 닫는다(여는 길은 없앴다 — 캐릭터 앱 C9).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/Process/ProgramShutdown.cs` — `AlertDisplay` 근처:

바꾸기 전:
```csharp
        #region Public Methods (공개 메서드)

        /// <summary>
        /// 종료 확인 팝업을 화면에 표시합니다.
        /// </summary>
        public void AlertDisplay()
        {
            if (alertDisplay != null)
                alertDisplay.SetActive(true);
        }
        
        /// <summary>
        /// 게임을 종료하거나 팝업을 닫습니다.
```
바꾼 뒤:
```csharp
        #region Public Methods (공개 메서드)

        /// <summary>
        /// 게임을 종료하거나 팝업을 닫습니다.
```

주석:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs` — «/// <summary>녹음이 너무 짧다는 코드(서버가 앞뒤 조용한 부분»:

바꾸기 전:
```csharp
        /// <summary>녹음이 너무 짧다는 코드(서버가 앞뒤 조용한 부분을 잘라 잰다 — 조금 더 길게 다시 읽는다).</summary>
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 녹음이 너무 짧다는 코드 — 서버는 앞뒤 조용한 부분을 자르기 전 녹음 길이를 잰다(2초보다 짧으면 — 서버 speaker.MIN_SAMPLE_SECONDS). 조금 더 길게 다시 읽는다
        /// (C4cd 검토 후속 M7, 캐릭터 앱 C9 — 옛 주석은 '잘라 잰다'고 잘못 적었다).
        /// </summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/WidgetAdapters.cs` — «/// <summary>TMP_Dropdown의 "옵션 텍스트" 어댑터 »:

바꾸기 전:
```csharp
    /// <summary>TMP_Dropdown의 "옵션 텍스트" 어댑터 — 마이크 장치·리얼톡 픽셀처럼
    /// 저장값이 인덱스가 아니라 문자열인 경우. 목록에 없으면 0번으로 폴백(구 동작).</summary>
```
바꾼 뒤:
```csharp
    /// <summary>TMP_Dropdown의 "옵션 텍스트" 어댑터 — 마이크 장치처럼 저장값이 인덱스가 아니라 옵션 글인 경우. 목록에 없으면 0번으로 폴백(구 동작).
    /// 리얼톡 '화면 읽는 해상도'는 이것을 쓰지 않는다 — 선택지 글(쉬운 말)과 저장값(옛 영어 이름)이 달라 인덱스 어댑터 + Settings/GeneralTabModel로 바꾼다
    /// (C4cd 검토 후속 M7, 캐릭터 앱 C9 — 옛 주석은 '리얼톡 픽셀처럼'이라 적었다).</summary>
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.AboutCardSceneTests|OpenMascotAI.Settings.Tests.GeneralTabModelTests", "-testResults", "$Proj\Logs\c9_t7.xml", "-logFile", "$Proj\Logs\c9_t7.log")
Read-TestRun "$Proj\Logs\c9_t7.xml"
Show-CompileErrors "$Proj\Logs\c9_t7.log"
```

Expected: `total=8 passed=8 failed=0`(AboutCardSceneTests 3 + GeneralTabModelTests 5), `error CS` 없음(지운 길을 부르는 곳이 없다 — 남았다면 `CS1061`이 그 자리를 가리킨다; 그때는 멈추고 보고한다).

- [ ] **Step 5: 번역 표 — `sync` 한 번, 채움 하나, 게이트**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +0 −0 → 1097개`, `web: +0 −0 → 1702개`(한국어 글은 바뀌지 않는다).

채움 `fill_c9_t7_client.json`(이미 있는 키의 영어만 — C4cd 검토 후속 M7):

```json
{
  "처음 비밀번호는 3545예요.": "The default password is 3545.",
  "받아서 적용하고 앱을 다시 시작해요": "Downloads and applies it, then restarts the app"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c9_t7_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 2개 채움`, `[]`, `OK`(번역 표 1097개 — `pending 0개 · keep 71개`), `위반 3건 · 기준치 0건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`(그대로 — 이 계획의 끝 게이트).

- [ ] **Step 6: 커밋**

커밋 메시지 `c9_t7_msg.txt`:

```text
refactor(client): 리얼톡 화면 읽는 해상도 해석 규칙 하나(GeneralTabModel.PixelHeights·PixelHeightOf — 캡처도 드롭다운과 같은 해석, 옛 RealtimePixelEnums 지움, C4cd 검토 후속 M5), 쓰지 않는 옛 종료·재시작 팝업으로 가는 죽은 길(PowerController.TurnShutdownMenu·TurnRebooterMenu, ProgramRebooter.AlertDisplayReboot, ProgramShutdown.AlertDisplay — 씬이 참조하는 칸과 닫는 길은 남긴다), 주석 셋과 영어 둘(M7), 정보 탭 이름 대조 테스트가 AboutTabView 코드의 이름도 본다(C5·C6 검토 후속 M5) — 캐릭터 앱 C9

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/GeneralTabModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/Watchers/DesktopObserver.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UISettingEnums.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/PowerController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/Process/ProgramRebooter.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/Process/ProgramShutdown.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/WidgetAdapters.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/GeneralTabModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/AboutCardSceneTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json
git status --short
git commit -F "<스크래치>\c9_t7_msg.txt"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---
### Task 8: 전체 확인 — EditMode 전체(순수 글 내보내기 모든 자리 금지어 0)·게이트·Win64 빌드·실빌드 '후' 세트(모든 화면 한국어·영어, 기본 보기 금지어 0·넘친 글 0)

**Files:** (코드 변경 없음 — 실패가 나오면 고친 커밋을 그 Task의 꼴로 더하고 이 Task를 다시 돈다. 넘친 글은 Step 5의 규칙대로. 결과 파일·캡처는 스크래치에만)

- [ ] **Step 1: EditMode 전체(스크래치 사본) — 순수 글 내보내기(스펙 §10-1 가)를 함께 쏟는다**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
$env:OMA_UITEXT_DIR = "<스크래치>\c9out\pure"
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c9_full.xml", "-logFile", "$Proj\Logs\c9_full.log")
Remove-Item Env:OMA_UITEXT_DIR
Read-TestRun "$Proj\Logs\c9_full.xml"
Show-CompileErrors "$Proj\Logs\c9_full.log"
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
& $PY "<스크래치>\c9check.py" $R "<스크래치>\c9out\pure\pure.json" --zero-all --no-overflow-all --where-has "chat=관리 패널 홈에서 서버 상태를 확인해 주세요." "chat=Check the server status on the control panel" "settings=서버에 연결되면 등록 상태가 보여요." "settings=멈췄어요. 다시 하려면 [등록]이나 [보정]을 눌러 주세요." --where-lacks "chat=모니터링" "chat=LLM" "settings=서버 연결 필요" "settings=취소됨"
```

Expected: `total=B+52`(Task 0 +29·Task 1 +5·Task 2 +0·Task 3 +6·Task 4 +1·Task 5 +4·Task 6 +4·Task 7 +3 — C7·C8 끝이 3632이면 3684), `failed=1`(준비와 같은 `OrtUnityEnvTest.GetOrtLibPathExists`만), `skipped=2`(기본 제공 움직임 이름표 1:1 테스트는 건너뛰지 않는다 — 사본에 `CharacterPacks\DefaultVrma`가 있다, Task 0 Step 4), `error CS` 없음; c9check 종료 코드 0 — 순수 글 내보내기(`[UiTextDump] pure N → …\pure.json`이 로그에 있다)의 **모든 자리 금지어 0건**(C7·C8 끝에는 `chat` 8건 — 대화 실패 안내, Task 1이 고쳤다), 넘친 글 0(순수 내보내기는 칸이 없어 늘 0), 대화 실패 안내·내 목소리 카드의 새 글이 있고 옛 글이 없다.

- [ ] **Step 2: 스크립트 게이트·번역 표·관리 패널 테스트, 씬·TMP 설정·관리 패널의 바뀐 파일**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py missing web
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
git diff --stat <시작 커밋> -- OpenMascotAI_Client/Assets/Scenes OpenMascotAI_Client/Assets/Prefabs "OpenMascotAI_Client/Assets/TextMesh Pro"
git diff --name-only <시작 커밋> -- OpenMascotAI_Server docs
```

Expected: `P+1 passed, S skipped`(준비의 수에 Task 2의 하나 — 검증 때 `278 passed, 3 skipped`); `[]`; `[]`; `OK`(번역 표 1097개·관리 패널 1702개 — `pending 0개 · keep 71개`); **`위반 3건 · 기준치 0건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`**(기준치 0 — 스펙 §11의 9 '금지어 0건'); 관리 패널 정적 테스트 준비와 같은 수 모두 통과; 씬·프리팹·TMP 설정 줄은 세 파일만 — `Scenes/MainScene.unity`·`Scenes/IntroScene.unity`(Task 3 베이크), `TextMesh Pro/Resources/TMP Settings.asset`(Task 6 한 줄; 프리팹은 바뀌지 않는다); 마지막 줄은 `docs/superpowers/specs/2026-10-16-character-app-ui-design.md` 하나뿐(Task 0 — 관리 패널 `OpenMascotAI_Server`는 바뀌지 않는다; `<시작 커밋>`은 준비 Step 5의 마지막 줄에 적은 커밋).

- [ ] **Step 3: Win64 빌드(끝 상태)**

```powershell
. "<스크래치>\c9unity\c9unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$Tmp\omac9b", "-logFile", "$Proj\Logs\c9_build.log") -TimeoutMin 60
Select-String -Path "$Proj\Logs\c9_build.log" -Encoding UTF8 -Pattern "\[PlayerBuild\]"
Show-CompileErrors "$Proj\Logs\c9_build.log"
Select-String -Path "<스크래치>\c9build\OpenMascotAI_Data\boot.config" -Pattern "^force-d3d11-bitblt-model" | ForEach-Object { $_.Line }
```

Expected: `[PlayerBuild] Succeeded errors=0 …`(경고 수는 실행마다 다를 수 있다 — 참고로 보고에 적는다), `error CS` 없음, `force-d3d11-bitblt-model=` 줄(없으면 실빌드를 띄우지 말고 머리글의 'PC가 멈췄으면' 순서대로 — 준비 Step 6과 같다).

- [ ] **Step 4: 실빌드 준비 — 확인, 변수**

준비 Step 7의 확인 ①·②를 다시 본다(사용자 앱이 꺼져 있다, 스크래치 포트가 비었다, 다른 Unity·앱이 돌지 않는다). 매 실행 투명 창 검사가 돈다. 도움말 탭은 `-guidebuiltin`으로 원격 문서를 받지 않는다. 이 Task의 실행은 `--shots`로 '후' 캡처를 함께 남긴다(Task 9가 본다). 확인 창 미리보기(`-confirmpreview`)는 고급 보기로 돈다(서버 다시 시작·자비스 허용 카드는 고급에만 있다). **글 쏟기의 넘친 글에는 이제 줄바꿈 없는 글의 가로 넘침도 든다**(Task 0 M-2 — 준비의 '전' 세트는 이 표시가 없던 시작 빌드라 견줄 수 없다; 그래서 이 Task는 '전'과의 대조가 아니라 넘친 글 0을 본다 — Step 5의 규칙).

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $B = "<스크래치>\c9build"; $O = "<스크래치>\c9out"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$PP = @("-panelports", "47994-47997", "-guidebuiltin")
$A = "$O\after"
$TALL = 'windows=[{\"id\":\"Win_Setting\",\"hasSize\":true,\"w\":920,\"h\":2000},{\"id\":\"Win_Log\",\"hasSize\":true,\"w\":820,\"h\":2000},{\"id\":\"Win_CharMap\",\"hasSize\":true,\"w\":760,\"h\":2000}]'
$R2 = "server.ip=s:192.0.2.1"
$TS = @("-settingstab", "Live2D,Live2Db,Graphic,Jarvis,Jarvisb,Voice,Voiceb,Server,Etc,Etcm,Etcb,Lock,Update,Guide,Guidem,Guideb,About", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$TSA = @("-settingstab", "Live2D,Live2Db,Graphic,Graphicb,Jarvis,Jarvism,Jarvisb,Voice,Voiceb,Server,Serverb,Etc,Etcm,Etcb,Lock,Update,Guide,About,Debug,Debugb", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$TV = @("-vadmissing", "-settingstab", "Voice,Voiceb", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$LW = @("-logwindow", "-logwindowdelay", "10", "-logwindowsettle", "4")
$MW = @("-mappingwindow", "-mappingwindowdelay", "10", "-mappingwindowsettle", "4")
$CP = @("-confirmpreview", "reset,lock,reboot,voice,jarvis,language,close,mapdelete,mapgroup,logfail,logdelete,resetclose", "-confirmpreviewdelay", "10", "-confirmpreviewstep", "3")
$AL = @("-characteralert", "-characteralertdelay", "10")
$CM = @("-contextmenu", "-contextmenudelay", "10", "-contextmenuhold", "3")
$OK = @("[DebugArgs] 한글 줄바꿈 규칙: modern (TMP Settings)", "[UiBootstrap] 글 높이 맞춤 8/8곳", "[SettingsLayout] 설정 카드 순서 — 스펙과 일치", "[SettingsLayout] 단계 표 대상 — 씬과 일치", "[SettingsLayout] 탭 별칭·페이지 단계·하단 줄 숨김 탭 — 탭과 일치", "[SettingsView] '바로 저장' 표시 풍선 6곳", "'사용한 라이브러리' 접힘(4줄 — 강조색 링크 4줄)", "[UiBootstrap] 팝업 머리 ✕ 여백 10곳", "[UiBootstrap] 자비스 배선 완료 — 호스트 설치 + 설정 탭 조립")
$BAD = @("단계 표지가 없는 설정 줄", "단계 표에 없는 코드 줄 Id", "탭 표가 지금 탭과 다름", "설정 카드 순서가 스펙(SettingsLayoutSpec)과 다름", "단계 표(SettingLevels)에 있는데 씬에 없는 줄", "위젯 결손", "카드 구성 결손", "페이지 구성 결손", "[CharacterMapping]", "'바로 저장' 배지 원본", "글 높이 맞춤 — 글 없음", "[DebugTab] '캐릭터' 카드 진단 줄 생략", "-contextmenu —", "-mappingwindow —", "-confirmpreview — 설정 컨트롤러", "확인 카드 없음", "닫기 확인 카드 없음", "표정·모션 창 없음", "대화 기록 창 없음", "받기 줄에 세로 묶음이 없어", "사용 조건 링크 생략", "건너뜀")
```

`$OK`의 첫 줄은 Task 6 뒤로 확인 실행(`-uitextdump`)에서만 찍힌다 — 이 Task의 실행은 모두 글 쏟기를 하므로 늘 있다(현대 한글 줄바꿈이 실빌드에 실렸다). `$BAD`의 뒤 넷은 이 계획의 새 경고(무인 미리보기 `close`·`logdelete`의 카드 없음, 말 감지 파일 카드 받기 줄·동의 링크)다. `$OK`의 '강조색 링크 4줄'은 Task 5의 라이브러리 링크 색이다(정보 탭 배치가 기동 때 넷을 칠한 수 — 접힌 채라 캡처에는 없다).

- [ ] **Step 5: 실빌드 — 한국어 모든 화면, 금지어 0·넘친 글 0·새 글·옛 글**

```powershell
& $PY "<스크래치>\c9run.py" $B $A s_ko --set $TALL --shots --expect 18 --seconds 240 --log-has @OK --log-lacks @BAD -- -uitextdump "$A\s_ko.json" @PP @TS
& $PY "<스크래치>\c9check.py" $R "$A\s_ko.json" --zero-all --no-overflow-all --where-has "settings/Voice=서버에 연결되면 등록 상태가 보여요." "settings/About=사용설명서  ·  GitHub  ·  새 버전 받기  ·  문의" --where-lacks "settings/Voice=서버 연결 필요" "settings/About=    ·    "
& $PY "<스크래치>\c9run.py" $B $A sa_ko --set $TALL --shots --expect 21 --seconds 260 --log-has @OK --log-lacks @BAD -- -uiview advanced -uitextdump "$A\sa_ko.json" @PP @TSA
& $PY "<스크래치>\c9check.py" $R "$A\sa_ko.json" --no-overflow-all --where-has "settings/Jarvis=캐릭터 앱 — 보이기·숨기기, 모드·위치·캐릭터 바꾸기, 종료·재시작" "settings/Jarvis=범위를 모든 드라이브로 넓히기 (첫 색인이 오래 걸려요)" --where-lacks "settings/Jarvis=마스코트 자신" "settings/Jarvis=확인 패널에"
& $PY "<스크래치>\c9run.py" $B $A v_ko --set $TALL --shots --expect 3 --seconds 150 --log-has @OK --log-lacks @BAD -- -uitextdump "$A\v_ko.json" @PP @TV
& $PY "<스크래치>\c9check.py" $R "$A\v_ko.json" --zero-all --no-overflow-all --where-has "settings/Voice=사용 조건에 동의해요" --where-lacks "settings/Voice=silero" "settings/Voice=VAD"
& $PY "<스크래치>\c9run.py" $B $A l_ko --set $TALL --shots --expect 2 --seconds 120 --log-has @OK --log-lacks @BAD -- -uitextdump "$A\l_ko.json" @PP @LW
& $PY "<스크래치>\c9check.py" $R "$A\l_ko.json" --zero-all --no-overflow-all --where-has "log=대화 기록"
& $PY "<스크래치>\c9run.py" $B $A m_ko --set $TALL --shots --expect 2 --seconds 120 --log-has @OK --log-lacks @BAD -- -uitextdump "$A\m_ko.json" @PP @MW
& $PY "<스크래치>\c9check.py" $R "$A\m_ko.json" --zero-all --no-overflow-all --where-has "mapping=표정·모션 설정" "mapping=바로 저장" "mapping=감정별 표정" --where-lacks "mapping=부위별 터치 반응" "mapping=니다"
& $PY "<스크래치>\c9run.py" $B $A ma_ko --set $TALL --shots --expect 2 --seconds 120 --log-has @OK --log-lacks @BAD -- -uiview advanced -uitextdump "$A\ma_ko.json" @PP @MW
& $PY "<스크래치>\c9check.py" $R "$A\ma_ko.json" --no-overflow-all --where-has "mapping=부위별 터치 반응" "mapping=부위 추가" --where-lacks "mapping=니다"
& $PY "<스크래치>\c9run.py" $B $A c_ko --shots --expect 14 --seconds 260 --log-has @OK --log-lacks @BAD -- -uiview advanced -uitextdump "$A\c_ko.json" @PP @CP
& $PY "<스크래치>\c9check.py" $R "$A\c_ko.json" --zero confirm/ intro/ --no-overflow-all --where confirm/reset confirm/lock confirm/reboot confirm/voice confirm/jarvis confirm/language confirm/close confirm/mapdelete confirm/mapgroup confirm/logfail confirm/logdelete --where-has "confirm/close=설정 창 닫기" "confirm/close=저장하지 않고 닫을까요?" "confirm/logdelete=전체 삭제" "confirm/logdelete=대화 기록을 모두 지울까요?" --where-lacks "confirm/close=알림" "confirm/logdelete=알림"
& $PY "<스크래치>\c9run.py" $B $A al_ko --shots --expect 3 --seconds 150 --log-has @OK --log-lacks @BAD -- -uitextdump "$A\al_ko.json" @PP @AL
& $PY "<스크래치>\c9check.py" $R "$A\al_ko.json" --zero-all --no-overflow-all
& $PY "<스크래치>\c9run.py" $B $A cm_ko --shots --expect 2 --seconds 120 --log-has @OK "[DebugArgs] -contextmenu shown rect=" --log-lacks @BAD -- -uitextdump "$A\cm_ko.json" @PP @CM
& $PY "<스크래치>\c9check.py" $R "$A\cm_ko.json" --zero-all --no-overflow-all --where-has "contextmenu=대화 기록" "contextmenu=잠금·비밀번호" "contextmenu=먼저 말 걸기 30분 쉬기"
& $PY "<스크래치>\c9run.py" $B $A ri_ko --set $R2 --shots --expect 1 --seconds 150 -- -uitextdump "$A\ri_ko.json" @PP
& $PY "<스크래치>\c9check.py" $R "$A\ri_ko.json" --zero-all --no-overflow-all --present "방화벽 여는 방법 ↗"
```

Expected: 모든 실행의 `투명 창 검사` `통과`(`ri_ko`는 메인 화면 전에 끝나 `메인 화면 그림 없음`이어도 된다), `Exception 줄 0개`, 종료 코드 0, `shown` 수는 `--expect`대로(시작 화면 1 + 설정 창 17·고급 20·말 감지 파일 없을 때 2·대화 기록 창 1·표정·모션 창 1·확인 카드 열하나와 닫기 확인 둘(`resetclose`)·알림 둘·우클릭 메뉴 1, `ri_ko`는 원인 R2 하나), 로그에 `$OK` 줄이 있고 `$BAD` 줄이 없다; c9check 모두 종료 코드 0 — **기본 보기 파일(설정 창 기본·말 감지 파일 없을 때·대화 기록 창·표정·모션 창 기본·알림·우클릭 메뉴·시작 화면 원인 둘 — 매 실행의 첫 `intro/LocalOff` 포함)의 금지어 0건**(`--zero-all`)과 **확인 카드 열하나의 금지어 0건**(`c_ko`는 고급 보기로 돈다 — 카드 자리 `confirm/`와 시작 화면 `intro/`만 `--zero`), **모든 파일의 넘친 글 0**(`--no-overflow-all` — 고급 보기 둘 포함: 자비스 '도구 허용' 긴 줄이 Task 5로 줄었다); 새 글(내 목소리 카드 상태 줄·정보 탭 링크 사이 두 칸·자비스 '도구 허용' 새 줄·동의 줄의 보이는 글·닫기 확인 카드 머리 '설정 창 닫기'·대화 기록 삭제 확인 머리 '전체 삭제')이 있고 옛 글('서버 연결 필요'·네 칸 간격·'마스코트 자신'·링크 주소·'알림' 머리)이 없다. 고급 보기의 금지어(기술 이름 — 검사 대상이 아니다, 스펙 §5-1)는 수만 보고에 적는다(실행마다 다를 수 있다 — 참고; C7·C8 끝 `sa_ko` 121 — 개발자 도구 116·그래픽 5).

넘친 글이 나오면(`넘침 ko <자리> <경로> — <글>`):
1. 그 자리의 그림(`…_ko_NN_….png`)을 열어 그 글이 정말 잘리거나 칸 밖으로 나가 다른 글·카드 가장자리에 겹치는지 본다. **가로 넘침은 이 계획이 처음 세는 것**이라(Task 0 M-2) 시작 상태에도 있던 넘침일 수 있다 — 칸 밖으로 한두 픽셀 나갔을 뿐 눈에 띄지 않으면 그 경로와 폭을 보고에 적고 넘어간다(이 계획에서 고칠 것이 아니다 — Task 9의 '남은 것').
2. 정말 보기에 깨졌으면 고친다 — (가) 영어 글이 길면 그 영어를 줄인다(채움 — 번역 표 도구로, 한국어 글은 그대로); (나) 한국어 글이 높이가 고정된 칸에서 잘리면 그 경로를 `SettingsLayoutSpec.FitTexts`에 더한다(런타임 — `HangulLineBreakTests.FitTexts_AreTheEightHintTexts`의 수도 함께); (다) 폭이 좁은 이름 칸이면 `LabelWidths`(베이크 — C4cd의 '마이크·리얼톡을 지난번 상태로 켜기'와 같은 꼴); (라) 이 계획이 바꾼 글이면 그 글을 줄인다. 씬을 손으로 고치지 않는다. 고친 것은 커밋 하나(`fix(client): 넘친 글 …` — 캐릭터 앱 C9 Task 8 후속)로 하고 Step 1부터 이 Task를 다시 돈다.
3. 고칠 곳이 다섯 곳을 넘거나, 고치면 다른 화면이 깨지거나, 한국어 기본 보기 글이 흔들리면 **억지로 하지 말고 멈추고 보고한다**.

- [ ] **Step 6: 실빌드 — 영어(같은 화면)**

```powershell
& $PY "<스크래치>\c9run.py" $B $A s_en --set $TALL --shots --expect 18 --seconds 240 --log-has @OK --log-lacks @BAD -- -uilang en -uitextdump "$A\s_en.json" @PP @TS
& $PY "<스크래치>\c9check.py" $R "$A\s_en.json" --zero-all --no-overflow-all --where-has "settings/Voice=Your enrollment status shows once the server is connected." "settings/About=Manual  ·  GitHub  ·  Get the new version  ·  Contact"
& $PY "<스크래치>\c9run.py" $B $A sa_en --set $TALL --shots --expect 21 --seconds 260 --log-has @OK --log-lacks @BAD -- -uiview advanced -uilang en -uitextdump "$A\sa_en.json" @PP @TSA
& $PY "<스크래치>\c9check.py" $R "$A\sa_en.json" --no-overflow-all --where-has "settings/Jarvis=This app - show/hide, modes, position, character, quit" "settings/Jarvis=PowerShell, commands, writing .exe files (incl. protected)"
& $PY "<스크래치>\c9run.py" $B $A v_en --set $TALL --shots --expect 3 --seconds 150 --log-has @OK --log-lacks @BAD -- -uilang en -uitextdump "$A\v_en.json" @PP @TV
& $PY "<스크래치>\c9check.py" $R "$A\v_en.json" --zero-all --no-overflow-all --where-lacks "settings/Voice=silero"
& $PY "<스크래치>\c9run.py" $B $A l_en --set $TALL --shots --expect 2 --seconds 120 --log-has @OK --log-lacks @BAD -- -uilang en -uitextdump "$A\l_en.json" @PP @LW
& $PY "<스크래치>\c9check.py" $R "$A\l_en.json" --zero-all --no-overflow-all --where-has "log=Chat history" "log=Chat only" --where-lacks "log=Show chat only"
& $PY "<스크래치>\c9run.py" $B $A m_en --set $TALL --shots --expect 2 --seconds 120 --log-has @OK --log-lacks @BAD -- -uilang en -uitextdump "$A\m_en.json" @PP @MW
& $PY "<스크래치>\c9check.py" $R "$A\m_en.json" --zero-all --no-overflow-all --where-has "mapping=Expressions & motions"
& $PY "<스크래치>\c9run.py" $B $A ma_en --set $TALL --shots --expect 2 --seconds 120 --log-has @OK --log-lacks @BAD -- -uiview advanced -uilang en -uitextdump "$A\ma_en.json" @PP @MW
& $PY "<스크래치>\c9check.py" $R "$A\ma_en.json" --no-overflow-all
& $PY "<스크래치>\c9run.py" $B $A c_en --shots --expect 14 --seconds 260 --log-has @OK --log-lacks @BAD -- -uiview advanced -uilang en -uitextdump "$A\c_en.json" @PP @CP
& $PY "<스크래치>\c9check.py" $R "$A\c_en.json" --zero confirm/ intro/ --no-overflow-all --where-has "confirm/close=Close settings" "confirm/logdelete=Delete all"
& $PY "<스크래치>\c9run.py" $B $A al_en --shots --expect 3 --seconds 150 --log-has @OK --log-lacks @BAD -- -uilang en -uitextdump "$A\al_en.json" @PP @AL
& $PY "<스크래치>\c9check.py" $R "$A\al_en.json" --zero-all --no-overflow-all
& $PY "<스크래치>\c9run.py" $B $A cm_en --shots --expect 2 --seconds 120 --log-has @OK --log-lacks @BAD -- -uilang en -uitextdump "$A\cm_en.json" @PP @CM
& $PY "<스크래치>\c9check.py" $R "$A\cm_en.json" --zero-all --no-overflow-all --where-has "contextmenu=Chat history" "contextmenu=Lock & password"
& $PY "<스크래치>\c9run.py" $B $A ri_en --set $R2 --shots --expect 1 --seconds 150 -- -uilang en -uitextdump "$A\ri_en.json" @PP
& $PY "<스크래치>\c9check.py" $R "$A\ri_en.json" --zero-all --no-overflow-all
```

Expected: 모든 실행의 `투명 창 검사` `통과`·`Exception 줄 0개`·종료 코드 0, `shown` 수는 한국어와 같고, c9check 모두 종료 코드 0 — **영어 화면도 기본 보기 금지어 0건·모든 파일 넘친 글 0**; 영어 새 글(내 목소리 카드·정보 탭 링크 줄·자비스 '도구 허용' 짧은 줄·'Chat only'·닫기 확인 'Close settings'·'Delete all' 머리)이 있다. 우클릭 메뉴의 'Lock & password'는 TMP라 '&'가 그대로 보인다(Windows 트레이 메뉴의 '&&'는 Task 0의 테스트가 본다 — 트레이 메뉴 그림은 사용자 점검표). 넘친 글이 나오면 Step 5의 규칙대로.

- [ ] **Step 7: 정리**

스크래치 빌드만 끈다(경로로 골라 사용자 앱을 끄지 않게):

```powershell
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c9build*" } | Stop-Process
Get-NetTCPConnection -LocalPort 47546, 47994, 47995, 47996, 47997 -State Listen -ErrorAction SilentlyContinue
```

Expected: 마지막 줄이 비어 있다. 빌드 폴더의 `settings.json`·로그는 Task 9 끝에 지운다.

---
### Task 9: '후' 캡처 전체 검토('전'과 나란히 — 같은 머리 두 번·잘린 글·겹침), 금지어 수(보고용), 정리, C1~C9 사용자 실측 점검표 한 장, 덩어리 3 넘길 목록

스펙 §11의 9: '후' 캡처 검토·실측 점검표·덩어리 3(설명서)에 넘길 목록. 캡처는 창 사각형만(`--shots`) — 화면에 사용자의 다른 창이 비칠 수 있으므로 캡처·글 쏟기 파일은 스크래치에만 두고 커밋하지 않으며 보고에도 옮기지 않는다. **시작 화면 그림(`…_01_intro_…`)은 열지 않는다** — 시작 화면은 창이 화면 전체라 바탕화면이 함께 찍힐 수 있다; 시작 화면 글은 글 쏟기(`intro/…`)로 보고, '↗' 모양은 서버 연결·업데이트 탭 그림과 사용자 점검표로 본다.

**Files:** (코드 변경 없음 — 결과는 보고만. 그림에서 잘림·겹침을 찾으면 Task 8 Step 5의 규칙대로 고친 커밋을 더하고 Task 8을 다시 돈다)

- [ ] **Step 1: '후' 전체 보기와 '전'·'후' 나란히 — 같은 머리가 잇달아 두 번 나오지 않는다, 글이 잘리거나 겹치지 않는다**

'후'(`<스크래치>\c9out\after\` — Task 8의 `s_…`·`sa_…`·`v_…`·`l_…`·`m_…`·`ma_…`·`c_…`·`al_…`·`cm_…` × 한국어·영어)를 **모두** 연다(스펙 §11의 9 — 모든 탭·창·확인 카드·알림·우클릭 메뉴, 기본·고급). 글 쏟기는 한 화면의 같은 글을 하나로 모으므로 겹친 머리는 그림으로만 보인다 — **모든 탭·창의 맨 위 그림에서 같은 글의 머리가 잇달아 두 번 나오지 않고, 어느 그림에서도 글이 칸에서 잘리거나 다른 글·버튼·카드 가장자리에 겹치지 않는다.** 그다음 이 계획이 바꾼 화면은 '전'(`<스크래치>\c9out\before\` — 준비 Step 8·9; 시작 빌드)과 나란히 본다(번호는 `shown` 차례 — 같은 번호가 같은 화면):
- **소리·마이크 탭**(`bs_ko_02_settingstab_Voice` ↔ `s_ko_…_Voice`, 영어 같음): 내 목소리 카드 상태 줄이 "서버에 연결되면 등록 상태가 보여요."(전 "서버 연결 필요") — 줄 안에서 잘리지 않는다.
- **말 감지 파일 없을 때**(`bv_ko_02`·`bv_ko_03` ↔ `v_ko_02`·`v_ko_03`, 영어 같음): 카드 위쪽 빈 칸이 없어졌다(제목 자리·숨은 진행 칸 몫 — 안내 글이 카드 머리 바로 아래); 동의 줄 '사용 조건에 동의해요'가 강조색 밑줄(전 #0000EE 진파랑)이고 [받기]가 그 아래에 있다; 카드 아래 다음 카드와 겹치지 않는다.
- **서버 연결·업데이트 탭**(`bs_ko_03`·`bs_ko_04` ↔ `s_ko_…_Server`·`…_Update`): '↗'(바깥 링크)가 파란 그림 글자가 아니라 둘레 글과 같은 색의 단색 글자다. '▸ 자세히'의 접힘 표시가 작은 ▸다(전 큰 ▶ — Task 6의 대체 글꼴이 그 글자도 그린다; 정보 탭 '▸ 사용한 라이브러리'·실패 알림도 같다).
- **정보 탭**(`bs_ko_05` ↔ `s_ko_…_About`): 링크 넷이 '  ·  '으로 모여 있고(전에는 줄 전체로 벌어졌다), 개발자 표기와 링크 줄 사이에 빈 줄이 있다. 펼친 '사용한 라이브러리' 링크 넷의 강조색은 접힌 채라 그림에 없다 — Task 8 `$OK`의 '강조색 링크 4줄'과 점검표 53번.
- **자비스 탭 고급**(`bsa_ko_02~04` ↔ `sa_ko_…_Jarvis`·`…_Jarvism`·`…_Jarvisb`, 영어 `bsa_en_…` ↔ `sa_en_…`): '도구 허용'의 줄이 '…' 없이 끝까지 보인다('캐릭터 앱 — …'·'"네, 다시 묻지 않기" 버튼 보이기 — …'·'파일 이름 색인 — …'·'범위를 모든 드라이브로 넓히기 (…)'; 영어 'This app - …'·'PowerShell, commands, …'); 확인용 설정은 파일 색인이 꺼져 있다 — 그 아래 두 칸('범위를 모든 드라이브로 넓히기'·'상주 감시')의 **스위치도 흐리다**(전에는 글만 회색, 스위치는 진했다).
- **가운데 확인 카드**(`bc_ko_03_confirmpreview_language` ↔ `c_ko_…_language`, 새 `c_ko_…_close`): 카드 판이 불투명하고 가장자리 너머로 뒤 글(칸 이름 첫 글자·'설정 초기화' 머리)이 비치지 않는다; 딤 아래 창은 어둡게 비쳐 보인다(어느 창의 카드인지 안다); 닫기 확인 카드 머리 '설정 창 닫기'(전 '알림' — 영어 'Close settings').
- **내 목소리 지우기 확인**(`bc_ko_02_confirmpreview_voice` ↔ `c_ko_…_voice`): 펼친 카드가 아래 줄(엄격도)과 겹치지 않는다(C5·C6 사용자 실측이 아직 못 본 것).
- **대화 기록 창**(`bl_ko_02`·`bl_en_02` ↔ `l_ko_02`·`l_en_02`): 영어 툴바 'Chat only'가 잘리지 않는다(전 'Show chat…'); 새 그림 `c_ko_…_logdelete`·`c_en_…`: 삭제 확인 카드 머리 '전체 삭제'(전 '알림'), 판이 불투명하다.
- **표정·모션 창**(Task 8 `m_ko_02`·`ma_ko_02`·영어): 빈 목록 안내 "켜진 모션이 없어서 …"가 칸 가운데에 있다(전에는 칸 맨 위에 붙었다 — 확인용 캐릭터의 목록이 비었을 때만 보인다); 줄 이름·출처 표시가 잘리지 않는다. 3D 캐릭터의 기본 제공 줄 한국어 이름표(Task 0 I-5)는 확인용 빌드가 2D 캐릭터로 떠서 그림에 없다 — 사용자 점검표.
- **시작 화면**(글 쏟기 `intro/LocalOff`·`intro/RemoteUnreachable` — 그림은 열지 않는다): 원인 화면 글에 금지어가 없다(Task 8의 `--zero-all`), R2에 '방화벽 여는 방법 ↗'.
- **확인 카드 열하나·실패 알림·우클릭 메뉴**(`c_…`·`al_…`·`cm_…` — 한국어·영어): 이 계획이 바꾸지 않은 카드는 C7·C8 그대로다(글 줄이 늘어 버튼과 겹치지 않는지만); 우클릭 메뉴 영어 'Lock & password'의 '&'가 보인다.
- **넘친 글**: Task 8의 `--no-overflow-all`이 0이었으면 확인만, 가로 넘침을 '눈에 띄지 않음'으로 넘긴 경로가 있으면(Task 8 Step 5의 1) 그 그림에서 한 번 더 본다.

찾은 것을 보고에 적는다(그림 이름과 무엇이 어떻게 — 그림은 옮기지 않는다).

- [ ] **Step 2: 금지어·넘친 글 수 — '전'과 견주기(보고용)**

`c9check.py`의 `자리별:`·`넘친 글` 줄로 '전'(준비 Step 8·9)과 '후'(Task 8)를 적는다. 기본 보기는 '후'가 0이다(Task 8의 `--zero-all`·`--no-overflow-all`). 고급 보기의 금지어와 빌드 경고 수는 실행마다 다를 수 있다 — 참고로만 적는다:

| 모음 | 전(C7·C8 끝 — 준비) | 후(C9 — Task 8) | 비고 |
|---|---|---|---|
| 순수 글 내보내기(모든 자리) | 8(`chat` — C7·C8 Task 8 검증) | 0 | 대화 실패 안내(Task 1) |
| 설정 창 기본 열 탭·말 감지 파일 없을 때(`settings/` — 한국어·영어) | (적는다 — `bs_ko`·`bv_ko`·영어) | 0·0 | |
| 대화 기록 창·표정·모션 창 기본·확인 카드 열하나·알림·우클릭 메뉴·시작 화면 | (적는다 — '전' 세트에 있는 것만) | 0·0 | |
| 넘친 글(기본·고급 — 한국어·영어) | (적는다 — `bsa_ko` 넷·`bsa_en` 둘·`bl_en` 하나; 가로 넘침은 세지 않았다) | 0 | 가로 넘침은 '후'에서 처음 센다(Task 0 M-2) |
| 고급 보기(`sa_…`·`ma_…`) 금지어 | (적는다 — 참고) | (적는다 — 참고) | 검사 대상이 아니다(기술 이름 — 스펙 §5-1) |
| 정적 게이트 | 위반 19건 · 기준치 14건 · 예외 5건 | 위반 3건 · 기준치 0건 · 예외 3건 · 새 위반 0 · 고쳐짐 0 | 남는 예외 셋 — 그래픽 '수직 동기화(VSync)' 두 언어·관리 패널 '문제가 생겼습니다' |
| 빌드 경고 | (준비 Step 6 — 참고) | (Task 8 Step 3 — 참고) | 실행마다 다를 수 있다 |

- [ ] **Step 3: 정리**

스크래치 빌드가 남았으면 끄고(Task 8 Step 7과 같다), 빌드 폴더의 확인용 설정·사본 제품의 레지스트리(실빌드의 키와 사본 프로젝트 EditMode 실행이 남긴 에디터 키)·LocalLow·순수 글 내보내기 폴더를 지운다(이름 끝이 `OpenMascotAI C9 Check`인 것만 — 사용자 앱의 `…\OpenMascotAI` 키·폴더는 있는지만 본다; 빌드 폴더 `<스크래치>\c9build`의 다른 파일과 실제 저장소의 `Builds` 폴더는 건드리지 않는다):

```powershell
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c9build*" } | Stop-Process
Remove-Item "<스크래치>\c9build\settings.json" -ErrorAction SilentlyContinue
Remove-Item "HKCU:\Software\MelissaIndustry\OpenMascotAI C9 Check" -Recurse -ErrorAction SilentlyContinue
Remove-Item "HKCU:\Software\Unity\UnityEditor\MelissaIndustry\OpenMascotAI C9 Check" -Recurse -ErrorAction SilentlyContinue
Remove-Item "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI C9 Check" -Recurse -ErrorAction SilentlyContinue
Test-Path "<스크래치>\c9build\settings.json", "HKCU:\Software\MelissaIndustry\OpenMascotAI C9 Check", "HKCU:\Software\Unity\UnityEditor\MelissaIndustry\OpenMascotAI C9 Check", "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI C9 Check"
Test-Path "HKCU:\Software\MelissaIndustry\OpenMascotAI", "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI"
Get-NetTCPConnection -LocalPort 47546, 47994, 47995, 47996, 47997 -State Listen -ErrorAction SilentlyContinue
git status --short
```

Expected: 첫 `Test-Path` 넷 모두 `False`; 둘째 줄은 사용자 앱의 것 — 있으면 `True`(지우지 않았다 — 있는지만 본다; 이 PC에서 사용자 앱을 쓰지 않았으면 `False`일 수 있다); 포트 줄은 비어 있다; `git status --short`에 이 계획의 커밋 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고). 정션 `%TEMP%\omac9`·`%TEMP%\omac9b`는 다음 단계가 쓸 수 있으니 그대로 둔다(지울 때는 `cmd /c rmdir "%TEMP%\omac9"` — 정션만 지워지고 스크래치 사본은 남는다). 캡처·글 쏟기 파일(`<스크래치>\c9out`)과 커밋 메시지 파일은 커밋하지 않는다.

- [ ] **Step 4: C1~C9 사용자 실측 점검표 한 장(화면별 — 보고에 그대로 싣는다)**

캐릭터 앱 덩어리 2(C1~C9)가 바꾼 화면을 사용자가 실제 앱(빌드 — 서버가 켜진 채, 관리 패널도 켜 둔다)에서 한 번에 본다. C1~C8 각 계획의 점검표를 화면별로 묶고 지금 글로 고쳤으며(뒤 단계가 바꾼 글은 바뀐 뒤의 글), C9 항목을 더했다(**C9** 표시). 무인 확인은 아무것도 누르지 않고 서버가 꺼진 채 보았다 — 누르고 저장하고 지우고 마우스를 올리는 것과 서버가 켜진 상태가 여기에 있다. 지우기·초기화·잠그기·다시 시작은 확인 카드만 보고 [취소]해도 된다.

**가. 시작 화면·관리 패널**
1. 서버를 끄고(관리 패널 [멈춤]) 앱을 켜면 "서버가 아직 시작되지 않았어요 / 관리 패널은 켜져 있어요. 관리 패널 홈에서 [시작]을 눌러 주세요." + [관리 패널 열기] → 관리 패널 창이 시작 화면 위로 온다(최소화돼 있으면 복원; 브라우저 모드면 기본 브라우저). 관리 패널까지 끄고 누르면 "관리 패널이 꺼져 있어요. …" + [켜는 방법 보기 ↗]. [관리 패널 열기]를 누르자마자 [다시 시도]를 눌러도 다음 화면에 그 줄이 끼어들지 않는다.
2. 원인 화면의 버튼·링크·'▸ 자세히'를 누르면 [서버 없이 시작 (N초)]의 초가 사라지고 넘어가지 않는다. 링크는 브라우저가 시작 화면 위에 뜬다. '▸ 자세히' → [복사] → 메모장에 원문(시도한 주소·결과·관리 패널). **C9**: 링크 끝 '↗'가 파란 그림 글자가 아니라 둘레 글과 같은 색의 글자다; '▸ 자세히'의 삼각형이 작다(전 큰 ▶ — 모든 접힘 표시가 같다).
3. 관리 패널 홈 [시작] 직후 앱을 켜면 "서버를 켜는 중이에요… N초" → 준비되면 저절로 넘어간다; 그 화면에서 [서버 없이 시작]은 1초 안에 메인 화면으로.
4. 서버 주소에 다른 PC의 틀린 주소(예: 192.0.2.1)를 넣고 켜면 "서버 PC(192.0.2.1)에 닿지 못했어요" + [서버 주소 바꾸기] + [방화벽 여는 방법 ↗]; [서버 주소 바꾸기] → 메인 화면 → 설정 창 '서버 연결' 탭 서버 주소 칸에 커서 → 고쳐서 [확인] → 다시 연결된다. '앱을 켤 때 잠그기'를 켠 채면 잠금을 푼 뒤 그 칸이 열린다(확인 뒤 원래대로 돌려 둔다).
5. 다른 PC 서버에 접속 코드를 틀리게 넣으면 "서버가 접속을 거절했어요" + [접속 코드 넣기] → 접속 코드 칸에 커서; 여러 번 틀리면 "잠시 접속이 막혔어요".
6. **C9**: 말 시작·끝 감지 파일이 없는 PC에서 시작 화면 받기 줄이 '말 감지 파일 받는 중', 실패하면 [다시 시도]·[서버 없이 시작](전 '재시도'·'그래도 시작' — 화면에 잠깐 보이던 옛 글이 없다).
7. 관리 패널 홈 '켜는 방법' 카드: "캐릭터 앱은 따로 켭니다 — 캐릭터 앱 설정 '일반' 탭의 'Windows를 켜면 함께 켜기' 칸을 켜 두면 …".

**나. 트레이·캐릭터 우클릭 메뉴**
8. 일곱 묶음 22항목: 설정·대화 기록·도움말 / 새 대화 시작·화면 캡처 / 마이크·목소리 끄기·리얼톡·먼저 말 걸기 30분 쉬기·먼저 말 걸기 1시간 쉬기(켜면 "(n분 남음)") / 생각 모드·자비스 모드 / 캐릭터 보이기·가운데로 불러오기·위치·크기 초기화·상태등 왼쪽에 표시 / 잠금·비밀번호·업데이트·정보·설정 초기화… / 앱 다시 시작·종료. 잠금 중에는 캐릭터 보이기·앱 다시 시작·종료만 누를 수 있다.
9. '잠금·비밀번호' → 설정 창 '잠금' 탭, '설정 초기화…' → '일반' 탭 맨 아래 빨간 카드, '도움말'·'정보'·'업데이트' → 그 탭 — 설정 창이 대화 기록 창 뒤에 열려 있어도 앞으로 온다. **C9**: '대화 기록'도 대화 기록 창이 다른 창 뒤에 열려 있으면 앞으로 온다(전에는 닫히기만 했다).
10. '목소리 끄기'를 켜면 상태등(서버) 풍선에 "목소리: 꺼짐"; '새 대화 시작'은 확인 없이 바로 — 서버가 꺼져 있으면 "서버에 연결되어 있지 않아 새 대화를 시작하지 못했어요. 서버에 연결된 뒤 다시 해 주세요."(**C9** — 할 일), 켜져 있으면 "새 대화를 시작했어요. 이전 대화는 대화 기록 창 왼쪽 목록에 있어요.", 빈 새 대화에서 다시 누르면 "이미 새 대화예요.".
11. **C9**: 영어 화면의 Windows 트레이 메뉴에서 'Lock & password'의 '&'가 보인다(전 "Lock  password"). 영어 이름 Chat history·Mute voice·Pause talking first for 30 min / for 1 hour·Show character·Reset settings…·Restart app이 잘리지 않는다.

**다. 설정 창 공통(메뉴·저장 방식·확인 카드)**
12. 메뉴 11개(캐릭터·그래픽 | 자비스·소리·마이크·서버 연결·일반 | 잠금·업데이트 | 도움말·정보 (| 개발자 도구 — 고급일 때만)); 창을 가장 작게 줄여도 맨 아래 '고급 설정 보기' 스위치와 메뉴가 겹치지 않는다. 스위치 풍선 "세부 조정·개발자 도구 같은 고급 항목을 보이거나 숨겨요. 누르면 바로 저장돼요.", 켜고 끄면 고급 줄·개발자 도구 탭이 나타나고 숨는다([취소]해도 그대로, 다시 켜도 마지막 상태); 개발자 도구를 보던 중 끄면 캐릭터 탭으로.
13. 숨긴 값 알림: 고급에서 대기 모션 간격을 바꾸고 [확인] → 고급을 끄면 "고급 설정에서 바꾼 값이 1개 있어요 (대기 모션 간격)" → [보기] → 고급이 켜지고 그 칸이 잠깐 강조(1초 안에 다른 탭에 갔다 와도·두 번 빨리 눌러도 강조색이 남지 않는다).
14. 하단 [확인]·[취소]: 바꾸면 [확인]이 강조되고 "저장하지 않은 변경이 있어요"; ✕·Esc로 닫으면 카드 머리 **'설정 창 닫기'**(**C9** — 전 '알림'): "저장하지 않고 닫을까요? …" [계속 편집]·[버리기]·[저장하고 닫기]. **C9**: 이 카드와 '언어 바꾸기' 카드의 판이 불투명하고(뒤 글이 비치지 않는다) 딤 아래 창이 어둡게 비친다. 카드가 떠 있는 동안 뒤의 하단 버튼·탭은 눌리지 않는다.
15. 인라인 확인 카드(설정 초기화·서버 다시 시작·잠그기·내 목소리 지우기·자비스 허용 모두 지우기): 펼친 동안 하단 [확인]·[취소]가 숨는다; 펼친 채 Esc → 카드만 접히고 창은 남는다, 한 번 더 Esc → 창이 닫힌다; 펼친 채 ✕로 닫고 다시 열면 접혀 있다.
16. '바로 저장' 배지(캐릭터·크기·감정 이미지·잠금·비밀번호 바꾸기 카드 머리, 자비스 '자비스 모드 켜기' 줄 옆)에 마우스를 올리면 "누르는 즉시 저장돼요. [취소]로 되돌릴 수 없어요."; 목록을 스크롤해 배지가 가려진 자리에서는 뜨지 않는다.
17. 한글 줄바꿈: 설정 창·대화 기록 창·표정·모션 창에서 한국어 낱말이 줄 끝에서 갈라지지 않는다(띄어쓰기에서만). 잘리거나 겹친 글이 보이면 화면과 자리를 알려 준다.

**라. 캐릭터 탭·그래픽 탭**
18. 캐릭터 탭 맨 위 [관리 패널 열기]: 누를 때마다 관리 패널 창이 앞으로 온다(누르고 곧 설정 창을 닫아도 열린다, 두 번 열리지 않는다); 관리 패널이 꺼져 있으면 꺼져 있음 줄 + [켜는 방법 보기 ↗]; 서버가 다른 PC면 버튼 없는 두 문장.
19. 캐릭터 카드: 기본 캐릭터 [처음 상태로 되돌리기] → "기본 캐릭터를 처음 받은 상태로 되돌릴까요? …"; 가져온 캐릭터 [삭제](빨강) → "'이름' 캐릭터를 지울까요? 캐릭터 폴더가 통째로 지워지고 되돌릴 수 없어요."; 캐릭터를 하나도 불러오지 못했을 때(기본 캐릭터 `.moc3` 이름을 잠시 바꿔 켠다) 부팅 알림과 [처음 상태로 되돌리기] → 되살아난다.
20. [캐릭터 가져오기]: 파일 고르기 "캐릭터 파일 고르기"; `.txt` → "Live2D 캐릭터 파일(model3)이나 VRM 파일을 골라 주세요."; 깨진 model3 → "캐릭터 파일을 읽지 못했어요." + '▸ 자세히'; 이미 가져온 캐릭터 → "이미 가져온 캐릭터예요. …"; 불러오는 중 → "다른 캐릭터를 불러오는 중이에요. …".
21. VRM(3D)으로 바꾸면 '3D 캐릭터 보기' 카드(조명·각도 + [처음으로]) — 슬라이더를 움직이고 [취소]하면 되돌아간다; Ctrl+휠 크기가 '크기' 칸(30~300%)과 함께 바뀐다; 고급을 끄면 [캐릭터 폴더 열기]·'캐릭터 그림 품질'이 숨는다.
22. **C9**: 감정 이미지 카드 — 캐릭터 폴더를 쓰기 금지로 해 두고 이미지를 바꾸면 알림 "이미지는 바꿨지만 캐릭터 설정 파일에 적지 못했어요. …", [기본으로]는 "캐릭터 설정 파일을 저장하지 못해 바꾸지 않았어요. 잠시 뒤 다시 해 주세요."(해 보기 어려우면 넘어간다 — 글은 EditMode가 본다).
23. 그래픽 탭: 화면 품질 '직접 설정' + 고급 끔 → "세부 값은 고급 설정에서 바꿀 수 있어요" + [보기]; 고급에서 '높음' → [직접 설정으로 바꾸기]; 최대 프레임 "60fps"; '세부' 카드 '비스듬한 면 선명하게 (이방성 필터링)'.

**마. 표정·모션 설정 창**(캐릭터 탭 [표정·모션 설정])
24. 제목 '표정·모션 설정' 오른쪽 '바로 저장' 배지 — **C9**: 마우스를 올리면 "바꾸는 즉시 캐릭터 설정 파일에 저장돼요. 되돌리려면 다시 바꿔 주세요."이고, **풍선이 뜰 때 창 본문·버튼이 위로 뛰지 않는다**(전에는 풍선이 창 폭 띠로 붙어 본문이 줄었다 — 모션 이름·표정 목록 풍선도 같다); 제목 아래 "바꾸면 바로 저장돼요. …".
25. '감정별 표정'(기쁨·슬픔·화남·생각 중) 고르기 목록이 이름(자동 생성 "기쁨 (자동 생성)", 3D "기쁨"·"무표정"), 마우스를 올리면 원래 경로·키. '모션 한 번에 고르기' 버튼 셋.
26. 모션 줄: 이름 + 흐린 출처('캐릭터'·'자동 생성'·'기본 제공'·'목록 밖'), 마우스를 올리면 원래 경로. **C9**: 3D(VRM) 캐릭터의 기본 제공 줄이 한국어 이름(예: '팔짱 끼고 서 있기'·'하품'·'꾸벅 인사' — 52개), 풍선은 원래 키(`idle/angry/arms_folded_idle.vrma`). 기본 제공 줄(52개)과 자동 생성 줄(C8)의 이름은 파일 이름에서 짐작했다 — 미리보기로 움직임을 보고 이름과 동작이 **다르면 알려 주세요**(그 이름만 작은 후속 커밋으로 고친다). **C9**: '목록 밖' 줄의 풍선이 폴더에 있는 파일이면 "폴더에 있지만 이 목록의 후보가 아닌 파일이에요. 끄면 이 목록에서 빠져요.", 없으면 "폴더에서 찾지 못했지만 …"; 같은 폴더의 "wave.v1"·"wave.v2"가 따로 보인다.
27. 켜진 모션이 없는 목록은 "켜진 모션이 없어서 이 목록의 움직임은 나오지 않아요." — **C9**: 칸 가운데(전에는 맨 위에 붙었다).
28. 고급을 켜면(창을 연 채로도) '부위별 터치 반응'(빈칸 안내 '부위 이름'·[부위 추가] '부위 n'·[캐릭터에서 고르기]·[모션…]·[삭제])과 '진단'(개발자 도구를 가리키는 한 줄)이 나타난다; [캐릭터에서 고르기] → 상태 줄 "캐릭터에서 이 부위로 쓸 곳을 눌러 주세요(…)".
29. [폴더 파일로 다시 배정] → 확인 카드(본문 보통 색, [취소]가 왼쪽) — **C9**: 글 끝 "…모두 처음으로 돌아가고 되돌릴 수 없어요."가 카드 안에서 잘리지 않는다 → [다시 배정] → "폴더 파일로 다시 배정했어요."; [표정·모션 만들기](2D) → "만들었어요 — 표정 n개 · …"; [만든 표정·모션 지우기] → 확인 카드 → "만든 표정·모션 파일 n개를 지웠어요."; 부위 [삭제]도 같은 카드. **C9**: 확인 카드를 펼친 채 Esc → 카드만 접히고 창은 남는다, 한 번 더 Esc → 창이 닫힌다.
30. **C9**: 움직일 부분이 없는 캐릭터에서 [표정·모션 만들기] → 알림 끝 "캐릭터 폴더의 표정·모션 파일은 [폴더 파일로 다시 배정]으로 연결할 수 있어요."; 미리보기를 못 하면 "… '▸ 자세히'의 파일이 그대로 있는지 확인해 주세요."(만들기 어려우면 넘어간다).
31. **C9**(개발자 — Unity 에디터 플레이 모드): 자동 부위가 있는 캐릭터에서 표정·모션 창 목록이 채워진다(전에는 에디터에서만 모두 비고 "목록을 채우지 못했어요").
32. 설정 창 '개발자 도구' 탭 '캐릭터' 카드 맨 아래 지금 캐릭터의 진단(만들기·지우기 기록이 뒤에 붙는다).

**바. 자비스 탭·자비스**
33. 기본 보기: '자비스 모드'(첫 설명 "말로 컴퓨터 일을 시켜요."·'자비스 모드 켜기' — 옆 '바로 저장' 배지·"트레이·우클릭 메뉴에서도 켜고 끌 수 있어요.")·'이런 말을 할 수 있어요'·'한 번 더 묻기 (안전 등급)'·'예약·메모 목록'; 켜기를 켜고 [취소]로 닫아도 그대로, 트레이 '자비스 모드' 체크와 같이 움직인다.
34. 고급: 묻기 세부 여섯 칸(마스터를 끄면 회색)·도구 허용 — **C9**: 긴 줄('캐릭터 앱 — 보이기·숨기기, …'·'"네, 다시 묻지 않기" 버튼 보이기 — …'·'파일 이름 색인 — …'·'범위를 모든 드라이브로 넓히기 (…)')이 '…' 없이 끝까지 보인다; '파일 이름 색인'을 끄면 아래 두 칸의 글과 **스위치가 함께 흐려지고** 누를 수 없다, 켜면 바로 풀린다, 켠 채 [취소]로 닫았다 열면 다시 흐리다.
35. 기록: '실행 기록을 개발자 도구에 남기기'·"'다시 묻지 않기'로 허용한 것" [모두 지우기] → "기억해 둔 허용 N개를 지울까요? …"(없으면 카드 없이 "아직 없어요"); '최근 실행 기록' 비면 "아직 없어요". 확인 패널 '다시 묻지 않기' 아래 "이 동작만 기억해요".
36. 자비스에게(서버가 켜진 채): "대화 기록 창 열어 줘" → 열리고 '대화 기록 창'이라고 말한다; "잠깐 숨어" → '캐릭터 보이기'를 말한다; "설정 창 일반 탭 열어 줘"·"소리·마이크 탭 열어 줘" → 그 탭('일반'·'소리·마이크'라고 말한다); 고급을 끈 채 "개발자 도구 탭 열어 줘" → 열지 않고 켜는 곳을 말하며 실행 기록에 실패(not_done). **C9**: "서버 탭 열어 줘"·"비밀번호 탭 열어 줘"(잠금 탭의 비밀번호 바꾸기 카드)·"일반탭"·영어 "open the General tab" → 그 탭이 열린다; 없는 탭("볼륨 탭 열어 줘") → 탭을 찾지 못했다며 탭 이름 목록을 말한다(전에는 "할 수 없는 동작이에요"). 단축키 확인 창의 글이 "'alt+tab'을(를) 보낼까요?" 꼴(**C9**).

**사. 소리·마이크 탭**
37. 스피커 카드: 장치를 고르면 바로 그 장치로 들린다([소리 테스트]), [확인]으로 저장; 안내 "캐릭터 목소리는 서버에서 켜요(관리 패널 '목소리·듣기')."; 마이크 카드 아래 안내.
38. 내 목소리(서버가 켜진 채): 모델이 없으면 "서버에 '내 목소리 인식 모델'이 없어요. …", 미등록 "등록 안 됨 — …"; [등록] → "등록하는 중이에요…" → "등록했어요 — …"; [보정] 같은 꼴; 짧게 말하면 "녹음이 너무 짧았어요. …"(+ '▸ 자세히' "code: too_short"); 녹음 중 마이크를 뽑으면 "마이크 연결이 끊겼어요 — …". **C9**: 서버가 꺼져 있으면 상태 줄 "서버에 연결되면 등록 상태가 보여요.", 등록·보정 중에 다른 탭으로 옮기면 "멈췄어요. 다시 하려면 [등록]이나 [보정]을 눌러 주세요.".
39. [지우기](빨강 — 등록돼 있을 때만) → 확인 카드 "내 목소리 등록을 지울까요? …" [취소]/[등록 지우기]; **C9**: 펼친 카드가 아래 엄격도 줄과 겹치지 않는다. 엄격도: 기본 "보통", 고급 "0.45 · 보통"과 "마지막 판정 …".
40. 말 시작·끝 감지 파일 카드: 파일이 있으면 기본 보기에 카드가 없고 고급에 "말 시작·끝 감지 파일: 있음". 파일이 없는 PC에서만 — **C9**: 카드 위쪽 빈 칸이 없고, '사용 조건에 동의해요'가 강조색 밑줄(누르면 브라우저로 사용 조건 페이지); 동의 뒤 [받기] → [받기 취소] → "받기를 취소했어요 — [받기]로 다시 받을 수 있어요"; 받는 중 인터넷을 끊으면 실패 글, **C9**: 그 뒤 다른 탭에 갔다 와도 실패 글이 남는다. 저장 위치에 쓸 수 없으면 "저장할 권한이 없어요 — 폴더 권한을 확인해 주세요".
41. 상태등 풍선: 마이크를 켰는데 말 감지 파일이 없으면 "음성 입력: 말 감지 파일 없음", 내 목소리 확인이 서버에서 실패하면 "음성 입력: 내 목소리 확인 오류".

**아. 서버 연결 탭·상태등**
42. '서버 주소'(빈칸 "비워 두면 이 컴퓨터")·'접속 코드'([보기])·안내 "… 서버 PC 관리 패널 '기기 연결'에서 만든 코드를 …"; 형식에 맞지 않는 코드 → "접속 코드는 16~128자의 …"; 바꾸고 하단 [확인] → 창이 닫히고 다시 연결된다([서버 설정 적용] 버튼은 없다).
43. 고급: '포트 번호', 연결되면 그래픽카드 카드("그래픽카드 0 · 이름"·"… GB · 사용률 n%"·역할), [서버 다시 시작] → "서버를 다시 시작할까요? 진행 중인 대화가 끊겨요."(서버가 꺼진 채면 "서버를 다시 시작하지 못했어요" + '▸ 자세히'). **C9**: '↗' 링크 글자가 글 색 단색.
44. 연결된 뒤 서버를 끄면 상태 줄 "연결 끊김 — 서버가 꺼져 있어요", 서버 상태등 풍선도 같다(관리 패널을 아직 찾지 않았으면 "… 관리 패널에서 서버가 켜져 있는지 확인해 주세요"); 연결되면 "연결됨 · 외부 서비스(…) · 웹 검색 켜짐"(그 기능을 쓸 때만), 버전이 다르면 "· 버전이 달라요(…)".

**자. 일반 탭**
45. '창 크기'(100/125/150%)·'Windows를 켜면 함께 켜기'·'마이크·리얼톡을 지난번 상태로 켜기'·리얼톡 첫 설명; 고급 '화면 읽는 해상도'(낮음·보통·높음·최고 — [확인] 뒤 다시 열어도 그 값, **C9**: 리얼톡 캡처도 같은 해석), '화면 보는 간격' "10초" 꼴, '알림 읽어 주기', '내 감정'(고급).
46. 방해 금지 안내 끝 "트레이의 '먼저 말 걸기 30분·1시간 쉬기'로 잠깐 쉴 수도 있어요."; 단축키 안내가 한국어도 두 줄 끝까지, 영어에서 방해 금지·단축키·(고급) 알림 거르기·감정 이미지 안내가 '…' 없이 끝까지.
47. 언어를 English로 바꾸고 [확인] → '언어 바꾸기' 카드("언어를 바꾸면 앱이 다시 시작돼요. …") → [취소]면 카드만 접힌다, [저장하고 다시 시작] → 영어 화면(되돌릴 때도 같다; 언어를 바꾸지 않은 [확인]은 묻지 않는다).
48. 맨 아래 '설정 초기화' [초기화] → 확인 카드 세 줄(되돌릴까요? · 지워지는 것 · 남는 것) — [취소].

**차. 잠금 탭**
49. 하단 [확인]·[취소]가 없다; [잠그기] → "화면을 잠글까요? 풀려면 비밀번호가 필요해요." + "비밀번호를 바꾼 적이 없다면 3545예요." → 잠금 화면 "잠겨 있어요. …", 틀리면 "비밀번호가 맞지 않아요. 다시 넣어 주세요."(**C9** — 할 일), '비밀번호를 잊었나요?' 안내; '앱을 켤 때 잠그기' → "잠긴 채로 다시 시작했어요. …".
50. 비밀번호 바꾸기 — **C9**: 빈 칸 "빈 칸이 있어요. 세 칸을 모두 채워 주세요.", 지금 비밀번호가 틀리면 "비밀번호가 맞지 않아요. 다시 넣어 주세요.", 새 두 칸이 다르면 "새 비밀번호 두 칸이 서로 달라요. 같은 비밀번호를 넣어 주세요.", 바꾸면 "비밀번호를 바꿨어요.".

**카. 업데이트·도움말·정보·개발자 도구 탭**
51. 업데이트: [새 버전 확인] → "최신 버전이에요"/"아직 올라온 새 버전이 없어요"; 인터넷을 끊으면 "새 버전 정보를 가져오지 못했어요. …" + '▸ 자세히'; "서버도 같은 버전으로 맞춰 주세요(…)"; 새 버전이 있을 때 시작 화면 업데이트 창 글과 [바뀐 점 보기 ↗](**C9** — 단색 '↗').
52. 도움말(원격 문서를 받지 못할 때의 요약본): 탭·버튼·트레이 이름이 지금 화면과 같다(트레이 일곱 묶음 새 이름, '시작하기' "설정·대화 기록을 비롯한…", 새 저장 방식).
53. 정보: 배너·이름과 버전(업데이트 탭과 같다)·소개·**C9**: 링크 넷이 '  ·  '으로 모여 있고 개발자 표기 앞에 빈 줄·라이선스·'▸ 사용한 라이브러리'(펼치면 넷 — **C9**: 링크 넷(ONNX Runtime Unity·UniVRM·silero-vad·Live2D Cubism)이 위 링크 줄과 같은 강조색, 전에는 어두운 카드에서 읽기 어려운 순수 파랑); 링크를 누르면 브라우저·메일 앱이 설정 창 위로 열린다.
54. 개발자 도구(고급): 경고 줄·'앱 기록' 거르기 넷·"(기록 없음)"·'캐릭터' 카드 진단.

**타. 대화 기록 창**
55. 제목 '대화 기록'; 서버가 켜져 있고 대화가 없으면 "저장된 대화가 없어요.", 오래 쓴 기록이면 "최근 2000건만 보여요"; 영어 화면 말한 사람 이름 "Lucia Valentine"(서버가 다른 이름을 주면 그 이름). **C9**: 영어 툴바 'Chat only'가 잘리지 않는다.
56. **C9** 삭제 확인(지우지 않아도 된다 — 카드만 보고 [취소]): [전체 삭제] → 카드 머리 '전체 삭제' + "대화 기록을 모두 지울까요? …(직접 적은 기억은 남아요)"; 말풍선 우클릭 **'대화 한 건 삭제'**(전 '대화 삭제') → 머리 같은 이름 + "이 대화 한 건(내 말과 그 답)을 지울까요? 여기서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요."; 왼쪽 목록 우클릭 '이 대화 삭제' → "이 대화를 지울까요? 이 대화의 모든 말과 거기서 뽑아낸 기억이 지워지고 되돌릴 수 없어요."; 세 카드 모두 판이 불투명하다. 영어: 'Delete this entry'·'Delete this conversation?'.
57. [전체 삭제]가 실패하면(서버의 자동 백업 폴더에 쓸 수 없게 하거나 [삭제] 직전 서버를 끈다) 창 맨 아래 "대화 기록을 지우지 못했어요. … 관리 패널 '데이터' 탭에서 확인해 주세요."(창을 다시 열면 사라진다).
58. **C9**: 서버가 답을 만들지 못하면(관리 패널에서 대화 모델을 멈춘 채 말을 건다) 말풍선 "답을 만들지 못했어요… 관리 패널 홈에서 서버 상태를 확인해 주세요."(전 '모니터링 탭의 LLM 로그').

**파. 영어 화면 한 바퀴**(설정 → 언어 English)
59. 메뉴 'General'·'Sound & mic'·'Server connection'·'Help'·'Show advanced', 창 'Chat history'·'Expressions & motions'(+ 'Saves instantly'·'Expressions by emotion'·'Thinking'·'Set all motions at once'·[Reassign from folder files]·'Touch reactions by part'·[Pick on character]·[Motions...]·[Delete]); 출처 표시 'Character'·'Auto-generated'·'Built-in'·**'Not in list'**(**C9** — 전 'Not in folder'); 만들기 결과 "Created - expressions: n · …"(**C9** — 복수형). 바뀐 탭들의 칸 이름·안내·확인 카드 글·버튼이 잘리지 않고, 팝업 제목이 ✕에 닿지 않는다(닫기 확인 'Close settings', 언어 'Change language').

**하. 알고 있는 남은 것(다음 단계)**
60. 기본 비밀번호가 화면에 보이는 것·'비밀번호를 잊었나요?'로 잠금이 풀리는 것(2단계 잠금 보안), 언어를 다시 시작 없이 바꾸기(2단계), 대화 기록 삭제 실패의 정확한 이유(서버 사유 코드 — 2단계), 자동 생성·기본 제공 움직임 이름표(26번에서 동작과 다르다고 알려 주신 이름만 작은 후속 커밋으로 — 2단계 기능 작업이 아니다, 스펙 §15), 설명서·그림(덩어리 3 — 아래 목록). Task 8·9가 '눈에 띄지 않음'으로 넘긴 가로 넘침이 있으면 그 목록.

- [ ] **Step 5: 덩어리 3(설명서)에 넘길 목록(보고에 그대로 싣는다)**

캐릭터 앱 C1~C9가 바꾼 화면·이름 가운데 설명서(`docs/manual/{ko,en}/…` — 깃북)와 그림·README가 아직 옛 것인 자리. 설명서 고치기는 덩어리 3이 한다(이 계획은 고치지 않는다):
1. 옛 서버 탭의 [확인] 잠금과 [서버 설정 적용]/Apply(C5·C6 검토 후속 M6): `docs/manual/ko/client/guide.md`·`docs/manual/en/client/guide.md`의 115·357·358·363·603줄(서버 탭 확인 잠금·'서버 IP / 서버 포트 번호'·'접속 토큰'·접속 토큰 상태 줄 — 지금은 '서버 연결' 탭·'서버 주소'·'접속 코드'·하단 [확인]), `docs/manual/ko/getting-started/install-client.md:30`('서버 탭 … 서버 설정 적용'). 저장소가 공개되면 도움말 탭이 main에서 이 글을 읽는다(`Layout/GuideSource.cs`).
2. 트레이 메뉴 절(일곱 묶음 새 이름 — 대화 기록·목소리 끄기·먼저 말 걸기 30분·1시간 쉬기·캐릭터 보이기·잠금·비밀번호·설정 초기화…·앱 다시 시작)과 그림 `tray-menu.png`.
3. 대화 기록 창 절(옛 '로그 창' — 왼쪽 대화 목록·[+ 새 대화]·삭제 확인 셋, 메뉴 '대화 한 건 삭제'(옛 '대화 삭제')·영어 툴바 'Chat only'(옛 'Show chat only' — `docs/manual/en/client/guide.md`가 그 이름을 쓴다))과 그림 `log.png`·`log-context-menu.png`.
4. 표정·모션 설정 창 절(옛 '캐릭터 매핑' — 이름표·출처 표시·'바로 저장'·고급 카드 둘·3D 기본 제공 움직임 한국어 이름)과 그 창 그림(`mapping.png`).
5. 설정 창 그림 `settings-*.png`(11탭 새 이름·'고급 설정 보기'·하단 줄·불투명 확인 카드·단색 '↗').
6. 자비스 절: `docs/manual/ko/client/guide.md:390`('마스코트 자신' → 도구 허용 줄 '캐릭터 앱 — …'), `docs/manual/en/client/jarvis.md:202`(PowerShell 줄 영어가 짧아졌다 — 'PowerShell, commands, writing .exe files (incl. protected)'), 자비스 탭 이름(짧은 이름·영어 이름으로도 연다).
7. `docs/manual/SHOTLIST.md:145`(찍을 그림 목록 — 위 그림들의 새 화면).
8. README 히어로 문구·그림(C4cd가 넘긴 것).
9. 시작 화면 절의 원인 화면 글·받기 줄 이름('말 감지 파일 받는 중'·[다시 시도]·[서버 없이 시작])과 대화 실패 안내(관리 패널 홈).

---
## 이 계획에서 정한 것(스펙이 정하지 않은 부분)

- **Task 나눔(준비 + Task 0~9) — 한 계획**: 준비('전' 세트 — 이 계획이 바꾸는 화면) → C7·C8 검토 후속(0 — 조정자 지시: 이 계획의 첫 커밋, 가로 넘침 표시를 앞에) → 글 손질·기준치 열(1) → 번역 도구·용어 사전(2) → 씬 글자 표와 베이크(3) → 소리·마이크 탭(4) → 설정 창 손질(5) → 대화 기록 창과 글리프(6) → 코드 정리(7) → 전체 확인(8) → 캡처 검토·점검표·넘길 목록(9). 편집 묶음 216개·Task 열(0~9)이라 나누는 기준(대략 250묶음·Task 열 넘음)에 들지 않는다 — 무거운 확인을 한 번에 돌리려고 C9a·C9b로 나누지 않았고, 그래서 3D 기본 제공 움직임 이름표(I-5)도 C9b로 미루지 않고 Task 0에 넣었다.
- **C7·C8 검토 후속을 어디에(조정자 지시 — 같은 파일·주제면 그 Task로)**: I-4(대화 기록 한 건·세션 삭제 글)·M-10(`-hangulbreak`)·대화 기록 창 주석 셋(M-11) → Task 6(`LogDeletePrompt`·`LogController`·`UiRuntimeBootstrap.DebugArgs` — 같은 파일), [폴더 파일로 다시 배정] 확인의 '되돌릴 수 없어요'(M-12) → Task 3(씬 글 — 글자 표와 베이크), 새 대화 '연결 없음'의 할 일(M-12) → Task 1(같은 순수 글 어셈블리의 할 일 손질). 나머지는 Task 0. M-5(표정·모션 창 Esc)는 Task 5의 `AnyOpen(window)`와 상관없는 그 창의 확인 카드라 Task 0(`AllowClose` — 설정 창과 같은 순수 규칙 `CloseStep`, ✕는 그대로 닫는다). 배지 풍선(M-12)은 `SaveInstantlyBadges.AddToTitle`에 풍선 글 인자를 더해 Task 0에(Task 5가 같은 파일의 다른 곳을 고친다 — 뒤 무대는 Task 0 위에서 만들었다).
- **가로 넘침 표시(M-2) — 기준**: 줄바꿈 없는 글의 한 줄 폭(`preferredWidth`)이 칸 폭을 반 픽셀 넘게 넘으면 넘침, 크기 자동 맞춤 글은 빼고(TMP가 줄여 그리고 선호 폭은 가장 큰 크기로 잰다). 준비의 '전' 세트는 이 표시가 없는 시작 빌드라 견줄 수 없어, Task 8은 '전'과의 대조가 아니라 넘친 글 0을 보고, 시작 상태에도 있던 눈에 띄지 않는 가로 넘침은 고치지 않고 적어 넘긴다(Task 8 Step 5의 규칙 — 다섯 곳이 넘으면 멈춘다). 계획을 쓰며 씬의 저장된 사각형 폭으로 어림했지만 레이아웃이 정하는 폭을 알 수 없어 수를 믿을 수 없었다 — 무거운 확인이 처음 센다.
- **에디터 가짜 null(I-2) — 범위**: 런타임 코드(에디터 폴더 밖)의 'GetComponent…() ??' 다섯 곳(표정·모션 창 둘·캐릭터 배선 둘·GPU 카드 하나)과 `HoverHint`의 `GetComponentInChildren … ??`를 `TryGetComponent`·두 줄로. 에디터 폴더의 베이커(옛 베이커 다수 — 재실행 금지)는 고치지 않는다 — 베이커는 에디트 모드에서 돌아 이 꼴이 동작했다(구운 씬의 `ResetGap`에 베이커가 `?? AddComponent`로 단 `LayoutElement`가 있다). 지킴 테스트(`RuntimeCodeGuardTests`)도 런타임 코드만 본다.
- **풍선 카드(I-1) 테스트**: 풍선(`GUI/Widgets/HoverHint`)은 런타임 어셈블리라 EditMode 테스트가 참조하지 못한다 — 그 소스의 `EnsureTip`에 묶음 밖·평문 두 줄이 있는지 글로 본다(정보 탭 이름 대조·요약본 테스트와 같은 방식); 마우스를 올려야 보이는 일이라 사용자 점검표에도 둔다. 두 지킴 테스트 모두 주석을 뺀 코드에서 찾는다(도우미 `CodeOnly` — 글자열 안의 '//'는 남기고 줄 번호는 그대로, 약속 테스트 하나; 조정자 확인 — C5·C6 교훈: 주석에 같은 글이 남으면 코드를 되돌려도 초록이 된다). Task 0 Step 5가 평문 줄을 주석으로 만들어 빨개지는지 본다.
- **트레이 '&'(I-3)**: Win32 메뉴에 넣을 때만 '&&'(`TrayMenuModel.NativeLabel` — 우클릭 메뉴(TMP)는 글 그대로). 영어 번역 표를 그대로 읽어 트레이 라벨 모두를 본다.
- **3D 기본 제공 움직임 이름표(I-5)**: 앱이 싣는 52개(`CharacterPacks/DefaultVrma` — 대기 18·반응 9·터치 25)를 키(그 폴더 기준 상대 경로) → 한국어 이름으로. 이름은 파일 이름에서 짐작했다(예: arms_folded_idle → '팔짱 끼고 서 있기', s2_stomp_angry → '발 구르며 화내기 (아래 3단계)' — 자동 생성 이름표와 같은 이름·같은 번역 키 하나; 2D·3D 목록이 갈려 함께 보이지 않는다). 서로 겹치지 않고, 단계가 있는 민감 부위 여섯은 자동 생성 이름표의 '(가슴 1단계)' 꼴. 영어는 자동 생성 이름표의 영어 꼴('(chest, stage 1)')을 따른다. 실제 폴더와 1:1인지 EditMode가 본다(폴더가 없으면 건너뛴다 — 저장소 밖). 표에 없는 키(사용자가 그 폴더에 넣은 파일)는 파일 이름 그대로(사용자 데이터 표지). 동작과 맞는지는 사용자 점검표(스펙 §15 — 자동 생성 이름표와 같은 방식; 26번 '다르면 알려 주세요'), 다른 이름이 나오면 그 이름만 작은 후속 커밋으로 고친다(조정자 확인).
- **자비스 탭 이름(M-4)**: 지금 이름·옛 영어 별칭·숫자 다음에, 화면 이름(한국어·지금 언어 번역·**영어** — 한국어 화면에서도 'General')과 짧은 이름·옛 한국어 탭 이름(서버·소리·마이크·음성·사운드·비밀번호·기타·초기화·설정 초기화·가이드·디버그)을 받는다. 공백·'·'·대소문자와 끝의 '탭'(띄어 쓰지 않아도)·' tab'을 무시하고 견준다. '비밀번호'·'초기화'는 합친 탭의 그 카드로 스크롤한다. 못 찾으면 실패(not_done)로 넘긴 값과 열 수 있는 탭 이름 목록(숨은 개발자 도구는 보일 때만) — 결과 글은 모델에만 가는 한국어(`// loc-ignore` — 같은 파일의 다른 도구 결과와 같다). 영어 화면 이름 표는 번역 표와 같은지 테스트가 본다(두 곳에 적는 대신 — 순수 어셈블리는 영어 표를 지금 언어로만 읽는다).
- **저장 실패 글(M-6)**: 세 경우 — 바꾼 것을 메모리에 둔 채 저장만 못 함(표정·모션 창·텍스처 품질: "…지금 바꾼 것은 앱을 다시 켜면 사라져요 — 잠시 뒤 다시 바꾸면 그때 함께 저장돼요."), 되돌림(감정 이미지 [기본으로]: "…저장하지 못해 바꾸지 않았어요. 잠시 뒤 다시 해 주세요."), 이미지는 바꿈(감정 이미지 고르기: "이미지는 바꿨지만 … 다음에 설정이 저장될 때 함께 적혀요 — 그 전에 앱을 다시 켜면 전 이미지로 돌아가요."). 할 일은 '잠시 뒤 다시' — 까닭(파일 잠금)은 '▸ 자세히'에 이미 있다. 스펙 §7 표 문장도 고쳤다.
- **'목록 밖'(M-7)·같은 이름(M-8)**: 풍선 첫 줄을 폴더에 있는지로 가른다(로드 검증이 없는 파일을 이미 거른다 — 대개 폴더에 있지만 목록 후보 규칙 밖); 영어 'Not in list'. 떼는 확장자는 표정·모션 파일의 셋(`.exp3.json`·`.motion3.json`·`.vrma` — 대소문자 무시)뿐, 이름도 폴더도 같으면(확장자만 다르다) 파일 이름을 통째로.
- **실패 줄(M-9)**: `Populate`는 버튼에 메서드로 걸려 있어(`AddListener(Populate)`) `void` 그대로 두고, 채우기 실패를 필드(`_fillFailed`)로 알려 부르는 셋(다시 배정·지우기·만들기)이 결과 줄로 덮지 않는다.
- **배지 풍선·할 일·영어 복수형(M-12)**: 표정·모션 창 배지 풍선은 "바꾸는 즉시 캐릭터 설정 파일에 저장돼요. 되돌리려면 다시 바꿔 주세요."(그 창의 [취소]는 확인 카드의 것 — '[취소]'를 말하지 않는다). 할 일이 없던 실패 둘에 할 일(만들 수 없을 때 [폴더 파일로 다시 배정], 미리보기 실패는 '▸ 자세히'의 파일). 영어 "Created - expressions: {0} · …"·"Deleted created expression/motion files: {0}."(1개에도 맞다).
- **낡은 주석(M-11)**: 트레이 이름을 지금 이름이 아닌 옛 이름으로 말하던 주석만 고쳤다. F10 기능의 이름으로 쓰인 '조용한 모드'(서버 클라이언트 코드·설정 칸 `quietMode`)는 기능 이름이라 그대로다.
- **M-13**: 진단 줄의 '그린 캐릭터'는 약한 참조. 선택 둘(이름표 대조 테스트가 소스 리터럴만 본다·요약본 테스트의 `@$"`·'+' 사이 주석)은 지금 해당하는 글이 없어 하지 않는다.
- **글 높이 맞춤 정렬(M-1)**: 묶음의 자리 = 글의 세로 정렬(위·아래면 그대로, 그 밖은 가운데). 가로 자리는 묶음이 글 폭을 다 채우므로 상관없다(왼쪽).
- **대화 실패 안내(Task 1)**: 시작 화면 원인 화면과 같은 꼴 '관리 패널 홈에서 서버 상태를 확인해 주세요.' — 관리 패널 1~8단계 뒤 '모니터링 탭의 LLM 로그'는 없는 이름이고, 대화 모델 기록(고급 '기록·진단')보다 홈의 서버 상태가 사용자가 먼저 볼 곳이다. 화면 이름은 부르는 쪽이 넘긴다(`PanelScreens.Home` — 관리 패널이 이름을 바꾸면 한 곳만).
- **'감정분석'(Task 2)**: 예외로 옮기지 않고 번역 도구의 `SERVER_TABLES`를 비운다 — 캐릭터 앱 화면에 그 글이 나오지 않으므로(`GpuCardFormat.RoleName`이 쉬운 이름으로 바꾼다) 클라 표의 키가 죽은 키였다.
- **용어 사전(Task 2)**: 스펙 §10-3의 새 이름 아홉을 사람이 보는 glossary에만(검사 규칙 banned·allow는 그대로 — 새 규칙이 기존 글을 새로 위반으로 만들지 않게).
- **시작 화면 씬 자리 글(Task 3)**: 런타임이 보일 때마다 덮어쓰는 글이지만 씬의 옛 글이 번역 표·게이트에 남는다 — 런타임과 같은 글로(같은 번역 키). 씬을 통째로 다시 만드는 옛 `IntroSceneBaker`(재실행 금지) 대신 `SettingsLayoutBaker`가 메인 씬 다음에 더해 열어 글만 바꾼다.
- **옛 안내 팝업 머리(Task 3)**: 쓰지 않는 팝업 둘('가이드'·'About me')은 지우려면 옛 베이커가 필요하다 — 머리만 탭 이름('도움말'·'정보')으로.
- **닫기 확인 카드 머리(Task 3)**: '알림' → '설정 창 닫기'(하려던 일 — 그 카드를 복제한 '언어 바꾸기' 카드와 같은 꼴, 영어 'Close settings'는 하단 줄 버튼과 같은 이름).
- **동의 링크(Task 3)**: 링크 태그·주소·색을 번역 키 밖으로(씬은 보이는 글, 런타임이 `UiTheme.Accent`로 감싼다) — 예외 둘이 사라지고 남는 예외 셋(VSync 둘·관리 패널 '문제가 생겼습니다')은 근거가 그대로다.
- **가운데 확인 카드(Task 5)**: 판의 첫 자식 그림자가 판 위에 그려져 판이 딤과 같은 색이 된 것이 까닭이라, 그림자를 끄고(딤 위 카드에는 그림자가 필요 없다) 딤을 0.8로(창은 여전히 비쳐 보여 어느 창의 카드인지 안다). 대화 기록 삭제 확인 카드도 같게(Task 6). 바탕화면 위 팝업의 그림자는 그대로.
- **잠긴 스위치(Task 5)**: 트랙은 판 색 쪽으로 0.6 섞고 노브는 흐린 글 색 — 불투명 그대로(투명 창 알파 규칙과 상관없다), 잠김은 매 프레임 폴링(Toggle의 색 전환은 옛 체크 상자에만 닿는다).
- **정보 탭(Task 5)**: 링크 사이 앞뒤 두 칸(관리 패널은 28px), 개발자 표기 앞 10px 빈 줄(런타임 예약 앞붙이 이름 — 새 씬 오브젝트가 아니다).
- **정보 탭 라이브러리 링크 색(Task 5 — 조정자 확인)**: 펼친 '▸ 사용한 라이브러리' 링크 넷(메인 씬 정보 카드의 `OnnxRuntime`·`UniVRM`·`SileroVAD`·`Live2d` 줄)의 씬 글 `<color=blue>`를 런타임에 `UiTheme.Accent`로 칠한다(`AboutText.AccentLinkColor` — 색 태그 무엇이든 바꾼다, 멱등). 글자 표 + 실제 베이크(Task 3) 대신 런타임을 고른 까닭: 위험이 작다 — 씬이 바뀌지 않아 Task 3의 베이크 기대(메인 씬 다섯 곳)·씬 YAML 줄 감기·멱등 확인에 새 것이 없고, 색이 테마 값 하나를 따른다(씬에 16진 색을 굽지 않는다 — 위 링크 줄 `AboutText.LinksLine`·받기 동의 링크 `SoundMicText.AgreeLink`와 같은 길). 다섯째 줄 `github`는 런타임 링크 줄이 글 전체를 다시 써 씬 글이 화면에 나오지 않아 그대로 둔다. 번역 표·게이트: 다섯 줄 모두 한글이 없어 번역 표(`i18n_scan` — 한글이 든 씬 글만 키)에도 문구 게이트(`check_client_copy` — 한글이 든 글만)에도 없고, 펼쳐도 `UiTextRole.Detail`이라 기본 보기 금지어 검사 밖이다 — 이 손질로 번역 표·게이트 수는 바뀌지 않는다. 접힌 채라 무인 캡처에 없어 기동 로그 '강조색 링크 4줄'(Task 8 `$OK`)과 점검표 53번으로 본다.
- **자비스 '도구 허용' 긴 줄(Task 5)**: 줄 폭(한국어 590px·영어 566px — Galmuri11-Bold 18px로 쟀다) 안에 들게 줄였다; '마스코트 자신' → '캐릭터 앱'(옛 이름도 함께). PowerShell 줄은 한국어가 들어가 영어만 줄였다.
- **'↗'(Task 6)**: TMP 설정의 일반 대체 글꼴에 GalmuriMono9 SDF — UI 글 가운데 Galmuri11에 없는 글자는 '↗'뿐이었다(계획을 쓸 때 셌다 — 접힘 표시 ▸·▾는 글꼴에 없으면 ▶·▼로 대신 그리는 코드라 세지 않았다; 이 대체 글꼴이 ▸·▾도 그려 접힘 표시가 원래 뜻한 작은 삼각형으로 바뀐다 — 무거운 확인 캡처에서 보고 받아들였다). 기본 스프라이트에 있던 그림 글자 열하나(↔↕↖↘↙↩↪☎♀♂♨)도 단색이 된다(UI 글에는 쓰지 않는다). '→'로 바꾸는 안은 관리 패널이 '↗'를 쓰므로 하지 않았다. 글꼴 에셋은 고치지 않는다(저장소 밖).
- **대화 기록 삭제 글(Task 6 — I-4)**: 기록 한 건 = 로그 한 줄(내 말과 그 답 — 한 항목에 두 말풍선)이라 '대화 한 건'('(내 말과 그 답)'을 덧붙여), 세션은 '이 대화의 모든 말'; 메뉴 이름 '대화 삭제' → '대화 한 건 삭제'(영어는 그대로 'Delete this entry' — 이미 한 건을 말한다). 세션 쪽 '목록에서 지울까요'는 영구 삭제를 가볍게 들리게 해서 뺐다.
- **'Show chat only'(Task 6)**: 영어만 'Chat only'(한국어 '대화만 보기'는 그대로, 칸은 늘리지 않는다 — 툴바 줄을 다시 굽지 않게).
- **`-hangulbreak`(Task 6 — M-10)**: 로그는 인자가 있거나 확인 실행(`-uitextdump`)일 때만 — Task 8이 그 줄로 실빌드의 현대 규칙을 본다. 에디터에서는 바꾸지 않는다(`#if UNITY_EDITOR` — 되돌리기보다 단순하다).
- **해상도 규칙·죽은 길(Task 7)**: 해석 규칙 하나(드롭다운의 `PixelIndexOf`)로 캡처도 — 숫자 글('5')을 세로 5px로 읽던 옛 해석을 버린다. 죽은 길은 지우되 씬이 참조하는 칸과 닫는 길은 남긴다.
- **무인 확인의 범위**: 관리 패널을 띄워야 보이는 시작 화면 L2·서버가 켜진 상태·마우스를 올리는 풍선·3D 캐릭터의 기본 제공 줄(확인용 빌드는 2D 캐릭터로 뜬다)·[폴더 파일로 다시 배정] 확인 글(미리보기 이름을 더하지 않았다 — 씬 글은 EditMode가 본다)은 사용자 점검표로. 시작 화면 그림(`…_01_intro_…`)은 바탕화면이 찍힐 수 있어 열지 않는다(글 쏟기로 본다).
- **커밋 메시지**: 스크래치에 쓴 파일을 `git commit -F`로(메시지 안 큰따옴표·줄바꿈이 셸을 거치지 않게 — C7·C8 구현 메모).
- **참고 수**: 빌드 경고 수와 고급 보기 금지어 수는 실행마다 다를 수 있어 Expected가 아니라 참고로만 적는다.
- **EditMode 수**: Task 0 +29, Task 1 +5, Task 2 +0, Task 3 +6, Task 4 +1, Task 5 +4, Task 6 +4, Task 7 +3 — 합계 +52.

## 이 단계가 하지 않는 것(다음 단계·후속)

- **덩어리 3(설명서)**: Task 9 Step 5의 목록 — 설명서의 옛 서버 탭 글(115·357·358·363·603줄, 설치 안내 30줄), 트레이·대화 기록 창·표정·모션 창 절, 그림(`tray-menu.png`·`log.png`·`log-context-menu.png`·`settings-*.png`·`mapping.png`), README 히어로, 자비스 절, 찍을 그림 목록.
- **2단계**: 언어를 다시 시작 없이 바꾸기, 대화 기록 삭제 실패의 사유 코드, 잠금 보안(기본 비밀번호가 보이는 것·'비밀번호를 잊었나요?'로 풀리는 것).
- **움직임 이름표 맞추기**: 자동 생성·기본 제공 움직임 이름표(파일 이름에서 짐작했다)는 사용자 실측(점검표 26번 — '다르면 알려 주세요')에서 동작과 다른 이름이 나오면 그 이름만 고치는 작은 후속 커밋으로(2단계 기능 작업이 아니다 — 이름표와 번역 표 영어만 바뀐다, 스펙 §15).
- 쓰지 않는 옛 팝업 지우기(옛 베이커가 필요하다 — 머리만 바꿨다), 옛 베이커의 'GetComponent…() ?? AddComponent'(에디트 모드에서 동작한다 — 다시 돌리지 않는 코드).
- 시작 상태에도 있던 눈에 띄지 않는 가로 넘침(Task 8 Step 5의 규칙으로 적어 넘긴 것 — 있으면).
- 계획서들에 들어 있는 이 PC의 사용자 폴더 경로(조정자 메모 — 공개 전에 지울지는 사용자가 정한다).
- 트레이·위성 배치(7묶음 순서)·새 대화 시작의 확인(사용자 결정 — 확인 없이)·말풍선 대사·말풍선·입력창 머리 기준 배치·대화 중 모션 쉬기·영어 이름 "Lucia"는 손대지 않는다. 금지된 재제안(venv·설치 스크립트, 유휴 30fps, 도움말 원본을 깃북으로, 방화벽 자동 등록, PC 음성 웨이크워드, 네이버·카카오·공식 검색 API, 이미지 정체 파악의 비전·유료 검색, 감정 카드 그림자, 여러 기기 동시 출력 대책, 캐릭터 앱이 서버 켜기)은 하지 않는다.

## 계획 검증 기록(2026-10-23 — 가벼운 확인과 무거운 확인)

- **시작 상태**: C7·C8 계획 재생의 끝 트리(`c7c8plan/trial/` — 씬과 부위 줄 프리팹은 그 계획의 실제 베이크 결과)를 시작으로 삼았다(`c9plan/start/`). C7·C8 구현이 들어와(여덟 커밋 `aba78e37^..e1485be4`) 시작 상태를 `git ls-tree e1485be4`와 블롭 해시로 견줬다(`tools/head_cmp.py`) — 줄끝만 다른 넷(CRLF)과 커밋에만 있는 파일(계획 문서 셋·관리 패널 테스트 하나 — 이 계획이 고치지 않는다) 말고 모두 같다.
- **C7·C8 검토 후속 대조**: 검토 메모의 자리(파일·줄)를 시작 상태에서 그대로 찾았다 — I-1(`HoverHint.EnsureTip`의 `SetParent`·판 `CharacterMappingPanel` 루트의 세로 묶음), I-2(`FitRowButtons` 231·233줄과 같은 꼴 넷 — 런타임 코드 전체에서 정규식으로 찾았다, 에디터 폴더는 베이커 다수), I-3(트레이 영어 라벨 가운데 '&'는 'Lock & password' 하나), I-4(로그 한 항목에 두 말풍선 — `LogController.Rows`), I-5(DefaultVrma 52개 — 파일 목록과 표 1:1, 이름 겹침 없음, 자동 생성 이름표와 같은 이름 하나·번역 표에 있는 키 하나: `tools/builtin_names.py`), M-1~M-13(모두 그 자리).
- **재생**(`replay.py`, 위 시작 상태에 Task 0부터 차례로 — 파일을 바이트 그대로 읽고 쓴다; 베이크 Step은 흉내 `tools/bake_sim_c9.py` — 실제 베이크가 아니라 글자 표의 글만 바꾼다): 편집 216곳·새 파일 4개(`.meta` 2 포함)·채움 6번 — 모든 '바꾸기 전'이 그 시점에 줄 단위로도 글 조각으로도 정확히 한 번 나왔고(앞뒤 빈 줄로 시작·끝나는 블록 없음) 역슬래시-u가 든 블록은 없다(도우미 셋을 포함한 계획 전체에도 없다 — `tools/bs_u_scan.py`). Task 끝마다 `report` `OK`·`missing client` `[]`·정적 게이트 새 위반 0, 게이트 기준치 14(시작) → 14(Task 0 그대로) → 4(Task 1) → 3(Task 2) → 0(Task 3 — 예외 5 → 3); 번역 표 1048 → 1097개(Task 0 client: +58 −4 → 1102개·Task 1 client: +14 −14 → 1102개·Task 2 client: +0 −1 → 1101개·Task 3 client: +2 −6 → 1097개·Task 5 client: +4 −4 → 1097개·Task 6 client: +3 −3 → 1097개); Task 0 끝 런타임 'GetComponent…() ??' 0·풍선 카드 두 줄, Task 6 끝 TMP 설정 일반 대체 글꼴, Task 7 끝 지운 길·옛 enum 없음(주석 밖). 베이크 흉내는 글자 표와 맞다(`--check-spec` — 메인 씬 다섯·시작 화면 씬 셋).
- **끝 상태 대조**(컴파일 대신이 아니다): 재생 끝 상태가 무대 원본(새 파일·고친 파일 93개)과 파일 단위로 같다(`tools/final_cmp.py` — 다른 것 0), 같은 파일을 여러 Task가 고친 곳은 앞 Task의 줄이 뒤 사본에 있다(`tools/carry_check.py` — 없음; Task 0이 고친 `SaveInstantlyBadges.AddToTitle`이 Task 5 사본에도 있다), 이 계획이 만들거나 고치는 형식과 그 파일들이 부르는 `형식.멤버`가 Task마다의 스냅샷(`snap/t0`~`t7`)에 있다(`tools/xref.py` — 찾지 못한 참조 하나는 시작 상태에도 같은 오탐: BCL `ClientWebSocket.Options.KeepAliveInterval`이 같은 이름의 중첩 형식 `CharacterUiModel.Options`로 읽혔다), 고친·새 `.cs` 85개의 중괄호·괄호 짝이 맞다(`tools/cs_balance.py`), 새 GUID 둘(`RuntimeCodeGuardTests`·`ModalCardLook`)은 저장소의 어떤 `.meta`(1899개)와도 겹치지 않는다(`tools/guid_check.py`).
- **테스트 수**(파일에서 센 것 — `tools/nunit_count.py`·`tools/test_delta.py`): Task 0 +29(`SettingsTabNamesTests` 51 → 70 — 케이스 열여섯 포함·`MappingNamesTests` 6 → 9·새 `RuntimeCodeGuardTests` 3(도우미 약속 하나 포함)·`TextFitRulesTests`·`TrayMenuModelTests`·`UiTextDumpModelTests`·`MappingWindowModelTests` +1씩), Task 1 +5, Task 3 +6, Task 4 +1, Task 5 +4, Task 6 +4, Task 7 +3. 합계 +52(C7·C8 끝 3632 → 3684). 지킴 테스트(Task 0)는 시작 상태에서 여섯 줄을, 끝 상태에서 0을 찾는다(`tools/guard_sim.py` — 테스트처럼 주석을 뺀 코드에서: `tools/cscode.py`가 `CodeOnly`를 흉내 낸다).
- **줄 나눔 어림**(현대 한글 규칙 — `tools/tmpwrap.py`·`tools/wrap_scan.py`): 씬 글이 바뀐 자리 — 설정 창 닫기 확인 머리 '설정 창 닫기'(480px 한 줄), 옛 팝업 머리 둘(한 줄), 동의 줄(보이는 글은 전과 같다), 시작 화면 셋(전보다 짧거나 같다); 다시 배정 확인 글은 줄 수가 늘 수 있으나 확인 카드의 줄 높이가 글을 따른다(C8) — 사용자 점검표. 자비스 '도구 허용' 새 줄은 글꼴 폭으로 쟀다(`tools/jarvis_widths.py` — 한국어 590px·영어 566px 안).
- **개인정보**: 계획 글에 실제 주소·이 PC의 사설 주소·장치 이름·어댑터 이름·스크래치 세션 경로가 없다(예시 주소는 `192.0.2.x`, 저장소 루트와 conda 경로만 — 앞 계획과 같다); 번외 프로젝트·개인 서버 주소를 말하지 않는다(`tools/privacy_scan.py`).
- **조정자 확인 반영(2026-10-23 — 무거운 확인 앞)**: ① 정보 탭 라이브러리 링크 색을 이 계획에(Task 5 런타임 — '정한 것'), ② 지킴 테스트 둘을 주석을 뺀 코드에서(`CodeOnly`와 약속 테스트, Task 0 Step 5 물림 확인 둘), ③ 움직임 이름표 맞추기는 사용자 실측 뒤 작은 후속 커밋으로('하지 않는 것'·점검표 26·60번). 다시 돈 가벼운 재생은 위 '재생'의 수 그대로(편집 216곳 — 둘 늘었다), Task 끝 i18n·게이트 수는 바뀌지 않았다(라이브러리 링크 줄은 한글이 없어 번역 표·게이트 밖), EditMode는 Task 0 +1·Task 5 +1.
- **무거운 확인 — 방법**: 실제 저장소에는 쓰지 않았다. 시작 트리(위의 `start/` + 실제 클라이언트의 추적 밖 파일 1048개 — 글꼴·Live2D Core·onnxruntime·말 감지 파일, 읽기만 해 더했다)를 `vbase`로, 그 위에 계획을 Step 줄 앞까지 적용한 확인 트리 `vwork`를 '실제 저장소'로 삼아(`$Repo`·`$Live`만 바꿔 끼운 도우미 — 계획의 도우미 블록 그대로) 준비 Step 1~10, Task 0~8의 Unity·파이썬 Step, Task 9 Step 1~3을 계획 글대로 돌렸다(실제 베이크 결과는 `vwork`로 옮겨 뒤 Step이 썼다). Unity와 그 자식 프로세스는 0xF·BelowNormal, 기다림·끄기는 직접 띄운 PID만; 확인용 앱 `OpenMascotAI C9 Check`·스크래치 포트 47546·`-panelports 47994-47997`; 실빌드는 매 실행 투명 창 검사, 빌드마다 boot.config 확인. PC 멈춤은 없었다(0바이트 파일 없음).
- **무거운 확인 — 준비**: EditMode 기준선 `total=3632 passed=3629 failed=1 skipped=2`(실패는 `OrtUnityEnvTest.GetOrtLibPathExists` 하나, 4분), 스크립트 `277 passed, 3 skipped`·`report` OK·게이트 `위반 19건 · 기준치 14건 · 예외 5건`·관리 패널 `209 passed`·시작 커밋 `e1485be4`, 시작 빌드 `Succeeded errors=0`(경고 2 — 참고)·boot.config `force-d3d11-bitblt-model=`. '전' 열하나: 모두 투명 창 통과(+0.000 — `bi_ko`는 메인 화면 전에 끝남), shown `bs`·`bsa` 5·`bv` 3·`bc` 3·`bl` 2·`bi` 1, Exception 0, c9check 종료 코드 0, 금지어 0; 넘친 글 `bsa_ko` 넷·`bsa_en` 둘(자비스 '도구 허용')·`bl_en` 하나('Show chat only') — 가로 넘침은 세지 않는 시작 빌드.
- **무거운 확인 — Task 0~7**: 빨강은 모두 컴파일 실패(결과 XML 없음 — 오류 번호·이름은 각 Expected대로), 초록 Task 0 `169/169`·1 `52/52`·2 파이썬 `37 passed`(전체는 Step 5 끝 `278 passed, 3 skipped`)·3 `53/53`·4 `18/18`·5 `18/18`·6 `37/37`·7 `8/8`. Task 0 물림 `total=3 passed=1 failed=2`(지킴 둘 빨강 — 주석이 된 평문 줄로도, 약속 테스트 초록; 사본 해시 되돌림 `True`·`True`). Task 3: 굽기 전 `53` 중 `51`(씬을 읽는 둘만 빨강), 실제 베이크 `SelfCheck 통과 — … 씬 글자 108곳 …`·시작 화면 글자 세 줄과 `3곳 — OK(이번에 바꾼 곳 3)`·탭 OK·바뀐 파일 두 씬뿐, 메인 씬 `+6 −6`·시작 화면 씬 `+3 −3`(오브젝트·컴포넌트 줄 변화 없음), 두 번째 굽기 `바꾼 곳 0`·멱등 `True`·`True`. Task 끝 번역 표·게이트는 가벼운 재생과 같은 수.
- **무거운 확인 — Task 8·9**: EditMode 전체 `total=3684 passed=3681 failed=1 skipped=2`(3분), 순수 글 내보내기 577개 금지어 0·넘친 글 0, 스크립트 `278 passed, 3 skipped`·`[]`·`[]`·OK·게이트 `위반 3건 · 기준치 0건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`·관리 패널 `209 passed`; 바뀐 파일은 두 씬·TMP 설정·스펙 문서뿐(관리 패널·프리팹 0); 끝 빌드 `Succeeded errors=0`(경고 2)·boot.config 정상. '후' 스물(한국어·영어 × 기본 설정·고급 설정·말 감지 파일 없음·대화 기록·표정·모션 기본·고급·확인 카드·실패 알림·우클릭 메뉴·시작 화면 R2): 모두 투명 창 통과(+0.000 — `ri` 둘은 메인 화면 전에 끝남), shown `s` 18·`sa` 21·`v` 3·`l` 2·`m` 2·`ma` 2·`c` 14·`al` 3·`cm` 2·`ri` 1, Exception 0, `$OK`·`$BAD` 통과(기동 로그 '사용한 라이브러리' 접힘(4줄 — 강조색 링크 4줄)'), c9check 모두 종료 코드 0 — 기본 보기 금지어 0·넘친 글 0(가로 넘침 포함 — Task 8 Step 5의 '눈에 띄지 않음' 규칙을 쓸 일이 없었다), 고급 설정(`sa`) 금지어 123건씩(참고 — 개발자 도구 등 기술 이름). Task 9 캡처 검토: 이 계획이 바꾼 화면이 '전'과 나란히 기대대로(내 목소리 상태 줄·말 감지 파일 카드 빈 칸 없음과 강조색 동의 링크·단색 '↗'·정보 탭 링크 묶음과 빈 줄·자비스 '도구 허용' 긴 줄과 흐린 하위 스위치·불투명 가운데 카드와 '설정 창 닫기'·'전체 삭제'·'Chat only'), 같은 머리 두 번·잘림·겹침 없음; 정리 뒤 확인용 설정·레지스트리·LocalLow `False` 넷, 사용자 앱 키·폴더는 있는지만(`True`), 포트 비어 있음, 실제 저장소 `git status` 깨끗.
- **무거운 확인에서 계획 안에서 고친 것**: ① Task 0 영어 화면 이름 표의 '업데이트'를 관리 패널 화면 이름('Updates' — 번역 표 문맥 '관리 패널 화면')으로 적어 `SettingsTabNamesTests.EnglishScreenNames_MatchTheTranslationTable`이 빨갰다 → 캐릭터 앱 탭 영어 'Update'(번역 표 문맥 없음). ② Task 2 Step 4가 스크립트 테스트 전체를 sync·`--prune` 앞에서 돌려 저장소 게이트 테스트 둘(`test_no_stale_entries[client]`·`test_repository_matches_the_baseline` — '감정분석'이 남아 있다)이 빨갰다 → Step 4는 번역 도구 테스트 파일만(`37 passed`), 전체는 Step 5 끝. ③ 빨강 Expected의 오류 번호·글을 실제로(Task 1 CS1501 글, Task 3 따라 나오는 CS8130·CS8183, Task 5 `Gap`은 CS0117 — 다른 어셈블리의 private, Task 6 `Title`은 CS1061). ④ Task 3 Step 6 메인 씬 줄 수를 실제 베이크로(`+6 −6` — 흉내는 `+5 −8`). ⑤ 도우미 `Show-CompileErrors` — Unity 로그에 같은 오류가 한국어가 깨진 꼴과 바른 꼴로 두 번 적힌다(깨진 꼴이 먼저 나온 실행이 있었다) → 자리·번호가 같으면 바른 꼴 하나, 머리글 한 줄; 빌드 로그 `[PlayerBuild]` 줄은 `-Encoding UTF8`. ⑥ `c9run.py` — Pillow 12의 `getdata` 경고가 stderr로 나와 PowerShell 5.1이 실행마다 NativeCommandError 덩어리를 보였다 → `get_flattened_data`(있으면; '전' 세트는 고치기 전 판 — 동작 같음). ⑦ Task 6 곁효과 — 대체 글꼴이 ▸·▾도 그려 접힘 표시가 작은 삼각형으로(받아들이고 Task 6·점검표·캡처 검토에 적었다).
