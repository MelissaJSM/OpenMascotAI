# 캐릭터 앱 사용자 중심 UI C7·C8 — 트레이·우클릭 메뉴 이름과 '대화 기록', 표정·모션 설정 창(+ 한글 줄바꿈 현대 규칙) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 캐릭터 앱(`OpenMascotAI_Client`) 덩어리 2의 일곱째·여덟째 단계(스펙 §11의 7·8 — C7·C8)를 한 계획으로 한다(무거운 Unity 확인을 한 번에 돌리려고). 맨 앞 **Task 0** 은 C5·C6 검토 후속 넷이다(조정자가 코드에서 확인): 도움말 요약본 테스트가 머리 주석이 아니라 본문 글(글자열 리터럴)만 보게(I1 — 본문을 되돌려도 주석 때문에 초록이었다, 사본에서 빨개지는 것을 본다), 펼친 인라인 확인 카드가 Esc·✕ 닫기를 넘어 남아 다시 열면 하단 [확인]·[취소]가 숨던 것(I2 — 첫 Esc는 펼친 카드만 접고 창을 열 때 적어 둔 카드를 모두 접는다, 실빌드 확인 `-confirmpreview resetclose`), 언어 다시 시작 판정을 질문과 같은 규칙 하나로(M3), 옛 주석 넷(M4). 이어 **Task 1(사용자 결정)** 에서 TextMeshPro의 한글 줄바꿈을 현대 규칙으로 바꾼다 — `Assets/TextMesh Pro/Resources/TMP Settings.asset`의 `m_UseModernHangulLineBreakingRules: 0` → `1`(옛 규칙은 한글 글자 사이 어디서나 끊어 '비밀/번호'처럼 낱말이 갈라졌다; 새 규칙은 띄어쓰기에서만 끊는다). 계획을 쓰며 씬의 글 칸과 글꼴 크기로 줄 수를 흉내 내 새 규칙에서 칸을 넘는 곳을 찾았다 — 그래픽 탭 '비스듬한 면 선명하게(이방성 필터링)'(괄호 앞이 붙어 한 낱말 — 200px 칸에서 세 줄이 된다 → 괄호 앞을 띄운다, 글자 표·베이크 1)과, 높이가 고정된 안내 칸 여덟(일반 탭 알림 거르기·방해 금지·단축키 안내 — 영어는 지금도 말줄임으로 잘리고 단축키 안내는 한국어도 잘린다, 감정 이미지 안내, 표정·모션 창의 모션 고르기 안내·빈 목록 안내 셋)은 칸이 글을 따라 커지게(처음 높이가 바닥 — 새 런타임 `GUI/Widgets/TextHeightFit`, 씬 무변경). C4cd의 '마이크·리얼톡을 지난번 상태로 켜기' 칸 넓히기(`LabelWidths`)는 그대로 둔다. 실빌드에서 옛·새 규칙을 같은 빌드로 견주는 검사 인자 `-hangulbreak legacy|modern`과 글 쏟기의 넘친 글 표시(Task 7)로 '전'·'후'를 대조해, 새 규칙 때문에 잘리거나 넘친 글이 남으면 Task 1의 방법(글자 표·베이크·런타임 배치)으로 고친다 — 손해가 더 크면 억지로 하지 않고 멈추고 보고한다. **C7 트레이 이름·'대화 기록'(스펙 §6)** — 트레이·우클릭 메뉴(같은 표 `Layout/TrayMenuModel`) 7묶음 순서는 그대로, 이름만: 로그 → **대화 기록**, 조용한 모드 → **목소리 끄기**, 30분·1시간 조용히 → **먼저 말 걸기 30분 쉬기·먼저 말 걸기 1시간 쉬기**("(12분 남음)" 그대로), 마스코트 표시 → **캐릭터 보이기**, 잠금 + 비밀번호 관리 → **잠금·비밀번호** 한 항목(합친 잠금 탭 — 23 → 22항목), 설정 초기화 → **설정 초기화…**, 재시작 → **앱 다시 시작**(새 대화 시작은 C6대로 확인 없이 — 사용자 결정). 탭을 여는 항목('잠금·비밀번호'·'업데이트'·'정보'·'설정 초기화…')은 열린 설정 창을 맨 앞으로 가져온다(계획을 검증하며 찾음 — 대화 기록 창 뒤에서 탭만 바뀌었다). 상태등 "목소리: 꺼짐(조용한 모드)" → "목소리: 꺼짐", 자비스 도구 결과(모델이 옮겨 말하는 글 — '대화 기록 창을 열었어요'·'캐릭터 보이기'·'꺼짐(목소리 끄기)'·'소리·마이크' 탭), 대화 기록 창 안내 해요체, 도움말 탭 내장 요약본의 트레이 절(지금 트레이의 일곱 묶음과 이름 그대로 — 정적 게이트 예외 둘이 없어진다), 관리 패널 `client_screens.js`의 '대화 기록'을 예고 표 `NEXT_CLIENT_SCREENS`에서 `CLIENT_SCREENS`로(같은 커밋, 스펙 §13). 앞 단계가 넘긴 것: 일반 탭 방해 금지 안내의 트레이 이름("트레이의 '먼저 말 걸기 30분·1시간 쉬기'로 …")과 그 영어가 말줄임으로 잘리던 것(알림 거르기·단축키 안내의 영어도 같은 까닭 — 같은 글 높이 맞춤으로), 대화 기록 창 삭제 확인 글 셋 해요체(정적 게이트 기준치), 쓰지 않는 옛 새 대화 확인 카드 글의 '로그 창', 자비스 탭 최근 실행 기록이 비었을 때의 "—" → "아직 없어요", 자비스 `open_tab` 결과가 내부 탭 이름('Etc')을 말하던 것 → 화면 이름('일반')(그리고 화면 이름도 받는다)·숨은 개발자 도구 탭을 열지 않았는데 성공으로 적히던 것 → 실패 `not_done`(C2 검토 후속). **C8 표정·모션 설정 창(스펙 §7·§4-7·§9-1 ⑧)** — 창 글: '표정 슬롯' → '감정별 표정', '로딩' → '생각 중', '파츠 그룹' → '부위별 터치 반응'·[부위 추가], '모션 일괄 선택' → '모션 한 번에 고르기'·[캐릭터 모션 먼저], [폴더 파일로 자동 배정] → [폴더 파일로 다시 배정], [만든 표정·모션 삭제] → [만든 표정·모션 지우기], 안내·빈 목록 경고·결과·실패 알림 해요체(원문·경로는 '▸ 자세히'). 표시 이름: 자동 생성 파일(oma_ 33개)은 이름표("숨쉬기"·"기쁨 (자동 생성)"), 캐릭터 파일은 폴더·확장자를 뺀 이름(겹치면 폴더 괄호 — 사용자 데이터 표지), 3D 표준 표정 키는 한국어 이름, 모션 줄 끝에 흐린 출처 표시('캐릭터'·'자동 생성'·'기본 제공'·'목록 밖'), 원래 경로·키는 풍선 도움말. 제목 옆 '바로 저장'(설정 창 씬 배지 복제 + 풍선)과 맨 위 한 줄 "바꾸면 바로 저장돼요. 연결을 처음부터 다시 하려면 [폴더 파일로 다시 배정]을 쓰세요.", 결과·고르기 안내는 상태 줄(기본 보기에서도 보인다). '부위별 터치 반응'·'진단' 카드는 고급(결정 8 — '고급 설정 보기'를 따르고 창이 열린 채 바꿔도 바로). 진단(로드·재빌드 기록)은 개발자가 읽는 글이라 번역하지 않고 설정 창 '개발자 도구' 탭 '캐릭터' 카드로 옮기며 이 창의 진단 카드는 그곳을 가리킨다(이 계획에서 정한 것 — 끝에 근거). 앞 단계가 넘긴 것: 확인 카드 본문이 빨간 글이던 것 → 보통 글 색, 버튼 차례 [취소] → 하려는 일(C5·C6 검토 후속 — 씬 무변경, 런타임), 함께 쓰는 확인 카드는 글·확인 버튼 글자가 없으면 펼치지 않고 캐릭터가 없어도 다시 채우면 먼저 접는다(M2), 부위 카드의 영어 낱말은 part 하나(M7 — 번역 표를 읽는 EditMode), 부위 줄 버튼 폭은 라벨을 따른다(계획을 검증하며 찾음 — 영어 [Motions...]가 'Motion…'으로 잘렸다). C7에는 새 대화 시작 흐름 하나를 접는다(M8 — 트레이와 대화 기록 창 "+ 새 대화"가 같은 `NewConversationRequest.Preflight`·`Send`, 확인 없이 그대로 — Task 4). M1(설정 창 밖 카드까지 세는 `InlineConfirmCard.AnyOpen`)은 이 계획이 `InlineConfirmCard.Create`를 쓰지 않아 C9로 넘긴다. 끝 기준: 손댄 탭·창의 기본 보기 금지어 0건(한국어·영어), 트레이·우클릭 새 이름이 순수 글 내보내기와 우클릭 메뉴 캡처(새 검사 인자 `-contextmenu`)에 보인다, 정적 게이트 기준치 50 → 14(예외 7 → 5), 번역 표 1028 → 1048개.

**Architecture:** 판정·문구는 순수 어셈블리(EditMode): `Layout/SettingsFooterModel.CloseStep`(✕·Esc의 다음 걸음 — Task 0)·`Settings/ConfirmText.AllowClearStale`(Task 0)·`Server/Protocol/NewConversationRequest.Preflight`·`Send`(새 대화 시작 흐름 — Task 4)·`Layout/TrayMenuModel`(이름·잠금·비밀번호 한 항목 — `TrayMenuActions.OpenPassword` 없앰)·`Layout/StatusLightLabels`·`Layout/LogDeletePrompt`(삭제 확인 셋 해요체)·`Layout/TextFitRules`(새 — 글 높이 맞춤 규칙)·`Layout/UiTextDumpModel`(넘친 글 항목)·`Server/Protocol/LogLiveView`(대화 기록 창 안내)·`Server/Protocol/NewConversationRequest`(옛 카드 본문)·`Settings/SettingsTabNames`(화면 이름 표·화면 이름으로도 찾기)·`Settings/SettingsLayoutSpec`(글자 표 — 베이크 1·2, 새 표 `FitTexts`)·`Settings/UiDebugArgs`(`-hangulbreak`·`-contextmenu`)·`Jarvis/JarvisMascotActions`(하지 않은 동작 표지 `NotDone`)·`Jarvis/Tools/SelfTools.OutcomeOf`·`Characters/Ui/MappingNames`(새 — 이름표·폴더 빼기·겹침 괄호·출처 표시)·`Characters/Ui/MappingWindowModel`(새 — 창 글·고급 카드)·`Characters/Ui/CharacterUiModel`(표정 고르기 이름·저장 실패 본문과 자세히)·`Characters/Vrm/VrmSyntheticExpressions`. 런타임(Assembly-CSharp): `GUI/Widgets/TextHeightFit`(새)·`UiRuntimeBootstrap`(+`.Tray`·`.DebugArgs`)·`JarvisHost/JarvisHost.Tools`·`GUI/SettingsUi/JarvisTabController`·`GUI/Guide/GuideViewer.Sections`(요약본)·`GUI/SettingsUi/QuietCardsBinder`·`GUI/CharacterUi/CharacterMappingController`(+`.Motions`·`.Expressions`·`.AutoGenerate`)·`CharacterCardController`·`EmotionImageCardController`·`GUI/SettingsUi/SaveInstantlyBadges`(제목 줄 배지)·`GUI/SettingsUi/DebugTabController`('캐릭터' 카드 진단 줄)·`GUI/Widgets/ContextMenu`·`GUI/Localize/UiTextDump`. **씬·프리팹은 손으로 고치지 않는다** — 글자 표(`SettingsLayoutSpec.SceneTexts`·`PrefabTexts`)를 고치고 스크래치 사본에서 `SettingsLayoutBaker.Bake → SettingTabOrderBaker.Bake`로 두 번 굽는다(Task 1 — 이방성 줄 이름 1곳; Task 4 — 방해 금지 안내·대화 기록 [전체 삭제] 확인·쓰지 않는 옛 새 대화 카드 본문·표정·모션 창 10곳 + 부위 줄 프리팹 빈칸 안내 1곳). 옛 베이커(`QuietHotkeyUiBaker`·`LogDeleteConfirmBaker`·`ServerFeatureUiBaker`·`NewConversationCardBaker`·`CharacterUiBaker` 등 — 머리 주석에 '재실행 금지')는 돌리지 않고, 그 베이커가 대조하는 상수는 새 글과 같게 둔다(EditMode가 맞춘다). 관리 패널은 `OpenMascotAI_Server/Ui/web/js/client_screens.js`·`tabs/memory.js`와 그 정적 테스트(Task 2 — 캐릭터 앱 이름 바꾸기와 같은 커밋). 실빌드 확인은 확인용 빌드(제품 이름 `OpenMascotAI C7C8 Check`)·스크래치 포트 47545·`-panelports 47990-47993`·`-uitextdump`·`-settingstab`·`-logwindow`·`-mappingwindow`·`-confirmpreview`·`-characteralert`·`-contextmenu`·`-hangulbreak`로 손댄 탭·창의 기본·고급 × 한국어·영어 글과 넘친 글을 모은다. 스펙: `docs/superpowers/specs/2026-10-16-character-app-ui-design.md` §6·§7·§4-7·§9-1·§9-4·§5·§10·§11 C7·C8·§13, 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §5·§6·§7.

**Tech Stack:** Unity 6000.3.5f2(C# — 순수 asmdef `OpenMascotAI.Layout`·`OpenMascotAI.Settings`·`OpenMascotAI.Server.Protocol`·`OpenMascotAI.Jarvis`·`OpenMascotAI.Characters` + Assembly-CSharp의 GUI, IL2CPP Win64, TextMeshPro — `com.unity.ugui` 2.0), NUnit EditMode, Python 3.13(conda `ProjectLucia` — `scripts/i18n` 번역 도구, `scripts/ui` 정적 게이트, 확인 도구 `c7c8run.py`·`c7c8check.py`), 관리 패널 정적 테스트(pytest — Task 2), PIL(캡처).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. **C5·C6 계획(`docs/superpowers/plans/2026-10-22-character-app-c5c6-save-confirm.md`)을 구현한 커밋 `a09a69ee`(C5·C6 일곱 커밋 `c4a27fd8^..a09a69ee`) 또는 그 뒤의 커밋(계획을 쓸 때의 HEAD는 서버 테스트 한 커밋을 더한 `014fb9cd` — 이 계획이 고치는 파일은 `a09a69ee`의 것과 같다)에서 시작한다.** 확인: `Test-Path OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/ConfirmText.cs, OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveInstantlyBadges.cs`가 모두 `True`이고 `Test-Path OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TextFitRules.cs, OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingNames.cs`가 모두 `False`(이 계획을 아직 하지 않았다 — `True`면 누가 이미 한 것이니 멈추고 보고한다). 시작 전에 `git status --short`에 이 문서(아직 커밋하지 않았다면 `?? docs/superpowers/plans/2026-10-22-character-app-c7c8-tray-chatlog-mapping.md`)와 추적하지 않는 `result.json`(있다면) 말고는 없어야 한다(다른 일의 미커밋 변경이 이 계획의 커밋에 섞이지 않게 — 관리 패널 쪽 일이 `OpenMascotAI_Server/`·`scripts/ui`를 고치는 중이면 그 커밋이 끝날 때까지 기다린다). 이 계획이 고치는 클라이언트 밖 파일은 관리 패널 셋(Task 2 — `OpenMascotAI_Server/Ui/web/js/client_screens.js`·`tabs/memory.js`·`tests/manager/test_web_ui_static.py`)과 `scripts/ui/client_copy_gate.json`(Task 2~6의 도구 `--prune`)뿐이다 — 정적 게이트·번역 도구의 코드와 관리 패널의 다른 파일은 고치지 않는다(관리 패널 번역 표는 바뀌지 않는다 — '대화 기록'은 이미 있는 키다).
- 이 계획의 모든 '바꾸기 전' 글은 커밋 `a09a69ee`의 작업 트리 글(계획을 쓸 때의 HEAD `014fb9cd`도 이 계획이 고치는 파일은 같다; 정적 게이트 파일만 작업 트리처럼 CRLF일 수 있다 — 아래)에 준비·Task 0부터 차례로 적용하며 그 시점에 파일 안에서 줄 단위로도 글 조각으로도 정확히 한 번 나오는 것을 스크립트로 확인했다(아래 계획 검증 기록). **그 뒤 다른 일(예: C5·C6 검토 후속)이 같은 파일을 고쳤으면 '바꾸기 전'이 맞지 않을 수 있다 — 실행 전에 각 Task의 '바꾸기 전'을 실제 글에서 한 번 더 확인하고, 맞지 않으면 짐작해 고치지 말고 그 자리의 실제 글을 보고 '바꾸기 전'만 실제 글로 맞춘다(바꾼 뒤의 뜻은 그대로) — 판단이 서지 않으면 멈추고 보고한다.** 같은 파일의 편집은 적힌 순서대로(위에서 아래로) 한다 — 뒤 편집의 '바꾸기 전'은 앞 편집이 끝난 글 기준이다. 새 파일은 처음부터 끝까지 블록 그대로 쓴다(고친 파일을 통째로 다시 쓰지 않는다).
- **줄끝**: 저장소는 LF(`.gitattributes` `* text=auto eol=lf` — `.ps1`·`.bat`·`.cmd`만 CRLF)이고 이 계획의 블록도 LF다. 이 PC에서 정적 게이트 `scripts/ui/check_client_copy.py --prune`은 `scripts/ui/client_copy_gate.json`을 **CRLF로 다시 쓴다**(파이썬 `write_text`) — 이 계획은 그 파일을 **손으로 고치지 않는다**(도구 `--prune`만 — Task 2~6) — 그래서 줄끝을 맞추는 단계가 없다. 계획에 없는 까닭으로 그 파일을 손으로 고쳐야 하게 되면(예외 항목을 더할 때 등) 고치기 바로 앞에 `& $PY -c "import pathlib; p = pathlib.Path('scripts/ui/client_copy_gate.json'); p.write_bytes(p.read_bytes().replace(b'\r\n', b'\n'))"`로 LF로 되돌린 뒤 고친다(Edit 도구는 CRLF 파일에서 LF 블록을 찾지 못한다 — C4b 구현 때 생긴 일). `git add` 때 'CRLF will be replaced by LF' 꼴의 경고가 나올 수 있다 — 괜찮다. 다른 파일은 도구가 LF로 쓴다(번역 도구는 `newline="\n"`). Git Bash의 `grep`은 CR을 숨겨 줄끝 확인에 쓰지 않는다 — `git ls-files --eol <경로>`로 본다.
- 표기: "편집 `경로`" = Edit 도구로 '바꾸기 전'을 '바꾼 뒤'로(여러 줄이면 묶음 전체가 한 번에 맞아야 한다), "새 파일 `경로`" = Write 도구로 그 내용 그대로, "채움 `이름`" = 저장소 밖(스크래치 폴더)에 그 이름으로 Write한 뒤 번역 도구 `fill client`에 넘긴다.
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY` — PowerShell `$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"`) — 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`. **번역 도구(`scripts/i18n/i18n_scan.py`)·정적 게이트(`scripts/ui/check_client_copy.py`)는 환경 변수 `PYTHONIOENCODING=utf-8`을 주고 돌린다**(이 PC의 cp949 콘솔에서 '−' 출력 때 멈춘다 — PowerShell `$env:PYTHONIOENCODING = "utf-8"`를 한 번 해 둔다). 관리 패널 테스트는 `OpenMascotAI_Server` 폴더에서 돈다(그 폴더의 `pytest.ini`).
- **번역 표(`OpenMascotAI_Client/Assets/Resources/Localization/en.json`)는 도구로만 바꾼다**(손 편집 금지). 글이 코드·씬에서 바뀔 수 있는 자리(Task 0~7 — 베이크가 있는 Task 1·4는 베이크한 씬을 옮긴 뒤; Task 0·7은 바뀌는 키가 없어 `+0 −0`)마다 `sync`를 한 번 돈다(남은 옛 항목을 지우고 새 키를 빈 영어로 넣는다) — 그다음 `fill client`로 영어를 채운다. 확인은 `missing client`가 `[]`, `report`가 `OK`. 채움 파일은 `{"한국어 원문": "영어"}` 모양, 한국어·기호를 글자 그대로(이스케이프 없이 — 여러 줄 글의 줄바꿈만 JSON `\n`) 쓴다. 영어는 이 앱의 번역 표 관례대로 ' — ' 대신 ' - '를 쓰고, 버튼·창 이름은 번역 표에 이미 있는 영어와 같게([Cancel]·Chat history·Create expressions/motions·Refresh list·Developer tools), 트레이 새 이름은 스펙 §5-3 표 그대로(Mute voice·Pause talking first for 30 min·…·Show character·Lock & password·Reset settings…·Restart app). 관리 패널 번역 표(`OpenMascotAI_Server/Ui/web/i18n/en.json`)는 바뀌지 않는다(모든 Task `web: +0 −0`).
- 파일은 Edit·Write 도구로 고친다. **셸 heredoc으로 코드를 쓰지 않는다**(이 환경의 셸은 역슬래시를 바꿔 쓴다). 이 환경의 Write/Edit는 역슬래시-u 이스케이프(`\` 뒤 `u`와 16진 넷)를 풀어 저장한 사고가 있었다 — 이 계획의 코드 블록에는 그 꼴이 없다. C#의 `\n`·`\"`·`\\`는 그대로 쓴다. 글 쏟기의 넘친 글 표시 '⏎'(Task 7)와 '…'·'—'·'·'는 글자 그대로다.
- 클라이언트 규칙(`OpenMascotAI_Client/CLAUDE.md`): 네임스페이스 = 폴더, 순수 로직은 asmdef에 두고 EditMode 테스트, MonoBehaviour·런타임 UI는 Assembly-CSharp(런타임 생성 — 이 계획의 새 줄은 이미 있는 글을 복제한다: 표정·모션 창의 맨 위 한 줄·상태 줄은 버튼 위 안내를, 제목 옆 배지는 설정 창의 씬 배지를, 개발자 도구 진단 줄은 자비스 탭 줄 견본을). 화면에 보이는 새 한국어는 `Loc.T`/`Loc.F`, 상수로 두는 문구는 선언 줄에 `// loc-key`, 화면에 안 보이는 한국어(로그·오브젝트 이름·자비스 도구 결과 — 모델이 읽는 글)는 `Debug.Log*` 안이거나 `// loc-ignore`. `Assets/Tests`는 번역 검사 밖이다. **IL2CPP**: `Process.Start`(UseShellExecute)·새 P/Invoke·런타임 리플렉션을 쓰지 않는다(이 계획은 셋 다 쓰지 않는다 — 리플렉션은 EditMode 테스트 `MappingWindowModelTests`에서만).
- **새 `.cs`에는 `.meta`를 계획에 적힌 GUID로 함께 만든다**(Write 도구, 아래 블록 그대로 — 스크립트 `.meta`는 Unity 6 꼴 두 줄, 끝 줄바꿈 없음). Unity 검사는 스크래치 사본에서 돌리므로 Unity가 만든 `.meta`는 실제 저장소로 오지 않는다. 커밋의 `git add`에 `.meta`를 함께 넣는다.
- **씬(`Assets/Scenes/MainScene.unity`)·프리팹은 베이커로만 바꾼다**(Task 1·4): 글자 표를 고친 뒤 스크래치 사본에서 `SettingsLayoutBaker.Bake` → `SettingTabOrderBaker.Bake`(그 베이커의 머리 주석이 정한 순서)를 돌리고, 바뀐 파일이 씬(Task 4는 씬과 `Assets/Prefabs/UiObject/PartGroupRow.prefab`)뿐인지 해시로 본 뒤 그것만 실제 저장소로 옮기고, 한 번 더 구워 같은지(멱등) 본다. **옛 행·탭 베이커(머리 주석에 '재실행 금지' — `QuietHotkeyUiBaker`·`LogDeleteConfirmBaker`·`ServerFeatureUiBaker`·`NewConversationCardBaker`·`CharacterUiBaker`·`DebugTabBaker` 등)는 돌리지 않는다.** 글자 표는 글(`m_text`)만 바꾸고 글자 크기는 건드리지 않는다(씬 `PrefabInstance`의 글자 크기 덮어쓰기가 프리팹을 이긴다 — 2026-08-31 교훈). **투명 창: 보이고 숨기는 것은 `SetActive`만**(알파 0 프레임 금지 — 상태 줄·고급 카드·배지·풍선·진단 줄 모두). 말풍선 대사(`Live2D/ActionManager.cs`), 말풍선·입력창 머리 기준 배치, 대화 중 대기·터치 모션 쉬기, 트레이·위성 배치(7묶음 순서)는 손대지 않는다.
- **Unity는 실제 프로젝트가 아니라 스크래치 사본에서만 돌린다**(에디터가 실제 프로젝트를 열고 있어도 되게, 실제 `Library`를 건드리지 않게). 준비가 사본(`%TEMP%\omac8` 정션)·빌드 폴더(`%TEMP%\omac8b` 정션)·도우미 스크립트를 만든다(C5·C6의 `omac7`·`omac7b`와 따로 — 남아 있어도 쓰지 않는다). 무거운 실행(Unity·빌드·실빌드)은 **한 번에 하나**, CPU를 제한한다 — **`ProcessorAffinity = 0xF`(논리 프로세서 4개)**, `PriorityClass = BelowNormal`, 모든 Unity 실행(테스트·베이크·빌드)에, Unity가 띄우는 컴파일러·IL2CPP 자식 프로세스까지(`Invoke-ScratchUnity`가 띄울 때 셸의 제한을 물려주게 한다). 이 PC는 무거운 부하에서 멈춘다 — 2026-10-22 하루에 세 번(IL2CPP 빌드 중 두 번 — `0xFFF`(12개) 09:23 버그체크 0x1E, `0xFF`(8개) 10:52 — 와 부팅 직후 유휴 때 한 번). Unity가 도는 동안 pytest·브라우저·다른 빌드도 겹쳐 돌리지 않는다(Task의 파이썬 명령은 Unity 명령이 끝난 뒤에). 실빌드 앱도 한 번에 하나다(앞 실행이 끝나 꺼진 뒤 다음). 다른 무거운 작업(다른 에이전트의 빌드·테스트·브라우저 확인)이 돌고 있으면 기다린다. Unity를 기다릴 때는 띄운 그 PID로만(`Invoke-ScratchUnity`가 `Unity PID …` 줄을 찍는다 — 이름으로 기다리지 않는다: 사용자의 Unity 에디터가 열려 있을 수 있다). **PC가 멈췄으면(무엇을 하던 중이든) 다시 켠 뒤**: ① 스크래치 사본을 통째로 지운다 — 정션을 거치지 말고 대상 폴더 `<스크래치>\c7c8unity`를 지운다(도우미 `c7c8unity.ps1`도 그 안이라 함께 지워진다); ② 스크래치 빌드 폴더 `<스크래치>\c7c8build`를 비운다; ③ 준비의 Step 1~3(폴더·정션 — 이미 있으면 그대로, 도우미, 첫 복사)을 다시 한다; ④ 멈춘 그 Step을 처음부터 다시 한다(Step 첫 줄의 `Sync-Scratch`가 사본을 그때의 실제 저장소로 맞춘다 — 커밋한 앞 Task는 다시 하지 않는다; 베이크 Step에서 멈췄으면 실제 저장소의 씬·프리팹이 `git status`에 바뀌어 보이는지 보고, 바뀌었으면 `git diff --stat`로 그 Task의 베이크가 옮긴 것인지 확인한 뒤 판단이 서지 않으면 멈추고 보고한다). 실제 프로젝트·저장소는 건드리지 않는다. 까닭: 멈출 때 쓰던 파일은 크기만 남고 내용이 0이 될 수 있고(NTFS는 파일 내용을 저널링하지 않는다), Unity의 증분 빌드·캐시는 크기·시각이 같으면 그 파일을 다시 쓰지 않는다 — 2026-10-22에 빌드 폴더의 `boot.config`가 그렇게 비어 확인용 빌드가 플립 모델로 떠 주 모니터 전체를 검게 덮었다. 그래서 빌드마다 `boot.config`의 `force-d3d11-bitblt-model=` 줄을 보고, 실빌드마다 투명 창 검사(주 모니터의 거의 검은 비율)가 돈다.
- **사용자의 실제 서버·관리 패널·데이터는 건드리지 않는다.** 실빌드 확인은 확인용 빌드(제품 이름 `OpenMascotAI C7C8 Check` — PlayerPrefs·LocalLow를 사용자 앱과 따로 쓴다)의 `settings.json`에 스크래치 포트 47545를 쓰고(아무도 듣지 않는다 — 서버가 꺼진 화면), 관리 패널은 검사 인자 `-panelports 47990-47993`로 아무도 듣지 않는 스크래치 포트만 보게 한다(관리 패널의 포트 3990~4009는 건드리지 않는다). 가짜 서버는 쓰지 않는다. 무인 확인은 **아무것도 누르지 않는다** — 확인 카드는 `-confirmpreview`가 펼쳐 찍고 접기만 하고, 우클릭 메뉴는 `-contextmenu`가 띄워 찍고 닫기만 하며(항목을 누르지 않는다), 표정·모션 창은 `-mappingwindow`가 [표정·모션 설정]과 같은 길로 열기만 한다 — [폴더 파일로 다시 배정]·[표정·모션 만들기]·[만든 표정·모션 지우기]·[부위 추가]·부위 [삭제]·모션 줄 켜고 끄기·[모두 켜기] 같은 한 번에 고르기·[전체 삭제]·[관리 패널 열기]는 누르지 않는다(확인용 빌드의 캐릭터 폴더도 사용자 데이터가 아니지만, 손으로 봐야 할 것은 사용자 실측 점검표로). 사용자의 캐릭터 앱이 켜져 있으면 확인용 빌드가 단일 인스턴스 가드로 끝나므로 멈추고 사용자에게 잠시 꺼 달라고 보고한다(대신 끄지 않는다).
- Expected의 EditMode 수는 준비에서 잰 기준선(`B` — 시작 커밋에서; C5·C6 계획 끝의 기대값은 3587, 알려진 실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`(서드파티) 포함)에 더한 값이다 — 이 계획이 더하는 EditMode 테스트는 45개(Task 0 +4, Task 1 +8, Task 2 +2, Task 3 +9, Task 4 +6, Task 5 +12, Task 6 +1, Task 7 +3). `scripts/i18n`·`scripts/ui` 테스트 수는 준비 Step 5에서 잰 수(`P passed, S skipped` — C5·C6 끝 `277 passed, 3 skipped`) 그대로, 관리 패널 `tests/manager/test_web_ui_static.py`도 준비에서 잰 수(209) 그대로(Task 2가 테스트 안의 기대만 고친다 — 수는 같다). 정적 게이트 기준치 50 + 예외 7(C5·C6 끝 — Task 0·1 그대로) → 43(Task 2) → 37 + 예외 5(Task 3 — 도움말 요약본 트레이 절의 예외 둘이 고쳐짐) → 29(Task 4) → 26(Task 5) → 14(Task 6) → 14(Task 7).
- 추적하지 않는 `result.json`(저장소 루트 — 있다면)과 다른 일의 파일은 건드리지 않는다. `git add`는 각 Task에 적은 파일만. 푸시하지 않는다.
- 커밋 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.
- **개인정보**: 이 계획과 커밋에는 실제 주소·장치 이름·이 PC의 사설 주소를 쓰지 않는다(예시 주소는 문서용 `192.0.2.x`). 캡처·글 쏟기·로그 파일은 스크래치에만 둔다 — 화면에 사용자의 다른 창이 찍힐 수 있으므로 커밋하지 않고 보고에도 옮기지 않는다.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `GUI/Widgets/InlineConfirmCard.cs`·`GUI/SettingsUi/SettingsSaveStatusView.cs`·`Layout/SettingsFooterModel.cs` | 펼친 인라인 확인 카드 — 적어 둔 카드 읽기(`Tracked`), 첫 Esc는 펼친 카드만 접고(`CloseStep`) 창을 열 때 모두 상황으로 접는다(Task 0 — C5·C6 검토 후속 I2) |
| `GUI/SettingsUi/VoiceTabController.Status.cs`·`GUI/SettingsUi/JarvisTabController.cs`·`Settings/ConfirmText.cs` | 지울 수 없게 되면 등록 지우기 확인을 접기, 허용 목록 수가 바뀌면 허용 모두 지우기 확인을 접기(`AllowClearStale`)(Task 0 — I2); 자비스 빈 실행 기록 "아직 없어요"(Task 3) |
| `Settings/UiDebugArgs.cs`·`GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` | 실빌드 확인 `-confirmpreview resetclose`(Task 0 — I2: 펼친 '설정 초기화' 카드를 Esc·✕로 닫고 다시 열어 로그로); 검사 인자 `-hangulbreak`·`-contextmenu`(Task 7) |
| `GUI/SettingsUi/SettingController.cs`·`SettingController.Tabs.cs`·`Settings/CharacterViewSnapshot.cs` | 언어 다시 시작 판정을 질문과 같은 `NeedsLanguageRestartConfirm` 하나로(Task 0 — M3), 옛 서버 탭 잠금·옛 하단 줄 글을 말하던 주석(Task 0 — M4); 탭을 여는 트레이 항목이 열린 설정 창을 맨 앞으로(`OpenAtTab` → `OpenOrFocus`, Task 2) |
| `Assets/TextMesh Pro/Resources/TMP Settings.asset` | 한글 줄바꿈 현대 규칙 `m_UseModernHangulLineBreakingRules: 1`(Task 1 — 사용자 결정, 손 편집 한 줄: 베이커가 아니라 TextMeshPro 설정 에셋이다) |
| `Settings/SettingsLayoutSpec.cs` | 글자 표 — 이방성 줄 이름 띄어쓰기(옛 글 비교용)·새 표 `FitTexts`(높이가 고정된 안내 칸 여덟)·`MappingPath`(Task 1); 방해 금지 안내·대화 기록 [전체 삭제] 확인·쓰지 않는 옛 새 대화 카드 본문·표정·모션 창 10곳·부위 줄 프리팹 빈칸 안내(Task 4) |
| `Layout/TextFitRules.cs` (새)·`GUI/Widgets/TextHeightFit.cs` (새) | 글 높이 맞춤 — 순수 규칙(고정 높이를 풀어도 처음 높이가 바닥, 부모가 높이를 정하지 않을 때만 칸 스스로 맞춤, 늘여 담긴 글의 안쪽 여백)과 런타임(기동 때 한 번, `FitTexts`의 글마다 칸을 찾아 맞춘다 — 씬 무변경)(Task 1) |
| `GUI/Bootstrap/UiRuntimeBootstrap.cs` | 글 높이 맞춤 설치(Task 1), 표정·모션 창 런타임 덧붙임 설치(Task 6), `-contextmenu` 설치(Task 7) |
| `Layout/TrayMenuModel.cs`·`GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs`·`Layout/StatusLightLabels.cs` | 트레이·우클릭 메뉴 새 이름(22항목 — 잠금·비밀번호 한 항목, `TrayMenuActions.OpenPassword` 없앰)과 배선, 상태등 "목소리: 꺼짐"(Task 2) |
| `OpenMascotAI_Server/Ui/web/js/client_screens.js`·`tabs/memory.js`·`tests/manager/test_web_ui_static.py` | 관리 패널이 가리키는 캐릭터 앱 화면 '대화 기록'을 예고 표 `NEXT_CLIENT_SCREENS`에서 `CLIENT_SCREENS`로 — 영어도 캐릭터 앱 번역 표와 맞추는 검사를 받는다(Task 2 — 스펙 §13, 같은 커밋) |
| `JarvisHost/JarvisHost.Tools.cs`·`Jarvis/JarvisMascotActions.cs`·`Jarvis/Tools/SelfTools.cs`·`Jarvis/Tools/SystemTools.cs`·`Settings/SettingsTabNames.cs` | 자비스 도구 결과의 화면 이름(대화 기록 창·캐릭터 보이기·목소리 끄기·탭 화면 이름·'소리·마이크' 탭), 숨은 탭을 열지 않은 결과는 실패 `not_done`(`NotDone`·`OutcomeOf`), 탭 화면 이름 표 `ScreenNames`와 화면 이름으로 찾기(Task 3) |
| `GUI/SettingsUi/JarvisTabController.cs`·`Server/Protocol/LogLiveView.cs`·`GUI/Guide/GuideViewer.Sections.cs` | 자비스 빈 실행 기록 "아직 없어요", 대화 기록 창 안내 해요체, 도움말 탭 내장 요약본 트레이 절(Task 3) |
| `GUI/SettingsUi/QuietCardsBinder.cs`·`Layout/LogDeletePrompt.cs`·`Server/Protocol/NewConversationRequest.cs` | 옛 베이커가 대조하는 상수를 글자 표의 새 글과 같게 — 방해 금지 안내(글자 표 상수를 부른다)·대화 기록 삭제 확인 셋 해요체·옛 새 대화 카드 본문(Task 4); 새 대화 시작 흐름 `Preflight`·`Send`(Task 4 — C5·C6 검토 후속 M8) |
| `GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs`·`GUI/Log/LogController.Sessions.cs` | 트레이 새 이름과 배선(Task 2); 트레이 '새 대화 시작'·대화 기록 창 "+ 새 대화"가 같은 흐름을 부른다(Task 4 — M8, 확인 없이 그대로) |
| `Characters/Ui/MappingNames.cs` (새)·`Characters/Ui/MappingWindowModel.cs` (새) | 표정·모션 창 표시 이름(자동 생성 이름표 33개·폴더·확장자 빼기·겹침 괄호·3D 표준 키 이름·출처 표시 줄 라벨)과 창 글·고급 카드 규칙(Task 5) |
| `Characters/Ui/CharacterUiModel.cs`·`Characters/Vrm/VrmSyntheticExpressions.cs` | 표정 고르기 목록 이름·3D 표준 키 한국어 이름·합성 표정 이름 "생각 중 (자동 생성)"·저장 실패 본문 + '▸ 자세히'·진단 끝줄 해요체(Task 5), 옛 출처 배지 `SourceBadge` 지움(Task 6) |
| `GUI/CharacterUi/CharacterCardController.cs`·`EmotionImageCardController.cs` | 저장 실패 알림을 본문 + '▸ 자세히'로(Task 5 — `ManifestSaveFailedMessage`를 부르던 곳) |
| `GUI/CharacterUi/CharacterMappingController.cs`·`.Motions.cs`·`.Expressions.cs`·`.AutoGenerate.cs` | 저장 실패 알림(Task 5); 표정·모션 창 런타임(Task 6) — 제목 옆 '바로 저장'·맨 위 한 줄·상태 줄, 고급 카드 둘(`SettingsViewFilter.ViewChanged`), 표시 이름·출처 표시·풍선·사용자 데이터 표지, 확인 카드 본문 색·버튼 차례·글이 없으면 펼치지 않고 캐릭터가 없어도 다시 채우면 접기(C5·C6 검토 후속 M2), 부위 줄 버튼 폭을 라벨에(영어 'Motions...'), 결과·실패 알림 글, 만들기·지우기 기술 기록은 진단으로 |
| `GUI/SettingsUi/SaveInstantlyBadges.cs`·`GUI/SettingsUi/DebugTabController.cs` | 창 제목 줄 '바로 저장' 배지 `AddToTitle`, 개발자 도구 '캐릭터' 카드 진단 줄(번역하지 않는 개발자 글 — '▸ 자세히' 표지)(Task 6) |
| `Settings/UiDebugArgs.cs`·`GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs`·`GUI/Widgets/ContextMenu.cs`·`Layout/UiTextDumpModel.cs`·`GUI/Localize/UiTextDump.cs` | 검사 인자 `-hangulbreak legacy\|modern`(씬을 읽기 전에 — 기동 때 지금 규칙 한 줄)·`-contextmenu`(우클릭 메뉴를 띄워 찍고 닫기), 글 쏟기의 넘친 글(`overflow` — TMP 넘침·말줄임)(Task 7) |
| `Assets/Tests/EditMode/…` | 고친 `UiText/GuideSummaryTextTests`(본문 글만 — 도우미 `Literals`)·`Layout/SettingsFooterModelTests`·`Settings/ConfirmTextTests`·`Settings/UiDebugArgsTests`·`Settings/CharacterViewSnapshotTests`(주석)(Task 0); 새 `Layout/TextFitRulesTests`·`Settings/HangulLineBreakTests`, 고친 `Settings/SettingsLayoutSpecTests`(Task 1); 고친 `Layout/TrayMenuModelTests`·`Layout/StatusLightLabelsTests`·`UiText/PureUiTextDumpTests`(Task 2); 고친 `Jarvis/JarvisMascotActionsTests`·`Jarvis/AudioDeviceMatchTests`·`Settings/SettingsTabNamesTests`·`Server/LogLiveViewTests`·`UiText/GuideSummaryTextTests`·`UiText/PureUiTextDumpTests`(Task 3); 고친 `Settings/SettingsLayoutSpecTests`·`Layout/LogDeletePromptTests`·`Server/NewConversationRequestTests`·`UiText/SceneTextSourcesTests`(Task 4); 새 `Characters/MappingNamesTests`·`Characters/MappingWindowModelTests`, 고친 `Characters/CharacterUiModelTests`(Task 5·6), 부위 카드의 영어 낱말(`MappingWindowModelTests` — Task 6, M7); 고친 `Settings/UiDebugArgsTests`·`Layout/UiTextDumpModelTests`(Task 7) |
| `Assets/Scenes/MainScene.unity`·`Assets/Prefabs/UiObject/PartGroupRow.prefab` | 베이커(`SettingsLayoutBaker` → `SettingTabOrderBaker`)가 굽는다(손 편집 없음 — Task 1 씬, Task 4 씬과 프리팹) |
| `Assets/Resources/Localization/en.json`·`scripts/ui/client_copy_gate.json` | 도구가 고친다(Task 1~6 — 게이트는 Task 2~6의 `--prune`만) |

(경로의 `Settings/…`·`Server/…`·`Layout/…`·`GUI/…`·`Jarvis/…`·`JarvisHost/…`·`Characters/…`는 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/…` 아래, `Tests/…`는 `OpenMascotAI_Client/Assets/Tests/EditMode/…` 아래. 새 `.cs`마다 `.meta`가 함께 있다.)

---

### 준비: 스크래치 Unity 사본·도우미·기준선과 '전' 세트(모든 화면 — 한글 줄바꿈 옛 규칙)

Unity 검사는 실제 프로젝트가 아니라 스크래치 사본에서 돌린다(작업 환경). 사본은 한 번 만들고, 검사 때마다 실제 저장소의 `Assets`·`Packages`·`ProjectSettings`를 사본에 맞춘 뒤(`/MIR` — 바뀐 파일만 복사) Unity를 배치로 한 번 돌린다. 스크래치패드 경로가 길어 Unity·IL2CPP가 260자를 넘을 수 있으므로 `%TEMP%\omac8`(사본)·`%TEMP%\omac8b`(빌드) 정션으로 짧게 부른다. 확인 도구는 C5·C6의 셋(`c5c6unity.ps1`·`c5c6run.py`·`c5c6check.py` — C5·C6 계획 준비 Step 2의 블록)을 그대로 쓰고 이름·정션·제품 이름·프리팹 경로·지켜볼 로그 줄만 바꿨으며, `c7c8check.py`에는 글 쏟기의 넘친 글(Task 7이 더한다) 보기를 더했다. 이 계획의 Task 1은 **모든 화면의 한글 줄바꿈**을 바꾸므로 '전' 세트는 손댄 탭만이 아니라 **설정 창 11탭 모두(기본·고급 — 키운 창, 긴 탭은 가운데·맨 아래까지)·대화 기록 창·표정·모션 창·시작 화면·캐릭터 실패 알림·확인 카드 아홉**을 한국어로 남기고, 이 계획이 글을 바꾸는 화면(일반·그래픽·자비스·도움말 탭, 표정·모션 창, 대화 기록 창)은 영어도 남긴다. Task 8이 같은 자리의 '후'와 나란히 본다.

**Files:** 저장소 변경 없음(스크래치만).

- [ ] **Step 1: 스크래치 폴더와 정션**

`<스크래치>`는 이 세션의 스크래치패드 폴더다(시스템 안내의 Scratchpad directory). PowerShell:

```powershell
$S = "<스크래치>\c7c8unity"; $SB = "<스크래치>\c7c8build"
New-Item -ItemType Directory -Force $S, $SB | Out-Null
if (-not (Test-Path "$env:TEMP\omac8")) { cmd /c mklink /J "$env:TEMP\omac8" "$S" }
if (-not (Test-Path "$env:TEMP\omac8b")) { cmd /c mklink /J "$env:TEMP\omac8b" "$SB" }
Get-Item "$env:TEMP\omac8", "$env:TEMP\omac8b" | Select-Object FullName, LinkType, Target
```

Expected: 둘 다 `LinkType`이 `Junction`이고 `Target`이 `<스크래치>\c7c8unity`·`<스크래치>\c7c8build`. (이미 다른 곳을 가리키면 `cmd /c rmdir "%TEMP%\omac8"`로 정션만 지우고 다시 만든다.)

- [ ] **Step 2: 도우미 스크립트와 확인 도구**

`<스크래치>\c7c8unity\c7c8unity.ps1`을 아래 내용으로 만든다(Write 도구 — 저장소 밖이라 커밋하지 않는다). C5·C6 도우미와 같은 꼴(사본 맞추기·Unity 한 번(CPU 제한, 자식 프로세스까지)·결과 XML·컴파일 오류·베이크 로그·바뀐 파일 보기·베이크한 파일 하나 옮기기·멱등 보기)이고 정션 `omac8`·제품 이름 `OpenMascotAI C7C8 Check`·프리팹 `$Prefab`(부위 줄 프리팹 — Task 4)만 다르다.

```powershell
# c7c8unity.ps1 — 캐릭터 앱 C7·C8 계획의 Unity 검사 도우미(스크래치 전용 — C5·C6의 c5c6unity.ps1과 같고 정션·제품 이름·프리팹·주석만 C7·C8). 쓰는 법: . "<스크래치>\c7c8unity\c7c8unity.ps1"
# 실제 저장소의 클라이언트를 스크래치 사본에 맞추고(Sync-Scratch), Unity를 배치로 한 번 돌리며(Invoke-ScratchUnity — CPU 제한: 논리 프로세서 4개·낮은 우선순위,
# 자식 프로세스까지), 결과 XML을 읽는다(Read-TestRun).
# C7·C8은 씬을 두 번 굽는다(Task 1 — 이방성 줄 이름, Task 4 — 방해 금지 안내·대화 기록 지우기 확인·옛 새 대화 카드·표정·모션 창 글과 부위 줄 프리팹 빈칸 안내):
# 사본에서 SettingsLayoutBaker.Bake → SettingTabOrderBaker.Bake를 돌리고, 바뀐 파일을 보고(Show-BakeChanges) 씬(과 Task 4의 프리팹)만 실제 저장소로
# 옮긴 뒤(Copy-BakedFile) 다시 구워 같은지(Test-FileSame — 멱등) 본다.
$Repo   = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$Live   = "$Repo\OpenMascotAI_Client"
# %TEMP%는 8.3 짧은 이름(사용자 이름이 길면 "…~1" 꼴)일 수 있다 — Unity에 짧은 이름 경로를 주면 에디터의 Resources.Load가 null을 돌려
# GraphicsPresetDesignTests 등 9개가 실패한다(2026-10-16 확인). 그래서 긴 이름으로 바꾼 정션 경로를 Unity에 준다.
$Tmp    = (Get-Item $env:TEMP).FullName
$Proj   = "$Tmp\omac8\OpenMascotAI_Client"     # 정션 경로(긴 이름) — Unity에는 늘 이 경로를 준다
$Unity  = "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe"
$Scene  = "Assets\Scenes\MainScene.unity"
$Prefab = "Assets\Prefabs\UiObject\PartGroupRow.prefab"   # 표정·모션 창 부위 줄 프리팹 — Task 4의 베이크가 빈칸 안내를 바꾼다

function Sync-Scratch {
  foreach ($d in "Assets", "Packages", "ProjectSettings") {
    robocopy "$Live\$d" "$Proj\$d" /MIR /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy 실패($d): 종료 코드 $LASTEXITCODE" }
  }
  # ReleaseLayoutTests가 <프로젝트>\..\scripts\package-release.ps1을 읽는다 — 저장소와 같은 자리(사본 옆)에 둔다
  robocopy "$Repo\scripts" "$Tmp\omac8\scripts" package-release.ps1 /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
  if ($LASTEXITCODE -ge 8) { throw "robocopy 실패(scripts): 종료 코드 $LASTEXITCODE" }
  # 사본은 제품 이름을 따로 쓴다 — 같으면 사본의 Unity(EditMode의 TestResults.xml)와 확인용 빌드가 사용자 앱의 LocalLow 폴더(persistentDataPath)와
  # PlayerPrefs 레지스트리 키를 함께 쓴다. exe 이름·창 고르기·단일 인스턴스 뮤텍스는 제품 이름을 쓰지 않는다.
  $ps = "$Proj\ProjectSettings\ProjectSettings.asset"
  $t = [IO.File]::ReadAllText($ps)
  $u = $t -replace '(?m)^  productName: OpenMascotAI$', '  productName: OpenMascotAI C7C8 Check'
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
$f = "<스크래치>\c7c8unity\c7c8unity.ps1"
Set-Content -Path $f -Value (Get-Content -Raw -Encoding UTF8 $f) -Encoding UTF8 -NoNewline
. $f; Read-TestRun "$Proj\Logs\없음.xml"
```

Expected: `결과 XML 없음 — 컴파일 실패일 수 있다(로그의 error CS를 본다)`(글자가 깨지지 않는다).

확인 도구 둘도 지금 만든다(Write — 커밋하지 않는다, 이 준비와 Task 8·9가 쓴다). `<스크래치>\c7c8run.py` — 빌드 폴더 exe 옆에 확인용 `settings.json`(서버 주소 비움·포트 47545 — 아무도 듣지 않는 스크래치 포트, 자비스·파일 색인·업데이트 확인 끔, 칸 하나씩 `--set`)을 쓰고 인자를 주어 띄운 뒤 로그의 `shown rect=` 줄(`[DebugArgs]`·`[IntroDump]`)마다 그 사각형만 캡처하고(`--shots`), 기대한 줄 수를 보면 끈다. 로그에 있어야 할 글·없어야 할 글(`--log-has`·`--log-lacks`)과 투명 창(주 모니터의 거의 검은 비율 — 그림은 저장하지 않는다)도 본다. 화면을 누르거나 글을 치지 않는다:

```python
# c7c8run.py — 캐릭터 앱 C7·C8 실빌드 확인·'전'·'후' 캡처(스크래치 전용, 커밋하지 않는다 — C5·C6의 c5c6run.py와 같고 지켜볼 로그 줄만 C7·C8에 맞췄다:
# 개발자 도구 탭·글 높이 맞춤). 투명 창 검사의 '메인 화면' 시점은 첫 [DebugArgs] shown 줄(-contextmenu·-mappingwindow만 쓰는 실행도 검사를 받는다).
# 스크래치 빌드 폴더의 exe 옆에 확인용 settings.json을 쓰고(서버 주소 비움·포트 47545(스크래치 포트 — 사용자의 서버 3545가 아니다)·자비스·업데이트 확인 끔,
# '고급 설정 보기' 저장값은 --advanced, 칸 하나씩 --set — 사용자 설정은 건드리지 않는다), 인자를 주어 띄운 뒤 로그의
# "[DebugArgs] … shown rect=x0,y0,x1,y1" 줄마다 그 사각형만 캡처한다(--shots — 창 밖 바탕화면은 찍지 않는다).
# 끝나는 조건: 기대한 "shown" 줄 수(--expect)를 다 보거나 --seconds가 지나면 프로세스를 끈다. 로그에 있어야 할 글(--log-has)·없어야 할 글(--log-lacks)을 보고,
# 마지막에 확인할 로그 줄을 요약한다(주소가 든 줄은 옮기지 않는다 — 요약은 표식 줄만).
# 투명 창 검사(늘 — 창 사각형 캡처로는 보이지 않는다): 띄우기 전과 메인 화면이 뜬 뒤(첫 "[DebugArgs] … shown" 줄) 주 모니터 전체를 잡아
# 거의 검은 픽셀의 비율(1/8로 줄여 채널 최댓값 < 12)을 재고, BLACK_RISE 이상 오르면 실패한다 — 투명 창이 깨지면(예: 플립 모델 스왑체인) 앱이 주 모니터를
# 검게 덮는다(2026-10-22 — 빌드 중 PC가 멈춰 비어 버린 boot.config). 화면 그림은 저장하지 않는다(사용자의 다른 창이 비친다 — 비율만 쓴다).
# 사용: python c7c8run.py <빌드 폴더> <출력 폴더> <이름> [--lang ko|en] [--advanced] [--set 경로=JSON값 …] [--expect N] [--seconds S] [--shots]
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

`<스크래치>\c7c8check.py` — 글 쏟기 파일의 자리별 수·표지 없는 줄·있어야 할/없어야 할 글(글 통째로 같은 것)·자리, 자리별로 있어야 할 글(`--where-has 자리=글` — 그 자리의 글 가운데 하나가 품으면 된다)과 없어야 할 글(`--where-lacks 자리=글` — 부분 일치, `--where-lacks-exact 자리=글` — 글 통째로: 빈 목록 표시 '—'처럼 다른 줄에도 드는 짧은 글), 금지어 위반과 `--zero 자리`(앞부분이 같은 자리의 금지어 위반이 0이어야 한다), 그리고 넘친 글(Task 7 뒤의 빌드만 적는다 — 이 준비의 '전' 빌드 글 쏟기에는 없다): 늘 목록을 보이고, `--no-overflow 자리`는 그 자리에 넘친 글이 없어야 하며, `--overflow-new 다른파일`은 이 파일에만 넘친 글(예: 현대 규칙 실행에만 넘친 글)이 있으면 실패한다:

```python
# c7c8check.py — 캐릭터 앱 C7·C8 글 쏟기 파일 확인(스크래치 전용, 커밋하지 않는다 — C5·C6의 c5c6check.py에 넘친 글 보기를 더했다).
# 글 쏟기(-uitextdump) 파일을 읽어 자리별 글 수, 단계 표지 없는 줄("unclassified"), 있어야 할 글·없어야 할 글, 있어야 할 자리·없어야 할 자리,
# 금지어 검사(scripts/ui/check_simple_view.py) 결과를 자리·규칙별로 센다. 실패(표지 없는 줄이 있거나, 있어야 할 글·자리가 없거나, 없어야 할 글·자리가
# 있거나, --zero 자리의 금지어 위반이 0이 아니면) 종료 코드 1. --where-has 자리=글 은 그 자리(예: settings/Menu)의 글 가운데 하나가 그 글을 품어야 한다
# (부분 일치). --where-lacks 자리=글 은 그 반대 — 그 자리의 어느 글도 그 글을 품지 않아야 한다. --where-lacks-exact 자리=글 은 그 자리에 글 통째로 같은 것이
# 없어야 한다(예: 빈 목록 표시 '—' — 부분 일치면 '앱 — …' 같은 줄까지 걸린다). --zero 자리 … 는 그 자리(앞부분 일치)의 금지어 위반이 0이어야 한다.
# 넘친 글(캐릭터 앱 C7·C8 — 글 쏟기의 "overflow": "경로 | 글", TMP 넘침·말줄임): 늘 자리별 수와 목록을 보이고, --no-overflow 자리 … 는 그 자리(앞부분 일치)에
# 넘친 글이 없어야 하며, --overflow-new 다른파일 은 이 파일에만 있는 넘친 글(같은 언어·자리·경로가 다른 파일에 없는 것 — 예: 현대 규칙 실행에만 넘친 글)을
# 보이고 하나라도 있으면 실패한다. --no-overflow-path 조각 … 는 경로에 그 조각이 든 넘친 글이 없어야 한다(예: DndHint — 영어 안내가 끝까지 보인다).
# 사용: python c7c8check.py <저장소 루트> <파일> [--present 글 …] [--absent 글 …] [--where 자리 …] [--no-where 자리 …] [--where-has 자리=글 …]
#                           [--where-lacks 자리=글 …] [--where-lacks-exact 자리=글 …] [--zero 자리 …] [--no-overflow 자리 …] [--no-overflow-path 조각 …] [--overflow-new 다른파일]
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
    p.add_argument("--no-overflow", nargs="*", default=[])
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
    ovf = overflow_items(items)
    print(f"넘친 글 {len(ovf)}개 —", dict(collections.Counter(w for _l, w, _p in ovf).most_common()))
    for (lang, where, path), text in sorted(ovf.items()):
        print(f"  넘침 {lang} {where} {path} — {text[:70]!r}")
    for z in a.no_overflow:
        hit = [k for k in ovf if k[1].startswith(z)]
        if hit:
            print(f"  {z}에 넘친 글이 있다: {len(hit)}개")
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
. "<스크래치>\c7c8unity\c7c8unity.ps1"
robocopy $Live $Proj /E /XD Temp Logs Builds Build obj .vs UserSettings /XF *.csproj *.sln *.log /NFL /NDL /NJH /NJS /NP /R:1 /W:1
Test-Path "$Proj\Assets\Scripts\OpenMascotAI\Settings\ConfirmText.cs", "$Proj\Assets\StreamingAssets\Vad\silero_vad.onnx"
Select-String -Path "$Proj\Assets\TextMesh Pro\Resources\TMP Settings.asset" -Pattern "m_UseModernHangulLineBreakingRules" | ForEach-Object { $_.Line }
```

Expected: `True`·`True`(둘째 — 말 시작·끝 감지 파일이 사본에도 있다: 확인용 빌드가 시작할 때 그 파일을 인터넷에서 내려받지 않는다. `False`면 실제 저장소에도 없는 것이니 멈추고 보고한다), 마지막 줄 `  m_UseModernHangulLineBreakingRules: 0`(지금은 옛 규칙 — Task 1이 바꾼다). robocopy의 종료 코드는 0~7이 성공이다(1 = 파일을 복사함 — 실행 도구가 "exit code 1"을 실패로 보여도 괜찮다).

- [ ] **Step 4: EditMode 기준선(스크래치 사본, 시작 커밋 그대로)**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c7c8_base.xml", "-logFile", "$Proj\Logs\c7c8_base.log")
Read-TestRun "$Proj\Logs\c7c8_base.xml"
Select-String -Path "$Proj\Logs\c7c8_base.log" -Pattern "Saving results to"
```

Expected: `Saving results to` 두 줄 — 테스트 러너가 늘 남기는 사본(`…\LocalLow\MelissaIndustry\OpenMascotAI C7C8 Check\TestResults.xml` — 끝이 `\OpenMascotAI\TestResults.xml`이면 사본의 제품 이름이 바뀌지 않은 것이니 멈추고 `Sync-Scratch`를 본다)과 `-testResults`의 `c7c8_base.xml`. `failed=1`이고 실패 줄은 `FAILED …OrtUnityEnvTest.GetOrtLibPathExists`(서드파티 기존) 하나. `total`을 이 계획의 기준선 `B`로 적어 둔다(C5·C6 계획 끝의 기대값 3587 — 그 뒤 C5·C6 검토 후속이 테스트를 더했으면 그만큼 크다). 실패가 `GraphicsPresetDesignTests`·`FrameLimitMigrationRulesTests`(9개)나 `ReleaseLayoutTests.PackageScript_*`(3개)로 더 나오면 사본 환경 문제다 — 앞의 것은 Unity에 8.3 짧은 이름 경로를 준 것(`$Proj`가 `~1` 꼴인지 본다), 뒤의 것은 `Sync-Scratch`가 `scripts\package-release.ps1`을 사본 옆에 두지 않은 것. 첫 실행은 사본의 가져오기·컴파일 때문에 오래 걸린다(시간 초과 40분, 넘으면 `-TimeoutMin 90`으로 한 번 더).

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

Expected: 마지막 줄은 이 계획의 시작 커밋 — 계획을 쓸 때는 `014fb9cd`(C5·C6 끝 `a09a69ee` 뒤 서버 테스트 한 커밋), 그 뒤의 커밋(예: C5·C6 검토 후속)에서 시작하면 그 커밋 — 을 `<시작 커밋>`으로 적어 둔다(Task 8 Step 2가 씬·프리팹·관리 패널의 바뀐 파일을 이 커밋과 견준다). 모두 통과 — 수를 `P passed, S skipped`로 적어 둔다(C5·C6 끝 `277 passed, 3 skipped` — playwright가 없는 환경이라 건너뜀이 있다; 이 계획은 이 수를 바꾸지 않는다); `report` `OK`(번역 표 캐릭터 앱 1028개·관리 패널 1702개); 정적 게이트 `위반 57건 · 기준치 50건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`(C5·C6 끝 — 관리 패널 쪽 일이 `scripts/ui/terms.json`을 바꿨거나 C5·C6 검토 후속이 글을 고쳤으면 수가 다를 수 있다: 그때는 그 수를 출발점으로 적고, 아래 Task의 '고쳐짐' 항목이 같은지만 본다); 관리 패널 정적 테스트 모두 통과(`N passed` — 수를 적어 둔다, C5·C6 끝 209). 그 앞 줄은 `i/lf … w/crlf …` 또는 `w/lf`다 — 어느 쪽이어도 된다(이 계획은 그 파일을 손으로 고치지 않는다). 관리 패널 테스트가 실패하면 그쪽 일이 끝나지 않은 것이니 이 계획을 시작하지 않는다.

- [ ] **Step 6: 시작 상태 Win64 빌드(스크래치 사본 → 스크래치 빌드 폴더)**

빌드 출력도 짧은 정션으로(IL2CPP 산출물 경로 260자). 확인용 빌드의 제품 이름은 `Sync-Scratch`가 사본에서만 `OpenMascotAI C7C8 Check`로 바꿔 둔다(exe 이름은 그대로 `OpenMascotAI.exe`).

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Select-String -Path "$Proj\ProjectSettings\ProjectSettings.asset" -Pattern "^  productName:"
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$Tmp\omac8b", "-logFile", "$Proj\Logs\c7c8_start_build.log") -TimeoutMin 60
Select-String -Path "$Proj\Logs\c7c8_start_build.log" -Pattern "\[PlayerBuild\]"
Show-CompileErrors "$Proj\Logs\c7c8_start_build.log"
Test-Path "<스크래치>\c7c8build\OpenMascotAI_Data\StreamingAssets\Vad\silero_vad.onnx"
Select-String -Path "<스크래치>\c7c8build\OpenMascotAI_Data\boot.config" -Pattern "^force-d3d11-bitblt-model" | ForEach-Object { $_.Line }
```

Expected: `productName: OpenMascotAI C7C8 Check`, `[PlayerBuild] Succeeded errors=0 …`, `error CS` 없음, `True`(빌드에 말 시작·끝 감지 파일이 들어 있다); 그 뒤 줄 `force-d3d11-bitblt-model=`(투명 창 전제 — 플립 모델이 아닌 비트블트 스왑체인. 없으면 확인용 빌드가 화면 전체를 검게 덮는다: 빌드 중 PC가 멈추면 `boot.config`가 크기만 남고 내용이 0이 될 수 있고, 증분 다시 빌드는 크기·시각이 같은 그 파일을 다시 쓰지 않는다 — 그때는 실빌드를 띄우지 말고 머리글의 'PC가 멈췄으면' 순서대로 사본을 지우고 빌드 폴더를 비운 뒤 이 Step을 처음부터 다시 한다). 빌드 폴더 `<스크래치>\c7c8build`에 `OpenMascotAI.exe`가 있다.

- [ ] **Step 7: 실빌드 준비 — 확인, 변수**

먼저 확인한다: ① 사용자의 캐릭터 앱이 켜져 있지 않아야 한다 — `Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Select-Object Id, Path`에 `c7c8build`가 아닌 경로가 보이면 멈추고 사용자에게 잠시 꺼 달라고 보고한다(사용자 앱을 대신 끄지 않는다). 다른 Unity(`Get-Process Unity`)가 돌고 있으면 끝날 때까지 기다린다. ② 스크래치 포트 47545·47990~47993을 다른 프로그램이 쓰지 않는다: `Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue`가 비어 있어야 한다(무엇이 있으면 멈추고 보고한다 — 그 프로그램을 끄지 않는다). 무인 확인은 아무것도 누르지 않는다(작업 환경). 앱은 바탕화면 위에 1~3분씩 뜬다(누르지 않는다). 실행은 한 번에 하나다 — `c7c8run.py`는 끝날 때 앱을 끈다. `c7c8run.py`는 매 실행 투명 창 검사 줄(`투명 창 검사: … — 통과`)을 찍고, 주 모니터의 거의 검은 비율이 +0.25 이상 오르면 그 실행을 실패로 한다 — 실패하면 그 빌드로 더 띄우지 말고 `boot.config`(Step 6)부터 본다. 매 실행의 첫 `shown`은 시작 화면 원인 화면(`[IntroDump] intro/…` — 서버 꺼짐. 이 줄은 검사 인자 `-uitextdump`가 있을 때만 찍힌다 — 그래서 이 계획의 실행은 모두 글 쏟기를 함께 하고, `--expect`는 이 줄을 센 수다)이고, 30초 뒤 메인 화면이 뜬 다음 검사 인자가 돈다. `-settingstab`의 항목은 탭 이름(캐릭터 = `Live2D`, 그래픽 = `Graphic`, 자비스 = `Jarvis`, 소리·마이크 = `Voice`, 서버 연결 = `Server`, 일반 = `Etc`, 잠금 = `Lock`, 업데이트 = `Update`, 도움말 = `Guide`, 정보 = `About`, 개발자 도구 = `Debug`) 뒤에 `m`(가운데로 스크롤)·`b`(맨 아래로)를 붙인 것이다. 글 쏟기의 자리 이름은 페이지 이름이다(캐릭터 = `settings/Menu`, 서버 연결 = `settings/Monitoring` — 옛 이름 그대로, 하단 줄·탭 목록·제목줄 = `settings/chrome`, 대화 기록 창 = `log`, 표정·모션 창 = `mapping`).

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $B = "<스크래치>\c7c8build"; $O = "<스크래치>\c7c8out"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$PP = @("-panelports", "47990-47993", "-guidebuiltin")
$W = "$O\before"
$TALL = 'windows=[{\"id\":\"Win_Setting\",\"hasSize\":true,\"w\":920,\"h\":2000},{\"id\":\"Win_Log\",\"hasSize\":true,\"w\":820,\"h\":2000},{\"id\":\"Win_CharMap\",\"hasSize\":true,\"w\":760,\"h\":2000}]'
$TB = @("-settingstab", "Live2D,Live2Db,Graphic,Jarvis,Jarvisb,Voice,Voiceb,Server,Etc,Etcm,Etcb,Lock,Update,Guide,Guidem,Guideb,About", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$TBA = @("-settingstab", "Live2D,Live2Db,Graphic,Graphicb,Jarvis,Jarvism,Jarvisb,Voice,Voiceb,Server,Serverb,Etc,Etcm,Etcb,Lock,Update,Guide,About,Debug,Debugb", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$TE = @("-settingstab", "Graphic,Jarvis,Jarvisb,Etc,Etcm,Etcb,Guide", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$LW = @("-logwindow", "-logwindowdelay", "10", "-logwindowsettle", "4")
$MW = @("-mappingwindow", "-mappingwindowdelay", "10", "-mappingwindowsettle", "4")
$CP = @("-confirmpreview", "reset,lock,reboot,voice,jarvis,language,mapdelete,mapgroup,logfail", "-confirmpreviewdelay", "10", "-confirmpreviewstep", "3")
$AL = @("-characteralert", "-characteralertdelay", "10")
```

`$TALL`은 확인용 `settings.json`에 설정 창·대화 기록 창·표정·모션 창의 크기(너비는 그대로·높이 2000)를 넣는다 — 앱이 열 때 화면 높이에 맞게 줄인다(위아래 여백 40px — 이 PC의 주 모니터 2560×1440이면 높이 1400, 기본 580·560·640). 작은따옴표 안의 `\"`는 Windows PowerShell 5.1이 파이썬에 큰따옴표를 넘기는 꼴이다(파이썬이 `windows=[{"id":"Win_Setting",…}]`을 받는다). 키운 창에서도 긴 탭(캐릭터·자비스·소리·마이크·일반·도움말과 고급의 그래픽·서버 연결·개발자 도구)은 가운데·맨 아래까지 따로 찍는다.

- [ ] **Step 8: 실빌드 '전' 세트 — 한국어 모든 화면(설정 창 11탭 기본·고급, 대화 기록 창, 표정·모션 창, 확인 카드 아홉, 실패 알림)**

확인용 설정은 서버 포트 47545(아무도 듣지 않는다)라 시작 화면이 원인 화면 '서버가 꺼져 있어요'를 보이다 30초 뒤 스스로 넘어가고(그 화면도 매 실행의 첫 그림 — 시작 화면의 '전'), 그 뒤 검사 인자가 돈다. 이 빌드에는 `-contextmenu`·`-hangulbreak`·넘친 글 표시가 없다(이 계획이 더한다) — 우클릭 메뉴의 '전'은 순수 글 내보내기의 옛 트레이 이름(정적 게이트 기준치)으로 대신하고, 잘림·넘침은 그림으로 견준다.

```powershell
& $PY "<스크래치>\c7c8run.py" $B $W b_ko --set $TALL --shots --expect 18 --seconds 240 -- -uitextdump "$W\b_ko.json" @PP @TB
& $PY "<스크래치>\c7c8run.py" $B $W ba_ko --set $TALL --shots --expect 21 --seconds 260 -- -uiview advanced -uitextdump "$W\ba_ko.json" @PP @TBA
& $PY "<스크래치>\c7c8run.py" $B $W bl_ko --set $TALL --shots --expect 2 --seconds 120 -- -uitextdump "$W\bl_ko.json" @PP @LW
& $PY "<스크래치>\c7c8run.py" $B $W bm_ko --set $TALL --shots --expect 2 --seconds 120 -- -uitextdump "$W\bm_ko.json" @PP @MW
& $PY "<스크래치>\c7c8run.py" $B $W bc_ko --shots --expect 10 --seconds 200 -- -uiview advanced -uitextdump "$W\bc_ko.json" @PP @CP
& $PY "<스크래치>\c7c8run.py" $B $W bal_ko --shots --expect 3 --seconds 150 -- -uitextdump "$W\bal_ko.json" @PP @AL
& $PY "<스크래치>\c7c8check.py" $R "$W\b_ko.json" --where settings/Menu settings/Graphic settings/Jarvis settings/Voice settings/Monitoring settings/Etc settings/Lock settings/Update settings/Guide settings/About
& $PY "<스크래치>\c7c8check.py" $R "$W\ba_ko.json" --where settings/Menu settings/Graphic settings/Jarvis settings/Voice settings/Monitoring settings/Etc settings/Lock settings/Update settings/Guide settings/About settings/Debug
& $PY "<스크래치>\c7c8check.py" $R "$W\bl_ko.json" --where log
& $PY "<스크래치>\c7c8check.py" $R "$W\bm_ko.json" --where mapping --where-has "mapping=표정 슬롯" "mapping=파츠 그룹" "mapping=폴더 파일로 자동 배정"
```

Expected: 모든 실행의 `투명 창 검사` 줄이 `통과`(오름 +0.25 미만)이고, `b_ko`는 `shown 18개`(시작 화면 1 + 설정 창 17), `ba_ko`는 `shown 21개`(시작 화면 1 + 20 — 고급 보기라 개발자 도구 탭도 연다), `bl_ko`·`bm_ko`는 `shown 2개`(시작 화면 + 창), `bc_ko`는 `shown 10개`(시작 화면 + 확인 카드 아홉), `bal_ko`는 `shown 3개`(시작 화면 + 접힌 알림 + 펼친 알림), 모든 실행 `Exception 줄 0개`, c7c8check 넷 모두 종료 코드 0(표지 없는 줄 0, 표정·모션 창의 옛 글 셋이 지금 화면에 있다). 금지어 위반은 기준이라 실패로 세지 않는다 — 자리별 수(c7c8check의 `자리별:`·`규칙별:` 줄)를 보고에 적는다(Task 9의 표 '전' 칸 — 표정·모션 창 `mapping`은 0이 아니다: '표정 슬롯'·파일 이름 '…exp3.json'·'[자동 생성] oma_…motion3.json' 등 — C8이 고친다). `<스크래치>\c7c8out\before\`의 그림(`b_ko_02_settingstab_Live2D.png` 꼴 — 창 사각형만)은 Task 9에서 '후'와 나란히 본다. **같은 그림을 Task 8이 한글 줄바꿈 옛 규칙(`-hangulbreak legacy`)으로도 다시 찍는다** — '전'(이 빌드 — 옛 규칙·옛 글)과 '후'(새 규칙·새 글) 사이에는 글과 규칙이 함께 바뀌므로, 규칙만의 차이는 Task 8의 옛·새 규칙 대조(같은 빌드)로 가른다.

- [ ] **Step 9: 실빌드 '전' 세트 — 영어(글을 바꾸는 화면: 그래픽·자비스·일반·도움말 탭, 대화 기록 창, 표정·모션 창, 실패 알림)**

영어 화면의 지금 모습 — 일반 탭 방해 금지·단축키 안내가 칸에 갇혀 말줄임('…')으로 잘린 것(단축키 안내는 한국어 '전'(Step 8)도 첫 줄 끝에서 잘린다; 알림 거르기·감정 이미지 안내는 고급 보기 줄이라 이 기본 보기 실행에 없다), 표정·모션 창의 영어 버튼·안내, 대화 기록 창 제목:

```powershell
& $PY "<스크래치>\c7c8run.py" $B $W be_en --set $TALL --shots --expect 8 --seconds 200 -- -uilang en -uitextdump "$W\be_en.json" @PP @TE
& $PY "<스크래치>\c7c8run.py" $B $W bl_en --set $TALL --shots --expect 2 --seconds 120 -- -uilang en -uitextdump "$W\bl_en.json" @PP @LW
& $PY "<스크래치>\c7c8run.py" $B $W bm_en --set $TALL --shots --expect 2 --seconds 120 -- -uilang en -uitextdump "$W\bm_en.json" @PP @MW
& $PY "<스크래치>\c7c8run.py" $B $W bal_en --shots --expect 3 --seconds 150 -- -uilang en -uitextdump "$W\bal_en.json" @PP @AL
& $PY "<스크래치>\c7c8check.py" $R "$W\be_en.json" --where settings/Graphic settings/Jarvis settings/Etc settings/Guide
& $PY "<스크래치>\c7c8check.py" $R "$W\bm_en.json" --where mapping
```

Expected: 모든 실행의 `투명 창 검사` `통과`, `be_en`은 `shown 8개`(시작 화면 + 7), 나머지는 위와 같은 수, `Exception 줄 0개`, c7c8check 둘 모두 종료 코드 0. 금지어 수는 보고에 적는다. 그림 `be_en_06_settingstab_Etcm.png`·`be_en_07_settingstab_Etcb.png`에서 방해 금지·단축키 안내의 끝이 '…'로 잘렸는지 적어 둔다(확인할 때 둘 다 잘렸다 — 'Separate program…'·'Backspace o…')(Task 8·9가 '후'에서 끝까지 보이는지 본다).

- [ ] **Step 10: 정리**

스크래치 빌드만 끈다(경로로 골라 사용자 앱을 끄지 않게):

```powershell
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c7c8build*" } | Stop-Process
Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue
```

Expected: 마지막 줄이 비어 있다. 빌드 폴더의 확인용 `settings.json`은 Task 9 끝에 지운다.

---

### Task 0: C5·C6 검토 후속 — 도움말 요약본 테스트는 본문 글만(I1), 펼친 인라인 확인 카드가 창 닫기를 넘어 남던 것(I2), 언어 다시 시작 규칙 하나(M3), 옛 주석 넷(M4)

C5·C6 검토(조정자가 코드에서 확인)가 넘긴 넷을 이 계획의 첫 커밋으로 고친다 — 뒤 Task의 '바꾸기 전'은 이 Task가 끝난 글 기준이다(Task 3·7이 같은 파일 다섯을 다시 고친다).
- **I1(중요)** — `Tests/EditMode/UiText/GuideSummaryTextTests`가 `GUI/Guide/GuideViewer.Sections.cs`를 통째로 글로 읽어, 머리 주석(약 25·28~32줄)에 이미 있는 '바로 저장'·[확인]·[취소] 때문에 본문을 되돌려도 `Contains`가 초록이었다. 주석(`//`·`///`·`/* */`)을 빼고 글자열 리터럴만 모으는 도우미(`Literals` — 정적 게이트 `scripts/ui/check_client_copy.py`의 `joined_literals`와 같은 생각: '+'로만 이어진 이웃 리터럴은 하나로)로 본다. 도우미 자체의 약속(주석의 글은 빠진다)을 테스트로 묶고, Step 5에서 사본의 요약본 본문만 되돌려 테스트가 빨개지는 것(물리는 것)을 본다. Task 3의 트레이 절 테스트도 같은 도우미를 쓴다.
- **I2(중요)** — '설정 초기화'처럼 펼친 인라인 확인 카드가 Esc·✕로 창을 닫아도 남아, 다시 열면 카드가 펼쳐진 채 하단 [확인]·[취소]가 숨어 있었다(재현: '설정 초기화' 펼침 → Esc 또는 ✕ → 다시 열기). 까닭: `GUI/SettingsUi/SettingsSaveStatusView`의 `AllowClose`·`OnOpened`·`OnClosed`는 모달 카드(`HideAlert`)만 접고, `GUI/Widgets/InlineConfirmCard`는 카드를 적어 두기만(`s_tracked`) 하며 `AnyOpen()`은 `activeInHierarchy`를 본다. 고침: (a) `InlineConfirmCard.Tracked`(읽기 전용 — 파괴된 것은 뺀다); (b) `OnOpened`가 적어 둔 카드를 모두 `SettingLevelTag.SetContext(go, false)`로 접는다(그냥 `SetActive(false)`면 단계 표지가 있는 카드가 보기를 '고급'으로 바꿀 때 되살아난다); (c) `AllowClose(fromEscape: true)` — 인라인 카드가 펼쳐져 있으면 그것만 접고 false(첫 Esc는 카드, 다음 Esc가 창 — 판정은 순수 `Layout/SettingsFooterModel.CloseStep`), ✕는 지금처럼(다시 열 때 (b)가 접는다); (d) `VoiceTabController.SetButtons(enroll, delete, calibrate)` — `!delete`면 등록 지우기 확인 카드를 접는다(등록을 시작할 때도); (e) 자비스 '다시 묻지 않기' 허용 모두 지우기 카드 — 목록을 다시 칠할 때 수가 펼칠 때와 다르거나 0이면 접는다(순수 `Settings/ConfirmText.AllowClearStale`). 실빌드 확인은 새 미리보기 이름 `-confirmpreview resetclose`(Task 8) — '설정 초기화' 카드를 펼치고 창의 Esc 길(`WindowChrome.RequestClose(true)` — `EscapeKeyRouter`와 같은 길)을 부른 뒤, 다시 펼쳐 ✕ 길로 닫고 다시 열어 카드·창·하단 줄 상태를 로그로 남긴다(아무것도 누르지 않는다 — 카드의 [초기화]는 누르지 않는다).
- **M3** — `SettingController.CommitAndClose`의 다시 시작 판정(`prevLanguage != null && committedLanguage != prevLanguage`)을 [확인] 앞의 질문과 같은 `SettingsFooterModel.NeedsLanguageRestartConfirm(prevLanguage, committedLanguage)` 하나로. 동작 차이 하나: 저장된 언어가 비면(null) 이제 다시 시작하지 않는다(전에는 다시 시작했다 — 묻지 않은 다시 시작이 남지 않게 질문과 맞췄다; 주석에 적는다).
- **M4** — 옛 서버 탭 잠금·옛 하단 줄 글('저장 안 된 변경')을 말하던 주석 넷: `SettingController.cs`(창 열 때 하단 줄)·`SettingController.Tabs.cs`(`TabInteractable`)·`Settings/CharacterViewSnapshot.cs`(`Differs`)·`Tests/EditMode/Settings/CharacterViewSnapshotTests.cs`.

**Files:**
- Modify: `…/GUI/Widgets/InlineConfirmCard.cs`, `…/GUI/SettingsUi/SettingsSaveStatusView.cs`, `…/Layout/SettingsFooterModel.cs`, `…/GUI/SettingsUi/VoiceTabController.Status.cs`, `…/GUI/SettingsUi/JarvisTabController.cs`, `…/Settings/ConfirmText.cs`, `…/Settings/UiDebugArgs.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs`, `…/GUI/SettingsUi/SettingController.cs`, `…/GUI/SettingsUi/SettingController.Tabs.cs`, `…/Settings/CharacterViewSnapshot.cs`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/GuideSummaryTextTests.cs`, `…/Layout/SettingsFooterModelTests.cs`, `…/Settings/ConfirmTextTests.cs`, `…/Settings/UiDebugArgsTests.cs`, `…/Settings/CharacterViewSnapshotTests.cs`(주석만)

- [ ] **Step 1: 실패하는 테스트 작성**

요약본 테스트 — 본문 글(리터럴)만 보는 도우미와 그 약속:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/GuideSummaryTextTests.cs` — `Summary_NamesTheSaveModel_LikeTheScreen` 근처:

바꾸기 전:
```csharp
        [Test]
        public void Summary_NamesTheSaveModel_LikeTheScreen()
        {
            var text = SummarySource();
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 요약본의 본문 글 — 소스의 글자열 리터럴만(Literals). 머리 주석에 '바로 저장'·[확인]·[취소]가 있어 파일 전체를 보면 본문을 되돌려도 초록이었다(C5·C6 검토 후속 I1).
        /// </summary>
        static string SummaryText() => Literals(SummarySource());

        /// <summary>
        /// C# 소스의 글자열 리터럴을 줄바꿈으로 잇는다 — 주석(//·///·/* */)과 문자 리터럴('x')은 건너뛰고, 일반 "…"은 이스케이프(\n·\t·\"·\\)를 풀고, verbatim @"…"은 ""를
        /// 따옴표로 읽는다(보간 $"…"은 일반 글처럼). '+'로만 이어진 이웃 리터럴은 하나로 잇는다(여러 줄로 나눈 본문 — 정적 게이트 scripts/ui/check_client_copy.py의
        /// joined_literals와 같은 생각).
        /// </summary>
        static string Literals(string src)
        {
            var parts = new System.Collections.Generic.List<string>();
            int lastEnd = -1;   // 앞 리터럴의 닫는 따옴표 뒤
            int i = 0;
            while (i < src.Length)
            {
                char c = src[i];
                char next = i + 1 < src.Length ? src[i + 1] : '\0';
                if (c == '/' && next == '/')
                {
                    int nl = src.IndexOf('\n', i);
                    i = nl < 0 ? src.Length : nl;
                    continue;
                }
                if (c == '/' && next == '*')
                {
                    int end = src.IndexOf("*/", i + 2, System.StringComparison.Ordinal);
                    i = end < 0 ? src.Length : end + 2;
                    continue;
                }
                if (c == '\'')
                {
                    i += next == '\\' ? 4 : 3;   // 'x' · '\x'
                    continue;
                }
                bool verbatim = c == '@' && next == '"';
                if (c != '"' && !verbatim)
                {
                    i++;
                    continue;
                }
                int start = i;
                i += verbatim ? 2 : 1;
                var lit = new System.Text.StringBuilder();
                while (i < src.Length)
                {
                    char d = src[i];
                    if (d == '"')
                    {
                        if (verbatim && i + 1 < src.Length && src[i + 1] == '"') { lit.Append('"'); i += 2; continue; }
                        i++;
                        break;
                    }
                    if (!verbatim && d == '\\' && i + 1 < src.Length)
                    {
                        char e = src[i + 1];
                        lit.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e);
                        i += 2;
                        continue;
                    }
                    lit.Append(d);
                    i++;
                }
                bool joined = parts.Count > 0 && lastEnd >= 0 && src.Substring(lastEnd, start - lastEnd).Trim() == "+";
                if (joined) parts[parts.Count - 1] += lit.ToString();
                else parts.Add(lit.ToString());
                lastEnd = i;
            }
            return string.Join("\n", parts);
        }

        [Test]
        public void Literals_ReadOnlyTheBodyStrings()
        {
            // 도우미의 약속 — 주석의 글은 빠지고, '+'로 나눈 본문은 한 글로 이어진다(머리 주석으로는 아래 검사가 통과하지 않는다 — C5·C6 검토 후속 I1)
            const string src = @"// '바로 저장' [확인]
/// [취소]
/* [확인] 적용하세요 */
static readonly (string, string)[] S =
{
    (""제목"",
     ""앞 [확"" +
     ""인] 뒤 \""따옴표\"" \n둘째 줄""),
};
char q = '\'';
var v = @""그 """"말"""""";
";
            var text = Literals(src);
            Assert.That(text, Does.Not.Contain("바로 저장"), "주석(//)");
            Assert.That(text, Does.Not.Contain("[취소]"), "주석(///)");
            Assert.That(text, Does.Not.Contain("적용하세요"), "주석(/* */)");
            Assert.That(text, Does.Contain("앞 [확인] 뒤 \"따옴표\" \n둘째 줄"), "'+'로 나눈 본문은 하나로, 이스케이프는 푼다");
            Assert.That(text, Does.Contain("그 \"말\""), "verbatim");
            Assert.That(text.Split('\n')[0], Is.EqualTo("제목"));
        }

        [Test]
        public void Summary_NamesTheSaveModel_LikeTheScreen()
        {
            var text = SummaryText();   // 본문 글만 — 머리 주석의 '바로 저장'·[확인]·[취소]로는 통과하지 않는다(C5·C6 검토 후속 I1)
```

닫기 요청의 다음 걸음(Esc는 펼친 카드를 먼저 접는다):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/SettingsFooterModelTests.cs` — `CloseStep_EscapeFoldsTheModalFirst_ThenAnOpenConfirmCard` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        [Test]
        public void CloseStep_EscapeFoldsTheModalFirst_ThenAnOpenConfirmCard()
        {
            // 닫기 확인 카드가 떠 있으면 Esc는 그 카드를 접고(계속 편집) ✕는 그대로 둔다 — 인라인 확인 카드보다 먼저
            Assert.AreEqual(SettingsCloseStep.HideAlert, SettingsFooterModel.CloseStep(alertVisible: true, confirmOpen: true, fromEscape: true));
            Assert.AreEqual(SettingsCloseStep.KeepAlert, SettingsFooterModel.CloseStep(alertVisible: true, confirmOpen: false, fromEscape: false));
            // 펼친 인라인 확인 카드(설정 초기화 등)는 첫 Esc가 접고 창은 남는다 — 다음 Esc가 창을 닫는다(C5·C6 검토 후속 I2)
            Assert.AreEqual(SettingsCloseStep.FoldConfirm, SettingsFooterModel.CloseStep(alertVisible: false, confirmOpen: true, fromEscape: true));
        }

        [Test]
        public void CloseStep_CloseButtonOrNothingOpen_GoesOnToTheUnsavedCheck()
        {
            // ✕는 펼친 카드가 있어도 지금처럼 닫으러 간다(미저장 변경이면 묻는다) — 펼쳐 둔 카드는 창을 다시 열 때 접힌다(SettingsSaveStatusView.OnOpened)
            Assert.AreEqual(SettingsCloseStep.Continue, SettingsFooterModel.CloseStep(alertVisible: false, confirmOpen: true, fromEscape: false));
            Assert.AreEqual(SettingsCloseStep.Continue, SettingsFooterModel.CloseStep(alertVisible: false, confirmOpen: false, fromEscape: true));
            Assert.AreEqual(SettingsCloseStep.Continue, SettingsFooterModel.CloseStep(alertVisible: false, confirmOpen: false, fromEscape: false));
        }
    }
```

허용 모두 지우기 확인이 옛 수가 되는 때:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/ConfirmTextTests.cs` — `Texts_HaveNoOldNamesTechWordsOrFormalEndings` 근처:

바꾸기 전:
```csharp
        [Test]
        public void Texts_HaveNoOldNamesTechWordsOrFormalEndings()
```
바꾼 뒤:
```csharp
        [Test]
        public void AllowClearStale_WhenTheListEmptiedOrTheCountChanged()
        {
            // '다시 묻지 않기' 허용 모두 지우기 확인은 펼칠 때의 수를 말한다 — 그사이 목록이 바뀌면 접는다(C5·C6 검토 후속 I2)
            Assert.IsFalse(ConfirmText.AllowClearStale(3, 3));
            Assert.IsTrue(ConfirmText.AllowClearStale(3, 4), "새로 기억했다");
            Assert.IsTrue(ConfirmText.AllowClearStale(3, 2));
            Assert.IsTrue(ConfirmText.AllowClearStale(3, 0), "비었다");
            Assert.IsTrue(ConfirmText.AllowClearStale(0, 0), "빈 목록의 확인은 남기지 않는다");
        }

        [Test]
        public void Texts_HaveNoOldNamesTechWordsOrFormalEndings()
```

새 미리보기 이름:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs` — «Assert.That(UiDebugArgs.ConfirmPreviewNa»:

바꾸기 전:
```csharp
            Assert.That(UiDebugArgs.ConfirmPreviewNames, Is.EqualTo(new[] { "reset", "lock", "reboot", "voice", "jarvis", "language", "mapdelete", "mapgroup", "logfail" }));
```
바꾼 뒤:
```csharp
            Assert.That(UiDebugArgs.ConfirmPreviewNames, Is.EqualTo(new[] { "reset", "lock", "reboot", "voice", "jarvis", "language", "mapdelete", "mapgroup", "logfail", "resetclose" }));
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.UiText.Tests.GuideSummaryTextTests|OpenMascotAI.Layout.Tests.SettingsFooterModelTests|OpenMascotAI.Settings.Tests.ConfirmTextTests|OpenMascotAI.Settings.Tests.UiDebugArgsTests|OpenMascotAI.Settings.Tests.CharacterViewSnapshotTests", "-testResults", "$Proj\Logs\c7c8_t0_red.xml", "-logFile", "$Proj\Logs\c7c8_t0_red.log")
Read-TestRun "$Proj\Logs\c7c8_t0_red.xml"
Show-CompileErrors "$Proj\Logs\c7c8_t0_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0103`(`'SettingsCloseStep' 이름이 현재 컨텍스트에 없습니다.`)·`CS0117`(`'SettingsFooterModel'에는 'CloseStep'에 대한 정의가 포함되어 있지 않습니다.`·`'ConfirmText'에는 'AllowClearStale'…`). 첫 오류 묶음에서 멈추면 일부만 나온다 — 위 가운데 하나 이상이 나오고 다른 까닭의 오류가 없으면 된다.

- [ ] **Step 3: 구현**

순수 판정(닫기 걸음·허용 확인이 옛 수인가)과 미리보기 이름:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/SettingsFooterModel.cs` — «// 다시 시작해 먼저 묻는지(NeedsLanguageRestartCon»:

바꾸기 전:
```csharp
// 다시 시작해 먼저 묻는지(NeedsLanguageRestartConfirm, §9-2)도 여기서 정한다. GUI/SettingsUi/SettingsSaveStatusView·SettingController가 부른다.
```
바꾼 뒤:
```csharp
// 다시 시작해 먼저 묻는지(NeedsLanguageRestartConfirm, §9-2 — 커밋 뒤 다시 시작하는 판정도 이것 하나)와 ✕·Esc로 닫으려 할 때의 다음 걸음(CloseStep — Esc는 펼친 인라인
// 확인 카드를 먼저 접는다, C5·C6 검토 후속 I2)도 여기서 정한다. GUI/SettingsUi/SettingsSaveStatusView·SettingController가 부른다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/SettingsFooterModel.cs` — `SettingsFooterStatus` 근처:

바꾸기 전:
```csharp
    /// <summary>하단 상태 문구 종류 — 없음 / 저장하지 않은 변경이 있다.</summary>
    public enum SettingsFooterStatus { None, Unsaved }

    /// <summary>하단 줄 한 번의 판정 결과.</summary>
```
바꾼 뒤:
```csharp
    /// <summary>하단 상태 문구 종류 — 없음 / 저장하지 않은 변경이 있다.</summary>
    public enum SettingsFooterStatus { None, Unsaved }

    /// <summary>
    /// 설정창 닫기 요청(✕·Esc)의 다음 걸음(SettingsFooterModel.CloseStep) — Continue는 미저장 변경 확인으로 넘어간다(있으면 묻고, 없으면 닫는다).
    /// HideAlert = 떠 있는 닫기 확인·언어 바꾸기 카드를 접는다(계속 편집), KeepAlert = 그 카드를 그대로 둔다, FoldConfirm = 펼친 인라인 확인 카드만 접는다(창은 남는다).
    /// </summary>
    public enum SettingsCloseStep { Continue, HideAlert, KeepAlert, FoldConfirm }

    /// <summary>하단 줄 한 번의 판정 결과.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/SettingsFooterModel.cs` — `CloseStep` 근처:

바꾸기 전:
```csharp
            => committedLanguage != null && draftLanguage != null && !string.Equals(committedLanguage, draftLanguage, StringComparison.Ordinal);
    }
```
바꾼 뒤:
```csharp
            => committedLanguage != null && draftLanguage != null && !string.Equals(committedLanguage, draftLanguage, StringComparison.Ordinal);

        /// <summary>
        /// 닫기 요청(✕·Esc)의 다음 걸음 — 닫기 확인·언어 바꾸기 카드가 떠 있으면(alertVisible) Esc는 그 카드를 접고 ✕는 그대로 둔다. 인라인 확인 카드(설정 초기화·잠그기·
        /// 서버 다시 시작·내 목소리 등록 지우기·자비스 허용 모두 지우기)가 지금 탭에 펼쳐져 있으면(confirmOpen) Esc는 그 카드만 접는다 — 창은 남고 다음 Esc가 닫는다(C5·C6
        /// 검토 후속 I2). 그 밖(✕, 아무것도 떠 있지 않음)은 Continue — ✕는 펼친 카드가 있어도 지금처럼 닫으러 간다(펼쳐 둔 카드는 창을 다시 열 때 접는다).
        /// </summary>
        public static SettingsCloseStep CloseStep(bool alertVisible, bool confirmOpen, bool fromEscape)
        {
            if (alertVisible) return fromEscape ? SettingsCloseStep.HideAlert : SettingsCloseStep.KeepAlert;
            if (fromEscape && confirmOpen) return SettingsCloseStep.FoldConfirm;
            return SettingsCloseStep.Continue;
        }
    }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/ConfirmText.cs` — `AllowClearOk` 근처:

바꾸기 전:
```csharp
        /// <summary>확인 버튼(행 버튼과 같은 이름 — 빨강이 아니다).</summary>
        public static string AllowClearOk => Loc.T("모두 지우기");

        // ── 표정·모션 창 · 만든 표정·모션 지우기 ──
```
바꾼 뒤:
```csharp
        /// <summary>확인 버튼(행 버튼과 같은 이름 — 빨강이 아니다).</summary>
        public static string AllowClearOk => Loc.T("모두 지우기");
        /// <summary>
        /// 펼쳐 둔 '모두 지우기' 확인(AllowClear(shownCount))이 지금 목록(nowCount)과 맞지 않는가 — 비었거나 수가 달라졌으면 true. 그때 카드를 접는다(옛 수로 묻지 않게 —
        /// C5·C6 검토 후속 I2, GUI/SettingsUi/JarvisTabController가 목록을 다시 칠할 때 본다).
        /// </summary>
        public static bool AllowClearStale(int shownCount, int nowCount) => nowCount <= 0 || nowCount != shownCount;

        // ── 표정·모션 창 · 만든 표정·모션 지우기 ──
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — `ConfirmPreviewNames` 근처:

바꾸기 전:
```csharp
        /// 지우기·부위 삭제, 대화 기록 창 전체 삭제 실패 줄(캐릭터 앱 C5·C6). 부르는 쪽은 적힌 차례대로 보인다.
        /// </summary>
        public static readonly IReadOnlyList<string> ConfirmPreviewNames = new[] { "reset", "lock", "reboot", "voice", "jarvis", "language", "mapdelete", "mapgroup", "logfail" };
```
바꾼 뒤:
```csharp
        /// 지우기·부위 삭제, 대화 기록 창 전체 삭제 실패 줄(캐릭터 앱 C5·C6), '설정 초기화' 카드를 펼친 채 Esc·✕로 닫고 다시 열기(resetclose — C5·C6 검토 후속 I2:
        /// 첫 Esc는 카드만 접고, 다시 열면 카드가 접혀 있다). 부르는 쪽은 적힌 차례대로 보인다.
        /// </summary>
        public static readonly IReadOnlyList<string> ConfirmPreviewNames = new[] { "reset", "lock", "reboot", "voice", "jarvis", "language", "mapdelete", "mapgroup", "logfail", "resetclose" };
```

적어 둔 카드 읽기·하단 줄 표시기(Esc는 펼친 카드를 먼저, 창을 열 때 모두 접기):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/InlineConfirmCard.cs` — «// 하단 [확인]·[취소]를 숨기게 한다(AnyOpen — 카드에 [취»:

바꾸기 전:
```csharp
// 하단 [확인]·[취소]를 숨기게 한다(AnyOpen — 카드에 [취소]가 따로 있다, 스펙 2026-10-16 character-app-ui §9-1 ⑥⑩, 캐릭터 앱 C5).
```
바꾼 뒤:
```csharp
// 하단 [확인]·[취소]를 숨기게 한다(AnyOpen — 카드에 [취소]가 따로 있다, 스펙 2026-10-16 character-app-ui §9-1 ⑥⑩, 캐릭터 앱 C5). 창을 열 때·Esc 때는 하단 줄
// 표시기가 적어 둔 카드(Tracked)를 접는다(C5·C6 검토 후속 I2 — 펼친 채 창을 닫으면 다음에 열 때도 펼쳐져 하단 [확인]·[취소]가 숨은 채였다).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/InlineConfirmCard.cs` — `Tracked` 근처:

바꾸기 전:
```csharp
            return false;
        }
```
바꾼 뒤:
```csharp
            return false;
        }

        /// <summary>
        /// 적어 둔 확인 카드(파괴된 옛 카드는 뺀다)의 사본 — 하단 줄 표시기(GUI/SettingsUi/SettingsSaveStatusView)가 창을 열 때·Esc 때 펼쳐 둔 카드를 접는 데 쓴다
        /// (C5·C6 검토 후속 I2). 읽기 전용 — 적는 것은 Track뿐이다.
        /// </summary>
        public static IReadOnlyList<GameObject> Tracked
        {
            get
            {
                s_tracked.RemoveAll(c => c == null);
                return s_tracked.ToArray();
            }
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs` — «// 인라인 확인 카드가 펼쳐진 동안(GUI/Widgets/InlineC»:

바꾸기 전:
```csharp
// 인라인 확인 카드가 펼쳐진 동안(GUI/Widgets/InlineConfirmCard.AnyOpen — 카드에 [취소]가 따로 있다)은 확인·취소를 숨긴다(캐릭터 앱 C5, 스펙 2026-10-16
```
바꾼 뒤:
```csharp
// 인라인 확인 카드가 펼쳐진 동안(GUI/Widgets/InlineConfirmCard.AnyOpen — 카드에 [취소]가 따로 있다)은 확인·취소를 숨긴다 — Esc는 펼친 카드를 먼저 접고, 창을 열 때는
// 펼쳐 둔 카드를 모두 접는다(C5·C6 검토 후속 I2 — 펼친 채 닫으면 다시 열어도 하단 줄이 숨은 채였다)(캐릭터 앱 C5, 스펙 2026-10-16
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs` — `AllowClose` 근처:

바꾸기 전:
```csharp
        /// 닫아도 되는가(SettingController.ConfirmCloseAllowed). 카드가 떠 있으면 Esc는 카드를 접고(계속 편집) ✕는 그대로 둔다 — 둘 다 false.
        /// 미저장 변경이 있으면 카드를 띄우고 false, 없으면 true. 카드가 없는 씬이면 늘 true.
        /// </summary>
        public bool AllowClose(bool fromEscape)
        {
            if (_alert == null) return true;
            if (AlertVisible)
            {
                if (fromEscape) HideAlert();
                return false;
            }
            Refresh();
            if (!_dirty) return true;
            ShowAlert();
            return false;
        }

        /// <summary>창을 열었을 때 — 지난번 카드를 접고 하단 줄을 새로 그린다.</summary>
        public void OnOpened()
        {
            HideAlert();
            Refresh();
```
바꾼 뒤:
```csharp
        /// 닫아도 되는가(SettingController.ConfirmCloseAllowed) — 걸음은 Layout/SettingsFooterModel.CloseStep. 닫기 확인 카드가 떠 있으면 Esc는 카드를 접고(계속 편집)
        /// ✕는 그대로 둔다 — 둘 다 false. 인라인 확인 카드(설정 초기화 등)가 지금 탭에 펼쳐져 있으면 Esc는 그 카드만 접고 false(다음 Esc가 창을 닫는다 — C5·C6 검토 후속 I2),
        /// ✕는 그대로 닫으러 간다(펼쳐 둔 카드는 다시 열 때 접는다 — OnOpened). 미저장 변경이 있으면 카드를 띄우고 false, 없으면 true. 닫기 확인 카드가 없는 씬이면 묻지 않는다.
        /// </summary>
        public bool AllowClose(bool fromEscape)
        {
            switch (SettingsFooterModel.CloseStep(AlertVisible, InlineConfirmCard.AnyOpen(), fromEscape))
            {
                case SettingsCloseStep.HideAlert: HideAlert(); return false;
                case SettingsCloseStep.KeepAlert: return false;
                case SettingsCloseStep.FoldConfirm: FoldConfirmCards(onlyShown: true); Refresh(); return false;
            }
            if (_alert == null) return true;
            Refresh();
            if (!_dirty) return true;
            ShowAlert();
            return false;
        }

        /// <summary>
        /// 창을 열었을 때 — 지난번 카드(닫기 확인·언어 바꾸기)와 펼쳐 둔 인라인 확인 카드를 접고 하단 줄을 새로 그린다(C5·C6 검토 후속 I2 — 펼친 채 ✕로 닫으면 다음에 열 때도
        /// 펼쳐져 하단 [확인]·[취소]가 숨은 채였다).
        /// </summary>
        public void OnOpened()
        {
            HideAlert();
            FoldConfirmCards(onlyShown: false);
            Refresh();
        }

        /// <summary>
        /// 적어 둔 인라인 확인 카드(InlineConfirmCard.Tracked)를 접는다 — onlyShown이면 지금 화면에 펼쳐진 것만(Esc), 아니면 펼쳐 둔 것 모두(창을 열 때 — 다른 탭에 펼쳐 둔
        /// 카드도). 단계 표지가 있는 카드는 상황으로 접는다(SettingLevelTag.SetContext — 그냥 SetActive(false)면 보기를 '고급'으로 바꿀 때 기억해 둔 상황으로 되살아난다).
        /// </summary>
        void FoldConfirmCards(bool onlyShown)
        {
            foreach (var card in InlineConfirmCard.Tracked)
            {
                bool open = onlyShown ? card.activeInHierarchy : SettingLevelTag.IsContextVisible(card);
                if (open) SettingLevelTag.SetContext(card, false);
            }
```

지울 수 없게 되면 등록 지우기 확인을 접기, 허용 목록이 바뀌면 허용 모두 지우기 확인을 접기:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Status.cs` — «/// 위험색 — 꺼진 빨간 [지우기]가 눌릴 것처럼 보였다(UiThem»:

바꾸기 전:
```csharp
        /// 위험색 — 꺼진 빨간 [지우기]가 눌릴 것처럼 보였다(UiTheme.DangerLabel, C4b 검토 후속 M5).
```
바꾼 뒤:
```csharp
        /// 위험색 — 꺼진 빨간 [지우기]가 눌릴 것처럼 보였다(UiTheme.DangerLabel, C4b 검토 후속 M5). 지울 수 없게 되면 펼쳐 둔 확인 카드를 접는다(C5·C6 검토 후속 I2).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Status.cs` — «}»:

바꾸기 전:
```csharp
            }
            if (_calibrateBtn != null) _calibrateBtn.interactable = calibrate;
```
바꾼 뒤:
```csharp
            }
            // 지울 수 없게 되면(등록 중·지우는 중·등록 없음) 펼쳐 둔 확인 카드도 접는다 — 지금 상태와 맞지 않는 [등록 지우기]가 남지 않게(C5·C6 검토 후속 I2)
            if (!delete && _deleteConfirm != null) SettingLevelTag.SetContext(_deleteConfirm, false);
            if (_calibrateBtn != null) _calibrateBtn.interactable = calibrate;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «GameObject _allowConfirm;»:

바꾸기 전:
```csharp
        GameObject _allowConfirm;
        /// <summary>그 확인 카드 이름 — 하단 줄 규칙이 아는 꼴("…ConfirmCard").</summary>
```
바꾼 뒤:
```csharp
        GameObject _allowConfirm;
        int _allowConfirmCount;   // 확인 카드를 펼칠 때 적은 수 — 목록이 그 수와 달라지면 카드를 접는다(C5·C6 검토 후속 I2)
        /// <summary>그 확인 카드 이름 — 하단 줄 규칙이 아는 꼴("…ConfirmCard").</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «if (_allowConfirm == null) return null;»:

바꾸기 전:
```csharp
            if (_allowConfirm == null) return null;
            OpenMascotAI.GUI.Widgets.InlineConfirmCard.SetNotice(_allowConfirm, ConfirmText.AllowClear(count));
```
바꾼 뒤:
```csharp
            if (_allowConfirm == null) return null;
            _allowConfirmCount = count;
            OpenMascotAI.GUI.Widgets.InlineConfirmCard.SetNotice(_allowConfirm, ConfirmText.AllowClear(count));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — `PaintAllow` 근처:

바꾸기 전:
```csharp
        /// <summary>"다시 묻지 않기"로 기억한 (도구, 대상) 목록 — 건수와 앞 몇 개.</summary>
        void PaintAllow()
        {
            if (_allowNote == null) return;
            var all = _allow?.All;
```
바꾼 뒤:
```csharp
        /// <summary>
        /// "다시 묻지 않기"로 기억한 (도구, 대상) 목록 — 건수와 앞 몇 개. 펼쳐 둔 '모두 지우기' 확인의 수가 지금 목록과 다르면(그사이 새로 기억했거나 비었다) 그 카드를
        /// 접는다 — 옛 수로 지우게 묻지 않게(ConfirmText.AllowClearStale, C5·C6 검토 후속 I2 — 기록 구역의 고급 표지를 받으므로 상황으로 접는다).
        /// </summary>
        void PaintAllow()
        {
            var all = _allow?.All;
            if (_allowConfirm != null && SettingLevelTag.IsContextVisible(_allowConfirm) && ConfirmText.AllowClearStale(_allowConfirmCount, all != null ? all.Count : 0))
                SettingLevelTag.SetContext(_allowConfirm, false);
            if (_allowNote == null) return;
```

실빌드 확인 `-confirmpreview resetclose`(Task 8이 돈다 — 아무것도 누르지 않는다):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — «case "logfail": yield return gm.StartCor»:

바꾸기 전:
```csharp
                    case "logfail": yield return gm.StartCoroutine(PreviewLogFailure(gm, ctx, step)); break;
                    default: yield return gm.StartCoroutine(PreviewSettingsCard(gm, ctx, name, step)); break;
```
바꾼 뒤:
```csharp
                    case "logfail": yield return gm.StartCoroutine(PreviewLogFailure(gm, ctx, step)); break;
                    case "resetclose": yield return gm.StartCoroutine(PreviewResetClose(ctx, step)); break;   // C5·C6 검토 후속 I2
                    default: yield return gm.StartCoroutine(PreviewSettingsCard(gm, ctx, name, step)); break;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — `PreviewResetClose` 근처:

바꾸기 전:
```csharp
            view.HideAlert();
        }

        /// <summary>
```
바꾼 뒤:
```csharp
            view.HideAlert();
        }

        /// <summary>
        /// '설정 초기화' 확인 카드를 펼친 채 창을 닫는 두 길(C5·C6 검토 후속 I2) — 아무것도 누르지 않는다(카드의 [초기화]는 누르지 않는다).
        /// ① 일반 탭 맨 아래('설정 초기화' 카드 — 트레이 '설정 초기화…'와 같은 길)에서 확인 카드를 펼치고 창의 Esc 길(WindowChrome.RequestClose(true) — Widgets/EscapeKeyRouter와 같은 길)을 부른 뒤 카드·창·하단 줄 상태를 남긴다 — 첫 Esc는
        /// 카드만 접고 창은 남는다. ② 카드를 다시 펼치고 ✕ 길(RequestClose(false) — 펼친 채 닫는다)로 닫은 뒤 같은 자리로 다시 열어 같은 상태를 남긴다 — 다시 열면 카드는
        /// 접혀 있고 하단 줄이 보인다. 단계마다 창 사각형("resetclose-esc"·"resetclose-reopen")도 남긴다(그림).
        /// </summary>
        static IEnumerator PreviewResetClose(InstallContext ctx, float step)
        {
            var settingCtrl = ctx.SettingCtrl;
            var chrome = ctx.SettingRt.GetComponent<OpenMascotAI.GUI.Window.WindowChrome>();
            var card = ctx.SettingRt.Find(SettingsLayoutSpec.ConfirmCardSourcePath);
            if (chrome == null || card == null)
            { Debug.LogWarning("[DebugArgs] -confirmpreview resetclose — 창 크롬·'설정 초기화' 확인 카드 없음"); yield break; }
            bool opening = !settingCtrl.SettingsOpen;
            settingCtrl.OpenAtTabRevealing((int)UISettingEnums.TabsEnum.Etc, SettingsLayoutSpec.ResetCardId);   // 트레이 '설정 초기화…'와 같은 길 — 맨 아래 카드가 보이게
            yield return null; yield return null;
            if (opening) yield return new WaitForSecondsRealtime(Layout.UiTheme.WindowShowDuration + 0.25f);
            Widgets.InlineConfirmCard.Show(card.gameObject);
            yield return null; yield return null;
            settingCtrl.RefreshSaveStatus();
            Debug.Log("[DebugArgs] -confirmpreview resetclose 펼침 — " + CloseCheckState(settingCtrl, card.gameObject));
            chrome.RequestClose(true);   // Esc — 펼친 카드만 접고 창은 남는다
            yield return new WaitForSecondsRealtime(0.5f);
            settingCtrl.RefreshSaveStatus();
            Debug.Log("[DebugArgs] -confirmpreview resetclose Esc 뒤 — " + CloseCheckState(settingCtrl, card.gameObject));
            Debug.Log($"[DebugArgs] -confirmpreview resetclose-esc shown rect={ScreenRectOf(ctx.SettingRt)}");
            yield return new WaitForSecondsRealtime(step);
            Widgets.InlineConfirmCard.Show(card.gameObject);
            yield return null; yield return null;
            chrome.RequestClose(false);   // ✕ — 펼친 채 닫는다(닫을 때는 접지 않는다 — 다시 열 때 접는다)
            yield return new WaitForSecondsRealtime(Layout.UiTheme.WindowHideDuration + 0.5f);
            Debug.Log("[DebugArgs] -confirmpreview resetclose ✕ 뒤 — " + CloseCheckState(settingCtrl, card.gameObject));
            settingCtrl.OpenAtTabRevealing((int)UISettingEnums.TabsEnum.Etc, SettingsLayoutSpec.ResetCardId);   // 다시 열기 — 같은 자리(맨 아래 카드)를 보인다
            yield return null; yield return null;
            yield return new WaitForSecondsRealtime(Layout.UiTheme.WindowShowDuration + 0.25f);
            settingCtrl.RefreshSaveStatus();
            Debug.Log("[DebugArgs] -confirmpreview resetclose 다시 연 뒤 — " + CloseCheckState(settingCtrl, card.gameObject));
            Debug.Log($"[DebugArgs] -confirmpreview resetclose-reopen shown rect={ScreenRectOf(ctx.SettingRt)}");
            yield return new WaitForSecondsRealtime(step);
        }

        /// <summary>닫기 확인 로그 한 마디(로그용) — 카드 펼침·접힘 · 창 열림·닫힘 · 하단 줄(FooterState — 창이 닫혀 있으면 버튼 숨김).</summary>
        static string CloseCheckState(SettingController ctrl, GameObject card)
            => "카드 " + (card.activeSelf ? "펼침" : "접힘") + " · " + (ctrl.SettingsOpen ? "창 열림" : "창 닫힘") + " · 하단 줄 " + FooterState(ctrl);   // loc-ignore — 로그용

        /// <summary>
```

언어 다시 시작 규칙 하나(M3)와 옛 주석(M4):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.cs` — «// 하단 줄(확인 강조·저장 안 된 변경·서버 탭 잠금 이유)과 닫기 »:

바꾸기 전:
```csharp
            // 하단 줄(확인 강조·저장 안 된 변경·서버 탭 잠금 이유)과 닫기 확인 카드 초기화 — 지난번에 떠 있던 카드가 남지 않게(C3)
```
바꾼 뒤:
```csharp
            // 하단 줄(확인 강조·저장하지 않은 변경·저장할 것이 없는 탭의 버튼 숨김)과 닫기 확인 카드·펼쳐 둔 인라인 확인 카드 초기화 — 지난번에 떠 있던 카드가
            // 남지 않게(C3, C5·C6 검토 후속 I2·M4)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.cs` — «var committedLanguage = OpenMascotAI.Set»:

바꾸기 전:
```csharp
            var committedLanguage = OpenMascotAI.Settings.SettingsService.Current?.misc.uiLanguage;
            bool languageChanged = prevLanguage != null && committedLanguage != prevLanguage;
```
바꾼 뒤:
```csharp
            // 다시 시작 판정은 [확인] 앞의 질문(OnSettingsApply)과 같은 규칙 하나 — SettingsFooterModel.NeedsLanguageRestartConfirm(C5·C6 검토 후속 M3): 저장 전 언어와
            // 저장된 언어가 둘 다 있고 다를 때만. 저장된 언어가 비면(null) 다시 시작하지 않는다(전에는 다시 시작했다 — 묻지 않은 다시 시작이 남지 않게 질문과 맞췄다).
            var committedLanguage = OpenMascotAI.Settings.SettingsService.Current?.misc.uiLanguage;
            bool languageChanged = OpenMascotAI.Layout.SettingsFooterModel.NeedsLanguageRestartConfirm(prevLanguage, committedLanguage);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Tabs.cs` — «/// 하단 줄(확인·취소 표시·잠금 이유·미저장 표시)도 여기서 탭에 »:

바꾸기 전:
```csharp
        /// 하단 줄(확인·취소 표시·잠금 이유·미저장 표시)도 여기서 탭에 맞춘다(C3·C16).</summary>
```
바꾼 뒤:
```csharp
        /// 하단 줄(확인·취소 — 저장할 것이 없는 탭은 숨김·미저장 표시)도 여기서 탭에 맞춘다(C3·C16, 캐릭터 앱 C5).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/CharacterViewSnapshot.cs` — «/// 설정창의 "저장 안 된 변경"에 들어간다. 슬라이더를 원래 자리로»:

바꾸기 전:
```csharp
        /// 설정창의 "저장 안 된 변경"에 들어간다. 슬라이더를 원래 자리로 돌려놓았으면 false. 그사이 지운 캐릭터·null 설정은 건너뛴다.
```
바꾼 뒤:
```csharp
        /// 설정창 하단 줄의 "저장하지 않은 변경이 있어요"에 들어간다. 슬라이더를 원래 자리로 돌려놓았으면 false. 그사이 지운 캐릭터·null 설정은 건너뛴다.
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/CharacterViewSnapshotTests.cs` — «// ── 미저장 변경 판정(C3) — 3D 뷰는 Current에 바로 »:

바꾸기 전:
```csharp
        // ── 미저장 변경 판정(C3) — 3D 뷰는 Current에 바로 쓰지만 취소하면 되돌아간다. 원본과 달라졌으면 "저장 안 된 변경"이다.
```
바꾼 뒤:
```csharp
        // ── 미저장 변경 판정(C3) — 3D 뷰는 Current에 바로 쓰지만 취소하면 되돌아간다. 원본과 달라졌으면 하단 줄의 "저장하지 않은 변경이 있어요"다.
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.UiText.Tests.GuideSummaryTextTests|OpenMascotAI.Layout.Tests.SettingsFooterModelTests|OpenMascotAI.Settings.Tests.ConfirmTextTests|OpenMascotAI.Settings.Tests.UiDebugArgsTests|OpenMascotAI.Settings.Tests.CharacterViewSnapshotTests", "-testResults", "$Proj\Logs\c7c8_t0.xml", "-logFile", "$Proj\Logs\c7c8_t0.log")
Read-TestRun "$Proj\Logs\c7c8_t0.xml"
Show-CompileErrors "$Proj\Logs\c7c8_t0.log"
```

Expected: `total=43 passed=43 failed=0`(GuideSummaryText 2 + SettingsFooterModel 10 + ConfirmText 6 + UiDebugArgs 16 + CharacterViewSnapshot 9), `error CS` 없음(하단 줄 표시기·소리·마이크·자비스 탭·검사 인자까지 컴파일된다).

- [ ] **Step 5: 물리는지 확인(I1 — 스크래치 사본만)**

사본의 요약본에서 **본문 리터럴 줄만** 되돌린다 — 대괄호 버튼 이름과 '바로 저장'을 지운다(머리 주석은 그대로 둔다). 고친 테스트는 빨개져야 한다(옛 테스트는 주석 때문에 초록이었다). 실제 저장소는 건드리지 않는다 — 다음 `Sync-Scratch`가 사본을 되돌린다:

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
$f = "$Proj\Assets\Scripts\OpenMascotAI\GUI\Guide\GuideViewer.Sections.cs"
$mut = foreach ($ln in [IO.File]::ReadAllLines($f)) { $t = $ln.TrimStart(); if ($t.StartsWith('"') -or $t.StartsWith('("')) { $ln.Replace("[확인]", "확인").Replace("[취소]", "취소").Replace("'바로 저장'", "'즉시 저장'") } else { $ln } }
[IO.File]::WriteAllLines($f, $mut, (New-Object Text.UTF8Encoding $false))
Select-String -Path $f -Encoding UTF8 -Pattern "바로 저장" | Select-Object -First 2 | ForEach-Object { $_.Line.Trim() }
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.UiText.Tests.GuideSummaryTextTests", "-testResults", "$Proj\Logs\c7c8_t0_bite.xml", "-logFile", "$Proj\Logs\c7c8_t0_bite.log")
Read-TestRun "$Proj\Logs\c7c8_t0_bite.xml"
Sync-Scratch
(Get-FileHash $f).Hash -eq (Get-FileHash "$Live\Assets\Scripts\OpenMascotAI\GUI\Guide\GuideViewer.Sections.cs").Hash
```

Expected: `Select-String`은 주석 줄만 찍는다(머리 주석의 '바로 저장' — 본문에는 없다); `total=2 passed=1 failed=1`, `FAILED OpenMascotAI.UiText.Tests.GuideSummaryTextTests.Summary_NamesTheSaveModel_LikeTheScreen`(도우미 약속 테스트는 초록); 마지막 줄 `True`(사본이 실제 저장소의 글로 돌아왔다).

- [ ] **Step 6: 번역 표·게이트(바뀌지 않는다)**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: +0 −0 → 1028개`, `web: +0 −0 → 1702개`(새 글은 로그 줄뿐 — `Debug.Log` 안·`// loc-ignore`), `OK`, `위반 57건 · 기준치 50건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`(그대로).

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/InlineConfirmCard.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsSaveStatusView.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/SettingsFooterModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Status.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/ConfirmText.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Tabs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/CharacterViewSnapshot.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/GuideSummaryTextTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/SettingsFooterModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/ConfirmTextTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/CharacterViewSnapshotTests.cs
git status --short
git commit -m "fix(client): C5·C6 검토 후속 — 도움말 요약본 테스트가 머리 주석이 아니라 본문 글(글자열 리터럴 — 주석 빼고 '+'로 나눈 본문은 하나로, 정적 게이트 joined_literals와 같은 생각)만 본다(I1 — 본문을 되돌리면 빨개지는 것을 사본에서 확인), 펼친 인라인 확인 카드가 창 닫기를 넘어 남던 것(I2 — 첫 Esc는 펼친 카드만 접고 창은 남는다·창을 열 때 적어 둔 카드를 모두 상황으로 접는다: SettingsFooterModel.CloseStep·InlineConfirmCard.Tracked·SettingLevelTag.SetContext, 등록을 지울 수 없게 되면 내 목소리 등록 지우기 확인을 접고 허용 목록 수가 바뀌면 자비스 허용 모두 지우기 확인을 접는다 — ConfirmText.AllowClearStale, 실빌드 확인 -confirmpreview resetclose), 언어 다시 시작 판정은 질문과 같은 NeedsLanguageRestartConfirm 하나(M3 — 저장된 언어가 비면 다시 시작하지 않는다), 옛 서버 탭 잠금·옛 하단 줄 글을 말하던 주석 넷(M4)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---

### Task 1: 한글 줄바꿈 현대 규칙 — TMP 설정, 이방성 줄 이름 띄어쓰기(글자 표·베이크 1), 높이가 고정된 안내 칸 여덟의 글 높이 맞춤

사용자 결정(2026-10-22): TextMeshPro의 한글 줄바꿈을 현대 규칙으로 바꾼다. 옛 규칙(`m_UseModernHangulLineBreakingRules: 0`)은 한글을 CJK처럼 다뤄 **글자 사이 어디서나** 끊는다 — 좁은 칸에서 '비밀/번호'·'서버 연결을 기다리/는 중'처럼 낱말이 갈라졌다. 현대 규칙(`1`)은 영어처럼 **띄어쓰기에서만** 끊는다(TMP의 끊는 자리는 띄어쓰기·zero-width space·'-'·soft hyphen — `com.unity.ugui` 2.0 `TMP_Text`의 줄 나누기). 대신 띄어쓰기 없는 긴 덩어리는 한 낱말이 되어 줄이 하나 늘 수 있다. 계획을 쓰며 씬의 글 칸(RectTransform·LayoutElement)과 글꼴 크기·글꼴 너비(Galmuri11-Bold·DNFBitBitv2·GalmuriMono9)로 기본·고급 화면의 모든 글을 두 규칙으로 줄 나눔 흉내를 냈다(계획 검증 기록): ① 그래픽 탭 '비스듬한 면 선명하게(이방성 필터링)' — 괄호 앞이 붙어 '선명하게(이방성'이 한 낱말이 되어 200px 칸에서 두 줄 → 세 줄(50px 줄을 넘는다) → 괄호 앞을 띄운다(글자 표 `SettingsLayoutSpec.AnisotropicLabel`, 옛 글은 비교용 원문 `OldAnisotropicLabel` — 베이크 1); ② 높이가 고정된 안내 칸 여덟 — 일반 탭 알림 거르기·방해 금지·단축키 안내(카드의 줄 — `LayoutElement` 최소·선호 높이 고정; **영어는 지금도 말줄임 '…'으로 잘리고, 44px 칸의 단축키 안내는 한국어도 첫 줄 끝에서 잘린다**(C5·C6 실빌드 캡처) — C5·C6 검토가 짚은 방해 금지 안내의 영어 잘림과 같은 까닭이고 같은 방법으로 셋을 함께 고친다), 캐릭터 탭 감정 이미지 안내, 표정·모션 창의 모션 고르기 안내와 빈 목록 안내 셋(칸 안에 늘여 담긴 글 — 칸 높이 고정)은 줄이 늘면 잘린다 → 새 런타임 `GUI/Widgets/TextHeightFit`이 기동 때 한 번 그 칸들이 글을 따라 커지게 한다(처음 높이가 바닥 — 원래 들어가던 글은 그대로; 표 `SettingsLayoutSpec.FitTexts`, 순수 규칙 `Layout/TextFitRules`, 씬 무변경). C4cd의 '마이크·리얼톡을 지난번 상태로 켜기' 칸 넓히기(`LabelWidths` — 520px)는 그대로 둔다(새 규칙에서도 한 줄). 그 밖에 남는 잘림은 실빌드의 옛·새 규칙 대조(Task 7의 `-hangulbreak`·넘친 글 표시 → Task 8)가 찾는다 — 찾으면 이 Task의 방법(글자 표·베이크·`FitTexts`·런타임 배치)으로 고치는 커밋을 더하고, 새 규칙이 손해가 더 크면(고칠 곳이 계속 늘거나 고치면 다른 화면이 깨지는 등) 억지로 하지 않고 멈추고 보고한다.

TMP 설정 에셋은 씬·프리팹이 아니라 한 줄짜리 설정 값이라 Edit 도구로 고친다(베이커가 없다). 줄 이름은 글자 표 → 베이크로만 바꾼다.

**Files:**
- Modify: `OpenMascotAI_Client/Assets/TextMesh Pro/Resources/TMP Settings.asset`, `…/Settings/SettingsLayoutSpec.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.cs`, `OpenMascotAI_Client/Assets/Scenes/MainScene.unity`(베이크), `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구)
- Create: `…/Layout/TextFitRules.cs`(+`.meta`), `…/GUI/Widgets/TextHeightFit.cs`(+`.meta`)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TextFitRulesTests.cs`(새, +`.meta`), `…/Settings/HangulLineBreakTests.cs`(새, +`.meta`), `…/Settings/SettingsLayoutSpecTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TextFitRulesTests.cs` — 글 높이 맞춤의 순수 규칙:

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Layout/TextFitRulesTests.cs
// 글 높이 맞춤의 순수 규칙(Layout/TextFitRules, 캐릭터 앱 C7·C8 Task 1) — 고정 높이를 풀어도 처음 높이가 바닥이고, 부모가 높이를 정하지 않을 때만 칸 스스로
// 맞추며, 늘여 담긴 글의 안쪽 여백을 그대로 옮긴다.
// EN: Pure rules for the hint-box height fit — release keeps the old height as the floor, self-fit only when the parent does not
//     control child height, and the stretched text's inset carries over.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;

namespace OpenMascotAI.Layout.Tests
{
    public class TextFitRulesTests
    {
        [TestCase(66f, 66f, 66f)]    // 일반 탭 방해 금지 안내 — 최소·선호 66
        [TestCase(-1f, 44f, 44f)]    // 표정·모션 창 안내 칸 — 선호 44만(최소 없음)
        [TestCase(34f, -1f, 34f)]    // 이미 글을 따르는 칸 — 최소 그대로
        public void Release_KeepsTheOldHeightAsTheFloor(float min, float preferred, float floor)
        {
            var (newMin, newPreferred) = TextFitRules.Release(min, preferred);
            Assert.That(newMin, Is.EqualTo(floor), "처음 높이가 바닥 — 칸이 줄어들지 않는다");
            Assert.That(newPreferred, Is.EqualTo(-1f), "선호 높이는 글이 정한다");
        }

        [Test]
        public void SelfFitter_OnlyWhenTheParentDoesNotControlChildHeight()
        {
            Assert.That(TextFitRules.NeedsSelfFitter(parentControlsChildHeight: false), Is.True, "설정 창 카드(childControlHeight 꺼짐)");
            Assert.That(TextFitRules.NeedsSelfFitter(parentControlsChildHeight: true), Is.False, "표정·모션 창 카드(부모가 선호 높이를 읽는다)");
        }

        [Test]
        public void InsetOf_CarriesTheStretchedTextMargins()
        {
            // 칸 안 글 — 좌우 16px씩 들였다(sizeDelta.x -32, 가운데) · 위아래는 칸 그대로
            Assert.That(TextFitRules.InsetOf(16f, 0f, -16f, 0f), Is.EqualTo((16, 16, 0, 0)));
            Assert.That(TextFitRules.InsetOf(8f, 4f, -12f, -6f), Is.EqualTo((8, 12, 6, 4)));
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TextFitRulesTests.cs.meta`:

```
fileFormatVersion: 2
guid: 99b0ae7eba454442bff7655c9ee09845
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/HangulLineBreakTests.cs` — TMP 설정·이방성 줄 이름·글 높이 맞춤 표:

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/HangulLineBreakTests.cs
// 한글 줄바꿈 현대 규칙(캐릭터 앱 C7·C8 Task 1) — TextMeshPro 설정(Assets/TextMesh Pro/Resources/TMP Settings.asset)이 한글을 띄어쓰기에서만 끊게
// (m_UseModernHangulLineBreakingRules: 1 — 옛 규칙은 한글 글자 사이 어디서나 끊어 '비밀/번호'·'서버 연결을 기다리/는 중…'처럼 낱말이 갈라졌다) 되어 있고,
// 그 규칙에서 한 낱말이 되어 좁은 칸을 넘던 줄 이름이 띄어 쓰였으며(그래픽 탭 '비스듬한 면 선명하게 (이방성 필터링)'), 높이가 고정된 안내 칸의 글 높이 맞춤 표
// (SettingsLayoutSpec.FitTexts)가 안내 글 여덟 곳만 가리키는지 본다. 설정 파일은 YAML 글로 읽는다(이 테스트 어셈블리는 TextMeshPro를 참조하지 않는다).
// EN: Pins the modern Hangul line-breaking flag in TMP Settings, the spaced anisotropic label and the hint-box fit table.
// ──────────────────────────────────────────────────────────────────────────────
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace OpenMascotAI.Settings.Tests
{
    public class HangulLineBreakTests
    {
        [Test]
        public void TmpSettings_BreakHangulAtSpaces()
        {
            var yaml = File.ReadAllText(Path.Combine(Application.dataPath, "TextMesh Pro", "Resources", "TMP Settings.asset"));
            StringAssert.Contains("\n  m_UseModernHangulLineBreakingRules: 1", yaml.Replace("\r\n", "\n"),
                "한글을 띄어쓰기에서 끊는다(현대 규칙) — 0이면 한글 글자 사이 어디서나 끊는다");
        }

        [Test]
        public void AnisotropicLabel_BreaksBeforeTheParenthesis()
        {
            // 현대 규칙은 띄어쓰기에서만 끊는다 — '선명하게(이방성'이 한 낱말이면 200px 칸에서 세 줄이 된다(옛 규칙은 두 줄)
            Assert.That(SettingsLayoutSpec.AnisotropicLabel, Is.EqualTo("비스듬한 면 선명하게 (이방성 필터링)"));
            Assert.That(SettingsLayoutSpec.SceneTexts.Single(t => t.To == SettingsLayoutSpec.AnisotropicLabel).From,
                Is.EqualTo("비스듬한 면 선명하게(이방성 필터링)"), "옛 글자 = 캐릭터 앱 C4a가 구운 글(씬의 지금 글)");
        }

        [Test]
        public void FitTexts_AreTheEightHintTexts()
        {
            var fit = SettingsLayoutSpec.FitTexts;
            Assert.That(fit.Distinct().Count(), Is.EqualTo(fit.Count), "같은 글을 두 번 맞추지 않는다");
            Assert.That(fit.Count(p => p.StartsWith("SettingPanel/ContentArea/")), Is.EqualTo(4), "설정 창 — 일반 탭 안내 셋 + 감정 이미지 안내");
            Assert.That(fit.Count(p => p.StartsWith("CharacterMappingPanel/Body/Viewport/Content/")), Is.EqualTo(4), "표정·모션 창 — 모션 고르기 안내 + 빈 목록 안내 셋");
            Assert.That(fit, Has.Member("SettingPanel/ContentArea/Etc/Viewport/Content/DoNotDisturbCard/DndHint"), "영어 안내가 말줄임으로 잘리던 방해 금지 안내");
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/HangulLineBreakTests.cs.meta`:

```
fileFormatVersion: 2
guid: 12210dcb80974b94b12bac642496c0c9
```

베이크 뒤 씬에 옛 줄 이름이 남지 않는다:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — «"모니터 선택", "프리셋", "VSync", "프레임 제한", "안티앨»:

바꾸기 전:
```csharp
                "모니터 선택", "프리셋", "VSync", "프레임 제한", "안티앨리어싱", "이방성텍스쳐", "렌더링 품질",
                "VeryLow", "VeryHigh", "Custom", "None", "제거", "전부", "끄기", "켜기", "중간", "압축(BC3)", "축소 4096", "축소 2048",
```
바꾼 뒤:
```csharp
                "모니터 선택", "프리셋", "VSync", "프레임 제한", "안티앨리어싱", "이방성텍스쳐", "렌더링 품질",
                "비스듬한 면 선명하게(이방성 필터링)",   // 괄호 앞이 붙은 C4a 글 — 한글 줄바꿈 현대 규칙에서 세 줄로 넘쳐 띄어 썼다(캐릭터 앱 C7·C8 Task 1)
                "VeryLow", "VeryHigh", "Custom", "None", "제거", "전부", "끄기", "켜기", "중간", "압축(BC3)", "축소 4096", "축소 2048",
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Layout.Tests.TextFitRulesTests|OpenMascotAI.Settings.Tests.HangulLineBreakTests", "-testResults", "$Proj\Logs\c7c8_t1_red.xml", "-logFile", "$Proj\Logs\c7c8_t1_red.log")
Show-CompileErrors "$Proj\Logs\c7c8_t1_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0103`(`'TextFitRules' 이름이 현재 컨텍스트에 없습니다.`)과 `CS0117`(`'SettingsLayoutSpec'에는 'FitTexts'에 대한 정의가 포함되어 있지 않습니다.`) — 뒤따르는 `CS8130`(분해 변수 형식을 유추할 수 없다)·`CS1503`(메서드 그룹 → object)은 같은 까닭이다(무거운 확인에서 이 넷이 함께 나왔다). 첫 오류 묶음에서 멈추면 일부만 나온다 — 위 가운데 하나 이상이 나오고 다른 까닭의 오류가 없으면 된다.

- [ ] **Step 3: 구현 — TMP 설정, 글자 표, 글 높이 맞춤**

한글 줄바꿈 현대 규칙(줄 하나):

편집 `OpenMascotAI_Client/Assets/TextMesh Pro/Resources/TMP Settings.asset` — «m_UseModernHangulLineBreakingRules: 0»:

바꾸기 전:
```
  m_UseModernHangulLineBreakingRules: 0
```
바꾼 뒤:
```
  m_UseModernHangulLineBreakingRules: 1
```

글자 표 — 이방성 줄 이름(옛 글은 비교용 원문), 글 높이 맞춤 표 `FitTexts`와 표정·모션 창 경로 도우미 `MappingPath`, 머리 주석:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «// "고급" 소제목 줄을 끼운다(스펙 §4-3). 단계만 바꿀 때는 이»:

바꾸기 전:
```csharp
// "고급" 소제목 줄을 끼운다(스펙 §4-3). 단계만 바꿀 때는 이 표가 아니라 SettingLevels를 고친다(베이크 없음).
// 보는 곳: Editor/SettingsLayoutBaker(씬을 이 순서로 다시 쌓음)·Editor/SettingTabOrderBaker(탭 이름)·GUI/SettingsUi/SettingsLayoutCheck(기동 자가
// 점검)·GUI/SettingsUi/SettingsViewFilter("고급" 소제목)·GUI/Bootstrap(옮긴 카드의 경로)·EditMode 테스트.
```
바꾼 뒤:
```csharp
// "고급" 소제목 줄을 끼운다(스펙 §4-3). 단계만 바꿀 때는 이 표가 아니라 SettingLevels를 고친다(베이크 없음). 높이가 고정된 칸에 갇힌 안내 글의 글 높이
// 맞춤(FitTexts — 캐릭터 앱 C7·C8, 런타임 GUI/Widgets/TextHeightFit — 베이크 없음)도 여기 둔다.
// 보는 곳: Editor/SettingsLayoutBaker(씬을 이 순서로 다시 쌓음)·Editor/SettingTabOrderBaker(탭 이름)·GUI/SettingsUi/SettingsLayoutCheck(기동 자가
// 점검)·GUI/SettingsUi/SettingsViewFilter("고급" 소제목)·GUI/Bootstrap(옮긴 카드의 경로)·GUI/Widgets/TextHeightFit(글 높이 맞춤)·EditMode 테스트.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `AnisotropicLabel` 근처:

바꾸기 전:
```csharp
        /// <summary>그래픽 탭 세부 — 이방성 필터링(옛 '이방성텍스쳐').</summary>
        public const string AnisotropicLabel = "비스듬한 면 선명하게(이방성 필터링)";   // loc-key
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 그래픽 탭 세부 — 이방성 필터링(옛 '이방성텍스쳐'). 괄호 앞을 띄운다 — 한글 줄바꿈 현대 규칙(띄어쓰기에서만 끊는다, 캐릭터 앱 C7·C8 Task 1)에서
        /// '선명하게(이방성'이 한 낱말이 되어 200px 칸에서 세 줄로 넘쳤다(옛 규칙은 글자 사이에서 끊어 두 줄).
        /// </summary>
        public const string AnisotropicLabel = "비스듬한 면 선명하게 (이방성 필터링)";   // loc-key
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «(PagePath("Graphic", "GraphicsEtcCard/An»:

바꾸기 전:
```csharp
            (PagePath("Graphic", "GraphicsEtcCard/AnisotropicFiltering/Text (TMP)"), "이방성텍스쳐", AnisotropicLabel),   // loc-ignore
```
바꾼 뒤:
```csharp
            (PagePath("Graphic", "GraphicsEtcCard/AnisotropicFiltering/Text (TMP)"), OldAnisotropicLabel, AnisotropicLabel),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `OldAboutLicense` 근처:

바꾸기 전:
```csharp
        /// <summary>옛 정보 탭 라이선스 글(비교용 원문 — 합니다체).</summary>
        const string OldAboutLicense = "해당 프로젝트는 MIT 라이선스의 영향을 받으며 일부 라이브러리는 다른 라이선스의 영향을 받습니다.";   // loc-ignore — 옛 글자는 비교용 원문

        /// <summary>창 제목 바꾸기: (GUI/TotalCanvas 아래 창 이름, 옛 제목, 새 제목) — 제목 글자(ChromeTitleBar/Title)와 크롬의 Title 값을 함께 바꾼다.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>옛 정보 탭 라이선스 글(비교용 원문 — 합니다체).</summary>
        const string OldAboutLicense = "해당 프로젝트는 MIT 라이선스의 영향을 받으며 일부 라이브러리는 다른 라이선스의 영향을 받습니다.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 그래픽 탭 이방성 필터링 줄 이름(비교용 원문 — 캐릭터 앱 C4a가 구운 글, 괄호 앞이 붙어 있다).</summary>
        const string OldAnisotropicLabel = "비스듬한 면 선명하게(이방성 필터링)";   // loc-ignore — 옛 글자는 비교용 원문

        /// <summary>창 제목 바꾸기: (GUI/TotalCanvas 아래 창 이름, 옛 제목, 새 제목) — 제목 글자(ChromeTitleBar/Title)와 크롬의 Title 값을 함께 바꾼다.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `MappingPath` 근처:

바꾸기 전:
```csharp
            => "SettingPanel/ContentArea/" + page + "/Viewport/Content/" + rest;

        /// <summary>옮기면서 라벨을 바꾸는 행(행 이름 → (옛 라벨 원문, 새 라벨 원문)). 옛 문구는 템플릿 행에도 남아 있어 번역표에서 지우지 않는다.</summary>
        public static readonly IReadOnlyDictionary<string, (string From, string To)> RowLabels = new Dictionary<string, (string, string)>
```
바꾼 뒤:
```csharp
            => "SettingPanel/ContentArea/" + page + "/Viewport/Content/" + rest;

        /// <summary>표정·모션 설정 창 스크롤 본문 아래 경로(GUI/TotalCanvas 기준) — rest = "카드/…"(창은 CharacterUiBaker가 구웠다 — 옛 이름 '캐릭터 매핑' 창).</summary>
        static string MappingPath(string rest)
            => "CharacterMappingPanel/Body/Viewport/Content/" + rest;

        /// <summary>옮기면서 라벨을 바꾸는 행(행 이름 → (옛 라벨 원문, 새 라벨 원문)). 옛 문구는 템플릿 행에도 남아 있어 번역표에서 지우지 않는다.</summary>
        public static readonly IReadOnlyDictionary<string, (string From, string To)> RowLabels = new Dictionary<string, (string, string)>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `FitTexts` 근처:

바꾸기 전:
```csharp
            (PagePath("Etc", "StartupCard/IsRestoreLastState/Text (TMP)"), 520f),
        };
```
바꾼 뒤:
```csharp
            (PagePath("Etc", "StartupCard/IsRestoreLastState/Text (TMP)"), 520f),
        };

        /// <summary>
        /// 글 높이 맞춤(캐릭터 앱 C7·C8 Task 1 — GUI/Widgets/TextHeightFit, GUI/TotalCanvas 기준 경로): 높이가 고정된 칸에 갇힌 안내 글을, 칸이 글을 따라 커지게
        /// 바꾼다(처음 높이가 바닥 — 줄어들지 않는다). 한글 줄바꿈을 현대 규칙(띄어쓰기에서만 끊는다)으로 바꾸면 줄이 하나 늘 수 있고, 영어 안내 셋(일반 탭
        /// 알림 거르기·방해 금지·단축키)은 이미 말줄임으로 잘렸다. 씬은 고치지 않는다 — 기동 때 런타임이 한 번(UiRuntimeBootstrap.Install). 글을 늘여 담은 칸(감정
        /// 이미지 안내·표정·모션 창 안내 넷)은 그 안 글(Text)의 경로를 적는다 — 높이를 정하는 쪽(칸)은 TextHeightFit이 찾는다.
        /// </summary>
        public static readonly IReadOnlyList<string> FitTexts = new[]
        {
            PagePath("Etc", "NotificationFilterCard/NotiHint"),
            PagePath("Etc", "DoNotDisturbCard/DndHint"),
            PagePath("Etc", "HotkeyCard/HotkeyHint"),
            PagePath("Menu", "EmotionImageCard/EmotionImageHint/Text"),
            MappingPath("MotionPresetCard/PresetHint/Text"),
            MappingPath("IdleCard/EmptyHint/Text"),
            MappingPath("TouchCard/EmptyHint/Text"),
            MappingPath("ReactCard/EmptyHint/Text"),
        };
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TextFitRules.cs` — 순수 규칙:

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Layout/TextFitRules.cs
// 글 높이 맞춤의 순수 규칙(캐릭터 앱 C7·C8 Task 1 — 한글 줄바꿈을 현대 규칙으로 바꾸며 높이가 고정된 안내 칸에서 글이 잘리지 않게). 고정 높이(LayoutElement의
// 최소·선호 높이)를 '글을 따른다'로 바꾸는 값(처음 높이가 바닥 — 칸이 줄어들지 않는다), 칸 스스로 높이를 맞춰야 하는지(부모 묶음이 자식 높이를 정하지 않을 때),
// 늘여 담긴 글의 안쪽 여백(칸에 세로 묶음을 달 때 원래 자리를 지킨다). 런타임은 GUI/Widgets/TextHeightFit. Unity를 모른다 — EditMode TextFitRulesTests.
// EN: Pure rules for letting a fixed-height hint box follow its text — release the preferred height while keeping the old
//     height as the floor, whether the box needs its own fitter, and the inset of a stretched text inside its box.
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Layout
{
    /// <summary>글 높이 맞춤의 순수 규칙 — 고정 높이 풀기·자기 맞춤 여부·늘여 담긴 글의 안쪽 여백.</summary>
    public static class TextFitRules
    {
        /// <summary>
        /// 고정 높이(minHeight, preferredHeight — LayoutElement 값, 쓰지 않으면 -1)를 '글을 따른다'로 — 최소 높이는 두 값 가운데 큰 것(처음 높이가 바닥이라 칸이
        /// 줄어들지 않는다 — 한국어처럼 원래 들어가던 글은 그대로), 선호 높이는 -1(쓰지 않음 — 글의 선호 높이가 정한다).
        /// </summary>
        public static (float Min, float Preferred) Release(float minHeight, float preferredHeight)
            => (Math.Max(minHeight, preferredHeight), -1f);

        /// <summary>
        /// 부모 세로 묶음이 자식 높이를 정하지 않으면(설정 창 카드처럼 childControlHeight 꺼짐 — 자식의 사각형 높이를 그대로 쓴다) 칸 스스로 높이를 글에 맞춰야 한다
        /// (ContentSizeFitter). 정하면(표정·모션 창 카드) 부모가 칸의 선호 높이를 읽으므로 따로 맞추지 않는다.
        /// </summary>
        public static bool NeedsSelfFitter(bool parentControlsChildHeight) => !parentControlsChildHeight;

        /// <summary>
        /// 칸 안에 늘여 담긴 글(앵커 0~1)의 안쪽 여백(왼·오른·위·아래, px 반올림) — 글 사각형의 offsetMin(왼·아래)과 offsetMax(오른·위). 칸에 세로 묶음을 달면 묶음이
        /// 글의 자리를 정하므로 이 여백을 묶음의 padding으로 옮겨 글이 원래 자리에 남게 한다(예: 좌우 16px씩 들인 안내 글 — offsetMin (16, 0)·offsetMax (-16, 0)).
        /// </summary>
        public static (int Left, int Right, int Top, int Bottom) InsetOf(float offsetMinX, float offsetMinY, float offsetMaxX, float offsetMaxY)
            => ((int)Math.Round(offsetMinX), (int)Math.Round(-offsetMaxX), (int)Math.Round(-offsetMaxY), (int)Math.Round(offsetMinY));
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TextFitRules.cs.meta`:

```
fileFormatVersion: 2
guid: 263824c32e674055805aa7cc4ed5dbfd
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/TextHeightFit.cs` — 런타임(두 꼴: 글 자신이 카드의 줄이면 글이 칸, 칸 안에 늘여 담긴 글이면 칸에 세로 묶음을 달아 글의 선호 높이가 칸으로 올라가게 — 글의 안쪽 여백은 묶음 여백으로; 부모 카드가 자식 높이를 정하지 않으면(설정 창 카드) 칸에 `ContentSizeFitter`, 정하면(표정·모션 창 카드) 부모가 선호 높이를 읽는다; 말줄임 대신 다 그린다; 멱등):

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/TextHeightFit.cs
// 글 높이 맞춤(캐릭터 앱 C7·C8 Task 1) — 높이가 고정된 칸에 갇힌 안내 글을, 칸이 글을 따라 커지게 런타임에 바꾼다(씬은 그대로). 한글 줄바꿈을 현대 규칙
// (TMP Settings — 띄어쓰기에서만 끊는다)으로 바꾸면 줄이 하나 늘 수 있고, 일반 탭의 영어 안내 셋(알림 거르기·방해 금지·단축키)은 이미 말줄임으로 잘렸다.
// 대상은 Settings/SettingsLayoutSpec.FitTexts(GUI/TotalCanvas 기준 경로). 두 꼴: 글 자신이 카드의 줄(LayoutElement가 글에 — 일반 탭 안내 셋)이면 글이 칸이고,
// 칸 안에 늘여 담긴 글(감정 이미지 안내·표정·모션 창 안내 넷 — LayoutElement가 칸에)이면 칸에 세로 묶음을 달아(글의 안쪽 여백은 묶음 여백으로) 칸이 글의 선호
// 높이를 알게 한다. 고정 높이는 풀되 처음 높이를 바닥으로 두고(Layout/TextFitRules — 원래 들어가던 글은 그대로), 부모 카드가 자식 높이를 정하지 않으면(설정 창
// 카드) 칸에 ContentSizeFitter를 단다(자비스 행 견본의 안내 줄 TemplateRowFactory.Note와 같은 꼴). 글은 말줄임 대신 다 그린다. 멱등.
// 부르는 곳: UiRuntimeBootstrap.Install(정보 탭 배치 뒤 — 씬 글이 모두 있는 때, 한 번).
// EN: Lets fixed-height hint boxes grow with their text at runtime (scene untouched): releases the fixed height while keeping it as
//     the floor, adds a vertical group to a box that stretches its text, and a fitter when the parent card does not control child
//     height. Targets come from SettingsLayoutSpec.FitTexts.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>높이가 고정된 안내 칸이 글을 따라 커지게 — 표(SettingsLayoutSpec.FitTexts)의 글마다 한 번.</summary>
    public static class TextHeightFit
    {
        /// <summary>
        /// 표(SettingsLayoutSpec.FitTexts)의 글마다 Apply — 캔버스(GUI/TotalCanvas) 아래 경로의 TMP. 없는 경로는 경고 한 줄(씬 드리프트 — 그 글만 건너뛴다).
        /// 맞춘 수를 돌려주고 로그 한 줄을 남긴다("[UiBootstrap] 글 높이 맞춤 N/M곳" — 실빌드 확인이 본다).
        /// </summary>
        public static int InstallAll(RectTransform canvasRt)
        {
            if (canvasRt == null) return 0;
            int fitted = 0;
            foreach (var path in SettingsLayoutSpec.FitTexts)
            {
                var t = canvasRt.Find(path);
                var text = t != null ? t.GetComponent<TMP_Text>() : null;
                if (text == null) { Debug.LogWarning("[UiBootstrap] 글 높이 맞춤 — 글 없음(씬 드리프트?): " + path); continue; }
                if (Apply(text)) fitted++;
            }
            Debug.Log("[UiBootstrap] 글 높이 맞춤 " + fitted + "/" + SettingsLayoutSpec.FitTexts.Count + "곳");
            return fitted;
        }

        /// <summary>
        /// 글 하나의 칸이 글을 따라 커지게 한다(멱등 — 두 번 불러도 같다). 칸 = 글에 LayoutElement가 있으면 글 자신, 없고 글이 부모 칸에 세로로 늘여 담겼으며 그 칸에
        /// LayoutElement가 있으면 그 칸. 글이 없으면 false.
        /// </summary>
        public static bool Apply(TMP_Text text)
        {
            if (text == null) return false;
            var textRt = text.rectTransform;
            var box = BoxOf(textRt);
            text.overflowMode = TextOverflowModes.Overflow;   // 말줄임·잘림 대신 다 그린다 — 칸이 글을 따라 커진다
            if (box != textRt && !box.TryGetComponent(out HorizontalOrVerticalLayoutGroup _))
            {
                // 글을 늘여 담은 칸 — 세로 묶음이 글의 선호 높이를 칸의 선호 높이로 올린다. 글이 칸 가장자리에서 들어간 만큼은 묶음 여백으로(원래 자리 그대로)
                var (left, right, top, bottom) = TextFitRules.InsetOf(textRt.offsetMin.x, textRt.offsetMin.y, textRt.offsetMax.x, textRt.offsetMax.y);
                var group = box.gameObject.AddComponent<VerticalLayoutGroup>();
                group.padding = new RectOffset(left, right, top, bottom);
                group.childControlWidth = true;
                group.childControlHeight = true;
                group.childForceExpandWidth = true;
                group.childForceExpandHeight = false;
            }
            if (!box.TryGetComponent(out LayoutElement element))
            {
                element = box.gameObject.AddComponent<LayoutElement>();
                element.minHeight = box.rect.height;   // 지금 높이를 바닥으로
            }
            var (min, preferred) = TextFitRules.Release(element.minHeight, element.preferredHeight);
            element.minHeight = min;
            element.preferredHeight = preferred;
            if (TextFitRules.NeedsSelfFitter(ParentControlsHeight(box)) && !box.TryGetComponent(out ContentSizeFitter _))
                box.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            LayoutRebuilder.MarkLayoutForRebuild(box);
            return true;
        }

        /// <summary>높이를 정하는 칸 — 글에 LayoutElement가 있으면 글, 글이 세로로 늘여 담긴 부모 칸에 LayoutElement가 있으면 그 칸, 아니면 글.</summary>
        static RectTransform BoxOf(RectTransform textRt)
        {
            if (textRt.TryGetComponent(out LayoutElement _)) return textRt;
            var parent = textRt.parent as RectTransform;
            bool stretched = textRt.anchorMin.y <= 0f && textRt.anchorMax.y >= 1f;
            return parent != null && stretched && parent.TryGetComponent(out LayoutElement _) ? parent : textRt;
        }

        /// <summary>칸의 부모 묶음이 자식 높이를 정하는가(설정 창 카드는 꺼짐, 표정·모션 창 카드는 켜짐).</summary>
        static bool ParentControlsHeight(RectTransform box)
            => box.parent != null && box.parent.TryGetComponent(out HorizontalOrVerticalLayoutGroup group) && group.childControlHeight;
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/TextHeightFit.cs.meta`:

```
fileFormatVersion: 2
guid: 9828bc1decfb44fcbccf829b4fb61a33
```

설치(정보 탭 배치 뒤 — 씬 글이 모두 있는 때, 한 번):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — «SettingsUi.AboutTabView.Install(ctx.Sett»:

바꾸기 전:
```csharp
            SettingsUi.AboutTabView.Install(ctx.SettingRt);
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
```
바꾼 뒤:
```csharp
            SettingsUi.AboutTabView.Install(ctx.SettingRt);
            // 글 높이 맞춤(캐릭터 앱 C7·C8 — 한글 줄바꿈 현대 규칙) — 높이가 고정된 안내 칸(일반 탭 셋·감정 이미지·표정·모션 창 넷)이 글을 따라 커지게(처음 높이가 바닥)
            TextHeightFit.InstallAll(ctx.CanvasRect);
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
```

- [ ] **Step 4: 테스트(굽기 전)**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Layout.Tests.TextFitRulesTests|OpenMascotAI.Settings.Tests.HangulLineBreakTests", "-testResults", "$Proj\Logs\c7c8_t1_pre.xml", "-logFile", "$Proj\Logs\c7c8_t1_pre.log")
Read-TestRun "$Proj\Logs\c7c8_t1_pre.xml"
Show-CompileErrors "$Proj\Logs\c7c8_t1_pre.log"
```

Expected: `total=41 passed=39 failed=2`(SettingsLayoutSpec 33 + TextFitRules 5 + HangulLineBreak 3), 실패는 굽기 전이라 실패하는 둘 `MainScene_CarriesCharacterAndGraphicsTexts`(새 줄 이름 '비스듬한 면 선명하게 (이방성 필터링)'이 씬에 없다)·`MainScene_HasNoOldCharacterAndGraphicsTexts`(옛 이름이 씬에 있다), `error CS` 없음(에디터 베이커·런타임 모두 컴파일된다). 다른 테스트가 실패하면 표(Step 3)를 고친다 — 굽기 전에 표가 맞아야 SelfCheck가 통과한다.

- [ ] **Step 5: 베이크 1(스크래치 사본) — `SettingsLayoutBaker` → `SettingTabOrderBaker`**

Step 4의 `Sync-Scratch` 뒤 사본은 실제 저장소와 같다. 베이커를 순서대로 한 번씩 돌린다(각각 Unity 한 번 — 베이커가 씬을 열고 저장한다):

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
$code = Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake", "-logFile", "$Proj\Logs\c7c8_bake1_layout.log")
"exit=$code"; Show-CompileErrors "$Proj\Logs\c7c8_bake1_layout.log"
Show-BakeLog "$Proj\Logs\c7c8_bake1_layout.log" "SettingsLayoutBaker"
```

Expected: `exit=0`, `error CS` 없음, `Exception` 줄 없음, 그리고 이 줄들(`전 …` 줄은 굽기 전 카드 목록이라 넘어간다; `프리팹 글자:` 줄은 없다):
- `[SettingsLayoutBaker] SelfCheck 통과 — 탭 합치기·씬 글자 92곳·창 제목 2곳·설정 초기화 카드·3D 보기 카드·버튼 옮기기 1곳·글 칸 너비 1곳·프리팹 글자 3곳`
- `[SettingsLayoutBaker] OK — Menu: … | Graphic: … | …`(카드 순서는 모든 페이지가 C5·C6 끝과 같다 — 이 Task는 카드·행을 옮기지 않는다)

`SelfCheck 실패: …`나 `…(씬 드리프트)` 예외가 나오면 씬은 저장되지 않았다 — 메시지가 가리키는 표(Step 3)를 고치고 `Sync-Scratch`부터 다시 한다. 예외 `…: 글이 «…» — 옛 «…»도 새 «…»도 아니다(씬 드리프트)`는 C5·C6 뒤 다른 일이 그 글을 바꾼 것이니 멈추고 보고한다. 이어서:

```powershell
$code = Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingTabOrderBaker.Bake", "-logFile", "$Proj\Logs\c7c8_bake1_tabs.log")
"exit=$code"; Show-BakeLog "$Proj\Logs\c7c8_bake1_tabs.log" "SettingTabOrderBaker"
Show-BakeChanges
```

Expected: `exit=0`, `[SettingTabOrderBaker] 세로 예산 — …`·`[SettingTabOrderBaker] OK — Nav_Live2D=캐릭터 / …`(11탭 그대로 — 나브 버튼 삭제 줄은 없다), `Show-BakeChanges`: `바뀜: Assets\Scenes\MainScene.unity` 한 줄. 다른 파일(특히 `Assets\Prefabs\…`)이 보이면 옮기지 말고 무엇인지 본다(이 Task의 베이크가 씬 말고 다른 애셋을 고칠 일은 없다 — TMP 설정 에셋은 Step 3에서 실제 저장소에 이미 고쳤고 `Sync-Scratch`가 사본에 맞췄다).

- [ ] **Step 6: 구운 씬을 실제 저장소로, 멱등 확인**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Copy-BakedFile $Scene
git diff --stat -- OpenMascotAI_Client/Assets/Scenes/MainScene.unity
Sync-Scratch
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake", "-logFile", "$Proj\Logs\c7c8_bake1_layout2.log") | Out-Null
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingTabOrderBaker.Bake", "-logFile", "$Proj\Logs\c7c8_bake1_tabs2.log") | Out-Null
Show-BakeLog "$Proj\Logs\c7c8_bake1_layout2.log" "SettingsLayoutBaker" | Select-String "SelfCheck"
Test-FileSame $Scene
```

Expected: `Copy-BakedFile` `True`; `git diff --stat`에 씬 한 파일 `1 file changed, 1 insertion(+), 1 deletion(-)` — 바뀐 줄은 그래픽 탭 '세부' 카드 `AnisotropicFiltering/Text (TMP)`의 글 한 곳뿐이다(프리팹 인스턴스 덮어쓰기 값 `value:` — 긴 글이면 이어진 줄 포함; 계획을 쓸 때 같은 표로 씬 글자만 흉내 낸 결과와 같은 자리). `git diff`로 보아 오브젝트·컴포넌트·위치 줄이 바뀌었으면 멈춘다(커밋하지 않는다). 두 번째 굽기에는 `SelfCheck 통과` 줄만 있고, `Test-FileSame` `True`(다시 구워도 같다 — 멱등). `False`면 두 파일을 `git diff --no-index`로 견줘 무엇이 매번 바뀌는지 보고 멈춘다.

- [ ] **Step 7: 베이크 뒤 테스트**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Layout.Tests.TextFitRulesTests|OpenMascotAI.Settings.Tests.HangulLineBreakTests", "-testResults", "$Proj\Logs\c7c8_t1.xml", "-logFile", "$Proj\Logs\c7c8_t1.log")
Read-TestRun "$Proj\Logs\c7c8_t1.xml"
```

Expected: `total=41 passed=41 failed=0`.

- [ ] **Step 8: 번역 표 — `sync` 한 번, 채움 하나, 게이트**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +1 −1 → 1028개`, `web: +0 −0 → 1702개`. 지운 것은 옛 줄 이름 '비스듬한 면 선명하게(이방성 필터링)', 더한 것은 띄어 쓴 새 이름 하나(씬 글 — 번역 키). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c7c8_t1_client.json`(영어는 옛 키의 것 그대로 — 영어 화면은 바뀌지 않는다)

```json
{
 "비스듬한 면 선명하게 (이방성 필터링)": "Anisotropic filtering"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c7c8_t1_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 1개 채움`, `[]`, `OK`, `위반 57건 · 기준치 50건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`(그대로 — 새 이름은 해요체에 금지어가 없다; 이 Task는 `--prune`할 것이 없다).

- [ ] **Step 9: 커밋**

```bash
git add "OpenMascotAI_Client/Assets/TextMesh Pro/Resources/TMP Settings.asset" OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TextFitRules.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TextFitRules.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/TextHeightFit.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/TextHeightFit.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TextFitRulesTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TextFitRulesTests.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Settings/HangulLineBreakTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/HangulLineBreakTests.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs OpenMascotAI_Client/Assets/Scenes/MainScene.unity OpenMascotAI_Client/Assets/Resources/Localization/en.json
git status --short
git commit -m "feat(client): 한글 줄바꿈 현대 규칙 — TMP 설정 m_UseModernHangulLineBreakingRules 1(옛 규칙은 한글 글자 사이 어디서나 끊어 낱말이 갈라졌다 — 사용자 결정), 그 규칙에서 한 낱말이 되어 200px 칸을 넘던 그래픽 탭 '비스듬한 면 선명하게 (이방성 필터링)' 괄호 앞 띄어쓰기(글자 표·SettingsLayoutBaker → SettingTabOrderBaker로 MainScene 베이크, 멱등 확인), 높이가 고정된 안내 칸 여덟(일반 탭 알림 거르기·방해 금지·단축키 — 영어가 말줄임으로 잘리던 것, 감정 이미지 안내, 표정·모션 창 안내 넷)이 글을 따라 커지게(새 GUI/Widgets/TextHeightFit·Layout/TextFitRules·글자 표 FitTexts — 처음 높이가 바닥, 씬 무변경), 번역 표 sync — 캐릭터 앱 C7·C8 Task 1

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---

### Task 2: C7 트레이·우클릭 메뉴 새 이름(22항목)·상태등 '목소리: 꺼짐'·관리 패널 캐릭터 앱 화면 표의 '대화 기록'

스펙 §6(결정 7)·§13. 트레이와 캐릭터 우클릭 메뉴는 같은 표(`Layout/TrayMenuModel.Build` — 우클릭은 `ContextMenuModel.FromTray`)라 표 하나만 고친다. **7묶음 순서와 구분선 여섯은 그대로**(트레이·위성 배치를 되돌리지 않는다 — 사용자 결정), 이름과 항목 하나만: ① 창 열기 — 설정 · **대화 기록**(옛 '로그') · 도움말; ② 대화 — 새 대화 시작(C6대로 확인 없이 — 사용자 결정) · 화면 캡처; ③ 듣기·말하기 — ✓마이크 · ✓**목소리 끄기**(옛 '조용한 모드' — 목소리만 끈다) · ✓리얼톡 · ✓**먼저 말 걸기 30분 쉬기** · ✓**먼저 말 걸기 1시간 쉬기**(옛 '30분 조용히'·'1시간 조용히' — 먼저 말 걸기만 쉰다; 같은 '조용' 말로 다른 일을 해서 헷갈렸다. 남은 시간 "(12분 남음)" 꼴과 켜고 끈 뒤 안내 `SnoozeNotice`는 그대로); ④ AI 모드 — 그대로; ⑤ 캐릭터·화면 — ✓**캐릭터 보이기**(옛 '마스코트 표시' — 잠금 중에도 살아 있는 예외 그대로) · 가운데로 불러오기 · 위치·크기 초기화 · ✓상태등 왼쪽에 표시; ⑥ 관리 — **잠금·비밀번호**(옛 '잠금'·'비밀번호 관리' 두 항목이 같은 합친 잠금 탭을 열었다 — 한 항목, `TrayMenuActions.OpenPassword`를 없앤다) · 업데이트 · 정보 · **설정 초기화…**(되돌릴 수 없는 일의 입구라 말줄임표로 '창이 열린다'를 보인다 — 일반 탭 맨 아래 카드가 보이게 연다, 그대로); ⑦ 끝 — **앱 다시 시작**(옛 '재시작') · 종료. 23 → 22항목. 탭만 여는 항목은 탭 이름 그대로(잠금·비밀번호·업데이트·정보 — 스펙 §6). 상태등 풍선의 목소리 줄 "목소리: 꺼짐(조용한 모드)" → "목소리: 꺼짐"(스펙 §5-2 표 — 트레이 이름을 덧붙이지 않는다). 관리 패널(스펙 §13 — 같은 커밋): 관리 패널 문구가 가리키는 캐릭터 앱 화면 '대화 기록'은 캐릭터 앱이 아직 '로그'라 부르던 동안 예고 표 `NEXT_CLIENT_SCREENS`(영어는 용어 사전)에 있었다 — 이제 캐릭터 앱이 그 이름을 쓰므로 `CLIENT_SCREENS`로 옮겨 영어를 캐릭터 앱 번역 표와 맞추는 정적 테스트를 받게 하고(Chat history — 이미 같은 말), 기억 탭('대화 목록' 안내)의 부름을 바꾼다. 그 안내의 조사는 고정 낱말 뒤('{0} 창은')라 이름에 기대지 않는다(계획을 쓰며 관리 패널 문구의 캐릭터 앱 이름 자리를 대조했다 — 소리·마이크 탭 '마이크'를 같은 '마이크'는 그대로다).

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs`, `…/GUI/SettingsUi/SettingController.Tabs.cs`, `…/Layout/StatusLightLabels.cs`, `OpenMascotAI_Server/Ui/web/js/client_screens.js`, `OpenMascotAI_Server/Ui/web/js/tabs/memory.js`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs`, `…/Layout/StatusLightLabelsTests.cs`, `…/UiText/PureUiTextDumpTests.cs`, `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

트레이 표 — 새 이름·22항목·구분선 여섯·잠금·비밀번호 한 항목(잠금 중 막힘), 빈 동작에서 `OpenPassword`를 뺀다:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — «OpenGuide = () => { }, OpenAbout = () =>»:

바꾸기 전:
```csharp
                OpenGuide = () => { }, OpenAbout = () => { }, OpenPassword = () => { },
```
바꾼 뒤:
```csharp
                OpenGuide = () => { }, OpenAbout = () => { },
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — `ResetSettings_IsLastBeforeRestartGroup` 근처:

바꾸기 전:
```csharp
                // 2026-10-08 묶음 재구성: 창 열기 → 대화 → 듣기·말하기+먼저 말 걸기 → AI 모드 → 캐릭터·화면 → 관리 → 재시작·종료
                // 도움말·정보 탭을 여는 두 항목은 탭과 같은 이름(캐릭터 앱 C4d — 옛 '가이드'·'About me'), 나머지 이름은 C7
                "설정", "로그", "도움말", "---",
                "새 대화 시작", "화면 캡처", "---",
                "마이크", "조용한 모드", "리얼톡", "30분 조용히", "1시간 조용히", "---",
                "생각 모드", "자비스 모드", "---",
                "마스코트 표시", "가운데로 불러오기", "위치·크기 초기화", "상태등 왼쪽에 표시", "---",
                "잠금", "비밀번호 관리", "업데이트", "정보", "설정 초기화", "---",
                "재시작", "종료",
            }));
        }

        [Test]
        public void ResetSettings_IsLastBeforeRestartGroup()
        {
            // 되돌릴 수 없는 동작 — 자주 누르는 항목 옆을 피해 관리 묶음 맨 아래(바로 뒤가 구분선).
            var items = TrayMenuModel.Build(DummyActions());
            int reset = items.FindIndex(i => i.Label == "설정 초기화");
            Assert.That(items[reset + 1].Kind, Is.EqualTo(TrayItemKind.Separator));
            Assert.That(items[reset + 2].Label, Is.EqualTo("재시작"));
```
바꾼 뒤:
```csharp
                // 2026-10-08 묶음 재구성: 창 열기 → 대화 → 듣기·말하기+먼저 말 걸기 → AI 모드 → 캐릭터·화면 → 관리 → 앱 다시 시작·종료
                // 이름은 스펙 2026-10-16 character-app-ui §6(캐릭터 앱 C7 — 도움말·정보는 C4d): 잠금·비밀번호는 한 항목(합친 잠금 탭)
                "설정", "대화 기록", "도움말", "---",
                "새 대화 시작", "화면 캡처", "---",
                "마이크", "목소리 끄기", "리얼톡", "먼저 말 걸기 30분 쉬기", "먼저 말 걸기 1시간 쉬기", "---",
                "생각 모드", "자비스 모드", "---",
                "캐릭터 보이기", "가운데로 불러오기", "위치·크기 초기화", "상태등 왼쪽에 표시", "---",
                "잠금·비밀번호", "업데이트", "정보", "설정 초기화…", "---",
                "앱 다시 시작", "종료",
            }));
        }

        [Test]
        public void ResetSettings_IsLastBeforeRestartGroup()
        {
            // 되돌릴 수 없는 동작 — 자주 누르는 항목 옆을 피해 관리 묶음 맨 아래(바로 뒤가 구분선). 말줄임표는 '창이 열린다'(스펙 §6)
            var items = TrayMenuModel.Build(DummyActions());
            int reset = items.FindIndex(i => i.Label == "설정 초기화…");
            Assert.That(items[reset + 1].Kind, Is.EqualTo(TrayItemKind.Separator));
            Assert.That(items[reset + 2].Label, Is.EqualTo("앱 다시 시작"));
        }

        [Test]
        public void Build_HasTwentyTwoItemsInSevenGroups()
        {
            // 스펙 §6 — 7묶음 순서는 그대로, 잠금 + 비밀번호 관리를 한 항목으로(23 → 22항목, 구분선 6)
            var items = TrayMenuModel.Build(DummyActions());
            Assert.That(items.Count(i => i.Kind != TrayItemKind.Separator), Is.EqualTo(22));
            Assert.That(items.Count(i => i.Kind == TrayItemKind.Separator), Is.EqualTo(6));
            var labels = items.Where(i => i.Kind != TrayItemKind.Separator).Select(i => i.Label).ToArray();
            foreach (var old in new[] { "로그", "조용한 모드", "30분 조용히", "1시간 조용히", "마스코트 표시", "잠금", "비밀번호 관리", "설정 초기화", "재시작" })
                Assert.That(labels, Has.No.Member(old), "옛 이름: " + old);
        }

        [Test]
        public void LockAndPassword_IsOneItem_OpeningTheMergedLockTab()
        {
            // 옛 '잠금'·'비밀번호 관리'가 같은 잠금 탭을 열었다 — 탭만 여는 항목은 탭 이름 그대로(스펙 §6)
            bool opened = false;
            var a = DummyActions();
            a.OpenLock = () => opened = true;
            a.Locked = () => true;
            var items = TrayMenuModel.Build(a);
            var item = items.Single(i => i.Label == "잠금·비밀번호");
            Assert.That(items[items.IndexOf(item) - 1].Kind, Is.EqualTo(TrayItemKind.Separator), "관리 묶음의 첫 항목");
            Assert.That(item.Kind, Is.EqualTo(TrayItemKind.Action));
            Assert.That(item.IsEnabled(), Is.False, "잠금 중에는 막는다(탭을 여는 동작)");
            item.Execute();
            Assert.That(opened, Is.True);
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — «// '마스코트 표시'는 잠금 중에도 살아 있다 — 창이 숨겨진 채 잠기»:

바꾸기 전:
```csharp
            // '마스코트 표시'는 잠금 중에도 살아 있다 — 창이 숨겨진 채 잠기면 트레이가 유일한 복구 경로이고,
            // 창을 되살려도 보이는 건 잠금 패널이라 우회가 아니다(C10).
            var a = DummyActions();
            a.Locked = () => true;
            var enabled = NonSeparators(TrayMenuModel.Build(a))
                .Where(i => i.IsEnabled == null || i.IsEnabled())
                .Select(i => i.Label).ToArray();
            Assert.That(enabled, Is.EquivalentTo(new[] { "마스코트 표시", "재시작", "종료" }));
```
바꾼 뒤:
```csharp
            // '캐릭터 보이기'(옛 '마스코트 표시')는 잠금 중에도 살아 있다 — 창이 숨겨진 채 잠기면 트레이가 유일한 복구 경로이고,
            // 창을 되살려도 보이는 건 잠금 패널이라 우회가 아니다(C10).
            var a = DummyActions();
            a.Locked = () => true;
            var enabled = NonSeparators(TrayMenuModel.Build(a))
                .Where(i => i.IsEnabled == null || i.IsEnabled())
                .Select(i => i.Label).ToArray();
            Assert.That(enabled, Is.EquivalentTo(new[] { "캐릭터 보이기", "앱 다시 시작", "종료" }));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — «// 위치를 settings.json에 기록하는 동작 — 잠금 중에는 막»:

바꾸기 전:
```csharp
            // 위치를 settings.json에 기록하는 동작 — 잠금 중에는 막는다(마스코트 표시와 다르다).
```
바꾼 뒤:
```csharp
            // 위치를 settings.json에 기록하는 동작 — 잠금 중에는 막는다(캐릭터 보이기와 다르다).
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — «// ── 마스코트 표시 토글(C10) ──────────────────»:

바꾸기 전:
```csharp
        // ── 마스코트 표시 토글(C10) ─────────────────────────────────────────────
```
바꾼 뒤:
```csharp
        // ── 캐릭터 보이기 토글(C10 — 옛 이름 '마스코트 표시') ─────────────────────
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — «a.ToggleMascot = () => { toggled++; visi»:

바꾸기 전:
```csharp
            a.ToggleMascot = () => { toggled++; visible = !visible; };
            var item = TrayMenuModel.Build(a).First(i => i.Label == "마스코트 표시");
            Assert.That(item.Kind, Is.EqualTo(TrayItemKind.Toggle), "보이기만 하던 실행 항목이 아니라 숨김↔표시 토글");
```
바꾼 뒤:
```csharp
            a.ToggleMascot = () => { toggled++; visible = !visible; };
            var item = TrayMenuModel.Build(a).First(i => i.Label == "캐릭터 보이기");
            Assert.That(item.Kind, Is.EqualTo(TrayItemKind.Toggle), "보이기만 하던 실행 항목이 아니라 숨김↔표시 토글");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — «var item = TrayMenuModel.Build(a).First(»:

바꾸기 전:
```csharp
            var item = TrayMenuModel.Build(a).First(i => i.Label == "마스코트 표시");
```
바꾼 뒤:
```csharp
            var item = TrayMenuModel.Build(a).First(i => i.Label == "캐릭터 보이기");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — «Assert.That(ex.Message, Does.Contain("마스»:

바꾸기 전:
```csharp
            Assert.That(ex.Message, Does.Contain("마스코트 표시"));
        }

        // ── 위치·크기 초기화(C12) ───────────────────────────────────────────────
        // 로그창 우클릭에만 있던 항목을 트레이(=캐릭터 우클릭 메뉴와 같은 구성)에도 둔다.
```
바꾼 뒤:
```csharp
            Assert.That(ex.Message, Does.Contain("캐릭터 보이기"));
        }

        // ── 위치·크기 초기화(C12) ───────────────────────────────────────────────
        // 대화 기록 창 우클릭에만 있던 항목을 트레이(=캐릭터 우클릭 메뉴와 같은 구성)에도 둔다.
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — «// 트레이와 캐릭터 우클릭 메뉴(같은 표)에서 확인 카드를 띄운다. 새»:

바꾸기 전:
```csharp
        // 트레이와 캐릭터 우클릭 메뉴(같은 표)에서 확인 카드를 띄운다. 새 세션을 여는 동작(이전 대화는 로그 창 목록에 남는다)이라 잠금 중에는 막는다(위치·크기 초기화와 같은 규칙).
```
바꾼 뒤:
```csharp
        // 트레이와 캐릭터 우클릭 메뉴(같은 표)에서 확인 없이 새 세션을 연다(이전 대화는 대화 기록 창 왼쪽 목록에 남는다 — 캐릭터 앱 C6). 잠금 중에는 막는다(위치·크기 초기화와 같은 규칙).
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — «// ── 조용한 모드(F10) ──────────────────────»:

바꾸기 전:
```csharp
        // ── 조용한 모드(F10) ─────────────────────────────────────────────────────
```
바꾼 뒤:
```csharp
        // ── 목소리 끄기(F10 — 옛 이름 '조용한 모드') ──────────────────────────────
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — «Assert.That(item.Label, Is.EqualTo("조용한 »:

바꾸기 전:
```csharp
            Assert.That(item.Label, Is.EqualTo("조용한 모드"), "서버 설명서(tts-filter-rag.md)에 적힌 이름 그대로");
            Assert.That(item.Kind, Is.EqualTo(TrayItemKind.Toggle));
            Assert.That(item.IsChecked(), Is.False);
            item.Execute();
            Assert.That(item.IsChecked(), Is.True, "체크는 그릴 때마다 현재 상태를 묻는다");

            a.Locked = () => true;
            var locked = TrayMenuModel.Build(a).First(i => i.Label == "조용한 모드");
```
바꾼 뒤:
```csharp
            Assert.That(item.Label, Is.EqualTo("목소리 끄기"), "하는 일 그대로의 이름(스펙 §6 — 옛 '조용한 모드'는 '30분 조용히'와 같은 말로 다른 일을 했다)");
            Assert.That(item.Kind, Is.EqualTo(TrayItemKind.Toggle));
            Assert.That(item.IsChecked(), Is.False);
            item.Execute();
            Assert.That(item.IsChecked(), Is.True, "체크는 그릴 때마다 현재 상태를 묻는다");

            a.Locked = () => true;
            var locked = TrayMenuModel.Build(a).First(i => i.Label == "목소리 끄기");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — «Assert.That(ex.Message, Does.Contain("조용»:

바꾸기 전:
```csharp
            Assert.That(ex.Message, Does.Contain("조용한 모드"));
```
바꾼 뒤:
```csharp
            Assert.That(ex.Message, Does.Contain("목소리 끄기"));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — «// ── 30분·1시간 조용히(F13) ─────────────────»:

바꾸기 전:
```csharp
        // ── 30분·1시간 조용히(F13) ───────────────────────────────────────────────
```
바꾼 뒤:
```csharp
        // ── 먼저 말 걸기 30분·1시간 쉬기(F13 — 옛 이름 '30분·1시간 조용히') ─────────────
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — «Assert.That(s30.Label, Is.EqualTo("30분 조»:

바꾸기 전:
```csharp
            Assert.That(s30.Label, Is.EqualTo("30분 조용히"));
            Assert.That(s60.Label, Is.EqualTo("1시간 조용히"));
            Assert.That(s30.Kind, Is.EqualTo(TrayItemKind.Toggle));
            Assert.That(s30.IsChecked(), Is.False);
            Assert.That(s30.DisplayLabel, Is.EqualTo("30분 조용히"), "꺼져 있으면 남은 시간이 없다");

            remaining30 = 12;
            Assert.That(s30.IsChecked(), Is.True, "체크는 그릴 때마다 현재 상태를 묻는다");
            Assert.That(s30.DisplayLabel, Is.EqualTo("30분 조용히 (12분 남음)"));
            Assert.That(s60.IsChecked(), Is.False, "다른 길이로 켠 상태는 체크하지 않는다");
            Assert.That(s60.DisplayLabel, Is.EqualTo("1시간 조용히"));
```
바꾼 뒤:
```csharp
            Assert.That(s30.Label, Is.EqualTo("먼저 말 걸기 30분 쉬기"));
            Assert.That(s60.Label, Is.EqualTo("먼저 말 걸기 1시간 쉬기"));
            Assert.That(s30.Kind, Is.EqualTo(TrayItemKind.Toggle));
            Assert.That(s30.IsChecked(), Is.False);
            Assert.That(s30.DisplayLabel, Is.EqualTo("먼저 말 걸기 30분 쉬기"), "꺼져 있으면 남은 시간이 없다");

            remaining30 = 12;
            Assert.That(s30.IsChecked(), Is.True, "체크는 그릴 때마다 현재 상태를 묻는다");
            Assert.That(s30.DisplayLabel, Is.EqualTo("먼저 말 걸기 30분 쉬기 (12분 남음)"));
            Assert.That(s60.IsChecked(), Is.False, "다른 길이로 켠 상태는 체크하지 않는다");
            Assert.That(s60.DisplayLabel, Is.EqualTo("먼저 말 걸기 1시간 쉬기"));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — «Assert.That(items.First(i => i.Label == »:

바꾸기 전:
```csharp
            Assert.That(items.First(i => i.Label == "30분 조용히").IsEnabled(), Is.False, "설정 파일에 기록하므로 잠금 중에는 막는다");
            Assert.That(items.First(i => i.Label == "1시간 조용히").IsEnabled(), Is.False);
```
바꾼 뒤:
```csharp
            Assert.That(items.First(i => i.Label == "먼저 말 걸기 30분 쉬기").IsEnabled(), Is.False, "설정 파일에 기록하므로 잠금 중에는 막는다");
            Assert.That(items.First(i => i.Label == "먼저 말 걸기 1시간 쉬기").IsEnabled(), Is.False);
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — `SnoozeLabel_Texts` 근처:

바꾸기 전:
```csharp
            Assert.That(ex.Message, Does.Contain("조용히"));
            var b = DummyActions();
            b.SnoozeRemaining = null;
            ex = Assert.Throws<System.InvalidOperationException>(() => TrayMenuModel.Build(b));
            Assert.That(ex.Message, Does.Contain("조용히"));
        }

        [Test]
        public void SnoozeLabel_Texts()
        {
            Assert.That(TrayMenuModel.SnoozeLabel(30, 0), Is.EqualTo("30분 조용히"));
            Assert.That(TrayMenuModel.SnoozeLabel(60, 0), Is.EqualTo("1시간 조용히"));
            Assert.That(TrayMenuModel.SnoozeLabel(60, 41), Is.EqualTo("1시간 조용히 (41분 남음)"));
            CollectionAssert.AreEqual(new[] { 30, 60 }, TrayMenuModel.SnoozeOptions);
            StringAssert.Contains("30분", TrayMenuModel.SnoozeNotice(30, true));
            StringAssert.Contains("1시간", TrayMenuModel.SnoozeNotice(60, true));
            StringAssert.Contains("리얼톡", TrayMenuModel.SnoozeNotice(30, true), "무엇을 쉬는지 — 목소리를 끄는 조용한 모드와 다르다");
```
바꾼 뒤:
```csharp
            Assert.That(ex.Message, Does.Contain("쉬기"));
            var b = DummyActions();
            b.SnoozeRemaining = null;
            ex = Assert.Throws<System.InvalidOperationException>(() => TrayMenuModel.Build(b));
            Assert.That(ex.Message, Does.Contain("쉬기"));
        }

        [Test]
        public void SnoozeLabel_Texts()
        {
            Assert.That(TrayMenuModel.SnoozeLabel(30, 0), Is.EqualTo("먼저 말 걸기 30분 쉬기"));
            Assert.That(TrayMenuModel.SnoozeLabel(60, 0), Is.EqualTo("먼저 말 걸기 1시간 쉬기"));
            Assert.That(TrayMenuModel.SnoozeLabel(60, 41), Is.EqualTo("먼저 말 걸기 1시간 쉬기 (41분 남음)"));
            CollectionAssert.AreEqual(new[] { 30, 60 }, TrayMenuModel.SnoozeOptions);
            StringAssert.Contains("30분", TrayMenuModel.SnoozeNotice(30, true));
            StringAssert.Contains("1시간", TrayMenuModel.SnoozeNotice(60, true));
            StringAssert.Contains("리얼톡", TrayMenuModel.SnoozeNotice(30, true), "무엇을 쉬는지 — 목소리를 끄는 '목소리 끄기'와 다르다");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — «Assert.That(menu.Any(i => i.Label == "1시»:

바꾸기 전:
```csharp
            Assert.That(menu.Any(i => i.Label == "1시간 조용히 (5분 남음)" && i.Checked == true), Is.True, "캐릭터 우클릭 메뉴도 남은 시간을 보인다");
```
바꾼 뒤:
```csharp
            Assert.That(menu.Any(i => i.Label == "먼저 말 걸기 1시간 쉬기 (5분 남음)" && i.Checked == true), Is.True, "캐릭터 우클릭 메뉴도 남은 시간을 보인다");
```

상태등 목소리 줄:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/StatusLightLabelsTests.cs` — «Assert.AreEqual("서버: 연결 끊김 — 서버가 꺼져 있어요\»:

바꾸기 전:
```csharp
            Assert.AreEqual("서버: 연결 끊김 — 서버가 꺼져 있어요\n목소리: 꺼짐(조용한 모드)",
```
바꾼 뒤:
```csharp
            Assert.AreEqual("서버: 연결 끊김 — 서버가 꺼져 있어요\n목소리: 꺼짐",
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/StatusLightLabelsTests.cs` — `ServerDetail_HidesOutboundWhenNotConnected_ButKeepsQuiet` 근처:

바꾸기 전:
```csharp
            Assert.AreEqual("서버: 연결됨\n목소리: 꺼짐(조용한 모드)", StatusLightLabels.ServerDetail(ServerLink.Connected, true, null));
            Assert.AreEqual("서버: 연결됨\n" + outbound, StatusLightLabels.ServerDetail(ServerLink.Connected, false, outbound));
            Assert.AreEqual("서버: 연결됨\n목소리: 꺼짐(조용한 모드)\n" + outbound, StatusLightLabels.ServerDetail(ServerLink.Connected, true, outbound));
        }

        [Test]
        public void ServerDetail_HidesOutboundWhenNotConnected_ButKeepsQuiet()
        {
            // 끊긴 동안의 외부 전송 정보는 낡았다 — 서버 모드는 다시 붙을 때 새로 받는다.
            Assert.AreEqual("서버: 연결 끊김\n목소리: 꺼짐(조용한 모드)",
```
바꾼 뒤:
```csharp
            Assert.AreEqual("서버: 연결됨\n목소리: 꺼짐", StatusLightLabels.ServerDetail(ServerLink.Connected, true, null));
            Assert.AreEqual("서버: 연결됨\n" + outbound, StatusLightLabels.ServerDetail(ServerLink.Connected, false, outbound));
            Assert.AreEqual("서버: 연결됨\n목소리: 꺼짐\n" + outbound, StatusLightLabels.ServerDetail(ServerLink.Connected, true, outbound));
        }

        [Test]
        public void ServerDetail_HidesOutboundWhenNotConnected_ButKeepsQuiet()
        {
            // 끊긴 동안의 외부 전송 정보는 낡았다 — 서버 모드는 다시 붙을 때 새로 받는다.
            Assert.AreEqual("서버: 연결 끊김\n목소리: 꺼짐",
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/StatusLightLabelsTests.cs` — «=> Assert.AreEqual("목소리: 꺼짐(조용한 모드)", St»:

바꾸기 전:
```csharp
            => Assert.AreEqual("목소리: 꺼짐(조용한 모드)", StatusLightLabels.QuietLine);
```
바꾼 뒤:
```csharp
            => Assert.AreEqual("목소리: 꺼짐", StatusLightLabels.QuietLine, "트레이 이름이 '목소리 끄기'(옛 '조용한 모드') — 상태등은 꺼졌다는 사실만(스펙 §5-2)");
```

순수 모델 글 내보내기의 빈 트레이 동작:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «OpenGuide = () => { }, OpenAbout = () =>»:

바꾸기 전:
```csharp
            OpenGuide = () => { }, OpenAbout = () => { }, OpenPassword = () => { },
```
바꾼 뒤:
```csharp
            OpenGuide = () => { }, OpenAbout = () => { },
```

관리 패널 정적 테스트 — 캐릭터 앱 화면 표에 '대화 기록', 예고 표 없음, 기억 탭이 `CLIENT_SCREENS`를 부른다:

편집 `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` — `CLIENT_SCREENS` 근처:

바꾸기 전:
```python
    # 캐릭터 앱이 아직 쓰지 않는 새 이름(NEXT_CLIENT_SCREENS — 덩어리 2에서 바뀐다)은 캐릭터 앱 번역 표와 맞추지 않는다 — 이 표만 본다(5c)
    block = re.search(r"export const CLIENT_SCREENS = \{([\s\S]*?)\n\};", screens_src).group(1)
    screens = {(ko, "") for ko in re.findall(r'\w+: "([^"]+)", // loc-key', block)}
    screens |= set(re.findall(r't\("([^"]+)", \{ ctx: "([^"]+)" \}\)', screens_src))
    assert screens == {("일반", ""), ("Windows를 켜면 함께 켜기", ""), ("내 목소리만 듣기", ""), ("마이크", "캐릭터 앱 화면"), ("소리·마이크", ""),
                       ("서버 주소", ""), ("서버 연결", "")}       # 서버 주소·서버 연결 탭 — 기기 연결 탭(5b)
```
바꾼 뒤:
```python
    # 대화 기록 창(옛 '로그')은 덩어리 2 C7에서 예고 표(NEXT_CLIENT_SCREENS)에서 이 표로 왔다 — 예고 표는 없다
    assert "NEXT_CLIENT_SCREENS" not in screens_src
    block = re.search(r"export const CLIENT_SCREENS = \{([\s\S]*?)\n\};", screens_src).group(1)
    screens = {(ko, "") for ko in re.findall(r'\w+: "([^"]+)", // loc-key', block)}
    screens |= set(re.findall(r't\("([^"]+)", \{ ctx: "([^"]+)" \}\)', screens_src))
    assert screens == {("일반", ""), ("Windows를 켜면 함께 켜기", ""), ("내 목소리만 듣기", ""), ("마이크", "캐릭터 앱 화면"), ("소리·마이크", ""),
                       ("서버 주소", ""), ("서버 연결", ""), ("대화 기록", "")}       # 서버 주소·서버 연결 탭 — 기기 연결 탭(5b), 대화 기록 창 — 기억 탭(덩어리 2 C7)
```

편집 `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` — «기록 창' — client_screens.js NEXT_CLIENT_SC»:

바꾸기 전:
```python
    기록 창' — client_screens.js NEXT_CLIENT_SCREENS), 고급 '처리 기록'(경계·추출 위치 줄과 처리 기록 창), 맨 아래 빨간 '초기화'(뽑아낸 기억
```
바꾼 뒤:
```python
    기록 창' — client_screens.js CLIENT_SCREENS), 고급 '처리 기록'(경계·추출 위치 줄과 처리 기록 창), 맨 아래 빨간 '초기화'(뽑아낸 기억
```

편집 `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` — «"t(NEXT_CLIENT_SCREENS.chatHistory)", '<»:

바꾸기 전:
```python
                   "t(NEXT_CLIENT_SCREENS.chatHistory)", '<span id="mem-session-status" class="muted" role="status"></span>',
```
바꾼 뒤:
```python
                   "t(CLIENT_SCREENS.chatHistory)", '<span id="mem-session-status" class="muted" role="status"></span>',
```

편집 `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` — `NEXT_CLIENT_SCREENS` 근처:

바꾸기 전:
```python
    assert "export const NEXT_CLIENT_SCREENS = {" in screens and 'chatHistory: "대화 기록", // loc-key' in screens
    terms_path = os.path.join(os.path.dirname(__file__), "..", "..", "..", "scripts", "ui", "terms.json")
    with open(terms_path, encoding="utf-8") as f:
        glossary = {g["ko"]: g["en"] for g in json.load(f)["glossary"]}
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        en = {e["ko"]: e["en"] for e in json.load(f)["entries"] if not e.get("ctx")}
    assert en["대화 기록"].lower() == glossary["대화 기록"].lower(), "캐릭터 앱이 아직 쓰지 않는 새 이름의 영어는 용어 사전 그대로"
```
바꾼 뒤:
```python
    # 캐릭터 앱이 덩어리 2 C7에서 이 이름(트레이 '대화 기록')을 쓰게 되어 CLIENT_SCREENS로 옮겼다 — 영어는 캐릭터 앱 번역 표와 같은지 위 캐릭터 앱 화면 이름 검사가 본다
    assert 'chatHistory: "대화 기록", // loc-key' in screens and "NEXT_CLIENT_SCREENS" not in screens
```

편집 `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` — «'import { fillMore, moreHtml } from "../»:

바꾸기 전:
```python
                   'import { fillMore, moreHtml } from "../details.js";', 'import { NEXT_CLIENT_SCREENS } from "../client_screens.js";'):
```
바꾼 뒤:
```python
                   'import { fillMore, moreHtml } from "../details.js";', 'import { CLIENT_SCREENS } from "../client_screens.js";'):
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.TrayMenuModelTests|OpenMascotAI.Layout.Tests.StatusLightLabelsTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c7c8_t2_red.xml", "-logFile", "$Proj\Logs\c7c8_t2_red.log")
Read-TestRun "$Proj\Logs\c7c8_t2_red.xml"
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
```

Expected: 컴파일은 된다(테스트가 없앨 칸을 부르지 않는다) — `total=45 passed=14 failed=31`(무거운 확인의 실제 수): `TrayMenuModelTests`의 대부분(26개)(빈 동작에 `OpenPassword`가 없어 `Build`가 '비밀번호 관리' 항목에서 `InvalidOperationException`을 던진다 — 던짐을 기대하는 테스트도 메시지의 항목 이름이 달라 실패한다)과 `PureUiTextDumpTests.DumpPureModelTexts_KoreanAndEnglish`(같은 까닭), `StatusLightLabelsTests`의 목소리 줄 테스트 넷. 다른 클래스의 실패는 없다. 관리 패널 정적 테스트는 `3 failed, 206 passed` — `test_listen_card_basic_and_advanced_details`(캐릭터 앱 화면 표에 '대화 기록'이 없고 예고 표가 있다)·`test_memory_tab_cards_follow_the_spec`(기억 탭이 아직 `t(NEXT_CLIENT_SCREENS.chatHistory)`)·`test_memory_tab_results_focus_and_late_answers`(기억 탭의 import 줄).

- [ ] **Step 3: 구현**

트레이 표 — 이름, 잠금·비밀번호 한 항목, `OpenPassword` 없앰, 주석:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs` — «// UiRuntimeBootstrap.Tray가 TrayMenuActi»:

바꾸기 전:
```csharp
// UiRuntimeBootstrap.Tray가 TrayMenuActions를 채워 Build를 부르고, Windows/Tray/TrayIconService(Win32 메뉴)와 ContextMenuModel(우클릭 메뉴)이 같은 항목을 그린다.
// EN: Win32-independent tray menu table (order, labels, lock-time enable rules) plus the delegate bundle.
```
바꾼 뒤:
```csharp
// UiRuntimeBootstrap.Tray가 TrayMenuActions를 채워 Build를 부르고, Windows/Tray/TrayIconService(Win32 메뉴)와 ContextMenuModel(우클릭 메뉴)이 같은 항목을 그린다.
// 이름은 스펙 2026-10-16 character-app-ui §6(캐릭터 앱 C7): 로그 → 대화 기록, 조용한 모드 → 목소리 끄기, 30분·1시간 조용히 → 먼저 말 걸기 30분·1시간 쉬기,
// 마스코트 표시 → 캐릭터 보이기, 잠금 + 비밀번호 관리 → 잠금·비밀번호(한 항목 — 합친 잠금 탭), 설정 초기화 → 설정 초기화…(창이 열린다), 재시작 → 앱 다시 시작.
// 7묶음 순서·잠금 중 회색 규칙은 그대로다(23항목 → 22항목).
// EN: Win32-independent tray menu table (order, labels, lock-time enable rules) plus the delegate bundle.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs` — «/// <summary>그릴 때마다 묻는 표시 문구(선택) — "30분 »:

바꾸기 전:
```csharp
        /// <summary>그릴 때마다 묻는 표시 문구(선택) — "30분 조용히 (12분 남음)"처럼 상태에 따라 바뀌는 항목(F13). null이면 Label 그대로.
```
바꾼 뒤:
```csharp
        /// <summary>그릴 때마다 묻는 표시 문구(선택) — "먼저 말 걸기 30분 쉬기 (12분 남음)"처럼 상태에 따라 바뀌는 항목(F13). null이면 Label 그대로.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs` — «/// <summary>설정창·로그창 열기.</summary>»:

바꾸기 전:
```csharp
        /// <summary>설정창·로그창 열기.</summary>
        public Action OpenSettings, OpenLogs;
        /// <summary>'마스코트 표시' 토글(C10) — 창을 숨기거나 다시 보이게 한다. 숨긴 뒤에는 트레이가 유일한 복구 경로라 잠금 중에도 막지 않는다.
        /// 자비스 'mascot hide/show'와 같은 상태(창이 보이는가)를 쓴다 — 체크 상태는 MascotVisible이 준다.</summary>
        public Action ToggleMascot;
        /// <summary>마스코트 창이 지금 보이는가 — '마스코트 표시' 체크 상태 소스(그릴 때마다 평가).</summary>
        public Func<bool> MascotVisible;
        /// <summary>화면 밖으로 사라진 캐릭터를 지금 화면 중앙으로 — 크기는 유지하고 위치는 저장한다
        /// (표시 모니터 전환 등으로 캐릭터를 잃었을 때의 복구 경로, 스펙 2026-09-14 monitor-switch-recenter §4-4).</summary>
        public Action CenterMascot;
        /// <summary>캐릭터 위치와 크기를 처음으로(배율 1, 화면 중앙) — 로그창 말풍선 우클릭 '위치·크기 초기화'와 같은 동작(C12).
        /// 위치·배율을 설정 파일에 기록하므로 잠금 중에는 막는다.</summary>
        public Action ResetPlacement;
        /// <summary>새 대화 시작(보고서 F3) — 확인 카드를 띄운다. 새 세션을 여는 동작(이전 대화는 로그 창 목록에 남는다)이라 잠금 중에는 막는다(위치·크기 초기화와 같은 규칙).</summary>
        public Action StartNewConversation;
        /// <summary>조용한 모드(보고서 F10) — 목소리만 끄고 글·표정은 그대로. 설정 파일에 기록하므로 잠금 중에는 막는다. 체크 상태는 QuietOn.</summary>
        public Action ToggleQuiet;
        /// <summary>조용한 모드 체크 상태 소스(그릴 때마다 평가).</summary>
```
바꾼 뒤:
```csharp
        /// <summary>설정 창·대화 기록 창 열기.</summary>
        public Action OpenSettings, OpenLogs;
        /// <summary>'캐릭터 보이기' 토글(C10 — 옛 이름 '마스코트 표시') — 창을 숨기거나 다시 보이게 한다. 숨긴 뒤에는 트레이가 유일한 복구 경로라 잠금 중에도 막지 않는다.
        /// 자비스 'mascot hide/show'와 같은 상태(창이 보이는가)를 쓴다 — 체크 상태는 MascotVisible이 준다.</summary>
        public Action ToggleMascot;
        /// <summary>캐릭터 창이 지금 보이는가 — '캐릭터 보이기' 체크 상태 소스(그릴 때마다 평가).</summary>
        public Func<bool> MascotVisible;
        /// <summary>화면 밖으로 사라진 캐릭터를 지금 화면 중앙으로 — 크기는 유지하고 위치는 저장한다
        /// (표시 모니터 전환 등으로 캐릭터를 잃었을 때의 복구 경로, 스펙 2026-09-14 monitor-switch-recenter §4-4).</summary>
        public Action CenterMascot;
        /// <summary>캐릭터 위치와 크기를 처음으로(배율 1, 화면 중앙) — 대화 기록 창 말풍선 우클릭 '위치·크기 초기화'와 같은 동작(C12).
        /// 위치·배율을 설정 파일에 기록하므로 잠금 중에는 막는다.</summary>
        public Action ResetPlacement;
        /// <summary>새 대화 시작(보고서 F3) — 확인 없이 새 세션을 연다(이전 대화는 대화 기록 창 왼쪽 목록에 남는다 — 캐릭터 앱 C6). 잠금 중에는 막는다(위치·크기 초기화와 같은 규칙).</summary>
        public Action StartNewConversation;
        /// <summary>'목소리 끄기'(보고서 F10 — 옛 이름 '조용한 모드') — 목소리만 끄고 글·표정은 그대로. 설정 파일에 기록하므로 잠금 중에는 막는다. 체크 상태는 QuietOn.</summary>
        public Action ToggleQuiet;
        /// <summary>'목소리 끄기' 체크 상태 소스(그릴 때마다 평가).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs` — «/// <summary>잠금·가이드·About·비밀번호 관리·설정 초기화»:

바꾸기 전:
```csharp
        /// <summary>잠금·가이드·About·비밀번호 관리·설정 초기화·업데이트·재시작·종료.</summary>
        public Action OpenLock, OpenGuide, OpenAbout, OpenPassword, ResetSettings, OpenUpdate, Restart, Quit;
```
바꾼 뒤:
```csharp
        /// <summary>잠금·비밀번호(합친 잠금 탭)·도움말·정보·설정 초기화…·업데이트·앱 다시 시작·종료.</summary>
        public Action OpenLock, OpenGuide, OpenAbout, ResetSettings, OpenUpdate, Restart, Quit;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs` — «/// <summary>항목 목록을 만든다(CommandId는 1부터 순»:

바꾸기 전:
```csharp
        /// <summary>항목 목록을 만든다(CommandId는 1부터 순번). 잠금 중에는 재시작·종료·마스코트 표시만 활성.
```
바꾼 뒤:
```csharp
        /// <summary>항목 목록을 만든다(CommandId는 1부터 순번). 잠금 중에는 앱 다시 시작·종료·캐릭터 보이기만 활성.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs` — «// 잠금 중에도 살아 있어야 하는 항목(재시작·종료) — 잠금 상태는 »:

바꾸기 전:
```csharp
            // 잠금 중에도 살아 있어야 하는 항목(재시작·종료) — 잠금 상태는 settings.json에
            // 남으므로 재기동해도 잠긴 채 돌아온다(우회가 아니다).
            TrayMenuItem Always(string label, Action run) =>
                new() { Kind = TrayItemKind.Action, CommandId = ++id, Label = label, Execute = run };
            // 잠금 중에도 살아 있어야 하는 토글(마스코트 표시) — 창이 숨으면 우클릭 메뉴에 닿을 수 없어 트레이가 유일한 복구 경로다.
```
바꾼 뒤:
```csharp
            // 잠금 중에도 살아 있어야 하는 항목(앱 다시 시작·종료) — 잠금 상태는 settings.json에
            // 남으므로 재기동해도 잠긴 채 돌아온다(우회가 아니다).
            TrayMenuItem Always(string label, Action run) =>
                new() { Kind = TrayItemKind.Action, CommandId = ++id, Label = label, Execute = run };
            // 잠금 중에도 살아 있어야 하는 토글(캐릭터 보이기) — 창이 숨으면 우클릭 메뉴에 닿을 수 없어 트레이가 유일한 복구 경로다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs` — «Act(Loc.T("로그"), a.OpenLogs),»:

바꾸기 전:
```csharp
                Act(Loc.T("로그"), a.OpenLogs),
                // 도움말 탭을 연다 — 탭과 같은 이름(스펙 2026-10-16 character-app-ui §3-8 '탭·트레이 이름만 도움말', 옛 '가이드' — 캐릭터 앱 C4d). 다른 트레이 이름은 C7.
                Act(Loc.T("도움말"), a.OpenGuide),
                Sep(),
                // ── 대화 ──
                // 새 대화 시작(F3) — 확인 카드 뒤 새 세션을 연다(이전 대화는 로그 창 목록에 남는다). 잠금 중에는 막는다.
```
바꾼 뒤:
```csharp
                // 대화 기록 창(옛 이름 '로그' — 창 제목과 같은 이름, 스펙 §6·용어 사전)
                Act(Loc.T("대화 기록"), a.OpenLogs),
                // 도움말 탭을 연다 — 탭과 같은 이름(스펙 2026-10-16 character-app-ui §3-8 '탭·트레이 이름만 도움말', 옛 '가이드' — 캐릭터 앱 C4d)
                Act(Loc.T("도움말"), a.OpenGuide),
                Sep(),
                // ── 대화 ──
                // 새 대화 시작(F3) — 확인 없이 새 세션을 연다(이전 대화는 대화 기록 창 왼쪽 목록에 남는다 — 캐릭터 앱 C6). 잠금 중에는 막는다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs` — «// 조용한 모드(F10) — 목소리만 끈다(듣기·말하기 짝이라 마이크 »:

바꾸기 전:
```csharp
                // 조용한 모드(F10) — 목소리만 끈다(듣기·말하기 짝이라 마이크 바로 아래). 이름은 서버 설명서(tts-filter-rag.md) 그대로.
                Tog(Loc.T("조용한 모드"), a.ToggleQuiet, a.QuietOn),
                Tog(Loc.T("리얼톡"), a.ToggleRealTalk, a.RealTalkOn),
            };
            // 일시 방해 금지(F13) — 리얼톡 캡처와 알림 발화를 잠시 쉰다(먼저 말 걸기 쪽이라 리얼톡 바로 아래, SnoozeOptions 순서). 조용한 모드(목소리만 끔)와는 다른 기능이다.
```
바꾼 뒤:
```csharp
                // 목소리 끄기(F10 — 옛 이름 '조용한 모드') — 목소리만 끈다(듣기·말하기 짝이라 마이크 바로 아래). '30분 조용히'(먼저 말 걸기만 쉼)와 같은 말로 다른 일을 해
                // 헷갈렸다 — 하는 일 그대로의 이름(스펙 §6)
                Tog(Loc.T("목소리 끄기"), a.ToggleQuiet, a.QuietOn),
                Tog(Loc.T("리얼톡"), a.ToggleRealTalk, a.RealTalkOn),
            };
            // 일시 방해 금지(F13) — 리얼톡 캡처와 알림 발화를 잠시 쉰다(먼저 말 걸기 쪽이라 리얼톡 바로 아래, SnoozeOptions 순서). 목소리 끄기(목소리만 끔)와는 다른 기능이다 —
            // 이름도 상태등 줄("먼저 말 걸기: 쉬는 중 (n분 남음)")과 같은 '먼저 말 걸기 … 쉬기'(스펙 §6)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs` — «// 체크 표시 토글(C10) — 숨김 ↔ 표시. 잠금 중에도 살려 둔다»:

바꾸기 전:
```csharp
                // 체크 표시 토글(C10) — 숨김 ↔ 표시. 잠금 중에도 살려 둔다: 창이 숨겨진 채 잠기면 트레이가 유일한
                // 복구 경로다. 창을 다시 보이게 해도 보이는 건 잠금 패널이므로 우회가 아니다.
                AlwaysTog(Loc.T("마스코트 표시"), a.ToggleMascot, a.MascotVisible),
                // 위치를 설정 파일에 기록하므로 잠금 중에는 막는다(마스코트 표시와 달리 복구 필수 경로가 아니다).
                Act(Loc.T("가운데로 불러오기"), a.CenterMascot),
                // 크기까지 처음으로(C12) — 로그창 말풍선 우클릭에만 있어 찾기 어려웠다. 캐릭터 우클릭 메뉴는 이 표를 그대로 쓰므로
                // (2026-08-19 설계 "트레이와 동일 구성 유지") 트레이에 두면 캐릭터 메뉴에도 생긴다. 로그창 우클릭에도 남긴다.
                Act(Loc.T("위치·크기 초기화"), a.ResetPlacement),
                // 상태등 도킹 방향 — 설정 창에 칸이 없는 트레이 전용 토글이라 메뉴에 남긴다.
                Tog(Loc.T("상태등 왼쪽에 표시"), a.ToggleDockLeft, a.DockLeft),
                Sep(),
                // ── 관리 ──
                // 최종 리뷰: NavFooter(잠금 버튼)가 트레이 폴백 전용이 되면서 잠금
                // 메뉴(LockDimmer: 잠금 실행/부팅 잠금)의 정식 진입점은 트레이 —
                // 보안 액션이라 그룹 첫 항목에 배치(비밀번호 관리가 짝으로 바로 아래).
                Act(Loc.T("잠금"), a.OpenLock),
                Act(Loc.T("비밀번호 관리"), a.OpenPassword),
                Act(Loc.T("업데이트"), a.OpenUpdate),
                // 정보 탭을 연다 — 탭과 같은 이름(옛 영어 고정 'About me' — 번역도 거치지 않았다, 스펙 §1·§6, 캐릭터 앱 C4d)
                Act(Loc.T("정보"), a.OpenAbout),
                // 4차 F3: 전원 메뉴 진입점(NavFooter)이 트레이 폴백 전용이 되면서
                // 트레이가 초기화의 상시 경로 — 델리게이트는 기존 확인 팝업 표시.
                // 되돌릴 수 없는 동작이라 자주 누르는 항목(업데이트·도움말) 옆을 피해 묶음 맨 아래에 둔다.
                Act(Loc.T("설정 초기화"), a.ResetSettings),
                Sep(),
                Always(Loc.T("재시작"), a.Restart),
```
바꾼 뒤:
```csharp
                // 체크 표시 토글(C10 — 옛 이름 '마스코트 표시') — 숨김 ↔ 표시. 잠금 중에도 살려 둔다: 창이 숨겨진 채 잠기면 트레이가 유일한
                // 복구 경로다. 창을 다시 보이게 해도 보이는 건 잠금 패널이므로 우회가 아니다.
                AlwaysTog(Loc.T("캐릭터 보이기"), a.ToggleMascot, a.MascotVisible),
                // 위치를 설정 파일에 기록하므로 잠금 중에는 막는다(캐릭터 보이기와 달리 복구 필수 경로가 아니다).
                Act(Loc.T("가운데로 불러오기"), a.CenterMascot),
                // 크기까지 처음으로(C12) — 대화 기록 창 말풍선 우클릭에만 있어 찾기 어려웠다. 캐릭터 우클릭 메뉴는 이 표를 그대로 쓰므로
                // (2026-08-19 설계 "트레이와 동일 구성 유지") 트레이에 두면 캐릭터 메뉴에도 생긴다. 대화 기록 창 우클릭에도 남긴다.
                Act(Loc.T("위치·크기 초기화"), a.ResetPlacement),
                // 상태등 도킹 방향 — 설정 창에 칸이 없는 트레이 전용 토글이라 메뉴에 남긴다.
                Tog(Loc.T("상태등 왼쪽에 표시"), a.ToggleDockLeft, a.DockLeft),
                Sep(),
                // ── 관리 ──
                // 잠금·비밀번호 — 합친 잠금 탭(잠그기·앱을 켤 때 잠그기·비밀번호 바꾸기)을 연다. 옛 '잠금'·'비밀번호 관리' 둘이 같은 탭을 열었다(스펙 §6 —
                // 탭만 여는 항목은 탭 이름 그대로). 보안 항목이라 묶음 첫 자리.
                Act(Loc.T("잠금·비밀번호"), a.OpenLock),
                Act(Loc.T("업데이트"), a.OpenUpdate),
                // 정보 탭을 연다 — 탭과 같은 이름(옛 영어 고정 'About me' — 번역도 거치지 않았다, 스펙 §1·§6, 캐릭터 앱 C4d)
                Act(Loc.T("정보"), a.OpenAbout),
                // 일반 탭 맨 아래 '설정 초기화' 빨간 카드가 보이게 연다 — 되돌릴 수 없는 일의 입구라 말줄임표로 '창이 열린다'를 보인다(스펙 §6).
                // 자주 누르는 항목(업데이트·도움말) 옆을 피해 묶음 맨 아래에 둔다.
                Act(Loc.T("설정 초기화…"), a.ResetSettings),
                Sep(),
                // 앱 다시 시작·종료 — 확인을 붙이지 않는다(설정은 저장돼 있고 다시 켜면 그대로다 — 스펙 §6·§9-3)
                Always(Loc.T("앱 다시 시작"), a.Restart),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs` — `SnoozeLabel` 근처:

바꾸기 전:
```csharp
        /// </summary>
        public static string SnoozeLabel(int minutes, int remainingMinutes)
        {
            if (minutes >= 60)
                return remainingMinutes > 0 ? Loc.F("1시간 조용히 ({0}분 남음)", remainingMinutes) : Loc.T("1시간 조용히");
            return remainingMinutes > 0 ? Loc.F("30분 조용히 ({0}분 남음)", remainingMinutes) : Loc.T("30분 조용히");
        }

        /// <summary>일시 방해 금지를 켜거나 끈 뒤의 짧은 안내(번역) — 무엇을 쉬는지(리얼톡·알림 먼저 말 걸기) 적는다. 조용한 모드(목소리)와 헷갈리지 않게.</summary>
```
바꾼 뒤:
```csharp
        /// 이름은 무엇을 쉬는지 그대로 — '먼저 말 걸기 … 쉬기'(상태등 줄 "먼저 말 걸기: 쉬는 중"과 같은 말, 스펙 §6 — 옛 '30분·1시간 조용히').
        /// </summary>
        public static string SnoozeLabel(int minutes, int remainingMinutes)
        {
            if (minutes >= 60)
                return remainingMinutes > 0 ? Loc.F("먼저 말 걸기 1시간 쉬기 ({0}분 남음)", remainingMinutes) : Loc.T("먼저 말 걸기 1시간 쉬기");
            return remainingMinutes > 0 ? Loc.F("먼저 말 걸기 30분 쉬기 ({0}분 남음)", remainingMinutes) : Loc.T("먼저 말 걸기 30분 쉬기");
        }

        /// <summary>일시 방해 금지를 켜거나 끈 뒤의 짧은 안내(번역) — 무엇을 쉬는지(리얼톡·알림 먼저 말 걸기) 적는다. 목소리 끄기(목소리)와 헷갈리지 않게.</summary>
```

배선 — `OpenPassword` 빼기, 주석의 이름:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs` — «// UiRuntimeBootstrap의 트레이 조각 — TrayMenu»:

바꾸기 전:
```csharp
// UiRuntimeBootstrap의 트레이 조각 — TrayMenuActions 델리게이트 묶음(잠금 가드·토글 상태 소스·종료/재시작·마스코트 표시 토글·
// 새 대화 시작 확인 카드·조용한 모드, K8 · 화면 캡처(전역 핫키와 같은 경로)·30분/1시간 조용히(일시 방해 금지), K9)을
```
바꾼 뒤:
```csharp
// UiRuntimeBootstrap의 트레이 조각 — TrayMenuActions 델리게이트 묶음(잠금 가드·토글 상태 소스·종료/앱 다시 시작·캐릭터 보이기 토글·
// 새 대화 시작(확인 없이)·목소리 끄기, K8 · 화면 캡처(전역 핫키와 같은 경로)·먼저 말 걸기 30분/1시간 쉬기(일시 방해 금지), K9 — 이름은 캐릭터 앱 C7)을
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs` — «/// - 설정: SettingController.OpenOrFocus(»:

바꾸기 전:
```csharp
        /// - 설정: SettingController.OpenOrFocus(열려 있으면 앞으로 가져오기만 — 토글로 닫으며 편집을 버리던 동작 제거, C3) / 로그: LogController.OnLogs
        /// - 마이크: StreamingSampleMic.OnButtonPressed, 상태 = IsRunning
        /// - 리얼톡: SettingController.OnClickRealTalk, 상태 = RuntimeState.IsRealTalk
        /// - 생각 모드: ToggleManager.IsThink, 상태 = RuntimeState.IsThink
        /// - 잠금·도움말·정보·업데이트: 설정 창의 그 탭을 연다(OpenTab → SettingController.OpenAtTabRevealing — 열려 있으면 탭만 바꾼다, 잠겨 있으면 무동작)
        /// - 비밀번호·설정 초기화: 그 카드가 든 탭을 열고 카드가 보이게 스크롤한다(잠금 탭 '비밀번호 바꾸기'·일반 탭 맨 아래 '설정 초기화' 카드 —
        ///   OpenAtTabRevealing → Widgets.InlineConfirmCard.Reveal). 트레이는 옛 팝업(잠금 메뉴·가이드·About me·비밀번호 변경·초기화 확인)을 열지 않는다
        ///   (2026-10 탭 재구성 — 초기화·잠금 알림 팝업을 여는 죽은 길은 캐릭터 앱 C6에서 지웠다, C4cd 검토 후속 M3)
        /// - 가운데로 불러오기: CharacterDragController.ResetPlacement (스케일 유지)
        /// - 위치·크기 초기화: 로그창 말풍선 우클릭과 같은 델리게이트(배율 1 + 중앙, C12)
        /// - 새 대화 시작: 확인 없이 ServerClient.RequestNewConversation(F3 — 캐릭터 앱 C6, 스펙 2026-10-16 character-app-ui §9-4)
        /// - 조용한 모드: settings misc.quietMode 직접 기록 + 저장, 상태 = 같은 값(F10)
        /// - 화면 캡처: Capture.GlobalHotkey.RequestAfter(ScreenCapture) — 전역 핫키 '화면 캡처'와 같은 경로(F8/C9)
        /// - 30분·1시간 조용히: settings doNotDisturb.snoozeUntilUtcTicks·snoozeMinutes 직접 기록 + 저장, 체크·남은 시간 = 같은 값(F13)
        /// - 종료: ProgramShutdown.QuitGame(true) 즉시 종료 — 트레이 관례 유지
        /// - 재시작: 새 프로세스 기동(Process.Start) 성공 시에만 기존 종료 경로 호출
```
바꾼 뒤:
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
        /// - 목소리 끄기(옛 '조용한 모드'): settings misc.quietMode 직접 기록 + 저장, 상태 = 같은 값(F10)
        /// - 화면 캡처: Capture.GlobalHotkey.RequestAfter(ScreenCapture) — 전역 핫키 '화면 캡처'와 같은 경로(F8/C9)
        /// - 먼저 말 걸기 30분·1시간 쉬기(옛 '30분·1시간 조용히'): settings doNotDisturb.snoozeUntilUtcTicks·snoozeMinutes 직접 기록 + 저장, 체크·남은 시간 = 같은 값(F13)
        /// - 종료: ProgramShutdown.QuitGame(true) 즉시 종료 — 트레이 관례 유지
        /// - 앱 다시 시작: 새 프로세스 기동(Process.Start) 성공 시에만 기존 종료 경로 호출
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs` — «// 아래에서 만드는 트레이 — '마스코트 표시'가 숨기기 전에 트레이가»:

바꾸기 전:
```csharp
            // 아래에서 만드는 트레이 — '마스코트 표시'가 숨기기 전에 트레이가 실제로 설치됐는지 본다(람다가 나중 대입을 잡는다).
```
바꾼 뒤:
```csharp
            // 아래에서 만드는 트레이 — '캐릭터 보이기'가 숨기기 전에 트레이가 실제로 설치됐는지 본다(람다가 나중 대입을 잡는다).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs` — «// '마스코트 표시' 토글(C10) — 숨김 ↔ 표시. 창이 숨으면 화»:

바꾸기 전:
```csharp
                // '마스코트 표시' 토글(C10) — 숨김 ↔ 표시. 창이 숨으면 화면에 누를 것이 없어 트레이가 확실한 복구 경로다.
```
바꾼 뒤:
```csharp
                // '캐릭터 보이기' 토글(C10 — 옛 '마스코트 표시') — 숨김 ↔ 표시. 창이 숨으면 화면에 누를 것이 없어 트레이가 확실한 복구 경로다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs` — «// 크기까지 처음으로(배율 1 + 중앙) — 로그창 말풍선 우클릭과 같»:

바꾸기 전:
```csharp
                // 크기까지 처음으로(배율 1 + 중앙) — 로그창 말풍선 우클릭과 같은 델리게이트(C12). 위치·배율을 저장하므로 잠금 중엔 막는다.
                ResetPlacement = () => { if (unlocked()) resetPlacement?.Invoke(); },
                // 새 대화 시작(F3) — 확인 카드 → new_conversation. 새 세션을 여는 동작(이전 대화는 로그 창 목록에 남는다)이라 잠금 중엔 막는다(위치·크기 초기화와 같은 규칙).
                StartNewConversation = () => { if (unlocked()) BeginNewConversation(gm, server); },
                // 조용한 모드(F10) — 목소리만 끈다. 설정창 밖 기록이라 Current에 쓰고 바로 저장한다(SettingsService.CarryOverExternalFields가 이월).
```
바꾼 뒤:
```csharp
                // 크기까지 처음으로(배율 1 + 중앙) — 대화 기록 창 말풍선 우클릭과 같은 델리게이트(C12). 위치·배율을 저장하므로 잠금 중엔 막는다.
                ResetPlacement = () => { if (unlocked()) resetPlacement?.Invoke(); },
                // 새 대화 시작(F3) — 확인 없이 new_conversation(캐릭터 앱 C6). 새 세션을 여는 동작(이전 대화는 대화 기록 창 왼쪽 목록에 남는다)이라 잠금 중엔 막는다(위치·크기 초기화와 같은 규칙).
                StartNewConversation = () => { if (unlocked()) BeginNewConversation(gm, server); },
                // 목소리 끄기(F10 — 옛 '조용한 모드') — 목소리만 끈다. 설정창 밖 기록이라 Current에 쓰고 바로 저장한다(SettingsService.CarryOverExternalFields가 이월).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs` — «// 30분·1시간 조용히(F13) — 같은 길이로 켜 둔 상태면 풀고,»:

바꾸기 전:
```csharp
                // 30분·1시간 조용히(F13) — 같은 길이로 켜 둔 상태면 풀고, 아니면 지금부터 그 길이만큼 리얼톡·알림 선톡을 쉰다. 설정창 밖 기록이라 Current에 쓰고
                // 바로 저장한다(SettingsService.CarryOverExternalFields가 이월). 편집 중인 Draft에도 같이 반영해야 확인 때 되돌아가지 않는다(조용한 모드와 같은 규칙).
```
바꾼 뒤:
```csharp
                // 먼저 말 걸기 30분·1시간 쉬기(F13) — 같은 길이로 켜 둔 상태면 풀고, 아니면 지금부터 그 길이만큼 리얼톡·알림 선톡을 쉰다. 설정창 밖 기록이라 Current에 쓰고
                // 바로 저장한다(SettingsService.CarryOverExternalFields가 이월). 편집 중인 Draft에도 같이 반영해야 확인 때 되돌아가지 않는다(목소리 끄기와 같은 규칙).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs` — «// 2026-10 탭 재구성(스펙 2026-10-16 character»:

바꾸기 전:
```csharp
                // 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-4): 비밀번호는 잠금 탭의 '비밀번호 바꾸기' 카드, 설정 초기화는 일반 탭 맨 아래
                // 빨간 카드 — 탭을 연 뒤 그 카드가 보이게 스크롤한다. 메뉴 항목 이름·묶음(잠금·비밀번호 한 항목 등)은 트레이 단계(C7)가 바꾼다.
                OpenLock = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Lock),
                OpenGuide = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Guide),
                OpenAbout = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.About),
                OpenPassword = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Lock, OpenMascotAI.Settings.SettingsLayoutSpec.PasswordCardId),
```
바꾼 뒤:
```csharp
                // 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-4): '잠금·비밀번호'는 합친 잠금 탭(맨 위 — 잠그기 카드 아래 '비밀번호 바꾸기' 카드),
                // '설정 초기화…'는 일반 탭 맨 아래 빨간 카드 — 탭을 연 뒤 그 카드가 보이게 스크롤한다(이름·묶음은 캐릭터 앱 C7 — 스펙 §6).
                OpenLock = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Lock),
                OpenGuide = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Guide),
                OpenAbout = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.About),
```

탭을 여는 트레이 항목('잠금·비밀번호'·'업데이트'·'정보'·'설정 초기화…' — `OpenAtTabRevealing` → `OpenAtTab`)은 설정 창이 이미 열려 있으면 탭만 바꾸고 창을 앞으로 가져오지 않았다 — 대화 기록·표정·모션 창 뒤에 숨은 설정 창이면 아무 일도 없는 것처럼 보인다(트레이 '설정'은 `OpenOrFocus`라 앞으로 온다; 계획을 검증한 실빌드의 닫기 확인 그림 `c_ko_11_confirmpreview_resetclose-esc`가 앞 미리보기의 대화 기록 창에 가렸다). `OpenAtTab`이 `OpenOrFocus`를 쓴다 (닫힌 창은 전처럼 열고, 열린 창은 맨 앞으로 — `DraggableWindow.BringToFront`, 팝업·잠금 경계는 그대로):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Tabs.cs` — `OpenAtTab` 근처:

바꾸기 전:
```csharp
        /// 이미 열려 있으면 탭만 바꾼다(토글식 OnSettings를 그대로 쓰면 닫혀버린다).</summary>
        public void OpenAtTab(int tabIndex)
        {
            if (!SettingsOpen) OnSettings();
```
바꾼 뒤:
```csharp
        /// 이미 열려 있으면 맨 앞으로 가져와 탭만 바꾼다(토글식 OnSettings를 그대로 쓰면 닫혀버린다 — OpenOrFocus). 앞으로 가져오지 않으면 대화 기록·표정·모션 창
        /// 뒤에 숨은 설정 창의 탭만 바뀌어 트레이 '잠금·비밀번호'·'설정 초기화…'가 아무 일도 하지 않는 것처럼 보였다(캐릭터 앱 C7 실빌드).</summary>
        public void OpenAtTab(int tabIndex)
        {
            OpenOrFocus();
```

상태등 목소리 줄:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/StatusLightLabels.cs` — `QuietLine` 근처:

바꾸기 전:
```csharp
        /// <summary>조용한 모드(보고서 F10)일 때 서버 등 라벨에 덧붙이는 줄.</summary>
        public static string QuietLine => Loc.T("목소리: 꺼짐(조용한 모드)");

        /// <summary>끊겼을 때의 서버 등 줄 — 짧은 원인 한 줄(서버 연결 탭 상태 줄과 같은 말, 스펙 2026-10-16 character-app-ui §8-6)이 있으면 "서버: 연결 끊김 — {원인}".</summary>
        public static string Disconnected(string causeLine)
            => string.IsNullOrEmpty(causeLine) ? Server(ServerLink.Disconnected) : Loc.F("서버: 연결 끊김 — {0}", causeLine);

        /// <summary>
        /// 서버 등 호버 라벨 — 연결 상태 줄 아래에 조용한 모드 줄(켰을 때만)과 외부 전송 줄(연결됐고 서버가 알려 줬을 때만,
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 트레이 '목소리 끄기'(보고서 F10 — 옛 이름 '조용한 모드')를 켰을 때 서버 등 라벨에 덧붙이는 줄 — 목소리가 꺼졌다는 사실만(스펙 2026-10-16 character-app-ui §5-2,
        /// 캐릭터 앱 C7 — 트레이 항목 이름이 끈 곳을 말한다).
        /// </summary>
        public static string QuietLine => Loc.T("목소리: 꺼짐");

        /// <summary>끊겼을 때의 서버 등 줄 — 짧은 원인 한 줄(서버 연결 탭 상태 줄과 같은 말, 스펙 2026-10-16 character-app-ui §8-6)이 있으면 "서버: 연결 끊김 — {원인}".</summary>
        public static string Disconnected(string causeLine)
            => string.IsNullOrEmpty(causeLine) ? Server(ServerLink.Disconnected) : Loc.F("서버: 연결 끊김 — {0}", causeLine);

        /// <summary>
        /// 서버 등 호버 라벨 — 연결 상태 줄 아래에 목소리 끄기 줄(켰을 때만)과 외부 전송 줄(연결됐고 서버가 알려 줬을 때만,
```

관리 패널 — 캐릭터 앱 화면 표로 옮기고 예고 표를 지운다, 기억 탭의 부름:

편집 `OpenMascotAI_Server/Ui/web/js/client_screens.js` — «// 모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다, 쓰는 곳에서»:

바꾸기 전:
```js
// 모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다, 쓰는 곳에서 t(). 캐릭터 앱이 덩어리 2에서 이름을 바꿀 화면('대화 기록' 창 — 지금
// 이름 '로그')은 맨 아래 NEXT_CLIENT_SCREENS에 둔다(탭별 기본 화면 5c). 아무것도 import하지 않는다.
// 캐릭터 앱 2026-10 탭 재구성(덩어리 2 C2 — 스펙 2026-10-16 character-app-ui §13)으로 설정 창 탭 이름이 바뀌었다: 기타 → 일반, 음성 → 소리·마이크
// (음성 + 사운드), 서버 → 서버 연결. 새 두 이름은 다른 곳의 같은 낱말과 겹치지 않아 문맥 없이 상수로 둔다. 그 탭들의 칸 이름은 덩어리 2 C4c(스펙
// 2026-10-16 character-app-ui §5-3·§13)에서 바뀌었다: 서버 IP → 서버 주소, 시작 시 자동 실행 → Windows를 켜면 함께 켜기.
// 한 낱말 이름(트레이의 '마이크')은 번역 표에서 다른 곳의 같은 낱말과 번역이 섞이지 않게 문맥('캐릭터 앱 화면')을 달아 번역한다 —
// 번역 표 도구(scripts/i18n)는 문맥을 리터럴 t() 호출에서만 뽑고 // loc-key 상수에는 달 수 없어서, 그 이름은 상수가 아니라 wordScreens(t)가 맡는다
// (t는 부르는 쪽이 넘긴다 — 이 모듈은 아무것도 불러오지 않는다).
// 부르는 곳: tabs/monitoring/panel_prefs.js(홈 '켜는 방법' 카드)·tabs/asr.js(목소리·듣기 탭 '듣기' 카드)·tabs/devices/remote.js(기기 연결 탭
// '캐릭터 앱에 넣을 주소'·접속 코드 — 설정 창 '서버 연결' 탭의 '서버 주소' 칸).
```
바꾼 뒤:
```js
// 모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다, 쓰는 곳에서 t(). 아무것도 import하지 않는다.
// 캐릭터 앱 2026-10 탭 재구성(덩어리 2 C2 — 스펙 2026-10-16 character-app-ui §13)으로 설정 창 탭 이름이 바뀌었다: 기타 → 일반, 음성 → 소리·마이크
// (음성 + 사운드), 서버 → 서버 연결. 새 두 이름은 다른 곳의 같은 낱말과 겹치지 않아 문맥 없이 상수로 둔다. 그 탭들의 칸 이름은 덩어리 2 C4c(스펙
// 2026-10-16 character-app-ui §5-3·§13)에서 바뀌었다: 서버 IP → 서버 주소, 시작 시 자동 실행 → Windows를 켜면 함께 켜기.
// 한 낱말 이름(트레이의 '마이크')은 번역 표에서 다른 곳의 같은 낱말과 번역이 섞이지 않게 문맥('캐릭터 앱 화면')을 달아 번역한다 —
// 번역 표 도구(scripts/i18n)는 문맥을 리터럴 t() 호출에서만 뽑고 // loc-key 상수에는 달 수 없어서, 그 이름은 상수가 아니라 wordScreens(t)가 맡는다
// (t는 부르는 쪽이 넘긴다 — 이 모듈은 아무것도 불러오지 않는다).
// 대화 기록 창(옛 이름 '로그')은 덩어리 2 C7(스펙 2026-10-16 character-app-ui §6·§13 — 트레이 '대화 기록')에서 캐릭터 앱이 이 이름을 쓰게 되어 예고 표
// (관리 패널이 새 이름을 먼저 쓰던 자리)에서 이 표로 옮겼다 — 이제 영어도 캐릭터 앱 번역 표와 맞추는 검사를 받는다.
// 부르는 곳: tabs/monitoring/panel_prefs.js(홈 '켜는 방법' 카드)·tabs/asr.js(목소리·듣기 탭 '듣기' 카드)·tabs/devices/remote.js(기기 연결 탭
// '캐릭터 앱에 넣을 주소'·접속 코드 — 설정 창 '서버 연결' 탭의 '서버 주소' 칸)·tabs/memory.js(기억 탭 '대화 목록' 안내 — '대화 기록' 창).
```

편집 `OpenMascotAI_Server/Ui/web/js/client_screens.js` — «serverTab: "서버 연결", // loc-key — 캐릭터 앱 설»:

바꾸기 전:
```js
  serverTab: "서버 연결", // loc-key — 캐릭터 앱 설정 창의 '서버 연결' 탭(옛 서버, 영어 Server connection)
};
```
바꾼 뒤:
```js
  serverTab: "서버 연결", // loc-key — 캐릭터 앱 설정 창의 '서버 연결' 탭(옛 서버, 영어 Server connection)
  chatHistory: "대화 기록", // loc-key — 캐릭터 앱의 대화 기록 창(옛 이름 '로그', 영어 Chat history — 덩어리 2 C7)
};
```

편집 `OpenMascotAI_Server/Ui/web/js/client_screens.js` — `NEXT_CLIENT_SCREENS` 근처:

바꾸기 전:
```js
}

// 캐릭터 앱이 덩어리 2에서 새 이름으로 바꿀 화면(스펙 2026-10-13 control-panel-ui §4-6·§11) — 관리 패널은 스펙대로 새 이름을 먼저 쓴다.
// 캐릭터 앱 번역 표에는 아직 없어 영어는 용어 사전(scripts/ui/terms.json glossary — '대화 기록' = chat history)을 따른다. 캐릭터 앱이
// 이름을 바꾸면 위 CLIENT_SCREENS로 옮긴다(그때부터 영어를 캐릭터 앱 번역 표와 맞추는 검사를 받는다).
// 부르는 곳: tabs/memory.js(기억 탭 '대화 목록' 안내).
export const NEXT_CLIENT_SCREENS = {
  chatHistory: "대화 기록", // loc-key — 캐릭터 앱의 대화 기록 창(지금 이름 '로그', 영어 Log)
};
```
바꾼 뒤:
```js
}
```

편집 `OpenMascotAI_Server/Ui/web/js/tabs/memory.js` — «import { NEXT_CLIENT_SCREENS } from "../»:

바꾸기 전:
```js
import { NEXT_CLIENT_SCREENS } from "../client_screens.js";
```
바꾼 뒤:
```js
import { CLIENT_SCREENS } from "../client_screens.js";
```

편집 `OpenMascotAI_Server/Ui/web/js/tabs/memory.js` — «${t("[이어서 하기]를 누르면 캐릭터 앱의 다음 말부터 그 대화로 이»:

바꾸기 전:
```js
        ${t("[이어서 하기]를 누르면 캐릭터 앱의 다음 말부터 그 대화로 이어집니다(열어 둔 캐릭터 앱의 {0} 창은 다시 여세요). 기억은 모든 대화가 함께 쓰고, 대화를 지우면 그 대화에서 뽑아낸 기억도 지워집니다.", t(NEXT_CLIENT_SCREENS.chatHistory))}
```
바꾼 뒤:
```js
        ${t("[이어서 하기]를 누르면 캐릭터 앱의 다음 말부터 그 대화로 이어집니다(열어 둔 캐릭터 앱의 {0} 창은 다시 여세요). 기억은 모든 대화가 함께 쓰고, 대화를 지우면 그 대화에서 뽑아낸 기억도 지워집니다.", t(CLIENT_SCREENS.chatHistory))}
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.TrayMenuModelTests|OpenMascotAI.Layout.Tests.StatusLightLabelsTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c7c8_t2.xml", "-logFile", "$Proj\Logs\c7c8_t2.log")
Read-TestRun "$Proj\Logs\c7c8_t2.xml"
Show-CompileErrors "$Proj\Logs\c7c8_t2.log"
git grep -n "OpenPassword" -- OpenMascotAI_Client/Assets
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
```

Expected: `total=45 passed=45 failed=0`(TrayMenuModel 30 + StatusLightLabels 14 + PureUiTextDump 1), `error CS` 없음(트레이 배선·런타임 모두 컴파일된다), `OpenPassword` 찾기는 아무것도 찍지 않는다(없앤 칸 — 다른 부름이 남지 않았다), 관리 패널 정적 테스트 `209 passed`(준비와 같은 수).

- [ ] **Step 5: 번역 표 — `sync` 한 번, 채움 하나, 게이트 `--prune`**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +10 −10 → 1028개`, `web: +0 −0 → 1702개`. 지운 것은 옛 트레이 이름 열(로그·조용한 모드·30분 조용히·1시간 조용히(남은 시간 꼴 포함)·마스코트 표시·비밀번호 관리·재시작)과 옛 상태등 줄 "목소리: 꺼짐(조용한 모드)", 더한 것은 아래 채움의 열(대화 기록·도움말·정보·업데이트·종료 등은 이미 있는 키 — '설정 초기화…'는 말줄임표가 붙은 새 키다). 다른 항목이 지워지거나 더해지면 멈추고 보고한다(관리 패널 번역 표는 바뀌지 않는다 — '대화 기록'은 그 표에 이미 있다).

채움 `fill_c7c8_t2_client.json`(영어는 스펙 §5-3 표 그대로 — 상태등의 "Talking first"와 맞춘 "Pause talking first …")

```json
{
 "목소리 끄기": "Mute voice",
 "먼저 말 걸기 30분 쉬기": "Pause talking first for 30 min",
 "먼저 말 걸기 30분 쉬기 ({0}분 남음)": "Pause talking first for 30 min ({0} min left)",
 "먼저 말 걸기 1시간 쉬기": "Pause talking first for 1 hour",
 "먼저 말 걸기 1시간 쉬기 ({0}분 남음)": "Pause talking first for 1 hour ({0} min left)",
 "캐릭터 보이기": "Show character",
 "잠금·비밀번호": "Lock & password",
 "설정 초기화…": "Reset settings…",
 "앱 다시 시작": "Restart app",
 "목소리: 꺼짐": "Voice: off"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c7c8_t2_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 10개 채움`, `[]`, `OK`; 첫 게이트는 종료 코드 1과 '고쳐짐' 일곱 줄 — `old-name|ko|old-mascot-visible||마스코트 표시`, `old-name|ko|old-quiet-mode||목소리: 꺼짐(조용한 모드)`, `old-name|ko|old-quiet-mode||조용한 모드`, `old-name|ko|old-snooze||` + `1시간 조용히`·`1시간 조용히 ({0}분 남음)`·`30분 조용히`·`30분 조용히 ({0}분 남음)`(요약 `위반 50건 · 기준치 50건 · 예외 7건 · 새 위반 0 · 고쳐짐 7`); `--prune` 뒤 `위반 50건 · 기준치 43건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`. 새 위반이 있으면 줄이지 말고 그 글을 고친다. 일반 탭 방해 금지 안내의 옛 트레이 이름('30분 조용히'·'1시간 조용히' — 씬 글)은 기준치에 남는다(Task 4가 글자 표로 고친다), 도움말 요약본의 옛 트레이 절(예외 둘)과 자비스 도구 결과의 옛 이름도(Task 3).

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Tabs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/StatusLightLabels.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/StatusLightLabelsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json OpenMascotAI_Server/Ui/web/js/client_screens.js OpenMascotAI_Server/Ui/web/js/tabs/memory.js OpenMascotAI_Server/tests/manager/test_web_ui_static.py scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 트레이·우클릭 메뉴 새 이름 — 7묶음 순서 그대로, 대화 기록(옛 로그)·목소리 끄기(옛 조용한 모드)·먼저 말 걸기 30분·1시간 쉬기(옛 30분·1시간 조용히 — 남은 시간 꼴 그대로)·캐릭터 보이기(옛 마스코트 표시)·잠금·비밀번호 한 항목(합친 잠금 탭 — TrayMenuActions.OpenPassword 없앰, 23 → 22항목)·설정 초기화…·앱 다시 시작, 탭을 여는 항목은 열린 설정 창을 맨 앞으로(OpenAtTab → OpenOrFocus — 다른 창 뒤에서 탭만 바뀌었다), 상태등 '목소리: 꺼짐', 관리 패널 캐릭터 앱 화면 표에 '대화 기록'(예고 표 NEXT_CLIENT_SCREENS에서 CLIENT_SCREENS로 — 영어를 캐릭터 앱 번역 표와 맞춘다, 같은 커밋), 번역 표 sync, 정적 게이트 기준치 50 → 43 — 스펙 2026-10-16 character-app-ui §6·§13·§5-3, 캐릭터 앱 C7

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---

### Task 3: C7 자비스 도구 결과·탭 화면 이름·숨은 탭은 실패(`not_done`)·'소리·마이크' 탭 글, 자비스 빈 실행 기록, 대화 기록 창 안내 해요체, 도움말 요약본 트레이 절

스펙 §6('로그' → '대화 기록'을 바꾸는 범위 — 자비스 도구 결과·도움말 요약본)·§5-1·§5-2와 앞 단계가 넘긴 것. ① **자비스 도구 결과**(`JarvisHost/JarvisHost.Tools` — 모델이 사용자에게 그대로 옮겨 말하는 글, `// loc-ignore 도구 결과(LLM 전용)`): "로그 창을 열었어요" → "대화 기록 창을 열었어요"(이미 열려 있으면 "대화 기록 창은 이미 열려 있어서 앞으로 가져왔어요"), 숨기 결과의 "트레이 메뉴의 '마스코트 표시'를 다시 체크하면" → "'캐릭터 보이기'를", 상태 조회의 목소리 "꺼짐(조용한 모드)" → "꺼짐(목소리 끄기)"(트레이 이름 — 모델이 "왜 소리가 없냐"에 그 이름을 말한다). 소리 장치 도구(`Jarvis/Tools/SystemTools`)의 "사운드 탭" → "설정 창 '소리·마이크' 탭"(정적 게이트는 이 글을 보지 않지만 옛 탭 이름이다 — 같은 까닭으로 고친다; 그 출력 줄 테스트 `AudioDeviceMatchTests`도). ② **`open_tab` 결과의 탭 이름**(C2 검토 후속): 결과가 내부 이름("설정 창 'Etc' 탭을 열었어요")을 말해 모델이 그대로 옮겼다 → 화면 이름("…'일반' 탭을 열었어요" — 새 표 `Settings/SettingsTabNames.ScreenNames`: TabsEnum 이름 → 나브 라벨 상수 `SettingsLayoutSpec.Tab*`, `ScreenNameOf`), 그리고 모델이 화면 이름("일반"·"소리·마이크 탭"·영어 화면이면 "General")을 넘겨도 그 탭을 연다(`TryResolve`가 지금 이름·옛 이름 별칭·숫자 다음에 화면 이름을 본다 — 끝의 ' 탭'·' tab'은 뗀다). ③ **숨은 탭은 실패로**(C2 검토 후속): '고급 설정 보기'가 꺼져 개발자 도구 탭을 열지 않았는데 결과가 성공으로 적혀 모델과 실행 기록이 '열었다'로 읽었다 → 호스트가 하지 않은 동작은 표지를 붙인 까닭(`Jarvis/JarvisMascotActions.NotDone` — 앞붙이 `[not_done] `)으로 돌려주고, 자기 제어 도구(`Jarvis/Tools/SelfTools.OutcomeOf`)가 표지를 떼어 실패 `not_done`으로 보고한다(까닭은 결과 글에 그대로). 서버는 모르는 오류 코드면 결과 글(한국어 까닭)의 첫 마디를 실패 사유로 쓴다(`OpenMascotAI_Server/Core/jarvis/say.py`의 `failure_reason` — 오류 코드는 `turn._tool_result_payload`가 그대로 모델에 넘긴다) — 서버는 고치지 않는다. ④ **자비스 탭 최근 실행 기록이 비면** "—" → "아직 없어요"(같은 탭 허용 목록이 비었을 때와 같은 말 — 번역 표에 이미 있다). ⑤ **대화 기록 창 안내 해요체**(`Server/Protocol/LogLiveView`): "저장된 대화가 없습니다." → "저장된 대화가 없어요.", "최근 2000건만 표시합니다" → "최근 2000건만 보여요"(정적 게이트 기준치 둘). ⑥ **도움말 탭 내장 요약본**(`GUI/Guide/GuideViewer.Sections` — 설명서 말투라 합니다체 그대로, 화면 이름만): 트레이 메뉴 절을 지금 트레이의 일곱 묶음 차례와 이름 그대로(도움말은 설정·대화 기록과 같은 묶음, 관리 묶음은 잠금·비밀번호·업데이트·정보·설정 초기화… — Task 2), 시작하기 절 "설정·로그를" → "설정·대화 기록을", 문제 해결 절 "재시작하면" → "앱을 다시 시작하면". 옛 트레이 절 글은 정적 게이트 예외 둘(옛 이름 '마스코트 표시'·'조용한 모드')이었다 — 이 Task의 `--prune`이 지운다. 요약본이 트레이 이름을 따라가는지 EditMode가 본다(`GuideSummaryTextTests` — 요약본은 Assembly-CSharp라 소스 파일을 글로 읽고, 트레이 표를 순수 글 내보내기의 빈 동작으로 만든다 — 그 도우미를 `internal`로).

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs`, `…/Jarvis/JarvisMascotActions.cs`, `…/Jarvis/Tools/SelfTools.cs`, `…/Jarvis/Tools/SystemTools.cs`, `…/Settings/SettingsTabNames.cs`, `…/GUI/SettingsUi/JarvisTabController.cs`, `…/Server/Protocol/LogLiveView.cs`, `…/GUI/Guide/GuideViewer.Sections.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/JarvisMascotActionsTests.cs`, `…/Jarvis/AudioDeviceMatchTests.cs`, `…/Settings/SettingsTabNamesTests.cs`, `…/Server/LogLiveViewTests.cs`, `…/UiText/GuideSummaryTextTests.cs`, `…/UiText/PureUiTextDumpTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

하지 않은 동작의 표지와 도구의 실패 보고:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/JarvisMascotActionsTests.cs` — `RiskGroup_MatchesServerTable` 근처:

바꾸기 전:
```csharp
        public void RiskGroup_MatchesServerTable(string action, string expected)
            => Assert.AreEqual(expected, JarvisMascotActions.RiskGroup(action));

        [Test]
```
바꾼 뒤:
```csharp
        public void RiskGroup_MatchesServerTable(string action, string expected)
            => Assert.AreEqual(expected, JarvisMascotActions.RiskGroup(action));

        [Test]
        public void NotDone_RoundTrips_AndPlainResultsAreNot()
        {
            // 하지 않은 동작의 까닭(숨은 개발자 도구 탭 — 대신 켜지 않는다) — 표지를 붙여 돌려주고 도구가 떼어 낸다(캐릭터 앱 C7)
            var result = JarvisMascotActions.NotDone("'개발자 도구' 탭은 켜야 보이는 탭이에요");
            Assert.That(JarvisMascotActions.TryNotDone(result, out var why), Is.True);
            Assert.That(why, Is.EqualTo("'개발자 도구' 탭은 켜야 보이는 탭이에요"));
            Assert.That(JarvisMascotActions.TryNotDone("설정 창 '일반' 탭을 열었어요", out _), Is.False);
            Assert.That(JarvisMascotActions.TryNotDone(null, out _), Is.False);
        }

        [Test]
        public void SelfTools_ReportsNotDoneAsAFailure()
        {
            // C2 검토 후속 — 숨은 탭을 열지 않았는데 성공으로 적혀 모델·실행 기록이 '열었다'로 읽었다. 이제 실패(not_done)이고 까닭은 그대로 모델에 간다.
            var notDone = OpenMascotAI.Jarvis.Tools.SelfTools.OutcomeOf("open_tab", JarvisMascotActions.NotDone("켜야 보이는 탭이에요"));
            Assert.That(notDone.Ok, Is.False);
            Assert.That(notDone.Error, Is.EqualTo("not_done"));
            Assert.That(notDone.Output, Is.EqualTo("켜야 보이는 탭이에요"));
            Assert.That(OpenMascotAI.Jarvis.Tools.SelfTools.OutcomeOf("open_tab", "설정 창 '일반' 탭을 열었어요").Ok, Is.True);
            Assert.That(OpenMascotAI.Jarvis.Tools.SelfTools.OutcomeOf("fly", null).Error, Is.EqualTo("not_supported"));
        }

        [Test]
```

소리 장치 목록의 탭 이름:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/AudioDeviceMatchTests.cs` — «Assert.AreEqual("현재: (캐릭터 목소리는 사운드 탭에서 따»:

바꾸기 전:
```csharp
            Assert.AreEqual("현재: (캐릭터 목소리는 사운드 탭에서 따로 지정됨 — 시스템 기본은 확인 불가)\n- 스피커\n- 헤드셋",
```
바꾼 뒤:
```csharp
            Assert.AreEqual("현재: (캐릭터 목소리는 설정 창 '소리·마이크' 탭에서 따로 지정됨 — 시스템 기본은 확인 불가)\n- 스피커\n- 헤드셋",
```

탭 화면 이름 — 화면 이름으로도 열고, 결과 글은 화면 이름으로:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsTabNamesTests.cs` — `Merged_ScreenNamesOpenTheirTab` 근처:

바꾸기 전:
```csharp
        {
            Assert.That(SettingsTabNames.TryResolve(entry, Merged, out var index), Is.True, entry);
            Assert.That(index, Is.EqualTo(expected), entry);
        }

        [TestCase("")]
```
바꾼 뒤:
```csharp
        {
            Assert.That(SettingsTabNames.TryResolve(entry, Merged, out var index), Is.True, entry);
            Assert.That(index, Is.EqualTo(expected), entry);
        }

        [TestCase("일반", 5)]            // 화면 이름(나브 라벨 — 캐릭터 앱 C7, C2 검토 후속)
        [TestCase(" 소리·마이크 ", 3)]
        [TestCase("서버 연결 탭", 4)]      // 끝의 ' 탭'은 뗀다
        [TestCase("개발자 도구", 10)]
        public void Merged_ScreenNamesOpenTheirTab(string entry, int expected)
        {
            Assert.That(SettingsTabNames.TryResolve(entry, Merged, out var index), Is.True, entry);
            Assert.That(index, Is.EqualTo(expected), entry);
        }

        [Test]
        public void ScreenNameOf_IsTheNavLabel_ForEveryTab()
        {
            // 자비스 open_tab 결과 글이 내부 이름('Etc') 대신 화면 이름('일반')을 말한다 — 지금 탭 모두에 이름이 있다
            Assert.That(SettingsTabNames.ScreenNameOf("Etc"), Is.EqualTo(SettingsLayoutSpec.TabGeneral));
            Assert.That(SettingsTabNames.ScreenNameOf("Voice"), Is.EqualTo("소리·마이크"));
            Assert.That(SettingsTabNames.ScreenNameOf("Nope"), Is.EqualTo("Nope"), "모르는 이름은 그대로");
            foreach (var tab in Merged)
                Assert.That(SettingsTabNames.ScreenNames.ContainsKey(tab), Is.True, tab + " — 화면 이름이 없다");
        }

        [TestCase("")]
```

대화 기록 창 안내 해요체:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Server/LogLiveViewTests.cs` — `HintTruncatedIsDistinctNonEmptyText` 근처:

바꾸기 전:
```csharp
        [Test]
        public void HintTruncatedIsDistinctNonEmptyText()
```
바꾼 뒤:
```csharp
        [Test]
        public void Hints_UsePoliteStyle()
        {
            // 대화 기록 창 안내 — 해요체(캐릭터 앱 C7, 공통 §5-4 — 옛 "…없습니다."·"…표시합니다")
            Assert.AreEqual("저장된 대화가 없어요.", LogLiveView.HintNoLogs);
            Assert.AreEqual("최근 2000건만 보여요", LogLiveView.HintTruncated);
            foreach (var hint in new[] { LogLiveView.HintNoLogs, LogLiveView.HintTruncated, LogLiveView.HintWaitingServer })
                StringAssert.DoesNotContain("니다", hint);
        }

        [Test]
        public void HintTruncatedIsDistinctNonEmptyText()
```

도움말 요약본이 트레이 표의 이름 모두를 적고 옛 이름이 없다(빈 트레이 동작은 순수 글 내보내기의 것을 함께 쓴다 — 요약본 글은 Task 0의 `SummaryText`, 본문 리터럴만):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — `DummyTrayActions` 근처:

바꾸기 전:
```csharp
        /// <summary>트레이 표를 만들 빈 동작 — 모든 칸을 채워야 Build가 받는다(Layout TrayMenuModelTests.DummyActions와 같다).</summary>
        static TrayMenuActions DummyTrayActions() => new TrayMenuActions
```
바꾼 뒤:
```csharp
        /// <summary>트레이 표를 만들 빈 동작 — 모든 칸을 채워야 Build가 받는다(Layout TrayMenuModelTests.DummyActions와 같다). GuideSummaryTextTests도 쓴다.</summary>
        internal static TrayMenuActions DummyTrayActions() => new TrayMenuActions
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/GuideSummaryTextTests.cs` — «// EN: Reads the built-in help summary s»:

바꾸기 전:
```csharp
// EN: Reads the built-in help summary source as text and pins it to the "Saves instantly" badge constant and the bracketed
//     [OK]/[Cancel] save model (no more "apply" for the server tab).
// ──────────────────────────────────────────────────────────────────────────────
using System.IO;
using NUnit.Framework;
```
바꾼 뒤:
```csharp
// 트레이 메뉴 절은 지금 트레이의 이름 모두를 그대로 적는다(캐릭터 앱 C7 — 트레이 표 Layout/TrayMenuModel의 이름을 이 파일의 본문 글에서 찾는다, 옛 이름은 없다).
// EN: Reads the built-in help summary source as text and pins it to the "Saves instantly" badge constant and the bracketed
//     [OK]/[Cancel] save model (no more "apply" for the server tab), and to every current tray-menu label.
// ──────────────────────────────────────────────────────────────────────────────
using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/GuideSummaryTextTests.cs` — `Summary_TraySection_NamesEveryTrayItem` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        [Test]
        public void Summary_TraySection_NamesEveryTrayItem()
        {
            // 트레이 이름(캐릭터 앱 C7 — 스펙 2026-10-16 character-app-ui §6)이 바뀌면 요약본도 함께 — 트레이 표의 한국어 이름 모두가 요약본 본문 글에 있다(주석은 뺀다 — C5·C6 검토 후속 I1)
            Loc.ResetForTests();
            var text = SummaryText();
            var labels = TrayMenuModel.Build(PureUiTextDumpTests.DummyTrayActions())
                .Where(i => i.Kind != TrayItemKind.Separator).Select(i => i.Label).ToList();
            Assert.That(labels.Count, Is.EqualTo(22));
            foreach (var label in labels)
                StringAssert.Contains(label, text, "트레이 이름이 요약본에 없다: " + label);
            foreach (var old in new[] { "조용한 모드", "조용히", "마스코트 표시", "비밀번호 관리", "재시작", "설정 / 로그" })
                StringAssert.DoesNotContain(old, text, "옛 트레이 이름: " + old);
        }
    }
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Jarvis.Tests.JarvisMascotActionsTests|OpenMascotAI.Jarvis.Tests.AudioDeviceMatchTests|OpenMascotAI.Settings.Tests.SettingsTabNamesTests|OpenMascotAI.Server.Protocol.Tests.LogLiveViewTests|OpenMascotAI.UiText.Tests.GuideSummaryTextTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c7c8_t3_red.xml", "-logFile", "$Proj\Logs\c7c8_t3_red.log")
Show-CompileErrors "$Proj\Logs\c7c8_t3_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0117`(`'JarvisMascotActions'에는 'NotDone'에 대한 정의가 포함되어 있지 않습니다.` 꼴 — `'TryNotDone'`, `'SelfTools'`의 `'OutcomeOf'`, `'SettingsTabNames'`의 `'ScreenNameOf'`·`'ScreenNames'`). 첫 오류 묶음에서 멈추면 일부만 나온다 — 위 가운데 하나 이상이 나오고 다른 까닭의 오류가 없으면 된다. (대화 기록 창 안내·도움말 요약본·소리 장치 글 테스트는 컴파일이 되면 값이 달라 실패하는 쪽이다 — 여기서는 가려진다.)

- [ ] **Step 3: 구현**

하지 않은 동작의 표지(순수 — 호스트와 도구가 함께 쓴다):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/JarvisMascotActions.cs` — `Normalize` 근처:

바꾸기 전:
```csharp
        }

        /// <summary>action 비교용 정규화(null 방어·트림·소문자).</summary>
        public static string Normalize(string action) => (action ?? "").Trim().ToLowerInvariant();
```
바꾼 뒤:
```csharp
        }

        /// <summary>
        /// 호스트(IJarvisHost.MascotCommand)가 그 동작을 하지 않고 까닭만 알릴 때 결과 글 앞에 붙이는 표지 — 예: '고급 설정 보기'가 꺼져 숨은 개발자 도구 탭(대신 켜지 않는다).
        /// 도구(Tools/SelfTools.OutcomeOf)가 떼어 내고 실패(not_done)로 보고한다 — 성공으로 적히면 모델과 실행 기록이 '열었다'로 읽는다(캐릭터 앱 C7 — C2 검토 후속).
        /// 서버는 모르는 오류 코드면 결과 글(까닭)의 첫 마디를 실패 사유로 쓴다(Core/jarvis/say.failure_reason) — 서버는 고치지 않는다.
        /// </summary>
        public const string NotDonePrefix = "[not_done] ";

        /// <summary>그 동작을 하지 않았다는 결과 글 — 까닭(모델이 읽는다) 앞에 NotDonePrefix를 붙인다.</summary>
        public static string NotDone(string why) => NotDonePrefix + (why ?? "");

        /// <summary>결과 글이 NotDone이면 표지를 뗀 까닭과 true, 아니면 false(null 포함).</summary>
        public static bool TryNotDone(string result, out string why)
        {
            why = null;
            if (result == null || !result.StartsWith(NotDonePrefix, System.StringComparison.Ordinal)) return false;
            why = result.Substring(NotDonePrefix.Length);
            return true;
        }

        /// <summary>action 비교용 정규화(null 방어·트림·소문자).</summary>
        public static string Normalize(string action) => (action ?? "").Trim().ToLowerInvariant();
```

자기 제어 도구 — 호스트 결과를 도구 결과로(`OutcomeOf`):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/SelfTools.cs` — «/// 여기서는 action을 그대로 넘기고, 호스트가 모르는 동작이면(»:

바꾸기 전:
```csharp
    /// 여기서는 action을 그대로 넘기고, 호스트가 모르는 동작이면(null) NotSupported로 바꾼다.
```
바꾼 뒤:
```csharp
    /// 여기서는 action을 그대로 넘기고, 호스트가 모르는 동작이면(null) NotSupported로, 하지 않은 동작(NotDone 표지)이면 실패로 바꾼다(OutcomeOf).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/SelfTools.cs` — «var result = h.MascotCommand(action, a.G»:

바꾸기 전:
```csharp
                var result = h.MascotCommand(action, a.GetString("value"));
                return Task.FromResult(result == null
                    ? ToolOutcome.NotSupported($"'{action}'은(는) 제가 할 수 없는 동작이에요")
                    : ToolOutcome.Success(result));
```
바꾼 뒤:
```csharp
                return Task.FromResult(OutcomeOf(action, h.MascotCommand(action, a.GetString("value"))));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/SelfTools.cs` — `OutcomeOf` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        /// <summary>
        /// 호스트 결과 → 도구 결과: null이면 할 수 없는 동작(not_supported), JarvisMascotActions.NotDone 표지면 하지 않은 까닭(실패 not_done — 숨은 개발자 도구 탭을
        /// 대신 켜지 않은 것 등, 캐릭터 앱 C7 — C2 검토 후속), 그 밖은 성공.
        /// </summary>
        public static ToolOutcome OutcomeOf(string action, string result)
        {
            if (result == null) return ToolOutcome.NotSupported($"'{action}'은(는) 제가 할 수 없는 동작이에요");
            if (JarvisMascotActions.TryNotDone(result, out var why)) return ToolOutcome.Failure("not_done", why);
            return ToolOutcome.Success(result);
        }
    }
```

탭 화면 이름 표와 화면 이름으로 찾기:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs` — «// 준다 — 부르는 쪽이 탭을 연 뒤 그 카드가 보이게 스크롤한다(Se»:

바꾸기 전:
```csharp
// 준다 — 부르는 쪽이 탭을 연 뒤 그 카드가 보이게 스크롤한다(SettingController.OpenAtTabRevealing).
```
바꾼 뒤:
```csharp
// 준다 — 부르는 쪽이 탭을 연 뒤 그 카드가 보이게 스크롤한다(SettingController.OpenAtTabRevealing). 화면에 보이는 탭 이름(ScreenNames — 나브 라벨, 캐릭터 앱 C7)도
// 받고(모델이 '일반'·'소리·마이크'를 넘겨도 그 탭), 자비스 결과 글은 그 이름으로 말한다(ScreenNameOf — 'Etc'가 아니라 '일반').
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs` — «using System.Collections.Generic;»:

바꾸기 전:
```csharp
using System.Collections.Generic;
using System.Globalization;

namespace OpenMascotAI.Settings
```
바꾼 뒤:
```csharp
using System.Collections.Generic;
using System.Globalization;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Settings
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs` — `ScreenNames` 근처:

바꾸기 전:
```csharp
        /// 항목(탭 이름·옛 이름·숫자, 앞뒤 공백 무시, 대소문자 무시) → 탭 자리. tabNames는 자리 순서의 지금 탭 이름(TabsEnum 이름).
        /// 지금 이름이 먼저, 그다음 별칭(지금 목록에 없는 옛 이름만), 그다음 0 이상 탭 수 미만의 숫자. 못 읽으면 false(index -1).
```
바꾼 뒤:
```csharp
        /// TabsEnum 이름 → 화면에 보이는 탭 이름(SettingsLayoutSpec.Tab* — 나브 라벨의 한국어 원문, 캐릭터 앱 C7 — C2 검토 후속). 자비스 open_tab 결과 글이 내부 이름('Etc') 대신
        /// 이 이름('일반')을 말하고(모델이 그대로 옮겨 말한다), 모델이 화면 이름을 넘겨도 그 탭을 연다(TryResolve). 탭을 더하면 여기에도 — EditMode가 지금 탭 모두를 본다.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> ScreenNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Live2D"] = SettingsLayoutSpec.TabCharacter,
            ["Graphic"] = SettingsLayoutSpec.TabGraphic,
            ["Jarvis"] = SettingsLayoutSpec.TabJarvis,
            ["Voice"] = SettingsLayoutSpec.TabSoundMic,
            ["Server"] = SettingsLayoutSpec.TabServer,
            ["Etc"] = SettingsLayoutSpec.TabGeneral,
            ["Lock"] = SettingsLayoutSpec.TabLock,
            ["Update"] = SettingsLayoutSpec.TabUpdate,
            ["Guide"] = SettingsLayoutSpec.TabHelp,
            ["About"] = SettingsLayoutSpec.TabAbout,
            ["Debug"] = SettingsLayoutSpec.TabDeveloper,
        };

        /// <summary>TabsEnum 이름의 화면 이름(ScreenNames — 한국어 원문). 모르는 이름이면 그대로.</summary>
        public static string ScreenNameOf(string tabName)
            => tabName != null && ScreenNames.TryGetValue(tabName, out var screen) ? screen : tabName;

        /// <summary>
        /// 항목(탭 이름·옛 이름·숫자·화면 이름, 앞뒤 공백 무시, 대소문자 무시) → 탭 자리. tabNames는 자리 순서의 지금 탭 이름(TabsEnum 이름).
        /// 지금 이름이 먼저, 그다음 별칭(지금 목록에 없는 옛 이름만), 그다음 0 이상 탭 수 미만의 숫자, 그다음 화면 이름(ScreenNames — 한국어 원문이나 지금 언어의
        /// 번역, 끝의 ' 탭'·' tab'은 뗀다 — 캐릭터 앱 C7). 못 읽으면 false(index -1).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs` — `IndexOfScreenName` 근처:

바꾸기 전:
```csharp
            index = found;
            return found >= 0;
```
바꾼 뒤:
```csharp
            if (found < 0) found = IndexOfScreenName(tabNames, v);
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

자비스 도구 결과의 화면 이름·숨은 탭 표지·목소리 끄기:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs` — «// self(mascot) 도구 → MascotCommand/Masco»:

바꾸기 전:
```csharp
// self(mascot) 도구 → MascotCommand/MascotStatus(설정·로그 창, 관찰/생각 토글, 숨김/표시, 캐릭터 전환, 종료 예약).
```
바꾼 뒤:
```csharp
// self(mascot) 도구 → MascotCommand/MascotStatus(설정·대화 기록 창, 관찰/생각 토글, 숨김/표시, 캐릭터 전환, 종료 예약). 결과 글의 화면 이름은 지금 이름(캐릭터 앱 C7 —
// 대화 기록 창·목소리 끄기·캐릭터 보이기·탭 화면 이름 — 모델이 그대로 옮겨 말한다), 하지 않은 동작은 JarvisMascotActions.NotDone(도구가 실패 not_done으로 보고).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs` — «// 고급 전용 탭(개발자 도구)은 '고급 설정 보기'가 꺼져 있으면 열»:

바꾸기 전:
```csharp
                        // 고급 전용 탭(개발자 도구)은 '고급 설정 보기'가 꺼져 있으면 열지 않는다 — 스위치를 대신 켜지 않고 켜는 곳을 알려 준다(스펙 2026-10-16 §2-4, 관리 패널 2단계와 같은 규칙)
                        if (SettingsViewFilter.IsTabHidden((int)tab))
                            return "'" + SettingsLayoutSpec.TabDeveloper + "' 탭은 설정 창 메뉴 맨 아래 '" + AdvancedViewSwitch.Label   // loc-ignore 도구 결과(LLM 전용)
                                   + "'를 켜야 보이는 탭이에요 — 대신 켜지 않았어요. 사용자가 직접 켜면 열 수 있어요";   // loc-ignore 도구 결과(LLM 전용)
                        // 옛 이름(Password·Reset)은 합친 탭에서 그 카드가 보이게 스크롤한다(잠금 탭 '비밀번호 바꾸기'·일반 탭 맨 아래 '설정 초기화' — 스펙 2026-10-16 §2-4)
                        gm.SettingController.OpenAtTabRevealing((int)tab, SettingsTabNames.RevealCardOf(value, Enum.GetNames(typeof(UISettingEnums.TabsEnum))));
                        return $"설정 창 '{tab}' 탭을 열었어요";   // loc-ignore 도구 결과(LLM 전용)
                    }

                    case "open_log":
                        if (gm.LogController == null) return null;
                        return gm.LogController.OpenOrFocus()
                            ? "로그 창을 열었어요"   // loc-ignore 도구 결과(LLM 전용)
                            : "로그 창은 이미 열려 있어서 앞으로 가져왔어요";   // loc-ignore 도구 결과(LLM 전용)
```
바꾼 뒤:
```csharp
                        // 고급 전용 탭(개발자 도구)은 '고급 설정 보기'가 꺼져 있으면 열지 않는다 — 스위치를 대신 켜지 않고 켜는 곳을 알려 준다(스펙 2026-10-16 §2-4, 관리 패널 2단계와 같은 규칙).
                        // 열지 않았으니 성공이 아니다 — NotDone 표지로 돌려주면 도구가 실패(not_done)로 보고한다(캐릭터 앱 C7 — C2 검토 후속: 전에는 성공으로 적혀 모델·실행 기록이 '열었다'로 읽었다)
                        if (SettingsViewFilter.IsTabHidden((int)tab))
                            return JarvisMascotActions.NotDone("'" + SettingsLayoutSpec.TabDeveloper + "' 탭은 설정 창 메뉴 맨 아래 '" + AdvancedViewSwitch.Label   // loc-ignore 도구 결과(LLM 전용)
                                   + "'를 켜야 보이는 탭이에요 — 대신 켜지 않았어요. 사용자가 직접 켜면 열 수 있어요");   // loc-ignore 도구 결과(LLM 전용)
                        // 옛 이름(Password·Reset)은 합친 탭에서 그 카드가 보이게 스크롤한다(잠금 탭 '비밀번호 바꾸기'·일반 탭 맨 아래 '설정 초기화' — 스펙 2026-10-16 §2-4)
                        gm.SettingController.OpenAtTabRevealing((int)tab, SettingsTabNames.RevealCardOf(value, Enum.GetNames(typeof(UISettingEnums.TabsEnum))));
                        // 결과의 탭 이름은 화면에 보이는 이름('일반' — 내부 이름 'Etc'가 아니다, 캐릭터 앱 C7) — 모델이 그대로 옮겨 말한다
                        return $"설정 창 '{SettingsTabNames.ScreenNameOf(tab.ToString())}' 탭을 열었어요";   // loc-ignore 도구 결과(LLM 전용)
                    }

                    case "open_log":
                        if (gm.LogController == null) return null;
                        // 창 이름은 지금 이름 '대화 기록'(옛 '로그' — 스펙 2026-10-16 character-app-ui §3-3·§6, 캐릭터 앱 C7)
                        return gm.LogController.OpenOrFocus()
                            ? "대화 기록 창을 열었어요"   // loc-ignore 도구 결과(LLM 전용)
                            : "대화 기록 창은 이미 열려 있어서 앞으로 가져왔어요";   // loc-ignore 도구 결과(LLM 전용)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs` — «// 트레이·우클릭 '마스코트 표시' 토글과 같은 경로·같은 상태(창의 »:

바꾸기 전:
```csharp
                        // 트레이·우클릭 '마스코트 표시' 토글과 같은 경로·같은 상태(창의 실제 표시 여부) — 체크 표시가 어긋나지 않는다(C10).
                        var app = gm.TransparentApp;
                        if (app == null || app.HWnd == IntPtr.Zero) return null;
                        bool hide = act == "hide";
                        app.SetMascotVisible(!hide);
                        return hide
                            ? "잠깐 숨을게요 — '보여줘'/'나와'라고 말하거나 트레이 메뉴의 '마스코트 표시'를 다시 체크하면 돼요"   // loc-ignore 도구 결과(LLM 전용)
```
바꾼 뒤:
```csharp
                        // 트레이·우클릭 '캐릭터 보이기' 토글과 같은 경로·같은 상태(창의 실제 표시 여부) — 체크 표시가 어긋나지 않는다(C10).
                        var app = gm.TransparentApp;
                        if (app == null || app.HWnd == IntPtr.Zero) return null;
                        bool hide = act == "hide";
                        app.SetMascotVisible(!hide);
                        return hide
                            ? "잠깐 숨을게요 — '보여줘'/'나와'라고 말하거나 트레이 메뉴의 '캐릭터 보이기'를 다시 체크하면 돼요"   // loc-ignore 도구 결과(LLM 전용)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs` — «// 조용한 모드(F10)면 서버 설정과 무관하게 목소리가 나가지 않는다»:

바꾸기 전:
```csharp
            // 조용한 모드(F10)면 서버 설정과 무관하게 목소리가 나가지 않는다 — 모델이 "왜 소리가 없냐"에 맞게 답하도록 이유를 붙인다.
            string tts = S.Current != null && S.Current.misc.quietMode ? "꺼짐(조용한 모드)"   // loc-ignore 도구 결과(LLM 전용)
```
바꾼 뒤:
```csharp
            // 트레이 '목소리 끄기'(F10)를 켰으면 서버 설정과 무관하게 목소리가 나가지 않는다 — 모델이 "왜 소리가 없냐"에 맞게 답하도록 이유를 붙인다(그 트레이 이름으로 — 캐릭터 앱 C7).
            string tts = S.Current != null && S.Current.misc.quietMode ? "꺼짐(목소리 끄기)"   // loc-ignore 도구 결과(LLM 전용)
```

소리 장치 도구의 탭 이름:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/SystemTools.cs` — «return ToolOutcome.Success($"소리를 '{targe»:

바꾸기 전:
```csharp
                    return ToolOutcome.Success($"소리를 '{target.Name}'(으)로 바꿨어요 — 캐릭터 목소리는 사운드 탭에서 고른 장치로 계속 나가요");
```
바꾼 뒤:
```csharp
                    return ToolOutcome.Success($"소리를 '{target.Name}'(으)로 바꿨어요 — 캐릭터 목소리는 설정 창 '소리·마이크' 탭에서 고른 장치로 계속 나가요");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/SystemTools.cs` — «if (routed) sb.Append("현재: (캐릭터 목소리는 사운드»:

바꾸기 전:
```csharp
            if (routed) sb.Append("현재: (캐릭터 목소리는 사운드 탭에서 따로 지정됨 — 시스템 기본은 확인 불가)");
```
바꾼 뒤:
```csharp
            if (routed) sb.Append("현재: (캐릭터 목소리는 설정 창 '소리·마이크' 탭에서 따로 지정됨 — 시스템 기본은 확인 불가)");
```

자비스 빈 실행 기록:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «_history = NoteText("—");»:

바꾸기 전:
```csharp
            _history = NoteText("—");
```
바꾼 뒤:
```csharp
            _history = NoteText(Loc.T("아직 없어요"));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — `PaintHistory` 근처:

바꾸기 전:
```csharp
        /// <summary>최근 실행 기록을 한 줄씩 표시(허용 목록도 함께 갱신). 비면 "—".</summary>
        void PaintHistory()
        {
            PaintAllow();
            if (_history == null) return;
            if (_log == null || _log.Count == 0) { _history.text = "—"; return; }
```
바꾼 뒤:
```csharp
        /// <summary>최근 실행 기록을 한 줄씩 표시(허용 목록도 함께 갱신). 비면 "아직 없어요"(허용 목록과 같은 말 — 캐릭터 앱 C7, 전에는 '—').</summary>
        void PaintHistory()
        {
            PaintAllow();
            if (_history == null) return;
            if (_log == null || _log.Count == 0) { _history.text = Loc.T("아직 없어요"); return; }
```

대화 기록 창 안내:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/LogLiveView.cs` — `HintWaitingServer` 근처:

바꾸기 전:
```csharp
        /// <summary>서버 미연결 상태에서 로그창이 비어 있을 때 — "로그 없음"과 구분되는 안내.</summary>
        public static string HintWaitingServer => Loc.T("서버 연결을 기다리는 중…");

        /// <summary>서버는 연결됐지만 저장된 대화가 없을 때.</summary>
        public static string HintNoLogs => Loc.T("저장된 대화가 없습니다.");

        /// <summary>서버가 상한(LOG_QUERY_MAX_ROWS=2000)에 걸려 최근 것만 보냈을 때(2026-09-17 리뷰 후속 — truncated 필드).</summary>
        public static string HintTruncated => Loc.T("최근 2000건만 표시합니다");
```
바꾼 뒤:
```csharp
        /// <summary>서버 미연결 상태에서 대화 기록 창이 비어 있을 때 — "저장된 대화 없음"과 구분되는 안내.</summary>
        public static string HintWaitingServer => Loc.T("서버 연결을 기다리는 중…");

        /// <summary>서버는 연결됐지만 저장된 대화가 없을 때.</summary>
        public static string HintNoLogs => Loc.T("저장된 대화가 없어요.");   // 해요체(캐릭터 앱 C7 — 대화 기록 창)

        /// <summary>서버가 상한(LOG_QUERY_MAX_ROWS=2000)에 걸려 최근 것만 보냈을 때(2026-09-17 리뷰 후속 — truncated 필드).</summary>
        public static string HintTruncated => Loc.T("최근 2000건만 보여요");   // 해요체(캐릭터 앱 C7 — 대화 기록 창)
```

도움말 요약본 — 머리 주석(C5 항목 뒤에 C7 항목), 시작하기 절, 트레이 메뉴 절(일곱 묶음 — 화면 캡처는 설명서 정본 `docs/manual/ko/client/guide.md`와 같은 말), 문제 해결 절:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Guide/GuideViewer.Sections.cs` — «// '표정·모션 설정'·접속 코드·소리·마이크·일반·'설정 초기화'(일»:

바꾸기 전:
```csharp
        // '표정·모션 설정'·접속 코드·소리·마이크·일반·'설정 초기화'(일반 탭 맨 아래)·'화면 읽는 해상도'. 금지어(기본 화면)는 쓰지 않는다. 트레이 메뉴 절은 지금
        // 트레이 이름 그대로 — 도움말·정보는 C4d가 트레이에서도 바꿨고, 나머지(로그·조용한 모드·마스코트 표시 등)는 트레이 이름 단계(C7)가 트레이와 이 절을 함께 고친다.
        // 2026-10-22 갱신(캐릭터 앱 C5 — 스펙 2026-10-16 character-app-ui §9-1): 설정 창 저장 방식 — 하단 [확인]으로 저장·[취소]는 되돌림(서버 연결 탭도
        // [확인]으로 저장하고 다시 연결 — [서버 설정 적용]은 숨겼다), 저장할 것이 없는 탭(잠금·도움말·정보·개발자 도구)에는 [확인]·[취소]가 없다, '바로 저장'은
        // [취소]로 되돌릴 수 없다(자비스 탭 '자비스 모드 켜기' 줄에도 붙는다), 언어를 바꾸는 [확인]은 다시 시작할지 먼저 묻는다(§9-2). 화면 버튼만 대괄호([확인]·[취소]·
        // [표정·모션 설정]·[소리 테스트]·[비밀번호를 잊었나요?]) — 탭·칸·카드·표시 이름은 작은따옴표.
        // '바로 저장'은 씬 배지 글(Settings/SettingsLayoutSpec.SaveInstantlyBadge)과 같은 말이다 — EditMode GuideSummaryTextTests가 이 파일을 글로 읽어 맞춘다.
        /// <summary>내장 요약 섹션 — 표시 순서대로 (제목, 본문). BuildBody·BuildInline이 읽는다.</summary>
        static readonly (string header, string body)[] Sections =
        {
            ("시작하기",
             "바탕화면 위에 캐릭터가 상주하는 데스크톱 컴패니언입니다. 실행하면 작업표시줄에는 " +
             "나타나지 않고 시스템 트레이(작업표시줄 오른쪽 알림 영역) 아이콘으로 상주합니다.\n" +
             "캐릭터 곁의 입력창에 메시지를 써서 대화합니다. 설정·로그를 비롯한 모든 기능은 " +
```
바꾼 뒤:
```csharp
        // '표정·모션 설정'·접속 코드·소리·마이크·일반·'설정 초기화'(일반 탭 맨 아래)·'화면 읽는 해상도'. 금지어(기본 화면)는 쓰지 않는다.
        // 2026-10-22 갱신(캐릭터 앱 C5 — 스펙 2026-10-16 character-app-ui §9-1): 설정 창 저장 방식 — 하단 [확인]으로 저장·[취소]는 되돌림(서버 연결 탭도
        // [확인]으로 저장하고 다시 연결 — [서버 설정 적용]은 숨겼다), 저장할 것이 없는 탭(잠금·도움말·정보·개발자 도구)에는 [확인]·[취소]가 없다, '바로 저장'은
        // [취소]로 되돌릴 수 없다(자비스 탭 '자비스 모드 켜기' 줄에도 붙는다), 언어를 바꾸는 [확인]은 다시 시작할지 먼저 묻는다(§9-2). 화면 버튼만 대괄호([확인]·[취소]·
        // [표정·모션 설정]·[소리 테스트]·[비밀번호를 잊었나요?]) — 탭·칸·카드·표시 이름은 작은따옴표.
        // '바로 저장'은 씬 배지 글(Settings/SettingsLayoutSpec.SaveInstantlyBadge)과 같은 말이다 — EditMode GuideSummaryTextTests가 이 파일을 글로 읽어 맞춘다.
        // 2026-10-23 갱신(캐릭터 앱 C7 — 스펙 2026-10-16 character-app-ui §6): 트레이 메뉴 절을 지금 트레이의 일곱 묶음 차례와 이름 그대로(Layout/TrayMenuModel — 도움말은
        // 설정·대화 기록과 같은 묶음, 관리 묶음은 잠금·비밀번호·업데이트·정보·설정 초기화…). EditMode GuideSummaryTextTests가 트레이 표의 이름 모두를 이 파일에서 찾는다.
        /// <summary>내장 요약 섹션 — 표시 순서대로 (제목, 본문). BuildBody·BuildInline이 읽는다.</summary>
        static readonly (string header, string body)[] Sections =
        {
            ("시작하기",
             "바탕화면 위에 캐릭터가 상주하는 데스크톱 컴패니언입니다. 실행하면 작업표시줄에는 " +
             "나타나지 않고 시스템 트레이(작업표시줄 오른쪽 알림 영역) 아이콘으로 상주합니다.\n" +
             "캐릭터 곁의 입력창에 메시지를 써서 대화합니다. 설정·대화 기록을 비롯한 모든 기능은 " +
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Guide/GuideViewer.Sections.cs` — «"· 설정 / 로그 — 각 창을 엽니다(로그는 대화 기록 창).\n" +»:

바꾸기 전:
```csharp
             "· 설정 / 로그 — 각 창을 엽니다(로그는 대화 기록 창).\n" +
             "· 새 대화 시작 — 지금 대화는 목록에 남고 새 대화를 엽니다. 대화 기록 창 왼쪽 목록에서 언제든 돌아갈 수 있습니다.\n" +
             "· 마스코트 표시 — 체크를 끄면 캐릭터를 숨기고, 다시 켜면 보입니다. 잠겨 있어도 쓸 수 있습니다.\n" +
             "· 가운데로 불러오기 — 캐릭터를 화면 가운데로 되돌립니다.\n" +
             "· 위치·크기 초기화 — 캐릭터 위치와 크기를 처음으로 되돌립니다.\n" +
             "· 마이크 / 조용한 모드 / 리얼톡 / 생각 모드 / 자비스 모드 — 기능 켬·끔(체크 표시로 상태 확인). " +
             "조용한 모드는 목소리 없이 글로만 답합니다.\n" +
             "· 상태등 왼쪽에 표시 — 화면 하단 상태등의 위치를 좌/우로 전환합니다.\n" +
             "· 잠금 / 도움말 / 정보 — 화면 잠금, 이 설명서, 앱 정보.\n" +
             "· 비밀번호 관리 / 설정 초기화 / 업데이트.\n" +
             "· 재시작 / 종료."),
```
바꾼 뒤:
```csharp
             "메뉴는 일곱 묶음입니다. 체크 표시가 있는 항목은 누를 때마다 켜고 끕니다.\n" +
             "· 설정 / 대화 기록 / 도움말 — 각 창을 엽니다(도움말은 이 설명).\n" +
             "· 새 대화 시작 — 지금 대화는 목록에 남고 새 대화를 엽니다. 대화 기록 창 왼쪽 목록에서 언제든 돌아갈 수 있습니다. " +
             "화면 캡처 — 화면 전체를 찍어 다음 메시지에 붙입니다.\n" +
             "· 마이크 / 목소리 끄기 / 리얼톡 — 목소리 끄기는 목소리 없이 글로만 답합니다.\n" +
             "· 먼저 말 걸기 30분 쉬기 / 먼저 말 걸기 1시간 쉬기 — 그동안 리얼톡·알림으로 먼저 말을 걸지 않습니다(남은 시간이 이름 옆에 보입니다).\n" +
             "· 생각 모드 / 자비스 모드.\n" +
             "· 캐릭터 보이기 — 체크를 끄면 캐릭터를 숨기고, 다시 켜면 보입니다. 잠겨 있어도 쓸 수 있습니다. " +
             "가운데로 불러오기 — 캐릭터를 화면 가운데로, 위치·크기 초기화 — 위치와 크기를 처음으로, " +
             "상태등 왼쪽에 표시 — 화면 하단 상태등을 왼쪽·오른쪽으로.\n" +
             "· 잠금·비밀번호 / 업데이트 / 정보 / 설정 초기화… — 설정 창의 그 탭을 엽니다(설정 초기화는 '일반' 탭 맨 아래 카드).\n" +
             "· 앱 다시 시작 / 종료."),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Guide/GuideViewer.Sections.cs` — «"열립니다. 트레이 등록에 실패하면 프로그램이 작업표시줄에 그대로 남습니»:

바꾸기 전:
```csharp
             "열립니다. 트레이 등록에 실패하면 프로그램이 작업표시줄에 그대로 남습니다. 재시작하면 " +
```
바꾼 뒤:
```csharp
             "열립니다. 트레이 등록에 실패하면 프로그램이 작업표시줄에 그대로 남습니다. 앱을 다시 시작하면 " +
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Jarvis.Tests.JarvisMascotActionsTests|OpenMascotAI.Jarvis.Tests.AudioDeviceMatchTests|OpenMascotAI.Settings.Tests.SettingsTabNamesTests|OpenMascotAI.Server.Protocol.Tests.LogLiveViewTests|OpenMascotAI.UiText.Tests.GuideSummaryTextTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c7c8_t3.xml", "-logFile", "$Proj\Logs\c7c8_t3.log")
Read-TestRun "$Proj\Logs\c7c8_t3.xml"
Show-CompileErrors "$Proj\Logs\c7c8_t3.log"
```

Expected: `total=119 passed=119 failed=0`(JarvisMascotActions 47 + AudioDeviceMatch 6 + SettingsTabNames 51 + LogLiveView 11 + GuideSummaryText 3 + PureUiTextDump 1), `error CS` 없음(자비스 호스트·설정 창 런타임까지 컴파일된다).

- [ ] **Step 5: 번역 표 — `sync` 한 번, 채움 하나, 게이트 `--prune`**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +2 −2 → 1028개`, `web: +0 −0 → 1702개`. 지운 것은 대화 기록 창 안내의 옛 글 둘, 더한 것은 새 글 둘('아직 없어요'·탭 이름은 이미 있는 키, 자비스 도구 결과·도움말 요약본은 번역 표 밖 — 도구 결과는 `loc-ignore`, 요약본은 한국어 전용 `keep`). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c7c8_t3_client.json`(영어는 옛 키의 것 그대로 — 영어 화면은 바뀌지 않는다)

```json
{
 "저장된 대화가 없어요.": "No saved conversations.",
 "최근 2000건만 보여요": "Showing the most recent 2000 entries only"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c7c8_t3_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 2개 채움`, `[]`, `OK`; 첫 게이트는 종료 코드 1과 '고쳐짐' 여섯 줄(기준치 — `haeyo|ko|hamnida||저장된 대화가 없습니다.`·`haeyo|ko|hamnida||최근 2000건만 표시합니다`·`old-name|ko|old-log-window||로그 창은 이미 열려 있어서 앞으로 가져왔어요`·`old-name|ko|old-log-window||로그 창을 열었어요`·`old-name|ko|old-mascot-visible||잠깐 숨을게요 — …'마스코트 표시'를 다시 체크하면 돼요`·`old-name|ko|old-quiet-mode||꺼짐(조용한 모드)`)과 '없어진 예외' 두 줄(도움말 요약본의 옛 트레이 절 — `old-name|ko|old-mascot-visible||· 설정 / 로그 — …`·`old-name|ko|old-quiet-mode||· 설정 / 로그 — …`)(요약 `위반 42건 · 기준치 43건 · 예외 7건 · 새 위반 0 · 고쳐짐 8`); `--prune` 뒤 `위반 42건 · 기준치 37건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`. 새 위반이 있으면 줄이지 말고 그 글을 고친다(요약본의 새 트레이 절에 옛 이름이 있으면 `GuideSummaryTextTests`가 먼저 잡는다).

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Tools.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/JarvisMascotActions.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/SelfTools.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/SystemTools.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsTabNames.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/LogLiveView.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Guide/GuideViewer.Sections.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/JarvisMascotActionsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/AudioDeviceMatchTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsTabNamesTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Server/LogLiveViewTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/GuideSummaryTextTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 자비스 도구 결과·도움말 요약본의 새 이름 — 대화 기록 창·캐릭터 보이기·꺼짐(목소리 끄기)·'소리·마이크' 탭, open_tab 결과는 화면 이름('일반' — SettingsTabNames.ScreenNames, 화면 이름으로도 연다), 숨은 개발자 도구 탭을 열지 않은 결과는 실패 not_done(JarvisMascotActions.NotDone·SelfTools.OutcomeOf — 전에는 성공으로 적혔다, C2 검토 후속), 자비스 빈 실행 기록 '아직 없어요', 대화 기록 창 안내 해요체, 도움말 요약본 트레이 절을 일곱 묶음 새 이름으로(요약본 테스트가 트레이 표의 이름 모두를 찾는다), 번역 표 sync, 정적 게이트 기준치 43 → 37·예외 7 → 5 — 스펙 2026-10-16 character-app-ui §6·§5-1·§5-2, 캐릭터 앱 C7

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---

### Task 4: C7·C8 씬 글자 표와 베이크 2 — 방해 금지 안내·대화 기록 [전체 삭제] 확인·쓰지 않는 옛 새 대화 카드 본문·표정·모션 창 10곳·부위 줄 프리팹 빈칸 안내, 새 대화 시작 흐름 하나(C5·C6 검토 후속 M8)

씬과 프리팹의 글은 글자 표(`Settings/SettingsLayoutSpec.SceneTexts`·`PrefabTexts`)와 베이커로만 바꾼다(스펙 §2-5). **C7(3곳)**: ① 일반 탭 방해 금지 안내의 트레이 옛 이름("…트레이의 '30분 조용히'·'1시간 조용히'로 잠깐 쉴 수도 있어요." → "…트레이의 '먼저 말 걸기 30분·1시간 쉬기'로 잠깐 쉴 수도 있어요." — C5·C6 검토 후속; 영어가 말줄임으로 잘리던 것은 Task 1의 글 높이 맞춤이 고쳤다); ② 대화 기록 창 [전체 삭제] 확인 본문 해요체("채팅 기록을 전부 삭제할까요? …되돌릴 수 없습니다. (직접 적은 기억은 남습니다)" → "대화 기록을 모두 지울까요? 이 대화들에서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요. (직접 적은 기억은 남아요)" — 같은 카드의 한 건·세션 지우기 글 둘(`Layout/LogDeletePrompt.OneMessage`·`SessionMessage` — 코드 글)도 해요체; '뽑아낸 기억'은 관리 패널 데이터 탭과 같은 말); ③ 쓰지 않는 옛 '새 대화 시작' 확인 카드 본문의 '로그 창' → '대화 기록 창'(C6에서 트레이 '새 대화 시작'이 확인 없이 시작하게 되어 카드는 씬에 남아 쓰이지 않는다 — 지우려면 베이크가 필요해 그대로 두었다. 비우는 대신 고친 까닭: 옛 베이커 둘이 이 상수로 씬 글을 대조하고, 카드를 다시 쓰게 되어도 맞는 글이다 — 이 계획에서 정한 것). **C8(10곳 + 프리팹 1곳 — 스펙 §7, 창은 `CharacterUiBaker`가 구웠다)**: [폴더 파일로 자동 배정] → [폴더 파일로 다시 배정], 다시 배정 확인 카드 본문 해요체("…지금 직접 고른 연결은 모두 처음으로 돌아가요."), '표정 슬롯' → '감정별 표정', 감정 칸 '로딩' → '생각 중'(캐릭터 탭 감정 이미지 칸과 같은 이름 — `ThinkingSlotLabel`), '모션 일괄 선택' → '모션 한 번에 고르기'·[캐릭터 모션 우선] → [캐릭터 모션 먼저], 그 안내 해요체(줄의 출처 표시 이름 셋 '캐릭터'·'자동 생성'·'기본 제공' — Task 5의 `MappingNames`와 같은 말), '파츠 그룹' → '부위별 터치 반응'·[그룹 추가] → [부위 추가], 부위 줄 프리팹(`Assets/Prefabs/UiObject/PartGroupRow.prefab`)의 이름 칸 빈칸 안내 '그룹 이름' → '부위 이름', 버튼 위 안내(`ActionsHint`)의 씬 글은 런타임이 창을 열 때마다 덮어쓰는 자리 글이라 비운다(옛 합니다체가 번역 표·문구 게이트에 남지 않게 — C4a·C4c와 같은 규칙). 옛 베이커(재실행 금지)가 대조하는 상수를 새 글과 같게 둔다 — 방해 금지 안내 `GUI/SettingsUi/QuietCardsBinder.DndHintText`는 글자 표 상수를 부르고(GUI는 Settings를 본다), `Layout/LogDeletePrompt.AllMessage`·`Server/Protocol/NewConversationRequest.ConfirmBody`는 글자 표(Settings)가 그 어셈블리를 부를 수 없어 같은 글을 두 곳에 두고 EditMode(`UiText/SceneTextSourcesTests` — 이미 같은 꼴의 대조가 있다)가 맞춘다. 창 글의 나머지(제목 옆 '바로 저장'·맨 위 한 줄·표시 이름·결과·알림)는 런타임 몫이다(Task 5·6). **새 대화 시작 흐름 하나(C5·C6 검토 후속 M8)**: 새 대화 카드 글을 고치는 이 Task에서, 트레이·캐릭터 메뉴 '새 대화 시작'(`GUI/Bootstrap/UiRuntimeBootstrap.Tray.BeginNewConversation`)과 대화 기록 창 "+ 새 대화"(`GUI/Log/LogController.Sessions.BeginNewConversationFromPane`)에 따로 있던 같은 흐름(연결 확인 → 기다리는 요청 확인 → 보내기 → 결과마다 말풍선 안내, 보내지 못하면 기다리는 중 안내)을 순수 `NewConversationRequest.Preflight`·`Send` 하나로 모은다(EditMode가 흐름을 본다). '새 대화 시작'은 여전히 확인 없이 바로다(2026-10-13 사용자 결정). 동작 차이 하나: 트레이 쪽은 서버 클라이언트가 없을 때 조용히 끝냈는데 이제 대화 기록 창처럼 '연결되어 있지 않아…' 안내를 낸다(실제 앱에는 늘 있다). 대화 기록 창은 보내는 동안 패널을 잠그고(늦은 결과에도 한 번만 푼다) 시작됐으면 목록을 다시 읽는 제 일만 남긴다.

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs`, `…/GUI/SettingsUi/QuietCardsBinder.cs`, `…/Layout/LogDeletePrompt.cs`, `…/Server/Protocol/NewConversationRequest.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs`, `…/GUI/Log/LogController.Sessions.cs`, `OpenMascotAI_Client/Assets/Scenes/MainScene.unity`(베이크), `OpenMascotAI_Client/Assets/Prefabs/UiObject/PartGroupRow.prefab`(베이크), `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs`, `…/Layout/LogDeletePromptTests.cs`, `…/Server/NewConversationRequestTests.cs`, `…/UiText/SceneTextSourcesTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

글자 표의 새 열세 줄(C7 셋·C8 열)과 부위 줄 프리팹, 베이크 뒤 씬에 옛 글이 없다(일반 탭 줄 수를 세는 C4c 테스트는 방해 금지 안내와 옛 새 대화 카드를 빼고 센다), 전체 줄 수:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — «Assert.That(SettingsLayoutSpec.SceneText»:

바꾸기 전:
```csharp
            Assert.That(SettingsLayoutSpec.SceneTexts.Count, Is.EqualTo(5 + 30 + 8 + 32 + 17),
                "배지 5 + 캐릭터·그래픽 30 + 소리·마이크·자비스 8 + 서버 연결·일반·잠금과 옛 팝업 둘 32(C4c) + 업데이트·정보·개발자 도구 17(C4d)");
```
바꾼 뒤:
```csharp
            Assert.That(SettingsLayoutSpec.SceneTexts.Count, Is.EqualTo(5 + 30 + 8 + 32 + 17 + 3 + 10),
                "배지 5 + 캐릭터·그래픽 30 + 소리·마이크·자비스 8 + 서버 연결·일반·잠금과 옛 팝업 둘 32(C4c) + 업데이트·정보·개발자 도구 17(C4d)"
                + " + 방해 금지 안내·대화 기록 지우기 확인·옛 새 대화 카드 3(C7) + 표정·모션 창 10(C8)");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — «var c4c = SettingsLayoutSpec.SceneTexts.»:

바꾸기 전:
```csharp
            var c4c = SettingsLayoutSpec.SceneTexts.Where(t => !IsBadge(t) && (t.Path.StartsWith(MonitoringContent) || t.Path.StartsWith(EtcContent)
                                                                             || t.Path.StartsWith(LockContent) || t.Path.StartsWith("Dimmers/"))).ToList();
```
바꾼 뒤:
```csharp
            // 일반 탭의 방해 금지 안내(C7 — 트레이 새 이름)와 옛 새 대화 카드(C7 — Dimmers/NewConversationAlert)는 아래 C7·C8 테스트가 본다
            var c4c = SettingsLayoutSpec.SceneTexts.Where(t => !IsBadge(t) && !t.Path.EndsWith("/DndHint")
                                                               && (t.Path.StartsWith(MonitoringContent) || t.Path.StartsWith(EtcContent)
                                                                   || t.Path.StartsWith(LockContent) || t.Path.StartsWith("Dimmers/AlartDimmer"))).ToList();
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — `SceneTexts_TrayNamesChatHistoryAndMappingWindow_ChangeOnlyTheirOwnTexts` 근처:

바꾸기 전:
```csharp
        }

        // ── 프리팹 글자(캐릭터 앱 C3 — C1 검토 후속 I1) ──────────────────────────
        [Test]
```
바꾼 뒤:
```csharp
        }

        // ── 트레이 새 이름·대화 기록·표정·모션 창(캐릭터 앱 C7·C8 — 스펙 2026-10-16 §6·§7·§9-4·§5) ──────────────────────────
        [Test]
        public void SceneTexts_TrayNamesChatHistoryAndMappingWindow_ChangeOnlyTheirOwnTexts()
        {
            var c7 = SettingsLayoutSpec.SceneTexts.Where(t => t.Path.EndsWith("/DndHint") || t.Path.StartsWith("LogPanel/")
                                                              || t.Path.StartsWith("Dimmers/NewConversationAlert/")).ToList();
            var c8 = SettingsLayoutSpec.SceneTexts.Where(t => t.Path.StartsWith("CharacterMappingPanel/")).ToList();
            Assert.That(c7.Count, Is.EqualTo(3), "방해 금지 안내·대화 기록 [전체 삭제] 확인·쓰지 않는 옛 새 대화 카드 본문");
            Assert.That(c8.Count, Is.EqualTo(10), "버튼 1·버튼 위 안내 자리 글 1·다시 배정 확인 1·카드 머리 3·감정 칸 이름 1·버튼 2·안내 1");
            Assert.That(c7.Concat(c8).Select(t => t.Path).Distinct().Count(), Is.EqualTo(13), "한 자리를 두 번 바꾸지 않는다");
            foreach (var (path, oldText, newText) in c7.Concat(c8))
            {
                Assert.That(newText, Is.Not.EqualTo(oldText), path);
                StringAssert.DoesNotContain("니다", newText, path + " — 해요체");
                foreach (var old in new[] { "조용히", "로그 창", "매핑", "슬롯", "파츠", "[내장]", "자동 배정" })
                    StringAssert.DoesNotContain(old, newText, path + " — 옛 이름");
            }
            StringAssert.Contains("'먼저 말 걸기 30분·1시간 쉬기'", SettingsLayoutSpec.DndHintText, "트레이 새 이름(스펙 §6)");
            Assert.That(ToOf("표정 슬롯"), Is.EqualTo("감정별 표정"));
            Assert.That(ToOf("로딩"), Is.EqualTo(SettingsLayoutSpec.ThinkingSlotLabel), "감정 이미지 칸과 같은 이름 '생각 중'(스펙 §7)");
            Assert.That(ToOf("파츠 그룹"), Is.EqualTo("부위별 터치 반응"));
            Assert.That(ToOf("폴더 파일로 자동 배정"), Is.EqualTo(SettingsLayoutSpec.MappingAutoMapLabel));
            Assert.That(c8.Single(t => t.Path == "CharacterMappingPanel/ActionsHint").To, Is.Empty, "런타임이 늘 덮어쓰는 자리 글이라 비운다");
            Assert.That(SettingsLayoutSpec.PrefabTexts.Single(p => p.Prefab.EndsWith("/PartGroupRow.prefab")).To, Is.EqualTo(SettingsLayoutSpec.MappingPartNamePlaceholder));
        }

        [Test]
        public void MainScene_HasNoOldTrayChatHistoryAndMappingTexts()
        {
            // 캐릭터 앱 C7·C8 — 베이크 뒤 씬 어디에도 남지 않는 옛 글('로딩'은 다른 자리 글에도 있어 뺐다)
            var texts = AllSceneStrings();
            var old = new[]
            {
                "리얼톡 화면 보기와 알림 말하기를 쉬어요(직접 보낸 대화와 하루 첫 인사는 그대로). 프로그램은 쉼표로 적어요. 트레이의 '30분 조용히'·'1시간 조용히'로 잠깐 쉴 수도 있어요.",
                "채팅 기록을 전부 삭제할까요?\n이 대화들에서 추출한 기억도 함께 지워지며 되돌릴 수 없습니다.\n(직접 적은 기억은 남습니다)",
                "지금 대화는 목록에 남고 새 대화를 시작해요. 로그 창에서 언제든 돌아올 수 있어요.",
                "폴더 파일로 자동 배정", "표정 슬롯", "파츠 그룹", "그룹 추가", "모션 일괄 선택", "캐릭터 모션 우선",
                "폴더의 표정·모션 파일을 이름 기준으로 다시 배정할까요? 지금 지정한 연결은 모두 초기화됩니다.",
            };
            var left = old.Where(t => texts.Contains(t))
                .Concat(texts.Where(t => t.StartsWith("체크된 모션만 재생됩니다.") || t.StartsWith("표정·모션 만들기: 이 모델의 파라미터로"))).ToArray();
            Assert.That(left, Is.Empty, "옛 글이 씬에 남아 있다(베이커 미실행 또는 옛 베이커 재실행): " + string.Join(", ", left));
        }

        // ── 프리팹 글자(캐릭터 앱 C3 — C1 검토 후속 I1) ──────────────────────────
        [Test]
```

대화 기록 삭제 확인 셋 해요체:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/LogDeletePromptTests.cs` — `Messages_UsePoliteStyle_AndTheChatHistoryName` 근처:

바꾸기 전:
```csharp
            StringAssert.Contains("추출한 기억도 함께 지워지며 되돌릴 수 없습니다", LogDeletePrompt.AllMessage);
            StringAssert.Contains("직접 적은 기억은 남습니다", LogDeletePrompt.AllMessage);
            StringAssert.Contains("이 대화에서 추출한 기억도 함께 지워", LogDeletePrompt.OneMessage);
```
바꾼 뒤:
```csharp
            StringAssert.Contains("뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요", LogDeletePrompt.AllMessage);
            StringAssert.Contains("직접 적은 기억은 남아요", LogDeletePrompt.AllMessage);
            StringAssert.Contains("이 대화에서 뽑아낸 기억도 함께 지워", LogDeletePrompt.OneMessage);
        }

        [Test]
        public void Messages_UsePoliteStyle_AndTheChatHistoryName()
        {
            // 대화 기록 창 삭제 확인 셋 — 해요체(캐릭터 앱 C7, 공통 §5-4 — 옛 "…없습니다"), 창 이름은 '대화 기록'(옛 '채팅 기록')
            Assert.That(LogDeletePrompt.AllMessage, Does.StartWith("대화 기록을 모두 지울까요?"));
            foreach (var m in new[] { LogDeletePrompt.AllMessage, LogDeletePrompt.OneMessage, LogDeletePrompt.SessionMessage })
            {
                StringAssert.DoesNotContain("니다", m);
                StringAssert.DoesNotContain("채팅", m);
            }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/LogDeletePromptTests.cs` — «StringAssert.Contains("추출한 기억", LogDelet»:

바꾸기 전:
```csharp
            StringAssert.Contains("추출한 기억", LogDeletePrompt.SessionMessage);
```
바꾼 뒤:
```csharp
            StringAssert.Contains("뽑아낸 기억", LogDeletePrompt.SessionMessage);
```

쓰지 않는 옛 새 대화 카드 본문과 새 대화 시작 흐름 하나(보내기 전에 막히는 두 경우, 결과마다·보내지 못했을 때의 안내 — M8):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Server/NewConversationRequestTests.cs` — «using NUnit.Framework;»:

바꾸기 전:
```csharp
using NUnit.Framework;
```
바꾼 뒤:
```csharp
using System;
using System.Collections.Generic;
using NUnit.Framework;
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Server/NewConversationRequestTests.cs` — «Assert.That(NewConversationRequest.Confi»:

바꾸기 전:
```csharp
            Assert.That(NewConversationRequest.ConfirmBody,
                Is.EqualTo("지금 대화는 목록에 남고 새 대화를 시작해요. 로그 창에서 언제든 돌아올 수 있어요."));
```
바꾼 뒤:
```csharp
            // 쓰지 않는 옛 카드의 본문도 창 새 이름(캐릭터 앱 C7 — 옛 '로그 창')
            Assert.That(NewConversationRequest.ConfirmBody,
                Is.EqualTo("지금 대화는 목록에 남고 새 대화를 시작해요. 대화 기록 창에서 언제든 돌아올 수 있어요."));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Server/NewConversationRequestTests.cs` — `Preflight_NotConnectedOrPending_SaysSoAndStops` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        [Test]
        public void Preflight_NotConnectedOrPending_SaysSoAndStops()
        {
            // 트레이·대화 기록 창 "+ 새 대화"가 같은 흐름 하나(C5·C6 검토 후속 M8) — 보내기 전에 막히는 두 경우와 그 안내
            var said = new List<string>();
            Assert.IsFalse(NewConversationRequest.Preflight(connected: false, pending: false, said.Add));
            Assert.IsFalse(NewConversationRequest.Preflight(connected: true, pending: true, said.Add));
            Assert.IsTrue(NewConversationRequest.Preflight(connected: true, pending: false, said.Add));
            Assert.That(said, Is.EqualTo(new[] { NewConversationRequest.Notice(NewConversationOutcome.NotConnected), NewConversationRequest.AlreadyPendingNotice }));
        }

        [Test]
        public void Send_SaysEveryOutcome_AndTheNotSentCase()
        {
            // 보냈으면 결과마다(늦음 안내 뒤 늦게 온 실제 결과도) 부르는 쪽 일 → 안내, 보내지 못했으면 부르는 쪽 정리 → 기다리는 중 안내
            var said = new List<string>();
            var seen = new List<NewConversationOutcome>();
            Action<NewConversationOutcome> reply = null;
            Assert.IsTrue(NewConversationRequest.Send(cb => { reply = cb; return true; }, said.Add, seen.Add));
            reply(NewConversationOutcome.Delayed);
            reply(NewConversationOutcome.Started);
            Assert.That(seen, Is.EqualTo(new[] { NewConversationOutcome.Delayed, NewConversationOutcome.Started }));
            Assert.That(said, Is.EqualTo(new[] { NewConversationRequest.Notice(NewConversationOutcome.Delayed), NewConversationRequest.Notice(NewConversationOutcome.Started) }));
            bool unlocked = false;
            said.Clear();
            Assert.IsFalse(NewConversationRequest.Send(cb => false, said.Add, seen.Add, () => unlocked = true));
            Assert.IsTrue(unlocked, "보내지 못하면 부르는 쪽 정리(대화 기록 창 잠금 풀기)");
            Assert.That(said, Is.EqualTo(new[] { NewConversationRequest.AlreadyPendingNotice }));
        }
    }
```

글자 표의 새 글과 옛 베이커가 대조하는 상수가 같은 글:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/SceneTextSourcesTests.cs` — «// 번역 키가 같으면 영어도 같다). 이 테스트 어셈블리는 Settin»:

바꾸기 전:
```csharp
// 번역 키가 같으면 영어도 같다). 이 테스트 어셈블리는 Settings·Server.Protocol·Intro·Layout을 함께 참조한다.
```
바꾼 뒤:
```csharp
// 번역 키가 같으면 영어도 같다). 이 테스트 어셈블리는 Settings·Server.Protocol·Intro·Layout을 함께 참조한다. 옛 베이커(재실행 금지)가 대조하는 상수와 씬 글자 표의 새 글도
// 같은 원문이어야 한다(캐릭터 앱 C7 — 대화 기록 [전체 삭제] 확인·쓰지 않는 옛 새 대화 카드).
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
        public void BakedCopy_MatchesTheConstantsTheOldBakersCheck()
        {
            Assert.That(SettingsLayoutSpec.ChatHistoryDeleteAllText, Is.EqualTo(LogDeletePrompt.AllMessage),
                "대화 기록 [전체 삭제] 확인 — 씬 카드 글(옛 LogDeleteConfirmBaker가 대조)과 런타임 글");
            Assert.That(SettingsLayoutSpec.NewConversationCardBody, Is.EqualTo(NewConversationRequest.ConfirmBody),
                "쓰지 않는 옛 새 대화 카드 — 씬 글(옛 ServerFeatureUiBaker·NewConversationCardBaker가 대조)과 상수");
        }

        [Test]
        public void PanelScreenNames_InTheAccessCodeHint_FollowPanelScreens()
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Layout.Tests.LogDeletePromptTests|OpenMascotAI.Server.Protocol.Tests.NewConversationRequestTests|OpenMascotAI.UiText.Tests.SceneTextSourcesTests", "-testResults", "$Proj\Logs\c7c8_t4_red.xml", "-logFile", "$Proj\Logs\c7c8_t4_red.log")
Show-CompileErrors "$Proj\Logs\c7c8_t4_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0117`(`'SettingsLayoutSpec'에는 'ChatHistoryDeleteAllText'에 대한 정의가 포함되어 있지 않습니다.` 꼴 — `'NewConversationCardBody'`·`'DndHintText'`·`'MappingAutoMapLabel'`·`'MappingPartNamePlaceholder'`, `'NewConversationRequest'`의 `'Preflight'`·`'Send'`). 첫 오류 묶음에서 멈추면 일부만 나온다 — 위 가운데 하나 이상이 나오고 다른 까닭의 오류가 없으면 된다.

- [ ] **Step 3: 구현 — 글자 표, 옛 베이커가 대조하는 상수**

글자 표 — 새 글 상수(번역 키), 씬 글자 열세 줄·옛 글(비교용 원문), 부위 줄 프리팹 한 줄, 머리 주석:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «// 맞춤(FitTexts — 캐릭터 앱 C7·C8, 런타임 GUI/Wi»:

바꾸기 전:
```csharp
// 맞춤(FitTexts — 캐릭터 앱 C7·C8, 런타임 GUI/Widgets/TextHeightFit — 베이크 없음)도 여기 둔다.
```
바꾼 뒤:
```csharp
// 맞춤(FitTexts — 캐릭터 앱 C7·C8, 런타임 GUI/Widgets/TextHeightFit — 베이크 없음)과 트레이 새 이름·대화 기록 창·표정·모션 창 글자(캐릭터 앱 C7·C8 — 일반 탭
// 방해 금지 안내·대화 기록 지우기 확인·쓰지 않는 옛 새 대화 카드 본문·표정·모션 창 카드 머리·버튼·안내·부위 줄 프리팹 빈칸 안내)도 여기 둔다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `HitPartLabel` 근처:

바꾸기 전:
```csharp
        public const string HitPartLabel = "마우스 아래 부위";   // loc-key

        // 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-2)으로 옛 탭이 합친 탭의 카드가 된 이름 — 베이커가 옮기며 붙이고, 트레이·자비스가 그 카드로 스크롤한다.
        /// <summary>'비밀번호 바꾸기' 카드 — 옛 비밀번호 탭의 카드를 잠금 탭으로 옮긴 이름.</summary>
```
바꾼 뒤:
```csharp
        public const string HitPartLabel = "마우스 아래 부위";   // loc-key

        // 트레이 새 이름·대화 기록·표정·모션 창 글자(캐릭터 앱 C7·C8 — 스펙 2026-10-16 character-app-ui §6·§7·§9-4·§5). 옛 베이커가 구운 글 셋(방해 금지 안내 —
        // QuietHotkeyUiBaker, 대화 기록 지우기 확인 — LogDeleteConfirmBaker, 쓰지 않는 옛 새 대화 카드 — ServerFeatureUiBaker·NewConversationCardBaker, 모두 재실행 금지)은
        // 그 베이커가 대조하는 상수와 같은 글로 바꾼다 — GUI/SettingsUi/QuietCardsBinder.DndHintText는 이 상수를 부르고, Layout/LogDeletePrompt.AllMessage·
        // Server.Protocol/NewConversationRequest.ConfirmBody는 이 어셈블리가 부를 수 없어 같은 글을 두 곳에 두고 EditMode UiText/SceneTextSourcesTests가 맞춘다.
        // 표정·모션 창은 CharacterUiBaker(재실행 금지)가 구웠다 — 버튼 위 안내(ActionsHint)는 런타임이 늘 덮어쓰는 자리 글이라 비운다.
        /// <summary>일반 탭 방해 금지 안내(옛 '…트레이의 '30분 조용히'·'1시간 조용히'로…' — 트레이 새 이름, 캐릭터 앱 C7).</summary>
        public const string DndHintText = "리얼톡 화면 보기와 알림 말하기를 쉬어요(직접 보낸 대화와 하루 첫 인사는 그대로). 프로그램은 쉼표로 적어요. 트레이의 '먼저 말 걸기 30분·1시간 쉬기'로 잠깐 쉴 수도 있어요.";   // loc-key
        /// <summary>대화 기록 창 [전체 삭제] 확인 본문(옛 '채팅 기록을 전부 삭제할까요?…없습니다.' — 해요체, Layout/LogDeletePrompt.AllMessage와 같은 글).</summary>
        public const string ChatHistoryDeleteAllText = "대화 기록을 모두 지울까요?\n이 대화들에서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요.\n(직접 적은 기억은 남아요)";   // loc-key
        /// <summary>쓰지 않는 옛 '새 대화 시작' 확인 카드 본문(옛 '…로그 창에서…' — 창 새 이름, Server.Protocol/NewConversationRequest.ConfirmBody와 같은 글).</summary>
        public const string NewConversationCardBody = "지금 대화는 목록에 남고 새 대화를 시작해요. 대화 기록 창에서 언제든 돌아올 수 있어요.";   // loc-key
        /// <summary>표정·모션 창 — 감정 칸 카드 머리(옛 '표정 슬롯').</summary>
        public const string MappingExpressionHeader = "감정별 표정";   // loc-key
        /// <summary>표정·모션 창 — 부위 카드 머리(옛 '파츠 그룹' — 고급 카드, 스펙 §4-7).</summary>
        public const string MappingPartsHeader = "부위별 터치 반응";   // loc-key
        /// <summary>표정·모션 창 — [부위 추가](옛 [그룹 추가]).</summary>
        public const string MappingAddPartLabel = "부위 추가";   // loc-key
        /// <summary>표정·모션 창 — 부위 줄 이름 칸의 빈칸 안내(옛 '그룹 이름' — PartGroupRow 프리팹).</summary>
        public const string MappingPartNamePlaceholder = "부위 이름";   // loc-key
        /// <summary>표정·모션 창 — 한 번에 고르기 카드 머리(옛 '모션 일괄 선택').</summary>
        public const string MappingPresetHeader = "모션 한 번에 고르기";   // loc-key
        /// <summary>표정·모션 창 — [캐릭터 모션 먼저](옛 [캐릭터 모션 우선]).</summary>
        public const string MappingPresetAuthorLabel = "캐릭터 모션 먼저";   // loc-key
        /// <summary>표정·모션 창 — 한 번에 고르기 안내(옛 '체크된 모션만 재생됩니다. [캐릭터]는…' — 줄의 출처 표시 셋, Characters/Ui/MappingNames와 같은 말, 해요체).</summary>
        public const string MappingPresetHint = "켜진 모션만 나와요. '캐릭터'는 캐릭터 폴더에 있던 모션, '자동 생성'은 [표정·모션 만들기]로 만든 모션, '기본 제공'은 앱에 들어 있는 3D 기본 세트예요. 아래 버튼은 모든 목록의 켜고 끄기를 한 번에 바꿔요.";   // loc-key
        /// <summary>표정·모션 창 — [폴더 파일로 다시 배정](옛 [폴더 파일로 자동 배정] — 스펙 §7, 확인 카드와 실패 알림의 제목도 같은 말: Characters/Ui/MappingWindowModel.AutoMapTitle).</summary>
        public const string MappingAutoMapLabel = "폴더 파일로 다시 배정";   // loc-key
        /// <summary>표정·모션 창 — 다시 배정 확인 카드 본문(옛 '…지금 지정한 연결은 모두 초기화됩니다.' — 해요체).</summary>
        public const string MappingRemapConfirm = "폴더의 표정·모션 파일을 이름에 맞춰 다시 배정할까요? 지금 직접 고른 연결은 모두 처음으로 돌아가요.";   // loc-key

        // 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-2)으로 옛 탭이 합친 탭의 카드가 된 이름 — 베이커가 옮기며 붙이고, 트레이·자비스가 그 카드로 스크롤한다.
        /// <summary>'비밀번호 바꾸기' 카드 — 옛 비밀번호 탭의 카드를 잠금 탭으로 옮긴 이름.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «/// 탭이 보일 때마다 런타임이 다시 쓰므로 비운다).»:

바꾸기 전:
```csharp
        /// 탭이 보일 때마다 런타임이 다시 쓰므로 비운다).
```
바꾼 뒤:
```csharp
        /// 탭이 보일 때마다 런타임이 다시 쓰므로 비운다). C7은 트레이 새 이름이 든 방해 금지 안내·대화 기록 [전체 삭제] 확인(해요체)·쓰지 않는 옛 새 대화 카드 본문
        /// (창 새 이름), C8은 표정·모션 창의 카드 머리·버튼·안내·확인 카드 글(스펙 §7).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «(PagePath("Debug", "LogCard/LogRow/LogTe»:

바꾸기 전:
```csharp
            (PagePath("Debug", "LogCard/LogRow/LogText"), "(로그 없음)", ""),   // loc-ignore — 탭이 보일 때마다 런타임이 다시 쓰는 자리 글
        };
```
바꾼 뒤:
```csharp
            (PagePath("Debug", "LogCard/LogRow/LogText"), "(로그 없음)", ""),   // loc-ignore — 탭이 보일 때마다 런타임이 다시 쓰는 자리 글
            // ── 트레이 새 이름·대화 기록(캐릭터 앱 C7 — 스펙 §6·§9-4·§5-2; 옛 베이커가 대조하는 상수와 같은 글) ──
            (PagePath("Etc", "DoNotDisturbCard/DndHint"), OldDndHint, DndHintText),
            ("LogPanel/AllDeleteAlert/Alert/Main/Text (TMP)", OldChatHistoryDeleteAll, ChatHistoryDeleteAllText),
            ("Dimmers/NewConversationAlert/Alert/Main/Text (TMP)", OldNewConversationCardBody, NewConversationCardBody),
            // ── 표정·모션 설정 창(캐릭터 앱 C8 — 스펙 §7) ──
            ("CharacterMappingPanel/Actions/AutoMapButton/Label", "폴더 파일로 자동 배정", MappingAutoMapLabel),   // loc-ignore — 옛 글자는 비교용 원문
            ("CharacterMappingPanel/ActionsHint", OldMappingActionsHint, ""),
            (MappingPath("ConfirmCard/MapConfirm/ConfirmText"), OldMappingRemapConfirm, MappingRemapConfirm),
            (MappingPath("ExpressionCard/CardHeader"), "표정 슬롯", MappingExpressionHeader),   // loc-ignore — 옛 글자는 비교용 원문
            (MappingPath("ExpressionCard/Expr_Loading/Text (TMP)"), "로딩", ThinkingSlotLabel),   // loc-ignore — 감정 이미지 칸과 같은 이름 '생각 중'
            (MappingPath("MotionPresetCard/CardHeader"), "모션 일괄 선택", MappingPresetHeader),   // loc-ignore
            (MappingPath("MotionPresetCard/PresetActions/PresetAuthor/Label"), "캐릭터 모션 우선", MappingPresetAuthorLabel),   // loc-ignore
            (MappingPath("MotionPresetCard/PresetHint/Text"), OldMappingPresetHint, MappingPresetHint),
            (MappingPath("GroupCard/CardHeader"), "파츠 그룹", MappingPartsHeader),   // loc-ignore
            (MappingPath("GroupCard/GroupActions/AddGroup/Label"), "그룹 추가", MappingAddPartLabel),   // loc-ignore
        };
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `OldAnisotropicLabel` 근처:

바꾸기 전:
```csharp
        /// <summary>옛 그래픽 탭 이방성 필터링 줄 이름(비교용 원문 — 캐릭터 앱 C4a가 구운 글, 괄호 앞이 붙어 있다).</summary>
        const string OldAnisotropicLabel = "비스듬한 면 선명하게(이방성 필터링)";   // loc-ignore — 옛 글자는 비교용 원문

        /// <summary>창 제목 바꾸기: (GUI/TotalCanvas 아래 창 이름, 옛 제목, 새 제목) — 제목 글자(ChromeTitleBar/Title)와 크롬의 Title 값을 함께 바꾼다.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>옛 그래픽 탭 이방성 필터링 줄 이름(비교용 원문 — 캐릭터 앱 C4a가 구운 글, 괄호 앞이 붙어 있다).</summary>
        const string OldAnisotropicLabel = "비스듬한 면 선명하게(이방성 필터링)";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 방해 금지 안내(비교용 원문 — 트레이 옛 이름 '30분 조용히'·'1시간 조용히').</summary>
        const string OldDndHint = "리얼톡 화면 보기와 알림 말하기를 쉬어요(직접 보낸 대화와 하루 첫 인사는 그대로). 프로그램은 쉼표로 적어요. 트레이의 '30분 조용히'·'1시간 조용히'로 잠깐 쉴 수도 있어요.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 대화 기록 [전체 삭제] 확인 본문(비교용 원문 — 합니다체).</summary>
        const string OldChatHistoryDeleteAll = "채팅 기록을 전부 삭제할까요?\n이 대화들에서 추출한 기억도 함께 지워지며 되돌릴 수 없습니다.\n(직접 적은 기억은 남습니다)";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>쓰지 않는 옛 새 대화 카드 본문(비교용 원문 — 옛 창 이름 '로그 창').</summary>
        const string OldNewConversationCardBody = "지금 대화는 목록에 남고 새 대화를 시작해요. 로그 창에서 언제든 돌아올 수 있어요.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 표정·모션 창 버튼 위 안내(비교용 원문 — 합니다체, CharacterUiBaker가 구운 기본 글).</summary>
        const string OldMappingActionsHint = "표정·모션 만들기: 이 모델의 파라미터로 표정·모션을 새로 만들어 빈 칸에 연결합니다(원작자 파일은 건드리지 않음).\n폴더 파일로 자동 배정: 폴더에 있는 표정·모션 파일을 이름 기준으로 다시 배정합니다(현재 연결 초기화).";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 다시 배정 확인 카드 본문(비교용 원문 — 합니다체).</summary>
        const string OldMappingRemapConfirm = "폴더의 표정·모션 파일을 이름 기준으로 다시 배정할까요? 지금 지정한 연결은 모두 초기화됩니다.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 한 번에 고르기 안내(비교용 원문 — 합니다체·옛 출처 표시).</summary>
        const string OldMappingPresetHint = "체크된 모션만 재생됩니다. [캐릭터]는 캐릭터 폴더에 있던 모션, [자동 생성]은 만들기로 만든 모션, [내장]은 앱에 들어 있는 3D 기본 세트입니다. 아래 버튼은 대기·터치·반응·파츠 그룹의 체크 상태를 한 번에 바꿉니다.";   // loc-ignore — 옛 글자는 비교용 원문

        /// <summary>창 제목 바꾸기: (GUI/TotalCanvas 아래 창 이름, 옛 제목, 새 제목) — 제목 글자(ChromeTitleBar/Title)와 크롬의 Title 값을 함께 바꾼다.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «("Assets/Prefabs/DownLoad.prefab", "Down»:

바꾸기 전:
```csharp
            ("Assets/Prefabs/DownLoad.prefab", "DownLoadButton/DownLoadButtonText", "다운로드", VadDownloadButton),   // loc-ignore — 옛 글자는 비교용 원문
        };
```
바꾼 뒤:
```csharp
            ("Assets/Prefabs/DownLoad.prefab", "DownLoadButton/DownLoadButtonText", "다운로드", VadDownloadButton),   // loc-ignore — 옛 글자는 비교용 원문
            // 표정·모션 창 부위 줄(캐릭터 앱 C8) — 런타임이 줄마다 만드는 프리팹이라 씬이 아니라 프리팹 글을 바꾼다(SceneLocalizer.Apply가 만든 줄을 번역한다)
            ("Assets/Prefabs/UiObject/PartGroupRow.prefab", "Line/Name/Text Area/Placeholder", "그룹 이름", MappingPartNamePlaceholder),   // loc-ignore — 옛 글자는 비교용 원문
        };
```

방해 금지 안내 — 글자 표 상수를 부른다(옛 `QuietHotkeyUiBaker`가 이 상수로 대조한다):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/QuietCardsBinder.cs` — `DndHintText` 근처:

바꾸기 전:
```csharp
        public const string DndHintText = "리얼톡 화면 보기와 알림 말하기를 쉬어요(직접 보낸 대화와 하루 첫 인사는 그대로). 프로그램은 쉼표로 적어요. 트레이의 '30분 조용히'·'1시간 조용히'로 잠깐 쉴 수도 있어요.";   // loc-key
```
바꾼 뒤:
```csharp
        /// <summary>안내 — 씬 글자 표(SettingsLayoutSpec.DndHintText — 트레이 새 이름, 캐릭터 앱 C7)와 같은 글. 옛 QuietHotkeyUiBaker(재실행 금지)가 이 상수로 대조한다.</summary>
        public const string DndHintText = SettingsLayoutSpec.DndHintText;
```

대화 기록 삭제 확인 셋(전체 삭제 글은 씬 글의 원문 — 옛 `LogDeleteConfirmBaker`가 대조한다):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/LogDeletePrompt.cs` — «// 전체 삭제 문구(AllMessage)는 씬 카드 문구의 원문이기도 »:

바꾸기 전:
```csharp
// 전체 삭제 문구(AllMessage)는 씬 카드 문구의 원문이기도 하다(LogDeleteConfirmBaker가 굽고 SelfCheck로 대조).
```
바꾼 뒤:
```csharp
// 전체 삭제 문구(AllMessage)는 씬 카드 문구의 원문이기도 하다(LogDeleteConfirmBaker가 굽고 SelfCheck로 대조 — 2026-10-23 캐릭터 앱 C7이 세 문구를 해요체로 바꾸며
// 씬 글은 SettingsLayoutSpec.ChatHistoryDeleteAllText(같은 글 — EditMode UiText/SceneTextSourcesTests가 맞춘다)로 SettingsLayoutBaker가 바꿨다).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/LogDeletePrompt.cs` — `AllMessage` 근처:

바꾸기 전:
```csharp
        public const string AllMessage = "채팅 기록을 전부 삭제할까요?\n이 대화들에서 추출한 기억도 함께 지워지며 되돌릴 수 없습니다.\n(직접 적은 기억은 남습니다)";   // loc-key
        /// <summary>한 건 삭제 문구(번역 키).</summary>
        public const string OneMessage = "이 대화를 삭제할까요?\n이 대화에서 추출한 기억도 함께 지워지며 되돌릴 수 없습니다.";   // loc-key
        /// <summary>세션 삭제 문구(번역 키) — 로그 창 왼쪽 목록의 '이 대화 삭제'(스펙 2026-10-08 §6-2).</summary>
        public const string SessionMessage = "이 대화를 목록에서 지울까요?\n이 대화와 거기서 추출한 기억이 지워지며 되돌릴 수 없습니다.";   // loc-key
```
바꾼 뒤:
```csharp
        public const string AllMessage = "대화 기록을 모두 지울까요?\n이 대화들에서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요.\n(직접 적은 기억은 남아요)";   // loc-key
        /// <summary>한 건 삭제 문구(번역 키).</summary>
        public const string OneMessage = "이 대화를 지울까요?\n이 대화에서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요.";   // loc-key
        /// <summary>세션 삭제 문구(번역 키) — 대화 기록 창 왼쪽 목록의 '이 대화 삭제'(스펙 2026-10-08 §6-2).</summary>
        public const string SessionMessage = "이 대화를 목록에서 지울까요?\n이 대화와 거기서 뽑아낸 기억이 지워지고 되돌릴 수 없어요.";   // loc-key
```

쓰지 않는 옛 새 대화 카드 본문(옛 `ServerFeatureUiBaker`·`NewConversationCardBaker`가 대조한다)과 새 대화 시작 흐름 하나(`Preflight`·`Send` — M8):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/NewConversationRequest.cs` — «// 시간 초과를 알린 뒤 온 응답도 실제 결과로 한 번 받는다(2c).»:

바꾸기 전:
```csharp
// 시간 초과를 알린 뒤 온 응답도 실제 결과로 한 번 받는다(2c).
// ServerClient(요청·응답·Update 시간 초과)와 확인 카드 베이커(문구 상수)가 쓴다. Server.Protocol asmdef — EditMode 테스트 대상.
```
바꾼 뒤:
```csharp
// 시간 초과를 알린 뒤 온 응답도 실제 결과로 한 번 받는다(2c).
// 새 대화를 여는 흐름(Preflight — 연결·기다리는 요청 확인, Send — 보내고 결과마다 안내)도 여기 하나다 — 트레이·캐릭터 메뉴 '새 대화 시작'과 대화 기록 창
// "+ 새 대화"가 함께 쓴다(확인 없이, C5·C6 검토 후속 M8 — 전에는 두 곳에 같은 흐름이 따로 있었다).
// ServerClient(요청·응답·Update 시간 초과)와 확인 카드 베이커(문구 상수)가 쓴다. Server.Protocol asmdef — EditMode 테스트 대상.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/NewConversationRequest.cs` — `ConfirmTitle` 근처:

바꾸기 전:
```csharp
        // NewConversationCardBaker — 재실행 금지)가 대조한다. 본문의 옛 창 이름 '로그 창'은 정적 게이트 기준치에 남는다(대화 기록 이름 단계 C7).
        /// <summary>확인 카드 머리 문구(번역 키 — 베이커가 씬에 굽고 SceneLocalizer가 번역한다).</summary>
        public const string ConfirmTitle = "새 대화 시작";   // loc-key
        /// <summary>확인 카드 본문(번역 키) — 대화 세션(2026-10-08): 지금 대화는 목록에 남고 돌아올 수 있다.</summary>
        public const string ConfirmBody = "지금 대화는 목록에 남고 새 대화를 시작해요. 로그 창에서 언제든 돌아올 수 있어요.";   // loc-key
```
바꾼 뒤:
```csharp
        // NewConversationCardBaker — 재실행 금지)가 대조한다. 본문의 창 이름은 '대화 기록 창'(캐릭터 앱 C7 — 씬 글은 SettingsLayoutSpec.NewConversationCardBody,
        // 같은 글 — EditMode UiText/SceneTextSourcesTests가 맞춘다).
        /// <summary>확인 카드 머리 문구(번역 키 — 베이커가 씬에 굽고 SceneLocalizer가 번역한다).</summary>
        public const string ConfirmTitle = "새 대화 시작";   // loc-key
        /// <summary>확인 카드 본문(번역 키) — 대화 세션(2026-10-08): 지금 대화는 목록에 남고 돌아올 수 있다.</summary>
        public const string ConfirmBody = "지금 대화는 목록에 남고 새 대화를 시작해요. 대화 기록 창에서 언제든 돌아올 수 있어요.";   // loc-key
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/NewConversationRequest.cs` — `AlreadyPendingNotice` 근처:

바꾸기 전:
```csharp
        public static string AlreadyPendingNotice => Loc.T("새 대화를 시작하는 중이에요. 지금 답이 끝나면 적용돼요.");
    }
```
바꾼 뒤:
```csharp
        public static string AlreadyPendingNotice => Loc.T("새 대화를 시작하는 중이에요. 지금 답이 끝나면 적용돼요.");

        /// <summary>
        /// 새 대화 시작의 앞 단계 — 트레이·캐릭터 메뉴 '새 대화 시작'과 대화 기록 창 "+ 새 대화"가 함께 쓴다(확인 없이 — 2026-10-13 사용자 결정, C5·C6 검토 후속 M8).
        /// 연결돼 있지 않으면 그 안내를, 응답을 기다리는 요청이 있으면 기다리는 중 안내를 notify로 넣고 false. 보내도 되면 true.
        /// </summary>
        public static bool Preflight(bool connected, bool pending, Action<string> notify)
        {
            if (!connected) { notify?.Invoke(Notice(NewConversationOutcome.NotConnected)); return false; }
            if (pending) { notify?.Invoke(AlreadyPendingNotice); return false; }
            return true;
        }

        /// <summary>
        /// 새 대화 시작 요청을 보낸다(request — ServerClient.RequestNewConversation). 보냈으면 결과마다(시간 초과·늦음 안내 뒤 늦게 온 실제 결과도) onOutcome을 부른 뒤
        /// 그 안내를 notify로 넣는다. 보내지 못했으면(이미 기다리는 요청) onNotSent를 부르고 기다리는 중 안내를 넣는다. 보냈으면 true.
        /// </summary>
        public static bool Send(Func<Action<NewConversationOutcome>, bool> request, Action<string> notify,
            Action<NewConversationOutcome> onOutcome = null, Action onNotSent = null)
        {
            bool sent = request != null && request(outcome =>
            {
                onOutcome?.Invoke(outcome);
                notify?.Invoke(Notice(outcome));
            });
            if (!sent)
            {
                onNotSent?.Invoke();
                notify?.Invoke(AlreadyPendingNotice);
            }
            return sent;
        }
    }
```

트레이·캐릭터 메뉴 '새 대화 시작'과 대화 기록 창 "+ 새 대화"가 그 흐름을 부른다(대화 기록 창은 패널 잠금·다시 읽기만 제 일로):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs` — `BeginNewConversation` 근처:

바꾸기 전:
```csharp
        /// </summary>
        static void BeginNewConversation(GameManager gm, ServerClient server)
        {
            if (server == null) return;
            var queue = PendingNoticeRunner.Queue;
            if (!server.IsConnected)
            {
                queue.EnqueueRepeatable(OpenMascotAI.Server.Protocol.NewConversationRequest.Notice(OpenMascotAI.Server.Protocol.NewConversationOutcome.NotConnected));
                return;
            }
            if (server.NewConversationPending)
            {
                queue.EnqueueRepeatable(OpenMascotAI.Server.Protocol.NewConversationRequest.AlreadyPendingNotice);
                return;
            }
            bool sent = server.RequestNewConversation(outcome =>
            {
                queue.EnqueueRepeatable(OpenMascotAI.Server.Protocol.NewConversationRequest.Notice(outcome));
                if (outcome == OpenMascotAI.Server.Protocol.NewConversationOutcome.Started && gm != null && gm.LogController != null)
                    gm.LogController.ReloadIfOpen();
            });
            if (!sent) queue.EnqueueRepeatable(OpenMascotAI.Server.Protocol.NewConversationRequest.AlreadyPendingNotice);
```
바꾼 뒤:
```csharp
        /// 흐름(연결·기다리는 요청 확인 → 보내기 → 결과마다 안내)은 대화 기록 창 "+ 새 대화"와 같은 NewConversationRequest.Preflight·Send 하나다(C5·C6 검토 후속 M8 —
        /// 서버 클라이언트가 없으면 이제 조용히 끝내지 않고 '연결되어 있지 않아…' 안내를 낸다).
        /// </summary>
        static void BeginNewConversation(GameManager gm, ServerClient server)
        {
            var queue = PendingNoticeRunner.Queue;
            if (!OpenMascotAI.Server.Protocol.NewConversationRequest.Preflight(server != null && server.IsConnected, server != null && server.NewConversationPending,
                    text => queue.EnqueueRepeatable(text)))
                return;
            OpenMascotAI.Server.Protocol.NewConversationRequest.Send(server.RequestNewConversation, text => queue.EnqueueRepeatable(text), outcome =>
            {
                if (outcome == OpenMascotAI.Server.Protocol.NewConversationOutcome.Started && gm != null && gm.LogController != null)
                    gm.LogController.ReloadIfOpen();
            });
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Sessions.cs` — `BeginNewConversationFromPane` 근처:

바꾸기 전:
```csharp
        /// <summary>"+ 새 대화" — 확인 카드 없이 바로(트레이와 같은 ServerClient.RequestNewConversation). 결과는 말풍선 안내로, 시작됐으면 로그·목록을 다시 읽는다.
        /// created=false(빈 세션 재사용)면 "이미 새 대화예요"만.</summary>
        private void BeginNewConversationFromPane()
        {
            var server = GameManager.Instance != null ? GameManager.Instance.ServerClient : null;
            var queue = PendingNoticeRunner.Queue;
            if (server == null || !server.IsConnected)
            {
                queue.EnqueueRepeatable(NewConversationRequest.Notice(NewConversationOutcome.NotConnected));
                return;
            }
            if (server.NewConversationPending)
            {
                queue.EnqueueRepeatable(NewConversationRequest.AlreadyPendingNotice);
                return;
            }
            if (_paneBusy) return;   // 전환·이름·삭제 요청 중 — 패널이 잠겨 UI로는 닿지 않고, '새 대화를 시작하는 중' 안내는 맞지 않아 조용히
            CancelRename();
            LockPane(true);
            int op = _sessionOpSeq;
            bool unlocked = false;
            bool sent = server.RequestNewConversation(outcome =>
            {
                // 시간 초과 안내 뒤 늦은 실제 결과로 한 번 더 불릴 수 있다 — 잠금은 이 창(op)에서 한 번만 푼다(그사이 건 전환·이름·삭제의 잠금을 풀지 않게).
                if (!unlocked && op == _sessionOpSeq) { unlocked = true; LockPane(false); }
                queue.EnqueueRepeatable(NewConversationRequest.Notice(outcome));
                if (outcome == NewConversationOutcome.Started && op == _sessionOpSeq) ReloadIfOpen();   // 트레이 경로와 같은 재조회(열려 있을 때만)
            });
            if (!sent)
            {
                LockPane(false);
                queue.EnqueueRepeatable(NewConversationRequest.AlreadyPendingNotice);
            }
```
바꾼 뒤:
```csharp
        /// <summary>"+ 새 대화" — 확인 카드 없이 바로. 흐름(연결·기다리는 요청 확인 → 보내기 → 결과마다 말풍선 안내)은 트레이 '새 대화 시작'과 같은
        /// NewConversationRequest.Preflight·Send 하나다(C5·C6 검토 후속 M8) — 이 창은 보내는 동안 패널을 잠그고, 시작됐으면 로그·목록을 다시 읽는다.
        /// created=false(빈 세션 재사용)면 "이미 새 대화예요"만.</summary>
        private void BeginNewConversationFromPane()
        {
            var server = GameManager.Instance != null ? GameManager.Instance.ServerClient : null;
            var queue = PendingNoticeRunner.Queue;
            if (!NewConversationRequest.Preflight(server != null && server.IsConnected, server != null && server.NewConversationPending,
                    text => queue.EnqueueRepeatable(text)))
                return;
            if (_paneBusy) return;   // 전환·이름·삭제 요청 중 — 패널이 잠겨 UI로는 닿지 않고, '새 대화를 시작하는 중' 안내는 맞지 않아 조용히
            CancelRename();
            LockPane(true);
            int op = _sessionOpSeq;
            bool unlocked = false;
            NewConversationRequest.Send(server.RequestNewConversation, text => queue.EnqueueRepeatable(text), outcome =>
            {
                // 시간 초과 안내 뒤 늦은 실제 결과로 한 번 더 불릴 수 있다 — 잠금은 이 창(op)에서 한 번만 푼다(그사이 건 전환·이름·삭제의 잠금을 풀지 않게).
                if (!unlocked && op == _sessionOpSeq) { unlocked = true; LockPane(false); }
                if (outcome == NewConversationOutcome.Started && op == _sessionOpSeq) ReloadIfOpen();   // 트레이 경로와 같은 재조회(열려 있을 때만)
            }, () => LockPane(false));
```

- [ ] **Step 4: 테스트(굽기 전)**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Layout.Tests.LogDeletePromptTests|OpenMascotAI.Server.Protocol.Tests.NewConversationRequestTests|OpenMascotAI.UiText.Tests.SceneTextSourcesTests", "-testResults", "$Proj\Logs\c7c8_t4_pre.xml", "-logFile", "$Proj\Logs\c7c8_t4_pre.log")
Read-TestRun "$Proj\Logs\c7c8_t4_pre.xml"
Show-CompileErrors "$Proj\Logs\c7c8_t4_pre.log"
```

Expected: `total=67 passed=64 failed=3`(SettingsLayoutSpec 35 + LogDeletePrompt 12 + NewConversationRequest 17 + SceneTextSources 3), 실패는 굽기 전이라 실패하는 셋 `MainScene_CarriesCharacterAndGraphicsTexts`(새 글이 씬에 없다)·`MainScene_HasNoOldTrayChatHistoryAndMappingTexts`(옛 글이 씬에 있다)·`Prefabs_CarryTheNewTexts`(부위 줄 프리팹에 '부위 이름'이 없다), `error CS` 없음(에디터 베이커·런타임 모두 컴파일된다). 다른 테스트가 실패하면 표(Step 3)를 고친다.

- [ ] **Step 5: 베이크 2(스크래치 사본) — `SettingsLayoutBaker` → `SettingTabOrderBaker`**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
$code = Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake", "-logFile", "$Proj\Logs\c7c8_bake2_layout.log")
"exit=$code"; Show-CompileErrors "$Proj\Logs\c7c8_bake2_layout.log"
Show-BakeLog "$Proj\Logs\c7c8_bake2_layout.log" "SettingsLayoutBaker"
```

Expected: `exit=0`, `error CS` 없음, `Exception` 줄 없음, 그리고 이 줄들:
- `[SettingsLayoutBaker] 프리팹 글자: Assets/Prefabs/UiObject/PartGroupRow.prefab Line/Name/Text Area/Placeholder «그룹 이름» → «부위 이름»`(프리팹 글자 넷 가운데 새 한 곳만 — 나머지 셋은 C3·C4b가 이미 구웠다)
- `[SettingsLayoutBaker] SelfCheck 통과 — 탭 합치기·씬 글자 105곳·창 제목 2곳·설정 초기화 카드·3D 보기 카드·버튼 옮기기 1곳·글 칸 너비 1곳·프리팹 글자 4곳`
- `[SettingsLayoutBaker] OK — Menu: … | …`(카드 순서는 모든 페이지가 Task 1 뒤와 같다)

`SelfCheck 실패: …`나 `…(씬 드리프트)` 예외가 나오면 씬은 저장되지 않았다 — 메시지가 가리키는 표(Step 3)를 고치고 `Sync-Scratch`부터 다시 한다(드리프트는 다른 일이 그 글을 바꾼 것이니 멈추고 보고한다). 이어서:

```powershell
$code = Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingTabOrderBaker.Bake", "-logFile", "$Proj\Logs\c7c8_bake2_tabs.log")
"exit=$code"; Show-BakeLog "$Proj\Logs\c7c8_bake2_tabs.log" "SettingTabOrderBaker"
Show-BakeChanges
```

Expected: `exit=0`, `[SettingTabOrderBaker] OK — Nav_Live2D=캐릭터 / …`(11탭 그대로), `Show-BakeChanges`: `바뀜: Assets\Prefabs\UiObject\PartGroupRow.prefab`·`바뀜: Assets\Scenes\MainScene.unity` 두 줄. 다른 파일이 보이면 옮기지 말고 무엇인지 본다.

- [ ] **Step 6: 구운 씬·프리팹을 실제 저장소로, 멱등 확인**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Copy-BakedFile $Scene
Copy-BakedFile $Prefab
git diff --stat -- OpenMascotAI_Client/Assets/Scenes/MainScene.unity OpenMascotAI_Client/Assets/Prefabs/UiObject/PartGroupRow.prefab
Sync-Scratch
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake", "-logFile", "$Proj\Logs\c7c8_bake2_layout2.log") | Out-Null
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingTabOrderBaker.Bake", "-logFile", "$Proj\Logs\c7c8_bake2_tabs2.log") | Out-Null
Show-BakeLog "$Proj\Logs\c7c8_bake2_layout2.log" "SettingsLayoutBaker" | Select-String "SelfCheck|프리팹 글자:"
Test-FileSame $Scene
Test-FileSame $Prefab
```

Expected: `Copy-BakedFile` 둘 모두 `True`; `git diff --stat`에 두 파일 — 프리팹 `2 (+1 −1)`(글 한 줄 `m_text` — 빈칸 안내), 씬 `56 (+25 −31) — 13곳`(글자 표 열세 곳의 글 — `m_text`와 대화 기록 [전체 삭제] 확인 본문의 프리팹 인스턴스 덮어쓰기 값 `value:`; Unity는 긴 글을 여러 줄로 감아 쓰므로 이어진 줄도 바뀐다)뿐이다(계획을 쓸 때 같은 표로 씬·프리팹 글자만 흉내 낸 결과와 같은 자리 — 씬 13곳·프리팹 1곳). `git diff`로 보아 오브젝트·컴포넌트·위치 줄이 바뀌었으면 멈춘다(커밋하지 않는다). 두 번째 굽기에는 `SelfCheck 통과` 줄만 있고 `프리팹 글자:` 줄이 없으며(이미 새 글), `Test-FileSame` 둘 모두 `True`(멱등).

- [ ] **Step 7: 베이크 뒤 테스트**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Layout.Tests.LogDeletePromptTests|OpenMascotAI.Server.Protocol.Tests.NewConversationRequestTests|OpenMascotAI.UiText.Tests.SceneTextSourcesTests", "-testResults", "$Proj\Logs\c7c8_t4.xml", "-logFile", "$Proj\Logs\c7c8_t4.log")
Read-TestRun "$Proj\Logs\c7c8_t4.xml"
```

Expected: `total=67 passed=67 failed=0`.

- [ ] **Step 8: 번역 표 — `sync` 한 번, 채움 하나, 게이트 `--prune`**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +14 −15 → 1027개`, `web: +0 −0 → 1702개`. 지운 것은 옛 글 열다섯(방해 금지 안내·삭제 확인 셋·옛 새 대화 카드 본문·'표정 슬롯'·'로딩'·'모션 일괄 선택'·'캐릭터 모션 우선'·그 안내·'파츠 그룹'·'그룹 추가'·'그룹 이름'·다시 배정 확인·버튼 위 안내의 씬 글), 더한 것은 아래 채움의 열넷('생각 중'·'다시 배정'은 이미 있는 키; [폴더 파일로 자동 배정]의 옛 키는 런타임 상수가 아직 부른다 — Task 6이 지운다). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c7c8_t4_client.json`(여러 줄 글의 줄바꿈은 JSON `\n` — 영어 화면에서도 같은 줄로 나뉜다)

```json
{
 "리얼톡 화면 보기와 알림 말하기를 쉬어요(직접 보낸 대화와 하루 첫 인사는 그대로). 프로그램은 쉼표로 적어요. 트레이의 '먼저 말 걸기 30분·1시간 쉬기'로 잠깐 쉴 수도 있어요.": "Pauses RealTalk screen watching and speaking about alerts (your own messages and the first greeting of the day still work). Separate programs with commas. You can also pause briefly with 'Pause talking first for 30 min / 1 hour' in the tray.",
 "대화 기록을 모두 지울까요?\n이 대화들에서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요.\n(직접 적은 기억은 남아요)": "Delete the whole chat history?\nMemories drawn from these conversations are deleted too, and this can't be undone.\n(Memories you wrote yourself stay)",
 "이 대화를 지울까요?\n이 대화에서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요.": "Delete this conversation?\nMemories drawn from it are deleted too, and this can't be undone.",
 "이 대화를 목록에서 지울까요?\n이 대화와 거기서 뽑아낸 기억이 지워지고 되돌릴 수 없어요.": "Delete this conversation from the list?\nThe conversation and the memories drawn from it are deleted, and this can't be undone.",
 "지금 대화는 목록에 남고 새 대화를 시작해요. 대화 기록 창에서 언제든 돌아올 수 있어요.": "The current conversation stays in the list and a new one starts. You can return to it any time from the Chat history window.",
 "감정별 표정": "Expressions by emotion",
 "부위별 터치 반응": "Touch reactions by part",
 "부위 추가": "Add part",
 "부위 이름": "Part name",
 "모션 한 번에 고르기": "Set all motions at once",
 "캐릭터 모션 먼저": "Character motions first",
 "켜진 모션만 나와요. '캐릭터'는 캐릭터 폴더에 있던 모션, '자동 생성'은 [표정·모션 만들기]로 만든 모션, '기본 제공'은 앱에 들어 있는 3D 기본 세트예요. 아래 버튼은 모든 목록의 켜고 끄기를 한 번에 바꿔요.": "Only motions that are on will play. 'Character' means motions from the character folder, 'Auto-generated' means motions made with [Create expressions/motions], and 'Built-in' is the 3D set that comes with the app. The buttons below turn every list on or off at once.",
 "폴더 파일로 다시 배정": "Reassign from folder files",
 "폴더의 표정·모션 파일을 이름에 맞춰 다시 배정할까요? 지금 직접 고른 연결은 모두 처음으로 돌아가요.": "Reassign the folder's expression and motion files by name? Every link you picked yourself goes back to the start."
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c7c8_t4_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 14개 채움`, `[]`, `OK`; 첫 게이트는 종료 코드 1과 '고쳐짐' 여덟 줄 — `banned|ko|g-mapping-ko||표정 슬롯`, `haeyo|ko|hamnida||` + 삭제 확인 셋('이 대화를 목록에서 지울까요?…'·'이 대화를 삭제할까요?…'·'채팅 기록을 전부 삭제할까요?…')·'체크된 모션만 재생됩니다. …'·'폴더의 표정·모션 파일을 이름 기준으로 다시 배정할까요? …', `old-name|ko|old-log-window||지금 대화는 목록에 남고 새 대화를 시작해요. 로그 창에서 언제든 돌아올 수 있어요.`, `old-name|ko|old-snooze||리얼톡 화면 보기와 알림 말하기를 쉬어요…`(요약 `위반 34건 · 기준치 37건 · 예외 5건 · 새 위반 0 · 고쳐짐 8`); `--prune` 뒤 `위반 34건 · 기준치 29건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`. 새 위반이 있으면 줄이지 말고 그 글을 고친다.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/QuietCardsBinder.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/LogDeletePrompt.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/NewConversationRequest.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tray.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Sessions.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/LogDeletePromptTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Server/NewConversationRequestTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/SceneTextSourcesTests.cs OpenMascotAI_Client/Assets/Scenes/MainScene.unity OpenMascotAI_Client/Assets/Prefabs/UiObject/PartGroupRow.prefab OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 트레이 새 이름·대화 기록·표정·모션 창의 씬 글자 표와 베이크 — 일반 탭 방해 금지 안내 '먼저 말 걸기 30분·1시간 쉬기'(C5·C6 검토 후속), 대화 기록 [전체 삭제] 확인과 한 건·세션 지우기 글 해요체, 쓰지 않는 옛 새 대화 카드 본문 '대화 기록 창', 표정·모션 창 '감정별 표정'·'생각 중'·'모션 한 번에 고르기'·[캐릭터 모션 먼저]·안내(출처 표시 이름 셋)·'부위별 터치 반응'·[부위 추가]·[폴더 파일로 다시 배정]·다시 배정 확인 해요체·버튼 위 안내 자리 글 비움, 부위 줄 프리팹 빈칸 안내 '부위 이름', 옛 베이커가 대조하는 상수를 새 글과 같게(EditMode 대조), SettingsLayoutBaker → SettingTabOrderBaker로 MainScene·PartGroupRow 베이크(멱등 확인), 새 대화 시작 흐름 하나 — 트레이·캐릭터 메뉴 '새 대화 시작'과 대화 기록 창 "+ 새 대화"가 NewConversationRequest.Preflight·Send를 함께 쓴다(C5·C6 검토 후속 M8 — 확인 없이 그대로), 번역 표 sync, 정적 게이트 기준치 37 → 29 — 스펙 2026-10-16 character-app-ui §6·§7·§9-4·§5-2, 캐릭터 앱 C7·C8

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---

### Task 5: C8 순수 쪽 — 표시 이름(`MappingNames`)·창 글과 고급 카드(`MappingWindowModel`)·표정 고르기 이름·저장 실패 본문과 '▸ 자세히'

화면에 붙이기 전에 엔진 없이 시험할 수 있는 것을 먼저 만든다(스펙 §10-4 — 표정·모션 표시 이름: 자동 생성 이름표, 폴더·확장자 빼기, 겹치는 이름 괄호). ① 새 `Characters/Ui/MappingNames`: 자동 생성 파일 이름표 `AutoGenNames`(`Characters/AutoGen/Live2DMotionCatalog`가 만드는 33개 — 표정 4·대기 11·터치 6·반응 4·민감 부위 6·머리 2; 이름은 스펙 §7의 예를 따르고 실측 때 동작을 보고 맞춘다(§15) — 모션 이름은 대기·터치·반응·머리·민감 부위를 통틀어 겹치지 않게: 부위 목록은 단계 없는 모션을 모두 보이므로 대기 '갸웃'과 터치는 '갸우뚱'으로 갈랐다), 폴더·확장자를 뺀 이름 `Stem`·폴더 `Folder`, 줄 이름 목록 `DisplayNames`(이름표에 없는 이름이 같은 목록에서 겹치면 — 대소문자 무시 — 폴더를 괄호로: "hiyori_m01 (motion)"; 폴더 없이 놓인 파일은 그대로; 표 이름은 겹쳐도 그대로 — 출처 표시가 가른다), 표정 고르기 목록 이름 `ExpressionLabels`(자동 생성은 "기쁨 (자동 생성)"), 3D 표준 표정 키 한국어 이름 `VrmPresetNames`·`VrmKeyLabel`(사용자 정의 키는 키 그대로 — 사용자 데이터), 출처 표시 넷('캐릭터'·'자동 생성'·'기본 제공'·'목록 밖' + 그 풍선 "폴더에서 찾지 못했지만 연결돼 있는 파일이에요"), 모션 줄 라벨 `RowLabel`(이름 + 두 칸 + 흐린 색 출처 표시 — 같은 라벨 안의 색 글자라 줄 프리팹은 그대로; 이름은 파일에서 온 글이라 `<noparse>`로 TMP 태그를 읽지 않는다). ② 새 `Characters/Ui/MappingWindowModel`: 고급 카드 둘 `AdvancedCards`·`IsCardShown`(결정 8 — '부위별 터치 반응'(`GroupCard`)·'진단'(`DiagCard`)), 맨 위 한 줄 `SaveNote`(스펙 §7 문장 그대로), 버튼 이름(`GenerateButtonLabel` — 3D는 "(2D 전용)", 만든 파일이 있으면 [만든 표정·모션 지우기])과 버튼 위 안내 `ActionsHint`(3D 안내는 스펙 §7 문장 — 폴더 이름은 진단 카드로), 상태 줄 글(빈 목록 경고·고르기 안내·결과 셋 — 만들기 결과는 스펙 §7 문장 — 와 저장 실패 덧붙임), 새 부위 이름 '부위 {0}'(옛 '그룹 {0}'), 진단 카드 글(개발자 도구를 가리키는 줄 + 3D면 기본 제공 움직임 폴더), 실패 알림 본문(해요체 — 무슨 일인지 + 할 일; 원문·경로는 부르는 쪽이 '▸ 자세히'로). ③ `Characters/Ui/CharacterUiModel`: 표정 고르기 목록의 이름을 `MappingNames`로(경로는 그대로 `Ids` — 풍선), 3D 표준 키 이름, 저장 실패 알림 — 옛 `ManifestSaveFailedMessage(이름)`("'{0}'의 캐릭터 설정({1})을 저장하지 못했습니다. … 잠시 후 다시 시도하세요." — 정적 게이트 기준치 둘)을 본문 `ManifestSaveFailedBody`(스펙 §7 "캐릭터 설정 파일을 저장하지 못했어요. 앱을 다시 켜면 이번 변경이 사라져요.")와 '▸ 자세히' `ManifestSaveFailedDetail(이름, 폴더)`(캐릭터 이름 — 파일 경로, 잠금 힌트 — 파일 이름이 모든 캐릭터에 같아 "루시아 오류"로 오인한 2026-08-29 제보 때문에 이름을 함께 둔다)로 나눈다 — 부르던 셋(캐릭터 카드·감정 이미지 카드·표정·모션 창 `SaveManifest`)도 이 커밋에서 `CharacterAlert.Show(제목, 본문, 자세히)`로 바꾼다(컴파일). 진단 끝줄 해요체("(텍스처·파라미터 연결 정보는 캐릭터를 다시 불러와야 바뀌어요)" — 진단은 Task 6이 개발자 도구로 옮긴다). ④ `Characters/Vrm/VrmSyntheticExpressions.LoadingLabel` — "로딩 합성 (눈 위로·살짝 놀람, 자동)" → "생각 중 (자동 생성)"(감정 칸 이름 + 자동 생성 표시, 키는 풍선). 옛 출처 배지 `SourceBadge`는 모션 줄이 아직 부르므로 Task 6이 지운다.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingNames.cs`(+`.meta`), `…/Characters/Ui/MappingWindowModel.cs`(+`.meta`)
- Modify: `…/Characters/Ui/CharacterUiModel.cs`, `…/Characters/Vrm/VrmSyntheticExpressions.cs`, `…/GUI/CharacterUi/CharacterCardController.cs`, `…/GUI/CharacterUi/CharacterMappingController.cs`, `…/GUI/CharacterUi/EmotionImageCardController.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingNamesTests.cs`(새, +`.meta`), `…/Characters/MappingWindowModelTests.cs`(새, +`.meta`), `…/Characters/CharacterUiModelTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingNamesTests.cs` — 표시 이름 — 이름표가 카탈로그 파일 모두를 덮고(카탈로그 소스를 글로 읽는다 — 파일 이름이 늘면 여기서 걸린다) 모션 이름이 겹치지 않는다, 폴더·확장자 빼기, 겹침 괄호, 3D 표준 키, 줄 라벨:

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Characters/MappingNamesTests.cs
// 표정·모션 설정 창의 표시 이름(Characters/Ui/MappingNames — 캐릭터 앱 C8, 스펙 2026-10-16 character-app-ui §7·§10-4): 자동 생성 이름표가 만들기가 쓰는 파일
// 모두를 덮고(카탈로그 소스를 글로 읽는다 — 파일 이름이 늘면 여기서 걸린다) 모션 이름이 겹치지 않는지, 폴더·확장자 빼기, 겹치는 이름의 폴더 괄호, 3D 표준 키의
// 한국어 이름, 출처 표시 줄 라벨.
// EN: Display names for the expressions & motions window — the auto-generated name table covers every catalog file with unique motion
//     names, folder/extension stripping, parenthesised folders for colliding names, Korean VRM preset names and the source-word row label.
// ──────────────────────────────────────────────────────────────────────────────
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Localization;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    public class MappingNamesTests
    {
        [SetUp]
        public void SetUp() => Loc.ResetForTests();   // 한국어 원문으로 본다

        /// <summary>자동 생성 카탈로그(Characters/AutoGen/Live2DMotionCatalog.cs)가 쓰는 파일 이름(폴더·확장자 없이) — 소스를 글로 읽는다.</summary>
        static string[] CatalogStems()
        {
            var src = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts", "OpenMascotAI", "Characters", "AutoGen", "Live2DMotionCatalog.cs"));
            return Regex.Matches(src, "\"(oma_[a-z0-9_]+)\\.(?:exp3|motion3)\\.json\"").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToArray();
        }

        [Test]
        public void AutoGenNames_CoverEveryCatalogFile_AndMotionNamesDoNotCollide()
        {
            var stems = CatalogStems();
            Assert.That(stems.Length, Is.EqualTo(33), "표정 4·대기 11·터치 6·반응 4·민감 부위 6·머리 2(스펙 §7)");
            foreach (var stem in stems)
                Assert.That(MappingNames.AutoGenNames.ContainsKey(stem), Is.True, stem + " — 이름표에 없다");
            Assert.That(MappingNames.AutoGenNames.Count, Is.EqualTo(stems.Length), "이름표에 카탈로그 밖 이름이 있다");
            // 부위 목록은 단계 없는 모션을 모두 보인다 — 대기·터치·반응·머리·민감 부위 이름이 서로 겹치면 줄을 가를 수 없다(표정 넷은 모션 목록에 없다)
            var motionNames = MappingNames.AutoGenNames.Where(kv => kv.Key.StartsWith("oma_idle_") || kv.Key.StartsWith("oma_touch_") || kv.Key.StartsWith("oma_react_"))
                .Select(kv => kv.Value).ToList();
            Assert.That(motionNames.Count, Is.EqualTo(29));
            Assert.That(motionNames.Distinct().Count(), Is.EqualTo(motionNames.Count), "모션 이름이 겹친다: " + string.Join(", ", motionNames));
            Assert.That(MappingNames.AutoGenNames["oma_loading"], Is.EqualTo("생각 중"), "감정 칸과 같은 이름");
        }

        [Test]
        public void DisplayNames_UseTheTable_StripFolderAndExtension_AndParenthesiseCollidingFolders()
        {
            var names = MappingNames.DisplayNames(new[]
            {
                "motion/hiyori_m01.motion3.json", "oma_idle_breath.motion3.json", "extra/hiyori_m01.motion3.json", "solo.motion3.json", "live2d/oma_unknown_x.motion3.json",
            });
            Assert.That(names, Is.EqualTo(new[] { "hiyori_m01 (motion)", "숨쉬기", "hiyori_m01 (extra)", "solo", "oma_unknown_x" }));
            // 폴더 없이 놓인 파일은 이름 그대로, 폴더가 있는 쪽만 괄호(대소문자 무시로 겹침을 본다)
            Assert.That(MappingNames.DisplayNames(new[] { "A.motion3.json", "sub/a.motion3.json" }), Is.EqualTo(new[] { "A", "a (sub)" }));
            // 3D 기본 제공 키(폴더/이름.vrma)도 같은 규칙
            Assert.That(MappingNames.DisplayNames(new[] { "idle/neutral/breath.vrma", "idle/happy/breath.vrma", "touch/head/pat.vrma" }),
                Is.EqualTo(new[] { "breath (idle/neutral)", "breath (idle/happy)", "pat" }));
            Assert.That(MappingNames.DisplayNames(null), Is.Empty);
        }

        [Test]
        public void ExpressionLabels_MarkTheAutoGeneratedOnes()
        {
            Assert.That(MappingNames.ExpressionLabels(new[] { "expressions/해킹중.exp3.json", "oma_happy.exp3.json" }),
                Is.EqualTo(new[] { "해킹중", "기쁨 (자동 생성)" }));
        }

        [Test]
        public void StemAndFolder_HandleBackslashesAndRootFiles()
        {
            Assert.That(MappingNames.Stem(@"a\b\c.vrma"), Is.EqualTo("c"));
            Assert.That(MappingNames.Folder(@"a\b\c.vrma"), Is.EqualTo("a/b"));
            Assert.That(MappingNames.Folder("c.vrma"), Is.EqualTo(""));
            Assert.That(MappingNames.Stem(""), Is.EqualTo(""));
            Assert.That(MappingNames.Stem(".hidden"), Is.EqualTo(".hidden"), "첫 글자가 점이면 확장자가 아니다");
        }

        [Test]
        public void VrmKeyLabel_NamesThePresets_AndKeepsCustomKeys()
        {
            Assert.That(MappingNames.VrmKeyLabel("happy"), Is.EqualTo("기쁨"));
            Assert.That(MappingNames.VrmKeyLabel("neutral"), Is.EqualTo("무표정"));
            Assert.That(MappingNames.VrmKeyLabel("Wink"), Is.EqualTo("Wink"), "사용자 정의 키는 그대로(사용자 데이터)");
        }

        [Test]
        public void RowLabel_KeepsTheNameLiteral_AndDimsTheSourceWord()
        {
            var label = MappingNames.RowLabel("hiyori<b>", MappingNames.AuthorWord);
            Assert.That(label, Does.StartWith("<noparse>hiyori<b></noparse>  <color=#"), "파일에서 온 이름은 TMP 태그로 읽지 않는다");
            Assert.That(label, Does.Contain("#" + ColorUtility.ToHtmlStringRGB(OpenMascotAI.Layout.UiTheme.TextSecondary)));
            Assert.That(label, Does.EndWith(">캐릭터</color>"));
            Assert.That(MappingNames.SourceWord(CharacterUiModel.MotionSource.Program), Is.EqualTo("자동 생성"));
            Assert.That(MappingNames.SourceWord(CharacterUiModel.MotionSource.Builtin), Is.EqualTo("기본 제공"));
            Assert.That(MappingNames.OrphanWord, Is.EqualTo("목록 밖"));
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingNamesTests.cs.meta`:

```
fileFormatVersion: 2
guid: 7e98da89772346b1a5c58a23ec6e91b8
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingWindowModelTests.cs` — 창 글과 고급 카드 — 해요체·옛 이름·개발 낱말 없음(글 상수를 리플렉션으로 모두 — 테스트에서만), 버튼과 안내, 결과 줄(스펙 문장), 진단 카드 글, 씬 글자 표와 같은 글:

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Characters/MappingWindowModelTests.cs
// 표정·모션 설정 창의 글과 규칙(Characters/Ui/MappingWindowModel — 캐릭터 앱 C8, 스펙 2026-10-16 character-app-ui §7·§4-7·§9-1): 고급 카드 둘, 해요체·옛 이름 없음,
// 버튼과 안내, 결과 한 줄(스펙 문장 그대로), 진단 카드 글, 씬 글자 표(Settings/SettingsLayoutSpec)와 같은 글.
// EN: Copy and rules of the expressions & motions window — the two advanced cards, polite style without old names, button labels and hints,
//     the result lines, the diagnostics card text, and the strings shared with the scene text table.
// ──────────────────────────────────────────────────────────────────────────────
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Characters.Tests
{
    public class MappingWindowModelTests
    {
        [SetUp]
        public void SetUp() => Loc.ResetForTests();   // 한국어 원문으로 본다

        [Test]
        public void AdvancedCards_AreThePartsAndDiagnosticsCards()
        {
            // 결정 8(스펙 §4-7) — 부위별 터치 반응·진단은 '고급 설정 보기'가 켜졌을 때만, 다른 카드는 늘
            Assert.That(MappingWindowModel.AdvancedCards, Is.EqualTo(new[] { "GroupCard", "DiagCard" }));
            Assert.That(MappingWindowModel.IsCardShown("GroupCard", advanced: false), Is.False);
            Assert.That(MappingWindowModel.IsCardShown("DiagCard", advanced: false), Is.False);
            Assert.That(MappingWindowModel.IsCardShown("GroupCard", advanced: true), Is.True);
            foreach (var card in new[] { "ExpressionCard", "MotionPresetCard", "IdleCard", "TouchCard", "ReactCard", "ConfirmCard" })
                Assert.That(MappingWindowModel.IsCardShown(card, advanced: false), Is.True, card);
        }

        [Test]
        public void Copy_IsPolite_AndUsesNoOldOrDeveloperWords()
        {
            var copy = typeof(MappingWindowModel).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral && f.FieldType == typeof(string)).Select(f => (f.Name, (string)f.GetRawConstantValue())).ToList();
            Assert.That(copy.Count, Is.GreaterThanOrEqualTo(25));
            foreach (var (name, text) in copy)
            {
                StringAssert.DoesNotContain("니다", text, name + " — 해요체");
                foreach (var word in new[] { "매핑", "슬롯", "매니페스트", ".json", "로드", "파츠", "자동 배정", "[내장]" })
                    StringAssert.DoesNotContain(word, text, name + " — " + word);
            }
        }

        [Test]
        public void Buttons_AndHints_FollowTheCharacterKind()
        {
            Assert.That(MappingWindowModel.GenerateButtonLabel(vrm: true, generated: false), Is.EqualTo("표정·모션 만들기 (2D 전용)"));
            Assert.That(MappingWindowModel.GenerateButtonLabel(vrm: false, generated: false), Is.EqualTo("표정·모션 만들기"));
            Assert.That(MappingWindowModel.GenerateButtonLabel(vrm: false, generated: true), Is.EqualTo("만든 표정·모션 지우기"));
            Assert.That(MappingWindowModel.ActionsHint(vrm: true, generated: false), Is.EqualTo(MappingWindowModel.VrmHint + "\n" + MappingWindowModel.AutoMapHint));
            Assert.That(MappingWindowModel.ActionsHint(vrm: false, generated: true), Does.StartWith(MappingWindowModel.DeleteGeneratedHint + "\n"));
            Assert.That(MappingWindowModel.ActionsHint(vrm: false, generated: false), Does.StartWith(MappingWindowModel.GenerateHint + "\n"));
            // 스펙 §7 — 지우기 안내와 3D 안내는 스펙 문장 그대로
            StringAssert.EndsWith("자동으로 만든 파일만 지우고 연결을 풀어요(캐릭터 원래 파일은 그대로).", MappingWindowModel.DeleteGeneratedHint);
            Assert.That(MappingWindowModel.VrmHint, Is.EqualTo("3D 캐릭터는 폴더의 움직임 파일과 기본 제공 움직임을 함께 보여 줘요. 표정·모션 만들기는 2D 캐릭터만 돼요."));
        }

        [Test]
        public void ResultLines_FollowTheSpec()
        {
            Assert.That(MappingWindowModel.GenerateDone(4, 11, 6, 6, 2),
                Is.EqualTo("만들었어요 — 표정 4개 · 대기 모션 11개 · 터치 반응 6개 · 민감 부위 반응 6개 · 머리 쓰다듬기 2개"));
            Assert.That(MappingWindowModel.DeleteGeneratedDone(33), Is.EqualTo("만든 표정·모션 파일 33개를 지웠어요."));
            Assert.That(MappingWindowModel.WithSaveResult("끝", saved: true), Is.EqualTo("끝"));
            Assert.That(MappingWindowModel.WithSaveResult("끝", saved: false), Is.EqualTo("끝\n" + MappingWindowModel.NotSavedNote));
            Assert.That(MappingWindowModel.EmptyListHint, Is.EqualTo("켜진 모션이 없어서 이 목록의 움직임은 나오지 않아요."));
            Assert.That(MappingWindowModel.NewPartName(2), Is.EqualTo("부위 2"));
        }

        [Test]
        public void DiagnosticsCard_PointsAtTheDeveloperTab_AndNamesTheBuiltinFolderFor3D()
        {
            StringAssert.Contains("'개발자 도구' 탭의 '캐릭터' 카드", MappingWindowModel.DiagnosticsCardText(vrm: false));
            StringAssert.DoesNotContain("DefaultVrma", MappingWindowModel.DiagnosticsCardText(vrm: false));
            StringAssert.EndsWith("기본 제공 움직임 폴더: CharacterPacks/DefaultVrma", MappingWindowModel.DiagnosticsCardText(vrm: true));
        }

        [Test]
        public void SharedStrings_MatchTheSceneTextTable()
        {
            // 씬 버튼 글(SettingsLayoutSpec — Settings 어셈블리)과 알림 제목·맨 위 한 줄이 부르는 이름이 같은 말이다
            Assert.That(MappingWindowModel.AutoMapTitle, Is.EqualTo(SettingsLayoutSpec.MappingAutoMapLabel));
            StringAssert.Contains("[" + SettingsLayoutSpec.MappingAutoMapLabel + "]", MappingWindowModel.SaveNote);
            // 한 번에 고르기 안내는 줄의 출처 표시 이름 셋을 그대로 부른다
            foreach (var word in new[] { MappingNames.AuthorWord, MappingNames.ProgramWord, MappingNames.BuiltinWord })
                StringAssert.Contains("'" + word + "'", SettingsLayoutSpec.MappingPresetHint, word);
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingWindowModelTests.cs.meta`:

```
fileFormatVersion: 2
guid: 3233e0ea191a4d6ba3460fe7f2c6dcb0
```

표정 고르기 이름·3D 표준 키·합성 표정 이름·저장 실패 본문과 자세히:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs` — «Assert.AreEqual("happy (기쁨)", o.Labels[1»:

바꾸기 전:
```csharp
            Assert.AreEqual("happy (기쁨)", o.Labels[1]);   // 프리셋은 한글 힌트
```
바꾼 뒤:
```csharp
            Assert.AreEqual("기쁨", o.Labels[1]);   // 프리셋은 한국어 이름(키는 풍선 — 캐릭터 앱 C8)
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs` — «Assert.AreEqual(1, o.SelectedIndex);»:

바꾸기 전:
```csharp
            Assert.AreEqual(1, o.SelectedIndex);
            // 슬롯 미지정(기본)도 포함, 다른 슬롯이라도 현재 값이 합성 키면 보존을 위해 포함
```
바꾼 뒤:
```csharp
            Assert.AreEqual(1, o.SelectedIndex);
            Assert.AreEqual("생각 중 (자동 생성)", o.Labels[1], "감정 칸 이름 + 자동 생성 표시(캐릭터 앱 C8)");
            // 슬롯 미지정(기본)도 포함, 다른 슬롯이라도 현재 값이 합성 키면 보존을 위해 포함
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs` — «CollectionAssert.AreEqual(new[] { Charac»:

바꾸기 전:
```csharp
            CollectionAssert.AreEqual(new[] { CharacterUiModel.NoneLabel, "a.exp3.json", "b.exp3.json" }, o.Labels);
```
바꾼 뒤:
```csharp
            CollectionAssert.AreEqual(new[] { CharacterUiModel.NoneLabel, "a", "b" }, o.Labels, "폴더·확장자를 뺀 이름(파일은 Ids — 캐릭터 앱 C8)");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs` — `ManifestSaveFailedMessage_NamesCharacterAndHintsLock` 근처:

바꾸기 전:
```csharp
        public void ManifestSaveFailedMessage_NamesCharacterAndHintsLock()
        {
            // 2026-08-29 제보: 파일명이 전 캐릭터 공통(lucia.character.json)이라 "루시아 에러"로 오인했다 —
            // 캐릭터 표시명과 잠금 힌트를 함께 보여줘야 한다.
            var msg = CharacterUiModel.ManifestSaveFailedMessage("히요리");
            StringAssert.Contains("히요리", msg);
            StringAssert.Contains(CharacterManifest.FileName, msg);
            StringAssert.Contains("잠갔", msg);
            // 표시명이 비어도 문장이 성립한다
            StringAssert.Contains(CharacterManifest.FileName, CharacterUiModel.ManifestSaveFailedMessage(""));
```
바꾼 뒤:
```csharp
        public void ManifestSaveFailed_BodySaysWhatHappened_DetailNamesCharacterPathAndLock()
        {
            // 스펙 §7(캐릭터 앱 C8) — 본문은 무슨 일인지와 그 결과, 파일 이름·경로는 '▸ 자세히'
            Assert.AreEqual("캐릭터 설정 파일을 저장하지 못했어요. 앱을 다시 켜면 이번 변경이 사라져요.", CharacterUiModel.ManifestSaveFailedBody);
            // 2026-08-29 제보: 파일명이 전 캐릭터 공통(lucia.character.json)이라 "루시아 에러"로 오인했다 — 자세히에 캐릭터 이름과 잠금 힌트를 함께
            var detail = CharacterUiModel.ManifestSaveFailedDetail("히요리", "Characters/hiyori");
            StringAssert.StartsWith("히요리 — ", detail);
            StringAssert.Contains(CharacterManifest.FileName, detail);
            StringAssert.Contains("잠갔", detail);
            StringAssert.DoesNotContain("니다", detail, "해요체");
            // 이름·폴더가 비어도 파일 이름은 남는다
            StringAssert.StartsWith(CharacterManifest.FileName + "\n", CharacterUiModel.ManifestSaveFailedDetail("", ""));
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Characters.Tests.CharacterUiModelTests|OpenMascotAI.Characters.Tests.MappingNamesTests|OpenMascotAI.Characters.Tests.MappingWindowModelTests", "-testResults", "$Proj\Logs\c7c8_t5_red.xml", "-logFile", "$Proj\Logs\c7c8_t5_red.log")
Show-CompileErrors "$Proj\Logs\c7c8_t5_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0103`(`'MappingNames' 이름이 현재 컨텍스트에 없습니다.`·`'MappingWindowModel' …`)과 `CS0117`(`'CharacterUiModel'에는 'ManifestSaveFailedBody'에 대한 정의가 포함되어 있지 않습니다.`·`'ManifestSaveFailedDetail'`) — 뒤따르는 `CS0246`(`'MappingWindowModel' 형식 또는 네임스페이스 이름을 찾을 수 없습니다` — 형식 자리)·`CS1503`(메서드 그룹 → object·bool, 제약 → string)은 같은 까닭이다(무거운 확인에서 이 넷이 나왔다 — 두 테스트 파일과 `CharacterUiModelTests`뿐). 첫 오류 묶음에서 멈추면 일부만 나온다 — 위 가운데 하나 이상이 나오고 다른 까닭의 오류가 없으면 된다.

- [ ] **Step 3: 구현**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingNames.cs` — 표시 이름:

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Characters/Ui/MappingNames.cs
// 표정·모션 설정 창의 표시 이름(순수 — 캐릭터 앱 C8, 스펙 2026-10-16 character-app-ui §7): 자동 생성 파일(oma_…)은 이름표(AutoGenNames — Live2DMotionCatalog가
// 만드는 33개, 이름은 실측 때 동작을 보고 맞춘다 — 스펙 §15), 캐릭터 파일은 폴더·확장자를 뺀 이름(사용자 데이터 — 같은 목록에서 겹치면 폴더를 괄호로),
// 3D 표준 표정 키는 한국어 이름(VrmPresetNames). 줄 끝의 출처 표시('캐릭터'·'자동 생성'·'기본 제공'·'목록 밖')는 같은 라벨 안의 흐린 색 글자(RowLabel —
// 줄 프리팹은 그대로)이고, 원래 경로·키는 풍선 도움말(부르는 쪽 — GUI/CharacterUi/CharacterMappingController)에 둔다.
// 부르는 곳: CharacterUiModel(표정 고르기 목록)·Vrm/VrmSyntheticExpressions(합성 표정 이름)·CharacterMappingController(.Motions — 모션 줄). EditMode MappingNamesTests.
// EN: Display names for the expressions & motions window — a name table for the auto-generated oma_* files, folder/extension-free names for
//     the character's own files (user data; colliding names get the folder in parentheses), Korean names for the VRM preset keys, and the
//     dimmed source word that ends each motion row. The original path/key goes into a hover hint (caller).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using UnityEngine;

namespace OpenMascotAI.Characters.Ui
{
    /// <summary>표정·모션 설정 창의 표시 이름 — 이름표·폴더 빼기·겹침 괄호·출처 표시.</summary>
    public static class MappingNames
    {
        /// <summary>
        /// 자동 생성 파일 이름(폴더·확장자 없이, 소문자) → 한국어 이름(번역 키). Characters/AutoGen/Live2DMotionCatalog가 만드는 33개 — 표정 4·대기 11·터치 6·반응 4·
        /// 민감 부위 6·머리 2. 모션 이름은 대기·터치·반응·머리를 통틀어 겹치지 않는다(부위 목록은 단계 없는 모션을 모두 보인다 — 대기 '갸웃'과 터치 '갸우뚱').
        /// 표에 없는 oma_ 파일은 폴더·확장자를 뺀 이름 그대로(스펙 §7).
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> AutoGenNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["oma_happy"] = "기쁨", ["oma_sad"] = "슬픔", ["oma_angry"] = "화남", ["oma_loading"] = "생각 중",   // loc-key — 표정(감정 칸과 같은 이름)
            ["oma_idle_breath"] = "숨쉬기", ["oma_idle_sway"] = "살랑살랑", ["oma_idle_look"] = "두리번", ["oma_idle_nod"] = "끄덕끄덕",   // loc-key — 대기
            ["oma_idle_tilt"] = "갸웃", ["oma_idle_happy_sway"] = "신나서 살랑", ["oma_idle_happy_hum"] = "콧노래", ["oma_idle_sad_droop"] = "축 처짐",   // loc-key
            ["oma_idle_sad_sigh"] = "한숨", ["oma_idle_angry_glance"] = "흘겨보기", ["oma_idle_angry_tap"] = "발 구르기",   // loc-key
            ["oma_touch_startle"] = "깜짝", ["oma_touch_happy"] = "기쁨", ["oma_touch_shy"] = "부끄러움",   // loc-key — 터치
            ["oma_touch_dislike"] = "싫음", ["oma_touch_tickle"] = "간지럼", ["oma_touch_tilt"] = "갸우뚱",   // loc-key
            ["oma_react_happy"] = "기쁨 반응", ["oma_react_sad"] = "슬픔 반응", ["oma_react_angry"] = "화남 반응", ["oma_react_loading"] = "생각 중 반응",   // loc-key — 반응
            ["oma_touch_chest_s0_flinch"] = "움찔 (가슴 1단계)", ["oma_touch_chest_s1_shrink_shake"] = "움츠리기 (가슴 2단계)",   // loc-key — 민감 부위
            ["oma_touch_chest_s2_swat_angry"] = "쳐 내기 (가슴 3단계)", ["oma_touch_lower_s0_guard"] = "가리기 (아래 1단계)",   // loc-key
            ["oma_touch_lower_s1_crouch_shy"] = "웅크리기 (아래 2단계)", ["oma_touch_lower_s2_stomp_angry"] = "발 구르며 화내기 (아래 3단계)",   // loc-key
            ["oma_touch_head_pat"] = "쓰다듬기", ["oma_touch_head_shake"] = "도리도리",   // loc-key — 머리
        };

        /// <summary>3D(VRM) 표준 표정 키 → 한국어 이름(번역 키) — 고르기 목록이 키("happy") 대신 보인다. 키는 풍선 도움말.</summary>
        public static readonly IReadOnlyDictionary<string, string> VrmPresetNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["happy"] = "기쁨", ["angry"] = "화남", ["sad"] = "슬픔", ["relaxed"] = "편안", ["surprised"] = "놀람", ["neutral"] = "무표정",   // loc-key
        };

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

        /// <summary>모션 줄의 출처 표시(SourceOf의 셋 — '목록 밖'은 OrphanWord).</summary>
        public static string SourceWord(CharacterUiModel.MotionSource source)
            => source == CharacterUiModel.MotionSource.Builtin ? BuiltinWord : source == CharacterUiModel.MotionSource.Program ? ProgramWord : AuthorWord;

        /// <summary>자동 생성 이름 꼴 — "기쁨 (자동 생성)"(표정 고르기 목록·3D 합성 표정).</summary>
        public static string AutoGenLabel(string name) => Loc.F("{0} (자동 생성)", name ?? "");

        /// <summary>폴더와 확장자(첫 '.' 뒤 전부 — .exp3.json·.motion3.json·.vrma)를 뗀 이름, 대소문자 그대로. 빈 값은 "".</summary>
        public static string Stem(string relPath)
        {
            var n = CharacterPaths.NormalizeRelative(relPath);
            var name = n.Substring(n.LastIndexOf('/') + 1);
            int dot = name.IndexOf('.');
            return dot > 0 ? name.Substring(0, dot) : name;
        }

        /// <summary>폴더 부분("motion/sub") — 폴더 없이 놓인 파일은 "".</summary>
        public static string Folder(string relPath)
        {
            var n = CharacterPaths.NormalizeRelative(relPath);
            int slash = n.LastIndexOf('/');
            return slash > 0 ? n.Substring(0, slash) : "";
        }

        /// <summary>자동 생성 파일(oma_)이 이름표에 있으면 번역된 이름과 true.</summary>
        public static bool TryAutoGenName(string relPath, out string name)
        {
            name = null;
            if (!AutoGen.Live2DAutoSet.IsOwnFile(relPath)) return false;
            if (!AutoGenNames.TryGetValue(Stem(relPath).ToLowerInvariant(), out var ko)) return false;
            name = Loc.T(ko);
            return true;
        }

        /// <summary>
        /// 줄 이름 목록(relPaths와 같은 차례) — 이름표에 있는 자동 생성 파일은 그 이름, 나머지는 폴더·확장자를 뺀 이름. 표에 없는 이름이 같은 목록에서 겹치면
        /// (대소문자 무시) 폴더를 괄호로 붙인다("hiyori_m01 (motion)") — 폴더 없이 놓인 파일은 이름 그대로. 표 이름은 겹쳐도 그대로(출처 표시가 가른다).
        /// </summary>
        public static List<string> DisplayNames(IReadOnlyList<string> relPaths)
        {
            var list = relPaths ?? Array.Empty<string>();
            var names = new List<string>(list.Count);
            var fromTable = new List<bool>(list.Count);
            foreach (var p in list)
            {
                bool table = TryAutoGenName(p, out var auto);
                names.Add(table ? auto : Stem(p));
                fromTable.Add(table);
            }
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < names.Count; i++)
                if (!fromTable[i]) counts[names[i]] = counts.TryGetValue(names[i], out var c) ? c + 1 : 1;
            for (int i = 0; i < names.Count; i++)
            {
                if (fromTable[i] || counts[names[i]] < 2) continue;
                var folder = Folder(list[i]);
                if (folder.Length > 0) names[i] = names[i] + " (" + folder + ")";
            }
            return names;
        }

        /// <summary>
        /// 2D 표정 고르기 목록의 이름(relPaths와 같은 차례) — 자동 생성은 "기쁨 (자동 생성)", 캐릭터 파일은 DisplayNames(폴더·확장자 빼기·겹침 괄호).
        /// </summary>
        public static List<string> ExpressionLabels(IReadOnlyList<string> relPaths)
        {
            var list = relPaths ?? Array.Empty<string>();
            var names = DisplayNames(list);
            for (int i = 0; i < names.Count; i++)
                if (TryAutoGenName(list[i], out var auto)) names[i] = AutoGenLabel(auto);
            return names;
        }

        /// <summary>3D 표준 표정 키의 이름 — 표에 있으면 번역된 한국어 이름, 없으면(사용자 정의 키) 키 그대로.</summary>
        public static string VrmKeyLabel(string key)
            => key != null && VrmPresetNames.TryGetValue(key, out var ko) ? Loc.T(ko) : key ?? "";

        /// <summary>
        /// 모션 줄 라벨 — 이름(파일에서 온 글이라 TMP 태그로 읽지 않는다 — noparse) + 두 칸 + 출처 표시(흐린 색 — UiTheme.TextSecondary). 줄 프리팹(MotionRow)은 그대로 둔다.
        /// </summary>
        public static string RowLabel(string name, string sourceWord)
            => "<noparse>" + (name ?? "") + "</noparse>  <color=#" + ColorUtility.ToHtmlStringRGB(UiTheme.TextSecondary) + ">" + (sourceWord ?? "") + "</color>";
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingNames.cs.meta`:

```
fileFormatVersion: 2
guid: fa08929a24a8435fb33310f6e08fbae5
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingWindowModel.cs` — 창 글과 고급 카드:

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Characters/Ui/MappingWindowModel.cs
// 표정·모션 설정 창(옛 '캐릭터 매핑')의 글과 규칙(순수 — 캐릭터 앱 C8, 스펙 2026-10-16 character-app-ui §7·§4-7·§9-1 ⑧·§5-1): 고급 카드 둘(부위별 터치 반응·진단 —
// 결정 8, 같은 '고급 설정 보기'를 따른다), 제목 옆 '바로 저장'과 맨 위 한 줄, 버튼과 버튼 위 안내, 결과 한 줄(만들기·지우기·다시 배정 — 기본 보기에서도 보이는 상태
// 줄), 빈 목록 경고, 실패 알림(제목 = 하려던 일, 본문 = 무슨 일인지 + 할 일, 원문·경로는 '▸ 자세히' — 부르는 쪽이 CharacterAlert.Show(제목, 본문, 자세히)).
// 진단(로드·재빌드 기록)은 개발자가 읽는 글이라 번역하지 않고 설정 창 '개발자 도구' 탭 '캐릭터' 카드로 보낸다 — 이 창의 진단 카드(고급)는 그곳을 가리킨다.
// 부르는 곳: GUI/CharacterUi/CharacterMappingController(.AutoGenerate·.Motions). EditMode MappingWindowModelTests.
// EN: Copy and rules for the expressions & motions window — the two advanced cards, the "Saves instantly" note, button labels and hints,
//     the result line shown in the simple view, the empty-list warning and the failure alerts (raw detail goes into the Details fold).
//     Load/rebuild diagnostics are developer output and move to the Developer tools tab; the advanced diagnostics card points there.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Characters.Ui
{
    /// <summary>표정·모션 설정 창의 글과 고급 카드 규칙.</summary>
    public static class MappingWindowModel
    {
        /// <summary>고급 카드(스펙 §4-7 — 결정 8): 부위별 터치 반응(GroupCard)·진단(DiagCard). 창의 다른 카드는 기본이다.</summary>
        public static readonly IReadOnlyList<string> AdvancedCards = new[] { "GroupCard", "DiagCard" };

        /// <summary>카드가 보이는가 — 고급 카드는 '고급 설정 보기'가 켜졌을 때만, 나머지는 늘.</summary>
        public static bool IsCardShown(string cardName, bool advanced) => advanced || !AdvancedCards.Contains(cardName);

        // ── 바로 저장(스펙 §9-1 ⑧ — 창의 모든 변경은 그 자리에서 캐릭터 파일에 저장된다) ──
        /// <summary>맨 위 한 줄 — 바로 저장되고, 처음부터 다시 하는 길은 [폴더 파일로 다시 배정].</summary>
        public const string SaveNote = "바꾸면 바로 저장돼요. 연결을 처음부터 다시 하려면 [폴더 파일로 다시 배정]을 쓰세요.";   // loc-key

        // ── 버튼(제목은 실패 알림의 제목으로도 쓴다 — 하려던 일) ──
        /// <summary>[표정·모션 만들기].</summary>
        public const string GenerateTitle = "표정·모션 만들기";   // loc-key
        /// <summary>[폴더 파일로 다시 배정](옛 [폴더 파일로 자동 배정] — 씬 버튼 글 Settings/SettingsLayoutSpec.MappingAutoMapLabel과 같은 글).</summary>
        public const string AutoMapTitle = "폴더 파일로 다시 배정";   // loc-key
        /// <summary>[만든 표정·모션 지우기](옛 [만든 표정·모션 삭제]) — 만든 파일이 있을 때 [표정·모션 만들기] 자리의 이름.</summary>
        public const string DeleteGeneratedTitle = "만든 표정·모션 지우기";   // loc-key
        /// <summary>3D 캐릭터에서 꺼진 [표정·모션 만들기]의 이름 — 꺼진 까닭을 버튼에(2D만 된다).</summary>
        public const string Only2DFormat = "{0} (2D 전용)";   // loc-key

        /// <summary>[표정·모션 만들기] 자리 버튼의 이름 — 3D는 "(2D 전용)", 2D는 만든 파일이 있으면 [만든 표정·모션 지우기].</summary>
        public static string GenerateButtonLabel(bool vrm, bool generated)
            => vrm ? Loc.F(Only2DFormat, Loc.T(GenerateTitle)) : Loc.T(generated ? DeleteGeneratedTitle : GenerateTitle);

        // ── 버튼 위 안내(ActionsHint — 씬의 자리 글은 비웠다, 창이 열릴 때마다 이 글) ──
        /// <summary>만들기 안내.</summary>
        public const string GenerateHint = "표정·모션 만들기: 이 캐릭터에 맞는 표정·모션을 새로 만들어 목록에 '자동 생성'으로 넣어요(캐릭터 원래 파일은 그대로).";   // loc-key
        /// <summary>지우기 안내(스펙 §7).</summary>
        public const string DeleteGeneratedHint = "만든 표정·모션 지우기: 자동으로 만든 파일만 지우고 연결을 풀어요(캐릭터 원래 파일은 그대로).";   // loc-key
        /// <summary>다시 배정 안내.</summary>
        public const string AutoMapHint = "폴더 파일로 다시 배정: 폴더의 표정·모션 파일을 이름에 맞춰 처음부터 다시 연결해요(직접 고른 연결은 풀려요).";   // loc-key
        /// <summary>3D 안내(스펙 §7 — 옛 진단 카드 맨 앞 줄, 폴더 이름은 진단 카드(고급)에).</summary>
        public const string VrmHint = "3D 캐릭터는 폴더의 움직임 파일과 기본 제공 움직임을 함께 보여 줘요. 표정·모션 만들기는 2D 캐릭터만 돼요.";   // loc-key

        /// <summary>버튼 위 안내 두 줄 — 첫 줄은 3D 안내 또는 만들기·지우기 안내, 둘째 줄은 다시 배정 안내.</summary>
        public static string ActionsHint(bool vrm, bool generated)
            => (vrm ? Loc.T(VrmHint) : Loc.T(generated ? DeleteGeneratedHint : GenerateHint)) + "\n" + Loc.T(AutoMapHint);

        // ── 상태 줄(맨 위 한 줄 아래 — 기본 보기에서도 보인다, 다음에 창을 다시 채우면 지운다) ──
        /// <summary>목록 카드가 켜진 모션 0개일 때 카드 안의 한 줄(스펙 §7 — 옛 '⚠ 체크된 모션이 없어…').</summary>
        public const string EmptyListHint = "켜진 모션이 없어서 이 목록의 움직임은 나오지 않아요.";   // loc-key
        /// <summary>[캐릭터에서 고르기]를 누른 뒤 — 다음 클릭 한 번을 부위로 받는다.</summary>
        public const string PickHint = "캐릭터에서 이 부위로 쓸 곳을 눌러 주세요(창을 닫으면 그만둬요).";   // loc-key
        /// <summary>다시 배정 결과(옛 '폴더 파일로 다시 배정했습니다.').</summary>
        public const string AutoMapDone = "폴더 파일로 다시 배정했어요.";   // loc-key
        /// <summary>만들기 결과 틀(스펙 §7).</summary>
        public const string GenerateDoneFormat = "만들었어요 — 표정 {0}개 · 대기 모션 {1}개 · 터치 반응 {2}개 · 민감 부위 반응 {3}개 · 머리 쓰다듬기 {4}개";   // loc-key
        /// <summary>지우기 결과 틀.</summary>
        public const string DeleteGeneratedDoneFormat = "만든 표정·모션 파일 {0}개를 지웠어요.";   // loc-key
        /// <summary>결과 뒤에 붙는 저장 실패 한 줄(옛 '⚠ 매니페스트 저장 실패 — 다음 실행에는 연결…이 남지 않습니다' — 알림 창도 함께 뜬다).</summary>
        public const string NotSavedNote = "다만 캐릭터 설정 파일을 저장하지 못해 앱을 다시 켜면 이번 변경이 사라져요.";   // loc-key
        /// <summary>창을 채우다 실패했을 때(옛 '⚠ 매핑 정보를 채우지 못했습니다: {0} — {1}' — 원문은 앱 기록에).</summary>
        public const string FillFailed = "목록을 채우지 못했어요. [목록 새로고침]을 눌러 보세요.";   // loc-key

        /// <summary>만들기 결과 한 줄.</summary>
        public static string GenerateDone(int expressions, int idle, int touch, int sensitive, int head)
            => Loc.F(GenerateDoneFormat, expressions, idle, touch, sensitive, head);
        /// <summary>지우기 결과 한 줄.</summary>
        public static string DeleteGeneratedDone(int files) => Loc.F(DeleteGeneratedDoneFormat, files);
        /// <summary>결과 한 줄에 저장 실패를 붙인다(saved면 그대로).</summary>
        public static string WithSaveResult(string line, bool saved) => saved ? line : line + "\n" + Loc.T(NotSavedNote);

        // ── 부위(고급 카드) ──
        /// <summary>[부위 추가]가 붙이는 새 부위의 이름 틀(옛 '그룹 {0}').</summary>
        public const string NewPartFormat = "부위 {0}";   // loc-key
        /// <summary>[부위 추가]가 붙이는 n번째 부위의 이름.</summary>
        public static string NewPartName(int n) => Loc.F(NewPartFormat, n);

        // ── 진단 카드(고급 — 기술 기록은 개발자 도구로) ──
        /// <summary>진단 카드 글 — 기술 기록이 있는 곳(번역하지 않는 개발자 글이라 이 창에 쏟지 않는다).</summary>
        public const string DiagnosticsPointer = "캐릭터를 불러올 때 남긴 기술 기록은 설정 창 '개발자 도구' 탭의 '캐릭터' 카드에 있어요.";   // loc-key
        /// <summary>3D 캐릭터의 기본 제공 움직임이 든 폴더(진단 카드 — 스펙 §7 '폴더 이름은 자세히').</summary>
        public const string BuiltinFolderFormat = "기본 제공 움직임 폴더: {0}";   // loc-key

        /// <summary>진단 카드 글 — 가리키는 줄, 3D면 기본 제공 움직임 폴더(앱 폴더 기준 상대 경로).</summary>
        public static string DiagnosticsCardText(bool vrm)
            => Loc.T(DiagnosticsPointer) + (vrm ? "\n" + Loc.F(BuiltinFolderFormat, CharacterPaths.PackDirName + "/" + CharacterPaths.DefaultVrmaDirName) : "");

        // ── 실패 알림(CharacterAlert — 제목 = 하려던 일, 본문 = 무슨 일인지 + 할 일, 원문·경로는 '▸ 자세히') ──
        /// <summary>캐릭터 파일(model3·vrm)을 읽지 못해 다시 배정·만들기를 하지 않았다.</summary>
        public const string ReadFailed = "캐릭터 파일을 읽지 못해 아무것도 바꾸지 않았어요. 캐릭터 폴더의 파일이 그대로 있는지 확인해 주세요.";   // loc-key
        /// <summary>캐릭터를 아직 다 불러오지 못했다(만들기).</summary>
        public const string NotLoaded = "캐릭터를 아직 다 불러오지 못했어요. 잠시 뒤 다시 해 주세요.";   // loc-key
        /// <summary>캐릭터 설정의 model3 경로가 잘못됐거나 캐릭터 폴더 밖이다(만들기).</summary>
        public const string BadModelPath = "캐릭터 파일 위치를 알 수 없어 만들지 않았어요. [폴더 파일로 다시 배정]을 한 뒤 다시 해 주세요.";   // loc-key
        /// <summary>만들 수 있는 것이 없었다(움직일 부분을 찾지 못함).</summary>
        public const string NothingToBuild = "이 캐릭터에서는 표정·모션을 만들 수 없었어요. 움직일 수 있는 부분을 찾지 못했어요.";   // loc-key
        /// <summary>만든 파일을 하나도 쓰지 못했다.</summary>
        public const string WriteFailed = "만든 파일을 캐릭터 폴더에 저장하지 못했어요. 폴더 쓰기 권한과 디스크 공간을 확인해 주세요.";   // loc-key
        /// <summary>모션 미리보기 실패 알림의 제목.</summary>
        public const string PreviewTitle = "미리보기";   // loc-key
        /// <summary>모션 미리보기 실패(옛 '로드되지 않은 모션입니다: {0}'·'모션 파일을 읽을 수 없습니다: {0}' — 파일은 자세히).</summary>
        public const string PreviewFailed = "이 움직임을 불러오지 못해 미리 보여 줄 수 없어요.";   // loc-key
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingWindowModel.cs.meta`:

```
fileFormatVersion: 2
guid: 3f02f800e217499cb1de0b2e6b7d11da
```

표정 고르기 이름·3D 표준 키·저장 실패 본문과 자세히·진단 끝줄:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs` — «// (캐릭터가 없거나 기본 캐릭터 — C4a 검토 후속). Unity »:

바꾸기 전:
```csharp
// (캐릭터가 없거나 기본 캐릭터 — C4a 검토 후속). Unity 위젯을 모르므로 EditMode 테스트가 덮는다.
```
바꾼 뒤:
```csharp
// (캐릭터가 없거나 기본 캐릭터 — C4a 검토 후속). 표정 고르기 목록·3D 표준 키의 표시 이름은 MappingNames(캐릭터 앱 C8 — 파일 경로·키 대신 이름, 원래 값은 풍선),
// 캐릭터 설정 파일 저장 실패 알림은 본문 + '▸ 자세히'(ManifestSaveFailedBody·Detail — 스펙 §7). Unity 위젯을 모르므로 EditMode 테스트가 덮는다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs` — `DiagnosticsFooter` 근처:

바꾸기 전:
```csharp
        /// <summary>재빌드는 텍스처·파라미터 배선을 다시 조사하지 않는다는 안내(진단 맨 끝).</summary>
        public static string DiagnosticsFooter => Loc.T("(텍스처·파라미터 배선 정보는 캐릭터 재로드 후 갱신됩니다)");
```
바꾼 뒤:
```csharp
        /// <summary>재빌드는 텍스처·파라미터 배선을 다시 조사하지 않는다는 안내(진단 맨 끝 — 개발자 도구 '캐릭터' 카드, 해요체 — 캐릭터 앱 C8).</summary>
        public static string DiagnosticsFooter => Loc.T("(텍스처·파라미터 연결 정보는 캐릭터를 다시 불러와야 바뀌어요)");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs` — `VrmProceduralKeys` 근처:

바꾸기 전:
```csharp
        // ── VRM 표정 키 옵션(3D 매핑 창): 프리셋(감정 6개, 표시 순서 고정·한글 힌트) → 커스텀(이름 순). blink/aa 등 절차 키는 제외.
        static readonly (string key, string label)[] VrmPresetOrder =
        {
            ("happy", "happy (기쁨)"), ("angry", "angry (화남)"), ("sad", "sad (슬픔)"), ("relaxed", "relaxed (편안)"), ("surprised", "surprised (놀람)"), ("neutral", "neutral (무표정)"),   // loc-key — 표시할 때 Loc.T
        };
        /// <summary>립싱크·깜빡임·시선 등 런타임이 절차적으로 구동하는 VRM 표정 키 — 감정 슬롯에 매핑할 대상이 아니라 드롭다운에서 뺀다.</summary>
        static readonly HashSet<string> VrmProceduralKeys = new HashSet<string>(StringComparer.Ordinal) { "aa", "ih", "ou", "ee", "oh", "blink", "blinkLeft", "blinkRight", "lookUp", "lookDown", "lookLeft", "lookRight" };

        /// <summary>VRM 표정 드롭다운: 없음 → (로딩 슬롯·슬롯 미지정·현재 값이 합성 키이면) 합성 로딩 → 프리셋(한글 힌트) → 커스텀(절차 키 제외).</summary>
```
바꾼 뒤:
```csharp
        // ── VRM 표정 키 옵션(3D 표정·모션 창): 프리셋(감정 6개, 표시 순서 고정·한국어 이름 — MappingNames.VrmPresetNames, 키는 풍선) → 커스텀(이름 순). blink/aa 등 절차 키는 제외.
        static readonly string[] VrmPresetOrder = { "happy", "angry", "sad", "relaxed", "surprised", "neutral" };
        /// <summary>립싱크·깜빡임·시선 등 런타임이 절차적으로 구동하는 VRM 표정 키 — 감정 슬롯에 매핑할 대상이 아니라 드롭다운에서 뺀다.</summary>
        static readonly HashSet<string> VrmProceduralKeys = new HashSet<string>(StringComparer.Ordinal) { "aa", "ih", "ou", "ee", "oh", "blink", "blinkLeft", "blinkRight", "lookUp", "lookDown", "lookLeft", "lookRight" };

        /// <summary>VRM 표정 드롭다운: 없음 → (로딩 슬롯·슬롯 미지정·현재 값이 합성 키이면) 합성 로딩 → 프리셋(한국어 이름) → 커스텀(키 그대로 — 사용자 데이터, 절차 키 제외).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs` — «foreach (var (key, label) in VrmPresetOr»:

바꾸기 전:
```csharp
            foreach (var (key, label) in VrmPresetOrder) if (keys.Contains(key)) Add(key, Loc.T(label));
            var presetSet = new HashSet<string>(VrmPresetOrder.Select(p => p.key), StringComparer.Ordinal);
```
바꾼 뒤:
```csharp
            foreach (var key in VrmPresetOrder) if (keys.Contains(key)) Add(key, MappingNames.VrmKeyLabel(key));
            var presetSet = new HashSet<string>(VrmPresetOrder, StringComparer.Ordinal);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs` — `BuildExpressionOptions` 근처:

바꾸기 전:
```csharp
        /// <summary>2D 표정 드롭다운: "없음" → 폴더의 .exp3.json(정렬순). currentFile(대소문자 무시)이 선택.</summary>
        public static Options BuildExpressionOptions(IEnumerable<string> folderFiles, string currentFile)
        {
            var o = new Options();
            o.Labels.Add(NoneLabel); o.Ids.Add("");
            foreach (var f in ExpressionFiles(folderFiles))
            {
                if (string.Equals(f, currentFile, StringComparison.OrdinalIgnoreCase)) o.SelectedIndex = o.Ids.Count;
                o.Labels.Add(f); o.Ids.Add(f);
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 2D 표정 드롭다운: "없음" → 폴더의 .exp3.json(정렬순). currentFile(대소문자 무시)이 선택. 이름은 MappingNames.ExpressionLabels(자동 생성은 "기쁨 (자동 생성)",
        /// 캐릭터 파일은 폴더·확장자를 뺀 이름 — 캐릭터 앱 C8), 파일 경로는 Ids(풍선 도움말).
        /// </summary>
        public static Options BuildExpressionOptions(IEnumerable<string> folderFiles, string currentFile)
        {
            var o = new Options();
            o.Labels.Add(NoneLabel); o.Ids.Add("");
            var files = ExpressionFiles(folderFiles);
            var labels = MappingNames.ExpressionLabels(files);
            for (int i = 0; i < files.Count; i++)
            {
                if (string.Equals(files[i], currentFile, StringComparison.OrdinalIgnoreCase)) o.SelectedIndex = o.Ids.Count;
                o.Labels.Add(labels[i]); o.Ids.Add(files[i]);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs` — `ManifestSaveFailedMessage` 근처:

바꾸기 전:
```csharp
        /// <summary>매니페스트 저장 실패 알림 본문. 파일명이 전 캐릭터 공통(lucia.character.json — 레거시 명명)이라
        /// 파일명만 보여주면 "루시아 에러"로 오인한다(2026-08-29 제보) — 캐릭터 표시명과 잠금 힌트를 함께 담는다.</summary>
        public static string ManifestSaveFailedMessage(string displayName)
        {
            return string.IsNullOrEmpty(displayName)
                ? Loc.F("캐릭터 설정({0})을 저장하지 못했습니다.\n다른 프로그램(백신·압축 프로그램 등)이 파일을 잠갔을 수 있습니다 — 잠시 후 다시 시도하세요.", CharacterManifest.FileName)
                : Loc.F("'{0}'의 캐릭터 설정({1})을 저장하지 못했습니다.\n다른 프로그램(백신·압축 프로그램 등)이 파일을 잠갔을 수 있습니다 — 잠시 후 다시 시도하세요.", displayName, CharacterManifest.FileName);
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 캐릭터 설정 파일 저장 실패 알림 본문(스펙 2026-10-16 character-app-ui §7 — 캐릭터 앱 C8): 무슨 일인지와 그 결과. 파일 이름·경로·캐릭터 이름은 '▸ 자세히'
        /// (ManifestSaveFailedDetail). 부르는 곳: 표정·모션 창·캐릭터 카드·감정 이미지 카드(CharacterAlert.Show(제목, 본문, 자세히)).
        /// </summary>
        public static string ManifestSaveFailedBody => Loc.T("캐릭터 설정 파일을 저장하지 못했어요. 앱을 다시 켜면 이번 변경이 사라져요.");

        /// <summary>
        /// 저장 실패 알림의 '▸ 자세히' — 캐릭터 이름(비면 뺀다)과 파일 경로(dir가 비면 파일 이름만), 그리고 잠금 힌트. 파일 이름이 모든 캐릭터에 같아(lucia.character.json —
        /// 옛 이름) 이름만 보이면 "루시아 오류"로 오인한다(2026-08-29 제보) — 캐릭터 이름을 함께 둔다.
        /// </summary>
        public static string ManifestSaveFailedDetail(string displayName, string dir)
        {
            var path = string.IsNullOrEmpty(dir) ? CharacterManifest.FileName : System.IO.Path.Combine(dir, CharacterManifest.FileName);
            var who = string.IsNullOrEmpty(displayName) ? path : displayName + " — " + path;
            return who + "\n" + Loc.T("다른 프로그램(백신·압축 프로그램 등)이 파일을 잠갔을 수 있어요.");
```

합성 표정 이름:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/VrmSyntheticExpressions.cs` — `LoadingLabel` 근처:

바꾸기 전:
```csharp
        /// <summary>매핑 UI 드롭다운에 보이는 로딩 합성 표정 이름(번역).</summary>
        public static string LoadingLabel => Loc.T("로딩 합성 (눈 위로·살짝 놀람, 자동)");
```
바꾼 뒤:
```csharp
        /// <summary>표정·모션 창 고르기 목록에 보이는 로딩 합성 표정 이름(번역 — 감정 칸 이름 '생각 중' + 자동 생성 표시, 캐릭터 앱 C8). 키(oma:loading)는 풍선.</summary>
        public static string LoadingLabel => Ui.MappingNames.AutoGenLabel(Loc.T("생각 중"));
```

저장 실패 알림을 부르던 셋 — 본문 + '▸ 자세히'(캐릭터 이름·파일 경로):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — «if (!m.Save(_host.Current.Entry.Dir)) { »:

바꾸기 전:
```csharp
            if (!m.Save(_host.Current.Entry.Dir)) { CharacterAlert.Show(Loc.T("저장 실패"), CharacterUiModel.ManifestSaveFailedMessage(m.displayName)); return; }
```
바꾼 뒤:
```csharp
            if (!m.Save(_host.Current.Entry.Dir))
            {
                // 본문 + '▸ 자세히'(캐릭터 이름·파일 경로 — 캐릭터 앱 C8, 스펙 §7)
                CharacterAlert.Show(Loc.T("저장 실패"), CharacterUiModel.ManifestSaveFailedBody, CharacterUiModel.ManifestSaveFailedDetail(m.displayName, _host.Current.Entry.Dir));
                return;
            }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «/// <summary>매니페스트를 캐릭터 폴더에 기록한다. 실패하면 알»:

바꾸기 전:
```csharp
        /// <summary>매니페스트를 캐릭터 폴더에 기록한다. 실패하면 알림 팝업을 띄우고 false — 호출부는 메모리 상태를 유지한 채 진행한다.</summary>
        bool SaveManifest()
        {
            if (C == null || M == null) return false;
            if (M.Save(C.Entry.Dir)) return true;
            CharacterAlert.Show(Loc.T("저장 실패"), CharacterUiModel.ManifestSaveFailedMessage(M?.displayName));
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 매니페스트를 캐릭터 폴더에 기록한다. 실패하면 알림 팝업(본문 + '▸ 자세히' — 캐릭터 이름·파일 경로, 캐릭터 앱 C8)을 띄우고 false — 호출부는 메모리 상태를
        /// 유지한 채 진행한다.
        /// </summary>
        bool SaveManifest()
        {
            if (C == null || M == null) return false;
            if (M.Save(C.Entry.Dir)) return true;
            CharacterAlert.Show(Loc.T("저장 실패"), CharacterUiModel.ManifestSaveFailedBody, CharacterUiModel.ManifestSaveFailedDetail(M.displayName, C.Entry.Dir));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/EmotionImageCardController.cs` — «if (!saved) CharacterAlert.Show(Loc.T("저»:

바꾸기 전:
```csharp
            if (!saved) CharacterAlert.Show(Loc.T("저장 실패"), Loc.F("{0}\n이미지는 바뀌었고 다음에 저장할 때 함께 기록돼요.", CharacterUiModel.ManifestSaveFailedMessage(m.displayName)));
```
바꾼 뒤:
```csharp
            if (!saved)
                CharacterAlert.Show(Loc.T("저장 실패"), Loc.F("{0}\n이미지는 바뀌었고 다음에 저장할 때 함께 기록돼요.", CharacterUiModel.ManifestSaveFailedBody),
                    CharacterUiModel.ManifestSaveFailedDetail(m.displayName, dir));   // 캐릭터 이름·파일 경로는 '▸ 자세히'(캐릭터 앱 C8)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/EmotionImageCardController.cs` — «CharacterAlert.Show(Loc.T("저장 실패"), Char»:

바꾸기 전:
```csharp
                CharacterAlert.Show(Loc.T("저장 실패"), CharacterUiModel.ManifestSaveFailedMessage(m.displayName));
```
바꾼 뒤:
```csharp
                CharacterAlert.Show(Loc.T("저장 실패"), CharacterUiModel.ManifestSaveFailedBody, CharacterUiModel.ManifestSaveFailedDetail(m.displayName, dir));
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Characters.Tests.CharacterUiModelTests|OpenMascotAI.Characters.Tests.MappingNamesTests|OpenMascotAI.Characters.Tests.MappingWindowModelTests", "-testResults", "$Proj\Logs\c7c8_t5.xml", "-logFile", "$Proj\Logs\c7c8_t5.log")
Read-TestRun "$Proj\Logs\c7c8_t5.xml"
Show-CompileErrors "$Proj\Logs\c7c8_t5.log"
```

Expected: `total=48 passed=48 failed=0`(CharacterUiModel 36 + MappingNames 6 + MappingWindowModel 6), `error CS` 없음(저장 실패 알림을 부르던 셋까지 컴파일된다).

- [ ] **Step 5: 번역 표 — `sync` 한 번, 채움 하나, 게이트 `--prune`**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +61 −10 → 1078개`, `web: +0 −0 → 1702개`. 지운 것은 열 — 옛 저장 실패 글 둘·옛 진단 끝줄·3D 표준 키의 옛 이름 여섯("happy (기쁨)" 꼴)·옛 합성 표정 이름; 더한 것은 아래 채움의 예순하나 — 이름표 이름 스물여덟(모션·민감 부위·머리 — 표정 넷 '기쁨'·'슬픔'·'화남'·'생각 중'과 터치 '기쁨'은 이미 있는 키)과 3D 표준 키의 새 셋('편안'·'놀람'·'무표정'), 출처 표시 셋·그 풍선·'{0} (자동 생성)', 창 글 스물둘(맨 위 한 줄·버튼·안내·상태 줄·진단 카드·실패 알림 — Task 6이 화면에 붙인다), 새 저장 실패 본문·자세히의 잠금 힌트·진단 끝줄. 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c7c8_t5_client.json`(이름표의 영어는 동작을 그대로 — 실측 때 한국어 이름과 함께 맞춘다; 버튼 이름은 번역 표에 있는 꼴 'Create expressions/motions'·'Refresh list')

```json
{
 "숨쉬기": "Breathing",
 "살랑살랑": "Swaying",
 "두리번": "Looking around",
 "끄덕끄덕": "Nodding",
 "갸웃": "Head tilt",
 "신나서 살랑": "Happy sway",
 "콧노래": "Humming",
 "축 처짐": "Drooping",
 "한숨": "Sighing",
 "흘겨보기": "Side glare",
 "발 구르기": "Foot tapping",
 "깜짝": "Startled",
 "부끄러움": "Shy",
 "싫음": "Dislike",
 "간지럼": "Ticklish",
 "갸우뚱": "Puzzled tilt",
 "기쁨 반응": "Happy reaction",
 "슬픔 반응": "Sad reaction",
 "화남 반응": "Angry reaction",
 "생각 중 반응": "Thinking reaction",
 "움찔 (가슴 1단계)": "Flinch (chest, stage 1)",
 "움츠리기 (가슴 2단계)": "Shrink back (chest, stage 2)",
 "쳐 내기 (가슴 3단계)": "Swat away (chest, stage 3)",
 "가리기 (아래 1단계)": "Cover up (lower, stage 1)",
 "웅크리기 (아래 2단계)": "Crouch (lower, stage 2)",
 "발 구르며 화내기 (아래 3단계)": "Angry stomp (lower, stage 3)",
 "쓰다듬기": "Head pat",
 "도리도리": "Head shake",
 "편안": "Relaxed",
 "놀람": "Surprised",
 "무표정": "Neutral",
 "자동 생성": "Auto-generated",
 "기본 제공": "Built-in",
 "목록 밖": "Not in folder",
 "폴더에서 찾지 못했지만 연결돼 있는 파일이에요": "This file is linked but wasn't found in the folder",
 "{0} (자동 생성)": "{0} (auto-generated)",
 "바꾸면 바로 저장돼요. 연결을 처음부터 다시 하려면 [폴더 파일로 다시 배정]을 쓰세요.": "Changes save instantly. To redo the links from scratch, use [Reassign from folder files].",
 "만든 표정·모션 지우기": "Delete created expressions/motions",
 "표정·모션 만들기: 이 캐릭터에 맞는 표정·모션을 새로 만들어 목록에 '자동 생성'으로 넣어요(캐릭터 원래 파일은 그대로).": "Create expressions/motions: makes new expressions and motions that fit this character and adds them to the lists as 'Auto-generated' (the character's own files stay).",
 "만든 표정·모션 지우기: 자동으로 만든 파일만 지우고 연결을 풀어요(캐릭터 원래 파일은 그대로).": "Delete created expressions/motions: deletes only the automatically made files and unlinks them (the character's own files stay).",
 "폴더 파일로 다시 배정: 폴더의 표정·모션 파일을 이름에 맞춰 처음부터 다시 연결해요(직접 고른 연결은 풀려요).": "Reassign from folder files: relinks the folder's expression and motion files by name from scratch (links you picked yourself are removed).",
 "3D 캐릭터는 폴더의 움직임 파일과 기본 제공 움직임을 함께 보여 줘요. 표정·모션 만들기는 2D 캐릭터만 돼요.": "3D characters show the motion files in their folder together with the built-in motions. Creating expressions/motions works only for 2D characters.",
 "켜진 모션이 없어서 이 목록의 움직임은 나오지 않아요.": "No motions are on, so nothing in this list will play.",
 "캐릭터에서 이 부위로 쓸 곳을 눌러 주세요(창을 닫으면 그만둬요).": "Click the spot on the character to use for this part (closing the window cancels).",
 "폴더 파일로 다시 배정했어요.": "Reassigned from folder files.",
 "만들었어요 — 표정 {0}개 · 대기 모션 {1}개 · 터치 반응 {2}개 · 민감 부위 반응 {3}개 · 머리 쓰다듬기 {4}개": "Created — {0} expressions · {1} idle motions · {2} touch reactions · {3} sensitive-area reactions · {4} head pats",
 "만든 표정·모션 파일 {0}개를 지웠어요.": "Deleted {0} created expression/motion files.",
 "다만 캐릭터 설정 파일을 저장하지 못해 앱을 다시 켜면 이번 변경이 사라져요.": "However, the character settings file couldn't be saved, so this change will be lost when the app restarts.",
 "목록을 채우지 못했어요. [목록 새로고침]을 눌러 보세요.": "Couldn't fill the lists. Try [Refresh list].",
 "부위 {0}": "Part {0}",
 "캐릭터를 불러올 때 남긴 기술 기록은 설정 창 '개발자 도구' 탭의 '캐릭터' 카드에 있어요.": "The technical records from loading the character are in the 'Character' card of the 'Developer tools' tab in the settings window.",
 "기본 제공 움직임 폴더: {0}": "Built-in motion folder: {0}",
 "캐릭터 파일을 읽지 못해 아무것도 바꾸지 않았어요. 캐릭터 폴더의 파일이 그대로 있는지 확인해 주세요.": "Couldn't read the character file, so nothing was changed. Check that the files in the character folder are still there.",
 "캐릭터를 아직 다 불러오지 못했어요. 잠시 뒤 다시 해 주세요.": "The character hasn't finished loading yet. Try again in a moment.",
 "캐릭터 파일 위치를 알 수 없어 만들지 않았어요. [폴더 파일로 다시 배정]을 한 뒤 다시 해 주세요.": "Couldn't tell where the character file is, so nothing was created. Use [Reassign from folder files], then try again.",
 "이 캐릭터에서는 표정·모션을 만들 수 없었어요. 움직일 수 있는 부분을 찾지 못했어요.": "Couldn't create expressions/motions for this character. No movable parts were found.",
 "만든 파일을 캐릭터 폴더에 저장하지 못했어요. 폴더 쓰기 권한과 디스크 공간을 확인해 주세요.": "Couldn't save the created files to the character folder. Check the folder's write permission and the free disk space.",
 "이 움직임을 불러오지 못해 미리 보여 줄 수 없어요.": "Couldn't load this motion, so it can't be previewed.",
 "캐릭터 설정 파일을 저장하지 못했어요. 앱을 다시 켜면 이번 변경이 사라져요.": "Couldn't save the character settings file. This change will be lost when the app restarts.",
 "다른 프로그램(백신·압축 프로그램 등)이 파일을 잠갔을 수 있어요.": "Another program (antivirus, archiver, etc.) may have locked the file.",
 "(텍스처·파라미터 연결 정보는 캐릭터를 다시 불러와야 바뀌어요)": "(Texture and parameter wiring info updates only after the character reloads)"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c7c8_t5_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 61개 채움`, `[]`, `OK`; 첫 게이트는 종료 코드 1과 '고쳐짐' 세 줄 — `haeyo|ko|hamnida||'{0}'의 캐릭터 설정({1})을 저장하지 못했습니다. …`·`haeyo|ko|hamnida||(텍스처·파라미터 배선 정보는 캐릭터 재로드 후 갱신됩니다)`·`haeyo|ko|hamnida||캐릭터 설정({0})을 저장하지 못했습니다. …`(요약 `위반 31건 · 기준치 29건 · 예외 5건 · 새 위반 0 · 고쳐짐 3`); `--prune` 뒤 `위반 31건 · 기준치 26건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`. 표정·모션 창의 옛 글(런타임 상수 — 결과·실패 알림·안내)은 기준치에 남는다(Task 6).

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingNames.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingNames.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingWindowModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingWindowModel.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/VrmSyntheticExpressions.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/EmotionImageCardController.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingNamesTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingNamesTests.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingWindowModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingWindowModelTests.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 표정·모션 설정 창 순수 쪽 — 표시 이름(새 MappingNames: 자동 생성 파일 이름표 33개·폴더·확장자 빼기·같은 목록에서 겹치면 폴더 괄호·3D 표준 표정 키 한국어 이름·흐린 출처 표시 줄 라벨 '캐릭터'·'자동 생성'·'기본 제공'·'목록 밖'), 창 글과 고급 카드(새 MappingWindowModel: 맨 위 '바로 저장' 한 줄·버튼·안내·상태 줄·결과·실패 알림 해요체·진단 카드는 개발자 도구를 가리킨다·부위별 터치 반응과 진단은 고급), 표정 고르기 목록 이름, 합성 표정 '생각 중 (자동 생성)', 캐릭터 설정 파일 저장 실패는 본문 + '▸ 자세히'(캐릭터 이름·경로·잠금 힌트 — 캐릭터 카드·감정 이미지 카드·표정·모션 창), 번역 표 sync, 정적 게이트 기준치 29 → 26 — 스펙 2026-10-16 character-app-ui §7·§4-7·§10-4, 캐릭터 앱 C8

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---

### Task 6: C8 표정·모션 설정 창 런타임 — 제목 옆 '바로 저장'·맨 위 한 줄·상태 줄, 고급 카드 둘, 표시 이름·출처 표시·풍선, 확인 카드 글 색·버튼 차례, 결과·실패 알림, 진단은 개발자 도구로

Task 5의 순수 쪽을 창에 붙인다(스펙 §7·§4-7·§9-1 ⑧·§5-1). 모두 런타임 — 씬은 Task 4가 구운 그대로. ① **런타임 덧붙임**(`CharacterMappingController.InstallViewExtras` — `UiRuntimeBootstrap.Install`이 '고급 설정 보기' 스위치 설치 뒤에 한 번, 멱등): 제목 줄 오른쪽 끝, 닫기(✕) 바로 왼쪽에 '바로 저장' 배지(새 `SaveInstantlyBadges.AddToTitle` — 설정 창의 씬 배지를 복제해 같은 모양, 풍선 "누르는 즉시 저장돼요. [취소]로 되돌릴 수 없어요."; 카드 머리의 배지처럼 오른쪽 끝에 둔다 — 제목 글 폭을 재지 않는다: 꺼진 창의 글은 폭이 0으로 재어진다, C5·C6 교훈; 제목 칸은 배지 자리만큼 오른쪽을 비운다), 제목 줄 바로 아래 맨 위 한 줄(`SaveNote`)과 그 아래 상태 줄 — 둘 다 버튼 위 안내(`ActionsHint`)를 복제한 글(흐린 글·줄 바꿈 — 창 세로 묶음이 높이를 정한다), 상태 줄은 비면 숨긴다(`SetActive`만). ② **고급 카드 둘**: '부위별 터치 반응'(`GroupCard`)·'진단'(`DiagCard`)을 `SettingsViewFilter.Advanced`로 켜고 끄며 `ViewChanged`를 구독해 창이 열린 채 스위치를 바꿔도 바로 따른다(결정 8 — 숨긴 값 알림은 이 창에 두지 않는다, 창의 값은 캐릭터 파일이다). 부위 카드를 숨기면 고르기 대기를 풀고, 보기가 바뀌면 펼쳐 둔 확인 카드를 접는다(숨은 부위를 지우는 확인이 남지 않게). ③ **표시 이름**: 표정 고르기 목록은 Task 5의 이름(고른 항목의 원래 경로·키는 그 목록의 풍선 — 고를 때마다 바뀐다; 선택지는 파일·키에서 온 이름이라 목록에 사용자 데이터 표지 `UiTextRole.UserData`), 모션 줄은 `MappingNames.RowLabel`(이름 + 흐린 출처 표시; 목록 전체로 이름을 정해 겹치면 폴더 괄호; 원래 경로는 줄 라벨의 풍선 — '목록 밖'은 그 뜻 + 경로; 파일 이름에서 온 줄은 사용자 데이터 표지, 이름표의 자동 생성 이름은 앱 글이라 표지 없이 기본 화면 글 검사가 본다), 3D 기본 제공 줄은 키에서 뺀 이름 + '기본 제공'(풍선은 키). 빈 목록 경고는 새 글, [부위 추가]의 새 이름 '부위 n', [캐릭터에서 고르기] 안내는 상태 줄로(옛 진단 칸). ④ **확인 카드**(C5·C6 검토 후속 — 씬 무변경): 씬이 빨갛게 구운 본문 글을 보통 글 색(`UiTheme.TextPrimary` — 위험은 확인 버튼 글자만 빨강, 공통 §5-4), 버튼 차례를 [취소] → 하려는 일로(씬은 [확인]이 먼저다 — 런타임에서 형제 자리만 바꾼다, 설정 창 확인 카드와 같은 차례). 함께 쓰는 카드 하나를 일마다 다시 채우므로 글·확인 버튼 글자가 없으면 펼치지 않는다(`ShowConfirm`이 false — 글이 없는 카드를 펼치면 씬에 남은 다시 배정 확인 글로 지우기를 묻게 된다), 창을 다시 채울 때는 캐릭터가 없는 이른 돌아가기 앞에서 먼저 접는다(C5·C6 검토 후속 M2). 이 창은 씬의 확인 카드(`ConfirmCard/MapConfirm`)를 그대로 쓰고 `InlineConfirmCard.Create`로 복제하지 않으므로, 설정 창 밖 카드까지 세는 `InlineConfirmCard.AnyOpen`의 범위(검토 후속 M1)는 이 단계에 걸리지 않는다 — C9로 넘긴다. ⑤ **결과·실패**: 다시 배정·만들기·지우기 결과는 상태 줄(스펙 §7 문장 — 저장 실패면 덧붙임과 주의 색; 옛 진단 칸 맨 앞 줄은 고급 보기에서만 보였다), 실패 알림은 본문 해요체 + '▸ 자세히'(파일 경로·만들기 기록 — `CharacterAlert.Show(제목, 본문, 자세히)`), 창 채우기 실패는 상태 줄(원문은 앱 기록 — `Debug.LogException`), 미리보기 실패도 알림 + 자세히. ⑥ **진단은 개발자 도구로**(이 계획에서 정한 것): 로드·재빌드 기록(`CharacterLoader` 진단 — 텍스처·파라미터 배선·BaseScale 등 개발자가 읽는 한국어 글, 영어 화면에서도 한국어)은 번역하지 않고 설정 창 '개발자 도구' 탭 '캐릭터' 카드 맨 아래 줄(`DebugTabController` — 자비스 탭 줄 견본을 복제한 안내 줄, '▸ 자세히' 표지로 글 쏟기 밖; 캐릭터·줄 수·마지막 재빌드 줄이 그대로면 다시 만들지 않는다)로 옮기고, 만들기·지우기·다시 배정의 기술 기록은 재빌드 기록 뒤에 붙인다. 이 창의 진단 카드(고급)는 그곳을 가리키는 한 줄 + 3D면 기본 제공 움직임 폴더. ⑦ 옛 출처 배지 `CharacterUiModel.SourceBadge`("[내장]"·"[자동 생성]"·"[캐릭터]")와 창의 옛 글 상수를 지운다(번역 표 `sync`가 옛 키 서른을 지운다). ⑧ **부위 카드의 영어 낱말 하나**(C5·C6 검토 후속 M7 — "Delete the 'Group 1' part?"가 group과 part를 섞었다): Task 4·5가 채운 번역 표로 카드 제목 'Touch reactions by part'·[Add part]·빈칸 안내 'Part name'·새 부위 이름 'Part n'·부위 삭제 확인 "Delete the '…' part? …"이 모두 part이고 group이 없는지 EditMode가 지킨다(옛 '그룹 {0}' → 'Group {0}' 키는 이 Task의 `sync`가 지운다; 3D 본 그룹 칸의 'Bone groups'는 고급 카드의 기술 이름이라 그대로).

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs`, `….Motions.cs`, `….Expressions.cs`, `….AutoGenerate.cs`, `…/GUI/SettingsUi/SaveInstantlyBadges.cs`, `…/GUI/SettingsUi/DebugTabController.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.cs`, `…/Characters/Ui/CharacterUiModel.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs`(옛 배지 확인만 뺀다 — 출처 표시는 `MappingNamesTests`가 본다), `…/Characters/MappingWindowModelTests.cs`(부위 카드의 영어 낱말 — M7)

- [ ] **Step 1: 구현 — 창 본체(덧붙임·상태 줄·고급 카드·표정 풍선·진단 카드 글)**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «// "캐릭터 매핑" 창의 본체 조각(partial) — 필드·상수·Bi»:

바꾸기 전:
```csharp
// "캐릭터 매핑" 창의 본체 조각(partial) — 필드·상수·Bind(위젯 배선)·수명 콜백·Populate(창 채우기)·레이아웃 재빌드·매니페스트 저장.
// 나머지 조각: .Expressions(표정 드롭다운·미리보기) / .Motions(체크리스트·파츠 그룹) / .AutoGenerate(자동 배정·만들기·삭제).
// 창 구조는 CharacterUiBaker가 굽고, UiRuntimeBootstrap.Core가 Bind하며, CharacterCardController.OnOpenMapping이 패널을 켠다.
```
바꾼 뒤:
```csharp
// "표정·모션 설정" 창(옛 '캐릭터 매핑')의 본체 조각(partial) — 필드·Bind(위젯 배선)·수명 콜백·Populate(창 채우기)·레이아웃 재빌드·매니페스트 저장, 그리고 런타임
// 덧붙임(InstallViewExtras — 캐릭터 앱 C8, 스펙 2026-10-16 character-app-ui §7·§9-1 ⑧·§4-7: 제목 옆 '바로 저장'·맨 위 한 줄·상태 줄(결과·고르기 안내 — 기본 보기에서도
// 보인다)·고급 카드 둘(부위별 터치 반응·진단)을 '고급 설정 보기'에 따라). 글과 규칙은 Characters/Ui/MappingWindowModel·MappingNames(순수).
// 나머지 조각: .Expressions(표정 드롭다운·미리보기) / .Motions(체크리스트·부위) / .AutoGenerate(다시 배정·만들기·지우기·확인 카드).
// 창 구조는 CharacterUiBaker가 굽고(재실행 금지 — 글자는 Settings/SettingsLayoutSpec.SceneTexts), UiRuntimeBootstrap.Core가 Bind하며, CharacterCardController.OnOpenMapping이 패널을 켠다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «using OpenMascotAI.Characters.Ui;»:

바꾸기 전:
```csharp
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Live2D;
```
바꾼 뒤:
```csharp
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Live2D;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «/// "캐릭터 매핑" 창(스펙 §6.2 매핑 패널). 열릴 때 현재 캐»:

바꾸기 전:
```csharp
    /// "캐릭터 매핑" 창(스펙 §6.2 매핑 패널). 열릴 때 현재 캐릭터의 매니페스트로 채우고, 모든 변경은
    /// 즉시 저장(lucia.character.json) + 즉시 반영(표정/모션 재빌드, 모델 재로드 없음).
```
바꾼 뒤:
```csharp
    /// "표정·모션 설정" 창(옛 '캐릭터 매핑' — 스펙 §6.2 매핑 패널). 열릴 때 현재 캐릭터의 매니페스트로 채우고, 모든 변경은
    /// 즉시 저장(lucia.character.json — 제목 옆 '바로 저장'과 맨 위 한 줄이 알린다) + 즉시 반영(표정/모션 재빌드, 모델 재로드 없음).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — `GenerateTitle` 근처:

바꾸기 전:
```csharp
        // _previewing: 미리보기 표정이 얼굴에 올라가 있음(StopPreview가 되돌릴지 판단) / _pickingGroup: "캐릭터에서 고르기" 대기 중인 그룹(-1이면 없음).
        bool _suppress, _wired, _previewing; int _pickingGroup = -1; Coroutine _previewCo;

        // 사용자에게 보이는 이름(2026-08-20, "자동 생성"/"자동 매핑으로 되돌리기"가 헷갈린다는 피드백): 베이커의 버튼 라벨과 같은 말을 쓴다.
        const string GenerateTitle = "표정·모션 만들기";       // loc-key — 이 모델의 파라미터로 파일을 새로 만들어 빈 칸에 연결
        const string AutoMapTitle = "폴더 파일로 자동 배정";   // loc-key — 폴더에 있는 파일을 이름 기준으로 다시 배정(현재 연결 초기화)

        /// <summary>폴더 파일 자동 배정 직후 1회만 진단 맨 앞에 붙는 안내 — 다음 Populate에서 사라진다.</summary>
        const string AutoMapDoneLabel = "폴더 파일로 다시 배정했습니다.";   // loc-key

        /// <summary>표정·모션 만들기 직후 1회만 진단 맨 앞에 붙는 요약(만든 개수) — 다음 Populate에서 사라진다.</summary>
        const string AutoGenDoneFormat = "표정·모션 만들기 완료. 표정 {0}·대기 {1}·터치 {2}·민감 {3}·머리 {4}";   // loc-key

        /// <summary>만든 표정·모션이 이미 있을 때 같은 버튼이 갖는 이름 — 누르면 oma_* 파일 삭제 + 연결 해제(재생성 테스트 편의, 2026-08-22).</summary>
        const string DeleteGeneratedTitle = "만든 표정·모션 삭제";   // loc-key
        const string DeleteGeneratedDoneFormat = "만든 표정·모션 삭제 완료. 파일 {0}개";   // loc-key

        // 버튼 위 안내(ActionsHint) — 베이커(CharacterUiBaker)의 기본 문구와 같고, 버튼이 "삭제"일 때 첫 줄만 바뀐다.
        const string GenerateHint = "표정·모션 만들기: 이 모델의 파라미터로 표정·모션을 새로 만들어 목록에 [자동 생성]으로 넣습니다(캐릭터 파일은 건드리지 않음).";   // loc-key
        const string DeleteGeneratedHint = "만든 표정·모션 삭제: [자동 생성] oma_ 파일을 지우고 연결을 풉니다(캐릭터 파일은 그대로). 지운 뒤 버튼은 다시 '만들기'가 됩니다.";   // loc-key
        const string AutoMapHint = "폴더 파일로 자동 배정: 폴더에 있는 표정·모션 파일을 이름 기준으로 다시 배정합니다(현재 연결 초기화).";   // loc-key

        /// <summary>목록 카드가 체크 0개일 때 카드 안에 뜨는 한 줄(스펙 2026-09-09 모션 체크리스트 §5-4).</summary>
        const string EmptyListHint = "⚠ 체크된 모션이 없어 이 목록은 재생하지 않습니다.";   // loc-key

        /// <summary>3D(VRM)에서 진단 맨 앞에 붙는 안내 — 목록에 폴더 .vrma와 내장 세트가 함께 뜨는 이유를 창 안에서 설명한다(2026-08-22 테스트 피드백).</summary>
        const string VrmModeHint = "3D 캐릭터: 폴더의 .vrma와 내장 세트(CharacterPacks/DefaultVrma)를 함께 보여 줍니다(내장 행도 체크로 켜고 끕니다). 표정·모션 만들기는 2D 전용입니다.";   // loc-key

        /// <summary>부팅 경로 — 베이커가 직렬화한 행 프리팹 두 개로 Bind한다.</summary>
```
바꾼 뒤:
```csharp
        // _previewing: 미리보기 표정이 얼굴에 올라가 있음(StopPreview가 되돌릴지 판단) / _pickingGroup: "캐릭터에서 고르기" 대기 중인 그룹(-1이면 없음).
        bool _suppress, _wired, _previewing; int _pickingGroup = -1; Coroutine _previewCo;
        // 런타임 덧붙임(캐릭터 앱 C8) — 맨 위 한 줄·상태 줄(버튼 위 안내를 복제한 글), 고급 카드 둘, 풍선을 그릴 창, '고급 설정 보기' 구독 여부
        TMP_Text _saveNote, _status; GameObject _groupCard, _diagCard; RectTransform _panelRt; bool _viewHooked;
        /// <summary>맨 위 한 줄·상태 줄 오브젝트 이름(창 세로 묶음의 자식 — 제목 줄 바로 아래).</summary>
        const string SaveNoteName = "SaveNote", StatusLineName = "StatusLine";

        /// <summary>부팅 경로 — 베이커가 직렬화한 행 프리팹 두 개로 Bind한다.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «_host = host; _emotial = emotial; _drag »:

바꾸기 전:
```csharp
            _host = host; _emotial = emotial; _drag = drag; _motionRowPrefab = motionRow; _groupRowPrefab = groupRow;
            _content = transform.Find("Body/Viewport/Content");
```
바꾼 뒤:
```csharp
            _host = host; _emotial = emotial; _drag = drag; _motionRowPrefab = motionRow; _groupRowPrefab = groupRow;
            _panelRt = (RectTransform)transform;
            _content = transform.Find("Body/Viewport/Content");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «_exprDd[slot] = dd;»:

바꾸기 전:
```csharp
                    _exprDd[slot] = dd;
                }
```
바꾼 뒤:
```csharp
                    _exprDd[slot] = dd;
                    // 선택지는 파일·키에서 온 이름(사용자 데이터 — 기본 화면 글 검사 밖, 스펙 §10-1), 고른 항목의 원래 경로·키는 풍선(스펙 §7)
                    UiTextRole.Mark(dd.gameObject, UiTextRole.Kind.UserData);
                    HoverHint.Attach((RectTransform)dd.transform, _panelRt, "");
                }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «_diag = _content.Find("DiagCard/Diagnost»:

바꾸기 전:
```csharp
            _diag = _content.Find("DiagCard/DiagnosticsText")?.GetComponent<TMP_Text>();
            _confirmCard = _content.Find("ConfirmCard")?.gameObject;
```
바꾼 뒤:
```csharp
            _diag = _content.Find("DiagCard/DiagnosticsText")?.GetComponent<TMP_Text>();
            _groupCard = _content.Find("GroupCard")?.gameObject; _diagCard = _content.Find("DiagCard")?.gameObject;
            _confirmCard = _content.Find("ConfirmCard")?.gameObject;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — `OnDestroy` 근처:

바꾸기 전:
```csharp
        /// <summary>CharacterClicked·CharacterChanged 구독 해제.</summary>
        void OnDestroy()
        {
            if (_drag != null) _drag.CharacterClicked -= OnCharacterClicked;
            if (_host != null) _host.CharacterChanged -= OnCharacterChanged;
```
바꾼 뒤:
```csharp
        /// <summary>CharacterClicked·CharacterChanged·'고급 설정 보기' 구독 해제.</summary>
        void OnDestroy()
        {
            if (_drag != null) _drag.CharacterClicked -= OnCharacterClicked;
            if (_host != null) _host.CharacterChanged -= OnCharacterChanged;
            if (_viewHooked) OpenMascotAI.GUI.SettingsUi.SettingsViewFilter.ViewChanged -= ApplyView;
        }

        /// <summary>
        /// 런타임 덧붙임(캐릭터 앱 C8 — 스펙 §7·§9-1 ⑧·§4-7, 씬 무변경, 멱등): 제목 줄 오른쪽 '바로 저장' 배지(설정 창 씬 배지 복제 + 풍선 — SaveInstantlyBadges.AddToTitle),
        /// 제목 아래 맨 위 한 줄(MappingWindowModel.SaveNote)과 그 아래 상태 줄(결과·고르기 안내 — 비면 숨김) — 둘 다 버튼 위 안내(ActionsHint)를 복제한 글, 고급 카드 둘을
        /// '고급 설정 보기'에 따라 켜고 끈다(창이 열린 채 스위치를 바꿔도 바로 — ViewChanged). UiRuntimeBootstrap.Install이 SettingsViewFilter.Install 다음에 한 번 부른다.
        /// </summary>
        public void InstallViewExtras(RectTransform settingRt)
        {
            var titleBar = transform.Find("ChromeTitleBar") as RectTransform;
            OpenMascotAI.GUI.SettingsUi.SaveInstantlyBadges.AddToTitle(titleBar, settingRt, (RectTransform)transform);
            if (_saveNote == null) _saveNote = CloneHintLine(SaveNoteName, titleBar);
            if (_saveNote != null) _saveNote.text = Loc.T(MappingWindowModel.SaveNote);
            if (_status == null) _status = CloneHintLine(StatusLineName, _saveNote != null ? _saveNote.transform : titleBar);
            SetStatus("");
            if (!_viewHooked) { _viewHooked = true; OpenMascotAI.GUI.SettingsUi.SettingsViewFilter.ViewChanged += ApplyView; }
            ApplyView(OpenMascotAI.GUI.SettingsUi.SettingsViewFilter.Advanced);
        }

        /// <summary>
        /// 버튼 위 안내(ActionsHint — 창 세로 묶음의 자식, 흐린 글·줄 바꿈)를 복제해 after 바로 뒤에 둔다(이미 있으면 그것). 자리나 원본이 없으면 경고 한 줄과 null.
        /// </summary>
        TMP_Text CloneHintLine(string name, Transform after)
        {
            var existing = transform.Find(name);
            if (existing != null) return existing.GetComponent<TMP_Text>();
            if (_actionsHint == null || after == null || after.parent != transform)
            { Debug.LogWarning("[CharacterMapping] " + name + " 줄 생략 — 버튼 위 안내·제목 줄 없음"); return null; }
            var go = Instantiate(_actionsHint.gameObject, transform, false);
            go.name = name;
            go.transform.SetSiblingIndex(after.GetSiblingIndex() + 1);
            var tmp = go.GetComponent<TMP_Text>();
            if (tmp != null) tmp.text = "";
            return tmp;
        }

        /// <summary>상태 줄(결과·고르기 안내·채우기 실패)을 쓴다 — 비우면 숨긴다(SetActive만). warn이면 주의 색(저장·채우기 실패).</summary>
        void SetStatus(string text, bool warn = false)
        {
            if (_status == null) return;
            _status.text = text ?? "";
            _status.color = warn ? OpenMascotAI.Layout.UiTheme.Warning : OpenMascotAI.Layout.UiTheme.TextPrimary;
            bool show = !string.IsNullOrEmpty(text);
            if (_status.gameObject.activeSelf != show) _status.gameObject.SetActive(show);
        }

        /// <summary>
        /// 고급 카드 둘(부위별 터치 반응·진단 — MappingWindowModel.AdvancedCards)을 켜고 끈다. 부위 카드를 숨기면 고르기 대기를 풀고, 보기가 바뀌면 펼쳐 둔 확인 카드를
        /// 접는다(숨은 부위를 지우는 확인이 남지 않게). 창이 떠 있으면 레이아웃을 다시 잰다.
        /// </summary>
        void ApplyView(bool advanced)
        {
            bool groups = MappingWindowModel.IsCardShown("GroupCard", advanced);
            if (_groupCard != null && _groupCard.activeSelf != groups) _groupCard.SetActive(groups);
            bool diag = MappingWindowModel.IsCardShown("DiagCard", advanced);
            if (_diagCard != null && _diagCard.activeSelf != diag) _diagCard.SetActive(diag);
            if (!groups && _pickingGroup >= 0) { SetPicking(-1); SetStatus(""); }
            HideConfirm();
            if (isActiveAndEnabled) RebuildLayout();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «bool vrm = M != null && M.Kind == Charac»:

바꾸기 전:
```csharp
            bool vrm = M != null && M.Kind == CharacterKind.Vrm;
            // 자동 생성은 Live2D 전용(스펙 §8) — 캐릭터가 없을 때도 비활성(눌러도 아무 일이 없는 버튼을 막는다).
            // 3D에서는 라벨에도 이유를 적는다 — 꺼진 버튼만 보면 "화면이 안 바뀐 것"으로 오인된다(2026-08-22 테스트 피드백).
            if (_generateBtn != null) _generateBtn.interactable = M != null && !vrm;
```
바꾼 뒤:
```csharp
            SetStatus("");    // 지난 결과 한 줄도 — 결과를 알리는 쪽은 다시 채운 뒤에 쓴다
            bool vrm = M != null && M.Kind == CharacterKind.Vrm;
            // 자동 생성은 Live2D 전용(스펙 §8) — 캐릭터가 없을 때도 비활성(눌러도 아무 일이 없는 버튼을 막는다).
            // 3D에서는 라벨에도 이유를 적는다 — 꺼진 버튼만 보면 "화면이 안 바뀐 것"으로 오인된다(2026-08-22 테스트 피드백).
            if (_generateBtn != null) _generateBtn.interactable = M != null && !vrm;
            // 다시 채우면 펼쳐 둔 확인(과 그 일)을 접는다 — 목록이 바뀐 뒤 옛 자리의 부위를 지우지 않게. 캐릭터가 없을 때도 먼저(C5·C6 검토 후속 M2 — 전에는 아래
            // 이른 돌아가기 뒤라 캐릭터가 사라진 창에 옛 확인이 남았다)
            HideConfirm();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «}»:

바꾸기 전:
```csharp
            }
            HideConfirm();   // 다시 채우면 펼쳐 둔 확인(과 그 일)을 접는다 — 목록이 바뀐 뒤 옛 자리의 부위를 지우지 않게
            try
```
바꾼 뒤:
```csharp
            }
            try
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «dd.ClearOptions(); dd.AddOptions(opt.Lab»:

바꾸기 전:
```csharp
                    dd.ClearOptions(); dd.AddOptions(opt.Labels); dd.SetValueWithoutNotify(opt.SelectedIndex); dd.RefreshShownValue();
                }
```
바꾼 뒤:
```csharp
                    dd.ClearOptions(); dd.AddOptions(opt.Labels); dd.SetValueWithoutNotify(opt.SelectedIndex); dd.RefreshShownValue();
                    SetExpressionTip(dd, opt, opt.SelectedIndex);
                }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «// 로드 진단(불변) + 최근 재빌드 진단(갈아 끼움) + 재로드 안내»:

바꾸기 전:
```csharp
                // 로드 진단(불변) + 최근 재빌드 진단(갈아 끼움) + 재로드 안내 푸터. 3D는 안내 한 줄을 맨 앞에.
                if (_diag != null)
                    _diag.text = (vrm ? Loc.T(VrmModeHint) + "\n" : "") + CharacterUiModel.BuildDiagnosticsText(C.Entry, C.Diagnostics, C.RebuildDiagnostics);
```
바꾼 뒤:
```csharp
                // 진단 카드(고급)는 기술 기록이 있는 곳을 가리킨다 — 로드·재빌드 기록은 번역하지 않는 개발자 글이라 설정 창 '개발자 도구' 탭 '캐릭터' 카드가 보인다(캐릭터 앱 C8).
                // 3D는 기본 제공 움직임 폴더(스펙 §7 — 폴더 이름은 자세히)를 덧붙인다.
                if (_diag != null) _diag.text = MappingWindowModel.DiagnosticsCardText(vrm);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — «if (_diag != null) _diag.text = Loc.F("⚠»:

바꾸기 전:
```csharp
                if (_diag != null) _diag.text = Loc.F("⚠ 매핑 정보를 채우지 못했습니다: {0} — {1}", ex.GetType().Name, ex.Message);
```
바꾼 뒤:
```csharp
                SetStatus(Loc.T(MappingWindowModel.FillFailed), warn: true);   // 원문(예외)은 앱 기록(위 LogException — 개발자 도구 '앱 기록')
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` — `RefreshActionLabels` 근처:

바꾸기 전:
```csharp
        /// <summary>만들기/삭제 버튼 라벨과 버튼 위 안내를 현재 상태에 맞춘다 — 3D는 "(2D 전용)", 2D는 생성물 유무로 만들기↔삭제.</summary>
        void RefreshActionLabels(bool vrm)
        {
            if (_generateBtn != null)
            {
                var lbl = _generateBtn.GetComponentInChildren<TMP_Text>(true);
                if (lbl != null) lbl.text = vrm ? Loc.F("{0} (2D 전용)", Loc.T(GenerateTitle)) : Loc.T(_ownFilesPresent ? DeleteGeneratedTitle : GenerateTitle);
            }
            if (_actionsHint != null)
                _actionsHint.text = Loc.T(_ownFilesPresent ? DeleteGeneratedHint : GenerateHint) + "\n" + Loc.T(AutoMapHint);
```
바꾼 뒤:
```csharp
        /// <summary>만들기/지우기 버튼 라벨과 버튼 위 안내를 현재 상태에 맞춘다 — 3D는 "(2D 전용)"과 3D 안내, 2D는 생성물 유무로 만들기↔지우기(MappingWindowModel).</summary>
        void RefreshActionLabels(bool vrm)
        {
            if (_generateBtn != null)
            {
                var lbl = _generateBtn.GetComponentInChildren<TMP_Text>(true);
                if (lbl != null) lbl.text = MappingWindowModel.GenerateButtonLabel(vrm, _ownFilesPresent);
            }
            if (_actionsHint != null) _actionsHint.text = MappingWindowModel.ActionsHint(vrm, _ownFilesPresent);
        }

        /// <summary>표정 고르기 목록의 풍선 — 고른 항목의 원래 파일 경로·키("없음"이면 비워 띄우지 않는다, 스펙 §7).</summary>
        void SetExpressionTip(TMP_Dropdown dd, CharacterUiModel.Options opt, int index)
        {
            if (dd != null && dd.TryGetComponent(out HoverHint hint)) hint.SetText(CharacterUiModel.ExpressionFileFromIndex(opt, index));
```

- [ ] **Step 2: 구현 — 모션 줄·부위(표시 이름·출처 표시·풍선·사용자 데이터 표지, 빈 목록 경고, 새 부위 이름, 고르기 안내, 부위 줄 버튼 폭)**

부위 줄 버튼 폭(`FitRowButtons`): 계획을 검증한 실빌드에서 영어 [Motions...]가 'Motion…'으로 잘렸다(확인 카드 미리보기 그림 `c_en_09_confirmpreview_mapgroup`·글 쏟기 `ma_en`의 넘친 글 넷 — C5·C6에도 있던 잘림, 이 카드를 C8이 고친다). 프리팹(`PartGroupRow.prefab`, `CharacterUiBaker`)이 폭을 한국어 라벨 길이로 굳힌 탓이라 런타임에서 버튼 폭을 라벨에 맡긴다(베이커 `FitButtonToLabel`과 같은 꼴, 최소 72는 그대로 — 한국어 줄은 전과 같다). 프리팹은 다시 굽지 않는다. 확인은 Task 8 Step 5·7의 `ma_ko`·`ma_en` `--no-overflow mapping`과 그림(`c_en_09_confirmpreview_mapgroup`)이다.

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — «// CharacterMappingController의 모션·그룹 조각 »:

바꾸기 전:
```csharp
// CharacterMappingController의 모션·그룹 조각 — 대기/터치/반응/그룹 체크리스트 채우기(MotionRow 프리팹), 3D 내장 행(builtinDisabled),
// 빈 목록 경고, 일괄 선택 프리셋, 파츠 그룹 행(PartGroupRow 프리팹)과 "캐릭터에서 고르기"(CharacterDragController.CharacterClicked 가로채기).
// 후보·정렬·토글 규칙은 Characters/Ui/CharacterUiModel(순수)에 있다.
```
바꾼 뒤:
```csharp
// CharacterMappingController의 모션·부위 조각 — 대기/터치/반응/부위 체크리스트 채우기(MotionRow 프리팹), 3D 기본 제공 행(builtinDisabled),
// 빈 목록 경고, 한 번에 고르기, 부위 행(PartGroupRow 프리팹 — 옛 '파츠 그룹', 고급 카드)과 "캐릭터에서 고르기"(CharacterDragController.CharacterClicked 가로채기).
// 줄 글은 표시 이름 + 흐린 출처 표시(캐릭터 앱 C8 — Characters/Ui/MappingNames: 자동 생성 이름표·폴더·확장자 빼기·겹침 괄호), 원래 경로·키는 풍선(GUI/Widgets/HoverHint),
// 파일에서 온 이름은 사용자 데이터 표지(UiTextRole — 기본 화면 글 검사 밖). 후보·정렬·토글 규칙은 Characters/Ui/CharacterUiModel(순수)에 있다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — «using OpenMascotAI.Characters.Ui;»:

바꾸기 전:
```csharp
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Live2D;
```
바꾼 뒤:
```csharp
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Live2D;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — «/// <summary>목록 하나(스펙 2026-09-09 모션 체크리스»:

바꾸기 전:
```csharp
        /// <summary>목록 하나(스펙 2026-09-09 모션 체크리스트 §5-2): 폴더 후보(원작자 → 프로그램, 배지·Ordinal) + 3D면 그 목록 계열의 내장 행(토글 가능,
        /// builtinDisabled 기록) + 후보에 없는데 체크된 파일(단계 토큰 원작자 파일 등)은 "[연결됨]" 행으로 보여 끌 수 있게 한다. 체크 0개면 카드의 EmptyHint를 켠다.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>목록 하나(스펙 2026-09-09 모션 체크리스트 §5-2): 폴더 후보(원작자 → 프로그램, 출처·Ordinal) + 3D면 그 목록 계열의 기본 제공 행(토글 가능,
        /// builtinDisabled 기록) + 후보에 없는데 체크된 파일(단계 토큰 원작자 파일 등)은 '목록 밖' 줄로 보여 끌 수 있게 한다. 체크 0개면 카드의 EmptyHint를 켠다.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — «foreach (var key in CharacterUiModel.Bui»:

바꾸기 전:
```csharp
                foreach (var key in CharacterUiModel.BuiltinKeysFor(kind, BuiltinKeys(), groupName))
                {
                    bool on = !CharacterUiModel.Contains(M.builtinDisabled, key);
                    var k = key;
                    AddBuiltinRow(list, k, on, o =>
```
바꾼 뒤:
```csharp
                var keys = CharacterUiModel.BuiltinKeysFor(kind, BuiltinKeys(), groupName);
                var names = MappingNames.DisplayNames(keys);   // 폴더·확장자를 뺀 이름(겹치면 폴더 괄호) — 키는 풍선
                for (int i = 0; i < keys.Count; i++)
                {
                    var k = keys[i];
                    bool on = !CharacterUiModel.Contains(M.builtinDisabled, k);
                    AddBuiltinRow(list, k, names[i], on, o =>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — `RowLabel` 근처:

바꾸기 전:
```csharp
        /// <summary>행 라벨(스펙 §5-2) — 내장 → "[내장]", 후보 밖 체크 파일 → "[연결됨]"(출처 배지를 붙일 근거가 없다),
        /// 그 밖은 출처 배지. 3D 폴더 .vrma는 항상 원작자다(SourceOf의 oma_ 이름 규칙은 2D 생성물 전용).</summary>
        static string RowLabel(string file, bool vrm, bool builtin, bool orphan)
            => builtin ? Loc.T("[내장]") + " " + file
             : orphan ? Loc.T("[연결됨]") + " " + file
             : CharacterUiModel.SourceBadge(vrm ? CharacterUiModel.MotionSource.Author : CharacterUiModel.SourceOf(file, false)) + " " + file;

        /// <summary>카드의 EmptyHint 행을 체크 수가 0일 때만 켜고 문구를 채운다.</summary>
        void SetEmptyHint(MotionListKind kind, int checkedCount)
        {
            if (!_emptyHints.TryGetValue(kind, out var row) || row == null) return;
            var txt = row.transform.Find("Text")?.GetComponent<TMP_Text>();
            if (txt != null) txt.text = Loc.T(EmptyListHint);
            row.SetActive(checkedCount == 0);
        }

        /// <summary>
        /// 대기·터치·반응·그룹 네 목록이 모두 이 함수로 채워진다. <paramref name="candidateFiles"/>는 FillChecklist가 정한
        /// 후보(폴더 후보 + 후보 밖 체크 파일)이고, <paramref name="orphans"/>에 든 파일은 배지 대신 "[연결됨]"을 단다 —
        /// 후보 규칙 밖이라 출처 배지를 붙일 근거가 없고, 사용자는 "왜 여기 있나"보다 "끌 수 있나"가 필요하다.
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 줄의 출처 표시(스펙 §7 — 캐릭터 앱 C8): 후보 밖 체크 파일 → '목록 밖'(출처를 가를 근거가 없다), 그 밖은 SourceOf의 출처('캐릭터'·'자동 생성').
        /// 3D 폴더 .vrma는 항상 캐릭터 파일이다(SourceOf의 oma_ 이름 규칙은 2D 생성물 전용). 기본 제공 줄은 AddBuiltinRow가 붙인다.
        /// </summary>
        static string SourceWordOf(string file, bool vrm, bool orphan)
            => orphan ? MappingNames.OrphanWord
             : MappingNames.SourceWord(vrm ? CharacterUiModel.MotionSource.Author : CharacterUiModel.SourceOf(file, false));

        /// <summary>
        /// 줄 라벨을 쓰고 풍선(원래 경로 — '목록 밖'은 그 뜻 + 경로)을 단다. fromFileName이면 파일 이름에서 온 이름이라 사용자 데이터 표지를 붙인다(이름표의 자동 생성 이름은
        /// 앱 글이라 붙이지 않는다 — 기본 화면 글 검사가 본다).
        /// </summary>
        void SetRowLabel(TMP_Text lbl, string name, string sourceWord, string tip, bool fromFileName)
        {
            if (lbl == null) return;
            lbl.text = MappingNames.RowLabel(name, sourceWord);
            HoverHint.Attach(lbl.rectTransform, _panelRt, tip);
            if (fromFileName) UiTextRole.Mark(lbl.gameObject, UiTextRole.Kind.UserData);
        }

        /// <summary>카드의 EmptyHint 행을 체크 수가 0일 때만 켜고 문구를 채운다.</summary>
        void SetEmptyHint(MotionListKind kind, int checkedCount)
        {
            if (!_emptyHints.TryGetValue(kind, out var row) || row == null) return;
            var txt = row.transform.Find("Text")?.GetComponent<TMP_Text>();
            if (txt != null) txt.text = Loc.T(MappingWindowModel.EmptyListHint);
            row.SetActive(checkedCount == 0);
        }

        /// <summary>
        /// 대기·터치·반응·부위 네 목록이 모두 이 함수로 채워진다. <paramref name="candidateFiles"/>는 FillChecklist가 정한
        /// 후보(폴더 후보 + 후보 밖 체크 파일)이고, <paramref name="orphans"/>에 든 파일은 출처 대신 '목록 밖'을 단다 —
        /// 후보 규칙 밖이라 출처를 붙일 근거가 없고, 사용자는 "왜 여기 있나"보다 "끌 수 있나"가 필요하다. 줄 이름은 목록 전체로 정한다(겹치면 폴더 괄호).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — «foreach (var file in candidateFiles)»:

바꾸기 전:
```csharp
            foreach (var file in candidateFiles)
            {
                var row = Instantiate(_motionRowPrefab, list); row.name = file;
                OpenMascotAI.GUI.Localize.SceneLocalizer.Apply(row);   // 프리팹 에셋이라 씬 스윕을 못 받았다
                var lbl = row.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>();
                if (lbl != null) lbl.text = RowLabel(file, vrm, builtin: false, orphan: orphans != null && orphans.Contains(file));
```
바꾼 뒤:
```csharp
            var files = candidateFiles.ToList();
            var names = MappingNames.DisplayNames(files);
            for (int i = 0; i < files.Count; i++)
            {
                var file = files[i];
                var row = Instantiate(_motionRowPrefab, list); row.name = file;
                OpenMascotAI.GUI.Localize.SceneLocalizer.Apply(row);   // 프리팹 에셋이라 씬 스윕을 못 받았다
                var lbl = row.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>();
                bool orphan = orphans != null && orphans.Contains(file);
                SetRowLabel(lbl, names[i], SourceWordOf(file, vrm, orphan), orphan ? MappingNames.OrphanTip + "\n" + file : file,
                    fromFileName: orphan || vrm || !MappingNames.TryAutoGenName(file, out _));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — `AddBuiltinRow` 근처:

바꾸기 전:
```csharp
        /// <summary>3D 내장 클립 행(스펙 §5-2) — 체크는 builtinDisabled의 반대이고, 토글·미리보기 모두 가능하다.</summary>
        void AddBuiltinRow(Transform list, string key, bool on, Action<bool> onToggle)
        {
            if (list == null || _motionRowPrefab == null) return;
            var row = Instantiate(_motionRowPrefab, list); row.name = "builtin_" + key;
            OpenMascotAI.GUI.Localize.SceneLocalizer.Apply(row);   // 프리팹 에셋이라 씬 스윕을 못 받았다
            var lbl = row.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>();
            if (lbl != null) lbl.text = RowLabel(key, vrm: true, builtin: true, orphan: false);
```
바꾼 뒤:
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

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — «/// <summary>파츠 그룹 행을 매니페스트 partGroups 순»:

바꾸기 전:
```csharp
        /// <summary>파츠 그룹 행을 매니페스트 partGroups 순서로 다시 만든다 — 이름·접두사(2D는 드로어블 ID, 3D는 본 토큰) 입력칸,
        /// [고르기]/[삭제] 버튼, 접었다 펴는 그룹 모션 체크리스트. 입력칸 변경은 onEndEdit에서 즉시 저장.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>부위 행(옛 '파츠 그룹' — 고급 카드)을 매니페스트 partGroups 순서로 다시 만든다 — 이름·접두사(2D는 드로어블 ID, 3D는 본 토큰) 입력칸,
        /// [고르기]/[모션…]/[삭제] 버튼(폭은 라벨에 맡긴다 — <see cref="FitRowButtons"/>), 접었다 펴는 그룹 모션 체크리스트. 입력칸 변경은 onEndEdit에서 즉시 저장.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — «OpenMascotAI.GUI.Localize.SceneLocalizer»:

바꾸기 전:
```csharp
                OpenMascotAI.GUI.Localize.SceneLocalizer.Apply(row);   // PartGroupRow.prefab의 구운 한국어(버튼·placeholder) — 씬 스윕 뒤에 생긴다
                var nameIf = row.transform.Find("Line/Name")?.GetComponent<TMP_InputField>();
```
바꾼 뒤:
```csharp
                OpenMascotAI.GUI.Localize.SceneLocalizer.Apply(row);   // PartGroupRow.prefab의 구운 한국어(버튼·placeholder) — 씬 스윕 뒤에 생긴다
                FitRowButtons(row.transform.Find("Buttons"));   // 번역된 라벨에 맞춘 버튼 폭(영어 'Motions...')
                var nameIf = row.transform.Find("Line/Name")?.GetComponent<TMP_InputField>();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — `RemoveGroup` 근처:

바꾸기 전:
```csharp
        }

        /// <summary>확인 카드 [삭제] — index번째 부위를 지워 저장하고 창을 다시 채운다(범위 밖이면 아무것도 하지 않는다 — 목록이 바뀌면 다시 채우기가 카드를 접는다).</summary>
        void RemoveGroup(int index)
```
바꾼 뒤:
```csharp
        }

        /// <summary>
        /// 부위 줄 버튼([캐릭터에서 고르기]·[모션…]·[삭제])의 폭을 라벨에 맡긴다 — 프리팹(CharacterUiBaker)은 폭을 한국어 라벨 길이로 굳혀(최소 72)
        /// 영어 'Motions...'가 'Motion…'으로 잘렸다(캐릭터 앱 C7·C8 실빌드 — 글 쏟기 넘침·확인 카드 미리보기 그림). 버튼 안 가로 배치(좌우 14)가 라벨의 선호 폭을
        /// 올려 보내므로 꺼진 고급 카드 안에서 만들어도 켜질 때 레이아웃이 잰다(라벨 폭을 직접 재면 꺼진 TMP는 0 — C5·C6 교훈). 최소 72는 그대로 둔다 —
        /// 한국어 줄은 전과 같은 폭. 베이커 FitButtonToLabel과 같은 꼴(flexible 0을 명시 — -1이면 가로 배치 값으로 떨어진다), 프리팹은 다시 굽지 않는다.
        /// </summary>
        static void FitRowButtons(Transform buttons)
        {
            if (buttons == null) return;
            foreach (Transform b in buttons)
            {
                if (!b.TryGetComponent(out Button _)) continue;
                var le = b.GetComponent<LayoutElement>() ?? b.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = -1f; le.minWidth = 72f; le.flexibleWidth = 0f; le.flexibleHeight = 0f;
                var hlg = b.GetComponent<HorizontalLayoutGroup>() ?? b.gameObject.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(14, 14, 0, 0); hlg.spacing = 0f; hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
            }
        }

        /// <summary>확인 카드 [삭제] — index번째 부위를 지워 저장하고 창을 다시 채운다(범위 밖이면 아무것도 하지 않는다 — 목록이 바뀌면 다시 채우기가 카드를 접는다).</summary>
        void RemoveGroup(int index)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs` — `OnAddGroup` 근처:

바꾸기 전:
```csharp
        /// <summary>[그룹 추가] — "그룹 n" 이름의 빈 그룹을 덧붙여 저장하고 창을 다시 채운다.</summary>
        void OnAddGroup()
        {
            if (M == null) return;
            var l = M.partGroups.ToList(); l.Add(new PartGroup { name = Loc.F("그룹 {0}", l.Count + 1) }); M.partGroups = l.ToArray();
            SaveManifest(); Populate();
        }

        // "캐릭터에서 고르기": 다음 캐릭터 클릭 1회를 가로채 드로어블 ID를 접두사에 추가
        /// <summary>[고르기] — 해당 그룹을 대기 상태로 무장하고 진단 칸에 안내 문구를 띄운다.</summary>
        void ArmPick(int groupIndex) { SetPicking(groupIndex); if (_diag != null) { _diag.text = Loc.T("캐릭터의 원하는 부위를 클릭하세요… (창을 닫으면 취소)"); RebuildLayout(); } }
```
바꾼 뒤:
```csharp
        /// <summary>[부위 추가](옛 [그룹 추가]) — "부위 n" 이름의 빈 부위를 덧붙여 저장하고 창을 다시 채운다.</summary>
        void OnAddGroup()
        {
            if (M == null) return;
            var l = M.partGroups.ToList(); l.Add(new PartGroup { name = MappingWindowModel.NewPartName(l.Count + 1) }); M.partGroups = l.ToArray();
            SaveManifest(); Populate();
        }

        // "캐릭터에서 고르기": 다음 캐릭터 클릭 1회를 가로채 드로어블 ID를 접두사에 추가
        /// <summary>[캐릭터에서 고르기] — 해당 부위를 대기 상태로 무장하고 상태 줄(맨 위 한 줄 아래 — 캐릭터 앱 C8, 옛 진단 칸)에 안내를 띄운다.</summary>
        void ArmPick(int groupIndex) { SetPicking(groupIndex); SetStatus(Loc.T(MappingWindowModel.PickHint)); }
```

- [ ] **Step 3: 구현 — 표정 풍선·미리보기 실패, 확인 카드 글 색·버튼 차례·글이 없으면 펼치지 않기, 결과·실패 알림, 기술 기록은 진단으로**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Expressions.cs` — «// 미리 보여 준다(Live2D는 표정 인덱스, VRM은 표정 키). »:

바꾸기 전:
```csharp
// 미리 보여 준다(Live2D는 표정 인덱스, VRM은 표정 키). 모션 [▶] 미리보기(PreviewMotion)도 여기.
```
바꾼 뒤:
```csharp
// 미리 보여 준다(Live2D는 표정 인덱스, VRM은 표정 키) — 고른 항목의 원래 경로·키는 그 고르기 목록의 풍선(캐릭터 앱 C8). 모션 [▶] 미리보기(PreviewMotion)도 여기
// (못 불러오면 알림 — 본문은 해요체, 파일은 '▸ 자세히').
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Expressions.cs` — «SaveManifest();»:

바꾸기 전:
```csharp
            SaveManifest();
            if (C.Kind == CharacterKind.Vrm)
```
바꾼 뒤:
```csharp
            SaveManifest();
            if (_exprDd.TryGetValue(slot, out var dd)) SetExpressionTip(dd, opt, index);
            if (C.Kind == CharacterKind.Vrm)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Expressions.cs` — `PreviewMotion` 근처:

바꾸기 전:
```csharp
        /// <summary>모션 행의 [▶] — VRM은 로드된 클립 사전에서, Live2D는 파일을 즉석 로드해 한 번 재생한다. 못 찾으면 팝업.</summary>
        void PreviewMotion(string file)
        {
            if (C.Kind == CharacterKind.Vrm)
            {
                if (C.VrmMotions != null && C.VrmMotions.Clips.TryGetValue(file, out var vc)) C.VrmDriver?.PlayMotion(vc);
                else CharacterAlert.Show(Loc.T("미리보기"), Loc.F("로드되지 않은 모션입니다: {0}", file));
                return;
            }
            var clip = CharacterLoader.LoadMotionForPreview(C, file);
            if (clip == null) { CharacterAlert.Show(Loc.T("모션"), Loc.F("모션 파일을 읽을 수 없습니다: {0}", file)); return; }
```
바꾼 뒤:
```csharp
        /// <summary>모션 행의 [▶] — VRM은 로드된 클립 사전에서, Live2D는 파일을 즉석 로드해 한 번 재생한다. 못 찾으면 알림(본문 해요체 + 파일은 '▸ 자세히' — 캐릭터 앱 C8).</summary>
        void PreviewMotion(string file)
        {
            if (C.Kind == CharacterKind.Vrm)
            {
                if (C.VrmMotions != null && C.VrmMotions.Clips.TryGetValue(file, out var vc)) C.VrmDriver?.PlayMotion(vc);
                else CharacterAlert.Show(Loc.T(MappingWindowModel.PreviewTitle), Loc.T(MappingWindowModel.PreviewFailed), file);
                return;
            }
            var clip = CharacterLoader.LoadMotionForPreview(C, file);
            if (clip == null) { CharacterAlert.Show(Loc.T(MappingWindowModel.PreviewTitle), Loc.T(MappingWindowModel.PreviewFailed), file); return; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — «// CharacterMappingController의 "폴더 파일로 자»:

바꾸기 전:
```csharp
// CharacterMappingController의 "폴더 파일로 자동 배정"(확인 카드 → CharacterAutoMapper)·"표정·모션 만들기"(Live2DMotionCatalog →
// Live2DAutoSet.WriteAll/Apply)·"만든 표정·모션 삭제"(확인 카드 → 지우기) 조각과 그 셋(+ 부위 삭제 — .Motions)이 함께 쓰는 확인 카드(ShowConfirm — 글·확인 버튼 이름·
// 색·할 일을 펼칠 때마다 바꾼다, 스펙 2026-10-16 character-app-ui §7·§9-2, 캐릭터 앱 C6). 버튼 리스너는 본체 Bind가 건다.
```
바꾼 뒤:
```csharp
// CharacterMappingController의 "폴더 파일로 다시 배정"(확인 카드 → CharacterAutoMapper)·"표정·모션 만들기"(Live2DMotionCatalog →
// Live2DAutoSet.WriteAll/Apply)·"만든 표정·모션 지우기"(확인 카드 → 지우기) 조각과 그 셋(+ 부위 삭제 — .Motions)이 함께 쓰는 확인 카드(ShowConfirm — 글·확인 버튼 이름·
// 색·할 일을 펼칠 때마다 바꾼다, 스펙 2026-10-16 character-app-ui §7·§9-2, 캐릭터 앱 C6). 버튼 리스너는 본체 Bind가 건다. 캐릭터 앱 C8: 결과는 상태 줄(기본 보기에서도
// 보인다 — MappingWindowModel), 실패는 알림(본문 + '▸ 자세히'), 만들기·지우기의 기술 기록은 진단(개발자 도구 '캐릭터' 카드)으로, 확인 카드 본문은 보통 색·[취소]가 앞.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — `ShowConfirm` 근처:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
        /// — 공통 설계 §6-2), 아니면 원래 색. onOk는 [확인]을 누를 때 한 번(null이면 카드만 접는다 — 무인 미리보기). 카드·글·확인 버튼 글자 가운데 하나라도 없으면
        /// 펼치지 않고 false — 글이 없는 카드를 펼치면 씬에 남은 앞 일의 글(다시 배정 확인)로 다른 일(지우기)을 묻게 된다(C5·C6 검토 후속 M2). 펼쳤으면 true.
        /// </summary>
        bool ShowConfirm(string text, string okLabel, bool danger, Action onOk)
        {
            if (_confirmCard == null || _confirmText == null || _confirmOkLabel == null) return false;
            _confirmText.text = text;
            _confirmOkLabel.text = okLabel;
            _confirmOkLabel.color = danger ? OpenMascotAI.Layout.UiTheme.Danger : _confirmOkColor;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — «if (sr != null) { Canvas.ForceUpdateCanv»:

바꾸기 전:
```csharp
            if (sr != null) { Canvas.ForceUpdateCanvases(); sr.verticalNormalizedPosition = 0f; }
        }
```
바꾼 뒤:
```csharp
            if (sr != null) { Canvas.ForceUpdateCanvases(); sr.verticalNormalizedPosition = 0f; }
            return true;
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — «/// <summary>[폴더 파일로 자동 배정] — 확인 카드를 씬의 »:

바꾸기 전:
```csharp
        /// <summary>[폴더 파일로 자동 배정] — 확인 카드를 씬의 글·버튼 이름 그대로(Bind 때 기억한 것) 펼친다. [다시 배정]이 OnAutoMap.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>[폴더 파일로 다시 배정] — 확인 카드를 씬의 글·버튼 이름 그대로(Bind 때 기억한 것) 펼친다. [다시 배정]이 OnAutoMap.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — «/// 않게 줄 높이가 글을 따르게 한다 — 씬의 줄은 높이 40·글 3»:

바꾸기 전:
```csharp
        /// 않게 줄 높이가 글을 따르게 한다 — 씬의 줄은 높이 40·글 32 고정(넘치면 말줄임)이라 서너 줄인 지우기 확인 글이 잘린다(최소 높이는 그대로 둔다).
        /// </summary>
```
바꾼 뒤:
```csharp
        /// 않게 줄 높이가 글을 따르게 한다 — 씬의 줄은 높이 40·글 32 고정(넘치면 말줄임)이라 서너 줄인 지우기 확인 글이 잘린다(최소 높이는 그대로 둔다).
        /// 캐릭터 앱 C8(C5·C6 검토 후속): 씬이 빨갛게 구운 본문 글을 보통 글 색으로(위험은 확인 버튼 글자만 빨강 — 공통 §5-4), 버튼 차례를 [취소] → 하려는 일로
        /// (설정 창 확인 카드와 같은 차례 — 씬은 [확인]이 먼저다, 베이크 없이 런타임에서 자리만 바꾼다).
        /// </summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — «if (_confirmText != null) _autoMapConfir»:

바꾸기 전:
```csharp
            if (_confirmText != null) _autoMapConfirm = _confirmText.text;
            if (_confirmOkLabel != null) { _autoMapOk = _confirmOkLabel.text; _confirmOkColor = _confirmOkLabel.color; }
```
바꾼 뒤:
```csharp
            if (_confirmText != null) { _autoMapConfirm = _confirmText.text; _confirmText.color = OpenMascotAI.Layout.UiTheme.TextPrimary; }
            if (_confirmOkLabel != null) { _autoMapOk = _confirmOkLabel.text; _confirmOkColor = _confirmOkLabel.color; }
            if (ok != null && cancel != null && cancel.GetSiblingIndex() > ok.GetSiblingIndex()) cancel.SetSiblingIndex(ok.GetSiblingIndex());
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — «/// [만든 표정·모션 삭제] — 지울 파일 수(버튼을 누른 시점의 캐»:

바꾸기 전:
```csharp
        /// [만든 표정·모션 삭제] — 지울 파일 수(버튼을 누른 시점의 캐릭터 폴더의 자동 생성 oma_ 파일)를 말하는 확인 카드를 펼친다([지우기](빨강)가 OnDeleteGenerated,
```
바꾼 뒤:
```csharp
        /// [만든 표정·모션 지우기] — 지울 파일 수(버튼을 누른 시점의 캐릭터 폴더의 자동 생성 oma_ 파일)를 말하는 확인 카드를 펼친다([지우기](빨강)가 OnDeleteGenerated,
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — `PreviewConfirm` 근처:

바꾸기 전:
```csharp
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
바꾼 뒤:
```csharp
        /// 부위가 없으면 예시 수(자동 생성 한 벌 — 표정 4·대기 11·터치 6·반응 4·민감 6·머리 2 = 33)·이름([부위 추가]의 첫 이름 — '부위 1')으로 보인다. 펼친 카드(카드·글·
        /// 확인 버튼 글자가 없어 펼치지 못했으면 null — ShowConfirm).
        /// </summary>
        public RectTransform PreviewConfirm(bool groupDelete)
        {
            bool shown;
            if (groupDelete)
            {
                string name = M != null && M.partGroups != null && M.partGroups.Length > 0 ? M.partGroups[0].name : MappingWindowModel.NewPartName(1);
                shown = ShowConfirm(OpenMascotAI.Settings.ConfirmText.GroupDelete(name), OpenMascotAI.Settings.ConfirmText.GroupDeleteOk, true, null);
            }
            else
            {
                int count = C != null ? CharacterLibrary.RelativeFiles(C.Entry.Dir).Count(Live2DAutoSet.IsOwnFile) : 0;
                shown = ShowConfirm(OpenMascotAI.Settings.ConfirmText.GeneratedDelete(count > 0 ? count : 33), OpenMascotAI.Settings.ConfirmText.GeneratedDeleteOk, true, null);
            }
            return shown ? _confirmCard.transform as RectTransform : null;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — «if (vinfo == null) { CharacterAlert.Show»:

바꾸기 전:
```csharp
                if (vinfo == null) { CharacterAlert.Show(Loc.T(AutoMapTitle), Loc.F(".vrm을 읽을 수 없습니다: {0}", M.vrm)); return; }
                fresh = CharacterAutoMapper.BuildVrm(vinfo, M.vrm, CharacterLibrary.RelativeFiles(C.Entry.Dir), M.displayName);
            }
            else
            {
                var info = Model3Reader.FromFile(Path.Combine(C.Entry.Dir, M.model3));
                // model3를 못 읽으면 Build가 빈 Model3Info로 진행해 매핑을 통째로 날린다 — 여기서 멈춘다.
                if (info == null) { CharacterAlert.Show(Loc.T(AutoMapTitle), Loc.F("model3.json을 읽을 수 없습니다: {0}", M.model3)); return; }
                fresh = CharacterAutoMapper.Build(info, M.model3, CharacterLibrary.RelativeFiles(C.Entry.Dir), M.displayName);
            }
            fresh.TextureQuality = M.TextureQuality;   // 품질은 매핑이 아니므로 보존
            // 감정 이미지(말풍선·채팅 프로필)도 표정/모션 매핑이 아니다 — 자동 매핑이 지우면 파일만 고아가 되고 다음 기동에 폴백으로 바뀐다.
            foreach (var slot in EmotionImageSlots.All) fresh.SetEmotionImage(slot, M.EmotionImageFor(slot));
            C.Entry.Manifest = fresh;
            SaveManifest();
```
바꾼 뒤:
```csharp
                if (vinfo == null) { CharacterAlert.Show(Loc.T(MappingWindowModel.AutoMapTitle), Loc.T(MappingWindowModel.ReadFailed), M.vrm); return; }
                fresh = CharacterAutoMapper.BuildVrm(vinfo, M.vrm, CharacterLibrary.RelativeFiles(C.Entry.Dir), M.displayName);
            }
            else
            {
                var info = Model3Reader.FromFile(Path.Combine(C.Entry.Dir, M.model3));
                // model3를 못 읽으면 Build가 빈 Model3Info로 진행해 매핑을 통째로 날린다 — 여기서 멈춘다.
                if (info == null) { CharacterAlert.Show(Loc.T(MappingWindowModel.AutoMapTitle), Loc.T(MappingWindowModel.ReadFailed), M.model3); return; }
                fresh = CharacterAutoMapper.Build(info, M.model3, CharacterLibrary.RelativeFiles(C.Entry.Dir), M.displayName);
            }
            fresh.TextureQuality = M.TextureQuality;   // 품질은 매핑이 아니므로 보존
            // 감정 이미지(말풍선·채팅 프로필)도 표정/모션 매핑이 아니다 — 자동 매핑이 지우면 파일만 고아가 되고 다음 기동에 폴백으로 바뀐다.
            foreach (var slot in EmotionImageSlots.All) fresh.SetEmotionImage(slot, M.EmotionImageFor(slot));
            C.Entry.Manifest = fresh;
            bool saved = SaveManifest();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — «// 되돌림은 눈에 보이는 변화가 적어(드롭다운이 조용히 바뀔 뿐) 성공»:

바꾸기 전:
```csharp
            // 되돌림은 눈에 보이는 변화가 적어(드롭다운이 조용히 바뀔 뿐) 성공 표시가 필요하다.
            if (_diag != null) { _diag.text = Loc.T(AutoMapDoneLabel) + "\n" + _diag.text; RebuildLayout(); }
```
바꾼 뒤:
```csharp
            // 되돌림은 눈에 보이는 변화가 적어(드롭다운이 조용히 바뀔 뿐) 성공 표시가 필요하다 — 상태 줄(기본 보기에서도 보인다, 캐릭터 앱 C8 — 옛 진단 칸 맨 앞)
            SetStatus(MappingWindowModel.WithSaveResult(Loc.T(MappingWindowModel.AutoMapDone), saved), warn: !saved);
            RebuildLayout();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — «if (_diag != null)»:

바꾸기 전:
```csharp
            if (_diag != null)
            {
                var lines = new List<string> { Loc.F(DeleteGeneratedDoneFormat, deleted) };
                if (!saved) lines.Add(Loc.T("⚠ 매니페스트 저장 실패 — 다음 실행에는 연결 해제가 남지 않습니다"));
                lines.AddRange(cleared);
                lines.AddRange(notes);
                _diag.text = string.Join("\n", lines) + "\n" + _diag.text;
                RebuildLayout();
            }
```
바꾼 뒤:
```csharp
            // 결과는 상태 줄(캐릭터 앱 C8), 풀린 연결·지우기 기록(개발자 글)은 진단으로 — 개발자 도구 '캐릭터' 카드가 보인다
            SetStatus(MappingWindowModel.WithSaveResult(MappingWindowModel.DeleteGeneratedDone(deleted), saved), warn: !saved);
            C.RebuildDiagnostics.AddRange(cleared);
            C.RebuildDiagnostics.AddRange(notes);
            RebuildLayout();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — «if (C.Model == null) { CharacterAlert.Sh»:

바꾸기 전:
```csharp
            if (C.Model == null) { CharacterAlert.Show(Loc.T(GenerateTitle), Loc.T("모델이 로드되지 않았습니다.")); return; }
```
바꾼 뒤:
```csharp
            if (C.Model == null) { CharacterAlert.Show(Loc.T(MappingWindowModel.GenerateTitle), Loc.T(MappingWindowModel.NotLoaded)); return; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — «{ CharacterAlert.Show(Loc.T(GenerateTitl»:

바꾸기 전:
```csharp
            { CharacterAlert.Show(Loc.T(GenerateTitle), Loc.F("model3 경로를 해석할 수 없습니다: {0}", M.model3)); return; }
            if (string.IsNullOrEmpty(model3DirAbs) || !CharacterPaths.IsInside(C.Entry.Dir, model3DirAbs))
            { CharacterAlert.Show(Loc.T(GenerateTitle), Loc.F("model3 경로가 캐릭터 폴더 밖입니다: {0}", M.model3)); return; }

            var info = Model3Reader.FromFile(model3Abs);
            if (info == null) { CharacterAlert.Show(Loc.T(GenerateTitle), Loc.F("model3.json을 읽을 수 없습니다: {0}", M.model3)); return; }
```
바꾼 뒤:
```csharp
            { CharacterAlert.Show(Loc.T(MappingWindowModel.GenerateTitle), Loc.T(MappingWindowModel.BadModelPath), M.model3); return; }
            if (string.IsNullOrEmpty(model3DirAbs) || !CharacterPaths.IsInside(C.Entry.Dir, model3DirAbs))
            { CharacterAlert.Show(Loc.T(MappingWindowModel.GenerateTitle), Loc.T(MappingWindowModel.BadModelPath), M.model3); return; }

            var info = Model3Reader.FromFile(model3Abs);
            if (info == null) { CharacterAlert.Show(Loc.T(MappingWindowModel.GenerateTitle), Loc.T(MappingWindowModel.ReadFailed), M.model3); return; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — «var reason = nothingBuilt»:

바꾸기 전:
```csharp
                var reason = nothingBuilt
                    ? Loc.T("이 모델에서 표준 ID/cdi3 이름 어느 쪽으로도 쓸 파라미터를 찾지 못했습니다.")
                    : Loc.T("만든 파일을 폴더에 저장하지 못했습니다(권한·잠금 확인).");
                Populate();   // 실패 요약도 성공 경로처럼 카드를 다시 세운 뒤 얹는다(반복 클릭 시 누적 방지)
                if (_diag != null)
                { _diag.text = reason + "\n" + string.Join("\n", preNotes.Concat(result.Notes)) + "\n" + _diag.text; RebuildLayout(); }
                CharacterAlert.Show(Loc.T(GenerateTitle), Loc.F("{0}\n자세한 내용은 진단 카드를 보세요.", reason));
```
바꾼 뒤:
```csharp
                // 알림 본문은 무슨 일인지 + 할 일(해요체), 역할 맵·카탈로그 기록(개발자 글)은 '▸ 자세히'와 진단(개발자 도구 '캐릭터' 카드)으로(캐릭터 앱 C8)
                var body = Loc.T(nothingBuilt ? MappingWindowModel.NothingToBuild : MappingWindowModel.WriteFailed);
                var detail = string.Join("\n", preNotes.Concat(result.Notes));
                Populate();   // 실패도 성공 경로처럼 카드를 다시 세운 뒤 알린다(반복 클릭 시 누적 방지)
                C.RebuildDiagnostics.AddRange(preNotes);
                C.RebuildDiagnostics.AddRange(result.Notes);
                CharacterAlert.Show(Loc.T(MappingWindowModel.GenerateTitle), body, detail);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs` — «if (_diag != null)»:

바꾸기 전:
```csharp
            if (_diag != null)
            {
                var lines = new List<string>
                { Loc.F(AutoGenDoneFormat, result.Expressions.Count, result.Idle.Count, result.Touch.Count, result.SensitiveChest.Count + result.SensitiveLower.Count, result.HeadTouch.Count) };
                if (!saved) lines.Add(Loc.T("⚠ 매니페스트 저장 실패 — 다음 실행에는 연결이 남지 않습니다"));
                lines.AddRange(wired);
                lines.AddRange(preNotes);
                lines.AddRange(result.Notes);
                // (시선 블렌드가 Additive로 바뀌어 "시선을 끄면 더 풍부" 안내는 더 이상 사실이 아니다 — 2026-08-20)
                _diag.text = string.Join("\n", lines) + "\n" + _diag.text;
                RebuildLayout();   // 진단 텍스트가 길어지면 DiagCard도 커져야 한다(CSF 중첩 — RebuildLayout 요약 참고)
            }
```
바꾼 뒤:
```csharp
            // 결과는 상태 줄(스펙 §7 문장 — 기본 보기에서도 보인다), 연결·역할 맵·카탈로그 기록(개발자 글)은 진단으로 — 개발자 도구 '캐릭터' 카드가 보인다(캐릭터 앱 C8)
            SetStatus(MappingWindowModel.WithSaveResult(MappingWindowModel.GenerateDone(result.Expressions.Count, result.Idle.Count, result.Touch.Count,
                result.SensitiveChest.Count + result.SensitiveLower.Count, result.HeadTouch.Count), saved), warn: !saved);
            C.RebuildDiagnostics.AddRange(wired);
            C.RebuildDiagnostics.AddRange(preNotes);
            C.RebuildDiagnostics.AddRange(result.Notes);
            // (시선 블렌드가 Additive로 바뀌어 "시선을 끄면 더 풍부" 안내는 더 이상 사실이 아니다 — 2026-08-20)
            RebuildLayout();
```

- [ ] **Step 4: 구현 — 제목 줄 배지, 개발자 도구 진단 줄, 설치, 옛 출처 배지 지우기**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveInstantlyBadges.cs` — «// (AddToRow — 씬 배지를 복제해 스위치 바로 왼쪽에; 그 줄»:

바꾸기 전:
```csharp
// (AddToRow — 씬 배지를 복제해 스위치 바로 왼쪽에; 그 줄은 [확인] 없이 바로 저장한다). 씬은 고치지 않는다. 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// 부르는 곳: JarvisTabController(Bind 때 AddToRow)·UiRuntimeBootstrap.Install('고급 설정 보기' 스위치 다음 — InstallHints, 자비스 줄 배지까지 한 번에).
```
바꾼 뒤:
```csharp
// (AddToRow — 씬 배지를 복제해 스위치 바로 왼쪽에; 그 줄은 [확인] 없이 바로 저장한다), 표정·모션 설정 창 제목 줄 오른쪽 끝에도 같은 배지와 풍선을 붙인다(AddToTitle —
// 캐릭터 앱 C8, 스펙 §7·§9-1 ⑧: 그 창의 모든 변경은 그 자리에서 캐릭터 파일에 저장된다). 씬은 고치지 않는다. 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// 부르는 곳: JarvisTabController(Bind 때 AddToRow)·UiRuntimeBootstrap.Install('고급 설정 보기' 스위치 다음 — InstallHints, 자비스 줄 배지까지 한 번에)·
// GUI/CharacterUi/CharacterMappingController.InstallViewExtras(AddToTitle).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveInstantlyBadges.cs` — `AddToTitle` 근처:

바꾸기 전:
```csharp
        /// <summary>row가 든 설정 창의 ContentArea에서 첫 씬 배지(비활성 페이지 포함 — 카드 머리 CardHeader의 자식)를 찾는다. 없으면 null.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 창 제목 줄(ChromeTitleBar)의 오른쪽 끝, 닫기 버튼(Close) 바로 왼쪽에 '바로 저장' 배지를 붙이고 풍선 도움말을 단다(멱등 — 이미 있으면 그것). 모양은 설정 창의
        /// 씬 배지(settingRt의 ContentArea — 비활성 페이지 포함)를 복제하고, 카드 머리의 배지처럼 오른쪽 끝에 둔다 — 제목 글 폭을 재지 않는다(꺼진 창의 글은 폭이 0으로
        /// 재어진다, C5·C6 교훈). 제목 글 칸은 배지 자리만큼 오른쪽을 비운다. layer = 풍선을 그릴 창. 원본이 없으면 경고 한 줄과 null.
        /// </summary>
        public static RectTransform AddToTitle(RectTransform titleBar, RectTransform settingRt, RectTransform layer)
        {
            if (titleBar == null) return null;
            var existing = titleBar.Find(BadgeName) as RectTransform;
            if (existing != null) return existing;
            var source = settingRt != null ? FindSceneBadge(settingRt) : null;
            if (source == null)
            {
                Debug.LogWarning("[SettingsView] '바로 저장' 배지 원본(설정 창 카드 머리 " + BadgeName + ") 없음 — " + (titleBar.parent != null ? titleBar.parent.name : "") + " 제목 배지 생략");
                return null;
            }
            var badge = (RectTransform)Object.Instantiate(source.gameObject, titleBar, false).transform;
            badge.name = BadgeName;
            badge.anchorMin = new Vector2(1f, 0.5f);
            badge.anchorMax = new Vector2(1f, 0.5f);
            badge.pivot = new Vector2(1f, 0.5f);
            var close = titleBar.Find("Close") as RectTransform;   // 닫기 버튼(오른쪽 끝 기준 — 위치 −6·폭 36, 씬)
            float right = close != null ? -close.anchoredPosition.x + close.sizeDelta.x + Gap : SwitchRight + SwitchWidth + Gap;
            badge.anchoredPosition = new Vector2(-right, 0f);
            var label = badge.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = Loc.T(SettingsLayoutSpec.SaveInstantlyBadge);
            var title = titleBar.Find("Title") as RectTransform;
            if (title != null) title.offsetMax = new Vector2(title.offsetMax.x - BadgeReserve - Gap, title.offsetMax.y);
            badge.gameObject.SetActive(true);
            HoverHint.Attach(badge, layer, Loc.T(Tip));
            return badge;
        }

        /// <summary>row(또는 설정 창 루트)가 든 설정 창의 ContentArea에서 첫 씬 배지(비활성 페이지 포함 — 카드 머리 CardHeader의 자식)를 찾는다. 없으면 null.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/DebugTabController.cs` — «// (공통 §4-1 — 기록에 대화 내용이 섞인다, 스펙 2026-10»:

바꾸기 전:
```csharp
// (공통 §4-1 — 기록에 대화 내용이 섞인다, 스펙 2026-10-16 character-app-ui §3-8, 캐릭터 앱 C4d)을 런타임 줄로 둔다.
```
바꾼 뒤:
```csharp
// (공통 §4-1 — 기록에 대화 내용이 섞인다, 스펙 2026-10-16 character-app-ui §3-8, 캐릭터 앱 C4d)을 런타임 줄로 둔다. '캐릭터' 카드 맨 아래에는 지금 캐릭터의
// 진단(로드·재빌드 기록 — 개발자 글이라 번역하지 않는다, 표정·모션 창의 진단 카드가 여기를 가리킨다 — 캐릭터 앱 C8)을 런타임 줄로 둔다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/DebugTabController.cs` — `WarningName` 근처:

바꾸기 전:
```csharp
        /// <summary>탭 맨 위 경고 줄 이름(Content의 직계 자식 — 런타임 예약 앞붙이, 카드가 아니다).</summary>
        public const string WarningName = SettingLevels.RuntimeRowPrefix + "DeveloperWarning";

        // 의존(배선 시 주입) — 비어 있으면 해당 값은 "—"
```
바꾼 뒤:
```csharp
        /// <summary>탭 맨 위 경고 줄 이름(Content의 직계 자식 — 런타임 예약 앞붙이, 카드가 아니다).</summary>
        public const string WarningName = SettingLevels.RuntimeRowPrefix + "DeveloperWarning";
        /// <summary>'캐릭터' 카드 맨 아래 진단 줄 이름(런타임 예약 앞붙이 — 캐릭터 앱 C8).</summary>
        public const string CharacterDiagnosticsName = SettingLevels.RuntimeRowPrefix + "CharacterDiagnostics";

        // 의존(배선 시 주입) — 비어 있으면 해당 값은 "—"
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/DebugTabController.cs` — «TMP_Text _fps, _memory, _char, _posScale»:

바꾸기 전:
```csharp
        TMP_Text _fps, _memory, _char, _posScale, _boundsText, _focus, _mouse, _hitPart, _logText, _measureText;
        // 로그 필터 4종·복사·지우기·측정 시작/정지·결과 복사 버튼
```
바꾼 뒤:
```csharp
        TMP_Text _fps, _memory, _char, _posScale, _boundsText, _focus, _mouse, _hitPart, _logText, _measureText;
        // '캐릭터' 카드의 진단 줄(캐릭터 앱 C8)과 마지막으로 그린 상태(같은 캐릭터·같은 줄 수·같은 마지막 줄이면 다시 만들지 않는다)
        TMP_Text _charDiag; LoadedCharacter _diagFor; int _diagLoadCount = -1, _diagRebuildCount = -1; string _diagLastRebuild;
        // 로그 필터 4종·복사·지우기·측정 시작/정지·결과 복사 버튼
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/DebugTabController.cs` — «_char = Value(content, "CharCard/CharRow»:

바꾸기 전:
```csharp
            _char = Value(content, "CharCard/CharRow"); _posScale = Value(content, "CharCard/PosScaleRow"); _boundsText = Value(content, "CharCard/BoundsRow");
            _focus = Value(content, "WindowCard/FocusRow"); _mouse = Value(content, "WindowCard/MouseRow"); _hitPart = Value(content, "WindowCard/HitRow");
```
바꾼 뒤:
```csharp
            _char = Value(content, "CharCard/CharRow"); _posScale = Value(content, "CharCard/PosScaleRow"); _boundsText = Value(content, "CharCard/BoundsRow");
            _charDiag = AddCharacterDiagnosticsLine(page, content);
            _focus = Value(content, "WindowCard/FocusRow"); _mouse = Value(content, "WindowCard/MouseRow"); _hitPart = Value(content, "WindowCard/HitRow");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/DebugTabController.cs` — `AddCharacterDiagnosticsLine` 근처:

바꾸기 전:
```csharp
            if (row.TryGetComponent(out ContentSizeFitter fitter)) Destroy(fitter);
        }
```
바꾼 뒤:
```csharp
            if (row.TryGetComponent(out ContentSizeFitter fitter)) Destroy(fitter);
        }

        /// <summary>
        /// '캐릭터' 카드 맨 아래 진단 줄(멱등) — 자비스 탭 카드의 RowTemplate을 복제한 안내 줄(TemplateRowFactory.Note — 줄 바꿈·높이가 글을 따른다). 글은 지금 캐릭터의
        /// 로드·재빌드 기록(CharacterUiModel.BuildDiagnosticsText)이고 개발자 글이라 번역하지 않는다 — 글 쏟기가 건너뛰게 자세히 표지(UiTextRole.Detail)를 단다.
        /// 견본·카드가 없으면 경고 로그만.
        /// </summary>
        static TMP_Text AddCharacterDiagnosticsLine(Transform page, Transform content)
        {
            var card = content.Find("CharCard");
            var existing = card != null ? card.Find(CharacterDiagnosticsName) : null;
            if (existing != null) return existing.GetComponentInChildren<TMP_Text>(true);
            var settingRt = page.parent != null ? page.parent.parent : null;   // ContentArea/Debug → SettingPanel
            var template = RuntimeRows.RowTemplate(settingRt);
            var label = template != null && card != null ? TemplateRowFactory.Note(template, card, "") : null;
            if (label == null) { Debug.LogWarning("[DebugTab] '캐릭터' 카드 진단 줄 생략 — 자비스 RowTemplate " + (template != null) + " · 카드 " + (card != null)); return null; }
            label.transform.parent.name = CharacterDiagnosticsName;
            OpenMascotAI.GUI.Widgets.UiTextRole.Mark(label.transform.parent.gameObject, OpenMascotAI.GUI.Widgets.UiTextRole.Kind.Detail);
            return label;
        }

        /// <summary>진단 줄을 지금 캐릭터 기록으로 — 캐릭터·줄 수·마지막 재빌드 줄이 그대로면 다시 만들지 않는다(0.25초 틱마다 불린다).</summary>
        void RefreshCharacterDiagnostics(LoadedCharacter cur)
        {
            if (_charDiag == null) return;
            int load = cur != null ? cur.Diagnostics.Count : -1, rebuild = cur != null ? cur.RebuildDiagnostics.Count : -1;
            string last = rebuild > 0 ? cur.RebuildDiagnostics[rebuild - 1] : null;
            if (ReferenceEquals(cur, _diagFor) && load == _diagLoadCount && rebuild == _diagRebuildCount && ReferenceEquals(last, _diagLastRebuild)) return;
            _diagFor = cur; _diagLoadCount = load; _diagRebuildCount = rebuild; _diagLastRebuild = last;
            _charDiag.text = cur != null
                ? OpenMascotAI.Characters.Ui.CharacterUiModel.BuildDiagnosticsText(cur.Entry, cur.Diagnostics, cur.RebuildDiagnostics)
                : OpenMascotAI.Characters.Ui.CharacterUiModel.NoDiagnosticsLabel;
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/DebugTabController.cs` — «_char.text = DebugTabModel.FormatCharact»:

바꾸기 전:
```csharp
            _char.text = DebugTabModel.FormatCharacter(cur != null ? cur.Id : null, cur != null ? cur.Kind.ToString() : "");
            _posScale.text = root != null
```
바꾼 뒤:
```csharp
            _char.text = DebugTabModel.FormatCharacter(cur != null ? cur.Id : null, cur != null ? cur.Kind.ToString() : "");
            RefreshCharacterDiagnostics(cur);
            _posScale.text = root != null
```

설치('고급 설정 보기' 스위치·'바로 저장' 풍선 다음 — `SettingsViewFilter.Install`이 구독자를 비운 뒤에 구독한다; `?.` 대신 `TryGetComponent` — Unity 객체의 null 판정):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — «SettingsUi.SaveInstantlyBadges.InstallHi»:

바꾸기 전:
```csharp
            SettingsUi.SaveInstantlyBadges.InstallHints(ctx.SettingRt);
            // 숨긴 값 알림(스펙 §4-6) — 고급이 꺼져 있을 때 고급 칸 값이 기본값과 다르면 그 페이지 맨 아래에 한 줄 + [보기]
```
바꾼 뒤:
```csharp
            SettingsUi.SaveInstantlyBadges.InstallHints(ctx.SettingRt);
            // 표정·모션 창(스펙 §7·§9-1 ⑧·§4-7, 캐릭터 앱 C8) — 제목 옆 '바로 저장'(설정 창 씬 배지 복제 + 풍선)·맨 위 한 줄·상태 줄, 고급 카드 둘(부위별 터치 반응·진단)을
            // '고급 설정 보기'에 따라(창이 열린 채 바꿔도 바로) — 스위치 설치(SettingsViewFilter.Install) 다음이어야 한다
            if (ctx.MappingRt != null && ctx.MappingRt.TryGetComponent(out CharacterUi.CharacterMappingController mappingCtrl)) mappingCtrl.InstallViewExtras(ctx.SettingRt);
            // 숨긴 값 알림(스펙 §4-6) — 고급이 꺼져 있을 때 고급 칸 값이 기본값과 다르면 그 페이지 맨 아래에 한 줄 + [보기]
```

옛 출처 배지:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs` — `SourceBadge` 근처:

바꾸기 전:
```csharp
        /// <summary>체크리스트 행 앞에 붙는 출처 배지 문구.</summary>
        public static string SourceBadge(MotionSource s)
            => s == MotionSource.Builtin ? Loc.T("[내장]") : s == MotionSource.Program ? Loc.T("[자동 생성]") : Loc.T("[캐릭터]");   // 사용자 어휘(2026-09-09): 캐릭터 폴더 / 만들기 / 앱 내장
```
바꾼 뒤:
```csharp
        // (옛 출처 배지 SourceBadge — 줄 앞의 대괄호 글 — 는 캐릭터 앱 C8에서 줄 끝의 흐린 출처 표시 MappingNames.SourceWord로 바뀌었다)
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs` — «Assert.AreEqual("[내장]", CharacterUiModel»:

바꾸기 전:
```csharp
            Assert.AreEqual("[내장]", CharacterUiModel.SourceBadge(CharacterUiModel.MotionSource.Builtin));
            Assert.AreEqual("[자동 생성]", CharacterUiModel.SourceBadge(CharacterUiModel.MotionSource.Program));
            Assert.AreEqual("[캐릭터]", CharacterUiModel.SourceBadge(CharacterUiModel.MotionSource.Author));
```
바꾼 뒤:
```csharp
            // 줄의 출처 표시(옛 배지 "[내장]"·"[자동 생성]"·"[캐릭터]" — 캐릭터 앱 C8)는 MappingNamesTests가 본다
```

부위 카드의 영어 낱말(M7 — 번역 표를 읽는 테스트라 끝에 한국어로 되돌린다):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingWindowModelTests.cs` — «using System.Linq;»:

바꾸기 전:
```csharp
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
```
바꾼 뒤:
```csharp
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using UnityEngine;
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingWindowModelTests.cs` — `SetUp` 근처:

바꾸기 전:
```csharp
        [SetUp]
        public void SetUp() => Loc.ResetForTests();   // 한국어 원문으로 본다

        [Test]
```
바꾼 뒤:
```csharp
        [SetUp]
        public void SetUp() => Loc.ResetForTests();   // 한국어 원문으로 본다

        [TearDown]
        public void TearDown() => Loc.ResetForTests();   // 영어로 읽은 테스트 뒤 다른 테스트가 한국어 원문을 보게

        [Test]
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingWindowModelTests.cs` — `English_PartTermsAllSayPart` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        [Test]
        public void English_PartTermsAllSayPart()
        {
            // 부위 카드의 영어 낱말이 하나다 — 카드 제목·[부위 추가]·부위 이름 칸·새 부위 이름·부위 삭제 확인(C5·C6 검토 후속 M7: "Delete the 'Group 1' part?"가
            // group과 part를 섞었다). 번역 표(Resources/Localization/en.json — Task 4·5가 채웠다)를 그대로 읽는다
            var table = File.ReadAllText(Path.Combine(Application.dataPath, "Resources", "Localization", "en.json"));
            Assert.That(Loc.Init(Loc.English, table), Is.True, "영어 번역 표(Resources/Localization/en.json)를 읽지 못했다");
            var texts = new[]
            {
                Loc.T(SettingsLayoutSpec.MappingPartsHeader), Loc.T(SettingsLayoutSpec.MappingAddPartLabel), Loc.T(SettingsLayoutSpec.MappingPartNamePlaceholder),
                MappingWindowModel.NewPartName(1), ConfirmText.GroupDelete(MappingWindowModel.NewPartName(1)),
            };
            foreach (var t in texts)
            {
                StringAssert.Contains("part", t.ToLowerInvariant(), t);
                StringAssert.DoesNotContain("group", t.ToLowerInvariant(), t);
            }
        }
    }
```

- [ ] **Step 5: 컴파일·테스트**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Characters.Tests.CharacterUiModelTests|OpenMascotAI.Characters.Tests.MappingNamesTests|OpenMascotAI.Characters.Tests.MappingWindowModelTests", "-testResults", "$Proj\Logs\c7c8_t6.xml", "-logFile", "$Proj\Logs\c7c8_t6.log")
Read-TestRun "$Proj\Logs\c7c8_t6.xml"
Show-CompileErrors "$Proj\Logs\c7c8_t6.log"
git grep -n "SourceBadge\|AutoMapDoneLabel\|AutoGenDoneFormat\|VrmModeHint\|RowLabel(string file\|\[연결됨\]" -- OpenMascotAI_Client/Assets/Scripts
```

Expected: `total=49 passed=49 failed=0`(CharacterUiModel 36 + MappingNames 6 + MappingWindowModel 7), `error CS` 없음(표정·모션 창·개발자 도구·설치까지 컴파일된다), 찾기는 한 줄만 — `Characters/Ui/CharacterUiModel.cs`의 옛 배지를 적은 주석("(옛 출처 배지 SourceBadge — …)"); 지운 상수·옛 줄 라벨 함수·옛 '[연결됨]'은 남지 않았다. 창이 실제로 어떻게 보이는지(배지 자리·맨 위 한 줄·상태 줄·고급 카드·풍선·확인 카드 차례)는 Task 8의 실빌드가 본다.

- [ ] **Step 6: 번역 표 — `sync` 한 번, 게이트 `--prune`**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: +0 −30 → 1048개`(지우기만 — 창의 옛 글 상수·옛 출처 배지·옛 실패 글 서른: '[내장]'·'[연결됨]'·'[자동 생성]'·'[캐릭터]', '폴더 파일로 자동 배정'(옛 버튼 이름 — 씬은 Task 4가 바꿨다)과 그 안내, '만든 표정·모션 삭제'와 그 안내, 옛 만들기 안내, 결과 셋, 저장 실패 덧붙임 둘, '⚠ 체크된 모션이 없어…', '⚠ 매핑 정보를 채우지 못했습니다…', '그룹 {0}', '모션'(옛 미리보기 실패 제목), 옛 3D 안내, 옛 실패 알림 열, 옛 고르기 안내; 새 글은 Task 5가 이미 넣었다 — 채움 없음), `web: +0 −0 → 1702개`, `[]`, `OK`; 첫 게이트는 종료 코드 1과 '고쳐짐' 열두 줄 — `banned|en|dev-file||model3.json을 읽을 수 없습니다: {0}`·`banned|ko|dev-file||model3.json을 읽을 수 없습니다: {0}`·`banned|ko|g-mapping-ko||⚠ 매핑 정보를 채우지 못했습니다: {0} — {1}`·`old-name|ko|old-mapping||⚠ 매핑 정보를 채우지 못했습니다: {0} — {1}`, `haeyo|ko|hamnida||` + 옛 3D 안내·'⚠ 매니페스트 저장 실패' 둘·'⚠ 체크된 모션이 없어…'·'만든 표정·모션 삭제: …'·'모델이 로드되지 않았습니다.'·'이 모델에서 표준 ID/cdi3 …'·'폴더 파일로 다시 배정했습니다.'(요약 `위반 19건 · 기준치 26건 · 예외 5건 · 새 위반 0 · 고쳐짐 12`); `--prune` 뒤 `위반 19건 · 기준치 14건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`. 남는 기준치는 이 계획 밖이다(대화 실패 안내의 '모니터링 탭의 LLM 로그'·시작 화면 'VAD 모델 내려받는 중'·옛 안내 팝업 머리 '가이드'·서버 값 비교용 '감정분석' — C9).

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Motions.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.Expressions.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SaveInstantlyBadges.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/DebugTabController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingWindowModelTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 표정·모션 설정 창 런타임 — 제목 줄 오른쪽 '바로 저장' 배지(설정 창 씬 배지 복제 + 풍선 — SaveInstantlyBadges.AddToTitle)·맨 위 한 줄 '바꾸면 바로 저장돼요…'·상태 줄(결과·고르기 안내 — 기본 보기에서도 보인다), 부위별 터치 반응·진단 카드는 '고급 설정 보기'를 따른다(열린 채 바꿔도 바로), 표정 고르기·모션 줄 표시 이름과 흐린 출처 표시·원래 경로는 풍선·파일 이름은 사용자 데이터 표지, 확인 카드 본문 보통 색·[취소]가 앞·글이 없으면 펼치지 않고 캐릭터가 없어도 다시 채우면 접는다(C5·C6 검토 후속 M2), 부위 카드의 영어 낱말은 part 하나(M7 — 번역 표로 지키는 테스트), 결과 해요체·실패 알림 본문 + '▸ 자세히', 로드·재빌드 진단(개발자 글)은 개발자 도구 '캐릭터' 카드로 옮기고 이 창의 진단 카드는 그곳을 가리킨다, 옛 출처 배지와 글 상수 지움, 번역 표 sync, 정적 게이트 기준치 26 → 14 — 스펙 2026-10-16 character-app-ui §7·§4-7·§9-1·§5-1, 캐릭터 앱 C8

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---

### Task 7: 검사 인자 — `-hangulbreak legacy|modern`, `-contextmenu`, 글 쏟기의 넘친 글 표시

Task 8의 실빌드 확인에 필요한 셋(스펙 §10-1 나·§10-5). ① **`-hangulbreak legacy|modern`**: 그 실행에서만 한글 줄바꿈 규칙을 바꾼다 — TMP 설정 에셋(Task 1 — 현대 규칙)은 그대로, 씬을 읽기 전에(`RuntimeInitializeOnLoadMethod(BeforeSceneLoad)` — TMP 글이 처음 줄을 나누기 전) `TMP_Settings.useModernHangulLineBreakingRules`를 정한다(그 속성은 설정 값을 바꿀 수 있는 공개 속성이다 — `com.unity.ugui` 2.0 `TMP_Settings`). '전'(준비 — 옛 빌드)과 '후' 사이에는 글과 규칙이 함께 바뀌므로, **같은 빌드**로 옛·새 규칙을 견주어 규칙만의 차이(새 규칙에서 잘리거나 넘친 글)를 가른다. 인자가 없어도 기동 때 지금 규칙을 한 줄 남긴다("[DebugArgs] 한글 줄바꿈 규칙: modern (TMP Settings)" — 빌드에 에셋 값이 실렸는지 확인). ② **`-contextmenu`**: 캐릭터 우클릭 메뉴(트레이와 같은 표)를 캔버스 가운데에 띄워 "[DebugArgs] -contextmenu shown rect=…"를 남기고(`-uitextdump`면 "contextmenu"로 글도) 잠시 뒤 닫는다 — 아무것도 누르지 않는다(메뉴 카드는 새 `ContextMenu.OpenCard`). 스펙 §10-5 — 우클릭 메뉴는 Unity 화면이라 찍을 수 있고, Windows 트레이 메뉴는 같은 표에서 나오므로 순수 글 내보내기(가)로 대신한다. ③ **넘친 글 표시**: 글 쏟기(`-uitextdump`)가 모으는 TMP 글마다 칸을 넘쳤거나(`isTextOverflowing` — 넘침 모드와 상관없이 칸 밖으로 나간 글) 말줄임으로 잘렸으면(`isTextTruncated`) "overflow": "경로 | 글"을 함께 적는다(`Layout/UiTextDumpModel.AddOverflow` — 글은 비우고 경로·글은 그 칸에; 금지어 검사기는 빈 글을 건너뛴다). 확인 도구 `c7c8check.py`의 `--overflow-new`가 두 쏟기(옛·새 규칙)를 견준다.

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs`, `…/Layout/UiTextDumpModel.cs`, `…/GUI/Localize/UiTextDump.cs`, `…/GUI/Widgets/ContextMenu.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.cs`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs`, `…/Layout/UiTextDumpModelTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs` — `ConfirmPreview_KeepsKnownNamesInTheGivenOrder` 근처:

바꾸기 전:
```csharp
        [Test]
        public void ConfirmPreview_KeepsKnownNamesInTheGivenOrder()
```
바꾼 뒤:
```csharp
        [Test]
        public void HangulBreak_ReadsLegacyOrModern()
        {
            // 한글 줄바꿈 규칙을 그 실행에서만(캐릭터 앱 C7·C8 — 같은 빌드로 옛 규칙·현대 규칙 캡처를 견준다)
            Assert.That(UiDebugArgs.ModernHangulBreak(Args("x", "-hangulbreak", "modern")), Is.True);
            Assert.That(UiDebugArgs.ModernHangulBreak(Args("x", "-HangulBreak", "LEGACY")), Is.False, "대소문자 무시");
            Assert.That(UiDebugArgs.ModernHangulBreak(Args("x", "-hangulbreak", "word")), Is.Null, "모르는 값은 지정 없음(에셋 값 그대로)");
            Assert.That(UiDebugArgs.ModernHangulBreak(Args("x", "-hangulbreak", "-uiview", "simple")), Is.Null, "바로 뒤가 다른 인자");
            Assert.That(UiDebugArgs.ModernHangulBreak(null), Is.Null);
        }

        [Test]
        public void ContextMenu_IsAValuelessSwitch()
        {
            // 캐릭터 우클릭 메뉴를 띄워 새 이름을 찍고 쏟는다(캐릭터 앱 C7·C8 — 누르지 않는다)
            Assert.That(UiDebugArgs.ContextMenu(Args("x", "-contextmenu")), Is.True);
            Assert.That(UiDebugArgs.ContextMenu(Args("x", "-ContextMenu", "-uilang", "en")), Is.True, "대소문자 무시");
            Assert.That(UiDebugArgs.ContextMenu(Args("x", "-uitextdump", "-contextmenu.json")), Is.False, "다른 인자의 값 글자는 켜기가 아니다");
            Assert.That(UiDebugArgs.ContextMenu(null), Is.False);
        }

        [Test]
        public void ConfirmPreview_KeepsKnownNamesInTheGivenOrder()
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/UiTextDumpModelTests.cs` — `ToJson_EscapesQuotesBackslashesAndControls` 근처:

바꾸기 전:
```csharp
        [Test]
        public void ToJson_EscapesQuotesBackslashesAndControls()
```
바꾼 뒤:
```csharp
        [Test]
        public void AddOverflow_RecordsPathAndText_Once()
        {
            // 칸을 넘친 글(캐릭터 앱 C7·C8 — 한글 줄바꿈 규칙 전후 비교): 글은 비우고 "경로 | 글", 같은 자리·경로는 한 번
            var m = new UiTextDumpModel();
            Assert.That(m.AddOverflow("ko", "settings/Etc", "DoNotDisturbCard/DndHint", "<b>리얼톡</b> 쉬어요\n둘째 줄"), Is.True);
            Assert.That(m.AddOverflow("ko", "settings/Etc", "DoNotDisturbCard/DndHint", "다른 글"), Is.False);
            Assert.That(m.AddOverflow("ko", "settings/Etc", "", "글"), Is.False, "경로가 없으면 넣지 않는다");
            Assert.That(m.ToJson(), Is.EqualTo(
                "[\n" +
                "  {\"lang\": \"ko\", \"where\": \"settings/Etc\", \"text\": \"\", \"overflow\": \"DoNotDisturbCard/DndHint | 리얼톡 쉬어요⏎둘째 줄\"}\n" +
                "]\n"));
        }

        [Test]
        public void ToJson_EscapesQuotesBackslashesAndControls()
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.UiDebugArgsTests|OpenMascotAI.Layout.Tests.UiTextDumpModelTests", "-testResults", "$Proj\Logs\c7c8_t7_red.xml", "-logFile", "$Proj\Logs\c7c8_t7_red.log")
Show-CompileErrors "$Proj\Logs\c7c8_t7_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0117`(`'UiDebugArgs'에는 'ModernHangulBreak'에 대한 정의가 포함되어 있지 않습니다.` 꼴 — `'ContextMenu'`)와 `CS1061`(`'UiTextDumpModel'에는 'AddOverflow'에 대한 정의가 포함되어 있지 않고 …` — 인스턴스 메서드라 번호가 다르다). 첫 오류 묶음에서 멈추면 일부만 나온다.

- [ ] **Step 3: 구현**

인자 읽기(순수):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — «// -confirmpreview 이름,…(확인 카드를 하나씩 펼쳐 보인»:

바꾸기 전:
```csharp
// -confirmpreview 이름,…(확인 카드를 하나씩 펼쳐 보인다 — 새로 붙인 확인 창과 그 동안 숨는 하단 줄의 무인 캡처·글 쏟기용, 아무것도 누르지 않는다, 캐릭터 앱 C5·C6).
// 모두 저장하지 않는다(관리 패널 주소창 ?view=·?lang=과 같은 역할).
// 읽는 곳: GUI/SettingsUi/SettingsViewFilter(-uiview)·GUI/Localize/LocBootstrap(-uilang)·GUI/Localize/UiTextDump(-uitextdump)·Server/ControlPanelFinder(-panelports)·
// Intro/IntroFlowController(-introaction)·GUI/SettingsUi/VadCardView(-vadmissing)·GUI/Guide/GuideDocument(-guidebuiltin)·GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs(-confirmpreview).
// EN: Pure readers for the test/screenshot flags -uiview, -uilang, -uitextdump, -panelports, -introaction, -vadmissing, -guidebuiltin and
//     -confirmpreview (never persisted).
```
바꾼 뒤:
```csharp
// -confirmpreview 이름,…(확인 카드를 하나씩 펼쳐 보인다 — 새로 붙인 확인 창과 그 동안 숨는 하단 줄의 무인 캡처·글 쏟기용, 아무것도 누르지 않는다, 캐릭터 앱 C5·C6),
// -hangulbreak legacy|modern(그 실행에서만 한글 줄바꿈 규칙 — 옛 규칙(글자 사이) / 현대 규칙(띄어쓰기)을 같은 빌드로 견주는 캡처용, 캐릭터 앱 C7·C8),
// -contextmenu(캐릭터 우클릭 메뉴를 띄워 보인다 — 트레이와 같은 표의 새 이름 캡처·글 쏟기용, 아무것도 누르지 않는다, 캐릭터 앱 C7·C8).
// 모두 저장하지 않는다(관리 패널 주소창 ?view=·?lang=과 같은 역할).
// 읽는 곳: GUI/SettingsUi/SettingsViewFilter(-uiview)·GUI/Localize/LocBootstrap(-uilang)·GUI/Localize/UiTextDump(-uitextdump)·Server/ControlPanelFinder(-panelports)·
// Intro/IntroFlowController(-introaction)·GUI/SettingsUi/VadCardView(-vadmissing)·GUI/Guide/GuideDocument(-guidebuiltin)·GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs
// (-confirmpreview·-hangulbreak·-contextmenu).
// EN: Pure readers for the test/screenshot flags -uiview, -uilang, -uitextdump, -panelports, -introaction, -vadmissing, -guidebuiltin and
//     -confirmpreview, -hangulbreak and -contextmenu (never persisted).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — «/// <summary>검사·촬영용 인자(-uiview·-uilang·-»:

바꾸기 전:
```csharp
    /// <summary>검사·촬영용 인자(-uiview·-uilang·-uitextdump·-panelports·-introaction·-vadmissing·-guidebuiltin·-confirmpreview) 읽기 — 값이 틀리거나 없으면 '지정 없음'.</summary>
```
바꾼 뒤:
```csharp
    /// <summary>검사·촬영용 인자(-uiview·-uilang·-uitextdump·-panelports·-introaction·-vadmissing·-guidebuiltin·-confirmpreview·-hangulbreak·-contextmenu) 읽기 — 값이 틀리거나 없으면 '지정 없음'.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — `ConfirmPreviewFlag` 근처:

바꾸기 전:
```csharp
        /// <summary>그 실행에서 확인 카드를 하나씩 펼쳐 보인다 — 이름을 쉼표로(ConfirmPreviewNames). 아무것도 누르지 않는다.</summary>
        public const string ConfirmPreviewFlag = "-confirmpreview";

        /// <summary>
```
바꾼 뒤:
```csharp
        /// <summary>그 실행에서 확인 카드를 하나씩 펼쳐 보인다 — 이름을 쉼표로(ConfirmPreviewNames). 아무것도 누르지 않는다.</summary>
        public const string ConfirmPreviewFlag = "-confirmpreview";
        /// <summary>그 실행의 한글 줄바꿈 규칙 — legacy(글자 사이에서도 끊는다 — TMP 옛 규칙)·modern(띄어쓰기에서만). TMP Settings 에셋은 그대로(캐릭터 앱 C7·C8).</summary>
        public const string HangulBreakFlag = "-hangulbreak";
        /// <summary>그 실행에서 캐릭터 우클릭 메뉴를 띄워 보인다(값 없음 — 있으면 켜짐). 아무것도 누르지 않는다(캐릭터 앱 C7·C8).</summary>
        public const string ContextMenuFlag = "-contextmenu";

        /// <summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — `VadMissing` 근처:

바꾸기 전:
```csharp
        }

        /// <summary>-vadmissing이 있는가(대소문자 무시) — 값을 받지 않는 켜기 인자. 카드의 보임만 바꾸고 파일·마이크·저장값은 그대로다.</summary>
        public static bool VadMissing(string[] args) => HasSwitch(args, VadMissingFlag);
```
바꾼 뒤:
```csharp
        }

        /// <summary>-hangulbreak 값 — modern이면 true(띄어쓰기에서만 끊는다), legacy면 false(글자 사이에서도), 없거나 모르는 값이면 null(에셋 값 그대로). 대소문자 무시.</summary>
        public static bool? ModernHangulBreak(string[] args)
        {
            var v = ValueOf(args, HangulBreakFlag);
            if (string.Equals(v, "modern", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(v, "legacy", StringComparison.OrdinalIgnoreCase)) return false;
            return null;
        }

        /// <summary>-contextmenu가 있는가(대소문자 무시) — 값을 받지 않는 켜기 인자. 메뉴를 띄우기만 하고 항목을 누르지 않는다.</summary>
        public static bool ContextMenu(string[] args) => HasSwitch(args, ContextMenuFlag);

        /// <summary>-vadmissing이 있는가(대소문자 무시) — 값을 받지 않는 켜기 인자. 카드의 보임만 바꾸고 파일·마이크·저장값은 그대로다.</summary>
        public static bool VadMissing(string[] args) => HasSwitch(args, VadMissingFlag);
```

넘친 글 항목(순수)과 글 쏟기:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTextDumpModel.cs` — «// "unclassified"에 "카드/행"을 적는다(검사기는 빈 글을»:

바꾸기 전:
```csharp
// "unclassified"에 "카드/행"을 적는다(검사기는 빈 글을 건너뛰고, 수집 실행은 그 칸으로 분류 누락을 센다). 서식 태그(<b>·<color>…)는 걷는다.
// 쓰는 곳: GUI/Localize/UiTextDump(실빌드 -uitextdump, 나)·Tests/EditMode/UiText(순수 모델 글 내보내기, 가).
```
바꾼 뒤:
```csharp
// "unclassified"에 "카드/행"을 적는다(검사기는 빈 글을 건너뛰고, 수집 실행은 그 칸으로 분류 누락을 센다). 서식 태그(<b>·<color>…)는 걷는다.
// 칸을 넘친 글(TMP 넘침·말줄임 — 캐릭터 앱 C7·C8: 한글 줄바꿈 규칙을 바꾼 전후의 잘림·넘침 비교)도 같은 꼴로 text를 비우고 "overflow"에 "경로 | 글"을 적는다.
// 쓰는 곳: GUI/Localize/UiTextDump(실빌드 -uitextdump, 나)·Tests/EditMode/UiText(순수 모델 글 내보내기, 가).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTextDumpModel.cs` — `Item` 근처:

바꾸기 전:
```csharp
            public readonly string Unclassified;

            /// <summary>필드를 그대로 채운다.</summary>
            public Item(string lang, string where, string text, string unclassified)
            {
                Lang = lang; Where = where; Text = text; Unclassified = unclassified;
            }
```
바꾼 뒤:
```csharp
            public readonly string Unclassified;
            /// <summary>칸을 넘친 글 "경로 | 글"(그 밖에는 null — 캐릭터 앱 C7·C8).</summary>
            public readonly string Overflow;

            /// <summary>필드를 그대로 채운다.</summary>
            public Item(string lang, string where, string text, string unclassified, string overflow = null)
            {
                Lang = lang; Where = where; Text = text; Unclassified = unclassified; Overflow = overflow;
            }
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

        /// <summary>
        /// 칸을 넘친 글을 넣는다(text "", overflow = "경로 | 글" — 글은 서식 태그를 걷고 줄바꿈을 '⏎'로). 같은 언어·자리·경로는 한 번만. 넣었으면 true.
        /// 실빌드 글 쏟기(GUI/Localize/UiTextDump)가 TMP의 넘침·말줄임 표시로 부른다 — 바꾸기 전후 쏟기를 견주어 새로 넘친 글을 찾는다(캐릭터 앱 C7·C8).
        /// </summary>
        public bool AddOverflow(string lang, string where, string path, string text)
        {
            if (string.IsNullOrEmpty(path)) return false;
            if (!_seen.Add("o|" + lang + "|" + where + "|" + path)) return false;
            _items.Add(new Item(lang ?? "", where ?? "", "", null, path + " | " + StripTags(text).Replace("\n", "⏎")));
            return true;
        }

        /// <summary>서식 태그(&lt;b&gt;·&lt;color=…&gt;·&lt;link&gt; 등)를 걷고 앞뒤 공백을 지운다. null이면 "".</summary>
        public static string StripTags(string text)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTextDumpModel.cs` — «AppendString(sb, it.Unclassified);»:

바꾸기 전:
```csharp
                    AppendString(sb, it.Unclassified);
                }
```
바꾼 뒤:
```csharp
                    AppendString(sb, it.Unclassified);
                }
                if (it.Overflow != null)
                {
                    sb.Append(", \"overflow\": ");
                    AppendString(sb, it.Overflow);
                }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Localize/UiTextDump.cs` — «// '▸ 자세히'·풍선 도움말) 아래 글은 모으지 않는다. 설정 페이지»:

바꾸기 전:
```csharp
// '▸ 자세히'·풍선 도움말) 아래 글은 모으지 않는다. 설정 페이지는 단계 표지가 없는 줄도 함께 적는다(SettingsViewFilter.UnclassifiedRows).
```
바꾼 뒤:
```csharp
// '▸ 자세히'·풍선 도움말) 아래 글은 모으지 않는다. 설정 페이지는 단계 표지가 없는 줄도 함께 적는다(SettingsViewFilter.UnclassifiedRows). 칸을 넘친 글(TMP 넘침·
// 말줄임)은 "overflow"로 함께 적는다(캐릭터 앱 C7·C8 — 한글 줄바꿈 규칙 전후·문구 전후 쏟기를 견주어 새로 잘리거나 넘친 글을 찾는다).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Localize/UiTextDump.cs` — «s_model.Add(lang, where, t.text);»:

바꾸기 전:
```csharp
                s_model.Add(lang, where, t.text);
            }
```
바꾼 뒤:
```csharp
                s_model.Add(lang, where, t.text);
                if (t.isTextOverflowing || t.isTextTruncated) s_model.AddOverflow(lang, where, PathOf(t.transform, root), t.text);
            }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Localize/UiTextDump.cs` — `PathOf` 근처:

바꾸기 전:
```csharp
                foreach (var option in dd.options) s_model.Add(lang, where, option.text);
            }
            Write();
        }

        /// <summary>단계 표지가 없는 설정 줄("페이지/카드/행")을 where에 적고 파일을 다시 쓴다 — 수집 실행이 분류 누락으로 센다.</summary>
```
바꾼 뒤:
```csharp
                foreach (var option in dd.options) s_model.Add(lang, where, option.text);
            }
            Write();
        }

        /// <summary>root 아래 경로("카드/행/글") — 넘친 글의 자리 표시.</summary>
        static string PathOf(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (var cur = t; cur != null && cur != root; cur = cur.parent) parts.Add(cur.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        /// <summary>단계 표지가 없는 설정 줄("페이지/카드/행")을 where에 적고 파일을 다시 쓴다 — 수집 실행이 분류 누락으로 센다.</summary>
```

떠 있는 메뉴 카드:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/ContextMenu.cs` — `IsOpen` 근처:

바꾸기 전:
```csharp
        /// <summary>메뉴 표시 중 여부 — 호출측 재진입 가드(우클릭 중복 오픈 방지)용.</summary>
        public static bool IsOpen => s_layer != null;

        /// <summary>
```
바꾼 뒤:
```csharp
        /// <summary>메뉴 표시 중 여부 — 호출측 재진입 가드(우클릭 중복 오픈 방지)용.</summary>
        public static bool IsOpen => s_layer != null;

        /// <summary>떠 있는 메뉴 카드(없으면 null) — 무인 촬영(-contextmenu, 캐릭터 앱 C7·C8)이 화면 사각형과 글을 남길 때 쓴다.</summary>
        public static RectTransform OpenCard => s_layer != null ? s_layer.transform.Find("Menu") as RectTransform : null;

        /// <summary>
```

`-hangulbreak`(씬을 읽기 전)·`-contextmenu`(걷기):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — «// 카드면) 하단 줄 상태를 남기고 접는다 — 아무것도 누르지 않는다(»:

바꾸기 전:
```csharp
// 카드면) 하단 줄 상태를 남기고 접는다 — 아무것도 누르지 않는다(이름은 Settings/UiDebugArgs.ConfirmPreviewNames). -settingstab도 항목마다 하단 줄 상태 한 줄을 더 남긴다.
// -uitextdump <파일>(스펙 2026-10-16 character-app-ui §10-1 나): 위 항목을 보여 줄 때마다 그 창의 보이는 글을 모아 파일에 다시 쓴다(GUI/Localize/UiTextDump —
```
바꾼 뒤:
```csharp
// 카드면) 하단 줄 상태를 남기고 접는다 — 아무것도 누르지 않는다(이름은 Settings/UiDebugArgs.ConfirmPreviewNames). -settingstab도 항목마다 하단 줄 상태 한 줄을 더 남긴다.
// -contextmenu [-contextmenudelay <초>] [-contextmenuhold <초>](캐릭터 앱 C7·C8): 캐릭터 우클릭 메뉴(트레이와 같은 표 — Layout/TrayMenuModel)를 캔버스 가운데에 띄워
// "[DebugArgs] -contextmenu shown rect=…"를 남기고 hold초(기본 3) 뒤 닫는다 — 아무것도 누르지 않는다(-uitextdump면 "contextmenu"로 글도).
// -hangulbreak legacy|modern(캐릭터 앱 C7·C8): 그 실행에서만 한글 줄바꿈 규칙을 바꾼다(TMP Settings 에셋은 그대로 — 같은 빌드로 옛·새 규칙 캡처를 견준다). 인자가 없어도
// 기동 때 지금 규칙을 "[DebugArgs] 한글 줄바꿈 규칙: modern|legacy"로 한 줄 남긴다(빌드에 에셋 값이 실렸는지 확인).
// -uitextdump <파일>(스펙 2026-10-16 character-app-ui §10-1 나): 위 항목을 보여 줄 때마다 그 창의 보이는 글을 모아 파일에 다시 쓴다(GUI/Localize/UiTextDump —
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — «/// <summary>UiRuntimeBootstrap의 진단 인자 부»:

바꾸기 전:
```csharp
    /// <summary>UiRuntimeBootstrap의 진단 인자 부분(partial) — -settingstab·-logwindow·-mappingwindow·-characteralert·-confirmpreview·-uitextdump.</summary>
```
바꾼 뒤:
```csharp
    /// <summary>UiRuntimeBootstrap의 진단 인자 부분(partial) — -settingstab·-logwindow·-mappingwindow·-characteralert·-confirmpreview·-contextmenu·-hangulbreak·-uitextdump.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — `ApplyHangulBreakArg` 근처:

바꾸기 전:
```csharp
            Debug.Log($"[DebugArgs] -characteralert+details shown rect={ScreenRectOf(panel)}");
        }
```
바꾼 뒤:
```csharp
            Debug.Log($"[DebugArgs] -characteralert+details shown rect={ScreenRectOf(panel)}");
        }

        /// <summary>
        /// -hangulbreak legacy|modern — 씬을 읽기 전에(TMP 글이 처음 줄을 나누기 전) 그 실행의 한글 줄바꿈 규칙을 정한다(저장하지 않는다 — TMP Settings 에셋은 그대로).
        /// 인자가 없어도 지금 규칙을 한 줄 남긴다 — 실빌드에 에셋 값(캐릭터 앱 C7·C8 Task 1 — 현대 규칙)이 실렸는지 로그로 확인한다.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplyHangulBreakArg()
        {
            var modern = UiDebugArgs.ModernHangulBreak(Environment.GetCommandLineArgs());
            if (modern.HasValue) TMPro.TMP_Settings.useModernHangulLineBreakingRules = modern.Value;
            Debug.Log("[DebugArgs] 한글 줄바꿈 규칙: " + (TMPro.TMP_Settings.useModernHangulLineBreakingRules ? "modern" : "legacy")
                      + (modern.HasValue ? " (-hangulbreak)" : " (TMP Settings)"));
        }

        /// <summary>
        /// 명령행에 -contextmenu가 있으면 지연(-contextmenudelay, 기본 8초) 뒤 캐릭터 우클릭 메뉴(트레이와 같은 표)를 캔버스 가운데에 띄워 화면 사각형을 남기고(-uitextdump면
        /// "contextmenu"로 글도) hold초(-contextmenuhold, 기본 3초) 뒤 닫는다 — 아무것도 누르지 않는다(캐릭터 앱 C7·C8, 스펙 §10-5 — 우클릭 메뉴는 Unity 화면이라 찍을 수 있다).
        /// </summary>
        static void InstallDebugContextMenu(GameManager gm, InstallContext ctx)
        {
            var args = Environment.GetCommandLineArgs();
            if (!UiDebugArgs.ContextMenu(args)) return;
            if (gm == null || ctx.CanvasRect == null || ctx.TrayActions == null)
            { Debug.LogWarning("[DebugArgs] -contextmenu — 캔버스 또는 트레이 동작 없음"); return; }
            gm.StartCoroutine(ShowContextMenu(ctx, ArgFloat(args, "-contextmenudelay", 8f), ArgFloat(args, "-contextmenuhold", 3f)));
        }

        /// <summary>delay초 뒤 메뉴를 띄우고 1초 뒤 사각형·글을 남긴 다음 hold초 뒤 닫는다.</summary>
        static IEnumerator ShowContextMenu(InstallContext ctx, float delay, float hold)
        {
            yield return new WaitForSecondsRealtime(delay);
            var center = ctx.CanvasRect.rect.size * 0.5f;   // 메뉴 자리 = 캔버스 왼쪽 아래 기준 좌표(우클릭 메뉴와 같은 기준) — 가운데
            OpenMascotAI.GUI.Widgets.ContextMenu.Show(ctx.CanvasRect, center,
                OpenMascotAI.Layout.ContextMenuModel.FromTray(OpenMascotAI.Layout.TrayMenuModel.Build(ctx.TrayActions)), FindFontIn(ctx.CanvasRect));
            yield return new WaitForSecondsRealtime(1f);
            var card = OpenMascotAI.GUI.Widgets.ContextMenu.OpenCard;
            if (card == null) { Debug.LogWarning("[DebugArgs] -contextmenu — 메뉴가 뜨지 않았다"); yield break; }
            Debug.Log($"[DebugArgs] -contextmenu shown rect={ScreenRectOf(card)}");
            Localize.UiTextDump.Collect("contextmenu", card);   // -uitextdump가 있을 때만
            yield return new WaitForSecondsRealtime(hold);
            OpenMascotAI.GUI.Widgets.ContextMenu.Close();
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — «InstallDebugConfirmPreview(gm, ctx);   /»:

바꾸기 전:
```csharp
            InstallDebugConfirmPreview(gm, ctx);   // -confirmpreview — 확인 카드를 하나씩 펼쳐 무인 촬영·글 쏟기(아무것도 누르지 않는다, 인자 없으면 무동작, 캐릭터 앱 C5·C6)
            // 시작 화면 [서버 주소 바꾸기]·[접속 코드 넣기](스펙 2026-10-16 character-app-ui §8-5) — 넘겨받은 칸이 있으면 잠시 뒤 설정 창 '서버 연결' 탭의 그 칸을 연다
```
바꾼 뒤:
```csharp
            InstallDebugConfirmPreview(gm, ctx);   // -confirmpreview — 확인 카드를 하나씩 펼쳐 무인 촬영·글 쏟기(아무것도 누르지 않는다, 인자 없으면 무동작, 캐릭터 앱 C5·C6)
            InstallDebugContextMenu(gm, ctx);   // -contextmenu — 캐릭터 우클릭 메뉴를 띄워 무인 촬영·글 쏟기(누르지 않는다, 인자 없으면 무동작, 캐릭터 앱 C7·C8)
            // 시작 화면 [서버 주소 바꾸기]·[접속 코드 넣기](스펙 2026-10-16 character-app-ui §8-5) — 넘겨받은 칸이 있으면 잠시 뒤 설정 창 '서버 연결' 탭의 그 칸을 연다
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.UiDebugArgsTests|OpenMascotAI.Layout.Tests.UiTextDumpModelTests", "-testResults", "$Proj\Logs\c7c8_t7.xml", "-logFile", "$Proj\Logs\c7c8_t7.log")
Read-TestRun "$Proj\Logs\c7c8_t7.xml"
Show-CompileErrors "$Proj\Logs\c7c8_t7.log"
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `total=23 passed=23 failed=0`(UiDebugArgs 18 + UiTextDumpModel 5), `error CS` 없음; `client: +0 −0 → 1048개`(검사 인자의 로그·글은 번역 표 밖 — `Debug.Log` 안·인자 이름), `web: +0 −0`, `OK`, `위반 19건 · 기준치 14건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`(그대로).

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTextDumpModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Localize/UiTextDump.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/ContextMenu.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/UiTextDumpModelTests.cs
git status --short
git commit -m "feat(client): 검사 인자 -hangulbreak legacy|modern(씬을 읽기 전에 그 실행의 한글 줄바꿈 규칙 — 같은 빌드로 옛·새 규칙 캡처를 견준다, 기동 때 지금 규칙 한 줄)·-contextmenu(캐릭터 우클릭 메뉴를 띄워 찍고 닫기 — 누르지 않는다, ContextMenu.OpenCard), 글 쏟기가 칸을 넘치거나 말줄임으로 잘린 글을 'overflow'로 함께 적는다(UiTextDumpModel.AddOverflow) — 캐릭터 앱 C7·C8

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---

### Task 8: 전체 확인 — EditMode 전체(순수 글 내보내기 포함)·게이트·Win64 빌드·실빌드(모든 화면 한국어 새 규칙 ↔ 옛 규칙 대조, 손댄 화면 영어, 우클릭 메뉴)

**Files:** (코드 변경 없음 — 실패가 나오면 고친 커밋을 그 Task의 꼴로 더하고 이 Task를 다시 돈다. 한글 줄바꿈 때문에 새로 잘리거나 넘친 글은 Step 6의 규칙대로 Task 1의 방법으로 고친다. 결과 파일·캡처는 스크래치에만)

- [ ] **Step 1: EditMode 전체(스크래치 사본) — 순수 글 내보내기(트레이·우클릭 메뉴 이름 — 스펙 §10-1 가)를 함께 쏟는다**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
$env:OMA_UITEXT_DIR = "<스크래치>\c7c8out\pure"
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c7c8_full.xml", "-logFile", "$Proj\Logs\c7c8_full.log")
Remove-Item Env:OMA_UITEXT_DIR
Read-TestRun "$Proj\Logs\c7c8_full.xml"
Show-CompileErrors "$Proj\Logs\c7c8_full.log"
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
& $PY "<스크래치>\c7c8check.py" $R "<스크래치>\c7c8out\pure\pure.json" --zero tray --where-has "tray=대화 기록" "tray=목소리 끄기" "tray=먼저 말 걸기 30분 쉬기" "tray=먼저 말 걸기 1시간 쉬기 (12분 남음)" "tray=캐릭터 보이기" "tray=잠금·비밀번호" "tray=설정 초기화…" "tray=앱 다시 시작" "tray=Chat history" "tray=Mute voice" "tray=Pause talking first for 30 min" "tray=Pause talking first for 1 hour (12 min left)" "tray=Show character" "tray=Lock & password" "tray=Reset settings…" "tray=Restart app" "status=목소리: 꺼짐" --where-lacks "tray=조용" "tray=마스코트" "tray=비밀번호 관리" "tray=로그" "tray=재시작" "tray=Quiet" "tray=Show mascot" "tray=Manage password"
```

Expected: `total=B+45`(Task 0 +4·Task 1 +8·Task 2 +2·Task 3 +9·Task 4 +6·Task 5 +12·Task 6 +1·Task 7 +3 — C5·C6 끝이 3587이면 3632), `failed=1`(준비와 같은 `OrtUnityEnvTest.GetOrtLibPathExists`만), `error CS` 없음; c7c8check 종료 코드 0 — 순수 글 내보내기(`[UiTextDump] pure N → …\pure.json`이 로그에 있다)의 **`tray` 금지어 0건**, 트레이·우클릭 새 이름이 한국어·영어로 있고(남은 시간 꼴 포함) 옛 이름이 없으며, 상태등 목소리 줄이 새 글이다(계획을 검증할 때: `total=3632 passed=3629 failed=1 skipped=2`, 3분; `항목 575개 · 글 566종 · 표지 없는 줄 0개`, 금지어 8건은 모두 `chat` — 대화 실패 안내, C9 몫 — 이고 `tray`는 0, 넘친 글 0). (Windows 트레이 메뉴는 이 표에서 나오므로 이 글 검사로 대신한다 — 스펙 §10-5; 우클릭 메뉴는 Step 5가 찍는다.)

- [ ] **Step 2: 스크립트 게이트·번역 표·관리 패널 테스트, 씬·프리팹·관리 패널의 바뀐 파일**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py missing web
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
git diff --stat <시작 커밋> -- OpenMascotAI_Client/Assets/Scenes OpenMascotAI_Client/Assets/Prefabs "OpenMascotAI_Client/Assets/TextMesh Pro"
git diff --name-only <시작 커밋> -- OpenMascotAI_Server
```

Expected: `P passed, S skipped`(준비와 같다 — 검증 때 `277 passed, 3 skipped`); `[]`; `[]`; `OK`(번역 표 1048개·관리 패널 1702개 — `pending 0개 · keep 71개`); `위반 19건 · 기준치 14건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`; 관리 패널 정적 테스트 준비와 같은 수 모두 통과; 씬·프리팹·TMP 설정 줄은 세 파일만 찍는다 — `MainScene.unity`(Task 1·4 베이크), `Prefabs/UiObject/PartGroupRow.prefab`(Task 4 베이크), `TextMesh Pro/Resources/TMP Settings.asset`(Task 1 한 줄); 관리 패널 줄은 Task 2의 세 파일만 — `OpenMascotAI_Server/Ui/web/js/client_screens.js`·`OpenMascotAI_Server/Ui/web/js/tabs/memory.js`·`OpenMascotAI_Server/tests/manager/test_web_ui_static.py`(`<시작 커밋>`은 준비 Step 5의 마지막 줄에 적은 커밋 — 이 계획의 첫 커밋 바로 앞).

- [ ] **Step 3: Win64 빌드(끝 상태)**

```powershell
. "<스크래치>\c7c8unity\c7c8unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$Tmp\omac8b", "-logFile", "$Proj\Logs\c7c8_build.log") -TimeoutMin 60
Select-String -Path "$Proj\Logs\c7c8_build.log" -Pattern "\[PlayerBuild\]"
Show-CompileErrors "$Proj\Logs\c7c8_build.log"
Select-String -Path "<스크래치>\c7c8build\OpenMascotAI_Data\boot.config" -Pattern "^force-d3d11-bitblt-model" | ForEach-Object { $_.Line }
```

Expected: `[PlayerBuild] Succeeded errors=0 …`(검증 때 warnings 2, 1~2분), `error CS` 없음, `force-d3d11-bitblt-model=` 줄(없으면 실빌드를 띄우지 말고 머리글의 'PC가 멈췄으면' 순서대로 — 준비 Step 6과 같다).

- [ ] **Step 4: 실빌드 준비 — 확인, 변수**

준비 Step 7의 확인 ①·②를 다시 본다(사용자 앱이 꺼져 있다, 스크래치 포트가 비었다, 다른 Unity·앱이 돌지 않는다). 매 실행 투명 창 검사가 돈다. 도움말 탭은 `-guidebuiltin`으로 원격 문서를 받지 않는다. 이 Task의 실행은 `--shots`로 '후' 캡처를 함께 남긴다(Task 9가 본다). 한국어 실행은 **두 번씩** — 현대 규칙(빌드 그대로 — TMP 설정 에셋)과 옛 규칙(`-hangulbreak legacy` — 같은 빌드, 그 실행에서만)으로 — 찍고 쏟아, 글 쏟기의 넘친 글로 **새 규칙에서만 넘친 글**을 센다(`--overflow-new`). 확인 창 미리보기(`-confirmpreview`)는 고급 보기로 돈다(서버 다시 시작·자비스 허용 카드는 고급에만 있다).

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $B = "<스크래치>\c7c8build"; $O = "<스크래치>\c7c8out"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$PP = @("-panelports", "47990-47993", "-guidebuiltin")
$A = "$O\after"
$TALL = 'windows=[{\"id\":\"Win_Setting\",\"hasSize\":true,\"w\":920,\"h\":2000},{\"id\":\"Win_Log\",\"hasSize\":true,\"w\":820,\"h\":2000},{\"id\":\"Win_CharMap\",\"hasSize\":true,\"w\":760,\"h\":2000}]'
$TS = @("-settingstab", "Live2D,Live2Db,Graphic,Jarvis,Jarvisb,Voice,Voiceb,Server,Etc,Etcm,Etcb,Lock,Update,Guide,Guidem,Guideb,About", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$TSA = @("-settingstab", "Live2D,Live2Db,Graphic,Graphicb,Jarvis,Jarvism,Jarvisb,Voice,Voiceb,Server,Serverb,Etc,Etcm,Etcb,Lock,Update,Guide,About,Debug,Debugb", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$LW = @("-logwindow", "-logwindowdelay", "10", "-logwindowsettle", "4")
$MW = @("-mappingwindow", "-mappingwindowdelay", "10", "-mappingwindowsettle", "4")
$CP = @("-confirmpreview", "reset,lock,reboot,voice,jarvis,language,mapdelete,mapgroup,logfail,resetclose", "-confirmpreviewdelay", "10", "-confirmpreviewstep", "3")
$I2 = @("[DebugArgs] -confirmpreview resetclose 펼침 — 카드 펼침 · 창 열림 · 하단 줄 버튼 숨김", "[DebugArgs] -confirmpreview resetclose Esc 뒤 — 카드 접힘 · 창 열림 · 하단 줄 버튼 보임 · [확인] 누를 수 있음", "[DebugArgs] -confirmpreview resetclose ✕ 뒤 — 카드 펼침 · 창 닫힘 · 하단 줄 버튼 숨김", "[DebugArgs] -confirmpreview resetclose 다시 연 뒤 — 카드 접힘 · 창 열림 · 하단 줄 버튼 보임 · [확인] 누를 수 있음")
$AL = @("-characteralert", "-characteralertdelay", "10")
$CM = @("-contextmenu", "-contextmenudelay", "10", "-contextmenuhold", "3")
$LEG = @("-hangulbreak", "legacy")
$OK = @("[DebugArgs] 한글 줄바꿈 규칙: modern (TMP Settings)", "[UiBootstrap] 글 높이 맞춤 8/8곳", "[SettingsLayout] 설정 카드 순서 — 스펙과 일치", "[SettingsLayout] 단계 표 대상 — 씬과 일치", "[SettingsLayout] 탭 별칭·페이지 단계·하단 줄 숨김 탭 — 탭과 일치", "[SettingsView] '바로 저장' 표시 풍선 6곳", "[UiBootstrap] 팝업 머리 ✕ 여백 10곳", "[UiBootstrap] 자비스 배선 완료 — 호스트 설치 + 설정 탭 조립")
$OKL = @("[DebugArgs] 한글 줄바꿈 규칙: legacy (-hangulbreak)", "[UiBootstrap] 글 높이 맞춤 8/8곳")
$BAD = @("단계 표지가 없는 설정 줄", "단계 표에 없는 코드 줄 Id", "탭 표가 지금 탭과 다름", "설정 카드 순서가 스펙(SettingsLayoutSpec)과 다름", "단계 표(SettingLevels)에 있는데 씬에 없는 줄", "위젯 결손", "카드 구성 결손", "페이지 구성 결손", "[CharacterMapping]", "'바로 저장' 배지 원본", "글 높이 맞춤 — 글 없음", "[DebugTab] '캐릭터' 카드 진단 줄 생략", "-contextmenu —", "-mappingwindow —", "-confirmpreview — 설정 컨트롤러", "확인 카드 없음", "표정·모션 창 없음", "대화 기록 창 없음", "건너뜀")
```

`$OK`의 "글 높이 맞춤 8/8곳"은 Task 1의 표 `FitTexts` 여덟이 씬에서 모두 찾아졌다는 줄이다(옛 규칙 실행에도 같다 — 글 높이 맞춤은 규칙과 상관없이 돈다). "'바로 저장' 표시 풍선 6곳"은 설정 창의 배지(씬 다섯 + 자비스 줄 — C5·C6)이고, 표정·모션 창 제목 줄 배지의 풍선은 `AddToTitle`이 따로 단다(이 수에 들지 않는다).

- [ ] **Step 5: 실빌드 — 한국어 모든 화면(새 규칙), 금지어·새 글·옛 글**

```powershell
& $PY "<스크래치>\c7c8run.py" $B $A s_ko --set $TALL --shots --expect 18 --seconds 240 --log-has @OK --log-lacks @BAD -- -uitextdump "$A\s_ko.json" @PP @TS
& $PY "<스크래치>\c7c8check.py" $R "$A\s_ko.json" --zero settings/ --no-overflow-path DndHint HotkeyHint --where-has "settings/Etc=트레이의 '먼저 말 걸기 30분·1시간 쉬기'로 잠깐 쉴 수도 있어요." "settings/Guide=· 먼저 말 걸기 30분 쉬기 / 먼저 말 걸기 1시간 쉬기" "settings/Guide=· 잠금·비밀번호 / 업데이트 / 정보 / 설정 초기화…" "settings/Guide=설정·대화 기록을 비롯한" --where-lacks "settings/Etc=30분 조용히" "settings/Guide=조용한 모드" "settings/Guide=마스코트 표시" "settings/Guide=비밀번호 관리"
& $PY "<스크래치>\c7c8run.py" $B $A sa_ko --set $TALL --shots --expect 21 --seconds 260 --log-has @OK --log-lacks @BAD -- -uiview advanced -uitextdump "$A\sa_ko.json" @PP @TSA
& $PY "<스크래치>\c7c8check.py" $R "$A\sa_ko.json" --no-overflow-path NotiHint EmotionImageHint AnisotropicFiltering --where-has "settings/Jarvis=아직 없어요" "settings/Graphic=비스듬한 면 선명하게 (이방성 필터링)" --where-lacks-exact "settings/Jarvis=—"
& $PY "<스크래치>\c7c8run.py" $B $A l_ko --set $TALL --shots --expect 2 --seconds 120 --log-has @OK --log-lacks @BAD -- -uitextdump "$A\l_ko.json" @PP @LW
& $PY "<스크래치>\c7c8check.py" $R "$A\l_ko.json" --zero log --where-has "log=대화 기록"
& $PY "<스크래치>\c7c8run.py" $B $A m_ko --set $TALL --shots --expect 2 --seconds 120 --log-has @OK --log-lacks @BAD -- -uitextdump "$A\m_ko.json" @PP @MW
& $PY "<스크래치>\c7c8check.py" $R "$A\m_ko.json" --zero mapping --no-overflow-path PresetHint EmptyHint SaveNote StatusLine ActionsHint --where-has "mapping=표정·모션 설정" "mapping=바로 저장" "mapping=바꾸면 바로 저장돼요. 연결을 처음부터 다시 하려면 [폴더 파일로 다시 배정]을 쓰세요." "mapping=감정별 표정" "mapping=생각 중" "mapping=모션 한 번에 고르기" "mapping=캐릭터 모션 먼저" "mapping=켜진 모션만 나와요." "mapping=폴더 파일로 다시 배정" "mapping=목록 새로고침" --where-lacks "mapping=부위별 터치 반응" "mapping=개발자 도구" "mapping=표정 슬롯" "mapping=파츠" "mapping=매핑" "mapping=[내장]" "mapping=[캐릭터]" "mapping=.json" "mapping=니다"
& $PY "<스크래치>\c7c8run.py" $B $A ma_ko --set $TALL --shots --expect 2 --seconds 120 --log-has @OK --log-lacks @BAD -- -uiview advanced -uitextdump "$A\ma_ko.json" @PP @MW
& $PY "<스크래치>\c7c8check.py" $R "$A\ma_ko.json" --no-overflow mapping --where-has "mapping=부위별 터치 반응" "mapping=부위 추가" "mapping=진단" "mapping='개발자 도구' 탭의 '캐릭터' 카드" --where-lacks "mapping=파츠" "mapping=매핑" "mapping=니다"
& $PY "<스크래치>\c7c8run.py" $B $A c_ko --shots --expect 12 --seconds 240 --log-has @OK @I2 --log-lacks @BAD -- -uiview advanced -uitextdump "$A\c_ko.json" @PP @CP
& $PY "<스크래치>\c7c8check.py" $R "$A\c_ko.json" --zero confirm/ --where confirm/reset confirm/lock confirm/reboot confirm/voice confirm/jarvis confirm/language confirm/mapdelete confirm/mapgroup confirm/logfail --where-has "confirm/mapdelete=자동으로 만든 표정·모션 파일" "confirm/mapgroup=부위를 지울까요?"
& $PY "<스크래치>\c7c8run.py" $B $A al_ko --shots --expect 3 --seconds 150 --log-has @OK --log-lacks @BAD -- -uitextdump "$A\al_ko.json" @PP @AL
& $PY "<스크래치>\c7c8check.py" $R "$A\al_ko.json" --zero alert/
& $PY "<스크래치>\c7c8run.py" $B $A cm_ko --shots --expect 2 --seconds 120 --log-has @OK "[DebugArgs] -contextmenu shown rect=" --log-lacks @BAD -- -uitextdump "$A\cm_ko.json" @PP @CM
& $PY "<스크래치>\c7c8check.py" $R "$A\cm_ko.json" --zero contextmenu --where-has "contextmenu=설정" "contextmenu=대화 기록" "contextmenu=도움말" "contextmenu=목소리 끄기" "contextmenu=먼저 말 걸기 30분 쉬기" "contextmenu=먼저 말 걸기 1시간 쉬기" "contextmenu=캐릭터 보이기" "contextmenu=잠금·비밀번호" "contextmenu=설정 초기화…" "contextmenu=앱 다시 시작" "contextmenu=종료" --where-lacks "contextmenu=조용" "contextmenu=마스코트" "contextmenu=비밀번호 관리" "contextmenu=로그" "contextmenu=재시작"
```

Expected: 모든 실행의 `투명 창 검사` `통과`, `Exception 줄 0개`, 종료 코드 0, `shown` 수는 `--expect`대로(시작 화면 1 + 설정 창 17·고급 20·대화 기록 창 1·표정·모션 창 1·확인 카드 아홉과 닫기 확인 둘·알림 둘·우클릭 메뉴 1), 로그에 `$OK` 줄이 있고 `$BAD` 줄이 없다; **닫기 확인(`$I2` — C5·C6 검토 후속 I2, `c_ko`)**: 펼친 '설정 초기화' 카드는 첫 Esc에 접히고 창은 남으며 하단 줄이 보인다, 다시 펼친 채 ✕로 닫으면 카드는 펼친 채 남지만(✕는 지금처럼) 다시 열면 접혀 있고 하단 줄이 보인다(그림 `c_ko_11_confirmpreview_resetclose-esc.png`·`c_ko_12_confirmpreview_resetclose-reopen.png` — 일반 탭 맨 아래 '설정 초기화' 카드 아래에 펼친 확인 카드가 없고 하단 [확인]·[취소]가 보인다); c7c8check 모두 종료 코드 0 — **설정 창 기본 보기 열 탭(`settings/` — 하단 줄·탭 목록·제목줄 `settings/chrome` 포함)·대화 기록 창·표정·모션 창 기본 보기·확인 카드 아홉·실패 알림·우클릭 메뉴의 금지어 0건**; 이방성 줄 이름은 띄어 쓴 새 글(그래픽 탭 '세부' 카드·일반 탭 알림 거르기 안내·캐릭터 탭 감정 이미지 카드는 고급 보기 줄이라 `sa_ko`가 본다 — 기본 보기 글 쏟기에는 없다), 높이를 맞춘 안내 여덟(일반 탭 셋·감정 이미지·표정·모션 창 넷)·이방성 줄·표정·모션 창의 새 줄(맨 위 한 줄·상태 줄·버튼 위 안내)은 넘치거나 잘린 글이 아니다(`--no-overflow-path` — 단축키 안내는 '전'에 한국어도 첫 줄 끝에서 잘렸다), 일반 탭 방해 금지 안내는 새 트레이 이름, 도움말 요약본 트레이 절은 새 이름·옛 이름 없음; 자비스 고급 '기록'의 빈 실행 기록은 "아직 없어요"(확인용 사본에는 실행 기록이 없다 — "아직 없어요"는 빈 허용 목록도 쓰므로 `--where-has`만으로는 '전'에서도 통과한다; 옛 표시 "—"가 자비스 탭에 글 통째로 없는지 `--where-lacks-exact`로 본다 — '전' `ba_ko`에는 있다. '기록' 카드는 가운데·맨 아래 그림 사이라 그림에는 안 나온다); 표정·모션 창 기본 보기에 제목·'바로 저장'·맨 위 한 줄·새 카드 머리·버튼이 있고 고급 카드(부위·진단)와 옛 글·파일 확장자·합니다체가 없다, 고급 보기에 부위 카드·[부위 추가]·진단 카드(개발자 도구를 가리키는 줄)가 있고 창 어디에도 넘친 글이 없다(`--no-overflow mapping` — 부위 줄 버튼 폭, Task 6 Step 2); 확인 카드 아홉 자리 모두와 표정·모션 창 확인 둘의 새 글; 우클릭 메뉴(트레이와 같은 표)에 새 이름 열하나(22항목 가운데 이름이 바뀌었거나 묶음의 앞뒤 — 나머지는 그림으로)와 옛 이름 없음. 표정·모션 창의 표시 이름(줄·고르기 목록)은 확인용 빌드의 캐릭터 파일에 따라 다르다 — 파일에서 온 이름은 사용자 데이터 표지라 글 쏟기에 들지 않고(이름표의 자동 생성 이름은 든다 — 그 캐릭터에 만든 파일이 있을 때만), 그림(Task 9)으로 본다. 고급 보기의 금지어(기술 이름 — 검사 대상이 아니다, 스펙 §5-1)는 수만 보고에 적는다(검증 때 `sa_ko` 121 — 개발자 도구 116·그래픽 5, '전' `ba_ko`와 같은 자리·같은 수). `sa_ko`의 넘친 글 넷은 자비스 고급 '도구 허용'의 긴 줄 말줄임이다(이 계획이 손대지 않은 글 — Step 6의 옛 규칙에서도 같은 넷, C9). 검증 때 투명 창 검사의 거의 검은 비율은 띄우기 전 0.417 → 메인 화면 0.199~0.474(기준 +0.25)였다.

- [ ] **Step 6: 실빌드 — 한국어 옛 규칙(같은 빌드, `-hangulbreak legacy`)과 넘친 글 대조**

같은 화면을 옛 규칙으로 쏟고 찍어, 새 규칙에서만 넘친 글(칸을 넘거나 말줄임으로 잘린 TMP — Task 7)을 센다:

```powershell
& $PY "<스크래치>\c7c8run.py" $B $A s_ko_leg --set $TALL --shots --expect 18 --seconds 240 --log-has @OKL --log-lacks @BAD -- -uitextdump "$A\s_ko_leg.json" @PP @TS @LEG
& $PY "<스크래치>\c7c8run.py" $B $A sa_ko_leg --set $TALL --shots --expect 21 --seconds 260 --log-has @OKL --log-lacks @BAD -- -uiview advanced -uitextdump "$A\sa_ko_leg.json" @PP @TSA @LEG
& $PY "<스크래치>\c7c8run.py" $B $A l_ko_leg --set $TALL --shots --expect 2 --seconds 120 --log-has @OKL --log-lacks @BAD -- -uitextdump "$A\l_ko_leg.json" @PP @LW @LEG
& $PY "<스크래치>\c7c8run.py" $B $A m_ko_leg --set $TALL --shots --expect 2 --seconds 120 --log-has @OKL --log-lacks @BAD -- -uitextdump "$A\m_ko_leg.json" @PP @MW @LEG
& $PY "<스크래치>\c7c8run.py" $B $A ma_ko_leg --set $TALL --shots --expect 2 --seconds 120 --log-has @OKL --log-lacks @BAD -- -uiview advanced -uitextdump "$A\ma_ko_leg.json" @PP @MW @LEG
& $PY "<스크래치>\c7c8run.py" $B $A c_ko_leg --shots --expect 12 --seconds 240 --log-has @OKL --log-lacks @BAD -- -uiview advanced -uitextdump "$A\c_ko_leg.json" @PP @CP @LEG
& $PY "<스크래치>\c7c8run.py" $B $A al_ko_leg --shots --expect 3 --seconds 150 --log-has @OKL --log-lacks @BAD -- -uitextdump "$A\al_ko_leg.json" @PP @AL @LEG
foreach ($n in "s_ko", "sa_ko", "l_ko", "m_ko", "ma_ko", "c_ko", "al_ko") { "== $n"; & $PY "<스크래치>\c7c8check.py" $R "$A\$n.json" --overflow-new "$A\${n}_leg.json" }
```

Expected: 일곱 실행 모두 `투명 창 검사` `통과`·`Exception 줄 0개`·종료 코드 0, 로그에 "한글 줄바꿈 규칙: legacy (-hangulbreak)"; 마지막 대조 일곱 모두 종료 코드 0 — **`이 파일에만 넘친 글 0개`**(새 규칙 때문에 새로 넘치거나 잘린 글이 없다 — 검증 때 일곱 모두 `이 파일에만 넘친 글 0개 · 다른 파일에만 0개`). 대조가 넘친 글을 찾으면(`새로 넘침 ko <자리> <경로> — <글>`):
1. 그림 `…_ko_NN_….png`(새 규칙)과 `…_ko_leg_NN_….png`(옛 규칙)를 열어 그 글이 정말 잘리거나 칸 밖으로 나가 다른 글에 겹치는지 본다(넘침 표시는 칸 밖으로 나간 줄을 모두 센다 — 눈에 띄지 않는 한 픽셀 넘침도 든다; 그때는 그 경로를 보고에 적고 넘어간다).
2. 정말 보기에 깨졌으면 Task 1의 방법으로 고친다 — (가) 띄어쓰기 없는 긴 덩어리가 원인이면 그 글을 띄어 쓴다(씬 글이면 글자 표 `SceneTexts` → 베이크, 코드 글이면 그 상수와 번역 표 `sync`·`fill`); (나) 높이가 고정된 칸이면 그 글의 경로를 `SettingsLayoutSpec.FitTexts`에 더한다(런타임 — `HangulLineBreakTests.FitTexts_AreTheEightHintTexts`의 수도 함께); (다) 폭이 좁은 이름 칸이면 `LabelWidths`(베이크 — C4cd의 '마이크·리얼톡을 지난번 상태로 켜기'와 같은 꼴). 씬을 손으로 고치지 않는다. 고친 것은 커밋 하나(`fix(client): 한글 줄바꿈 현대 규칙에서 잘린 …` — 캐릭터 앱 C7·C8 Task 1 후속)로 하고 Step 1부터 이 Task를 다시 돈다.
3. 고칠 곳이 계속 늘거나(예: 다섯 곳이 넘는다), 고치면 다른 화면이 깨지거나, 영어 화면까지 흔들리면 **억지로 하지 말고 멈추고 보고한다** — 새 규칙이 득보다 실이 크다는 판단은 사용자가 한다(사용자 결정: "If the change turns out to cause more harm than good, stop and report instead of forcing it.").

'풀린 넘침'(`넘침 풀림 …` — 옛 규칙에서만 넘친 글)은 새 규칙이 고친 것이다 — 수를 보고에 적는다.

- [ ] **Step 7: 실빌드 — 영어(손댄 화면 — 설정 창 기본·고급, 대화 기록 창, 표정·모션 창 기본·고급, 확인 카드, 실패 알림, 우클릭 메뉴)**

```powershell
& $PY "<스크래치>\c7c8run.py" $B $A s_en --set $TALL --shots --expect 18 --seconds 240 --log-has @OK --log-lacks @BAD -- -uilang en -uitextdump "$A\s_en.json" @PP @TS
& $PY "<스크래치>\c7c8check.py" $R "$A\s_en.json" --zero settings/ --no-overflow-path DndHint HotkeyHint --where-has "settings/Etc=You can also pause briefly with 'Pause talking first for 30 min / 1 hour' in the tray."
& $PY "<스크래치>\c7c8run.py" $B $A sa_en --set $TALL --shots --expect 21 --seconds 260 --log-has @OK --log-lacks @BAD -- -uiview advanced -uilang en -uitextdump "$A\sa_en.json" @PP @TSA
& $PY "<스크래치>\c7c8check.py" $R "$A\sa_en.json" --no-overflow-path NotiHint EmotionImageHint AnisotropicFiltering --where-has "settings/Jarvis=None yet" "settings/Graphic=Anisotropic filtering" --where-lacks-exact "settings/Jarvis=—"
& $PY "<스크래치>\c7c8run.py" $B $A l_en --set $TALL --shots --expect 2 --seconds 120 --log-has @OK --log-lacks @BAD -- -uilang en -uitextdump "$A\l_en.json" @PP @LW
& $PY "<스크래치>\c7c8check.py" $R "$A\l_en.json" --zero log --where-has "log=Chat history"
& $PY "<스크래치>\c7c8run.py" $B $A m_en --set $TALL --shots --expect 2 --seconds 120 --log-has @OK --log-lacks @BAD -- -uilang en -uitextdump "$A\m_en.json" @PP @MW
& $PY "<스크래치>\c7c8check.py" $R "$A\m_en.json" --zero mapping --no-overflow-path PresetHint EmptyHint SaveNote StatusLine ActionsHint --where-has "mapping=Expressions & motions" "mapping=Saves instantly" "mapping=Changes save instantly." "mapping=Expressions by emotion" "mapping=Thinking" "mapping=Set all motions at once" "mapping=Character motions first" "mapping=Reassign from folder files" --where-lacks "mapping=Touch reactions by part" "mapping=Expression slots" "mapping=Part groups"
& $PY "<스크래치>\c7c8run.py" $B $A ma_en --set $TALL --shots --expect 2 --seconds 120 --log-has @OK --log-lacks @BAD -- -uiview advanced -uilang en -uitextdump "$A\ma_en.json" @PP @MW
& $PY "<스크래치>\c7c8check.py" $R "$A\ma_en.json" --no-overflow mapping --where-has "mapping=Touch reactions by part" "mapping=Add part" "mapping='Developer tools' tab"
& $PY "<스크래치>\c7c8run.py" $B $A c_en --shots --expect 12 --seconds 240 --log-has @OK @I2 --log-lacks @BAD -- -uiview advanced -uilang en -uitextdump "$A\c_en.json" @PP @CP
& $PY "<스크래치>\c7c8check.py" $R "$A\c_en.json" --zero confirm/
& $PY "<스크래치>\c7c8run.py" $B $A al_en --shots --expect 3 --seconds 150 --log-has @OK --log-lacks @BAD -- -uilang en -uitextdump "$A\al_en.json" @PP @AL
& $PY "<스크래치>\c7c8check.py" $R "$A\al_en.json" --zero alert/
& $PY "<스크래치>\c7c8run.py" $B $A cm_en --shots --expect 2 --seconds 120 --log-has @OK --log-lacks @BAD -- -uilang en -uitextdump "$A\cm_en.json" @PP @CM
& $PY "<스크래치>\c7c8check.py" $R "$A\cm_en.json" --zero contextmenu --where-has "contextmenu=Chat history" "contextmenu=Mute voice" "contextmenu=Pause talking first for 30 min" "contextmenu=Pause talking first for 1 hour" "contextmenu=Show character" "contextmenu=Lock & password" "contextmenu=Reset settings…" "contextmenu=Restart app" --where-lacks "contextmenu=Quiet" "contextmenu=Show mascot" "contextmenu=Manage password" "contextmenu=Log"
```

Expected: 모든 실행의 `투명 창 검사` `통과`·`Exception 줄 0개`·종료 코드 0, c7c8check 모두 종료 코드 0 — **영어 화면도 같은 자리의 금지어 0건**; 일반 탭 세 안내(방해 금지·알림 거르기·단축키)·감정 이미지 안내·이방성 줄 이름과 표정·모션 창 안내 칸들이 넘치거나 말줄임으로 잘리지 않는다(`--no-overflow-path` — 방해 금지·단축키는 기본 보기 `s_en`, 알림 거르기·감정 이미지·이방성은 고급 보기 `sa_en`; 준비 Step 9의 '전'(기본 보기)은 방해 금지·단축키 안내가 '…'로 잘렸다; 한국어는 Step 5가 같은 자리를 본다), 새 영어 이름이 있다(창 이름 'Expressions & motions'·'Chat history', 우클릭 메뉴 새 이름, 빈 실행 기록 'None yet'). 우클릭 메뉴 영어의 '…'(Reset settings…)는 이름의 말줄임표다(잘림이 아니다). 검증 때 넘친 글은 이 계획 밖의 둘뿐이었다 — 대화 기록 창 툴바 'Show chat only'(`l_en`·`c_en`의 `confirm/logfail` — '전' `bl_en_02` 그림에도 'Show chat…')와 자비스 고급 '도구 허용' 긴 줄 둘(`sa_en`) — C9; 표정·모션 창은 기본·고급 모두 0(`ma_en`의 `--no-overflow mapping` — 부위 줄 [Motions...], Task 6 Step 2).

- [ ] **Step 8: 정리**

스크래치 빌드만 끈다(경로로 골라 사용자 앱을 끄지 않게):

```powershell
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c7c8build*" } | Stop-Process
Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue
```

Expected: 마지막 줄이 비어 있다. 빌드 폴더의 `settings.json`·로그는 Task 9 끝에 지운다.

---

### Task 9: '전'·'후'·옛 규칙 캡처 보기(같은 머리 두 번·잘린 글·겹침 찾기 포함), 금지어 수(보고용), 정리, 사용자 실측 점검표

스펙 §10-5·§11: 화면이 바뀌는 단계마다 '후' 세트를 찍는다 — 이 단계는 Task 1(한글 줄바꿈 — 모든 화면)이 있어 설정 창 11탭(기본·고급, 키운 창, 긴 탭은 가운데·맨 아래)·대화 기록 창·표정·모션 창(기본·고급)·확인 카드 아홉·실패 알림·우클릭 메뉴 × 한국어(새 규칙·옛 규칙)·영어. 캡처는 창 사각형만(`--shots`) — 화면에 사용자의 다른 창이 비칠 수 있으므로 캡처·글 쏟기 파일은 스크래치에만 두고 커밋하지 않으며 보고에도 옮기지 않는다.

**Files:** (코드 변경 없음 — 결과는 보고만. 그림에서 잘림·겹침을 찾으면 Task 8 Step 6의 규칙대로 고친 커밋을 더하고 Task 8을 다시 돈다)

- [ ] **Step 1: 세 쌍 나란히 보기 — 같은 머리가 잇달아 두 번 나오지 않는다, 바뀐·새 글이 잘리거나 갈라지거나 겹치지 않는다**

세 가지를 나란히 연다(번호는 `shown` 차례 — 같은 번호가 같은 화면): ① '전'(`<스크래치>\c7c8out\before\b_ko_…`·`ba_ko_…`·`bl_ko_…`·`bm_ko_…`·`bc_ko_…`·`bal_ko_…`·`be_en_…`·`bm_en_…`·`bl_en_…` — 준비; 옛 빌드·옛 규칙) ↔ '후'(`…\after\s_ko_…`·`sa_ko_…`·`l_ko_…`·`m_ko_…`·`ma_ko_…`·`c_ko_…`·`al_ko_…`·`cm_ko_…`·`s_en_…` 등 — Task 8; 새 빌드·새 규칙), ② '후' 새 규칙 ↔ 같은 빌드 옛 규칙(`…\after\s_ko_leg_…` 등 — 규칙만 다르다). 글 쏟기는 한 화면의 같은 글을 하나로 모으므로(`Layout/UiTextDumpModel`) 겹친 머리는 그림으로만 보인다 — **손댄 모든 탭·창의 맨 위 그림(설정 창 11탭 — 한국어·영어, 대화 기록 창, 표정·모션 창 기본·고급, 우클릭 메뉴)에서 같은 글의 머리가 잇달아 두 번 나오지 않는다.** 그리고 **바뀐·새 글이 칸에서 잘리거나 글자 사이로 갈라지거나 다른 글·버튼에 겹치지 않는다**(한국어·영어 모두):
- **한글 줄바꿈(①·② 모두 — 모든 화면)**: 새 규칙 그림에서 한국어 낱말이 줄 끝에서 갈라지지 않는다(옛 규칙 그림 ②에서 '비밀/번호'·'서버 연결을 기다리/는 중'처럼 갈라지던 자리가 있으면 적어 둔다 — 새 규칙이 고친 것). 넘친 글 대조(Task 8 Step 6)가 0이었어도, 줄이 하나 늘어 **아래 줄·버튼과 겹치거나 카드 밖으로 나간 글**이 없는지 본다(넘침 표시는 글 칸 안의 일만 알고 칸끼리 겹치는 것은 모른다). 특히 높이를 맞춘 안내 여덟(일반 탭 `…_Etcm`·`…_Etcb`의 방해 금지·단축키와 고급 보기 `sa_…_Etcm`의 알림 거르기, 고급 보기 캐릭터 탭 `sa_…_Live2Db`의 감정 이미지 안내, 표정·모션 창의 모션 고르기 안내·빈 목록 안내)은 칸이 글을 따라 커지고 아래 카드가 밀려 내려가 겹치지 않는다(처음 높이는 바닥 — 한국어는 전과 같은 높이일 수 있다).
- **그래픽 탭 고급**(`sa_ko_…_Graphicb`·`sa_en_…_Graphicb` — '세부' 카드는 고급 보기 줄): '비스듬한 면 선명하게 (이방성 필터링)'이 두 줄 안에서 그 줄의 드롭다운과 겹치지 않는다(전에는 괄호 앞이 붙어 있었다 — 새 규칙 + 붙은 글이면 세 줄이 되어 넘쳤다).
- **일반 탭**(`…_Etcm`·`…_Etcb`): 방해 금지 안내 끝 "트레이의 '먼저 말 걸기 30분·1시간 쉬기'로 잠깐 쉴 수도 있어요."가 보인다; **영어에서 세 안내(`s_en_…` — 방해 금지·단축키, 고급 보기 `sa_en_…_Etcm` — 알림 거르기)가 '…' 없이 끝까지 보이고, 단축키 안내는 한국어(`s_ko_…_Etcb`)도 두 줄 끝까지 보인다**(준비 Step 8·9의 '전'(기본 보기)은 방해 금지·단축키가 말줄임으로 잘렸다).
- **도움말 탭**(`…_Guide`·`…_Guidem`·`…_Guideb`): 트레이 메뉴 절이 일곱 묶음 새 이름(설정 / 대화 기록 / 도움말 — … — 잠금·비밀번호 / 업데이트 / 정보 / 설정 초기화… — 앱 다시 시작 / 종료).
- **자비스 탭 고급**: '최근 실행 기록'이 비었을 때 "아직 없어요"(전은 "—") — '기록' 카드는 `sa_ko_…_Jarvism`과 `…_Jarvisb` 사이라 그림에는 안 나오고, 글 쏟기 검사(Task 8 Step 5의 `--where-lacks-exact "settings/Jarvis=—"`)로 본다. 그림 `ba_ko_08_settingstab_Jarvisb` ↔ `sa_ko_08_settingstab_Jarvisb`은 새 줄바꿈 규칙의 좋은 보기다(사용자 별칭 안내 '…라고 말/해도', 한도 안내 '탭의 고/급 설정' → 낱말째 다음 줄).
- **개발자 도구**(`sa_ko_…_Debug`·`…_Debugb`): '캐릭터' 카드 맨 아래 진단 줄(지금 캐릭터의 로드 기록 — 한국어 개발자 글, 영어 화면에서도 한국어; 글 쏟기에는 들지 않는다 — '▸ 자세히' 표지)이 카드 안에서 잘리지 않는다.
- **대화 기록 창**(`l_ko_02_logwindow`·`l_en_…`): 제목 '대화 기록'·'Chat history'(C4c 그대로), 서버가 꺼진 확인용 화면의 안내 글.
- **표정·모션 창 기본**(`m_ko_02_mappingwindow`·`m_en_…`): 제목 '표정·모션 설정' 오른쪽 끝, 닫기(✕) 바로 왼쪽에 '바로 저장' 배지(제목 글과 겹치지 않는다 — 영어 'Expressions & motions'·'Saves instantly'도), 그 아래 맨 위 한 줄 "바꾸면 바로 저장돼요. …"(한 줄 또는 두 줄 — 잘리지 않는다), 상태 줄은 없다(결과가 없다); 카드 차례 감정별 표정(기쁨·슬픔·화남·생각 중) → 모션 한 번에 고르기([캐릭터 모션 먼저]·[기본 모션만]·[모두 켜기] — 영어 버튼이 잘리지 않는다)·안내 → 대기·터치·반응 모션 줄(이름 + 흐린 출처 표시 — 이름은 폴더·확장자 없이, 겹치면 폴더 괄호; 확인용 캐릭터의 파일에 따라 다르다 — 줄이 없으면 빈 목록 경고 "켜진 모션이 없어서 …")이고 **'부위별 터치 반응'·'진단' 카드가 없다**; 맨 아래 버튼 위 안내 두 줄과 [표정·모션 만들기](또는 3D면 "(2D 전용)", 만든 파일이 있으면 [만든 표정·모션 지우기])·[목록 새로고침]·[폴더 파일로 다시 배정]. 줄 이름에 마우스를 올리면 원래 경로가 풍선으로 뜨는지는 사용자 점검표(무인 확인은 마우스를 움직이지 않는다).
- **표정·모션 창 고급**(`ma_ko_…`·`ma_en_…`): '부위별 터치 반응'(부위 줄 — 이름 칸 빈칸 안내 '부위 이름'·[캐릭터에서 고르기]·[모션…]·[삭제], [부위 추가])과 '진단'(개발자 도구를 가리키는 한 줄 + 3D면 '기본 제공 움직임 폴더: CharacterPacks/DefaultVrma')이 보인다. 창이 길면 그림 아래가 잘릴 수 있다(창 높이 — 보기 칸 스크롤) — 그때는 글 쏟기의 `--where-has`(Task 8 Step 5)로 대신한다.
- **확인 카드**(`c_ko_08_confirmpreview_mapdelete`·`c_ko_09_confirmpreview_mapgroup`·`c_en_…`): 표정·모션 창 확인 카드의 **본문 글이 보통 글 색**(전 `bc_ko_08_…`은 빨강)이고 **[취소]가 왼쪽, 하려는 일([지우기]·[삭제] — 빨강)이 오른쪽**(전에는 반대); 긴 글(특히 영어)이 카드 안에서 잘리지 않는다. 설정 창 확인 카드 일곱(`…_reset`·`…_lock`·`…_reboot`·`…_voice`·`…_jarvis`·`…_language`·`…_logfail`)은 C5·C6 그대로다(글 줄이 늘어 버튼과 겹치지 않는지만 — 새 규칙).
- **닫기 확인(Task 0 — C5·C6 검토 후속 I2)**(`c_ko_11_confirmpreview_resetclose-esc`·`c_ko_12_confirmpreview_resetclose-reopen`·`c_en_…`): 둘 다 일반 탭 맨 아래 '설정 초기화' 카드 아래에 펼친 확인 카드가 없고 하단 [확인]·[취소]가 보인다(첫 Esc 뒤 — 창이 남았다; ✕로 펼친 채 닫고 다시 연 뒤 — 접혀 있다). 로그의 네 줄(Task 8 `$I2`)과 함께 본다.
- **실패 알림**(`al_ko_02_characteralert`·`al_ko_03_characteralert_details`·`al_en_…`): 본문·'▸ 자세히'가 판 안에서 잘리지 않는다(새 규칙에서 줄이 늘었을 수 있다).
- **우클릭 메뉴**(`cm_ko_02_contextmenu`·`cm_en_…`): 22항목 일곱 묶음(구분선 여섯) — 설정·대화 기록·도움말 / 새 대화 시작·화면 캡처 / ✓마이크·✓목소리 끄기·✓리얼톡·✓먼저 말 걸기 30분 쉬기·✓먼저 말 걸기 1시간 쉬기 / ✓생각 모드·✓자비스 모드 / ✓캐릭터 보이기·가운데로 불러오기·위치·크기 초기화·✓상태등 왼쪽에 표시 / 잠금·비밀번호·업데이트·정보·설정 초기화… / 앱 다시 시작·종료; 카드 폭이 가장 긴 이름('먼저 말 걸기 1시간 쉬기' — 영어 'Pause talking first for 1 hour')에 맞고 글이 잘리지 않는다(카드 폭은 라벨을 재어 정한다 — `ContextMenuModel.CardWidth`).
- **시작 화면**(모든 실행의 `…_01_intro_…`): 원인 화면 글이 새 규칙에서 판 안에 들어간다.

계획을 검증할 때 본 옛·새 규칙의 보기(같은 빌드): `l_ko_leg_02_logwindow` ↔ `l_ko_02_logwindow`(대화 목록 칸 '서버 연결을 기다리/는 중…' → '서버 연결을 / 기다리는 중…'), `s_ko_leg_11_settingstab_Etcm` ↔ `s_ko_11_settingstab_Etcm`(방해 금지 안내 '쉼/표로' → '쉼표로'가 다음 줄로); '전' ↔ '후'는 `ba_ko_08_settingstab_Jarvisb` ↔ `sa_ko_08_settingstab_Jarvisb`(사용자 별칭·한도 안내 '말/해도'·'고/급'). 겹친 머리·칸 밖으로 나간 글은 없었다. 찾은 것을 보고에 적는다(그림 이름과 무엇이 어떻게 — 그림은 옮기지 않는다). 새 규칙 때문에 보기에 깨진 곳은 Task 8 Step 6의 규칙(Task 1의 방법으로 고치거나, 득보다 실이 크면 멈추고 보고)을 따른다.

- [ ] **Step 2: 금지어 수 — '전'과 견주기(보고용)**

`c7c8check.py`의 `자리별:` 줄로 '전'(준비 Step 8·9)과 '후'(Task 8)를 자리별로 적는다. 이 계획이 끝낸 자리의 기본 보기는 '후'가 0이다(Task 8의 `--zero`). 괄호 안은 계획을 검증할 때의 수다(한국어·영어 — 같은 확인용 사본·캐릭터면 같은 수가 나온다):

| 모음 | 전(C5·C6 끝 — 준비 Step 8·9) | 후(C7·C8) | 비고 |
|---|---|---|---|
| 설정 창 기본 열 탭(`settings/` — 한국어·영어) | (적는다 — 검증 때 0·0) | 0·0 | C4·C5·C6가 이미 0으로 맞춘 탭 — 새 글(이방성·방해 금지·요약본)이 다시 들이지 않았다 |
| 대화 기록 창(`log`) | (적는다 — 검증 때 0·0) | 0·0 | |
| 표정·모션 창 기본(`mapping`) | (적는다 — '표정 슬롯'·파일 확장자·'[자동 생성] oma_…'; 검증 때 29·28 — `dev-file` 28(줄의 `….motion3.json`·`….exp3.json`)·'매핑' 1 / 영어 `dev-file` 28) | 0·0 | C8 |
| 확인 카드 아홉(`confirm/`)·실패 알림(`alert/`) | (적는다 — 검증 때 확인 카드 0(한국어만 — '전' 빌드)·알림 0·0) | 0·0 | |
| 우클릭 메뉴(`contextmenu`) | — ('전' 빌드에 인자가 없다) | 0·0 | 순수 글 내보내기 `tray`도 0(Task 8 Step 1) |
| 고급 보기(`sa_…`·`ma_…`) | (적는다 — 검증 때 `ba_ko` 121: 개발자 도구 116·그래픽 5) | (적는다 — 검증 때 `sa_ko`·`sa_en` 121·121(같은 자리), `ma_ko`·`ma_en` 0·0) | 검사 대상이 아니다(기술 이름 — 스펙 §5-1), 수만 |
| 정적 게이트 | 위반 57건 · 기준치 50건 · 예외 7건 · 새 위반 0 · 고쳐짐 0 | 위반 19건 · 기준치 14건 · 예외 5건 · 새 위반 0 · 고쳐짐 0 | 남는 기준치 14는 C9 몫(대화 실패 안내·시작 화면 말 감지 파일·옛 안내 팝업 머리·서버 값 비교용 글) |

- [ ] **Step 3: 정리**

스크래치 빌드가 남았으면 끄고(Task 8 Step 8과 같다), 빌드 폴더의 확인용 설정·사본 제품의 레지스트리(실빌드의 키와 사본 프로젝트 EditMode 실행이 남긴 에디터 키)·LocalLow·순수 글 내보내기 폴더를 지운다(이름 끝이 `OpenMascotAI C7C8 Check`인 것만 — 사용자 앱의 `…\OpenMascotAI` 키·폴더는 있는지만 본다; 빌드 폴더 `<스크래치>\c7c8build`의 다른 파일과 실제 저장소의 `Builds` 폴더는 건드리지 않는다):

```powershell
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c7c8build*" } | Stop-Process
Remove-Item "<스크래치>\c7c8build\settings.json" -ErrorAction SilentlyContinue
Remove-Item "HKCU:\Software\MelissaIndustry\OpenMascotAI C7C8 Check" -Recurse -ErrorAction SilentlyContinue
Remove-Item "HKCU:\Software\Unity\UnityEditor\MelissaIndustry\OpenMascotAI C7C8 Check" -Recurse -ErrorAction SilentlyContinue
Remove-Item "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI C7C8 Check" -Recurse -ErrorAction SilentlyContinue
Test-Path "<스크래치>\c7c8build\settings.json", "HKCU:\Software\MelissaIndustry\OpenMascotAI C7C8 Check", "HKCU:\Software\Unity\UnityEditor\MelissaIndustry\OpenMascotAI C7C8 Check", "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI C7C8 Check"
Test-Path "HKCU:\Software\MelissaIndustry\OpenMascotAI", "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI"
Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue
git status --short
```

Expected: 첫 `Test-Path` 넷 모두 `False`; 둘째 줄은 사용자 앱의 것 — 있으면 `True`(지우지 않았다 — 있는지만 본다; 이 PC에서 사용자 앱을 쓰지 않았으면 `False`일 수 있다); 포트 줄은 비어 있다; `git status --short`에 이 계획의 커밋 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고). 정션 `%TEMP%\omac8`·`%TEMP%\omac8b`는 다음 단계가 쓸 수 있으니 그대로 둔다(지울 때는 `cmd /c rmdir "%TEMP%\omac8"` — 정션만 지워지고 스크래치 사본은 남는다). 캡처·글 쏟기 파일(`<스크래치>\c7c8out`)은 커밋하지 않는다.

- [ ] **Step 4: 사용자 실측 점검표(보고에 그대로 싣는다)**

이 단계는 모든 화면의 한글 줄바꿈, 트레이·우클릭 메뉴 이름, 자비스 도구 결과, 대화 기록 창 안내, 도움말 요약본, 표정·모션 설정 창이 바뀐다. 무인 확인(Task 8)은 아무것도 누르지 않고 서버가 꺼진 채 보므로, 누르고 저장하고 마우스를 올리는 것과 서버가 켜진 상태는 사용자가 실제 앱(빌드)에서 본다:

1. 한글 줄바꿈(모든 화면): 설정 창·대화 기록 창·표정·모션 창·말풍선 밖 안내에서 한국어 낱말이 줄 끝에서 갈라지지 않는다(띄어쓰기에서만 줄이 바뀐다). 잘리거나 겹친 글이 보이면 화면과 자리를 알려 준다. 말풍선·입력창은 그대로다(같은 규칙을 따르지만 배치는 바꾸지 않았다 — 긴 낱말이 있으면 한 줄이 조금 길어질 수 있다).
2. 트레이·우클릭 메뉴: 일곱 묶음 차례 그대로, 이름 — 설정·**대화 기록**·도움말 / 새 대화 시작·화면 캡처 / 마이크·**목소리 끄기**·리얼톡·**먼저 말 걸기 30분 쉬기**·**먼저 말 걸기 1시간 쉬기**(켜면 이름 옆에 "(n분 남음)") / 생각 모드·자비스 모드 / **캐릭터 보이기**·가운데로 불러오기·위치·크기 초기화·상태등 왼쪽에 표시 / **잠금·비밀번호**·업데이트·정보·**설정 초기화…** / **앱 다시 시작**·종료. '잠금·비밀번호' → 설정 창 '잠금' 탭(비밀번호 바꾸기 카드도 그 탭), '설정 초기화…' → '일반' 탭 맨 아래 빨간 카드 — 설정 창이 대화 기록 창 뒤에 열려 있어도 앞으로 온다(전에는 뒤에서 탭만 바뀌었다; '업데이트'·'정보'도 같다). '목소리 끄기'를 켜면 상태등 풍선의 목소리 줄이 "목소리: 꺼짐". 잠금 중에는 '캐릭터 보이기'·'앱 다시 시작'·'종료'만 누를 수 있다(전과 같다). '새 대화 시작'은 확인 없이 바로(C6 그대로). 영어 화면: Chat history·Mute voice·Pause talking first for 30 min / for 1 hour·Show character·Lock & password·Reset settings…·Restart app.
3. 자비스(서버가 켜진 채): "대화 기록 창 열어 줘" → 열리고 캐릭터가 '대화 기록 창'이라고 말한다; "잠깐 숨어" → "…트레이 메뉴의 '캐릭터 보이기'를 다시 체크하면 돼요"; '목소리 끄기'를 켠 채 "왜 소리가 안 나?" → '꺼짐(목소리 끄기)'를 말한다; "설정 창 일반 탭 열어 줘"·"소리·마이크 탭 열어 줘" → 그 탭이 열리고 캐릭터가 '일반'·'소리·마이크'라고 말한다(전에는 'Etc'·'Voice'); '고급 설정 보기'를 끈 채 "개발자 도구 탭 열어 줘" → 열지 않고 켜는 곳을 알려 주며, 자비스 탭 고급 '최근 실행 기록'에 그 일이 실패(not_done)로 남는다(전에는 성공으로 남았다). 실행 기록이 비면 "아직 없어요".
4. 대화 기록 창(새 대화): 트레이·우클릭 '새 대화 시작'과 대화 기록 창 왼쪽 [+ 새 대화]가 같은 흐름이다(확인 없이 바로 — C5·C6 검토 후속 M8): 서버가 꺼져 있으면 둘 다 "서버에 연결되어 있지 않아 새 대화를 시작하지 못했어요.", 켜져 있으면 "새 대화를 시작했어요. 이전 대화는 대화 기록 창 왼쪽 목록에 있어요."(대화 기록 창이 열려 있으면 목록이 다시 읽힌다), 빈 새 대화에서 다시 누르면 "이미 새 대화예요.". 대화 기록 창: 서버가 켜져 있고 대화가 없으면 "저장된 대화가 없어요.", 오래 쓴 기록이면 맨 위 "최근 2000건만 보여요". [전체 삭제] → 확인 카드 "대화 기록을 모두 지울까요? 이 대화들에서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요. (직접 적은 기억은 남아요)"; 대화 줄 우클릭 '대화 삭제' → "이 대화를 지울까요? …", 왼쪽 목록 우클릭 '이 대화 삭제' → "이 대화를 목록에서 지울까요? …"(지우지 않아도 된다 — 카드만 보고 [취소]).
5. 일반 탭: 방해 금지 안내 끝이 "트레이의 '먼저 말 걸기 30분·1시간 쉬기'로 잠깐 쉴 수도 있어요."; 단축키 안내가 한국어도 '…' 없이 두 줄 끝까지 보이고, 영어 화면에서 방해 금지·단축키 안내와(고급 설정 보기를 켰을 때) 알림 거르기·감정 이미지 안내가 '…' 없이 끝까지 보인다(칸이 글만큼 커진다). 그래픽 탭 '세부' 카드(고급 설정 보기를 켰을 때) '비스듬한 면 선명하게 (이방성 필터링)'.
6. 도움말 탭(원격 문서를 받지 못할 때 보이는 요약본): '시스템 트레이 메뉴' 절이 위 일곱 묶음의 새 이름, '시작하기' 절 "설정·대화 기록을 비롯한…".
7. 표정·모션 설정 창(설정 창 '캐릭터' 탭 [표정·모션 설정]): 제목 오른쪽 '바로 저장' 배지 — 마우스를 올리면 풍선 "누르는 즉시 저장돼요. [취소]로 되돌릴 수 없어요."; 제목 아래 "바꾸면 바로 저장돼요. 연결을 처음부터 다시 하려면 [폴더 파일로 다시 배정]을 쓰세요."; 카드 '감정별 표정'(기쁨·슬픔·화남·**생각 중**) — 고르기 목록의 이름이 파일 경로가 아니라 이름(자동 생성은 "기쁨 (자동 생성)", 3D 캐릭터는 "기쁨"·"무표정" 등), 목록에 마우스를 올리면 고른 항목의 원래 경로·키가 풍선; '모션 한 번에 고르기'([캐릭터 모션 먼저]·[기본 모션만]·[모두 켜기]); 대기·터치·반응 모션 줄 — 이름(예: 캐릭터 파일 "hiyori_m01", 자동 생성 "숨쉬기") 뒤에 흐린 출처 '캐릭터'·'자동 생성'·'기본 제공'(3D)·'목록 밖', 줄 이름에 마우스를 올리면 원래 경로가 풍선(‘목록 밖’은 "폴더에서 찾지 못했지만 연결돼 있는 파일이에요" + 경로); 켜진 모션이 없는 목록은 "켜진 모션이 없어서 이 목록의 움직임은 나오지 않아요.". 설정 창 메뉴 맨 아래 '고급 설정 보기'를 켜면(창을 연 채로도 바로) '부위별 터치 반응'(부위 줄 — 빈칸 안내 '부위 이름', [부위 추가]는 '부위 n')과 '진단'(개발자 도구를 가리키는 한 줄)이 나타나고, 끄면 사라진다. [캐릭터에서 고르기] → 제목 아래 상태 줄 "캐릭터에서 이 부위로 쓸 곳을 눌러 주세요(…)". [폴더 파일로 다시 배정] → 확인 카드(본문 보통 글 색, **[취소]가 왼쪽**, [다시 배정]) → 상태 줄 "폴더 파일로 다시 배정했어요."; [표정·모션 만들기](2D) → 상태 줄 "만들었어요 — 표정 n개 · 대기 모션 n개 · …"; 버튼이 [만든 표정·모션 지우기]로 바뀌고 → 확인 카드([취소] 왼쪽, [지우기] 빨강) → "만든 표정·모션 파일 n개를 지웠어요."; 부위 [삭제]도 같은 카드 차례. 실패하면(예: 캐릭터 폴더를 쓰기 금지로) 알림 본문이 해요체이고 '▸ 자세히'에 파일 경로. 설정 창 '개발자 도구' 탭 '캐릭터' 카드 맨 아래에 지금 캐릭터의 진단(한국어 개발자 글 — 만들기·지우기 기록이 뒤에 붙는다).
8. 설정 창 확인 카드(Task 0 — C5·C6 검토 후속 I2): 일반 탭 맨 아래 [초기화]로 확인 카드를 펼친 채 Esc → 카드만 접히고 창은 남으며 하단 [확인]·[취소]가 다시 보인다, 한 번 더 Esc → 창이 닫힌다. 카드를 펼친 채 ✕로 닫고 트레이 '설정 초기화…'로 다시 열면 카드는 접혀 있고 하단 버튼이 보인다(전에는 펼친 채 남아 하단 버튼이 숨어 있었다). 소리·마이크 탭 '내 목소리' [지우기] 확인을 펼친 채 [등록]으로 등록을 시작하면 확인이 접힌다. 자비스 탭 고급 '다시 묻지 않기' [모두 지우기] 확인을 펼쳐 둔 채 허용이 하나 늘거나 비면 확인이 접힌다(옛 수로 묻지 않는다). 화면 언어를 바꾸는 [확인]은 전처럼 먼저 묻고 다시 시작한다.
9. 영어 화면: 표정·모션 창 'Expressions & motions'·'Saves instantly'·'Expressions by emotion'·'Thinking'·'Set all motions at once'·[Reassign from folder files]·'Touch reactions by part'(고급)와 부위 줄 [Pick on character]·[Motions...]·[Delete](고급 — 전에는 'Motion…'으로 잘렸다)가 잘리지 않는다; 출처 표시 'Character'·'Auto-generated'·'Built-in'·'Not in folder'.
10. 알고 있는 과도기(다음 단계): 대화 실패 안내의 '관리 패널 모니터링 탭의 LLM 로그'·시작 화면 'VAD 모델 내려받는 중'·옛 안내 팝업 머리 '가이드'(C9), 자동 생성 모션 이름표의 이름은 실측 때 동작을 보고 맞춘다(스펙 §15 — 이름이 동작과 다르면 알려 준다), 설명서의 트레이·대화 기록 창 절과 `tray-menu.png`·`log.png`는 덩어리 3. 설정 창 밖 확인 카드까지 세는 `InlineConfirmCard.AnyOpen`의 범위(C5·C6 검토 후속 M1)는 C9 — 이 단계의 표정·모션 창은 씬의 확인 카드를 그대로 쓴다.

---

## 이 계획에서 정한 것(스펙이 정하지 않은 부분)

- **Task 나눔(준비 + Task 0~9)**: 준비('전' 세트 — 모든 화면) → C5·C6 검토 후속 I1·I2·M3·M4(0 — 조정자 지시: 이 계획의 첫 커밋, 뒤 Task의 '바꾸기 전'은 이 커밋 뒤 글) → 한글 줄바꿈 현대 규칙(1 — 베이크 1) → C7 트레이·상태등·관리 패널 화면 표(2) → C7 자비스 결과·탭 화면 이름·대화 기록 창 안내·도움말 요약본(3) → C7·C8 씬 글자 표(4 — 베이크 2) → C8 순수 쪽(5) → C8 런타임(6) → 검사 인자(7) → 전체 확인(8) → 캡처 보기·표·정리·점검표(9). C7과 C8을 한 계획으로 묶었다 — 무거운 Unity 확인(베이크·빌드·실빌드·캡처)을 한 번에 돌리려고(조정자 지시). 한글 줄바꿈(사용자 결정)은 모든 화면을 건드리므로 맨 앞에 두고 '전' 세트를 모든 화면으로 넓혔다. 씬 글자는 두 번 굽는다 — Task 1(그 Task의 줄 이름이 커밋과 함께 화면에 맞게)과 Task 4(C7·C8 씬 글 모두 — 그 글을 쓰는 런타임 상수와 같은 커밋). 각 Task의 커밋은 컴파일되고 앱이 일관되게 동작한다 — Task 5(순수)는 바뀐 저장 실패 API를 부르던 셋(캐릭터 카드·감정 이미지 카드·표정·모션 창 `SaveManifest`)을 같은 커밋에서 따라가게 했고(그래야 Assembly-CSharp가 컴파일된다), 옛 출처 배지 `SourceBadge`는 모션 줄이 부르는 동안 남겼다가 Task 6이 지운다.
- **한글 줄바꿈(Task 1) — 무엇을 왜**: TMP 설정 에셋의 값 하나(`m_UseModernHangulLineBreakingRules: 1`)라 Edit 도구로 한 줄을 고친다(베이커가 없다 — 씬·프리팹이 아니다). 새 규칙에서 잘릴 곳은 계획을 쓰며 씬의 글 칸과 글꼴 너비로 줄 나눔을 흉내 내 찾았다(계획 검증 기록) — 고치는 방법은 둘: ① 띄어쓰기 없는 덩어리가 칸보다 길어지는 줄 이름은 **띄어 쓴다**(이방성 줄 — `<nobr>`·zero-width space 같은 TMP 태그·보이지 않는 글자는 번역 키에 섞여 쓰지 않았다; 줄 칸을 넓히는 `LabelWidths`는 그 줄 오른쪽의 드롭다운 자리를 줄이므로 쓰지 않았다), ② 높이가 고정된 안내 칸은 **글을 따라 커지게**(런타임 `TextHeightFit` — 씬의 레이아웃 값을 굽지 않은 까닭: 그 칸들은 옛 베이커 여럿(`QuietHotkeyUiBaker`·`CharacterUiBaker`·감정 이미지 카드)이 구운 것이라 글자 표처럼 한 곳에서 다시 굽는 길이 없고, 높이 값은 글·언어·글꼴에 따라 달라 고정 값으로 다시 구워도 같은 문제가 남는다; 처음 높이를 바닥으로 두어 한국어 화면은 전과 같은 높이). 영어 안내 셋(알림 거르기·방해 금지·단축키)의 말줄임은 C5·C6 검토가 방해 금지 하나를 짚었지만 같은 까닭(고정 높이 + 말줄임)이라 셋을 같은 방법으로 함께 고쳤다(단축키 안내는 C5·C6 실빌드 캡처에서 한국어도 첫 줄 끝에서 잘려 있었다 — 같은 맞춤이 고친다). C4cd의 '마이크·리얼톡을 지난번 상태로 켜기' 칸 넓히기(`LabelWidths` — 520px)는 그대로 둔다(조정자 지시 — 흉내로는 새 규칙에서도 한 줄이다).
- **옛·새 규칙을 같은 빌드로 견주기(Task 7·8)**: '전'(준비 — 옛 빌드)과 '후' 사이에는 글과 규칙이 함께 바뀌어 그림만으로는 규칙 때문인지 글 때문인지 가르기 어렵다 — 그래서 검사 인자 `-hangulbreak legacy|modern`(그 실행에서만, 저장하지 않는다)과 글 쏟기의 넘친 글 표시(`overflow` — TMP의 넘침·말줄임 판정)를 더해 같은 빌드의 두 쏟기를 견준다(`c7c8check.py --overflow-new`). 넘친 글 표시는 칸 안의 일만 안다 — 칸끼리 겹치는 것은 그림으로 본다(Task 9).
- **트레이(Task 2)**: 표 하나(`TrayMenuModel`)를 고치면 트레이와 우클릭 메뉴가 함께 바뀐다(우클릭은 `ContextMenuModel.FromTray`). '잠금'과 '비밀번호 관리'가 같은 합친 잠금 탭을 열던 둘을 '잠금·비밀번호' 한 항목으로 — 동작 칸 `OpenPassword`를 없애 표와 배선에 죽은 길이 남지 않게 했다(빈 동작을 만드는 테스트 도우미 둘도). 켜고 끈 뒤 안내(`SnoozeNotice` — "30분 동안 리얼톡·알림으로 먼저 말을 걸지 않아요")는 이미 맞는 말이라 그대로(스펙 §6). 영어는 스펙 §5-3 표 그대로("Pause talking first for 30 min" — 상태등의 "Talking first"와 같은 말).
- **관리 패널 화면 표(Task 2)**: 예고 표 `NEXT_CLIENT_SCREENS`를 지우고 그 하나를 `CLIENT_SCREENS`로 옮겼다(빈 예고 표를 남기지 않는다 — 다시 필요하면 그때 만든다). 그 이름을 영어 용어 사전과 맞추던 정적 테스트 기대는 캐릭터 앱 번역 표와 맞추는 기존 검사(`CLIENT_SCREENS`의 모든 이름 — 'Chat history')로 넘어간다. 관리 패널 문구의 캐릭터 앱 이름 자리의 조사는 계획을 쓰며 대조했다 — '대화 기록'은 "{0} 창은"(고정 낱말 뒤)이라 그대로다.
- **자비스 숨은 탭은 실패로(Task 3)**: 호스트(`IJarvisHost.MascotCommand` — 결과 글 하나를 돌려준다)의 모양을 바꾸지 않고, 하지 않은 동작은 결과 글 앞에 표지(`[not_done] `)를 붙여 도구가 실패(`not_done`)로 바꾼다 — 인터페이스를 바꾸면 테스트용 가짜 호스트까지 따라 바뀌어야 하고, 표지는 순수 어셈블리에 있어 EditMode가 왕복을 본다. 서버는 모르는 오류 코드면 결과 글(한국어 까닭)의 첫 마디를 사유로 쓰므로 서버를 고치지 않는다(`Core/jarvis/say.py`의 `failure_reason`을 읽어 확인했다).
- **탭 화면 이름(Task 3)**: 표(`SettingsTabNames.ScreenNames`)는 TabsEnum 이름 → 나브 라벨 상수(`SettingsLayoutSpec.Tab*` — 나브 라벨을 굽는 그 상수)라 이름이 한 곳에서 바뀐다. 결과 글은 한국어 원문(모델이 한국어로 말한다 — 도구 결과는 번역하지 않는다), 찾기는 한국어 원문과 지금 언어의 번역을 함께 받는다(영어 화면의 사용자가 "General tab"이라고 해도). 옛 이름 별칭·숫자가 먼저라 이미 되던 입력의 뜻은 그대로다.
- **소리 장치 도구의 탭 이름(Task 3)**: 정적 게이트는 자비스 도구 결과로 `JarvisHost.Tools`의 줄만 보지만(그 파일의 '도구 결과' 주석 줄), `Jarvis/Tools/SystemTools`의 결과 글도 모델이 옮겨 말하는 글이라 옛 '사운드 탭'을 '소리·마이크' 탭으로 고쳤다.
- **방해 금지 안내의 트레이 이름(Task 4)**: 트레이 항목은 둘('먼저 말 걸기 30분 쉬기'·'먼저 말 걸기 1시간 쉬기')이지만 안내에서는 한 줄 칸에 들어가게 묶은 꼴 "'먼저 말 걸기 30분·1시간 쉬기'"로 적었다(조정자가 적은 꼴 — 두 이름을 다 적으면 안내가 한 줄 늘어 영어까지 길어진다). 영어는 "'Pause talking first for 30 min / 1 hour'".
- **대화 기록 삭제 확인 글(Task 4)**: "지울까요"(C6의 새 확인 글과 같은 동사 — 우클릭 항목 이름 '대화 삭제'·툴바 [전체 삭제]는 그대로), "뽑아낸 기억"(관리 패널 데이터 탭과 같은 말), "되돌릴 수 없어요". 카드 머리 '알림'은 그대로 두었다(정적 게이트 밖이고, 옛 팝업 프리팹의 원래 글이라 씬에 덮어쓰기를 새로 더해야 한다 — C9의 팝업 정리와 함께).
- **쓰지 않는 옛 새 대화 카드(Task 4)**: 본문을 비우지 않고 '대화 기록 창'으로 고쳤다 — 옛 베이커 둘(`ServerFeatureUiBaker`·`NewConversationCardBaker`, 재실행 금지)이 이 상수로 씬 글을 대조하고, 카드를 다시 쓰게 되면 맞는 글이어야 한다. C4c가 쓰지 않는 옛 팝업 둘의 본문을 비운 것과 다른 까닭: 그 둘은 대조하는 상수가 없는 프리팹 기본 글이었다.
- **옛 베이커가 대조하는 상수(Task 4)**: 글자 표(Settings 어셈블리)는 Layout·Server.Protocol을 부를 수 없다 — 방해 금지 안내는 GUI 쪽 상수(`QuietCardsBinder.DndHintText`)가 글자 표 상수를 부르게 했고, 나머지 둘은 같은 글을 두 곳에 두고 이미 있는 대조 테스트(`UiText/SceneTextSourcesTests` — 같은 까닭으로 둔 테스트)에 더했다.
- **표정·모션 창 버튼 위 안내(Task 4)**: 씬 글은 창을 열 때마다 런타임이 덮어쓰는 자리 글이라 비웠다(C4a 캐릭터 카드 확인 줄·C4c 옛 팝업과 같은 규칙 — 옛 합니다체가 번역 표·게이트에 남지 않게). 부위 줄의 빈칸 안내 '그룹 이름'은 런타임이 줄마다 만드는 프리팹(`PartGroupRow`)의 글이라 프리팹 글자 표(`PrefabTexts`)로 바꾼다(줄을 만든 뒤 `SceneLocalizer.Apply`가 번역한다 — 런타임 덮어쓰기는 없다). 2D 접두사 칸의 빈칸 안내 '드로어블 ID 접두사(쉼표 구분)'·3D 본 그룹 안내는 고급 카드의 기술 이름이라 그대로(스펙 §5-1).
- **자동 생성 이름표(Task 5)**: 스펙 §7의 예를 따르되 모션 이름이 겹치지 않게 했다 — 부위 줄 목록은 단계 없는 모션을 모두 보이므로 대기 `oma_idle_tilt` '갸웃'과 터치 `oma_touch_tilt`가 같은 이름이면 가를 수 없다(터치는 '갸우뚱'). 민감 부위 여섯(`움찔 (가슴 1단계)` 꼴)·머리 둘('쓰다듬기'·'도리도리')은 스펙에 예가 없어 동작 이름으로 지었다(고급 카드에만 보인다). 이름은 실측 때 동작을 보고 맞춘다(스펙 §15) — 바꾸면 이름표 한 곳과 번역 표. 표에 없는 `oma_` 파일은 이름 그대로(스펙). 이름표가 카탈로그를 덮는지는 EditMode가 카탈로그 소스를 글로 읽어 본다(파일 이름이 늘면 걸린다).
- **표시 이름의 겹침(Task 5)**: 같은 목록에서 이름표에 없는 이름이 겹치면(대소문자 무시) 폴더를 괄호로 붙이고, 폴더 없이 놓인 파일은 그대로 둔다(그 하나는 괄호 없이도 가려진다). 이름표 이름은 겹쳐도 그대로 — 출처 표시('자동 생성'·'캐릭터')가 가른다. 3D 기본 제공 키(폴더/이름.vrma)도 같은 규칙.
- **사용자 데이터 표지(Task 6)**: 표정 고르기 목록은 목록째 표지를 단다 — 선택지 대부분이 파일·키에서 온 이름이고, 앱 글('없음'·'기쁨 (자동 생성)'·3D 표준 키 이름)은 번역 표 키라 정적 게이트가 이미 본다. 모션 줄은 파일 이름에서 온 줄(캐릭터 파일·목록 밖·3D 기본 제공)에만 달고, 이름표의 자동 생성 이름은 앱 글이라 달지 않는다(실빌드 글 쏟기가 본다).
- **출처 표시의 모양(Task 6)**: 같은 라벨 안의 흐린 색 글자(`<color=#8B90A8>` — `UiTheme.TextSecondary`)로 두어 줄 프리팹(`MotionRow`)을 바꾸지 않는다(스펙 §7). 이름은 `<noparse>`로 감싸 파일 이름의 '<'가 TMP 태그로 읽히지 않게 했다.
- **제목 옆 '바로 저장'의 자리(Task 6)**: 제목 글 바로 뒤가 아니라 제목 줄 오른쪽 끝, 닫기(✕) 바로 왼쪽 — 설정 창 카드 머리의 배지(오른쪽 끝)와 같은 자리이고, 꺼진 창의 TMP 글은 폭을 0으로 재어(C5·C6 교훈) 글 뒤에 붙이려면 창이 처음 보인 뒤 한 프레임 늦게 옮겨야 했다. 제목 칸은 배지 자리만큼 오른쪽을 비운다(긴 영어 제목이 배지 밑으로 가지 않게).
- **맨 위 한 줄·상태 줄(Task 6)**: 둘 다 버튼 위 안내를 복제한 글이다(같은 글꼴·색·줄 바꿈 — 창 세로 묶음이 높이를 정한다; 새 씬 오브젝트 없음). 결과(다시 배정·만들기·지우기)와 [캐릭터에서 고르기] 안내는 상태 줄로 옮겼다 — 옛 자리(진단 칸 맨 앞)는 고급 카드가 되어 기본 보기에서는 보이지 않는다. 상태 줄은 다음에 창을 다시 채울 때 지운다(옛 진단 칸 맨 앞 줄과 같은 수명). 저장 실패는 결과 뒤에 한 줄을 덧붙이고 주의 색(알림 창도 함께 뜬다 — `SaveManifest`).
- **진단은 개발자 도구로(Task 6 — 조정자 질문 '번역 대 개발자 도구')**: 로드·재빌드 진단(텍스처·파라미터 배선·BaseScale·역할 맵 등 — `CharacterLoader`·`VrmCharacterLoader`의 `Diagnostics.Add` 열아홉 자리와 재빌드·자동 생성 기록이 쓰는 한국어 글)은 번역하지 않고 설정 창 '개발자 도구' 탭 '캐릭터' 카드로 옮겼다. 까닭: ① 대상 사용자는 '게임 사양은 아는 사람'이지 개발자가 아니다 — 'ParamEyeLOpen'·'BaseScale 0.0014' 같은 줄은 번역해도 할 일이 생기지 않는다(고급 보기는 '쉬운 말(기술 이름)'로 조절하는 칸이지 개발 기록을 읽는 곳이 아니다 — 스펙 §5-1); ② 번역하면 개발자 글 수십 개가 번역 표·정적 게이트(고급 전용 예외)에 들어오고, 콘솔 요약(`CharacterHost.SummaryKeys`)이 한국어 진단 글의 낱말로 줄을 고르므로 영어로 바꾸면 그 요약이 깨진다; ③ 개발자 도구 탭은 고급 전용이고 이미 앱 기록(한국어 로그 줄)을 그대로 보인다 — 문제를 알릴 때 쓰는 화면이다(C4d 경고 줄). 이 창의 진단 카드(고급 — 결정 8)는 그곳을 가리키는 한 줄(번역됨)과 3D면 기본 제공 움직임 폴더를 보인다(스펙 §7 "폴더 이름은 자세히" — 고급 카드에 둔다; '▸ 자세히' 부품을 맨 아래 안내 줄에 하나 더 붙이지 않았다). 만들기·지우기·다시 배정의 기술 기록(역할 맵·카탈로그 노트·풀린 연결)은 재빌드 기록 뒤에 붙여 같은 카드에 보인다(다음 재빌드가 지운다 — 옛 진단 칸 맨 앞 줄과 같은 수명). 개발자 도구 줄은 '▸ 자세히' 표지라 글 쏟기 밖이고, 0.25초 틱마다 캐릭터·줄 수·마지막 재빌드 줄만 견줘 바뀌었을 때만 다시 만든다.
- **저장 실패 알림(Task 5)**: 본문은 스펙 §7 문장 그대로, 캐릭터 이름·파일 경로·잠금 힌트는 '▸ 자세히'로 옮겼다(2026-08-29 제보 — 파일 이름만 보이면 "루시아 오류"로 오인 — 의 대책인 이름은 자세히에 남는다). 감정 이미지 카드의 저장 실패는 본문 뒤에 "이미지는 바뀌었고 다음에 저장할 때 함께 기록돼요."를 그대로 잇는다(그 카드의 사정).
- **실패 알림의 제목(Task 6)**: 하려던 일 = 버튼 이름([폴더 파일로 다시 배정]·[표정·모션 만들기])과 '미리보기'(옛 '모션'은 '미리보기'와 둘로 갈려 있었다). 본문은 무슨 일인지 + 할 일(공통 §5-4), 원문(파일 경로·만들기 기록)은 '▸ 자세히'(C4a의 `CharacterAlert.Show(제목, 본문, 자세히)`).
- **확인 카드 본문 색·버튼 차례(Task 6 — C5·C6 검토 후속)**: 씬을 굽지 않고 런타임에서 — 본문 글 색을 보통 글 색으로(씬은 `CharacterUiBaker`가 빨강으로 구웠다 — 그 베이커는 재실행 금지), [취소]의 형제 자리를 확인 버튼 앞으로(가로 묶음이라 차례가 곧 자리). 위험한 일의 확인 버튼 글자 빨강은 C6 그대로.
- **3D 안내의 자리(Task 6)**: 옛 진단 칸 맨 앞 줄 → 버튼 위 안내의 첫 줄(3D면 [표정·모션 만들기] 자리가 "(2D 전용)"이라 그 까닭이 바로 위에 보인다 — 기본 보기). 폴더 이름(`CharacterPacks/DefaultVrma`)은 진단 카드(고급).
- **고급 카드와 다른 동작(Task 6)**: 보기가 바뀌면 펼친 확인 카드를 접는다(숨은 부위를 지우는 확인이 남지 않게 — 다시 배정·만든 것 지우기 확인도 함께 접히지만 무엇을 지우지 않으므로 괜찮다), 부위 카드를 숨기면 고르기 대기를 푼다.
- **테스트의 리플렉션(Task 5)**: 창 글 상수가 해요체·옛 이름 없음인지 모든 글 상수를 리플렉션으로 모아 본다 — EditMode 테스트에서만(IL2CPP 실빌드는 리플렉션을 쓰지 않는다).
- **요약본 테스트는 본문 글만(Task 0 — I1)**: 리터럴을 모으는 도우미는 테스트 쪽에 둔다(`GuideSummaryTextTests.Literals` — 요약본은 Assembly-CSharp라 테스트가 부를 수 없어 소스를 글로 읽는 자리이고, 정적 게이트의 `joined_literals`(파이썬)를 C#로 가져오면 두 벌이 된다 — 같은 생각만 따른다). 도우미의 약속(주석 셋 — `//`·`///`·`/* */` — 의 글은 빠지고 '+'로 나눈 본문은 하나로, 이스케이프·verbatim)을 작은 글로 묶어 두고, 실제로 물리는지는 사본에서 본문 줄만 되돌려 본다(Task 0 Step 5 — 계획을 쓸 때 같은 일을 파이썬 흉내 `tools/literals_sim.py`로 미리 봤다: 되돌린 본문은 리터럴 검사에서 빨갛고 파일 통째 검사로는 초록).
- **펼친 인라인 확인 카드(Task 0 — I2)**: ✕는 지금처럼 닫으러 가고(조정자 지시) 첫 Esc만 펼친 카드를 접는다 — Esc가 '한 단계 뒤로'인 다른 자리(닫기 확인 카드가 떠 있으면 Esc는 그 카드를 접는다)와 같은 규칙. 판정은 순수 `SettingsFooterModel.CloseStep`(모달 카드가 먼저 — 둘 다 떠 있으면 모달). 창을 열 때는 적어 둔 카드를 모두 접는다 — 지금 탭 밖에 펼쳐 둔 카드(activeInHierarchy가 아닌 것)도 상황(`SettingLevelTag.IsContextVisible`)으로 보고 접는다(Esc는 화면에 보이는 것만). 창을 닫을 때(`OnClosed`)는 접지 않았다 — 조정자가 정한 자리(다시 열 때)로 충분하고, 확인·취소·잠금 경로가 함께 지나는 곳이라 손대는 범위를 줄였다. 등록 지우기 확인은 '지울 수 없게 되면'(`SetButtons(… delete: false …)` — 등록 시작·지우는 중·등록 없음 모두) 접고, 허용 모두 지우기 확인은 목록을 다시 칠할 때 수가 다르거나 비면 접는다(`ConfirmText.AllowClearStale` — 확인 글의 수가 그 카드의 약속이라 확인 글 곁에 둔다). 실빌드 확인은 새 미리보기 이름 `resetclose` 하나(따로 인자를 만들지 않았다 — 같은 미리보기 걷기의 마지막 차례로, 아무것도 누르지 않는다).
- **언어 다시 시작 규칙(Task 0 — M3)**: 다시 시작 판정이 질문(`NeedsLanguageRestartConfirm`)과 같아져, 저장된 언어가 비면(null — 정상 경로에서는 생기지 않는다) 다시 시작하지 않는다. 묻지 않고 다시 시작하는 경로가 남지 않는 쪽을 골랐다(조정자 확인 — 주석에 적었다).
- **새 대화 시작 흐름 하나(Task 4 — M8)**: 조정자 지시('새 대화 안내가 바뀌는 C7 Task에')대로 새 대화 카드 글을 고치는 Task 4에 접었다. 흐름은 순수 `NewConversationRequest`(안내 글이 이미 있는 곳)의 `Preflight`(보내기 전 두 경우)·`Send`(보내고 결과마다·못 보냈을 때)로 — 두 부르는 곳은 안내를 넣는 방법(말풍선 줄)과 제 일(대화 기록 창의 패널 잠금·다시 읽기)만 넘긴다. 결과 콜백 안에서 부르는 쪽 일 → 안내 차례로 바뀌었다(전에는 안내 → 다시 읽기 — 화면 차이 없음). 트레이 쪽은 서버 클라이언트가 없을 때 조용히 끝내던 것이 대화 기록 창처럼 '연결되어 있지 않아…' 안내가 된다.
- **함께 쓰는 확인 카드(Task 6 — M2)·부위 영어(M7)**: `ShowConfirm`이 펼쳤는지를 돌려주고(`bool`), 미리보기는 펼치지 못하면 null을 돌려준다(무인 확인이 '확인 카드 없음'으로 알린다 — `$BAD`). 부위 카드의 영어 낱말은 이미 Task 4·5의 채움이 part 하나로 맞췄다 — 번역 표를 읽는 EditMode(`MappingWindowModelTests.English_PartTermsAllSayPart`)로 지킨다(번역 표가 다 찬 Task 6에 둔다 — 그 앞 Task에 두면 채움 전에 테스트가 돈다). 3D 본 그룹 칸의 'Bone groups'는 고급 카드의 기술 이름이라 그대로.
- **탭을 여는 트레이 항목은 설정 창을 앞으로(Task 2 — 무거운 확인에서 찾음)**: `OpenAtTab`이 `OpenOrFocus`를 쓴다 — 열린 설정 창이 대화 기록·표정·모션 창 뒤에 있으면 트레이 '잠금·비밀번호'·'업데이트'·'정보'·'설정 초기화…'가 탭만 바꾸고 창은 뒤에 남았다(실빌드 그림 `c_ko_11_confirmpreview_resetclose-esc`가 앞 미리보기의 대화 기록 창에 가렸다). 자비스 `open_tab`·시작 화면의 넘겨받기도 같은 길이라 함께 앞으로 온다(그쪽도 사용자가 그 탭을 보려는 것). 순수 쪽이 없어 EditMode 대신 실빌드 그림(같은 그림이 고친 뒤 설정 창 앞)으로 본다.
- **부위 줄 버튼 폭(Task 6 — 무거운 확인에서 찾음)**: 영어 [Motions...]가 'Motion…'으로 잘렸다(C5·C6에도 있던 잘림 — 프리팹이 한국어 라벨 길이로 폭을 굳혔다). 프리팹을 다시 굽지 않고 런타임(`FitRowButtons` — 베이커 `FitButtonToLabel`과 같은 꼴, 최소 72 그대로)으로 고쳤다 — 이 계획의 다른 표정·모션 창 고침과 같은 길(확인 카드 차례도 런타임). 실빌드 `ma_ko`·`ma_en`의 `--no-overflow mapping`이 지킨다.
- **EditMode 수**: Task 0 +4, Task 1 +8, Task 2 +2, Task 3 +9, Task 4 +6, Task 5 +12, Task 6 +1, Task 7 +3 — 합계 +45.

## 이 단계가 하지 않는 것(다음 단계·후속)

- **C9**: 대화 실패 안내의 '관리 패널 모니터링 탭의 LLM 로그'(스펙 §5-2 — 홈의 서버 상태로), 시작 화면의 'VAD 모델 내려받는 중', 옛 안내 팝업 머리 '가이드'(`Dimmers/InstructionDimmer`), 서버가 보내는 값 비교용 '감정분석'(화면 글이 아니다 — 예외로 옮길지), 금지어 0건 전체 게이트(기준치 14 → 0)·번역 정리, 대화 기록 삭제 확인 카드 머리 '알림'과 쓰지 않는 옛 팝업 정리.
- **C9(실빌드에서 본, 이 계획 밖의 잘림 — 두 규칙에서 같고 '전'에도 있다)**: 대화 기록 창 툴바의 영어 'Show chat only'가 'Show chat…'으로 잘린다(`ToolBar/ConversationOnly/Label` — 영어 설명서 `docs/manual/en/client/guide.md`가 그 이름을 쓴다; 이름을 줄일지 칸을 늘릴지는 C9), 자비스 탭 고급 '도구 허용'의 긴 줄이 말줄임(한국어 넷 — '마스코트 자신 — …'·'파일 이름 색인 사용 — …'·'범위를 모든 드라이브로 넓히기 — …'·'확인 패널에 "네, 다시 묻지 않기" 버튼 표시 — …', 영어 둘). 둘 다 이 계획이 손대지 않은 글·칸이다.
- **덩어리 3(설명서)**: 설명서의 트레이 메뉴·대화 기록 창·표정·모션 창 절, `tray-menu.png`·`log.png`·표정·모션 창 그림.
- **C9(C5·C6 검토 후속 M1)**: `InlineConfirmCard.AnyOpen`이 설정 창 밖(복제해 다른 창에 붙인) 확인 카드까지 센다 — 이 계획의 표정·모션 창은 씬의 확인 카드(`ConfirmCard/MapConfirm`)를 그대로 쓰고 `InlineConfirmCard.Create`로 복제하지 않아 걸리지 않는다. 범위를 설정 창으로 좁히는 일(`IsChildOf(설정 창)` 또는 적어 두기를 고르게)은 C9.
- **2단계**: 언어를 다시 시작 없이 바꾸기, 대화 기록 삭제 실패의 사유 코드, 잠금 보안. 자동 생성 이름표의 이름을 실측으로 다시 맞추는 것(스펙 §15 — 이 계획은 지은 이름을 쓴다).
- 트레이·위성 배치(7묶음 순서)·새 대화 시작의 확인(사용자 결정 — 확인 없이)·말풍선 대사(공통 §10)·말풍선·입력창 머리 기준 배치·대화 중 모션 쉬기는 손대지 않는다. 금지된 재제안(방화벽 자동 등록, 캐릭터 앱이 서버 켜기, venv·설치 스크립트, 도움말 원본을 깃북으로, PC 음성 웨이크워드, 유휴 30fps, 감정 카드 그림자, 트레이·위성 배치 되돌리기, 여러 기기 동시 출력 대책, 네이버·카카오·공식 검색 API, 이미지 정체 파악의 비전·유료 검색)은 이 단계와 상관이 없다.

## 계획 검증 기록(2026-10-23 — 가벼운 확인과 무거운 확인)

- **시작 상태**: C5·C6 계획 재생의 끝 트리(`c5c6plan/trial/`)를 시작으로 삼았다(`c7c8plan/start/`). C5·C6 구현이 들어와(일곱 커밋 `c4a27fd8^..a09a69ee`) 이 시작 상태를 `git ls-tree a09a69ee`와 블롭 해시로 견줬다(`tools/head_cmp.py`) — 파일 3,591개 가운데 줄끝만 다른 넷(`.ps1`·`.cmd` 셋 — `git archive`처럼 CRLF — 과 게이트 파일 — 작업 트리처럼 CRLF) 말고 모두 같다(커밋에만 있는 것은 C4cd·C5·C6 계획 문서 둘). 그래서 시작 상태는 `git archive a09a69ee` + 게이트 파일 CRLF와 같고, C5·C6 구현이 계획과 다르게 고친 자리는 이 계획이 손대는 파일에 없다. 계획을 쓸 때의 HEAD `014fb9cd`(서버 테스트 `tests/manager/test_routes_lora_merge.py` 한 파일 — 이 계획이 손대지 않는다)와 견줘도 다른 것은 그 한 파일뿐이다. 번역 표 `report` `OK`·`missing client` `[]`(캐릭터 앱 1028개·관리 패널 1702개), 정적 게이트 `위반 57건 · 기준치 50건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`, `scripts/i18n`·`scripts/ui` `277 passed, 3 skipped`, 관리 패널 정적 테스트 209 통과.
- **앞 단계가 넘긴 것 대조**(조정자가 적은 자리를 시작 상태에서 그대로 찾았다): 도움말 요약본 트레이 절(옛 이름 다섯 — 게이트 예외 둘 `old-mascot-visible`·`old-quiet-mode`), 대화 기록 창 삭제 확인 글 셋(게이트 기준치 `haeyo` 셋 — 씬 글 하나·코드 글 둘), 옛 새 대화 확인 카드 상수(`NewConversationRequest.ConfirmBody` — 옛 베이커 둘이 대조, 기준치 `old-log-window`), 일반 탭 방해 금지 안내(`QuietCardsBinder.DndHintText` — `QuietHotkeyUiBaker`가 구워 대조, 기준치 `old-snooze`; 영어가 고정 높이 66px 칸에서 말줄임 — 같은 카드 묶음의 단축키 안내(44px)는 C5·C6 실빌드 캡처 `s_ko_04`·`s_en_04`에서 한국어·영어 모두 첫 줄 끝 '…'로 잘려 있었다), 자비스 탭 빈 실행 기록(`JarvisTabController`의 `"—"` 두 곳 — 원격 경고·허용 목록의 `"—"` 자리는 그대로), 관리 패널 `client_screens.js`의 `NEXT_CLIENT_SCREENS`와 그 정적 테스트 셋, 표정·모션 창 확인 카드(`ConfirmCard/MapConfirm` — 가로 묶음, 본문 글자 색 빨강 `{r: 1, g: 0.373, b: 0.341}`·형제 차례 ConfirmText → ConfirmOk → ConfirmCancel), 진단 글(`CharacterLoader`·`VrmCharacterLoader`의 `Diagnostics.Add` 열아홉 자리와 그 낱말로 콘솔 요약을 고르는 `CharacterHost.SummaryKeys`), 표정·모션 창·캐릭터 저장 실패 글의 합니다체·금지어(게이트 기준치 열여덟 — Task 4·5·6이 모두 고친다; 남는 열넷은 대화 실패 안내 열·'VAD 모델 내려받는 중' 둘·'감정분석'·'가이드'). 자비스 `open_tab`의 숨은 탭 결과(성공으로 적힘)와 서버의 오류 코드 처리(`Core/jarvis/turn.py`의 `_tool_result_payload`가 오류 글을 그대로 넘기고 `say.py`의 `failure_reason`이 모르는 코드면 한국어 결과의 첫 마디).
- **한글 줄바꿈 흉내(Task 1의 근거)**: 씬의 줄바꿈 TMP 글(프리팹 인스턴스 펼침 — 기본·고급 화면, 꺼진 오브젝트 포함)을 그 글 칸(RectTransform·LayoutElement·레이아웃 그룹)과 글꼴(동적 SDF 셋 — 글자 폭은 글꼴 파일의 메트릭)으로 옛·새 규칙의 줄 나눔을 흉내 냈다(`tools/tmpwrap.py`·`tools/wrap_scan.py` — TMP의 끊는 자리: 띄어쓰기·zero-width space·'-'·soft hyphen, 옛 규칙은 한글 글자 사이 어디서나; 영어는 번역 표 글로 같은 칸). 새 규칙이 줄을 늘려 높이가 고정된 칸을 넘는 곳은 그래픽 '비스듬한 면 선명하게(이방성 필터링)' 하나다(폭 200px·높이 50px — 두 줄 → 세 줄). 안내 칸 여덟은 새 규칙에서도 한국어 줄 수가 같지만 지금 이미 넘치는 것이 있다 — 영어 알림 거르기(세 줄)·방해 금지(네 줄)가 66px 칸, 단축키 안내가 44px 칸에서 한국어·영어 모두(흉내 두 줄 48px — 실빌드 캡처도 첫 줄 끝 '…'), 영어 감정 이미지 안내(세 줄)가 44px 칸, 표정·모션 창 모션 고르기 안내(옛 글 세 줄)가 44px 칸을 넘는다; Task 4·5가 글을 바꾸면 줄 수가 또 달라지므로 칸이 글을 따라 커지게 했다(`FitTexts` — 빈 목록 안내 셋은 지금 빈 글이라 흉내에 없다). 24px 제목 줄들의 '넘침'은 두 규칙에서 같은 한 줄 값(흉내의 줄 높이 셈)이라 규칙과 상관이 없다. 흉내는 어림이라 실빌드 대조(Task 8 Step 5·6·Task 9)가 최종 판정이다.
- **재생**(`replay.py`, 위 시작 상태에 Task 0부터 차례로 — 파일을 바이트 그대로 읽고 쓴다; 베이크 Step은 흉내 `tools/bake_sim_c7c8.py` — 실제 베이크가 아니라 글자 표의 글만 바꾼다): 편집 225곳·새 파일 16개(`.meta` 8 포함)·채움 5번 — 모든 '바꾸기 전'이 그 시점에 줄 단위로도 글 조각으로도 정확히 한 번 나왔고(앞뒤 빈 줄로 시작·끝나는 블록 없음) 역슬래시-u가 든 블록은 없다(도우미 셋을 포함한 계획 전체에도 없다 — `tools/bs_u_scan.py`). 번역 표: 캐릭터 앱 1028(시작) → 1028(Task 0 +0 −0) → 1028(Task 1 +1 −1) → 1028(Task 2 +10 −10) → 1028(Task 3 +2 −2) → 1027(Task 4 +14 −15) → 1078(Task 5 +61 −10) → 1048(Task 6 +0 −30) → 1048(Task 7 +0 −0), 관리 패널 1702(모든 Task 그대로). 정적 게이트 기준치 50 + 예외 7(C5·C6 끝 — Task 0·1 그대로) → 43(Task 2) → 37 + 예외 5(Task 3 — 도움말 요약본 트레이 절의 예외 둘이 고쳐짐) → 29(Task 4) → 26(Task 5) → 14(Task 6) → 14(Task 7). Task 끝마다 `missing client` `[]`·`report` `OK`·게이트 새 위반 0, Task 1 끝의 TMP 설정 값 `1`, Task 2 끝의 `OpenPassword` 찾기 없음, Task 6 끝의 찾기 한 줄(`CharacterUiModel.cs`의 옛 배지 주석) — 계획의 Expected와 같다. 마지막 재생(무거운 확인이 고친 것까지 — 아래)은 계획의 pytest 줄도 돌았다: 준비·Task 8의 `scripts/i18n`·`scripts/ui` `277 passed, 3 skipped`, 관리 패널 정적 테스트 준비 209·Task 2 빨강 `3 failed, 206 passed`·초록 209·Task 8 209(이 계획이 고친 관리 패널 테스트 포함). 베이크 흉내는 씬 1곳(Task 1)·씬 13곳과 프리팹 1곳(Task 4)을 바꿨고 글자 표와 같은 글인지 `--check-spec`이 봤다(`SettingsLayoutSpec`에 없는 새 글·옛 글 0).
- **Task 0을 맨 앞에 끼우기**: Task 0의 무대(`stage/t0` — `tools/patch_t0.py`)를 앞에 두고, 같은 파일을 다시 고치는 뒤 무대 다섯 파일(Task 3의 `GuideSummaryTextTests`·`JarvisTabController`, Task 7의 `UiDebugArgs`·`UiDebugArgsTests`·`UiRuntimeBootstrap.DebugArgs`)을 3방향 병합으로 Task 0 위로 옮겼다(`tools/rebase_stages.py` — `git merge-file`, 충돌 0; Task 3의 트레이 절 테스트가 Task 0의 `SummaryText`를 쓰게 한 것만 손으로 — `tools/fix_t3_after_t0.py`). 접은 검토 후속은 그 Task의 무대에 더했다(M8 — `tools/patch_t4_m8.py`, M2·M7 — `tools/patch_t6_m2m7.py`). 모든 '바꾸기 전'은 그 뒤 다시 만든 계획으로 처음부터 재생했다(위).
- **끝 상태 대조**(컴파일 대신이 아니다): 재생 끝 상태가 무대 원본(새 파일·고친 파일 78개)과 파일 단위로 같다(`tools/final_cmp.py`), 같은 파일을 여러 Task가 고친 곳은 앞 Task의 줄이 뒤 사본에 있다(`tools/carry_check.py` — 알린 한 곳은 Task 4가 일부러 늘린 `SettingsLayoutSpec` 머리 주석 한 줄: Task 1의 '글 높이 맞춤도 여기 둔다'에 C7·C8 글자 표를 이어 썼다), 이 계획이 만들거나 고치는 형식(무대 파일에 선언된 모든 형식 — 중첩 포함)과 그 파일들이 부르는 프로젝트 형식 172개의 `형식.멤버` 참조가 모두 선언을 찾는다 — 끝 상태뿐 아니라 Task 하나하나가 끝난 상태(`snap/tN`)마다(`tools/xref.py` — 알린 한 줄 `_ws.Options.KeepAliveInterval`은 BCL `ClientWebSocket.Options`가 `CharacterUiModel` 안의 같은 이름 중첩 형식에 걸린 것으로 시작 상태에도 같다), 고친·새 C# 파일 66개의 괄호 짝이 맞다(`tools/cs_balance.py`), 새 `.meta` GUID 여덟이 저장소(시작 상태·실제 작업 트리)의 GUID 1,891개와 겹치지 않는다(`tools/guid_check.py`).
- **테스트 수**(파일에서 센 것 — `tools/nunit_count.py`·`tools/test_delta.py`): Task 0 — `GuideSummaryTextTests` 1 → 2(도우미의 약속), `SettingsFooterModelTests` 8 → 10, `ConfirmTextTests` 5 → 6, `UiDebugArgsTests` 16·`CharacterViewSnapshotTests` 9 그대로(이름 목록·주석)(+4); Task 1 — `TextFitRulesTests` 5(새)·`HangulLineBreakTests` 3(새), `SettingsLayoutSpecTests` 33 그대로(기대만 고침)(+8); Task 2 — `TrayMenuModelTests` 28 → 30, `StatusLightLabelsTests` 14·`PureUiTextDumpTests` 1 그대로(+2); Task 3 — `JarvisMascotActionsTests` 45 → 47, `SettingsTabNamesTests` 46 → 51, `LogLiveViewTests` 10 → 11, `GuideSummaryTextTests` 2 → 3, `AudioDeviceMatchTests` 6·`PureUiTextDumpTests` 1 그대로(+9); Task 4 — `SettingsLayoutSpecTests` 33 → 35, `LogDeletePromptTests` 11 → 12, `NewConversationRequestTests` 15 → 17(새 대화 흐름 — M8), `SceneTextSourcesTests` 2 → 3(+6); Task 5 — `MappingNamesTests` 6(새)·`MappingWindowModelTests` 6(새), `CharacterUiModelTests` 36 그대로(+12); Task 6 — `MappingWindowModelTests` 6 → 7(부위 영어 — M7), `CharacterUiModelTests` 36 그대로(옛 출처 배지 단언만 지움)(+1); Task 7 — `UiDebugArgsTests` 16 → 18, `UiTextDumpModelTests` 4 → 5(+3). 합계 +45. 각 Task의 필터 수(`total=…`)는 그 필터 클래스의 수를 더한 것이다(빨강 Step의 실패 수·까닭은 무거운 확인에서 실제로 돌린 수다 — 아래 'Task별 빨강·초록').
- **기본 화면 금지어 어림**: 새 글(트레이 이름·자비스 결과·대화 기록 창 안내·도움말 요약본·표정·모션 창 글 모두)은 정적 게이트(번역 표 전체 + 요약본·자비스 결과)가 금지어 0·옛 이름 0·해요체를 본다(각 Task 끝 새 위반 0, 표정·모션 창 글 상수는 EditMode `MappingWindowModelTests`도). 실빌드 글 쏟기의 0건은 무거운 확인이 봤다(아래 '금지어 '전' → '후'').
- **개인정보**: 계획 글에 실제 주소·이 PC의 사설 주소·장치 이름이 없다(예시 주소는 `192.0.2.x` — 이 계획은 주소를 쓰지 않는다).
- **무거운 확인(스크래치 사본 — 계획 블록 그대로)**: 사본 프로젝트·빌드(정션 `%TEMP%\omac8`·`%TEMP%\omac8b`)에서 Unity 6000.3.5f2 batchmode를 하나씩, affinity 0xF·BelowNormal(자식 포함)로 돌렸다. 각 Step의 상태는 계획 블록을 사본 저장소(`vwork/`)에 그 Step까지 재생해 만들었다(`vreplay.py` — 가벼운 재생과 같은 규칙, Task 1·4는 흉내 대신 실제 베이크 결과). 실빌드는 제품 이름 'OpenMascotAI C7C8 Check'·스크래치 포트 47545·`-panelports 47990-47993`, 아무것도 누르지 않았다; 끝에 그 이름의 LocalLow·레지스트리 키(실빌드·에디터)·확인용 설정만 지웠다(사용자 앱의 키·폴더는 있는지만 봤다 — 둘 다 그대로).
- **준비**: EditMode 기준선 B = 3587(통과 3584·실패 1 `OrtUnityEnvTest.GetOrtLibPathExists`·건너뜀 2, 4분), `scripts` `277 passed, 3 skipped`, `[]`·`[]`, `report` `OK`, 게이트 `위반 57건 · 기준치 50건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`, 관리 패널 209; 시작 빌드 성공(6분)·`boot.config` bitblt 줄; '전' 세트 `shown` b_ko 18·ba_ko 21·bl_ko 2·bm_ko 2·bc_ko 10·bal_ko 3·be_en 8·bl_en 2·bm_en 2·bal_en 3, 투명 창 검사 모두 통과, `Exception` 0.
- **Task별 빨강·초록(실제 수 — 계획의 Expected를 이 수로 고쳤다)**: Task 0 빨강 `CS0103` `SettingsCloseStep`·`CS0117` `CloseStep`·`AllowClearStale` → 초록 43/43, 물림 확인(본문을 되돌린 사본) `total=2 passed=1 failed=1`(`Summary_NamesTheSaveModel_LikeTheScreen`)·되돌림 `True`. Task 1 빨강 `CS0103`·`CS0117`(+ 뒤따르는 `CS8130`·`CS1503`) → 굽기 전 41/39/2(이름 그대로) → 실제 베이크(SelfCheck 씬 글자 92곳·프리팹 3곳, 바뀐 파일은 씬 하나 `1 file changed, 1 insertion(+), 1 deletion(-)`, 두 번째 굽기 멱등) → 41/41. Task 2 빨강 `total=45 passed=14 failed=31`(트레이 26·상태등 4·순수 글 1)·관리 패널 `3 failed, 206 passed` → 초록 45/45·`OpenPassword` 없음·관리 패널 209(`OpenAtTab` 고침 뒤 다시 돌려 같은 수). Task 3 빨강 `CS0117` → 119/119. Task 4 빨강 `CS0117` → 굽기 전 67/64/3(이름 그대로) → 실제 베이크(SelfCheck 씬 105곳·프리팹 4곳, 씬 `56 (+25 −31) — 13곳`·프리팹 `2 (+1 −1)`, 둘 다 멱등) → 67/67; 흉내 베이크와 견주면 프리팹은 같고 씬은 YAML 꼴(긴 글을 여러 줄로 감기·`\xB7`·`\n` 이스케이프)만 다르다 — 글은 같다. Task 5 빨강 `CS0103`·`CS0117`(+ `CS0246`·`CS1503`) → 48/48. Task 6 49/49·찾기 한 줄(`FitRowButtons` 뒤 다시 같은 수). Task 7 빨강 `CS1061`(`AddOverflow` — 인스턴스 메서드)·`CS0117` → 23/23.
- **Task 8(끝 상태)**: EditMode 전체 `total=3632 passed=3629 failed=1 skipped=2`(B+45, 실패는 준비와 같은 Ort 하나, 3분); 순수 글 내보내기 575항목·글 566종·표지 없는 줄 0, `tray` 금지어 0(전체 8건은 모두 `chat` — 대화 실패 안내, C9 몫)·넘친 글 0; `scripts` `277 passed, 3 skipped`·`[]`·`[]`·`report` `OK`(pending 0·keep 71)·게이트 `위반 19건 · 기준치 14건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`·관리 패널 209; 바뀐 파일은 씬·부위 줄 프리팹·TMP 설정과 관리 패널 셋뿐; Win64 빌드 성공(errors 0·warnings 2, 1~2분)·bitblt 줄. 실빌드 스물셋(한국어 새 규칙 8·옛 규칙 7·영어 8): `shown` 수 모두 `--expect`대로, 투명 창 검사 모두 통과(거의 검은 비율 0.417 → 0.199~0.474), `Exception` 0, 로그 `$OK` 있음·`$BAD` 없음, c7c8check 모두 0. 닫기 확인(I2) 로그 넷이 그대로(펼침 — 하단 버튼 숨김 / Esc 뒤 — 접힘·창 열림·하단 버튼 보임 / ✕ 뒤 — 펼친 채 닫힘 / 다시 연 뒤 — 접힘·하단 버튼 보임). 옛·새 규칙 넘친 글 대조는 일곱 화면 모두 '이 파일에만 0·다른 파일에만 0' — 새 규칙이 넘침을 늘리지 않았다(남은 넘침은 C9 줄의 자비스 고급 넷뿐 — 두 규칙에서 같다).
- **금지어 '전' → '후'(실빌드 글 쏟기)**: 설정 창 기본 0·0 → 0·0, 대화 기록 창 0·0 → 0·0, 표정·모션 창 기본 29·28(`dev-file` — 줄의 `….motion3.json`·`….exp3.json`, '매핑' 1) → 0·0(C8), 확인 카드 0 → 0·0, 실패 알림 0·0 → 0·0, 우클릭 메뉴 — → 0·0; 고급 보기는 검사 대상이 아니다 — 설정 창 121 → 121·121(개발자 도구 116·그래픽 5 — 같은 자리), 표정·모션 창 고급 0·0.
- **무거운 확인이 고친 계획**(고친 뒤 마지막 재생·Task 2·6·7 사슬·Task 8 전부를 다시 돌렸다 — 위 수): ① 그래픽 '세부' 카드·알림 거르기 안내·감정 이미지 안내는 고급 보기 줄이라 기본 보기 글 쏟기에 없다 — 그 검사(`--where-has`·`--no-overflow-path`)를 고급 보기 실행(`sa_ko`·`sa_en`)으로 옮기고 그림 이름·점검표를 고쳤다. ② 빈 실행 기록의 "아직 없어요"는 빈 허용 목록도 쓰는 글이라 `--where-has`가 '전'에서도 통과한다 — 옛 표시 "—"를 글 통째로 찾는 `--where-lacks-exact`(c7c8check 새 선택지 — '전' `ba_ko`에서 1, '후' 0)를 더했다(그 카드는 그림 둘 사이라 그림에는 없다). ③ 부위 줄 영어 [Motions...] 잘림 → Task 6 `FitRowButtons`(위 '정한 것'), `ma_ko`·`ma_en`에 `--no-overflow mapping`. ④ 닫기 확인 그림이 앞 미리보기의 대화 기록 창에 가림 → Task 2 `OpenAtTab` → `OpenOrFocus`(위 '정한 것'). ⑤ Task 1·4 베이크 diff 줄 수, Task 5·7 빨강의 오류 번호, 준비 Step 9의 '전' 그림 설명(잘린 것은 방해 금지·단축키 — 알림 거르기는 고급 보기 줄)을 실제대로.
- **다시 돌려 보는 도구**(검토용, 저장소 밖): 스크래치 `c7c8plan/` — `start/`(시작 상태)·`stage/tN/`(Task별 고친 파일 원본)·`new/`·`fills/`·`tmpl/`(계획 조각)·`tasks.json`·`guids.txt`·`numbers.json`·`build.py`(→ `plan.md`)·`tools/mkedits.py`(무대 차이 → 편집 묶음 — 파일 끝 삭제 묶음을 고쳤다)·`replay.py`(→ `trial/`·`snap/tN/`·`replay.log`)·`tools/quick.py`(번역·게이트·베이크 흉내)·`tools/bake_sim_c7c8.py`·`tools/head_cmp.py`(커밋 대조)·`tools/start_check.py`·`tools/tmpwrap.py`·`tools/wrap_scan.py`·`tools/scene_layout.py`·`tools/rects.py`·`tools/prefab_texts.py`·`tools/test_delta.py`·`tools/patch_t*.py`(무대 만들기)·`tools/bs_u_scan.py`·`tools/final_cmp.py`·`tools/carry_check.py`·`tools/xref.py`·`tools/guid_check.py`·`tools/cs_balance.py`·`tools/nunit_count.py`·`tools/plan/`(계획 글의 도우미 `c7c8unity.ps1`·`c7c8run.py`·`c7c8check.py`); 무거운 확인 — `vbase/`(시작 상태 + 추적하지 않는 클라이언트 파일)·`vwork/`(사본 저장소)·`vreplay.py`(`tools/make_vreplay.py`가 `replay.py`에서 만든다)·`vhelp.ps1`·`h_chains.ps1`(Task별 사슬)·`run_chain.ps1`·`h_prep_*.ps1`·`h_t8_full.ps1`·`h_t8_runs*.ps1`(`tools/mk_heavy.py`가 계획 Task 8 블록에서 만든다)·`h_rerun.ps1`·`tools/v_diff.py`·`realbake_t1/`·`realbake_t4/`, 결과 `h_*.out`·`vreplay_*.log`, 캡처·글 쏟기 `c7c8out/`(`before/`·`after/`·`after_v1/` — 고치기 전 첫 실행·`pure/` — 커밋하지 않는다: 바탕화면이 비친다).
