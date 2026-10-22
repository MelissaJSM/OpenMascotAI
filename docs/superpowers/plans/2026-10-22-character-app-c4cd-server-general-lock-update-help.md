# 캐릭터 앱 사용자 중심 UI C4c·C4d — 탭별 기본 화면: 서버 연결·일반·잠금(C4c)과 업데이트·도움말·정보·개발자 도구(C4d), C4b 검토 후속 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 캐릭터 앱(`OpenMascotAI_Client`) 덩어리 2의 네 번째 단계 나머지 두 조각(스펙 §11의 4 — C4c·C4d)을 한 계획으로 한다(무거운 Unity 확인을 한 번만 돌리려고): 설정 창 **서버 연결·일반·잠금 탭(C4c)**과 **업데이트·도움말·정보·개발자 도구 탭(C4d)**의 기본 화면을 스펙 §3-5~§3-8대로 확정하고 문구를 고친다. 서버 연결 탭 — 칸 이름 '서버 IP' → '서버 주소'(빈칸 안내 "비워 두면 이 컴퓨터"), '접속 토큰' → '접속 코드'와 안내 "다른 컴퓨터의 서버에 붙을 때만 넣어요. 서버 PC 관리 패널 '기기 연결'에서 만든 코드를 붙여 넣으세요."(씬 글과 런타임 글을 같게), 형식 안내 "접속 코드는 …", '서버 포트 번호' → '포트 번호'(고급 — 빈칸 "비워 두면 3545"), 상태 줄 첫 글 '확인중..' → '확인 중…', 그래픽카드 카드(고급) — "그래픽카드 0 · 이름"·"사용률 37%"·역할 이름을 쉬운 말로(대화 모델·목소리·감정 분석·음성 인식 — 옛 'LLM·TTS'·'자동 선택(기본 GPU)'·'부하'), 기다림 글 "서버에 연결되면 보여요", '서버 재부팅' 카드·버튼 → '서버 다시 시작'과 확인 글 해요체. 일반 탭 — 카드 머리 '창 배율' → '창 크기'·'알림 설정' → '알림 읽어 주기'·'사용자 감정인식 설정' → '내 감정', 칸 이름('Windows를 켜면 함께 켜기'·'마이크·리얼톡을 지난번 상태로 켜기'·'화면 읽는 해상도'(선택지 낮음·보통·높음·최고 — 옛 Low…Ultra, 저장값은 그대로)·'화면 보는 간격'(값 "10초" — 옛 "10.0s")·'볼 화면'·'캡처에 캐릭터·창 포함'·'읽어 줄 알림'(선택지 끔·Windows 알림·카카오톡 + Windows 알림)·'감정 상태 함께 보내기'), 리얼톡 카드 첫 설명 한 줄(기본)과 '내 감정' 카드 안내 줄(고급), 맨 아래 '설정 초기화' 줄·확인 카드 글 해요체(지워지는 것 '캐릭터 앱 설정' — 옛 '클라이언트'), 단축키 등록 실패 안내의 '기타 탭' → '일반' 탭. 잠금 탭 — '화면 잠그기'·[잠그기]·'앱을 켤 때 잠그기'·확인 글·'비밀번호 바꾸기' 카드(칸 이름·빈칸 안내·[바꾸기])·잠금 화면과 결과 글·복구 안내를 해요체로(**잠금 동작은 그대로** — 기본 비밀번호가 보이는 문제는 2단계 잠금 보안). 업데이트 탭 — '지금 버전'·[새 버전 확인]·[바뀐 점 보기 ↗]·'앱을 켤 때 새 버전 확인' 등 관리 패널 업데이트 탭과 같은 이름, 확인 실패는 쉬운 말 둘("아직 올라온 새 버전이 없어요" — 404·이 앱의 zip이 없는 릴리스, "새 버전 정보를 가져오지 못했어요. 인터넷 연결을 확인해 주세요.")과 원문은 '▸ 자세히'에만, 카드 맨 아래 "서버도 같은 버전으로 맞춰 주세요(서버 PC 관리 패널의 '업데이트' 탭).", 업데이트 창 진행 글 해요체. 도움말 탭 — 내장 요약본을 지금 화면에 맞게 다시 쓴다(탭 11개·'고급 설정 보기'·관리 패널 홈 [시작]·접속 코드 — 금지어 없이, 본문은 지금처럼 한국어 설명서 말투), 불러오는 중 글, 검사 인자 `-guidebuiltin`. 정보 탭 — 관리 패널 정보 탭과 같은 차례(배너 → 이름과 버전 → 소개 한 줄 → 링크 넷 사용설명서·GitHub·새 버전 받기·문의 → 개발자 표기 "개발: 멜리사J (MelissaJSM)" → 라이선스 두 줄 → '▸ 사용한 라이브러리' 접힘), 개인 연락처는 '문의' 링크로만(옛 주소 줄 숨김), 배너 그림을 캐릭터 앱 전용 문구로 다시 뽑는다(옛 "모든 AI 추론은 로컬 GPU에서"·칩 "Client · Unity 6"). 개발자 도구 탭(고급 전용) — 맨 위 경고 한 줄(기록에 대화 내용이 섞인다), 카드 '로그' → '앱 기록', 거르기 Verbose·Log·Warn·Error → 자세히·일반·경고·오류, '화면 바운즈' → '화면 영역', '히트 파츠' → '마우스 아래 부위', `TryGetComponent`(C3 검토 후속 M11 — C4a가 넘긴 자리). 트레이·우클릭 메뉴의 '가이드'·'About me' → '도움말'·'정보'(탭 이름과 같게 — 나머지 트레이 이름은 C7). 끝 기준: 여섯 탭(서버 연결·일반·잠금·업데이트·도움말·정보)의 기본 화면(고급 끔) 글 쏟기에서 한국어·영어 금지어 0건(스펙 §11의 4 — 개발자 도구는 고급 전용 탭). 그 앞에 **Task 0**에서 C4b 코드 검토의 후속(승인 — 자비스 탭 기본 화면 맨 위에 '자비스 모드'가 두 번 보이던 것(중요), 파일 색인 하위 칸이 색인을 꺼도 잠기지 않던 것, 내 목소리 [보정] 실패 글이 서버 코드와 상관없이 늘 '잠시 뒤 다시'이던 것, 견본 이름이 두 곳에 따로 적힌 것, 사실과 다른 주석 둘)을 커밋 둘로 따로 고치고 확인한다(C4b 끝 빌드로 '전', 고친 빌드로 '후' 자비스 탭 그림).

**Architecture:** Task 0은 C4b 검토 후속 — 자비스 탭(`GUI/SettingsUi/JarvisTabController` — 모드 구역의 코드 머리를 지우고, 마스터에 딸린 하위 칸 잠그기를 도우미 `ChildGroup` 하나로 일반화해 묻기 세부와 파일 색인 범위가 같이 쓴다, `JarvisTabNames`는 `Settings/RowTemplateSource`의 별칭), 내 목소리 [보정] 실패 글(`Settings/SoundMicText.CalibrateFailed` — 서버 코드마다 할 일, 한국어·영어 EditMode 테스트), 주석 둘(`SettingsViewFilter.InsertCodeAdvancedHeader`의 한계·`SettingsLayoutSpec.VadMissingText`). C4c·C4d의 판정·문구는 순수 어셈블리(EditMode): 새 `Settings/GeneralTabModel`(리얼톡 첫 설명·'내 감정' 안내·화면 읽는 해상도의 자리 ↔ 저장값·간격 글), 새 `Settings/LockText`(잠금 화면·비밀번호 바꾸기·복구 글), 새 `Layout/AboutText`(이름과 버전·소개·링크 줄), `Server/Protocol/AccessTokenRules`·`Layout/GpuCardFormat`·`Layout/CaptureHotkeyRules`·`Layout/StatusLightLabels`(C4c 글), `Intro/Model/UpdateTabModel`(확인 실패 둘 + `Detail`·서버 안내)·`UpdateFlowModel`·`ReleaseFeed`(클라이언트 zip이 없는 릴리스를 따로 알림)·`Layout/DetailToggleModel.FoldHeader`·`Diagnostics/DebugTabModel`·`Settings/UiDebugArgs.GuideBuiltIn`·`Layout/TrayMenuModel`(C4d 글). 씬은 손으로 고치지 않는다 — 글자 표 `Settings/SettingsLayoutSpec`(씬 글자 49곳·카드 머리 5·드롭다운 선택지 2·행 라벨 1, 새 표 `LabelWidths` — 글 칸 너비 1)를 고치고 베이커에는 그 글 칸 너비 단계 하나만 더한 채(`Editor/SettingsLayoutBaker` — 계획 확인의 실빌드 그림에서 새 이름 하나가 옛 칸에서 글자 사이로 갈라진 것을 찾았다) 스크래치 사본에서 `SettingsLayoutBaker.Bake → SettingTabOrderBaker.Bake`로 구워 씬만 옮긴다(옛 행·탭 베이커는 돌리지 않는다). 런타임(Assembly-CSharp): `GUI/SettingsUi/AccessTokenRow`(칸 이름 = 표의 글), 새 `GUI/SettingsUi/GeneralTabLines`(일반 탭 안내 줄 둘), `SettingsBindingInstaller`(화면 읽는 해상도를 자리로 묶기·간격 글), `GUI/Lock/LockController*`·`UiRuntimeBootstrap.Tabs`(잠금·다시 시작 글), `Intro/UpdateChecker`·`IntroFlowController`·`GUI/SettingsUi/UpdateTabController`(아직 없음 판정·'▸ 자세히'·서버 안내 줄), `GUI/Guide/GuideDocument`·`GuideViewer.Sections`(불러오는 중 글·`-guidebuiltin`·요약본), 새 `GUI/SettingsUi/AboutTabView`(정보 카드 다시 늘어놓기·라이브러리 접기), `DebugTabController`(경고 줄·`TryGetComponent`), `GUI/Widgets/DetailToggle.DrawsSmallGlyphs`. 관리 패널은 같은 이름 둘만(`OpenMascotAI_Server/Ui/web/js/client_screens.js` — 캐릭터 앱 화면 표의 '서버 주소'·'Windows를 켜면 함께 켜기'). 배너는 `docs/brand/generate.py about-client`(새 모드)로 다시 뽑는다. 실빌드 확인은 확인용 빌드(제품 이름 `OpenMascotAI C4cd Check`)·스크래치 포트 47545·`-panelports 47990-47993`·`-uitextdump`·`-guidebuiltin`으로 여섯 탭의 기본·고급 × 한국어·영어 글을 모아 금지어를 센다. 스펙: `docs/superpowers/specs/2026-10-16-character-app-ui-design.md` §3-5~§3-8·§4·§5·§8-5·§8-6·§9·§10·§11 C4·§13·§14(16), 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §3·§4·§5.

**Tech Stack:** Unity 6000.3.5f2(C# — 순수 asmdef `OpenMascotAI.Layout`·`OpenMascotAI.Settings`·`OpenMascotAI.Intro`·`OpenMascotAI.Server.Protocol`·`OpenMascotAI.Diagnostics` + Assembly-CSharp의 GUI, IL2CPP Win64), NUnit EditMode, Python 3.13(conda `ProjectLucia` — `scripts/i18n` 번역 도구, `scripts/ui` 정적 게이트, 확인 도구 `c4cdrun.py`·`c4cdcheck.py`, 배너 생성기 `docs/brand/generate.py` — Pillow + Chrome/Edge 헤드리스), 관리 패널 정적 테스트(pytest), PIL(캡처).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. **C4b 계획(`docs/superpowers/plans/2026-10-17-character-app-c4b-sound-jarvis.md`)을 구현한 커밋 HEAD `98589b0b`(C4b 일곱 커밋 `ee9adc1a..98589b0b`) 또는 그 뒤의 커밋에서 시작한다.** 확인: `Test-Path OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs, OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VadCardView.cs`가 모두 `True`이고 `Test-Path OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/GeneralTabModel.cs, OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs`가 모두 `False`(이 계획을 아직 하지 않았다 — `True`면 누가 이미 한 것이니 멈추고 보고한다). 시작 전에 `git status --short`에 이 문서(아직 커밋하지 않았다면 `?? docs/superpowers/plans/2026-10-22-character-app-c4cd-server-general-lock-update-help.md`)와 추적하지 않는 `result.json`(있다면) 말고는 없어야 한다(다른 일의 미커밋 변경이 이 계획의 커밋에 섞이지 않게 — 관리 패널 쪽 일이 `OpenMascotAI_Server/`·`scripts/ui`를 고치는 중이면 그 커밋이 끝날 때까지 기다린다). 이 계획이 고치는 `scripts/` 파일은 `scripts/ui/client_copy_gate.json`(Task 5의 예외 둘과 도구 `--prune`)뿐이다 — 정적 게이트·번역 도구의 코드는 고치지 않는다. 관리 패널 쪽은 `OpenMascotAI_Server/Ui/web/js/client_screens.js`·`OpenMascotAI_Server/tests/manager/test_web_ui_static.py`·관리 패널 번역 표(도구)만(Task 3).
- 이 계획의 모든 '바꾸기 전' 글은 HEAD `98589b0b`의 `git archive`(정적 게이트 파일만 작업 트리처럼 CRLF — 아래)에 Task 0부터 차례로 적용하며 그 시점에 파일 안에서 줄 단위로도 글 조각으로도 정확히 한 번 나오는 것을 스크립트로 확인했다(아래 계획 검증 기록). **그 뒤 다른 일이 같은 파일을 고쳤으면 '바꾸기 전'이 맞지 않을 수 있다 — 실행 전에 각 Task의 '바꾸기 전'을 실제 글에서 한 번 더 확인하고, 맞지 않으면 짐작해 고치지 말고 그 자리의 실제 글을 보고 '바꾸기 전'만 실제 글로 맞춘다(바꾼 뒤의 뜻은 그대로) — 판단이 서지 않으면 멈추고 보고한다.** 같은 파일의 편집은 적힌 순서대로(위에서 아래로) 한다 — 뒤 편집의 '바꾸기 전'은 앞 편집이 끝난 글 기준이다. 새 파일은 처음부터 끝까지 블록 그대로 쓴다(고친 파일을 통째로 다시 쓰지 않는다).
- **줄끝**: 저장소는 LF(`.gitattributes` `* text=auto eol=lf` — `.ps1`·`.bat`·`.cmd`만 CRLF)이고 이 계획의 블록도 LF다. 그런데 이 PC에서 정적 게이트 `scripts/ui/check_client_copy.py --prune`은 `scripts/ui/client_copy_gate.json`을 **CRLF로 다시 쓴다**(파이썬 `write_text`) — 지금 작업 트리의 그 파일도 C4b의 `--prune` 뒤라 CRLF다(`git ls-files --eol`에 `w/crlf`; git은 커밋 때 LF로 맞추므로 저장소는 LF). Edit 도구는 CRLF 파일에서 LF 블록을 찾지 못한다(C4b 구현 때 생긴 일). 그래서 그 파일을 손으로 고치는 단 한 곳(Task 5 Step 7)은 고치기 바로 앞(Step 6)에 줄끝을 LF로 되돌리는 명령을 돈다. `git add` 때 'CRLF will be replaced by LF' 꼴의 경고가 나올 수 있다 — 괜찮다. 다른 파일은 도구가 LF로 쓴다(번역 도구는 `newline="\n"`, 베이커·Unity는 LF). Git Bash의 `grep`은 CR을 숨겨 줄끝 확인에 쓰지 않는다 — `git ls-files --eol <경로>`로 본다.
- 표기: "편집 `경로`" = Edit 도구로 '바꾸기 전'을 '바꾼 뒤'로(여러 줄이면 묶음 전체가 한 번에 맞아야 한다), "새 파일 `경로`" = Write 도구로 그 내용 그대로, "채움 `이름`" = 저장소 밖(스크래치 폴더)에 그 이름으로 Write한 뒤 번역 도구 `fill client`에, "웹 채움 `이름`" = 같은 꼴로 `fill web`(관리 패널 번역 표)에 넘긴다.
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY` — PowerShell `$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"`) — 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`. **번역 도구(`scripts/i18n/i18n_scan.py`)·정적 게이트(`scripts/ui/check_client_copy.py`)는 환경 변수 `PYTHONIOENCODING=utf-8`을 주고 돌린다**(이 PC의 cp949 콘솔에서 '−' 출력 때 멈춘다 — PowerShell `$env:PYTHONIOENCODING = "utf-8"`를 한 번 해 둔다). 관리 패널 테스트는 `OpenMascotAI_Server` 폴더에서 돈다(그 폴더의 `pytest.ini`).
- **번역 표(`OpenMascotAI_Client/Assets/Resources/Localization/en.json`·관리 패널 `OpenMascotAI_Server/Ui/web/i18n/en.json`)는 도구로만 바꾼다**(손 편집 금지). 글이 코드·씬에서 바뀌는 자리(Task 0a·0b, Task 1~6)마다 `sync`를 한 번 돈다(남은 옛 항목을 지우고 새 키를 빈 영어로 넣는다) — 그다음 `fill client`(Task 3은 `fill web`도)로 영어를 채운다. `fill`은 이미 있는 키의 영어도 덮어쓴다(Task 3이 그래픽카드 카드 머리의 영어 'Server GPU'를 그렇게 고친다). 확인은 `missing client`·`missing web`이 `[]`, `report`가 `OK`. 채움 파일은 `{"한국어 원문": "영어"}` 모양, 한국어·기호를 글자 그대로(이스케이프 없이) 쓴다. 영어는 이 앱의 번역 표 관례대로 ' — ' 대신 ' - '를 쓰고, 관리 패널 화면 이름은 관리 패널 번역 표의 영어와 같게('기기 연결' → Devices, '업데이트' → Updates).
- 파일은 Edit·Write 도구로 고친다. **셸 heredoc으로 코드를 쓰지 않는다**(이 환경의 셸은 역슬래시를 바꿔 쓴다). 이 환경의 Write/Edit는 역슬래시-u 이스케이프(`\` 뒤 `u`와 16진 넷)를 풀어 저장한 사고가 있었다 — 이 계획의 코드 블록에는 그 꼴이 없다. C#의 `\n`·`\"`·`\\`는 그대로 쓴다.
- 클라이언트 규칙(`OpenMascotAI_Client/CLAUDE.md`): 네임스페이스 = 폴더, 순수 로직은 asmdef에 두고 EditMode 테스트, MonoBehaviour·런타임 UI는 Assembly-CSharp(런타임 생성 — 일반 탭 안내 줄 둘·업데이트 탭 '▸ 자세히'와 서버 안내 줄·개발자 도구 경고 줄·정보 탭 소개 줄은 씬에 굽지 않고 이름 앞붙이 `ViewRow_`(`SettingLevels.RuntimeRowPrefix` — 기동 자가 점검·표지 없는 줄 찾기 밖)로 만든다). 화면에 보이는 새 한국어는 `Loc.T`/`Loc.F`, 상수로 두는 문구는 선언 줄에 `// loc-key`, 화면에 안 보이는 한국어(로그·오브젝트 이름·비교용 옛 글)는 `Debug.Log*` 안이거나 `// loc-ignore`. `Assets/Tests`는 번역 검사 밖이다. **IL2CPP**: `Process.Start`(UseShellExecute)·새 P/Invoke·런타임 리플렉션을 쓰지 않는다(정보 탭 링크는 지금처럼 `TMPLinkManager` → `ExternalLinks.OpenUrl` → `Application.OpenURL` — 'mailto:'도 같은 길).
- **새 `.cs`에는 `.meta`를 계획에 적힌 GUID로 함께 만든다**(Write 도구, 아래 블록 그대로 — 스크립트 `.meta`는 Unity 6 꼴 두 줄, 끝 줄바꿈 없음). Unity 검사는 스크래치 사본에서 돌리므로 Unity가 만든 `.meta`는 실제 저장소로 오지 않는다. 커밋의 `git add`에 `.meta`를 함께 넣는다.
- **씬(`Assets/Scenes/MainScene.unity`)은 베이커로만 바꾼다**(Task 3 한 번): 글자 표를 고친 뒤 스크래치 사본에서 `SettingsLayoutBaker.Bake` → `SettingTabOrderBaker.Bake`(그 베이커의 머리 주석이 정한 순서)를 돌리고, 바뀐 파일이 씬 하나인지 해시로 본 뒤 그것만 실제 저장소로 옮기고, 한 번 더 구워 같은지(멱등) 본다. **옛 행·탭 베이커(`UpdateTabBaker`·`DebugTabBaker`·`ServerFeatureUiBaker` 등 — 머리 주석에 '재실행 금지')는 돌리지 않는다** — 업데이트·개발자 도구 페이지의 글자도 글자 표(`SceneTexts`)가 바꾼다. 글자 표는 글(`m_text`)과 드롭다운 선택지만 바꾸고 글자 크기는 건드리지 않는다(씬 `PrefabInstance`의 글자 크기 덮어쓰기가 프리팹을 이긴다 — 2026-08-31 교훈). **투명 창: 보이고 숨기는 것은 `SetActive`만**(알파 0 프레임 금지 — 안내 줄·'▸ 자세히'·라이브러리 줄 접기 모두). 말풍선 대사(`Live2D/ActionManager.cs`), 말풍선·입력창 머리 기준 배치, 대화 중 모션 쉬기는 손대지 않는다.
- **Unity는 실제 프로젝트가 아니라 스크래치 사본에서만 돌린다**(에디터가 실제 프로젝트를 열고 있어도 되게, 실제 `Library`를 건드리지 않게). Task 0이 사본(`%TEMP%\omac6` 정션)·빌드 폴더(`%TEMP%\omac6b` 정션)·도우미 스크립트를 만든다(C4b의 `omac5`·`omac5b`와 따로 — 남아 있어도 쓰지 않는다). 무거운 실행(Unity·빌드·실빌드·배너 그리기)은 **한 번에 하나**, CPU를 제한한다 — **`ProcessorAffinity = 0xF`(논리 프로세서 4개)**, `PriorityClass = BelowNormal`, 모든 Unity 실행(테스트·베이크·빌드)에, Unity가 띄우는 컴파일러·IL2CPP 자식 프로세스까지(`Invoke-ScratchUnity`가 띄울 때 셸의 제한을 물려주게 한다). 이 PC는 무거운 부하에서 멈춘다 — 2026-10-22 하루에 세 번(IL2CPP 빌드 중 두 번 — `0xFFF`(12개) 09:23 버그체크 0x1E, `0xFF`(8개) 10:52 — 와 부팅 직후 유휴 때 한 번). Unity가 도는 동안 pytest·브라우저·다른 빌드도 겹쳐 돌리지 않는다(Task의 파이썬 명령은 Unity 명령이 끝난 뒤에). 다른 무거운 작업(다른 에이전트의 빌드·테스트·브라우저 확인)이 돌고 있으면 기다린다. Unity를 기다릴 때는 띄운 그 PID로만(`Invoke-ScratchUnity`가 `Unity PID …` 줄을 찍는다 — 이름으로 기다리지 않는다: 사용자의 Unity 에디터가 열려 있을 수 있다). **PC가 멈췄으면(무엇을 하던 중이든) 다시 켠 뒤**: ① 스크래치 사본을 통째로 지운다 — 정션을 거치지 말고 대상 폴더 `<스크래치>\c4cdunity`를 지운다(도우미 `c4cdunity.ps1`도 그 안이라 함께 지워진다); ② 스크래치 빌드 폴더 `<스크래치>\c4cdbuild`를 비운다; ③ Task 0의 Step 1~3(폴더·정션 — 이미 있으면 그대로, 도우미, 첫 복사)을 다시 한다; ④ 멈춘 그 Step을 처음부터 다시 한다(Step 첫 줄의 `Sync-Scratch`가 사본을 그때의 실제 저장소로 맞춘다 — 커밋한 앞 Task는 다시 하지 않는다). 실제 프로젝트·저장소는 건드리지 않는다. 까닭: 멈출 때 쓰던 파일은 크기만 남고 내용이 0이 될 수 있고(NTFS는 파일 내용을 저널링하지 않는다), Unity의 증분 빌드·캐시는 크기·시각이 같으면 그 파일을 다시 쓰지 않는다 — 2026-10-22에 빌드 폴더의 `boot.config`가 그렇게 비어 확인용 빌드가 플립 모델로 떠 주 모니터 전체를 검게 덮었다. 그래서 빌드마다 `boot.config`의 `force-d3d11-bitblt-model=` 줄을 보고, 실빌드마다 투명 창 검사(주 모니터의 거의 검은 비율)가 돈다.
- **사용자의 실제 서버·관리 패널·데이터는 건드리지 않는다.** 실빌드 확인은 확인용 빌드(제품 이름 `OpenMascotAI C4cd Check` — PlayerPrefs·LocalLow를 사용자 앱과 따로 쓴다)의 `settings.json`에 스크래치 포트 47545를 쓰고(아무도 듣지 않는다 — 서버 연결 탭 상태 줄은 연결 실패, 그래픽카드 카드는 기다림 글), 관리 패널은 검사 인자 `-panelports 47990-47993`로 아무도 듣지 않는 스크래치 포트만 보게 한다. 무인 확인은 아무것도 누르지 않는다 — [잠그기]·[바꾸기](잠금·비밀번호), [초기화](설정 지우기), [서버 다시 시작], [새 버전 확인](인터넷)·[지금 업데이트], 정보 탭 링크·'▸ 사용한 라이브러리' 펼치기, [관리 패널 열기]는 사용자 실측 점검표로. 도움말 탭은 `-guidebuiltin`으로 원격 문서를 받지 않고 내장 요약본을 본다. 사용자의 캐릭터 앱이 켜져 있으면 확인용 빌드가 단일 인스턴스 가드로 끝나므로 멈추고 사용자에게 잠시 꺼 달라고 보고한다(대신 끄지 않는다).
- Expected의 EditMode 수는 Task 0에서 잰 기준선(`B` — C4b 구현 커밋 `98589b0b`에서 3540, 알려진 실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`(서드파티) 포함)에 더한 값이다 — 이 계획이 더하는 EditMode 테스트는 32개(Task 0 +2 — 0b, Task 1 +10, Task 2 +12, Task 3 +8, Task 4~6 0). `scripts/i18n`·`scripts/ui` 테스트 수는 Task 0 Step 5에서 잰 수(`P passed, S skipped` — C4b 끝 `277 passed, 3 skipped`) 그대로, 관리 패널 `tests/manager/test_web_ui_static.py`도 Task 0에서 잰 수(209) 그대로(Task 3이 테스트 둘의 기대 글을 바꾸지만 수는 같다). 정적 게이트 기준치 124 + 예외 5(C4b 끝 — Task 0 그대로) → 116(Task 1) → 110(Task 2) → 89(Task 3) → 77(Task 4) → 51 + 예외 7(Task 5 — 도움말 요약본 트레이 절의 예외 둘) → 51(Task 6).
- 추적하지 않는 `result.json`(저장소 루트 — 있다면)과 다른 일의 파일은 건드리지 않는다. `git add`는 각 Task에 적은 파일만. 푸시하지 않는다.
- 커밋 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.
- **개인정보**: 이 계획과 커밋에는 실제 주소·장치 이름·이 PC의 사설 주소를 쓰지 않는다(예시 주소는 문서용 `192.0.2.x`). 개발자 표기("개발: 멜리사J (MelissaJSM)")는 스펙 §14-16과 관리 패널 정보 탭의 글이고, '문의' 링크 주소는 저장소가 이미 공개한 것(README·관리 패널 정보 탭의 '문의')과 같은 하나뿐이다 — 정보 탭 화면에는 주소 글자가 남지 않는다(Task 7이 '@'가 없는지 본다). 캡처·글 쏟기·로그 파일은 스크래치에만 둔다 — 화면에 사용자의 다른 창·주소·장치 이름이 찍힐 수 있고 개발자 도구 탭의 앱 기록에는 이 PC의 경로가 섞이므로 커밋하지 않고 보고에도 옮기지 않는다.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `GUI/SettingsUi/JarvisTabController.cs` | 모드 구역의 코드 머리 지우기(카드 머리와 겹쳤다), 하위 칸 잠그기 도우미 `ChildGroup`(묻기 세부·파일 색인 범위), `JarvisTabNames`는 `RowTemplateSource`의 별칭(Task 0a) |
| `Settings/SoundMicText.cs`·`GUI/SettingsUi/VoiceTabController.Flow.cs` | 내 목소리 [보정] 실패 글을 서버 코드마다(녹음 형식·모델 없음·등록 없음·너무 짧음·그 밖), 부르는 곳이 관리 패널 화면 이름을 넘긴다(Task 0b) |
| `GUI/SettingsUi/SettingsViewFilter.cs`·`Settings/SettingsLayoutSpec.cs` | 주석 — 코드 카드 "고급" 소제목의 한계, 말 시작·끝 감지 파일 안내 글의 사실(Task 0b) |
| `Settings/GeneralTabModel.cs` (새) | 일반 탭 글·값(순수 — Task 1): 리얼톡 첫 설명, '내 감정' 안내, 화면 읽는 해상도의 자리 ↔ 저장값(`PixelValues` — 옛 영어 이름 그대로), 화면 보는 간격 글 "10초" |
| `Settings/LockText.cs` (새) | 잠금 화면·비밀번호 바꾸기 결과·복구 안내·기본 비밀번호 안내(해요체 — Task 1) |
| `Server/Protocol/AccessToken.cs` | 접속 코드 안내 둘(`AccessTokenRules.DefaultHint`·`FormatHint` — Task 1) |
| `Layout/GpuCardFormat.cs` | 그래픽카드 카드 글 — 제목·사용률·역할 이름(쉬운 말)·자동 선택·기다림(Task 1) |
| `Layout/CaptureHotkeyRules.cs`·`Layout/StatusLightLabels.cs` | 단축키 등록 실패 안내의 탭 이름 '일반'(Task 1) |
| `Intro/Model/UpdateTabModel.cs`·`UpdateFlowModel.cs`·`ReleaseFeed.cs` | 업데이트 탭 판정·글 — 아직 없음/가져오지 못함 + 원문(`Detail`), 서버 안내 줄, 업데이트 창 글 해요체, 클라이언트 zip이 없는 릴리스 알림(Task 2) |
| `Layout/DetailToggleModel.cs` | 접히는 줄 머리 `FoldHeader`(▸/▾ + 이름 — '▸ 자세히'와 '▸ 사용한 라이브러리', Task 2) |
| `Diagnostics/DebugTabModel.cs` | 개발자 도구 빈 기록 글·맨 위 경고 글(Task 2) |
| `Settings/UiDebugArgs.cs` | 검사 인자 `-guidebuiltin`(Task 2) |
| `Layout/TrayMenuModel.cs` | 트레이 '도움말'·'정보'(Task 2) |
| `Layout/AboutText.cs` (새) | 정보 탭 글 — 이름과 버전·소개·링크 줄(Task 2) |
| `Settings/SettingsLayoutSpec.cs` | 글자 표 — 씬 글자 49곳(서버 연결 9·일반 10·잠금 11·옛 팝업 2·업데이트 7·정보 2·개발자 도구 8)·카드 머리 5·드롭다운 선택지 2·행 라벨 1, 새 표 `LabelWidths`(글 칸 너비 1 — '마이크·리얼톡을 지난번 상태로 켜기' 라벨 칸 290 → 520)(Task 3) |
| `Editor/SettingsLayoutBaker.cs` | 베이커 — 글 칸 너비 단계(3-2b, `LabelWidths` — 그 TMP의 RectTransform 가로만)와 SelfCheck 한 줄·통과 로그의 수(Task 3) |
| `Assets/Scenes/MainScene.unity` | 베이커(`SettingsLayoutBaker` → `SettingTabOrderBaker`)가 굽는다(손 편집 없음, Task 3) |
| `OpenMascotAI_Server/Ui/web/js/client_screens.js`·`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` | 관리 패널의 캐릭터 앱 화면 표 — '서버 주소'·'Windows를 켜면 함께 켜기'(Task 3) |
| `GUI/SettingsUi/AccessTokenRow.cs` | 접속 코드 칸 이름 = 표의 글(Task 4) |
| `GUI/SettingsUi/GeneralTabLines.cs` (새) | 일반 탭 안내 줄 둘 — 리얼톡 첫 설명(기본)·'내 감정' 안내(고급 카드)(Task 4) |
| `GUI/Bootstrap/UiRuntimeBootstrap.cs`·`UiRuntimeBootstrap.Tabs.cs` | 안내 줄·정보 탭 설치, 다시 시작 확인 글·기본 비밀번호 안내(Task 4·7) |
| `GUI/SettingsUi/SettingsBindingInstaller.cs` | 화면 읽는 해상도를 자리로 묶기, 간격 값 글(Task 4) |
| `GUI/Lock/LockController.cs`·`LockController.Recovery.cs` | 잠금 화면·비밀번호 바꾸기·복구 글을 `LockText`로(Task 4) |
| `Intro/UpdateChecker.cs`·`Intro/IntroFlowController.cs`·`GUI/SettingsUi/UpdateTabController.cs` | 아직 없음 판정 전달, '▸ 자세히'·서버 안내 줄(Task 5) |
| `GUI/Guide/GuideDocument.cs`·`GUI/Guide/GuideViewer.Sections.cs` | 불러오는 중 글·`-guidebuiltin`, 내장 요약본 다시 쓰기(Task 5) |
| `scripts/ui/client_copy_gate.json` | 예외 둘(Task 5 — 요약본 트레이 절의 지금 트레이 이름), 기준치 124 → 116 → 110 → 89 → 77 → 51(`--prune`) |
| `GUI/SettingsUi/AboutTabView.cs` (새) | 정보 카드를 관리 패널 차례로 다시 늘어놓기·'▸ 사용한 라이브러리' 접기·연락처 줄 숨김(Task 6) |
| `GUI/SettingsUi/DebugTabController.cs`·`GUI/Widgets/DetailToggle.cs` | 개발자 도구 경고 줄·`TryGetComponent`, 작은 펼침 표시 판정 공개(Task 6) |
| `docs/brand/generate.py`·`docs/brand/about-client*.svg`·`Assets/Icons/Brand/openmascotai_about.png`·`Assets/Resources/Localization/openmascotai_about_en.png` | 캐릭터 앱 정보 탭 배너 — 새 모드 `about-client`로 다시 그린다(Task 6) |
| `Assets/Tests/EditMode/…` | 고친 `Settings/SoundMicTextTests`(한국어·영어 — Settings 테스트 어셈블리 `.asmdef`가 `OpenMascotAI.Localization`을 참조)·`UiText/PureUiTextDumpTests`(Task 0b), 새 `Settings/GeneralTabModelTests`·`LockTextTests`, 고친 `Server/AccessTokenTests`·`Layout/GpuCardFormatTests`·`CaptureHotkeyRulesTests`·`StatusLightLabelsTests`·`UiText/PureUiTextDumpTests`(Task 1), 새 `Layout/AboutTextTests`, 고친 `Intro/UpdateTabModelTests`·`UpdateFlowModelTests`·`ReleaseFeedTests`·`Layout/DetailToggleModelTests`·`TrayMenuModelTests`·`Diagnostics/DebugTabModelTests`·`Settings/UiDebugArgsTests`·`UiText/PureUiTextDumpTests`(Task 2), `Settings/SettingsLayoutSpecTests`·`SettingLevelsTests`, 새 `UiText/SceneTextSourcesTests`(Task 3) |
| `Assets/Resources/Localization/en.json`·`OpenMascotAI_Server/Ui/web/i18n/en.json` | 도구가 고친다(Task 0b·1~5) |

(경로의 `Settings/…`·`Server/…`·`Layout/…`·`Intro/…`·`Diagnostics/…`·`GUI/…`는 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/…` 아래. 새 `.cs`마다 `.meta`가 함께 있다.)

---

### Task 0: 준비(스크래치 Unity 사본·도우미·기준선)와 '전' 세트, C4b 검토 후속(커밋 둘 — 이 Task만 따로 커밋하고 확인할 수 있다), Task 0 끝 확인

C4b 코드 검토(`ee9adc1a..98589b0b`, 승인)가 남긴 것을 C4cd의 다른 일보다 먼저 고친다. **0a**(자비스 탭 — 커밋 하나): ① 기본 화면 맨 위에 '자비스 모드'가 두 번 보인다(중요 — 씬 카드 머리가 '자비스 모드'인데 C4b Task 4가 코드 구역 머리 '모드'를 '자비스 모드'로 바꿔 "자비스 모드 / 자비스 모드", 영어 "Jarvis Mode / Jarvis Mode" — C4b '후' 그림 `s_ko_05`·`s_en_05`): 코드 머리를 지운다 — 카드 머리 → "말로 컴퓨터 일을 시켜요." → '자비스 모드 켜기'(스펙 §3-3 "머리 아래 한 줄"·§14-12의 머리는 카드 머리다). 번역 키 '자비스 모드'는 씬 카드 머리와 트레이가 계속 쓴다(그대로). 같은 글은 한 화면 글 쏟기에서 하나로 모여(`Layout/UiTextDumpModel` — 같은 글은 한 번) 글 쏟기로는 잡히지 않는다 — 그래서 이 계획은 손대는 모든 탭의 맨 위 그림에서 '같은 머리가 잇달아 두 번 나오지 않는다'를 눈으로 본다(Task 0 끝·Task 8). ② 파일 색인 하위 칸('범위를 모든 드라이브로 넓히기'·'상주 감시' — 들여 쓴 칸)이 '파일 이름 색인 사용'을 꺼도 잠기지 않고 회색이 되지 않는다(C4b 그림 `a_ko_07` — 색인이 꺼졌는데 '상주 감시'가 켜진 채 흰 글): 묻기 세부에 쓰던 하위 칸 잠그기(`AddConfirmChild`·`SetConfirmChildrenEnabled`)를 복사하지 않고 도우미 `ChildGroup`(+ `AddChild`) 하나로 일반화해 두 묶음이 같이 쓴다 — 처음 모습은 행을 만든 뒤 `SetEnabled`, 창을 열 때·[취소]·부팅(설정 초기화 뒤 포함)에는 마스터 줄의 `onChanged`(바인딩이 값을 읽을 때마다 부른다 — `Settings/Binding.LoadFromSource`)가 맞춘다(묻기 세부와 같다). ③ 잔손질 — `JarvisTabNames`의 값이 `Settings/RowTemplateSource`와 따로 적혀 있다: 별칭(`const … = RowTemplateSource.X`)으로. **0b**(소리·마이크 — 커밋 하나): ④ 내 목소리 [보정] 실패 글이 서버 코드와 상관없이 늘 "잠시 뒤 다시 해 주세요"(`Settings/SoundMicText.CalibrateFailed`) — 서버 `/asr/speaker/calibrate`의 코드(`OpenMascotAI_Server/Core/server/app.py` — `not_enrolled`·`bad_format`·`too_short`(`_decode_sample`)·`speaker_error`)마다 등록 실패(`EnrollFailed`)처럼 할 일을 말한다: 녹음 형식 → 위 '마이크' 카드에서 장치, 모델 없음 → 받을 곳(다시 해도 소용없다 — 상태 줄과 같은 말), 등록 없음 → 먼저 [등록], 너무 짧음 → [보정]을 다시 누르고 조금 더 길게, 그 밖 → 지금 글(잠시 뒤 다시). 코드는 지금처럼 '▸ 자세히'에. 부르는 곳(`VoiceTabController.Flow`)이 관리 패널 화면 이름을 넘긴다. 한국어·영어 테스트(영어는 테스트 안의 작은 번역 표 — 그래서 `Settings` 테스트 어셈블리가 `OpenMascotAI.Localization`을 참조한다). ⑤ 주석 둘 — `GUI/SettingsUi/SettingsViewFilter.InsertCodeAdvancedHeader`는 씬 카드의 "고급" 소제목과 달리 소제목 목록에 들지 않고 아래 줄을 따라가지 않는다(보기로만 숨는다): C4c·C4d는 이 함수를 쓰지 않으므로 고치지 않고 그 한계를 문서 주석에 적는다; `Settings/SettingsLayoutSpec.VadMissingText` 주석이 "받기를 멈추거나 실패한 뒤 받기 도구가 이 글로 되돌린다"고 했으나 그런 코드가 없다(받기 도구는 버튼·진행 칸만 쓴다) — 주석을 사실대로. 검토가 C6·C7·C9로 넘긴 것(지우기 실패 줄, 꺼진 빨간 [지우기], 다시 열었을 때의 받기 실패 이유, 예외 원문, 받기 실패의 할 일, 말 시작·끝 감지 파일 카드의 링크 색·배치)은 이 Task가 하지 않는다. 검토 항목마다 HEAD `98589b0b`에서 그 자리가 그대로인지 먼저 보았다(계획 검증 기록).

Unity 검사는 실제 프로젝트가 아니라 스크래치 사본에서 돌린다(작업 환경). 사본은 한 번 만들고, 검사 때마다 실제 저장소의 `Assets`·`Packages`·`ProjectSettings`를 사본에 맞춘 뒤(`/MIR` — 바뀐 파일만 복사) Unity를 배치로 한 번 돌린다. 스크래치패드 경로가 길어 Unity·IL2CPP가 260자를 넘을 수 있으므로 `%TEMP%\omac6`(사본)·`%TEMP%\omac6b`(빌드) 정션으로 짧게 부른다. 확인 도구는 C4b의 셋(`c4bunity.ps1`·`c4brun.py`·`c4bcheck.py` — C4b 계획 Task 0 Step 2의 마지막 판)을 그대로 쓰고 이름·정션·제품 이름·지켜볼 로그 줄만 C4cd 것으로 바꿨다(`c4cdcheck.py`에는 `--where-lacks` 하나를 더했다 — 정보 탭에 주소 글자가 없는지 본다). 시작 상태(C4b 끝) 빌드로 이 계획이 바꿀 탭들과 자비스 탭의 지금 모습('전' 세트)을 먼저 남기고, 0a·0b 뒤의 빌드로 자비스 탭 '후'를 찍는다.

**Files:** Step 1~10은 저장소 변경 없음(스크래치만). 0a·0b의 파일은 각 커밋 Step에 적었다.

- [ ] **Step 1: 스크래치 폴더와 정션**

`<스크래치>`는 이 세션의 스크래치패드 폴더다(시스템 안내의 Scratchpad directory). PowerShell:

```powershell
$S = "<스크래치>\c4cdunity"; $SB = "<스크래치>\c4cdbuild"
New-Item -ItemType Directory -Force $S, $SB | Out-Null
if (-not (Test-Path "$env:TEMP\omac6")) { cmd /c mklink /J "$env:TEMP\omac6" "$S" }
if (-not (Test-Path "$env:TEMP\omac6b")) { cmd /c mklink /J "$env:TEMP\omac6b" "$SB" }
Get-Item "$env:TEMP\omac6", "$env:TEMP\omac6b" | Select-Object FullName, LinkType, Target
```

Expected: 둘 다 `LinkType`이 `Junction`이고 `Target`이 `<스크래치>\c4cdunity`·`<스크래치>\c4cdbuild`. (이미 다른 곳을 가리키면 `cmd /c rmdir "%TEMP%\omac6"`로 정션만 지우고 다시 만든다.)

- [ ] **Step 2: 도우미 스크립트와 확인 도구**

`<스크래치>\c4cdunity\c4cdunity.ps1`을 아래 내용으로 만든다(Write 도구 — 저장소 밖이라 커밋하지 않는다). C4b 도우미와 같은 꼴(사본 맞추기·Unity 한 번(CPU 제한, 자식 프로세스까지)·결과 XML·컴파일 오류·베이크 로그·바뀐 파일 보기·베이크한 파일 하나 옮기기·멱등 보기)이고 정션 `omac6`·제품 이름 `OpenMascotAI C4cd Check`만 다르다.

```powershell
# c4cdunity.ps1 — 캐릭터 앱 C4cd 계획의 Unity 검사 도우미(스크래치 전용 — C4b의 c4bunity.ps1과 같고 정션·제품 이름·주석만 C4cd). 쓰는 법: . "<스크래치>\c4cdunity\c4cdunity.ps1"
# 실제 저장소의 클라이언트를 스크래치 사본에 맞추고(Sync-Scratch), Unity를 배치로 한 번 돌리며(Invoke-ScratchUnity — CPU 제한: 논리 프로세서 4개·낮은 우선순위,
# 자식 프로세스까지), 결과 XML을 읽는다(Read-TestRun).
# 씬 베이크(Task 3 — SettingsLayoutBaker.Bake → SettingTabOrderBaker.Bake)는 사본에서 돌리고, 바뀐 파일을 보고(Show-BakeChanges) 씬만 실제 저장소로 옮긴다(Copy-BakedFile).
$Repo   = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$Live   = "$Repo\OpenMascotAI_Client"
# %TEMP%는 8.3 짧은 이름(사용자 이름이 길면 "…~1" 꼴)일 수 있다 — Unity에 짧은 이름 경로를 주면 에디터의 Resources.Load가 null을 돌려
# GraphicsPresetDesignTests 등 9개가 실패한다(2026-10-16 확인). 그래서 긴 이름으로 바꾼 정션 경로를 Unity에 준다.
$Tmp    = (Get-Item $env:TEMP).FullName
$Proj   = "$Tmp\omac6\OpenMascotAI_Client"     # 정션 경로(긴 이름) — Unity에는 늘 이 경로를 준다
$Unity  = "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe"
$Scene  = "Assets\Scenes\MainScene.unity"
$Prefab = "Assets\Prefabs\DownLoad.prefab"     # 받기 프리팹 — C4cd의 베이크는 고치지 않는다(Show-BakeChanges에 나오면 멈춘다)

function Sync-Scratch {
  foreach ($d in "Assets", "Packages", "ProjectSettings") {
    robocopy "$Live\$d" "$Proj\$d" /MIR /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy 실패($d): 종료 코드 $LASTEXITCODE" }
  }
  # ReleaseLayoutTests가 <프로젝트>\..\scripts\package-release.ps1을 읽는다 — 저장소와 같은 자리(사본 옆)에 둔다
  robocopy "$Repo\scripts" "$Tmp\omac6\scripts" package-release.ps1 /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
  if ($LASTEXITCODE -ge 8) { throw "robocopy 실패(scripts): 종료 코드 $LASTEXITCODE" }
  # 사본은 제품 이름을 따로 쓴다 — 같으면 사본의 Unity(EditMode의 TestResults.xml)와 확인용 빌드가 사용자 앱의 LocalLow 폴더(persistentDataPath)와
  # PlayerPrefs 레지스트리 키를 함께 쓴다. exe 이름·창 고르기·단일 인스턴스 뮤텍스는 제품 이름을 쓰지 않는다.
  $ps = "$Proj\ProjectSettings\ProjectSettings.asset"
  $t = [IO.File]::ReadAllText($ps)
  $u = $t -replace '(?m)^  productName: OpenMascotAI$', '  productName: OpenMascotAI C4cd Check'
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
$f = "<스크래치>\c4cdunity\c4cdunity.ps1"
Set-Content -Path $f -Value (Get-Content -Raw -Encoding UTF8 $f) -Encoding UTF8 -NoNewline
. $f; Read-TestRun "$Proj\Logs\없음.xml"
```

Expected: `결과 XML 없음 — 컴파일 실패일 수 있다(로그의 error CS를 본다)`(글자가 깨지지 않는다).

확인 도구 둘도 지금 만든다(Write — 커밋하지 않는다, 이 Task와 Task 7·8이 쓴다). `<스크래치>\c4cdrun.py` — 빌드 폴더 exe 옆에 확인용 `settings.json`(서버 주소 비움·포트 47545 — 아무도 듣지 않는 스크래치 포트, 자비스·파일 색인·업데이트 확인 끔, 칸 하나씩 `--set`)을 쓰고 인자를 주어 띄운 뒤 로그의 `shown rect=` 줄(`[DebugArgs]`·`[IntroDump]`)마다 그 사각형만 캡처하고(`--shots`), 기대한 줄 수를 보면 끈다. 로그에 있어야 할 글·없어야 할 글(`--log-has`·`--log-lacks`)과 투명 창(주 모니터의 거의 검은 비율 — 그림은 저장하지 않는다)도 본다. 화면을 누르거나 글을 치지 않는다:

```python
# c4cdrun.py — 캐릭터 앱 C4cd 실빌드 확인·'전'·'후' 캡처(스크래치 전용, 커밋하지 않는다 — C4b의 c4brun.py와 같고, 지켜볼 로그 줄만 C4cd 것).
# 스크래치 빌드 폴더의 exe 옆에 확인용 settings.json을 쓰고(서버 주소 비움·포트 47545(스크래치 포트 — 사용자의 서버 3545가 아니다)·자비스·업데이트 확인 끔,
# '고급 설정 보기' 저장값은 --advanced, 칸 하나씩 --set — 사용자 설정은 건드리지 않는다), 인자를 주어 띄운 뒤 로그의
# "[DebugArgs] … shown rect=x0,y0,x1,y1" 줄마다 그 사각형만 캡처한다(--shots — 창 밖 바탕화면은 찍지 않는다).
# 끝나는 조건: 기대한 "shown" 줄 수(--expect)를 다 보거나 --seconds가 지나면 프로세스를 끈다. 로그에 있어야 할 글(--log-has)·없어야 할 글(--log-lacks)을 보고,
# 마지막에 확인할 로그 줄을 요약한다(주소가 든 줄은 옮기지 않는다 — 요약은 표식 줄만).
# 투명 창 검사(늘 — 창 사각형 캡처로는 보이지 않는다): 띄우기 전과 메인 화면이 뜬 뒤(첫 "[DebugArgs] -settingstab … shown" 줄) 주 모니터 전체를 잡아
# 거의 검은 픽셀의 비율(1/8로 줄여 채널 최댓값 < 12)을 재고, BLACK_RISE 이상 오르면 실패한다 — 투명 창이 깨지면(예: 플립 모델 스왑체인) 앱이 주 모니터를
# 검게 덮는다(2026-10-22 — 빌드 중 PC가 멈춰 비어 버린 boot.config). 화면 그림은 저장하지 않는다(사용자의 다른 창이 비친다 — 비율만 쓴다).
# 사용: python c4cdrun.py <빌드 폴더> <출력 폴더> <이름> [--lang ko|en] [--advanced] [--set 경로=JSON값 …] [--expect N] [--seconds S] [--shots]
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
WATCH = ("[SettingsView]", "[SettingsLayout]", "[UiTextDump]", "[DebugArgs]", "[Intro] 원인 화면", "[UpdateTab]", "[DebugTab]", "[Guide]",
         "[UiBootstrap] 잠금 탭", "[UiBootstrap] 서버 탭", "[UiBootstrap] '설정 초기화'", "[UiBootstrap] 가이드 탭", "[JarvisTab]")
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
    black_main = None                  # 메인 화면이 뜬 뒤(첫 -settingstab shown 줄)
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
                if black_main is None and m.group(1) == "DebugArgs" and m.group(2) == "-settingstab":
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
        print(f"  투명 창 검사: 띄우기 전 {black_before:.3f} → 메인 화면 그림 없음(-settingstab shown 줄이 없다)")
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

`<스크래치>\c4cdcheck.py` — 글 쏟기 파일의 자리별 수·표지 없는 줄·있어야 할/없어야 할 글(글 통째로 같은 것)·자리, 자리별로 있어야 할 글(`--where-has 자리=글` — 그 자리의 글 가운데 하나가 품으면 된다)과 없어야 할 글(`--where-lacks 자리=글` — 그 자리의 어느 글도 품지 않아야 한다), 금지어 위반 — 그리고 `--zero 자리`(그 자리의 금지어 위반이 0이어야 한다 — 이 단계가 끝낸 탭의 기본 보기):

```python
# c4cdcheck.py — 캐릭터 앱 C4cd 글 쏟기 파일 확인(스크래치 전용, 커밋하지 않는다 — C4b의 c4bcheck.py와 같고 --where-lacks 하나를 더했다).
# 글 쏟기(-uitextdump) 파일을 읽어 자리별 글 수, 단계 표지 없는 줄("unclassified"), 있어야 할 글·없어야 할 글, 있어야 할 자리·없어야 할 자리,
# 금지어 검사(scripts/ui/check_simple_view.py) 결과를 자리·규칙별로 센다. 실패(표지 없는 줄이 있거나, 있어야 할 글·자리가 없거나, 없어야 할 글·자리가
# 있거나, --zero 자리의 금지어 위반이 0이 아니면) 종료 코드 1. --where-has 자리=글 은 그 자리(예: settings/Menu)의 글 가운데 하나가 그 글을 품어야 한다
# (부분 일치). --where-lacks 자리=글 은 그 반대 — 그 자리의 어느 글도 그 글을 품지 않아야 한다(예: 정보 탭에 '@' — 개인 연락처가 화면 글로 남지 않았다).
# --zero 자리 … 는 그 자리(앞부분 일치 — 예: settings/Menu)의 금지어 위반이 0이어야 한다(이 단계가 끝낸 탭의 기본 보기 — 스펙 §11의 4).
# 사용: python c4cdcheck.py <저장소 루트> <파일> [--present 글 …] [--absent 글 …] [--where 자리 …] [--no-where 자리 …] [--where-has 자리=글 …]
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
. "<스크래치>\c4cdunity\c4cdunity.ps1"
robocopy $Live $Proj /E /XD Temp Logs Builds Build obj .vs UserSettings /XF *.csproj *.sln *.log /NFL /NDL /NJH /NJS /NP /R:1 /W:1
Test-Path "$Proj\Assets\Scripts\OpenMascotAI\GUI\SettingsUi\VadCardView.cs", "$Proj\Assets\StreamingAssets\Vad\silero_vad.onnx"
```

Expected: `True`·`True`(둘째 — 말 시작·끝 감지 파일이 사본에도 있다: 확인용 빌드가 시작할 때 그 파일을 인터넷에서 내려받지 않는다. `False`면 실제 저장소에도 없는 것이니 멈추고 보고한다). robocopy의 종료 코드는 0~7이 성공이다(1 = 파일을 복사함 — 실행 도구가 "exit code 1"을 실패로 보여도 괜찮다).

- [ ] **Step 4: EditMode 기준선(스크래치 사본, 시작 커밋 그대로)**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c4cd_base.xml", "-logFile", "$Proj\Logs\c4cd_base.log")
Read-TestRun "$Proj\Logs\c4cd_base.xml"
Select-String -Path "$Proj\Logs\c4cd_base.log" -Pattern "Saving results to"
```

Expected: `Saving results to` 두 줄 — 테스트 러너가 늘 남기는 사본(`…\LocalLow\MelissaIndustry\OpenMascotAI C4cd Check\TestResults.xml` — 끝이 `\OpenMascotAI\TestResults.xml`이면 사본의 제품 이름이 바뀌지 않은 것이니 멈추고 `Sync-Scratch`를 본다)과 `-testResults`의 `c4cd_base.xml`. `failed=1`이고 실패 줄은 `FAILED …OrtUnityEnvTest.GetOrtLibPathExists`(서드파티 기존) 하나. `total`을 이 계획의 기준선 `B`로 적어 둔다(C4b 구현 커밋 `98589b0b`에서 3540). 실패가 `GraphicsPresetDesignTests`·`FrameLimitMigrationRulesTests`(9개)나 `ReleaseLayoutTests.PackageScript_*`(3개)로 더 나오면 사본 환경 문제다 — 앞의 것은 Unity에 8.3 짧은 이름 경로를 준 것(`$Proj`가 `~1` 꼴인지 본다), 뒤의 것은 `Sync-Scratch`가 `scripts\package-release.ps1`을 사본 옆에 두지 않은 것. 첫 실행은 사본의 가져오기·컴파일 때문에 오래 걸린다(시간 초과 40분, 넘으면 `-TimeoutMin 90`으로 한 번 더).

- [ ] **Step 5: 스크립트 게이트·번역 표·관리 패널 테스트 기준선**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
git ls-files --eol scripts/ui/client_copy_gate.json
```

Expected: 모두 통과 — 수를 `P passed, S skipped`로 적어 둔다(`98589b0b`에서 `277 passed, 3 skipped` — playwright가 없는 환경이라 건너뜀이 있다; 이 계획은 이 수를 바꾸지 않는다); `report` `OK`(번역 표 캐릭터 앱 1001개·관리 패널 1702개); 정적 게이트 `위반 129건 · 기준치 124건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`(C4b 끝 — 관리 패널 쪽 일이 `scripts/ui/terms.json`을 바꿨으면 수가 다를 수 있다: 그때는 그 수를 출발점으로 적고, 아래 Task의 '고쳐짐' 항목이 같은지만 본다); 관리 패널 정적 테스트 모두 통과(`N passed` — 수를 적어 둔다, `98589b0b`에서 209). 마지막 줄은 `i/lf … w/crlf … scripts/ui/client_copy_gate.json`(C4b의 `--prune` 뒤 그대로 — 작업 환경의 '줄끝')이거나 `w/lf`다 — 어느 쪽이어도 된다(Task 5의 게이트 Step이 고치기 앞에 맞춘다). 관리 패널 테스트가 실패하면 그쪽 일이 끝나지 않은 것이니 이 계획을 시작하지 않는다.

- [ ] **Step 6: 시작 상태 Win64 빌드(스크래치 사본 → 스크래치 빌드 폴더)**

빌드 출력도 짧은 정션으로(IL2CPP 산출물 경로 260자). 확인용 빌드의 제품 이름은 `Sync-Scratch`가 사본에서만 `OpenMascotAI C4cd Check`로 바꿔 둔다(exe 이름은 그대로 `OpenMascotAI.exe`).

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Select-String -Path "$Proj\ProjectSettings\ProjectSettings.asset" -Pattern "^  productName:"
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$Tmp\omac6b", "-logFile", "$Proj\Logs\c4cd_start_build.log") -TimeoutMin 60
Select-String -Path "$Proj\Logs\c4cd_start_build.log" -Pattern "\[PlayerBuild\]"
Show-CompileErrors "$Proj\Logs\c4cd_start_build.log"
Test-Path "<스크래치>\c4cdbuild\OpenMascotAI_Data\StreamingAssets\Vad\silero_vad.onnx"
Select-String -Path "<스크래치>\c4cdbuild\OpenMascotAI_Data\boot.config" -Pattern "^force-d3d11-bitblt-model" | ForEach-Object { $_.Line }
```

Expected: `productName: OpenMascotAI C4cd Check`, `[PlayerBuild] Succeeded errors=0 …`, `error CS` 없음, `True`(빌드에 말 시작·끝 감지 파일이 들어 있다); 그 뒤 줄 `force-d3d11-bitblt-model=`(투명 창 전제 — 플립 모델이 아닌 비트블트 스왑체인. 없으면 확인용 빌드가 화면 전체를 검게 덮는다: 빌드 중 PC가 멈추면 `boot.config`가 크기만 남고 내용이 0이 될 수 있고, 증분 다시 빌드는 크기·시각이 같은 그 파일을 다시 쓰지 않는다 — 그때는 실빌드를 띄우지 말고 머리글의 'PC가 멈췄으면' 순서대로 사본을 지우고 빌드 폴더를 비운 뒤 이 Step을 처음부터 다시 한다). 빌드 폴더 `<스크래치>\c4cdbuild`에 `OpenMascotAI.exe`가 있다.

- [ ] **Step 7: 실빌드 준비 — 확인, 변수**

먼저 확인한다: ① 사용자의 캐릭터 앱이 켜져 있지 않아야 한다 — `Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Select-Object Id, Path`에 `c4cdbuild`가 아닌 경로가 보이면 멈추고 사용자에게 잠시 꺼 달라고 보고한다(사용자 앱을 대신 끄지 않는다). 다른 Unity(`Get-Process Unity`)가 돌고 있으면 끝날 때까지 기다린다. ② 스크래치 포트 47545·47990~47993을 다른 프로그램이 쓰지 않는다: `Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue`가 비어 있어야 한다(무엇이 있으면 멈추고 보고한다 — 그 프로그램을 끄지 않는다). 무인 확인은 아무것도 누르지 않는다(작업 환경). 앱은 바탕화면 위에 1~2분씩 뜬다(누르지 않는다). `c4cdrun.py`는 매 실행 투명 창 검사 줄(`투명 창 검사: … — 통과`)을 찍고, 주 모니터의 거의 검은 비율이 +0.25 이상 오르면 그 실행을 실패로 한다 — 실패하면 그 빌드로 더 띄우지 말고 `boot.config`(Step 6)부터 본다. 매 실행의 첫 `shown`은 시작 화면 원인 화면(`[IntroDump] intro/…` — 서버 꺼짐. 이 줄은 검사 인자 `-uitextdump`가 있을 때만 찍힌다 — 그래서 이 계획의 실행은 모두 글 쏟기를 함께 하고, `--expect`는 이 줄을 센 수다)이고, 30초 뒤 메인 화면이 뜬 다음 검사 인자가 돈다. `-settingstab`의 항목은 탭 이름(서버 연결 = `Server`, 일반 = `Etc`, 잠금 = `Lock`, 업데이트 = `Update`, 도움말 = `Guide`, 정보 = `About`, 개발자 도구 = `Debug`(고급 전용), 자비스 = `Jarvis`) 뒤에 `m`(가운데로 스크롤)·`b`(맨 아래로)를 붙인 것이다. 글 쏟기의 자리 이름은 페이지 이름이다(서버 연결 = `settings/Monitoring`, 일반 = `settings/Etc` — 옛 이름 그대로).

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $B = "<스크래치>\c4cdbuild"; $O = "<스크래치>\c4cdout"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$PP = @("-panelports", "47990-47993")
$W = "$O\before"
$TB = @("-settingstab", "Server,Etc,Etcm,Etcb,Lock,Lockb,Update,About", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$TBA = @("-settingstab", "Server,Serverb,Etc,Etcm,Etcb,Lock,Update,About,Debug,Debugm,Debugb", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$JB = @("-settingstab", "Jarvis", "-settingstabdelay", "10")
$JF = @("-settingstab", "Jarvisb", "-settingstabdelay", "10")
$JV = @("-settingstab", "Jarvis,Jarvism,Jarvisb", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$TALL = 'windows=[{\"id\":\"Win_Setting\",\"hasSize\":true,\"w\":920,\"h\":2000}]'
```

`$TALL`은 확인용 `settings.json`에 설정 창 크기(너비 920 그대로·높이 2000)를 넣는다 — 앱이 열 때 화면 높이에 맞게 줄인다(위아래 여백 40px — 이 PC의 주 모니터 2560×1440이면 높이 1400, 기본 580). 작은따옴표 안의 `\"`는 Windows PowerShell 5.1이 파이썬에 큰따옴표를 넘기는 꼴이다(파이썬이 `windows=[{"id":"Win_Setting",…}]`을 받는다).

- [ ] **Step 8: 실빌드 '전' 세트 — 서버 연결·일반·잠금·업데이트·정보(·개발자 도구) 글 쏟기·캡처(이 계획이 바꾸기 전)**

확인용 설정은 서버 포트 47545(아무도 듣지 않는다)라 시작 화면이 원인 화면 '서버가 꺼져 있어요'를 보이다 30초 뒤 스스로 넘어가고, 그 뒤 설정 창이 탭을 차례로 연다. 도움말 탭은 '전'을 찍지 않는다 — 이 빌드는 그 탭을 열면 원격 문서를 받으러 나가고(`-guidebuiltin`은 이 계획이 더하는 인자다) 글 쏟기가 '불러오는 중' 글을 잡는다; 옛 요약본의 금지어는 정적 게이트 기준치에 있다(옛 탭 목록의 'About me'·'디버그'·'가이드'·'매핑'·'모니터링' 등 — Task 5가 지운다).

```powershell
& $PY "<스크래치>\c4cdrun.py" $B $W b_ko --shots --expect 9 --seconds 150 -- -uitextdump "$W\b_ko.json" @PP @TB
& $PY "<스크래치>\c4cdrun.py" $B $W b_en --shots --expect 9 --seconds 150 -- -uilang en -uitextdump "$W\b_en.json" @PP @TB
& $PY "<스크래치>\c4cdrun.py" $B $W ba_ko --shots --expect 12 --seconds 150 -- -uiview advanced -uitextdump "$W\ba_ko.json" @PP @TBA
foreach ($n in "b_ko", "b_en", "ba_ko") { & $PY "<스크래치>\c4cdcheck.py" $R "$W\$n.json" --where settings/Monitoring settings/Etc settings/Lock settings/Update settings/About }
```

Expected: 모든 실행의 `투명 창 검사` 줄이 `통과`(오름 +0.25 미만)이고, `b_ko`·`b_en`은 `shown 9개`(시작 화면 1 + 설정 창 8), `ba_ko`는 `shown 12개`(시작 화면 1 + 11 — 고급 보기라 개발자 도구 탭도 연다), 세 실행 모두 `Exception 줄 0개`, c4cdcheck 셋 모두 종료 코드 0(표지 없는 줄 0). 금지어 위반은 기준이라 실패로 세지 않는다 — 자리별 수(c4cdcheck의 `자리별:`·`규칙별:` 줄)를 보고에 적는다(Task 8의 표 '전' 칸; 계획을 쓸 때 씬 글로 어림한 기본 보기 수는 계획 검증 기록에 있다). `<스크래치>\c4cdout\before\`의 그림(`b_ko_02_settingstab_Server.png` 꼴 — 창 사각형만)은 Task 8에서 '후'와 나란히 본다.

- [ ] **Step 9: 실빌드 '전' 세트 — 자비스 탭(C4b 끝: 기본 보기 맨 위, 고급 보기 파일 색인, 키운 창의 고급 보기)**

0a가 고칠 두 자리와 조정자가 부탁한 고급 보기 구역을 C4b 끝 그대로 남긴다. ① 기본 보기 맨 위(`jb_…`) — 카드 머리 '자비스 모드' 아래에 같은 글의 보라색 구역 머리가 또 있다(0a가 지운다). ② 고급 보기 맨 아래(`jf_ko` — 기본 크기 창, 확인용 설정은 파일 색인 끔): '파일 이름 색인 사용'이 꺼졌는데 그 밑 두 칸이 흰 글·누를 수 있는 채다('상주 감시'는 기본값이 켜짐 — 0a가 잠그고 흐리게 한다). ③ 키운 창(`$TALL`)의 고급 보기 위·가운데·아래(`jv_…`) — C4b의 캡처는 기본 크기 창(높이 580 — 보기 칸 약 435px)의 위·가운데·아래만 찍어 고급 보기의 '한 번 더 묻기' 마스터 아래 "고급" 소제목과 그 밑 들여 쓴 칸, 그리고 기록·사용자 별칭·한도 구역이 어느 그림에도 온전히 들어가지 않았다(고급 자비스 탭은 약 2,900px). 창을 화면 높이만큼 키우면 보기 칸이 약 1,255px이 되어 위 그림에 모드·예시·한 번 더 묻기와 "고급" 소제목·들여 쓴 칸이, 아래 그림에 기록 → 사용자 별칭 → 한도 → 파일 색인 → 캐릭터 말투가 들어간다.

```powershell
& $PY "<스크래치>\c4cdrun.py" $B $W jb_ko --shots --expect 2 --seconds 150 -- -uitextdump "$W\jb_ko.json" @PP @JB
& $PY "<스크래치>\c4cdrun.py" $B $W jb_en --shots --expect 2 --seconds 150 -- -uilang en -uitextdump "$W\jb_en.json" @PP @JB
& $PY "<스크래치>\c4cdrun.py" $B $W jf_ko --shots --expect 2 --seconds 150 -- -uiview advanced -uitextdump "$W\jf_ko.json" @PP @JF
& $PY "<스크래치>\c4cdrun.py" $B $W jv_ko --set $TALL --shots --expect 4 --seconds 150 -- -uiview advanced -uitextdump "$W\jv_ko.json" @PP @JV
& $PY "<스크래치>\c4cdrun.py" $B $W jv_en --set $TALL --shots --expect 4 --seconds 150 -- -uiview advanced -uilang en -uitextdump "$W\jv_en.json" @PP @JV
foreach ($n in "jb_ko", "jb_en") { & $PY "<스크래치>\c4cdcheck.py" $R "$W\$n.json" --where settings/Jarvis }
```

Expected: 모든 실행의 `투명 창 검사` `통과`, `jb_…`·`jf_ko`는 `shown 2개`(시작 화면 + 자비스 탭), `jv_…`는 `shown 4개`, `Exception 줄 0개`, c4cdcheck 둘 종료 코드 0. `jv_…` 로그의 `[DebugArgs] -settingstab Jarvis shown rect=x0,y0,x1,y1`에서 높이(y1−y0)가 580보다 크다(이 PC면 1400 — 저장한 크기를 앱이 썼다). 그림(창 사각형만)을 열어 본다: `jb_ko_02_settingstab_Jarvis.png`·`jb_en_02_…` — 맨 위 카드 머리 '자비스 모드'(영어 'Jarvis Mode') 바로 아래 같은 글의 보라색 큰 머리가 한 번 더 있다(고칠 것 — 지금 모습 기록); `jf_ko_02_settingstab_Jarvisb.png` — '파일 이름 색인 사용' 스위치 꺼짐, 그 밑 들여 쓴 두 칸의 글이 흰색이고 '상주 감시' 스위치가 켜진 보라색; `jv_ko_02_settingstab_Jarvis.png` — '한 번 더 묻기 (안전 등급)' 마스터 바로 아래 "고급" 소제목과 그 밑 들여 쓴 칸들('├/└' 기호 없음), `jv_ko_04_settingstab_Jarvisb.png` — '기록'(실행 기록을 개발자 도구에 남기기·최근 실행 기록·"'다시 묻지 않기'로 허용한 것") → '사용자 별칭'([파일 편집]) → '한도'('한 번에 할 수 있는 일 수'·'일 하나의 시간 한도' + 대화 길이 안내) 구역이 머리부터 끝까지 한 그림에 있다. 영어는 글이 길어 페이지가 더 길다 — 아래 그림에 '기록'(History) 머리가 잘리면 가운데 그림(`…_03_…Jarvism`)에 있는지 보고, 둘 다 아니면 그대로 보고에 적는다. 이 그림들은 Task 0 끝(Step 23)의 '후'와 나란히 보고, C4b 검토 묶음으로 넘긴다.

- [ ] **Step 10: 정리**

스크래치 빌드만 끈다(경로로 골라 사용자 앱을 끄지 않게):

```powershell
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c4cdbuild*" } | Stop-Process
Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue
```

Expected: 마지막 줄이 비어 있다. 빌드 폴더의 확인용 `settings.json`은 Task 8 끝에 지운다.

#### 0a — 자비스 탭: 머리 겹침(중요 1), 파일 색인 하위 칸 잠그기(작은 3), 견본 이름 별칭(잔손질)

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs`

이 조각은 런타임 배선이라 새 EditMode 테스트가 없다 — 모습은 Task 0 끝의 실빌드 그림(기본 보기 맨 위·고급 보기 파일 색인)이 '전'과 나란히 본다.

- [ ] **Step 11: 모드 구역 머리 지우기, 하위 칸 묶음 도우미, 견본 이름 별칭**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «// 그 구역 맨 아래 "고급" 소제목 밑, 하위 칸은 '├/└' 기호 »:

바꾸기 전:
```csharp
// 그 구역 맨 아래 "고급" 소제목 밑, 하위 칸은 '├/└' 기호 대신 들여쓰기). 자비스 동작·저장값(캐릭터 말투 쓰기 포함)은 그대로 — 자리·이름·안내 글만 바꿨다.
// UiRuntimeBootstrap.Jarvis가 페이지에 AddComponent 후 Bind를 부르고, 트레이 토글은 RefreshMaster로 마스터 한 줄만 되읽는다.
```
바꾼 뒤:
```csharp
// 그 구역 맨 아래 "고급" 소제목 밑, 하위 칸은 '├/└' 기호 대신 들여쓰기). 자비스 동작·저장값(캐릭터 말투 쓰기 포함)은 그대로 — 자리·이름·안내 글만 바꿨다.
// 모드 구역은 씬 카드 머리('자비스 모드')가 머리 구실을 해 코드 머리를 따로 두지 않고, 마스터에 딸린 하위 칸 묶음(묻기 세부·파일 색인 범위)은 같은 도우미
// (ChildGroup)가 마스터가 꺼지면 잠그고 흐리게 한다(C4b 검토 후속, 캐릭터 앱 C4cd Task 0).
// UiRuntimeBootstrap.Jarvis가 페이지에 AddComponent 후 Bind를 부르고, 트레이 토글은 RefreshMaster로 마스터 한 줄만 되읽는다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «// '한 번 더 묻기' 마스터에 종속된 하위 토글과 라벨 — 마스터 O»:

바꾸기 전:
```csharp
        // '한 번 더 묻기' 마스터에 종속된 하위 토글과 라벨 — 마스터 OFF면 잠그고 회색으로
        readonly List<Toggle> _confirmChildren = new List<Toggle>();
        readonly List<TMP_Text> _confirmChildLabels = new List<TMP_Text>();
```
바꾼 뒤:
```csharp
        // 마스터 토글에 딸린 하위 칸 묶음 — 마스터 OFF면 잠그고 회색으로('한 번 더 묻기' 세부·파일 색인 범위 — ChildGroup)
        readonly ChildGroup _confirmGroup = new ChildGroup();
        readonly ChildGroup _fileIndexGroup = new ChildGroup();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «// 1) 자비스 모드 — 고유 기능 이름이라 머리 아래 한 줄 설명을 »:

바꾸기 전:
```csharp
            // 1) 자비스 모드 — 고유 기능 이름이라 머리 아래 한 줄 설명을 단다(공통 설계 §5-2, 스펙 §3-3·§14-12 — 머리는 짧게, 설명은 줄로)
            Header(Loc.T("자비스 모드"));
```
바꾼 뒤:
```csharp
            // 1) 자비스 모드 — 머리는 씬 카드 머리('자비스 모드')다: 코드로 같은 머리를 또 달면 "자비스 모드 / 자비스 모드"로 겹쳐 보인다(C4b 검토 후속 —
            //    캐릭터 앱 C4cd Task 0). 고유 기능 이름이라 그 머리 바로 아래 한 줄 설명을 단다(공통 설계 §5-2, 스펙 §3-3·§14-12 — 머리는 짧게, 설명은 줄로).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «onChanged: SetConfirmChildrenEnabled);»:

바꾸기 전:
```csharp
                onChanged: SetConfirmChildrenEnabled);
            BeginSection(SettingLevels.Ids.JarvisConfirmDetail);   // 여기부터 묻기 세부 — 고급(스펙 §3-3)
            SubHeader(Loc.T("고급"));
            AddConfirmChild(Loc.T("전원·네트워크 토글 (잠금·절전·Wi-Fi 끄기 등)"),
                () => A.jarvis.confirmPower, v => A.jarvis.confirmPower = v);
            AddConfirmChild(Loc.T("휴지통 이동·비우기·메모 삭제"),
                () => A.jarvis.confirmRecycle, v => A.jarvis.confirmRecycle = v);
            AddConfirmChild(Loc.T("앱·프로세스 강제 종료"),
                () => A.jarvis.confirmForceKill, v => A.jarvis.confirmForceKill = v);
            AddConfirmChild(Loc.T("파일 덮어쓰기"),
                () => A.jarvis.confirmFileOverwrite, v => A.jarvis.confirmFileOverwrite = v);
            AddConfirmChild(Loc.T("키보드 입력 보조 (대신 타이핑·단축키)"),
                () => A.jarvis.confirmInput, v => A.jarvis.confirmInput = v);
            AddConfirmChild(Loc.T("캐릭터·생각 모드·리얼톡 변경 확인"),   // '리얼톡' 표기 통일(C16)
                () => A.jarvis.confirmMascotMode, v => A.jarvis.confirmMascotMode = v);
            SetConfirmChildrenEnabled(A.jarvis.confirmMaster);

            // 마스터와 독립 — AddConfirmChild가 아니라 일반 행이라 '한 번 더 묻기'를 꺼도 조작 가능하고 회색이 되지 않는다.
```
바꾼 뒤:
```csharp
                onChanged: _confirmGroup.SetEnabled);
            BeginSection(SettingLevels.Ids.JarvisConfirmDetail);   // 여기부터 묻기 세부 — 고급(스펙 §3-3)
            SubHeader(Loc.T("고급"));
            AddChild(_confirmGroup, Loc.T("전원·네트워크 토글 (잠금·절전·Wi-Fi 끄기 등)"),
                () => A.jarvis.confirmPower, v => A.jarvis.confirmPower = v);
            AddChild(_confirmGroup, Loc.T("휴지통 이동·비우기·메모 삭제"),
                () => A.jarvis.confirmRecycle, v => A.jarvis.confirmRecycle = v);
            AddChild(_confirmGroup, Loc.T("앱·프로세스 강제 종료"),
                () => A.jarvis.confirmForceKill, v => A.jarvis.confirmForceKill = v);
            AddChild(_confirmGroup, Loc.T("파일 덮어쓰기"),
                () => A.jarvis.confirmFileOverwrite, v => A.jarvis.confirmFileOverwrite = v);
            AddChild(_confirmGroup, Loc.T("키보드 입력 보조 (대신 타이핑·단축키)"),
                () => A.jarvis.confirmInput, v => A.jarvis.confirmInput = v);
            AddChild(_confirmGroup, Loc.T("캐릭터·생각 모드·리얼톡 변경 확인"),   // '리얼톡' 표기 통일(C16)
                () => A.jarvis.confirmMascotMode, v => A.jarvis.confirmMascotMode = v);
            _confirmGroup.SetEnabled(A.jarvis.confirmMaster);

            // 마스터와 독립 — AddChild가 아니라 일반 행이라 '한 번 더 묻기'를 꺼도 조작 가능하고 회색이 되지 않는다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «ToggleRow(Loc.T("파일 이름 색인 사용 — \"찾아줘\"가 »:

바꾸기 전:
```csharp
            ToggleRow(Loc.T("파일 이름 색인 사용 — \"찾아줘\"가 미리 만든 색인에서 즉시 답해요 (기본: 내 폴더 전체)"),
                () => A.jarvis.fileIndexOn, v => A.jarvis.fileIndexOn = v);
            ToggleRow(Loc.T("범위를 모든 드라이브로 넓히기 — 고정 드라이브 전체 (첫 색인 오래 걸림)"),
                () => A.jarvis.fileIndexAllDrives, v => A.jarvis.fileIndexAllDrives = v, indent: true);
            ToggleRow(Loc.T("상주 감시 — 파일 생성·삭제를 실시간 반영"),
                () => A.jarvis.fileIndexWatch, v => A.jarvis.fileIndexWatch = v, indent: true);
```
바꾼 뒤:
```csharp
            // 범위·감시는 색인을 켰을 때만 뜻이 있다 — 묻기 세부와 같은 도우미로 색인을 끄면 잠그고 흐리게(C4b 검토 후속). 처음 모습은 아래 SetEnabled,
            // 창을 열 때·[취소]·부팅(설정 초기화 뒤 포함)에는 마스터 줄의 onChanged(Binding.LoadFromSource가 값을 읽을 때마다 부른다)가 맞춘다.
            ToggleRow(Loc.T("파일 이름 색인 사용 — \"찾아줘\"가 미리 만든 색인에서 즉시 답해요 (기본: 내 폴더 전체)"),
                () => A.jarvis.fileIndexOn, v => A.jarvis.fileIndexOn = v, onChanged: _fileIndexGroup.SetEnabled);
            AddChild(_fileIndexGroup, Loc.T("범위를 모든 드라이브로 넓히기 — 고정 드라이브 전체 (첫 색인 오래 걸림)"),
                () => A.jarvis.fileIndexAllDrives, v => A.jarvis.fileIndexAllDrives = v);
            AddChild(_fileIndexGroup, Loc.T("상주 감시 — 파일 생성·삭제를 실시간 반영"),
                () => A.jarvis.fileIndexWatch, v => A.jarvis.fileIndexWatch = v);
            _fileIndexGroup.SetEnabled(A.jarvis.fileIndexOn);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — `AddConfirmChild` 근처:

바꾸기 전:
```csharp
        /// <summary>마스터 종속 토글 행(들여쓰기) — 토글과 라벨을 목록에 넣어 SetConfirmChildrenEnabled가 함께 잠근다.</summary>
        void AddConfirmChild(string label, Func<bool> get, Action<bool> set)
        {
            var t = ToggleRow(label, get, set, indent: true);
            if (t == null) return;
            _confirmChildren.Add(t);
            var lbl = t.transform.Find(JarvisTabNames.Label)?.GetComponent<TMP_Text>();
            if (lbl != null) _confirmChildLabels.Add(lbl);
        }

        /// <summary>마스터가 꺼지면 하위 그룹 토글은 의미가 없다 — 조작 차단 + 라벨 흐리게(회색 처리).</summary>
        void SetConfirmChildrenEnabled(bool on)
        {
            for (int i = 0; i < _confirmChildren.Count; i++)
                if (_confirmChildren[i] != null) _confirmChildren[i].interactable = on;
            for (int i = 0; i < _confirmChildLabels.Count; i++)
                if (_confirmChildLabels[i] != null) _confirmChildLabels[i].color = on ? UiTheme.TextPrimary : UiTheme.TextSecondary;
```
바꾼 뒤:
```csharp
        /// <summary>마스터에 딸린 하위 토글 행(들여쓰기) — 토글과 라벨을 그 묶음에 넣어 묶음의 SetEnabled가 함께 잠근다(묻기 세부·파일 색인 범위).</summary>
        void AddChild(ChildGroup group, string label, Func<bool> get, Action<bool> set)
        {
            var t = ToggleRow(label, get, set, indent: true);
            if (t == null) return;
            group.Add(t, t.transform.Find(JarvisTabNames.Label)?.GetComponent<TMP_Text>());
        }

        /// <summary>
        /// 마스터 토글에 딸린 하위 칸 묶음 — 마스터가 꺼지면 하위 칸은 뜻이 없다: 조작을 막고 라벨을 흐리게(회색) 한다. 마스터 줄의 onChanged에 SetEnabled를 걸면
        /// 바인딩이 값을 읽을 때마다(창 열기·[취소]·부팅) 함께 맞는다. 쓰는 곳: '한 번 더 묻기' 세부 여섯, 파일 색인의 범위·감시(C4b 검토 후속 — 전에는 묻기 세부 전용
        /// 목록 둘과 함수 둘이었고 파일 색인 하위 칸은 색인을 꺼도 잠기지 않았다).
        /// </summary>
        sealed class ChildGroup
        {
            readonly List<Toggle> _toggles = new List<Toggle>();
            readonly List<TMP_Text> _labels = new List<TMP_Text>();

            /// <summary>하위 칸 하나(라벨이 없으면 토글만).</summary>
            public void Add(Toggle toggle, TMP_Text label)
            {
                if (toggle != null) _toggles.Add(toggle);
                if (label != null) _labels.Add(label);
            }

            /// <summary>마스터 값에 맞춰 하위 칸의 조작 가능 여부와 라벨 색을 바꾼다.</summary>
            public void SetEnabled(bool on)
            {
                for (int i = 0; i < _toggles.Count; i++)
                    if (_toggles[i] != null) _toggles[i].interactable = on;
                for (int i = 0; i < _labels.Count; i++)
                    if (_labels[i] != null) _labels[i].color = on ? UiTheme.TextPrimary : UiTheme.TextSecondary;
            }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — `JarvisTabNames` 근처:

바꾸기 전:
```csharp
    /// <summary>JarvisTabBaker가 구운 오브젝트 이름 — 베이커(에디터 전용 어셈블리)와 런타임의 경로 계약.</summary>
    static class JarvisTabNames
    {
        /// <summary>라벨+버튼 행 템플릿.</summary>
        public const string RowTemplate = "RowTemplate";
        /// <summary>라벨+스위치 행 템플릿.</summary>
        public const string ToggleTemplate = "ToggleTemplate";
        /// <summary>행 라벨 오브젝트 이름.</summary>
        public const string Label = "Label";
        /// <summary>행 버튼 오브젝트 이름.</summary>
        public const string Button = "ResetButton";
```
바꾼 뒤:
```csharp
    /// <summary>
    /// JarvisTabBaker가 구운 오브젝트 이름 — 베이커(에디터 전용 어셈블리)와 런타임의 경로 계약. 값은 Settings/RowTemplateSource의 별칭이다(다른 기능 다섯이 같은
    /// 견본을 복제한다 — 두 곳에 따로 적으면 어긋날 수 있어 한 곳에서 받는다, C4b 검토 후속).
    /// </summary>
    static class JarvisTabNames
    {
        /// <summary>라벨+버튼 행 템플릿.</summary>
        public const string RowTemplate = RowTemplateSource.RowTemplate;
        /// <summary>라벨+스위치 행 템플릿.</summary>
        public const string ToggleTemplate = RowTemplateSource.ToggleTemplate;
        /// <summary>행 라벨 오브젝트 이름.</summary>
        public const string Label = RowTemplateSource.Label;
        /// <summary>행 버튼 오브젝트 이름.</summary>
        public const string Button = RowTemplateSource.Button;
```

- [ ] **Step 12: 컴파일 확인, 남은 옛 자리 찾기, 번역 표**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.RowTemplateSceneTests|OpenMascotAI.Settings.Tests.SettingLevelsTests", "-testResults", "$Proj\Logs\c4cd_t0a.xml", "-logFile", "$Proj\Logs\c4cd_t0a.log")
Read-TestRun "$Proj\Logs\c4cd_t0a.xml"
Show-CompileErrors "$Proj\Logs\c4cd_t0a.log"
Select-String -Path "OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs" -Pattern 'Header\(Loc\.T\("자비스 모드"\)\)|AddConfirmChild|SetConfirmChildrenEnabled|_confirmChild|= "(RowTemplate|ToggleTemplate|Label|ResetButton)";' | ForEach-Object { "$($_.LineNumber): $($_.Line.Trim())" }
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `total=33 passed=33 failed=0`(RowTemplateScene 2 + SettingLevels 31 — 견본 장면 테스트와 단계 표; 자비스 탭 컨트롤러를 부르는 테스트는 없다 — 컴파일 확인이 목적), `error CS` 없음, 찾기는 아무 줄도 없다(코드 머리 '자비스 모드'·옛 함수·목록 이름이 남지 않았고 견본 이름이 글자로 따로 적히지 않았다); `client: +0 −0 → 1001개`·`web: +0 −0 → 1702개`(번역 키 '자비스 모드'는 씬 카드 머리·트레이 메뉴가 쓴다 — 그대로), `OK`.

- [ ] **Step 13: 커밋(0a)**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs
git status --short
git commit -m "fix(client): 자비스 탭 기본 화면 맨 위의 '자비스 모드' 겹침 — 씬 카드 머리가 곧 모드 구역 머리라 코드 머리를 지운다(카드 머리 → '말로 컴퓨터 일을 시켜요.' → '자비스 모드 켜기', 번역 키는 카드 머리·트레이가 그대로 쓴다), 파일 색인 하위 칸(범위·상주 감시)도 묻기 세부처럼 색인을 끄면 잠그고 흐리게 — 하위 칸 잠그기를 ChildGroup 하나로 일반화(처음 모습·창 열기·[취소]·부팅은 마스터 줄 onChanged), JarvisTabNames는 RowTemplateSource의 별칭 — C4b 검토 후속 중요 1·작은 3·잔손질, 캐릭터 앱 C4cd Task 0

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

#### 0b — 내 목소리 [보정] 실패 글을 서버 코드마다(작은 2), 주석 둘(작은 4·잔손질)

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs`, `…/GUI/SettingsUi/VoiceTabController.Flow.cs`, `…/GUI/SettingsUi/SettingsViewFilter.cs`(주석), `…/Settings/SettingsLayoutSpec.cs`(주석), `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs`, `…/Settings/OpenMascotAI.Settings.Tests.asmdef`(영어 테스트가 `Loc`을 쓴다), `…/UiText/PureUiTextDumpTests.cs`

- [ ] **Step 14: 실패하는 테스트 작성**

코드마다 할 일(한국어)·영어 화면에서도 갈리는지(테스트 안의 작은 번역 표 — 아래 채움과 같은 영어), 부르는 꼴이 세 인자(관리 패널 화면 이름)가 된다:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs` — «// EN: Copy for the 'Sound & mic' tab — »:

바꾸기 전:
```csharp
// EN: Copy for the 'Sound & mic' tab — status follows the server reply, failures say what to do and keep the code for Details,
//     strictness is a word in the simple view and gets numbers in the advanced view, hints name the control-panel screen.
// ──────────────────────────────────────────────────────────────────────────────
using System.Linq;
using NUnit.Framework;
```
바꾼 뒤:
```csharp
// 보정 실패는 서버 코드마다 할 일이 다르다(C4b 검토 후속 — 한국어·영어 둘 다 본다; 영어는 이 파일의 작은 번역 표로 — 번역 표 채움과 같은 글).
// EN: Copy for the 'Sound & mic' tab — status follows the server reply, failures say what to do and keep the code for Details,
//     strictness is a word in the simple view and gets numbers in the advanced view, hints name the control-panel screen.
// ──────────────────────────────────────────────────────────────────────────────
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Localization;
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs` — `Model` 근처:

바꾸기 전:
```csharp
    {
        const string Model = "내 목소리 인식 모델", Downloads = "다운로드", VoiceTab = "목소리·듣기";

        [Test]
```
바꾼 뒤:
```csharp
    {
        const string Model = "내 목소리 인식 모델", Downloads = "다운로드", VoiceTab = "목소리·듣기";

        [TearDown]
        public void ResetLanguage() => Loc.ResetForTests();

        [Test]
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs` — `CalibrateFailed_SaysWhatToDoPerServerCode` 근처:

바꾸기 전:
```csharp
            Assert.That(SoundMicText.CalibrateFailed("busy").Detail, Is.EqualTo("code: busy"));
            Assert.That(SoundMicText.EnrollFailed(null, Model, Downloads).Detail, Is.Empty, "코드가 없으면 '▸ 자세히'를 보이지 않는다");
            Assert.That(SoundMicText.DetailOf("  "), Is.Empty);
```
바꾼 뒤:
```csharp
            Assert.That(SoundMicText.CalibrateFailed("busy", Model, Downloads).Detail, Is.EqualTo("code: busy"));
            Assert.That(SoundMicText.EnrollFailed(null, Model, Downloads).Detail, Is.Empty, "코드가 없으면 '▸ 자세히'를 보이지 않는다");
            Assert.That(SoundMicText.DetailOf("  "), Is.Empty);
        }

        [Test]
        public void CalibrateFailed_SaysWhatToDoPerServerCode()
        {
            // 서버 /asr/speaker/calibrate의 실패 코드(OpenMascotAI_Server/Core/server/app.py) — 다시 해도 소용없는 것(모델 없음)은 받을 곳을, 고칠 수 있는 것은 할 일을
            var badFormat = SoundMicText.CalibrateFailed("bad_format", Model, Downloads);
            Assert.That(badFormat.Text, Is.EqualTo(SoundMicText.EnrollFailed("bad_format", Model, Downloads).Text), "등록과 같은 말 — 마이크 장치");
            Assert.That(SoundMicText.CalibrateFailed("speaker_error", Model, Downloads).Text, Is.EqualTo(SoundMicText.ModelMissing(Model, Downloads)),
                "다시 해도 소용없다 — 받을 곳(상태 줄과 같은 말)");
            Assert.That(SoundMicText.CalibrateFailed("not_enrolled", Model, Downloads).Text, Is.EqualTo("등록한 목소리가 없어요. 먼저 [등록]으로 내 목소리를 등록해 주세요."));
            Assert.That(SoundMicText.CalibrateFailed("too_short", Model, Downloads).Text, Is.EqualTo("녹음이 너무 짧았어요. [보정]을 다시 누르고 문장을 조금 더 길게 읽어 주세요."));
            Assert.That(SoundMicText.CalibrateFailed("busy", Model, Downloads).Text, Is.EqualTo("보정하지 못했어요. 잠시 뒤 다시 해 주세요."), "그 밖 — 잠시 뒤 다시");
            foreach (var code in new[] { "bad_format", "speaker_error", "not_enrolled", "too_short", "busy" })
                Assert.That(SoundMicText.CalibrateFailed(code, Model, Downloads).Detail, Is.EqualTo("code: " + code), "코드는 '▸ 자세히'에");
        }

        [Test]
        public void CalibrateFailed_English_SaysWhatToDoPerServerCode()
        {
            // 영어 화면에서도 코드마다 할 일이 갈린다 — 작은 번역 표(번역 표 채움과 같은 영어, 관리 패널 화면 이름은 관리 패널 번역 표의 영어)
            const string table = "{\"entries\":["
                + "{\"ko\":\"녹음이 제대로 되지 않았어요. 위 '마이크' 카드에서 장치를 확인해 주세요.\",\"en\":\"The recording didn't come through properly. Check the device on the 'Microphone' card above.\",\"ctx\":\"\"},"
                + "{\"ko\":\"서버에 '{0}'이 없어요. 관리 패널 '{1}' 탭에서 받아 주세요.\",\"en\":\"The server doesn't have the '{0}'. Download it from the '{1}' tab in the control panel.\",\"ctx\":\"\"},"
                + "{\"ko\":\"등록한 목소리가 없어요. 먼저 [등록]으로 내 목소리를 등록해 주세요.\",\"en\":\"No voice is enrolled yet. Enroll your voice with [Enroll] first.\",\"ctx\":\"\"},"
                + "{\"ko\":\"녹음이 너무 짧았어요. [보정]을 다시 누르고 문장을 조금 더 길게 읽어 주세요.\",\"en\":\"The recording was too short. Press [Calibrate] again and read the sentence a little longer.\",\"ctx\":\"\"},"
                + "{\"ko\":\"보정하지 못했어요. 잠시 뒤 다시 해 주세요.\",\"en\":\"Couldn't calibrate. Please try again in a moment.\",\"ctx\":\"\"}]}";
            Assert.That(Loc.Init(Loc.English, table), Is.True);
            const string model = "My-voice recognition model", downloads = "Downloads";
            Assert.That(SoundMicText.CalibrateFailed("bad_format", model, downloads).Text,
                Is.EqualTo("The recording didn't come through properly. Check the device on the 'Microphone' card above."));
            Assert.That(SoundMicText.CalibrateFailed("speaker_error", model, downloads).Text,
                Is.EqualTo("The server doesn't have the 'My-voice recognition model'. Download it from the 'Downloads' tab in the control panel."));
            Assert.That(SoundMicText.CalibrateFailed("not_enrolled", model, downloads).Text, Is.EqualTo("No voice is enrolled yet. Enroll your voice with [Enroll] first."));
            Assert.That(SoundMicText.CalibrateFailed("too_short", model, downloads).Text,
                Is.EqualTo("The recording was too short. Press [Calibrate] again and read the sentence a little longer."));
            Assert.That(SoundMicText.CalibrateFailed("busy", model, downloads).Text, Is.EqualTo("Couldn't calibrate. Please try again in a moment."));
            Assert.That(SoundMicText.CalibrateFailed("too_short", model, downloads).Detail, Is.EqualTo("code: too_short"), "코드는 번역하지 않는다");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs` — «SoundMicText.CalibrateFailed("x").Text, »:

바꾸기 전:
```csharp
                SoundMicText.CalibrateFailed("x").Text, SoundMicText.EnrollNoResponse, SoundMicText.CalibrateNoResponse, SoundMicText.RetryLimit(1),
```
바꾼 뒤:
```csharp
                SoundMicText.CalibrateFailed("x", Model, Downloads).Text, SoundMicText.CalibrateFailed("not_enrolled", Model, Downloads).Text,
                SoundMicText.CalibrateFailed("too_short", Model, Downloads).Text, SoundMicText.EnrollNoResponse, SoundMicText.CalibrateNoResponse, SoundMicText.RetryLimit(1),
```

Settings 테스트 어셈블리가 `Loc`을 쓰게 참조를 하나 더한다:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/OpenMascotAI.Settings.Tests.asmdef` — «"OpenMascotAI.Settings"»:

바꾸기 전:
```
        "OpenMascotAI.Settings"
```
바꾼 뒤:
```
        "OpenMascotAI.Settings",
        "OpenMascotAI.Localization"
```

순수 모델 글 내보내기에 보정 실패 글 셋(등록 없음·너무 짧음·그 밖 — 녹음 형식·모델 없음은 등록 실패와 같은 글이라 이미 모은다):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «Add("settings", SoundMicText.CalibrateFa»:

바꾸기 전:
```csharp
            Add("settings", SoundMicText.CalibrateFailed("timeout").Text);
```
바꾼 뒤:
```csharp
            foreach (var code in new[] { SoundMicText.CodeNotEnrolled, SoundMicText.CodeTooShort, "timeout" })   // 보정 실패 — 코드마다 할 일(C4b 검토 후속)
                Add("settings", SoundMicText.CalibrateFailed(code, PanelScreens.SpeakerModel, PanelScreens.Downloads).Text);
```

- [ ] **Step 15: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SoundMicTextTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c4cd_t0b_red.xml", "-logFile", "$Proj\Logs\c4cd_t0b_red.log")
Show-CompileErrors "$Proj\Logs\c4cd_t0b_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS1501`(`인수 3개를 사용하는 'CalibrateFailed' 메서드에 대한 오버로드가 없습니다.`), `CS0117`(`'SoundMicText'에는 'CodeNotEnrolled'에 대한 정의가 포함되어 있지 않습니다.` 꼴 — `'CodeTooShort'`). 첫 오류 묶음에서 멈추면 일부만 나온다 — 위 가운데 하나 이상이 나오고 다른 까닭의 오류가 없으면 된다.

- [ ] **Step 16: 구현**

보정 실패 — 코드마다 할 일(등록 실패와 같은 꼴, 녹음 형식 글은 둘이 함께 쓰는 속성 하나로):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs` — `CodeSpeakerError` 근처:

바꾸기 전:
```csharp
        /// <summary>서버에 내 목소리 인식 모델이 없다는 코드.</summary>
        public const string CodeSpeakerError = "speaker_error";

        // ── 스피커·마이크 카드 안내 줄 ──
```
바꾼 뒤:
```csharp
        /// <summary>서버에 내 목소리 인식 모델이 없다는 코드.</summary>
        public const string CodeSpeakerError = "speaker_error";
        /// <summary>보정 — 서버에 등록한 목소리가 없다는 코드(먼저 등록한다).</summary>
        public const string CodeNotEnrolled = "not_enrolled";
        /// <summary>녹음이 너무 짧다는 코드(서버가 앞뒤 조용한 부분을 잘라 잰다 — 조금 더 길게 다시 읽는다).</summary>
        public const string CodeTooShort = "too_short";

        // ── 스피커·마이크 카드 안내 줄 ──
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs` — `CalibrateFailed` 근처:

바꾸기 전:
```csharp
            string text = code == CodeBadFormat ? Loc.T("녹음이 제대로 되지 않았어요. 위 '마이크' 카드에서 장치를 확인해 주세요.")
                : code == CodeSpeakerError ? ModelMissing(speakerModel, downloadsTab)
                : Loc.T("등록하지 못했어요. 잠시 뒤 다시 해 주세요.");
            return new SpeakerFlowNotice(text, DetailOf(code));
        }

        /// <summary>보정 실패(서버가 코드를 줬다) — 잠시 뒤 다시, 코드는 '▸ 자세히'로.</summary>
        public static SpeakerFlowNotice CalibrateFailed(string code)
            => new SpeakerFlowNotice(Loc.T("보정하지 못했어요. 잠시 뒤 다시 해 주세요."), DetailOf(code));
```
바꾼 뒤:
```csharp
            string text = code == CodeBadFormat ? BadRecording
                : code == CodeSpeakerError ? ModelMissing(speakerModel, downloadsTab)
                : Loc.T("등록하지 못했어요. 잠시 뒤 다시 해 주세요.");
            return new SpeakerFlowNotice(text, DetailOf(code));
        }

        /// <summary>
        /// 보정 실패(서버가 코드를 줬다 — OpenMascotAI_Server/Core/server/app.py의 /asr/speaker/calibrate) — 코드마다 할 일(C4b 검토 후속, 전에는 모두 "잠시 뒤 다시"):
        /// 녹음 형식(bad_format)이면 마이크 장치, 모델 없음(speaker_error)이면 받을 곳(다시 해도 소용없다), 등록 없음(not_enrolled)이면 먼저 등록, 너무 짧음
        /// (too_short)이면 조금 더 길게 다시, 그 밖이면 잠시 뒤 다시. 코드는 '▸ 자세히'로(스펙 §5-2).
        /// </summary>
        public static SpeakerFlowNotice CalibrateFailed(string code, string speakerModel, string downloadsTab)
        {
            string text = code == CodeBadFormat ? BadRecording
                : code == CodeSpeakerError ? ModelMissing(speakerModel, downloadsTab)
                : code == CodeNotEnrolled ? Loc.T("등록한 목소리가 없어요. 먼저 [등록]으로 내 목소리를 등록해 주세요.")
                : code == CodeTooShort ? Loc.T("녹음이 너무 짧았어요. [보정]을 다시 누르고 문장을 조금 더 길게 읽어 주세요.")
                : Loc.T("보정하지 못했어요. 잠시 뒤 다시 해 주세요.");
            return new SpeakerFlowNotice(text, DetailOf(code));
        }

        /// <summary>녹음 형식이 맞지 않았다 — 같은 탭 위 '마이크' 카드에서 장치를 본다(등록·보정 공통).</summary>
        static string BadRecording => Loc.T("녹음이 제대로 되지 않았어요. 위 '마이크' 카드에서 장치를 확인해 주세요.");
```

부르는 곳 — 관리 패널 화면 이름(모델 없음일 때 받을 곳)을 넘긴다:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs` — «if (!r.ok) { EndBusy(SoundMicText.Calibr»:

바꾸기 전:
```csharp
                if (!r.ok) { EndBusy(SoundMicText.CalibrateFailed(r.code)); return; }
```
바꾼 뒤:
```csharp
                // 실패 코드마다 할 일(모델 없음이면 받을 곳·등록 없음이면 먼저 등록·너무 짧으면 길게 다시 — C4b 검토 후속), 코드는 '▸ 자세히'
                if (!r.ok) { EndBusy(SoundMicText.CalibrateFailed(r.code, PanelScreens.SpeakerModel, PanelScreens.Downloads)); return; }
```

주석 둘(동작은 그대로):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs` — «/// 한다(멱등). 줄이 그 카드의 직계 자식이 아니거나 글꼴을 빌릴 »:

바꾸기 전:
```csharp
        /// 한다(멱등). 줄이 그 카드의 직계 자식이 아니거나 글꼴을 빌릴 카드 머리가 없으면 null.
        /// </summary>
```
바꾼 뒤:
```csharp
        /// 한다(멱등). 줄이 그 카드의 직계 자식이 아니거나 글꼴을 빌릴 카드 머리가 없으면 null.
        /// 한계(C4b 검토 후속): 씬 카드의 소제목과 달리 소제목 목록(s_headers)에 들지 않고 아래 줄들을 따라가지 않는다 — 보기(기본·고급)로만 숨고, 그 아래 줄이
        /// 상황 때문에 모두 숨어도(SetActive) 소제목은 남는다. 그래서 늘 보이는 고급 줄 위에만 쓴다(지금은 마지막 판정 줄 하나). 상황에 따라 숨는 줄 위에 쓰려면
        /// 그 줄들을 따라가게 고치고 테스트를 더한다.
        /// </summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «/// <summary>말 시작·끝 감지 파일이 없을 때 카드 안내(옛 »:

바꾸기 전:
```csharp
        /// <summary>말 시작·끝 감지 파일이 없을 때 카드 안내(옛 'VAD 모델이 존재하지 않습니다…'). 받기를 멈추거나 실패한 뒤 AudioModelDownloader가 이 글로 되돌린다.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>말 시작·끝 감지 파일이 없을 때 카드 안내(옛 'VAD 모델이 존재하지 않습니다…'). 씬에 굽는 글이라 받는 동안·뒤에도 그대로다 — 받기 진행·실패는
        /// AudioModelDownloader가 버튼·진행 칸에 쓰고 이 글은 건드리지 않는다(C4b 검토 후속 — 옛 주석이 '되돌린다'고 잘못 적었다).</summary>
```

- [ ] **Step 17: 테스트 통과 확인**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SoundMicTextTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c4cd_t0b.xml", "-logFile", "$Proj\Logs\c4cd_t0b.log")
Read-TestRun "$Proj\Logs\c4cd_t0b.xml"
Show-CompileErrors "$Proj\Logs\c4cd_t0b.log"
```

Expected: `total=9 passed=9 failed=0`(SoundMicText 8 + PureUiTextDump 1), `error CS` 없음.

- [ ] **Step 18: 번역 표 — `sync` 한 번, 채움 하나, 게이트**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +2 −0 → 1003개`, `web: +0 −0 → 1702개` — 더한 것은 아래 채움의 둘(등록 없음·너무 짧음 — 녹음 형식·모델 없음·그 밖은 이미 있는 키), 지운 것은 없다. 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c4cd_t0b_client.json`

```json
{
 "등록한 목소리가 없어요. 먼저 [등록]으로 내 목소리를 등록해 주세요.": "No voice is enrolled yet. Enroll your voice with [Enroll] first.",
 "녹음이 너무 짧았어요. [보정]을 다시 누르고 문장을 조금 더 길게 읽어 주세요.": "The recording was too short. Press [Calibrate] again and read the sentence a little longer."
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c4cd_t0b_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: `client: 2개 채움`, `[]`, `OK`, `위반 129건 · 기준치 124건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`(그대로 — 새 글 둘은 해요체이고 금지어가 없다, 옛 글은 '그 밖' 갈래로 남는다), `P passed, S skipped`(Step 5와 같은 수).

- [ ] **Step 19: 커밋(0b)**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/OpenMascotAI.Settings.Tests.asmdef OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json
git status --short
git commit -m "fix(client): 내 목소리 [보정] 실패 글을 서버 코드마다 — 녹음 형식은 위 '마이크' 카드의 장치, 모델 없음은 받을 곳(관리 패널 '다운로드'), 등록 없음은 먼저 [등록], 너무 짧음은 [보정]을 다시 누르고 조금 더 길게, 그 밖은 잠시 뒤 다시(코드는 '▸ 자세히' 그대로), 한국어·영어 테스트(Settings 테스트 어셈블리가 Localization 참조), InsertCodeAdvancedHeader의 한계와 VadMissingText 주석을 사실대로, 번역 표 sync — C4b 검토 후속 작은 2·작은 4·잔손질, 캐릭터 앱 C4cd Task 0

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

#### Task 0 끝 확인 — EditMode 전체·게이트·Win64 빌드·실빌드(자비스 탭 '후')

- [ ] **Step 20: EditMode 전체(스크래치 사본)**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c4cd_t0_full.xml", "-logFile", "$Proj\Logs\c4cd_t0_full.log")
Read-TestRun "$Proj\Logs\c4cd_t0_full.xml"
Show-CompileErrors "$Proj\Logs\c4cd_t0_full.log"
```

Expected: `total=B+2`(C4b 끝이 3540이면 3542), `failed=1`(Step 4와 같은 `OrtUnityEnvTest.GetOrtLibPathExists`만), `error CS` 없음.

- [ ] **Step 21: 스크립트 게이트·번역 표·관리 패널 테스트**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py missing web
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
```

Expected: `P passed, S skipped`(Step 5와 같다); `[]`; `[]`; `OK`; `위반 129건 · 기준치 124건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`; 관리 패널 정적 테스트 Step 5와 같은 수 모두 통과.

- [ ] **Step 22: Win64 빌드(Task 0 상태)**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$Tmp\omac6b", "-logFile", "$Proj\Logs\c4cd_t0_build.log") -TimeoutMin 60
Select-String -Path "$Proj\Logs\c4cd_t0_build.log" -Pattern "\[PlayerBuild\]"
Show-CompileErrors "$Proj\Logs\c4cd_t0_build.log"
Select-String -Path "<스크래치>\c4cdbuild\OpenMascotAI_Data\boot.config" -Pattern "^force-d3d11-bitblt-model" | ForEach-Object { $_.Line }
```

Expected: `[PlayerBuild] Succeeded errors=0 …`, `error CS` 없음, `force-d3d11-bitblt-model=` 줄(Step 6과 같다 — 없으면 실빌드를 띄우지 말고 머리글의 'PC가 멈췄으면' 순서대로).

- [ ] **Step 23: 실빌드 — 자비스 탭 '후'(Step 9와 같은 다섯 실행)**

Step 7의 변수를 쓴다(새 셸이면 Step 7의 코드 블록을 다시 돈다). 확인 앞 Step 7의 ①·②를 다시 본다.

```powershell
$W0 = "$O\t0"
& $PY "<스크래치>\c4cdrun.py" $B $W0 jb_ko --shots --expect 2 --seconds 150 --log-lacks "[JarvisTab]" -- -uitextdump "$W0\jb_ko.json" @PP @JB
& $PY "<스크래치>\c4cdcheck.py" $R "$W0\jb_ko.json" --zero settings/Jarvis --where-has "settings/Jarvis=자비스 모드" "settings/Jarvis=말로 컴퓨터 일을 시켜요." "settings/Jarvis=자비스 모드 켜기"
& $PY "<스크래치>\c4cdrun.py" $B $W0 jb_en --shots --expect 2 --seconds 150 --log-lacks "[JarvisTab]" -- -uilang en -uitextdump "$W0\jb_en.json" @PP @JB
& $PY "<스크래치>\c4cdcheck.py" $R "$W0\jb_en.json" --zero settings/Jarvis --where-has "settings/Jarvis=Jarvis Mode" "settings/Jarvis=Tell it to do things on your computer." "settings/Jarvis=Turn on Jarvis Mode"
& $PY "<스크래치>\c4cdrun.py" $B $W0 jf_ko --shots --expect 2 --seconds 150 --log-lacks "[JarvisTab]" -- -uiview advanced -uitextdump "$W0\jf_ko.json" @PP @JF
& $PY "<스크래치>\c4cdrun.py" $B $W0 jv_ko --set $TALL --shots --expect 4 --seconds 150 -- -uiview advanced -uitextdump "$W0\jv_ko.json" @PP @JV
& $PY "<스크래치>\c4cdrun.py" $B $W0 jv_en --set $TALL --shots --expect 4 --seconds 150 -- -uiview advanced -uilang en -uitextdump "$W0\jv_en.json" @PP @JV
```

Expected: 모든 실행의 `투명 창 검사` `통과`·`Exception 줄 0개`·종료 코드 0(로그에 `[JarvisTab]` 경고·오류 줄이 없다 — 견본·토글 결손 없음), c4cdcheck 둘 종료 코드 0 — 자비스 탭 기본 보기 금지어 0건(C4b 끝 기준 그대로). 글 쏟기는 같은 글을 한 화면에서 하나로 모으므로 머리 겹침은 그림으로 본다 — `<스크래치>\c4cdout\before\`(Step 9)와 `<스크래치>\c4cdout\t0\`의 같은 이름 그림을 나란히:
- `jb_ko_02_settingstab_Jarvis.png`·`jb_en_02_…`: 카드 머리 '자비스 모드'('Jarvis Mode') 바로 아래가 회색 한 줄 "말로 컴퓨터 일을 시켜요."(영어 "Tell it to do things on your computer.")이고 그 아래 '자비스 모드 켜기' — 보라색 큰 머리 '자비스 모드'가 더는 없다(전에는 있었다). 같은 머리가 잇달아 두 번 나오지 않는다.
- `jf_ko_02_settingstab_Jarvisb.png`: '파일 이름 색인 사용' 스위치가 꺼졌고 그 밑 들여 쓴 두 칸의 글이 회색이다(전에는 흰 글). 두 스위치는 잠겨 누를 수 없지만 색은 그대로다 — '상주 감시'는 켜진 보라색 그대로(값도 켜짐 그대로). '한 번 더 묻기' 마스터를 끈 아래 칸과 같은 모습이다(잠긴 칸은 글만 회색 — 계획 확인 때 마스터를 끈 실행으로 견줬다).
- `jv_ko_02_…`·`jv_ko_04_…`(영어 `jv_en_…`): Step 9와 같은 구역이 보인다(맨 위 머리 한 줄이 빠져 내용이 약 40px 위로 올라온 것 말고 같다) — 묻기 세부의 "고급" 소제목과 들여 쓴 칸, 기록·사용자 별칭·한도, 파일 색인 하위 칸 글이 회색.

다르면(머리가 남았거나, 하위 칸 글이 회색이 아니거나, 다른 줄이 사라졌으면) 0a를 고친 커밋을 더하고 Step 20부터 다시 돈다.

- [ ] **Step 24: 정리**

```powershell
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c4cdbuild*" } | Stop-Process
Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue
```

Expected: 마지막 줄이 비어 있다. 손으로 눌러 봐야 하는 C4b 검토 후속(서버가 켜진 채 [보정] 실패 코드마다의 글, 파일 색인을 켜고 끌 때 하위 칸이 바로 풀리고 잠기는지, [취소]로 되돌릴 때 하위 칸 모습이 값을 따르는지)은 Task 8의 사용자 실측 점검표 1~3에 있다. **여기까지가 Task 0이다** — C4b 검토 후속만 따로 내보내려면 이 상태에서 멈춘다.

---

### Task 1: C4c 순수 쪽 — 일반 탭 글·값(`GeneralTabModel`), 잠금 글(`LockText`), 접속 코드 안내, 그래픽카드 카드 글, 단축키 안내의 탭 이름

화면에 붙이기 전에 엔진 없이 시험할 수 있는 것을 먼저 만든다(스펙 §10-4). ① 새 `Settings/GeneralTabModel`(스펙 §3-6): 리얼톡 카드 첫 설명 "화면을 보고 먼저 말을 걸어요. 켜고 끄기는 트레이 메뉴 '리얼톡'에서 해요."(공통 §5-2 — 처음 나오는 고유 기능 이름에 한 줄 설명), '내 감정' 카드 안내 "켜면 대화 모델에 내 감정 상태를 함께 보내요. 지금은 감정을 읽지 않고 늘 '보통'으로 보내요."(실제 동작 — 감정 읽기는 없다), 화면 읽는 해상도의 드롭다운 자리 ↔ 저장값(`PixelValues` = 옛 영어 이름 Low·Medium·High·Ultra 그대로 — `DesktopObserver`가 그 글을 읽는다; 모르는 저장값은 기본 '높음' 자리), 화면 보는 간격 값 글 "10초"(옛 "10.0s" — 반올림한 정수 + 단위). ② 새 `Settings/LockText`(스펙 §3-7 — 잠금 동작은 그대로, 문구만): 잠금 화면 두 글, 비밀번호 바꾸기 결과 넷, 복구 안내, 기본 비밀번호 안내(해요체). ③ `Server/Protocol/AccessTokenRules`의 안내 둘 — 용어 사전 '접속 코드'(옛 '접속 토큰'·'토큰')와 만드는 곳 '서버 PC 관리 패널 기기 연결'(C3의 `PanelScreens.Devices`와 같은 이름). ④ `Layout/GpuCardFormat`(서버 연결 탭 그래픽카드 카드 — 고급): 제목 "그래픽카드 0 · 이름"(옛 "GPU 0 · …"), 사용률(옛 '부하'), 역할 이름을 쉬운 말로(`RoleName` — LLM → 대화 모델, TTS → 목소리, 서버 태그 '감정분석' → 감정 분석, ASR → 음성 인식), 자동 선택 줄, 기다림 글. ⑤ 단축키 등록 실패 안내(`CaptureHotkeyRules`·상태등 `StatusLightLabels`)의 '기타 탭' → '일반' 탭(C2가 탭 이름을 바꿨다), '윈도우' → 'Windows'. 순수 모델 글 내보내기(스펙 §10-1 가)에 C4c 글을 더한다. 화면에 붙이는 것은 Task 4(잠금·일반)·Task 3(씬 글자).

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/GeneralTabModel.cs`, `…/Settings/LockText.cs` (+ `.meta`)
- Modify: `…/Server/Protocol/AccessToken.cs`, `…/Layout/GpuCardFormat.cs`, `…/Layout/CaptureHotkeyRules.cs`, `…/Layout/StatusLightLabels.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/GeneralTabModelTests.cs`, `…/Settings/LockTextTests.cs` (+ `.meta`), `…/Server/AccessTokenTests.cs`, `…/Layout/GpuCardFormatTests.cs`, `…/Layout/CaptureHotkeyRulesTests.cs`, `…/Layout/StatusLightLabelsTests.cs`, `…/UiText/PureUiTextDumpTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/GeneralTabModelTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/GeneralTabModelTests.cs
// '일반' 탭 순수 쪽(Settings/GeneralTabModel — 캐릭터 앱 C4c, 스펙 2026-10-16 character-app-ui §3-6): 안내 줄 둘의 글(해요체·금지어 없음),
// '화면 읽는 해상도' 드롭다운 자리 ↔ 저장값(옛 영어 이름 그대로 — 저장 파일·DesktopObserver가 바뀌지 않는다), '화면 보는 간격' 값 글("10초").
// EN: General tab pure side — hint lines, the capture-resolution index ↔ stored value mapping and the interval label.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    public class GeneralTabModelTests
    {
        [Test]
        public void HintLines_AreTheSpecSentences()
        {
            Assert.That(GeneralTabModel.RealTalkIntro, Is.EqualTo("화면을 보고 먼저 말을 걸어요. 켜고 끄기는 트레이 메뉴 '리얼톡'에서 해요."));
            Assert.That(GeneralTabModel.EmotionHint, Is.EqualTo("켜면 대화 모델에 내 감정 상태를 함께 보내요. 지금은 감정을 읽지 않고 늘 '보통'으로 보내요."));
            foreach (var text in new[] { GeneralTabModel.RealTalkIntro, GeneralTabModel.EmotionHint })
            {
                StringAssert.DoesNotContain("니다", text, "해요체");
                StringAssert.DoesNotContain("LLM", text);
            }
        }

        [Test]
        public void PixelIndex_KeepsTheStoredEnglishNames()
        {
            // 선택지 글은 쉬운 말(낮음·보통·높음·최고 — 씬), 저장값은 옛 이름 그대로 — 저장 파일·DesktopObserver(UISettingEnums.RealtimePixelEnums)가 바뀌지 않는다
            Assert.That(GeneralTabModel.PixelValues, Is.EqualTo(new[] { "Low", "Medium", "High", "Ultra" }));
            for (int i = 0; i < GeneralTabModel.PixelValues.Length; i++)
            {
                Assert.That(GeneralTabModel.PixelIndexOf(GeneralTabModel.PixelValues[i]), Is.EqualTo(i));
                Assert.That(GeneralTabModel.PixelValueAt(i), Is.EqualTo(GeneralTabModel.PixelValues[i]));
            }
            Assert.That(GeneralTabModel.PixelIndexOf("ultra"), Is.EqualTo(3), "대소문자 무시");
        }

        [Test]
        public void PixelIndex_UnknownOrOutOfRange_FallsBackToHigh()
        {
            Assert.That(GeneralTabModel.PixelIndexOf(null), Is.EqualTo(2));
            Assert.That(GeneralTabModel.PixelIndexOf("낮음"), Is.EqualTo(2), "화면 글은 저장값이 아니다");
            Assert.That(GeneralTabModel.PixelValueAt(-1), Is.EqualTo("High"));
            Assert.That(GeneralTabModel.PixelValueAt(4), Is.EqualTo("High"));
        }

        [Test]
        public void IntervalLabel_RoundsToWholeSeconds()
        {
            Assert.That(GeneralTabModel.IntervalLabel(10f), Is.EqualTo("10초"));
            Assert.That(GeneralTabModel.IntervalLabel(9.5f), Is.EqualTo("10초"), "반올림(0.5는 올림)");
            Assert.That(GeneralTabModel.IntervalLabel(1.2f), Is.EqualTo("1초"));
            Assert.That(GeneralTabModel.IntervalLabel(60f), Is.EqualTo("60초"));
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/GeneralTabModelTests.cs.meta`

```text
fileFormatVersion: 2
guid: 6059794f7343424ea2095af9690cb0e4
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/LockTextTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/LockTextTests.cs
// 잠금 탭·잠금 화면 문구(Settings/LockText — 캐릭터 앱 C4c, 스펙 2026-10-16 character-app-ui §3-7·§5-2): 스펙 표의 해요체 글 그대로, 옛 합니다체·옛 말이 없다
// (한국어 — 번역은 문구 게이트). 기본 비밀번호 안내는 비밀번호 값 한 곳(LockPasswordHasher.DefaultPassword)을 넣는다.
// EN: Lock tab and lock screen copy — the spec's polite-style sentences, no old formal endings; the default-password hint takes the one value.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    public class LockTextTests
    {
        [Test]
        public void Texts_AreTheSpecSentences()
        {
            Assert.That(LockText.Locked, Is.EqualTo("잠겨 있어요.\n비밀번호를 넣어 주세요."));
            Assert.That(LockText.LockedAfterRestart, Is.EqualTo("잠긴 채로 다시 시작했어요.\n비밀번호를 넣어 주세요."));
            Assert.That(LockText.EmptyField, Is.EqualTo("빈 칸이 있어요."));
            Assert.That(LockText.WrongPassword, Is.EqualTo("비밀번호가 맞지 않아요."));
            Assert.That(LockText.Mismatch, Is.EqualTo("새 비밀번호 두 칸이 서로 달라요."));
            Assert.That(LockText.Changed, Is.EqualTo("비밀번호를 바꿨어요."));
            Assert.That(LockText.RecoveryNotice, Is.EqualTo("설정을 처음 상태로 되돌리면 잠금이 풀려요.\n대화 기록과 기억은 서버에 그대로 남아요."));
        }

        [Test]
        public void Texts_HaveNoFormalEndingsOrOldWords()
        {
            foreach (var text in new[] { LockText.Locked, LockText.LockedAfterRestart, LockText.EmptyField, LockText.WrongPassword, LockText.Mismatch,
                                         LockText.Changed, LockText.RecoveryNotice, LockText.DefaultPasswordHint(LockPasswordHasher.DefaultPassword) })
            {
                StringAssert.DoesNotContain("니다", text, "해요체");
                StringAssert.DoesNotContain("시스템", text);
                StringAssert.DoesNotContain("변경", text, "용어 — 바꾸기");
            }
        }

        [Test]
        public void DefaultPasswordHint_TakesTheOneValue()
        {
            Assert.That(LockText.DefaultPasswordHint(LockPasswordHasher.DefaultPassword), Is.EqualTo("비밀번호를 바꾼 적이 없다면 3545예요."));
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/LockTextTests.cs.meta`

```text
fileFormatVersion: 2
guid: 2c5572e889b04bfe91e8c548d70b24c7
```

접속 코드 안내·그래픽카드 카드 글·단축키 안내:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Server/AccessTokenTests.cs` — `HintTexts_SayAccessCode_AndPointToTheDevicesScreen` 근처:

바꾸기 전:
```csharp
            StringAssert.Contains("128", AccessTokenRules.FormatHint);
        }
```
바꾼 뒤:
```csharp
            StringAssert.Contains("128", AccessTokenRules.FormatHint);
        }

        [Test]
        public void HintTexts_SayAccessCode_AndPointToTheDevicesScreen()
        {
            // 캐릭터 앱 C4c(스펙 2026-10-16 §3-5·§5-2): 용어 사전 '접속 코드'(옛 '접속 토큰'·'토큰'), 만드는 곳은 서버 PC 관리 패널 '기기 연결'
            Assert.That(AccessTokenRules.DefaultHint,
                Is.EqualTo("다른 컴퓨터의 서버에 붙을 때만 넣어요. 서버 PC 관리 패널 '기기 연결'에서 만든 코드를 붙여 넣으세요."));
            Assert.That(AccessTokenRules.FormatHint, Does.StartWith("접속 코드는 16~128자"));
            foreach (var text in new[] { AccessTokenRules.DefaultHint, AccessTokenRules.FormatHint })
                StringAssert.DoesNotContain("토큰", text);
        }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/GpuCardFormatTests.cs` — «/// <summary>서버 그래픽카드 카드 문자열 포맷(스펙 2026-»:

바꾸기 전:
```csharp
    /// <summary>서버 그래픽카드 카드 문자열 포맷(스펙 2026-09-09 §4-2) — 경계값과 JsonUtility null 계약.</summary>
```
바꾼 뒤:
```csharp
    /// <summary>서버 그래픽카드 카드 문자열 포맷(스펙 2026-09-09 §4-2, 화면 말은 2026-10-16 character-app-ui §3-5 — 캐릭터 앱 C4c) — 경계값과 JsonUtility null 계약.</summary>
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/GpuCardFormatTests.cs` — `Title_JoinsIdAndName` 근처:

바꾸기 전:
```csharp
                "{\"ko\":\"부하 {0}%\",\"en\":\"Load {0}%\",\"ctx\":\"\"}," +
                "{\"ko\":\"감정분석\",\"en\":\"Emotion analysis\",\"ctx\":\"\"}," +
                "{\"ko\":\"사용 중인 기능 없음\",\"en\":\"No features in use\",\"ctx\":\"\"}," +
                "{\"ko\":\"자동 선택(기본 GPU): {0}\",\"en\":\"Auto (default GPU): {0}\",\"ctx\":\"\"}]}");
            Assert.AreEqual("44.8 / 47.4 GB · Load 37%", GpuCardFormat.Usage(45830, 48565, 37));
            Assert.AreEqual("LLM · Emotion analysis", GpuCardFormat.Roles(new[] { "LLM", "감정분석" }));
            Assert.AreEqual("No features in use", GpuCardFormat.Roles(null));
            Assert.AreEqual("Auto (default GPU): TTS · Emotion analysis", GpuCardFormat.AutoNote(new[] { "TTS", "감정분석" }));
        }

        [Test] public void Title_JoinsIdAndName() => Assert.AreEqual("GPU 0 · NVIDIA RTX A6000", GpuCardFormat.Title(0, "NVIDIA RTX A6000"));
        [Test] public void Title_EmptyName() => Assert.AreEqual("GPU 1", GpuCardFormat.Title(1, ""));

        [Test] public void Usage_GbOneDecimalWithLoad() => Assert.AreEqual("44.8 / 47.4 GB · 부하 37%", GpuCardFormat.Usage(45830, 48565, 37));
        [Test] public void Usage_OmitsLoadWhenNegative() => Assert.AreEqual("44.8 / 47.4 GB", GpuCardFormat.Usage(45830, 48565, -1));
        [Test] public void Usage_UnknownUsed() => Assert.AreEqual("? / 24.0 GB · 부하 4%", GpuCardFormat.Usage(-1, 24576, 4));
        [Test] public void Usage_ZeroTotal() => Assert.AreEqual("? / ? GB", GpuCardFormat.Usage(-1, 0, -1));

        [Test] public void Roles_Joined() => Assert.AreEqual("LLM · TTS · 감정분석", GpuCardFormat.Roles(new[] { "LLM", "TTS", "감정분석" }));
        [Test] public void Roles_EmptyOrNull()
        {
            Assert.AreEqual("사용 중인 기능 없음", GpuCardFormat.Roles(new string[0]));
            Assert.AreEqual("사용 중인 기능 없음", GpuCardFormat.Roles(null));
        }

        [Test] public void AutoNote_Joined() => Assert.AreEqual("자동 선택(기본 GPU): TTS · ASR", GpuCardFormat.AutoNote(new[] { "TTS", "ASR" }));
        [Test] public void AutoNote_EmptyOrNull()
        {
            Assert.AreEqual("", GpuCardFormat.AutoNote(new string[0]));
            Assert.AreEqual("", GpuCardFormat.AutoNote(null));
        }
```
바꾼 뒤:
```csharp
                "{\"ko\":\"그래픽카드 {0}\",\"en\":\"Graphics card {0}\",\"ctx\":\"\"}," +
                "{\"ko\":\"사용률 {0}%\",\"en\":\"Usage {0}%\",\"ctx\":\"\"}," +
                "{\"ko\":\"대화 모델\",\"en\":\"Chat model\",\"ctx\":\"\"}," +
                "{\"ko\":\"감정 분석\",\"en\":\"Emotion analysis\",\"ctx\":\"\"}," +
                "{\"ko\":\"목소리\",\"en\":\"Voice\",\"ctx\":\"\"}," +
                "{\"ko\":\"사용 중인 기능 없음\",\"en\":\"No features in use\",\"ctx\":\"\"}," +
                "{\"ko\":\"자동으로 고른 그래픽카드: {0}\",\"en\":\"Picked automatically: {0}\",\"ctx\":\"\"}]}");
            Assert.AreEqual("Graphics card 0 · NVIDIA RTX A6000", GpuCardFormat.Title(0, "NVIDIA RTX A6000"));
            Assert.AreEqual("44.8 / 47.4 GB · Usage 37%", GpuCardFormat.Usage(45830, 48565, 37));
            Assert.AreEqual("Chat model · Emotion analysis", GpuCardFormat.Roles(new[] { "LLM", "감정분석" }));
            Assert.AreEqual("No features in use", GpuCardFormat.Roles(null));
            Assert.AreEqual("Picked automatically: Voice · Emotion analysis", GpuCardFormat.AutoNote(new[] { "TTS", "감정분석" }));
        }

        [Test] public void Title_JoinsIdAndName() => Assert.AreEqual("그래픽카드 0 · NVIDIA RTX A6000", GpuCardFormat.Title(0, "NVIDIA RTX A6000"));
        [Test] public void Title_EmptyName() => Assert.AreEqual("그래픽카드 1", GpuCardFormat.Title(1, ""));

        [Test] public void Usage_GbOneDecimalWithLoad() => Assert.AreEqual("44.8 / 47.4 GB · 사용률 37%", GpuCardFormat.Usage(45830, 48565, 37));
        [Test] public void Usage_OmitsLoadWhenNegative() => Assert.AreEqual("44.8 / 47.4 GB", GpuCardFormat.Usage(45830, 48565, -1));
        [Test] public void Usage_UnknownUsed() => Assert.AreEqual("? / 24.0 GB · 사용률 4%", GpuCardFormat.Usage(-1, 24576, 4));
        [Test] public void Usage_ZeroTotal() => Assert.AreEqual("? / ? GB", GpuCardFormat.Usage(-1, 0, -1));

        [Test] public void Roles_Joined() => Assert.AreEqual("대화 모델 · 목소리 · 감정 분석", GpuCardFormat.Roles(new[] { "LLM", "TTS", "감정분석" }));
        [Test] public void Roles_EmptyOrNull()
        {
            Assert.AreEqual("사용 중인 기능 없음", GpuCardFormat.Roles(new string[0]));
            Assert.AreEqual("사용 중인 기능 없음", GpuCardFormat.Roles(null));
        }

        [Test]
        public void RoleName_GlossaryNamesForServerTags_UnknownStays()
        {
            // 캐릭터 앱 C4c(스펙 2026-10-16 §3-5): 서버 태그(Core/hardware/gpu_roles.py)는 그대로 받고 화면 이름만 용어 사전으로
            Assert.AreEqual("대화 모델", GpuCardFormat.RoleName("LLM"));
            Assert.AreEqual("목소리", GpuCardFormat.RoleName("TTS"));
            Assert.AreEqual("감정 분석", GpuCardFormat.RoleName("감정분석"));
            Assert.AreEqual("음성 인식", GpuCardFormat.RoleName("ASR"));
            Assert.AreEqual("NEW_ROLE", GpuCardFormat.RoleName("NEW_ROLE"), "모르는 태그는 그대로");
            Assert.AreEqual("", GpuCardFormat.RoleName(null));
        }

        [Test] public void AutoNote_Joined() => Assert.AreEqual("자동으로 고른 그래픽카드: 목소리 · 음성 인식", GpuCardFormat.AutoNote(new[] { "TTS", "ASR" }));
        [Test] public void AutoNote_EmptyOrNull()
        {
            Assert.AreEqual("", GpuCardFormat.AutoNote(new string[0]));
            Assert.AreEqual("", GpuCardFormat.AutoNote(null));
        }

        [Test] public void WaitingForServer_IsHaeyo() => Assert.AreEqual("서버에 연결되면 보여요", GpuCardFormat.WaitingForServer);
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/CaptureHotkeyRulesTests.cs` — «StringAssert.Contains("기타 탭", one, "바꾸는 »:

바꾸기 전:
```csharp
            StringAssert.Contains("기타 탭", one, "바꾸는 곳을 알려 준다");
```
바꾼 뒤:
```csharp
            StringAssert.Contains("설정 '일반' 탭의 '단축키'", one, "바꾸는 곳을 알려 준다(옛 기타 탭 — 캐릭터 앱 C4c)");
            StringAssert.DoesNotContain("기타 탭", one);
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/CaptureHotkeyRulesTests.cs` — «StringAssert.Contains("다른 프로그램이 Pause", »:

바꾸기 전:
```csharp
            StringAssert.Contains("다른 프로그램이 Pause", inUse, "1409 = 이미 등록된 조합");
            var other = CaptureHotkeyRules.RegisterFailedText(new[] { ("Ctrl+Alt+K", 5) });
            StringAssert.DoesNotContain("다른 프로그램", other, "1409가 아니면 다른 프로그램 탓을 하지 않는다");
            StringAssert.Contains("Ctrl+Alt+K", other);
            StringAssert.Contains("오류 5", other, "오류 코드를 적는다");
            StringAssert.Contains("기타 탭", other);
```
바꾼 뒤:
```csharp
            StringAssert.Contains("Windows나 다른 프로그램이 Pause", inUse, "1409 = 이미 등록된 조합");
            var other = CaptureHotkeyRules.RegisterFailedText(new[] { ("Ctrl+Alt+K", 5) });
            StringAssert.DoesNotContain("다른 프로그램", other, "1409가 아니면 다른 프로그램 탓을 하지 않는다");
            StringAssert.Contains("Ctrl+Alt+K", other);
            StringAssert.Contains("오류 5", other, "오류 코드를 적는다");
            StringAssert.Contains("'일반' 탭", other);
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/CaptureHotkeyRulesTests.cs` — «Loc.Init(Loc.English, "{\"entries\":[{\"»:

바꾸기 전:
```csharp
            Loc.Init(Loc.English, "{\"entries\":[{\"ko\":\"윈도우나 다른 프로그램이 {0} 키를 쓰고 있어 단축키로 등록하지 못했어요 — 설정의 기타 탭 '단축키'에서 바꿀 수 있어요\"," +
                                  "\"en\":\"Windows or another app is using {0}, so it could not be registered as a shortcut — change it under Settings, Etc tab, 'Shortcuts'\",\"ctx\":\"\"}," +
                                  "{\"ko\":\"{0} 키를 단축키로 등록하지 못했어요 (오류 {1}) — 설정의 기타 탭 '단축키'에서 바꿀 수 있어요\"," +
                                  "\"en\":\"Could not register {0} as a shortcut (error {1}) — change it under Settings, Etc tab, 'Shortcuts'\",\"ctx\":\"\"}]}");
            Assert.AreEqual("Windows or another app is using Pause, so it could not be registered as a shortcut — change it under Settings, Etc tab, 'Shortcuts'",
                CaptureHotkeyRules.RegisterFailedText(new[] { ("Pause", 1409) }));
            Assert.AreEqual("Could not register Ctrl+Alt+K as a shortcut (error 5) — change it under Settings, Etc tab, 'Shortcuts'",
```
바꾼 뒤:
```csharp
            Loc.Init(Loc.English, "{\"entries\":[{\"ko\":\"Windows나 다른 프로그램이 {0} 키를 쓰고 있어 단축키로 등록하지 못했어요 — 설정 '일반' 탭의 '단축키'에서 바꿀 수 있어요\"," +
                                  "\"en\":\"Windows or another app is using {0}, so it could not be registered as a shortcut - change it under Settings, General tab, 'Shortcuts'\",\"ctx\":\"\"}," +
                                  "{\"ko\":\"{0} 키를 단축키로 등록하지 못했어요 (오류 {1}) — 설정 '일반' 탭의 '단축키'에서 바꿀 수 있어요\"," +
                                  "\"en\":\"Could not register {0} as a shortcut (error {1}) - change it under Settings, General tab, 'Shortcuts'\",\"ctx\":\"\"}]}");
            Assert.AreEqual("Windows or another app is using Pause, so it could not be registered as a shortcut - change it under Settings, General tab, 'Shortcuts'",
                CaptureHotkeyRules.RegisterFailedText(new[] { ("Pause", 1409) }));
            Assert.AreEqual("Could not register Ctrl+Alt+K as a shortcut (error 5) - change it under Settings, General tab, 'Shortcuts'",
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/StatusLightLabelsTests.cs` — «StringAssert.Contains("2개", line);»:

바꾸기 전:
```csharp
            StringAssert.Contains("2개", line);
            Assert.AreEqual("서버: 연결됨\n" + line, StatusLightLabels.ServerDetail(ServerLink.Connected, false, "", hotkeyLine: line));
```
바꾼 뒤:
```csharp
            StringAssert.Contains("2개", line);
            StringAssert.Contains("설정 '일반' 탭", line, "바꾸는 곳은 일반 탭(옛 기타 탭 — 캐릭터 앱 C4c)");
            Assert.AreEqual("서버: 연결됨\n" + line, StatusLightLabels.ServerDetail(ServerLink.Connected, false, "", hotkeyLine: line));
```

순수 모델 글 내보내기에 C4c 글(일반 탭 안내 둘·간격 글, 잠금 글, 그래픽카드 카드 글)을 더한다:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «// 접속 코드 안내, 대화 실패·새 대화·대화 기록 창 이름 폴백·캡처»:

바꾸기 전:
```csharp
// 접속 코드 안내, 대화 실패·새 대화·대화 기록 창 이름 폴백·캡처·단축키 안내, 설정 창 폴백 안내·숨긴 값 알림 이름·캐릭터 탭 안내 줄·소리·마이크 탭 문구(C4b). 이 테스트는 모으기만 한다(검사는 파이썬 검사기 —
```
바꾼 뒤:
```csharp
// 접속 코드 안내, 대화 실패·새 대화·대화 기록 창 이름 폴백·캡처·단축키 안내, 설정 창 폴백 안내·숨긴 값 알림 이름·캐릭터 탭 안내 줄·소리·마이크 탭 문구(C4b)·
// 일반 탭 안내 줄·잠금 탭과 잠금 화면·서버 그래픽카드 카드(C4c). 이 테스트는 모으기만 한다(검사는 파이썬 검사기 —
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «Add("settings", SoundMicText.Verdict(0.2»:

바꾸기 전:
```csharp
            Add("settings", SoundMicText.Verdict(0.2f, false));
            Add("settings", SoundMicText.VoiceDetectionFilePresent);

            // ── 업데이트 창(시작 화면)·업데이트 탭 ──
```
바꾼 뒤:
```csharp
            Add("settings", SoundMicText.Verdict(0.2f, false));
            Add("settings", SoundMicText.VoiceDetectionFilePresent);
            // ── 일반 탭 안내 줄·잠금 탭·잠금 화면(스펙 §3-6·§3-7, 캐릭터 앱 C4c) ──
            Add("settings", Loc.T(GeneralTabModel.RealTalkIntro));
            Add("settings", Loc.T(GeneralTabModel.EmotionHint));
            Add("settings", GeneralTabModel.IntervalLabel(10f));
            Add("settings", LockText.Locked);
            Add("settings", LockText.LockedAfterRestart);
            Add("settings", LockText.EmptyField);
            Add("settings", LockText.WrongPassword);
            Add("settings", LockText.Mismatch);
            Add("settings", LockText.Changed);
            Add("settings", LockText.RecoveryNotice);
            Add("settings", LockText.DefaultPasswordHint(LockPasswordHasher.DefaultPassword));
            // 서버 그래픽카드 카드(고급 — 기본 화면 금지어 검사의 대상은 아니지만 함께 모아 둔다)
            Add("settings", GpuCardFormat.Title(0, ""));
            Add("settings", GpuCardFormat.Usage(45830, 48565, 37));
            Add("settings", GpuCardFormat.Roles(new[] { "LLM", "TTS", "감정분석", "ASR" }));
            Add("settings", GpuCardFormat.AutoNote(new[] { "TTS" }));
            Add("settings", Loc.T(GpuCardFormat.WaitingForServer));

            // ── 업데이트 창(시작 화면)·업데이트 탭 ──
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Server.Protocol.Tests.AccessTokenTests|OpenMascotAI.Layout.Tests.GpuCardFormatTests|OpenMascotAI.Layout.Tests.CaptureHotkeyRulesTests|OpenMascotAI.Layout.Tests.StatusLightLabelsTests|OpenMascotAI.Settings.Tests.GeneralTabModelTests|OpenMascotAI.Settings.Tests.LockTextTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c4cd_t1_red.xml", "-logFile", "$Proj\Logs\c4cd_t1_red.log")
Show-CompileErrors "$Proj\Logs\c4cd_t1_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0103`(`'GeneralTabModel' 이름이 현재 컨텍스트에 없습니다.` 꼴 — `'LockText'`), `CS0117`(`'GpuCardFormat'에는 'RoleName'에 대한 정의가 포함되어 있지 않습니다.`). 컴파일러가 첫 오류 묶음(어셈블리 하나)에서 멈추면 다른 이름은 나오지 않을 수 있다 — 위 이름 가운데 하나 이상이 나오고 다른 까닭의 오류가 없으면 된다. (로그에는 같은 오류가 두 벌 — 앞 벌은 글자가 깨진다. 글만 바뀐 테스트 — 접속 코드 안내·단축키 안내·그래픽카드 제목 — 는 컴파일이 되면 값이 달라 실패하는 쪽이다 — 여기서는 컴파일 실패에 가려진다.)

- [ ] **Step 3: 구현**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/GeneralTabModel.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Settings/GeneralTabModel.cs
// 설정 창 '일반' 탭의 순수 쪽(스펙 2026-10-16 character-app-ui §3-6, 캐릭터 앱 C4c) — 런타임이 붙이는 안내 줄 둘(리얼톡 카드 첫 설명·'내 감정' 카드 안내),
// 리얼톡 '화면 읽는 해상도' 드롭다운의 자리 ↔ 저장값(선택지 글은 씬에 굽는 쉬운 말 낮음·보통·높음·최고 — 저장값은 옛 영어 이름 Low·Medium·High·Ultra 그대로,
// Windows/Watchers/DesktopObserver가 그 이름을 UISettingEnums.RealtimePixelEnums로 읽는다), '화면 보는 간격' 값 글("10초" — 옛 "10.0s").
// 쓰는 곳: GUI/SettingsUi/GeneralTabLines(안내 줄 둘)·GUI/SettingsUi/SettingsBindingInstaller(해상도 드롭다운·간격 값 글).
// EN: Pure side of the General tab — the two runtime hint lines, the RealTalk capture-resolution option index ↔ stored value mapping
//     (labels are baked in plain words, stored values keep the old English names) and the interval label.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Settings
{
    /// <summary>'일반' 탭 문구와 리얼톡 세부 칸의 값 규칙(순수 — EditMode GeneralTabModelTests).</summary>
    public static class GeneralTabModel
    {
        /// <summary>리얼톡 카드 머리 아래 첫 설명(공통 §5-2 — 처음 나오는 고유 기능 이름에 한 줄 설명, 켜고 끄는 곳은 트레이 메뉴).</summary>
        public const string RealTalkIntro = "화면을 보고 먼저 말을 걸어요. 켜고 끄기는 트레이 메뉴 '리얼톡'에서 해요.";   // loc-key
        /// <summary>'내 감정' 카드(고급)의 안내 — 실제 동작 그대로(서버는 감정을 읽지 않고 늘 '보통'으로 보낸다, 스펙 §15).</summary>
        public const string EmotionHint = "켜면 대화 모델에 내 감정 상태를 함께 보내요. 지금은 감정을 읽지 않고 늘 '보통'으로 보내요.";   // loc-key

        /// <summary>'화면 읽는 해상도' 저장값(desktop.realTalkPixel) — 드롭다운 자리 순서. UISettingEnums.RealtimePixelEnums 이름과 같다.</summary>
        public static readonly string[] PixelValues = { "Low", "Medium", "High", "Ultra" };
        /// <summary>모르는 저장값일 때의 자리 — "High"(AppSettings 기본값, 정규화가 Low·Medium을 High로 올린다).</summary>
        public const int DefaultPixelIndex = 2;

        /// <summary>저장값 → 드롭다운 자리(대소문자 무시). 모르는 값·null이면 DefaultPixelIndex.</summary>
        public static int PixelIndexOf(string value)
        {
            for (int i = 0; i < PixelValues.Length; i++)
                if (string.Equals(PixelValues[i], value, StringComparison.OrdinalIgnoreCase)) return i;
            return DefaultPixelIndex;
        }

        /// <summary>드롭다운 자리 → 저장값. 범위 밖이면 기본값("High").</summary>
        public static string PixelValueAt(int index)
            => index >= 0 && index < PixelValues.Length ? PixelValues[index] : PixelValues[DefaultPixelIndex];

        /// <summary>'화면 보는 간격' 값 글 — 초를 반올림한 정수 + 단위("10초", 영어 "10 sec"). 옛 "10.0s"(스펙 §5-1 — 숫자에는 단위).</summary>
        public static string IntervalLabel(float seconds)
            => Loc.F("{0}초", (int)Math.Round(seconds, MidpointRounding.AwayFromZero));
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/GeneralTabModel.cs.meta`

```text
fileFormatVersion: 2
guid: aa0f8fbc58234e37bbab154b577adc9d
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/LockText.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Settings/LockText.cs
// 잠금 탭·잠금 화면 문구(순수, 스펙 2026-10-16 character-app-ui §3-7·§5-2, 캐릭터 앱 C4c) — 해요체. 비밀번호 바꾸기 결과(빈 칸·맞지 않음·두 칸이 다름·바꿨음),
// 잠금 화면 첫 글(잠겨 있음·잠긴 채로 다시 시작), '비밀번호를 잊었나요?' 되돌리기 안내, 잠금 확인 카드의 기본 비밀번호 안내. 기본 비밀번호가 화면에 보이는
// 문제와 '비밀번호를 잊었나요?'로 잠금이 풀리는 문제는 2단계(공통 §9 잠금 보안)라 문구만 다듬는다 — 동작은 그대로다.
// 쓰는 곳: GUI/Lock/LockController(·Recovery)·GUI/Bootstrap/UiRuntimeBootstrap.Tabs(기본 비밀번호 안내).
// EN: Lock tab / lock screen copy in the polite '-yo' style — password-change results, lock-screen prompts, the recovery notice and
//     the default-password hint. Lock security itself is phase 2; only the wording changes here.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Settings
{
    /// <summary>잠금 탭·잠금 화면 문구 — 번역된 글을 돌려준다(EditMode LockTextTests).</summary>
    public static class LockText
    {
        /// <summary>잠금 화면 — 잠금을 켰을 때(옛 "시스템이 잠겨있습니다.").</summary>
        public static string Locked => Loc.T("잠겨 있어요.\n비밀번호를 넣어 주세요.");
        /// <summary>잠금 화면 — 잠긴 채로 앱이 다시 켜졌을 때(옛 "잠긴 상태로 강제 재시작 되었습니다").</summary>
        public static string LockedAfterRestart => Loc.T("잠긴 채로 다시 시작했어요.\n비밀번호를 넣어 주세요.");
        /// <summary>비밀번호 바꾸기 — 빈 칸이 있을 때(옛 "입력칸은 비어있으면 안됩니다.").</summary>
        public static string EmptyField => Loc.T("빈 칸이 있어요.");
        /// <summary>비밀번호가 맞지 않을 때 — 잠금 화면과 비밀번호 바꾸기가 같이 쓴다(옛 "비밀번호가 틀렸습니다.").</summary>
        public static string WrongPassword => Loc.T("비밀번호가 맞지 않아요.");
        /// <summary>비밀번호 바꾸기 — 새 비밀번호 두 칸이 다를 때(옛 "확인용 비밀번호가 일치하지 않습니다.").</summary>
        public static string Mismatch => Loc.T("새 비밀번호 두 칸이 서로 달라요.");
        /// <summary>비밀번호 바꾸기 — 바꿨을 때(옛 "비밀번호를 변경했습니다.").</summary>
        public static string Changed => Loc.T("비밀번호를 바꿨어요.");
        /// <summary>잠금 화면 '비밀번호를 잊었나요?' 되돌리기 안내(옛 "…잠금이 풀립니다.\n…남습니다.").</summary>
        public static string RecoveryNotice => Loc.T("설정을 처음 상태로 되돌리면 잠금이 풀려요.\n대화 기록과 기억은 서버에 그대로 남아요.");

        /// <summary>잠금 확인 카드의 기본 비밀번호 안내(옛 "…{0}입니다.") — password는 LockPasswordHasher.DefaultPassword("3545" — 끝소리가 모음이라 '예요').</summary>
        public static string DefaultPasswordHint(string password) => Loc.F("비밀번호를 바꾼 적이 없다면 {0}예요.", password);
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/LockText.cs.meta`

```text
fileFormatVersion: 2
guid: fab0ce71c2e5400e8fcad7bdacc126f9
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/AccessToken.cs` — `DefaultHint` 근처:

바꾸기 전:
```csharp
        /// <summary>서버 탭 접속 토큰 행 아래의 기본 안내.</summary>
        public static string DefaultHint => Loc.T("다른 컴퓨터의 서버에 접속할 때만 넣어요. 관리 패널에서 만든 토큰을 붙여 넣으세요.");

        /// <summary>형식이 맞지 않을 때의 안내 — 서버 규칙을 그대로 알려 준다.</summary>
        public static string FormatHint => Loc.F("접속 토큰은 {0}~{1}자의 영문·숫자와 . _ ~ - 만 쓸 수 있어요", MinChars, MaxChars);
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 서버 연결 탭 '접속 코드' 행 아래의 기본 안내(스펙 2026-10-16 character-app-ui §3-5 — 옛 '접속 토큰', 캐릭터 앱 C4c). 관리 패널 화면 이름 '기기 연결'은
        /// Intro/Model/PanelScreens.Devices와 같은 말(이 어셈블리는 Intro를 참조하지 않아 글로 둔다). 씬에 구운 같은 줄의 글(Settings/SettingsLayoutSpec.AccessCodeHint)과
        /// 같은 글이다 — EditMode UiText/SceneTextSourcesTests가 견준다.
        /// </summary>
        public static string DefaultHint => Loc.T("다른 컴퓨터의 서버에 붙을 때만 넣어요. 서버 PC 관리 패널 '기기 연결'에서 만든 코드를 붙여 넣으세요.");

        /// <summary>형식이 맞지 않을 때의 안내 — 서버 규칙을 그대로 알려 준다.</summary>
        public static string FormatHint => Loc.F("접속 코드는 {0}~{1}자의 영문·숫자와 . _ ~ - 만 쓸 수 있어요", MinChars, MaxChars);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/GpuCardFormat.cs` — «// EN: Pure string formatting for the se»:

바꾸기 전:
```csharp
// EN: Pure string formatting for the server GPU card (title, VRAM usage, role tags, auto-pick note).
//     Fed from the server's gpu_report payload by GpuVramItemUI; EditMode-tested.
// ──────────────────────────────────────────────────────────────────────────────
using System;
```
바꾼 뒤:
```csharp
// 화면 말은 용어 사전대로(스펙 2026-10-16 character-app-ui §3-5, 캐릭터 앱 C4c — 고급 카드): 그래픽카드(옛 GPU)·사용률(옛 부하)·용도는 서버가 보내는 태그
// (LLM·TTS·감정분석·ASR)를 쉬운 이름(대화 모델·목소리·감정 분석·음성 인식)으로 바꿔 보인다 — 서버 값은 그대로다.
// EN: Pure string formatting for the server GPU card (title, VRAM usage, role tags, auto-pick note).
//     Fed from the server's gpu_report payload by GpuVramItemUI; EditMode-tested. Server role tags are shown under their glossary names.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/GpuCardFormat.cs` — `WaitingForServer` 근처:

바꾸기 전:
```csharp
        /// <summary>서버 연결 전 카드 자리표시 문구.</summary>
        public const string WaitingForServer = "서버 연결 후 표시됩니다";   // loc-key
        // 항목 구분자(가운뎃점)
        const string Sep = " · ";

        /// <summary>"GPU 0 · 이름" — 이름이 없으면 "GPU 0".</summary>
        public static string Title(int id, string name)
            => string.IsNullOrEmpty(name) ? "GPU " + id : "GPU " + id + Sep + name;

        /// <summary>"44.8 / 47.4 GB · 부하 37%". used&lt;0 → "?", total&lt;=0 → "?", load&lt;0 → 부하 생략. GB는 1024 기준 소수 1자리.</summary>
        public static string Usage(int usedMb, int totalMb, int loadPct)
        {
            string used = usedMb < 0 ? "?" : Gb(usedMb);
            string total = totalMb <= 0 ? "?" : Gb(totalMb);
            string s = used + " / " + total + " GB";
            return loadPct < 0 ? s : s + Sep + Loc.F("부하 {0}%", loadPct);
        }

        /// <summary>용도 태그 목록을 " · "로 잇는다(각 태그 번역). 비면 NoRoles.</summary>
        public static string Roles(string[] roles)
            => roles == null || roles.Length == 0 ? Loc.T(NoRoles) : string.Join(Sep, Array.ConvertAll(roles, r => Loc.T(r)));

        /// <summary>서버가 기본 GPU로 자동 선택한 용도가 있으면 "자동 선택(기본 GPU): …", 없으면 "".</summary>
        public static string AutoNote(string[] autoRoles)
            => autoRoles == null || autoRoles.Length == 0 ? "" : Loc.F("자동 선택(기본 GPU): {0}", string.Join(Sep, Array.ConvertAll(autoRoles, r => Loc.T(r))));
```
바꾼 뒤:
```csharp
        /// <summary>서버 연결 전 카드 자리표시 문구(해요체 — 캐릭터 앱 C4c). 씬에 구운 같은 자리의 글(Settings/SettingsLayoutSpec.GpuWaitingText)과 같은 글이다.</summary>
        public const string WaitingForServer = "서버에 연결되면 보여요";   // loc-key
        // 항목 구분자(가운뎃점)
        const string Sep = " · ";
        /// <summary>서버가 보내는 감정 분석 태그(서버 Core/hardware/gpu_roles.py ROLE_EMOTION — 값이 한국어다).</summary>
        const string ServerEmotionTag = "감정분석";   // loc-ignore — 서버가 보내는 값(비교용 원문)

        /// <summary>서버 용도 태그 → 화면 이름(용어 사전). 표에 없는 태그는 그대로 보인다.</summary>
        static readonly Dictionary<string, string> RoleNames = new Dictionary<string, string>
        {
            ["LLM"] = "대화 모델",            // loc-key
            ["TTS"] = "목소리",               // loc-key
            [ServerEmotionTag] = "감정 분석",  // loc-key
            ["ASR"] = "음성 인식",            // loc-key
        };

        /// <summary>"그래픽카드 0 · 이름" — 이름이 없으면 "그래픽카드 0"(용어 사전 — 옛 "GPU 0"). 이름(장치 이름)은 번역하지 않는다.</summary>
        public static string Title(int id, string name)
            => string.IsNullOrEmpty(name) ? Loc.F("그래픽카드 {0}", id) : Loc.F("그래픽카드 {0}", id) + Sep + name;

        /// <summary>"44.8 / 47.4 GB · 사용률 37%". used&lt;0 → "?", total&lt;=0 → "?", load&lt;0 → 사용률 생략. GB는 1024 기준 소수 1자리.</summary>
        public static string Usage(int usedMb, int totalMb, int loadPct)
        {
            string used = usedMb < 0 ? "?" : Gb(usedMb);
            string total = totalMb <= 0 ? "?" : Gb(totalMb);
            string s = used + " / " + total + " GB";
            return loadPct < 0 ? s : s + Sep + Loc.F("사용률 {0}%", loadPct);
        }

        /// <summary>서버 용도 태그 하나의 화면 이름(번역 전 원문) — LLM → 대화 모델, TTS → 목소리, 감정분석 → 감정 분석, ASR → 음성 인식. 모르는 태그는 그대로(null은 "").</summary>
        public static string RoleName(string role)
            => role != null && RoleNames.TryGetValue(role, out var name) ? name : (role ?? "");

        /// <summary>용도 태그 목록을 화면 이름으로 바꿔 " · "로 잇는다(각 이름 번역). 비면 NoRoles.</summary>
        public static string Roles(string[] roles)
            => roles == null || roles.Length == 0 ? Loc.T(NoRoles) : string.Join(Sep, Array.ConvertAll(roles, r => Loc.T(RoleName(r))));

        /// <summary>서버가 기본 그래픽카드로 자동으로 고른 용도가 있으면 "자동으로 고른 그래픽카드: …"(용도는 화면 이름), 없으면 "".</summary>
        public static string AutoNote(string[] autoRoles)
            => autoRoles == null || autoRoles.Length == 0 ? "" : Loc.F("자동으로 고른 그래픽카드: {0}", string.Join(Sep, Array.ConvertAll(autoRoles, r => Loc.T(RoleName(r)))));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/CaptureHotkeyRules.cs` — «/// 이미 등록된 조합(1409)만 "윈도우나 다른 프로그램이 쓰고 있»:

바꾸기 전:
```csharp
        /// 이미 등록된 조합(1409)만 "윈도우나 다른 프로그램이 쓰고 있어"라고 하고, 다른 코드는 코드를 적은 일반 문장으로 쓴다(둘 다 있으면 두 줄, 같은 코드는 한 번).
        /// 전역 핫키를 고를 수 있게 되면서(보고서 F8/C9) 캡처 키 둘만이 아니라 다섯 동작 모두가 대상이다.
```
바꾼 뒤:
```csharp
        /// 이미 등록된 조합(1409)만 "Windows나 다른 프로그램이 쓰고 있어"라고 하고, 다른 코드는 코드를 적은 일반 문장으로 쓴다(둘 다 있으면 두 줄, 같은 코드는 한 번).
        /// 전역 핫키를 고를 수 있게 되면서(보고서 F8/C9) 캡처 키 둘만이 아니라 다섯 동작 모두가 대상이다. 바꾸는 곳은 설정 '일반' 탭(옛 기타 탭 — 캐릭터 앱 C4c, 스펙 2026-10-16 §5-2).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/CaptureHotkeyRules.cs` — «: Loc.F("윈도우나 다른 프로그램이 {0} 키를 쓰고 있어 단축키로»:

바꾸기 전:
```csharp
                : Loc.F("윈도우나 다른 프로그램이 {0} 키를 쓰고 있어 단축키로 등록하지 못했어요 — 설정의 기타 탭 '단축키'에서 바꿀 수 있어요", string.Join(", ", inUse));
            string otherText = other.Count == 0 ? null
                : Loc.F("{0} 키를 단축키로 등록하지 못했어요 (오류 {1}) — 설정의 기타 탭 '단축키'에서 바꿀 수 있어요", string.Join(", ", other), string.Join(", ", codes));
```
바꾼 뒤:
```csharp
                : Loc.F("Windows나 다른 프로그램이 {0} 키를 쓰고 있어 단축키로 등록하지 못했어요 — 설정 '일반' 탭의 '단축키'에서 바꿀 수 있어요", string.Join(", ", inUse));
            string otherText = other.Count == 0 ? null
                : Loc.F("{0} 키를 단축키로 등록하지 못했어요 (오류 {1}) — 설정 '일반' 탭의 '단축키'에서 바꿀 수 있어요", string.Join(", ", other), string.Join(", ", codes));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/StatusLightLabels.cs` — `HotkeyFailLine` 근처:

바꾸기 전:
```csharp
        /// <summary>단축키 등록 실패 줄(보고서 F8/C9) — 등록하지 못한 전역 핫키 개수. 0이면 "".</summary>
        public static string HotkeyFailLine(int failedCount)
            => failedCount > 0 ? Loc.F("단축키 {0}개를 등록하지 못했어요(기타 탭에서 바꿀 수 있어요)", failedCount) : "";
```
바꾼 뒤:
```csharp
        /// <summary>단축키 등록 실패 줄(보고서 F8/C9) — 등록하지 못한 전역 핫키 개수. 0이면 "". 바꾸는 곳은 설정 '일반' 탭(옛 기타 탭 — 캐릭터 앱 C4c).</summary>
        public static string HotkeyFailLine(int failedCount)
            => failedCount > 0 ? Loc.F("단축키 {0}개를 등록하지 못했어요(설정 '일반' 탭에서 바꿀 수 있어요)", failedCount) : "";
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Server.Protocol.Tests.AccessTokenTests|OpenMascotAI.Layout.Tests.GpuCardFormatTests|OpenMascotAI.Layout.Tests.CaptureHotkeyRulesTests|OpenMascotAI.Layout.Tests.StatusLightLabelsTests|OpenMascotAI.Settings.Tests.GeneralTabModelTests|OpenMascotAI.Settings.Tests.LockTextTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c4cd_t1.xml", "-logFile", "$Proj\Logs\c4cd_t1.log")
Read-TestRun "$Proj\Logs\c4cd_t1.xml"
Show-CompileErrors "$Proj\Logs\c4cd_t1.log"
```

Expected: `total=73 passed=73 failed=0`(AccessToken 28 + GpuCardFormat 14 + CaptureHotkeyRules 9 + StatusLightLabels 14 + GeneralTabModel 4 + LockText 3 + PureUiTextDump 1), `error CS` 없음.

- [ ] **Step 5: 번역 표 — `sync` 한 번, 채움 하나**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +24 −6 → 1021개`, `web: +0 −0 → 1702개`(전체 수는 시작 때 표 크기에 따라 다르다 — 더하고 지운 수가 맞으면 된다). 지운 것은 옛 글 여섯 — 단축키 안내 셋('기타 탭'·'윈도우'가 든 "{0} 키를 단축키로 등록하지 못했어요 (오류 {1}) — 설정의 기타 탭 …"·"윈도우나 다른 프로그램이 …"·"단축키 {0}개를 등록하지 못했어요(기타 탭에서 …)"), "부하 {0}%", "자동 선택(기본 GPU): {0}", "접속 토큰은 {0}~{1}자의 …"; 더한 것은 아래 채움의 항목이다(`GeneralTabModel`·`LockText`의 새 글 — 런타임은 Task 4에서 부르지만 키는 `Loc.T`/`Loc.F`·`// loc-key`가 있는 지금 들어간다). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c4cd_t1_client.json`

```json
{
 "Windows나 다른 프로그램이 {0} 키를 쓰고 있어 단축키로 등록하지 못했어요 — 설정 '일반' 탭의 '단축키'에서 바꿀 수 있어요": "Windows or another app is using {0}, so it could not be registered as a shortcut - change it under Settings, General tab, 'Shortcuts'",
 "{0} 키를 단축키로 등록하지 못했어요 (오류 {1}) — 설정 '일반' 탭의 '단축키'에서 바꿀 수 있어요": "Could not register {0} as a shortcut (error {1}) - change it under Settings, General tab, 'Shortcuts'",
 "{0}초": "{0} sec",
 "감정 분석": "Emotion analysis",
 "그래픽카드 {0}": "Graphics card {0}",
 "다른 컴퓨터의 서버에 붙을 때만 넣어요. 서버 PC 관리 패널 '기기 연결'에서 만든 코드를 붙여 넣으세요.": "Only needed for a server on another computer. Paste the code made in 'Devices' on the server PC's control panel.",
 "단축키 {0}개를 등록하지 못했어요(설정 '일반' 탭에서 바꿀 수 있어요)": "{0} shortcut(s) could not be registered (change them on the General tab in Settings)",
 "대화 모델": "Chat model",
 "목소리": "Voice",
 "비밀번호가 맞지 않아요.": "Wrong password.",
 "비밀번호를 바꾼 적이 없다면 {0}예요.": "If you haven't changed it, the password is {0}.",
 "비밀번호를 바꿨어요.": "Password changed.",
 "빈 칸이 있어요.": "A field is empty.",
 "사용률 {0}%": "Usage {0}%",
 "새 비밀번호 두 칸이 서로 달라요.": "The two new passwords don't match.",
 "서버에 연결되면 보여요": "Shown once connected to the server",
 "설정을 처음 상태로 되돌리면 잠금이 풀려요.\n대화 기록과 기억은 서버에 그대로 남아요.": "Resetting settings removes the lock.\nChat history and memories stay on the server.",
 "음성 인식": "Speech recognition",
 "자동으로 고른 그래픽카드: {0}": "Picked automatically: {0}",
 "잠겨 있어요.\n비밀번호를 넣어 주세요.": "Locked.\nEnter your password.",
 "잠긴 채로 다시 시작했어요.\n비밀번호를 넣어 주세요.": "Restarted while locked.\nEnter your password.",
 "접속 코드는 {0}~{1}자의 영문·숫자와 . _ ~ - 만 쓸 수 있어요": "An access code is {0}-{1} characters of letters, digits and . _ ~ - only",
 "켜면 대화 모델에 내 감정 상태를 함께 보내요. 지금은 감정을 읽지 않고 늘 '보통'으로 보내요.": "When on, your emotional state is sent to the chat model too. For now it doesn't read emotions and always sends 'Normal'.",
 "화면을 보고 먼저 말을 걸어요. 켜고 끄기는 트레이 메뉴 '리얼톡'에서 해요.": "Looks at your screen and starts talking first. Turn it on or off with 'RealTalk' in the tray menu."
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c4cd_t1_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `client: 24개 채움`, `[]`, `OK`.

- [ ] **Step 6: 정적 게이트 기준치 줄이기**

옛 글이 사라져 기준치 8건이 고쳐졌다(금지어 'GPU' 한국어·영어 2 — "자동 선택(기본 GPU): {0}", 접속 토큰 형식 안내 셋 — 금지어 '토큰' 한국어·영어와 옛 이름 '접속 토큰', 옛 이름 '기타 탭' 셋 — 단축키 안내):

```powershell
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
```

Expected: 첫 실행 종료 코드 1 — `고쳐짐(기준치에서 지운다 — --prune): …` 8줄, `위반 121건 · 기준치 124건 · 예외 5건 · 새 위반 0 · 고쳐짐 8`; `--prune` → `기준치 −8 · 예외 −0 → 기준치 116건`; 다시 → `위반 121건 · 기준치 116건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`. 새 위반이 나오면 멈추고 그 문구(또는 채움의 영어)를 고친다.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/GeneralTabModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/GeneralTabModel.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/LockText.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/LockText.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/AccessToken.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/GpuCardFormat.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/CaptureHotkeyRules.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/StatusLightLabels.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/GeneralTabModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/GeneralTabModelTests.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Settings/LockTextTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/LockTextTests.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Server/AccessTokenTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/GpuCardFormatTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/CaptureHotkeyRulesTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/StatusLightLabelsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 서버 연결·일반·잠금 탭 순수 쪽 — 일반 탭 글·값(Settings/GeneralTabModel — 리얼톡 첫 설명·'내 감정' 안내·화면 읽는 해상도의 자리와 저장값·간격 글 '10초'), 잠금 글(Settings/LockText — 잠금 화면·비밀번호 바꾸기 결과·복구 안내·기본 비밀번호 안내 해요체), 접속 코드 안내(관리 패널 '기기 연결'), 그래픽카드 카드 글(제목·사용률·역할 이름 쉬운 말), 단축키 안내의 '일반' 탭, 순수 글 내보내기, 번역 표 sync, 정적 게이트 기준치 124 → 116 — 스펙 2026-10-16 character-app-ui §3-5·§3-6·§3-7·§5, 캐릭터 앱 C4c

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---

### Task 2: C4d 순수 쪽 — 업데이트 탭 판정·글, 업데이트 창 글, 접히는 줄 머리, 개발자 도구 글, `-guidebuiltin`, 트레이 '도움말'·'정보', 정보 탭 글(`AboutText`)

① 업데이트 탭(`Intro/Model/UpdateTabModel` — 스펙 §3-8·§5-1): 확인 실패는 쉬운 말 둘 — 응답 404이거나 최신 릴리스에 이 앱의 zip이 없으면 "아직 올라온 새 버전이 없어요"(관리 패널 업데이트 탭 U11과 같은 규칙), 그 밖은 "새 버전 정보를 가져오지 못했어요. 인터넷 연결을 확인해 주세요." — 원문(응답 코드·오류 글·알 수 없는 버전 꼴)은 새 `UpdateTabView.Detail`로만('▸ 자세히' — Task 5), 결과 글 "최신 버전이에요"·"새 버전이 있어요: v1.2.6"(조사 없는 꼴 — 버전 숫자에 따라 조사가 갈리지 않게), 카드 맨 아래 안내 `ServerNote` "서버도 같은 버전으로 맞춰 주세요(서버 PC 관리 패널의 '업데이트' 탭)."(C3의 `PanelScreens.Updates`). `Evaluate(current, tag, error, noRelease)`의 넷째 인자가 '아직 없음'이다. ② `ReleaseFeed.TryParse`의 새 겹 — 실패 까닭이 '이 앱의 zip이 없다'일 때만 `noClientZip = true`(서버 zip만 올라온 릴리스 — 옛 두 겹은 그대로 그것을 부른다). ③ 업데이트 창·[바뀐 점 보기 ↗](`UpdateFlowModel` — 옛 '변경 내용 보기', 관리 패널 업데이트 탭과 같은 이름)·진행 글 해요체("업데이트 받는 중"·"받은 파일을 확인하는 중이에요…"·"업데이트 파일을 준비하는 중이에요…"·"업데이트하려고 다시 시작할게요…"·"{0} 버전을 받는 중이에요…", 묻는 글 "새 버전이 있어요: {0} (지금 {1})", 확인할 수 없는 파일 "이 업데이트 파일이 온전한지 확인할 방법이 없어요. 그래도 설치할까요?" — 옛 '무결성'). ④ `Layout/DetailToggleModel.FoldHeader(expanded, smallGlyphs, label)` — '▸ 자세히' 머리를 만드는 규칙을 이름을 받는 꼴로 열어 정보 탭의 '▸ 사용한 라이브러리'가 같은 표시(▸/▾, 글꼴에 없으면 ▶/▼)를 쓴다. ⑤ 개발자 도구(`Diagnostics/DebugTabModel`): 빈 기록 글 "(기록 없음)"(옛 '(로그 없음)' — 카드 이름 '앱 기록'), 맨 위 경고 글(공통 §4-1 — "문제를 알릴 때 쓰는 화면이에요. 아래 기록에는 대화 내용이 들어 있을 수 있으니 공유하기 전에 확인해 주세요."). ⑥ 검사 인자 `-guidebuiltin`(`Settings/UiDebugArgs.GuideBuiltIn` — 값 없는 스위치, 대소문자 무시): 도움말 탭이 원격 문서·캐시를 건너뛰고 내장 요약본을 바로 그린다(무인 글 쏟기·캡처용 — Task 5가 붙인다). ⑦ 트레이·우클릭 메뉴(`Layout/TrayMenuModel`)의 '가이드'·'About me'(영어 고정 — 번역도 거치지 않았다) → '도움말'·'정보'(탭과 같은 이름 — 스펙 §3-8; 나머지 트레이 이름은 C7). ⑧ 새 `Layout/AboutText`(정보 탭 글 — 관리 패널 정보 탭과 같은 모양): 이름과 버전 "OpenMascotAI v1.2.3", 소개 한 줄, 링크 줄(사용설명서(언어별 주소 — `GuideSource.SiteUrlFor`)·GitHub·새 버전 받기·문의 — TMP link 태그 넷, 화면 글 검사는 태그를 걷은 글을 본다; 개인 연락처는 '문의' 링크 주소로만 — 관리 패널 '문의'와 같은 곳), 접히는 줄 이름 '사용한 라이브러리'. 화면에 붙이는 것은 Task 5(업데이트·도움말)·Task 6(정보·개발자 도구).

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/AboutText.cs` (+ `.meta`)
- Modify: `…/Intro/Model/UpdateTabModel.cs`, `…/Intro/Model/UpdateFlowModel.cs`, `…/Intro/Model/ReleaseFeed.cs`, `…/Layout/DetailToggleModel.cs`, `…/Diagnostics/DebugTabModel.cs`, `…/Settings/UiDebugArgs.cs`, `…/Layout/TrayMenuModel.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/AboutTextTests.cs` (+ `.meta`), `…/Intro/UpdateTabModelTests.cs`, `…/Intro/UpdateFlowModelTests.cs`, `…/Intro/ReleaseFeedTests.cs`, `…/Layout/DetailToggleModelTests.cs`, `…/Layout/TrayMenuModelTests.cs`, `…/Diagnostics/DebugTabModelTests.cs`, `…/Settings/UiDebugArgsTests.cs`, `…/UiText/PureUiTextDumpTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/AboutTextTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Layout/AboutTextTests.cs
// 정보 탭 런타임 글(Layout/AboutText — 캐릭터 앱 C4d, 스펙 2026-10-16 character-app-ui §3-8·§14-16): 이름과 버전, 링크 넷의 차례·주소(사용설명서는 언어별),
// 보이는 글(태그를 걷은 글)에 금지어·주소가 없다(개인 연락처는 '문의' 링크 안에만), 소개 한 줄은 해요체.
// EN: About tab runtime copy — title, the four links (manual URL per language), the visible text and the intro line.
// ──────────────────────────────────────────────────────────────────────────────
using System.Text.RegularExpressions;
using NUnit.Framework;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout.Tests
{
    public class AboutTextTests
    {
        [TearDown]
        public void TearDown() => Loc.ResetForTests();

        /// <summary>TMP가 그리는 글 — 태그를 걷는다(화면 글 검사도 GetParsedText로 태그 없는 글을 본다).</summary>
        static string Visible(string rich) => Regex.Replace(rich, "<[^>]+>", "");

        [Test]
        public void Title_AppNameAndVersion()
        {
            Assert.That(AboutText.Title("v1.2.3"), Is.EqualTo("OpenMascotAI v1.2.3"));
            Assert.That(AboutText.Title(""), Is.EqualTo("OpenMascotAI"));
            Assert.That(AboutText.Title(null), Is.EqualTo("OpenMascotAI"));
        }

        [Test]
        public void LinksLine_FourLinksInThePanelOrder()
        {
            var line = AboutText.LinksLine("ko");
            Assert.That(Visible(line), Is.EqualTo("사용설명서    ·    GitHub    ·    새 버전 받기    ·    문의"));
            var urls = Regex.Matches(line, "<link=\"([^\"]+)\">");
            Assert.That(urls.Count, Is.EqualTo(4));
            Assert.That(urls[0].Groups[1].Value, Is.EqualTo(GuideSource.SiteUrlFor("ko")));
            Assert.That(urls[1].Groups[1].Value, Is.EqualTo("https://github.com/MelissaJSM/OpenMascotAI"));
            Assert.That(urls[2].Groups[1].Value, Is.EqualTo("https://github.com/MelissaJSM/OpenMascotAI/releases"));
            Assert.That(urls[3].Groups[1].Value, Does.StartWith("mailto:"), "개인 연락처는 '문의' 링크 안에만");
            StringAssert.DoesNotContain("@", Visible(line), "보이는 글에 주소가 없다");
        }

        [Test]
        public void LinksLine_ManualFollowsTheLanguage()
        {
            var en = AboutText.LinksLine("en");
            StringAssert.Contains("<link=\"" + GuideSource.SiteUrlFor("en") + "\">", en);
            Assert.That(GuideSource.SiteUrlFor("en"), Does.EndWith("/en"));
        }

        [Test]
        public void LinksLine_LabelsAreTranslated()
        {
            const string table = "{\"entries\":[{\"ko\":\"사용설명서\",\"en\":\"Manual\",\"ctx\":\"\"},{\"ko\":\"새 버전 받기\",\"en\":\"Get the new version\",\"ctx\":\"\"},"
                                 + "{\"ko\":\"문의\",\"en\":\"Contact\",\"ctx\":\"\"}]}";
            Assert.That(Loc.Init("en", table), Is.True);
            Assert.That(Visible(AboutText.LinksLine("en")), Is.EqualTo("Manual    ·    GitHub    ·    Get the new version    ·    Contact"));
        }

        [Test]
        public void Intro_IsOneHaeyoLine_WithoutTechWords()
        {
            Assert.That(AboutText.Intro, Is.EqualTo("바탕화면 위에서 캐릭터와 이야기하는 캐릭터 앱이에요. 성격·목소리·기억은 서버가 맡고, 이 앱은 서버에 접속해 캐릭터를 보여 줘요."));
            foreach (var word in new[] { "니다", "GPU", "클라이언트", "LLM" })
                StringAssert.DoesNotContain(word, AboutText.Intro);
            Assert.That(AboutText.LibrariesLabel, Is.EqualTo("사용한 라이브러리"));
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/AboutTextTests.cs.meta`

```text
fileFormatVersion: 2
guid: f745df8306e24b769dd8ff3bbc8d9209
```

업데이트 탭 판정(테스트 파일을 통째로 고친다 — 옛 테스트 다섯 가운데 실패 글 둘이 바뀌었다):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/UpdateTabModelTests.cs` — `Evaluate_SameOrOlder_IsUpToDate` 근처:

바꾸기 전:
```csharp
            Assert.AreEqual("v1.2.6 사용 가능", v.LatestText);
            Assert.IsTrue(v.CanUpdate);
        }
        [Test] public void Evaluate_SameOrOlder_IsUpToDate()
        {
            Assert.AreEqual("최신 버전입니다", UpdateTabModel.Evaluate("1.2.6", "v1.2.6", null).LatestText);
            Assert.IsFalse(UpdateTabModel.Evaluate("1.2.6", "v1.2.5", null).CanUpdate);
        }
        [Test] public void Evaluate_Error_ShowsFailure_NoUpdate()
        {
            var v = UpdateTabModel.Evaluate("1.2.5", null, "API 실패: 0 Cannot connect");
            StringAssert.StartsWith("확인 실패", v.LatestText);
            Assert.IsFalse(v.CanUpdate);
        }
        [Test] public void Evaluate_UnparseableTag_NoUpdate()
        {
            var v = UpdateTabModel.Evaluate("1.2.5", "nightly", null);
            Assert.IsFalse(v.CanUpdate);
            StringAssert.Contains("nightly", v.LatestText);
        }
```
바꾼 뒤:
```csharp
            Assert.AreEqual("새 버전이 있어요: v1.2.6", v.LatestText, "조사 없는 꼴(버전 숫자에 따라 조사가 갈리지 않게 — 캐릭터 앱 C4d)");
            Assert.IsTrue(v.CanUpdate);
            Assert.AreEqual("", v.Detail);
        }
        [Test] public void Evaluate_SameOrOlder_IsUpToDate()
        {
            Assert.AreEqual("최신 버전이에요", UpdateTabModel.Evaluate("1.2.6", "v1.2.6", null).LatestText);
            Assert.IsFalse(UpdateTabModel.Evaluate("1.2.6", "v1.2.5", null).CanUpdate);
        }
        [Test] public void Evaluate_Error_SaysCheckTheInternet_AndKeepsTheRawForDetails()
        {
            // 관리 패널 업데이트 탭과 같게 둘로(스펙 2026-10-16 §3-8) — 원문(응답 코드·오류 글)은 '▸ 자세히'에만
            var v = UpdateTabModel.Evaluate("1.2.5", null, "API 실패: 0 Cannot connect");
            Assert.AreEqual("새 버전 정보를 가져오지 못했어요. 인터넷 연결을 확인해 주세요.", v.LatestText);
            Assert.AreEqual("API 실패: 0 Cannot connect", v.Detail);
            Assert.IsFalse(v.CanUpdate);
        }
        [Test] public void Evaluate_NoRelease_SaysNothingIsOutYet()
        {
            var v = UpdateTabModel.Evaluate("1.2.5", null, "API 실패: 404 HTTP/1.1 404 Not Found", noRelease: true);
            Assert.AreEqual("아직 올라온 새 버전이 없어요", v.LatestText);
            StringAssert.Contains("404", v.Detail, "응답 코드는 '▸ 자세히'에");
            StringAssert.DoesNotContain("404", v.LatestText);
            Assert.IsFalse(v.CanUpdate);
        }
        [Test] public void Evaluate_UnparseableTag_NoUpdate_TagGoesToDetails()
        {
            var v = UpdateTabModel.Evaluate("1.2.5", "nightly", null);
            Assert.IsFalse(v.CanUpdate);
            Assert.AreEqual(UpdateTabModel.FetchFailedText, v.LatestText);
            StringAssert.Contains("nightly", v.Detail);
        }
        [Test] public void ServerNote_NamesTheControlPanelUpdateTab()
            => Assert.AreEqual("서버도 같은 버전으로 맞춰 주세요(서버 PC 관리 패널의 '업데이트' 탭).", UpdateTabModel.ServerNote);
```

업데이트 창 글·zip 없는 릴리스:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/UpdateFlowModelTests.cs` — `DownloadingStatus_MentionsVersion` 근처:

바꾸기 전:
```csharp
            => Assert.AreEqual("새 버전이 있습니다: v1.2.6 (현재 v1.2.5)", UpdateFlowModel.PromptText("1.2.5", "v1.2.6"));
        [Test] public void DownloadingStatus_MentionsVersion()
            => Assert.AreEqual("v1.2.6 빌드를 내려받고 있습니다…", UpdateFlowModel.DownloadingStatus("1.2.6"));
        [Test] public void Labels_AreFixed()
        {
            Assert.AreEqual("지금 업데이트", UpdateFlowModel.UpdateNowLabel);
            Assert.AreEqual("나중에", UpdateFlowModel.LaterLabel);
            Assert.AreEqual("업데이트 내려받는 중", UpdateFlowModel.DownloadLabel);
```
바꾼 뒤:
```csharp
            => Assert.AreEqual("새 버전이 있어요: v1.2.6 (지금 v1.2.5)", UpdateFlowModel.PromptText("1.2.5", "v1.2.6"));
        [Test] public void DownloadingStatus_MentionsVersion()
            => Assert.AreEqual("v1.2.6 버전을 받는 중이에요…", UpdateFlowModel.DownloadingStatus("1.2.6"));
        [Test] public void Labels_AreFixed()
        {
            Assert.AreEqual("지금 업데이트", UpdateFlowModel.UpdateNowLabel);
            Assert.AreEqual("나중에", UpdateFlowModel.LaterLabel);
            Assert.AreEqual("업데이트 받는 중", UpdateFlowModel.DownloadLabel);
        }
        [Test] public void StatusTexts_AreHaeyo()
        {
            // 업데이트 창 상태 문구(스펙 2026-10-16 §5-2 — 캐릭터 앱 C4d): 해요체, '검증'·'내려받기' 대신 '확인'·'받기'
            Assert.AreEqual("받은 파일을 확인하는 중이에요…", UpdateFlowModel.VerifyingStatus);
            Assert.AreEqual("업데이트 파일을 준비하는 중이에요…", UpdateFlowModel.ExtractingStatus);
            Assert.AreEqual("업데이트하려고 다시 시작할게요…", UpdateFlowModel.RestartingStatus);
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/UpdateFlowModelTests.cs` — «Assert.AreEqual("이 업데이트 파일은 무결성을 확인할 수 없»:

바꾸기 전:
```csharp
            Assert.AreEqual("이 업데이트 파일은 무결성을 확인할 수 없습니다. 그래도 설치할까요?", UpdateFlowModel.UnverifiedPromptText);
```
바꾼 뒤:
```csharp
            Assert.AreEqual("이 업데이트 파일이 온전한지 확인할 방법이 없어요. 그래도 설치할까요?", UpdateFlowModel.UnverifiedPromptText);
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/UpdateFlowModelTests.cs` — `NotesLabel` 근처:

바꾸기 전:
```csharp
        [Test] public void NotesLabel() => Assert.AreEqual("변경 내용 보기", UpdateFlowModel.NotesLabel);
```
바꾼 뒤:
```csharp
        [Test] public void NotesLabel() => Assert.AreEqual("바뀐 점 보기 ↗", UpdateFlowModel.NotesLabel, "관리 패널 업데이트 탭과 같은 이름");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ReleaseFeedTests.cs` — `TryParse_NoAssets_Fails` 근처:

바꾸기 전:
```csharp
        [Test] public void TryParse_NoAssets_Fails()
            => Assert.IsFalse(ReleaseFeed.TryParse(@"{""tag_name"":""v1.0.0""}", out _, out _));

        [Test] public void TryParse_NoTag_Fails()
```
바꾼 뒤:
```csharp
        [Test] public void TryParse_NoAssets_Fails()
            => Assert.IsFalse(ReleaseFeed.TryParse(@"{""tag_name"":""v1.0.0""}", out _, out _));

        [Test] public void TryParse_NoClientZip_IsTheOnlyNoReleaseFailure()
        {
            // 설정창 업데이트 탭(캐릭터 앱 C4d)이 '아직 올라온 새 버전이 없어요'로 보이는 실패는 zip이 없는 릴리스뿐 — 다른 해석 실패는 아니다
            const string serverOnly = @"{""tag_name"":""v1.0.0"",""assets"":[{""name"":""OpenMascotAI_Server-v1.0.0.zip"",""browser_download_url"":""https://e/s.zip""}]}";
            Assert.IsFalse(ReleaseFeed.TryParse(serverOnly, out _, out _, out var noZip));
            Assert.IsTrue(noZip);
            Assert.IsFalse(ReleaseFeed.TryParse(@"{""tag_name"":""v1.0.0""}", out _, out _, out noZip));
            Assert.IsFalse(noZip, "assets 없음은 응답 문제");
            Assert.IsFalse(ReleaseFeed.TryParse("not json", out _, out _, out noZip));
            Assert.IsFalse(noZip);
            Assert.IsTrue(ReleaseFeed.TryParse(Json, out _, out _, out noZip));
            Assert.IsFalse(noZip);
        }

        [Test] public void TryParse_NoTag_Fails()
```

접히는 줄 머리·개발자 도구 글·검사 인자·트레이 이름:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/DetailToggleModelTests.cs` — `FoldHeader_SameGlyphRule_OtherLabel` 근처:

바꾸기 전:
```csharp
            Assert.That(DetailToggleModel.HeaderText(false, true), Is.EqualTo(DetailToggleModel.HeaderText(false)));
        }
```
바꾼 뒤:
```csharp
            Assert.That(DetailToggleModel.HeaderText(false, true), Is.EqualTo(DetailToggleModel.HeaderText(false)));
        }

        [Test]
        public void FoldHeader_SameGlyphRule_OtherLabel()
        {
            // 정보 탭 '▸ 사용한 라이브러리'(캐릭터 앱 C4d) — '▸ 자세히'와 같은 펼침 표시 규칙, 이름만 다르다
            Assert.That(DetailToggleModel.FoldHeader(false, true, "사용한 라이브러리"), Is.EqualTo("▸ 사용한 라이브러리"));
            Assert.That(DetailToggleModel.FoldHeader(true, true, "사용한 라이브러리"), Is.EqualTo("▾ 사용한 라이브러리"));
            Assert.That(DetailToggleModel.FoldHeader(false, false, "사용한 라이브러리"), Is.EqualTo("▶ 사용한 라이브러리"));
            Assert.That(DetailToggleModel.FoldHeader(true, false, "사용한 라이브러리"), Is.EqualTo("▼ 사용한 라이브러리"));
            Assert.That(DetailToggleModel.HeaderText(true, false), Is.EqualTo(DetailToggleModel.FoldHeader(true, false, "자세히")), "'▸ 자세히'도 같은 함수");
        }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Diagnostics/DebugTabModelTests.cs` — `RenderRichText_Empty_Placeholder` 근처:

바꾸기 전:
```csharp
        [Test] public void RenderRichText_Empty_Placeholder() => Assert.AreEqual("(로그 없음)", DebugTabModel.RenderRichText(new List<DebugLogEntry>()));
```
바꾼 뒤:
```csharp
        [Test] public void RenderRichText_Empty_Placeholder() => Assert.AreEqual("(기록 없음)", DebugTabModel.RenderRichText(new List<DebugLogEntry>()));
        [Test] public void WarningText_SaysChatMayBeInside()
        {
            // 개발자 도구 탭 맨 위 경고(공통 §4-1·스펙 2026-10-16 §3-8 — 캐릭터 앱 C4d)
            Assert.AreEqual("문제를 알릴 때 쓰는 화면이에요. 아래 기록에는 대화 내용이 들어 있을 수 있으니 공유하기 전에 확인해 주세요.", DebugTabModel.WarningText);
        }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs` — `GuideBuiltIn_IsAValuelessSwitch` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        [Test]
        public void GuideBuiltIn_IsAValuelessSwitch()
        {
            // 도움말 탭을 앱에 든 요약본으로 바로(캐릭터 앱 C4d — 네트워크와 상관없이 같은 글을 쏟고 찍는다)
            Assert.That(UiDebugArgs.GuideBuiltIn(Args("x", "-guidebuiltin")), Is.True);
            Assert.That(UiDebugArgs.GuideBuiltIn(Args("x", "-GuideBuiltIn", "-uilang", "en")), Is.True, "대소문자 무시");
            Assert.That(UiDebugArgs.GuideBuiltIn(Args("x", "-vadmissing")), Is.False, "다른 켜기 인자와 따로");
            Assert.That(UiDebugArgs.GuideBuiltIn(Args("x", "-uitextdump", "-guidebuiltin.json")), Is.False, "다른 인자의 값 글자는 켜기가 아니다");
            Assert.That(UiDebugArgs.GuideBuiltIn(null), Is.False);
        }
    }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` — «"설정", "로그", "가이드", "---",»:

바꾸기 전:
```csharp
                "설정", "로그", "가이드", "---",
                "새 대화 시작", "화면 캡처", "---",
                "마이크", "조용한 모드", "리얼톡", "30분 조용히", "1시간 조용히", "---",
                "생각 모드", "자비스 모드", "---",
                "마스코트 표시", "가운데로 불러오기", "위치·크기 초기화", "상태등 왼쪽에 표시", "---",
                "잠금", "비밀번호 관리", "업데이트", "About me", "설정 초기화", "---",
```
바꾼 뒤:
```csharp
                // 도움말·정보 탭을 여는 두 항목은 탭과 같은 이름(캐릭터 앱 C4d — 옛 '가이드'·'About me'), 나머지 이름은 C7
                "설정", "로그", "도움말", "---",
                "새 대화 시작", "화면 캡처", "---",
                "마이크", "조용한 모드", "리얼톡", "30분 조용히", "1시간 조용히", "---",
                "생각 모드", "자비스 모드", "---",
                "마스코트 표시", "가운데로 불러오기", "위치·크기 초기화", "상태등 왼쪽에 표시", "---",
                "잠금", "비밀번호 관리", "업데이트", "정보", "설정 초기화", "---",
```

순수 모델 글 내보내기에 업데이트 탭 실패 둘·서버 안내와 정보 탭 글을 더한다(개발자 도구 경고 글은 이 어셈블리가 `OpenMascotAI.Diagnostics`를 참조하지 않아 넣지 않는다 — 고급 전용 탭이기도 하다):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «// 일반 탭 안내 줄·잠금 탭과 잠금 화면·서버 그래픽카드 카드(C4c»:

바꾸기 전:
```csharp
// 일반 탭 안내 줄·잠금 탭과 잠금 화면·서버 그래픽카드 카드(C4c). 이 테스트는 모으기만 한다(검사는 파이썬 검사기 —
```
바꾼 뒤:
```csharp
// 일반 탭 안내 줄·잠금 탭과 잠금 화면·서버 그래픽카드 카드(C4c)·업데이트 탭 실패 둘과 맨 끝 안내·정보 탭 글(C4d). 이 테스트는 모으기만 한다(검사는 파이썬 검사기 —
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «// 업데이트 확인기(Intro/UpdateChecker)가 넘기는 실패»:

바꾸기 전:
```csharp
            // 업데이트 확인기(Intro/UpdateChecker)가 넘기는 실패 사유의 꼴 그대로 — 원문(응답 코드)이 기본 화면에 나오는 지금 모양을 센다
            Add("update", UpdateTabModel.Evaluate("1.2.3", null, Loc.F("API 실패: {0} {1}", 404, "HTTP/1.1 404 Not Found")).LatestText);
```
바꾼 뒤:
```csharp
            // 업데이트 확인기(Intro/UpdateChecker)가 넘기는 실패 사유의 꼴 그대로 — 원문(응답 코드)은 '▸ 자세히'(Detail)로 가고 보이는 글은 둘 중 하나(캐릭터 앱 C4d)
            Add("update", UpdateTabModel.Evaluate("1.2.3", null, Loc.F("API 실패: {0} {1}", 404, "HTTP/1.1 404 Not Found"), noRelease: true).LatestText);
            Add("update", UpdateTabModel.Evaluate("1.2.3", null, Loc.F("API 실패: {0} {1}", 0, "Cannot connect to destination host")).LatestText);
            Add("update", UpdateTabModel.ServerNote);
            // ── 정보 탭(스펙 §3-8 — 이름과 버전·소개·링크 넷·접히는 줄 머리, 캐릭터 앱 C4d) — 링크 줄은 태그째(검사기가 보이는 글만 본다 — 실빌드 글 쏟기와 같게 걷는다) ──
            Add("settings", AboutText.Title("v1.2.3"));
            Add("settings", Loc.T(AboutText.Intro));
            Add("settings", System.Text.RegularExpressions.Regex.Replace(AboutText.LinksLine(lang), "<[^>]+>", ""));
            Add("settings", DetailToggleModel.FoldHeader(false, false, Loc.T(AboutText.LibrariesLabel)));
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Intro.Tests.UpdateTabModelTests|OpenMascotAI.Intro.Tests.UpdateFlowModelTests|OpenMascotAI.Intro.Tests.ReleaseFeedTests|OpenMascotAI.Layout.Tests.DetailToggleModelTests|OpenMascotAI.Diagnostics.Tests.DebugTabModelTests|OpenMascotAI.Settings.Tests.UiDebugArgsTests|OpenMascotAI.Layout.Tests.TrayMenuModelTests|OpenMascotAI.Layout.Tests.AboutTextTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c4cd_t2_red.xml", "-logFile", "$Proj\Logs\c4cd_t2_red.log")
Show-CompileErrors "$Proj\Logs\c4cd_t2_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0103`(`'AboutText' 이름이 현재 컨텍스트에 없습니다.`), `CS0117`(`'UpdateTabModel'에는 'FetchFailedText'에 대한 정의가 포함되어 있지 않습니다.` 꼴 — `'ServerNote'`, `'DetailToggleModel'`의 `'FoldHeader'`, `'DebugTabModel'`의 `'WarningText'`, `'UiDebugArgs'`의 `'GuideBuiltIn'`), `CS1501`(`인수 4개를 사용하는 'TryParse' 메서드에 대한 오버로드가 없습니다.`), `CS1739`(`'Evaluate'에 가장 적합한 오버로드에는 'noRelease' 매개 변수가 없습니다.`), `CS1061`(`'UpdateTabView'에는 'Detail'에 대한 정의가 포함되어 있지 않고, …`). 첫 오류 묶음(어셈블리 하나)에서 멈추면 일부 이름만 나온다 — 위 이름 가운데 하나 이상이 나오고 다른 까닭의 오류가 없으면 된다.

- [ ] **Step 3: 구현**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/AboutText.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Layout/AboutText.cs
// 설정 창 '정보' 탭의 런타임 글(순수, 스펙 2026-10-16 character-app-ui §3-8·§14-16, 캐릭터 앱 C4d) — 관리 패널 정보 탭과 같은 모양의 위쪽 세 줄:
// 이름과 버전("OpenMascotAI v1.2.3") · 소개 한 줄 · 링크 넷(사용설명서 · GitHub · 새 버전 받기 · 문의 — 개인 연락처는 '문의' 링크로만, 관리 패널과 같은 곳).
// 링크 줄은 TMP link 태그 넷을 한 글에 담는다(GUI/Widgets/TMPLinkManager가 누른 링크의 주소를 연다 — 화면 글 검사는 태그를 걷은 글을 본다).
// 사용설명서 주소는 언어별(GuideSource.SiteUrlFor). 개발자 표기·라이선스 두 줄은 씬 글자(Settings/SettingsLayoutSpec — 베이크), 접히는
// '▸ 사용한 라이브러리' 머리는 DetailToggleModel.FoldHeader + LibrariesLabel. 쓰는 곳: GUI/SettingsUi/AboutTabView.
// EN: Runtime copy for the About tab — title with version, one-line intro and the four links (manual, GitHub, releases, contact)
//     as TMP link tags; the developer credit and license lines are baked scene text.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>정보 탭 글(EditMode AboutTextTests).</summary>
    public static class AboutText
    {
        /// <summary>앱 이름(번역하지 않는다).</summary>
        public const string AppName = "OpenMascotAI";
        /// <summary>소개 한 줄 — 무엇을 하는 앱이고 서버와 어떻게 나뉘는지(공통 §3 — 캐릭터가 누구인지는 서버).</summary>
        public const string Intro = "바탕화면 위에서 캐릭터와 이야기하는 캐릭터 앱이에요. 성격·목소리·기억은 서버가 맡고, 이 앱은 서버에 접속해 캐릭터를 보여 줘요.";   // loc-key
        /// <summary>링크 이름 — 사용설명서(관리 패널 정보 탭과 같은 말).</summary>
        public const string ManualLabel = "사용설명서";   // loc-key
        /// <summary>링크 이름 — 새 버전 받기.</summary>
        public const string ReleasesLabel = "새 버전 받기";   // loc-key
        /// <summary>링크 이름 — 문의.</summary>
        public const string ContactLabel = "문의";   // loc-key
        /// <summary>접히는 줄 이름 — 사용한 라이브러리(머리 글은 DetailToggleModel.FoldHeader).</summary>
        public const string LibrariesLabel = "사용한 라이브러리";   // loc-key
        /// <summary>GitHub 저장소.</summary>
        public const string GitHubUrl = "https://github.com/MelissaJSM/OpenMascotAI";
        /// <summary>릴리스 목록(새 버전 받기).</summary>
        public const string ReleasesUrl = GitHubUrl + "/releases";
        /// <summary>'문의' 링크 — 관리 패널 정보 탭의 '문의'와 같은 곳(개인 연락처는 이 링크로만, 스펙 §14-16).</summary>
        public const string ContactUrl = "mailto:jsm930602@gmail.com";
        /// <summary>링크 사이 — 가운뎃점 앞뒤로 넉넉히(관리 패널은 링크 사이 28px).</summary>
        const string Gap = "    ·    ";

        /// <summary>이름과 버전 줄 — displayVersion은 표시용 버전("v1.2.3" — Intro/Model/UpdateFlowModel.Display). 비면 이름만.</summary>
        public static string Title(string displayVersion)
            => string.IsNullOrEmpty(displayVersion) ? AppName : AppName + " " + displayVersion;

        /// <summary>링크 줄 — 사용설명서(언어별 주소)·GitHub·새 버전 받기·문의. 이름은 번역한다(GitHub는 고유명사).</summary>
        public static string LinksLine(string language)
            => Link(GuideSource.SiteUrlFor(language), Loc.T(ManualLabel)) + Gap + Link(GitHubUrl, "GitHub") + Gap
               + Link(ReleasesUrl, Loc.T(ReleasesLabel)) + Gap + Link(ContactUrl, Loc.T(ContactLabel));

        /// <summary>링크 하나 — 강조색 밑줄 글(도움말 본문의 링크와 같은 색, GuideMarkdown).</summary>
        static string Link(string url, string label)
            => "<link=\"" + url + "\"><color=#" + ColorUtility.ToHtmlStringRGB(UiTheme.Accent) + "><u>" + label + "</u></color></link>";
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/AboutText.cs.meta`

```text
fileFormatVersion: 2
guid: 5c298c42dabb445c87a8b645fb651ddd
```

업데이트 탭 판정(파일 대부분을 바꾼다):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/UpdateTabModel.cs` — «// UpdateTabController가 UpdateChecker.Fe»:

바꾸기 전:
```csharp
// UpdateTabController가 UpdateChecker.FetchLatest 결과를 Evaluate에 넘긴다.
// EN: Pure view-state rules for the settings window's Update tab: turns a fetch result into the "latest version" label
//     and whether the Update Now button is enabled. Called by UpdateTabController.
```
바꾼 뒤:
```csharp
// UpdateTabController가 UpdateChecker.FetchLatest 결과를 Evaluate에 넘긴다. 확인 실패는 관리 패널 업데이트 탭과 같게 둘로(스펙 2026-10-16
// character-app-ui §3-8, 캐릭터 앱 C4d) — 아직 올라온 새 버전이 없음(응답 404, 또는 최신 릴리스에 이 앱의 zip이 없음 — 관리 패널 U11과 같은 규칙)과
// 그 밖(가져오지 못함 — 인터넷 연결 확인). 원문(응답 코드·오류 글·알 수 없는 태그)은 Detail로 돌려줘 '▸ 자세히'에만 둔다. 문장은 해요체이고, 버전
// 숫자에 따라 조사가 갈리지 않게 조사 없는 꼴("새 버전이 있어요: v1.2.6")로 쓴다(UpdateFlowModel.PromptText와 같은 규칙).
// EN: Pure view-state rules for the settings window's Update tab: turns a fetch result into the "latest version" label, the raw
//     detail for the Details fold and whether the Update Now button is enabled. Called by UpdateTabController.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/UpdateTabModel.cs` — `UpdateTabView` 근처:

바꾸기 전:
```csharp
        /// <summary>두 값을 그대로 담는다.</summary>
        public UpdateTabView(string latestText, bool canUpdate) { LatestText = latestText; CanUpdate = canUpdate; }
```
바꾼 뒤:
```csharp
        /// <summary>'▸ 자세히'에 펼칠 원문(확인 실패의 응답 코드·오류 글, 알 수 없는 태그) — 없으면 ""(그 줄째 숨는다).</summary>
        public readonly string Detail;
        /// <summary>세 값을 그대로 담는다(detail null은 "").</summary>
        public UpdateTabView(string latestText, bool canUpdate, string detail = "") { LatestText = latestText; CanUpdate = canUpdate; Detail = detail ?? ""; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/UpdateTabModel.cs` — `CheckingText` 근처:

바꾸기 전:
```csharp
        public static string CheckingText => Loc.T("확인 중…");

        /// <summary>조회 결과 → '최신 버전' 라벨 문구와 [지금 업데이트] 활성 여부.</summary>
        public static UpdateTabView Evaluate(string currentVersion, string latestTag, string error)
        {
            if (!string.IsNullOrEmpty(error) || string.IsNullOrEmpty(latestTag))
                return new UpdateTabView(Loc.F("확인 실패 — {0}", Short(error ?? Loc.T("응답 없음"))), false);
            if (!SemVer.TryParse(latestTag, out var latest))
                return new UpdateTabView(Loc.F("알 수 없는 버전 형식: {0}", latestTag), false);
            if (!SemVer.TryParse(currentVersion, out var current) || !(latest > current))
                return new UpdateTabView(Loc.T("최신 버전입니다"), false);
            return new UpdateTabView(Loc.F("{0} 사용 가능", UpdateFlowModel.Display(latestTag)), true);
        }

        /// <summary>오류 사유를 라벨에 맞게 40자에서 "…"로 자른다.</summary>
        static string Short(string s) => s.Length <= 40 ? s : s.Substring(0, 40) + "…";
    }
```
바꾼 뒤:
```csharp
        public static string CheckingText => Loc.T("확인 중…");
        /// <summary>확인 실패 — 응답 404이거나 최신 릴리스에 이 앱의 zip이 없다(관리 패널 업데이트 탭과 같은 말).</summary>
        public static string NoReleaseText => Loc.T("아직 올라온 새 버전이 없어요");
        /// <summary>확인 실패 — 그 밖(연결·응답·버전 형식). 원문은 '▸ 자세히'.</summary>
        public static string FetchFailedText => Loc.T("새 버전 정보를 가져오지 못했어요. 인터넷 연결을 확인해 주세요.");
        /// <summary>지금 버전이 최신일 때.</summary>
        public static string UpToDateText => Loc.T("최신 버전이에요");
        /// <summary>새 버전이 있을 때 — 조사 없는 꼴(옛 "{0} 사용 가능").</summary>
        public static string NewVersionText(string latestTag) => Loc.F("새 버전이 있어요: {0}", UpdateFlowModel.Display(latestTag));
        /// <summary>업데이트 카드 맨 끝 안내(스펙 §3-8) — 서버는 서버 PC의 관리 패널 '업데이트' 탭에서 따로 맞춘다(관리 패널 화면 이름은 PanelScreens).</summary>
        public static string ServerNote => Loc.F("서버도 같은 버전으로 맞춰 주세요(서버 PC 관리 패널의 '{0}' 탭).", PanelScreens.Updates);

        /// <summary>
        /// 조회 결과 → '최신 버전' 라벨 문구·[지금 업데이트] 활성 여부·'▸ 자세히' 원문. noRelease = 확인기가 '아직 올라온 버전 없음'으로 가른 실패
        /// (응답 404 또는 최신 릴리스에 이 앱의 zip 없음 — UpdateChecker.FetchLatest의 셋째 값).
        /// </summary>
        public static UpdateTabView Evaluate(string currentVersion, string latestTag, string error, bool noRelease = false)
        {
            if (!string.IsNullOrEmpty(error) || string.IsNullOrEmpty(latestTag))
                return new UpdateTabView(noRelease ? NoReleaseText : FetchFailedText, false, error ?? Loc.T("응답 없음"));
            if (!SemVer.TryParse(latestTag, out var latest))
                return new UpdateTabView(FetchFailedText, false, Loc.F("알 수 없는 버전 형식: {0}", latestTag));
            if (!SemVer.TryParse(currentVersion, out var current) || !(latest > current))
                return new UpdateTabView(UpToDateText, false);
            return new UpdateTabView(NewVersionText(latestTag), true);
        }
    }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/UpdateFlowModel.cs` — «// --apply-update 인자 조립/해석. IntroFlowCon»:

바꾸기 전:
```csharp
// --apply-update 인자 조립/해석. IntroFlowController·UpdateChecker·UpdateApplyBootstrap이 쓴다. 네트워크·파일 없음.
```
바꾼 뒤:
```csharp
// --apply-update 인자 조립/해석. IntroFlowController·UpdateChecker·UpdateApplyBootstrap이 쓴다. 네트워크·파일 없음. 문구는 해요체(스펙 2026-10-16
// character-app-ui §5-2 업데이트 창, 캐릭터 앱 C4d) — 버전 숫자 뒤에는 조사를 붙이지 않는다('{0} 버전을'처럼 낱말을 하나 둔다).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/UpdateFlowModel.cs` — `UnverifiedPromptText` 근처:

바꾸기 전:
```csharp
        public static string UnverifiedPromptText => Loc.T("이 업데이트 파일은 무결성을 확인할 수 없습니다. 그래도 설치할까요?");
        /// <summary>검증 불가 질문의 왼쪽 버튼 라벨.</summary>
        public static string InstallAnywayLabel => Loc.T("그래도 설치");
        /// <summary>릴리스 페이지를 여는 링크·버튼 라벨(인트로 질문 화면·설정창 업데이트 탭 공용, A8 #14).</summary>
        public static string NotesLabel => Loc.T("변경 내용 보기");
```
바꾼 뒤:
```csharp
        public static string UnverifiedPromptText => Loc.T("이 업데이트 파일이 온전한지 확인할 방법이 없어요. 그래도 설치할까요?");
        /// <summary>검증 불가 질문의 왼쪽 버튼 라벨.</summary>
        public static string InstallAnywayLabel => Loc.T("그래도 설치");
        /// <summary>릴리스 페이지를 여는 링크·버튼 라벨(인트로 질문 화면 — 설정창 업데이트 탭의 같은 버튼은 씬 글자, A8 #14). 관리 패널과 같은 이름(옛 '변경 내용 보기').</summary>
        public static string NotesLabel => Loc.T("바뀐 점 보기 ↗");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/UpdateFlowModel.cs` — `DownloadLabel` 근처:

바꾸기 전:
```csharp
        public static string DownloadLabel => Loc.T("업데이트 내려받는 중");
        /// <summary>sha256 검증 단계 상태 문구.</summary>
        public static string VerifyingStatus => Loc.T("내려받은 파일을 검증하고 있습니다…");
        /// <summary>압축 해제 단계 상태 문구.</summary>
        public static string ExtractingStatus => Loc.T("업데이트 파일을 준비하고 있습니다…");
        /// <summary>적용기 기동 뒤 종료 직전 상태 문구.</summary>
        public static string RestartingStatus => Loc.T("업데이트를 적용하기 위해 다시 시작합니다…");
```
바꾼 뒤:
```csharp
        public static string DownloadLabel => Loc.T("업데이트 받는 중");
        /// <summary>sha256 검증 단계 상태 문구.</summary>
        public static string VerifyingStatus => Loc.T("받은 파일을 확인하는 중이에요…");
        /// <summary>압축 해제 단계 상태 문구.</summary>
        public static string ExtractingStatus => Loc.T("업데이트 파일을 준비하는 중이에요…");
        /// <summary>적용기 기동 뒤 종료 직전 상태 문구.</summary>
        public static string RestartingStatus => Loc.T("업데이트하려고 다시 시작할게요…");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/UpdateFlowModel.cs` — `DownloadingStatus` 근처:

바꾸기 전:
```csharp
            Loc.F("새 버전이 있습니다: {0} (현재 {1})", Display(latestTag), Display(currentVersion));

        /// <summary>다운로드 중 상태 문구 — 어느 태그의 빌드를 받는지.</summary>
        public static string DownloadingStatus(string latestTag) => Loc.F("{0} 빌드를 내려받고 있습니다…", Display(latestTag));
```
바꾼 뒤:
```csharp
            Loc.F("새 버전이 있어요: {0} (지금 {1})", Display(latestTag), Display(currentVersion));

        /// <summary>다운로드 중 상태 문구 — 어느 버전을 받는지(조사는 '버전' 뒤에 — 버전 숫자에 따라 갈리지 않게).</summary>
        public static string DownloadingStatus(string latestTag) => Loc.F("{0} 버전을 받는 중이에요…", Display(latestTag));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ReleaseFeed.cs` — `TryParse` 근처:

바꾸기 전:
```csharp
        public static bool TryParse(string json, out ReleaseInfo info, out string error)
        {
            info = null; error = null;
```
바꾼 뒤:
```csharp
        public static bool TryParse(string json, out ReleaseInfo info, out string error) => TryParse(json, out info, out error, out _);

        /// <summary>
        /// TryParse와 같고, 실패가 '최신 릴리스에 이 앱의 win64 zip이 없음'(서버만 올린 릴리스 등)이었으면 noClientZip = true — 설정창 업데이트 탭이 그 실패를
        /// '아직 올라온 새 버전이 없어요'로 보인다(관리 패널 업데이트 탭의 같은 규칙 U11, 캐릭터 앱 C4d). 다른 실패·성공은 false.
        /// </summary>
        public static bool TryParse(string json, out ReleaseInfo info, out string error, out bool noClientZip)
        {
            info = null; error = null; noClientZip = false;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ReleaseFeed.cs` — «if (r.ZipUrl.Length == 0) { error = Loc.»:

바꾸기 전:
```csharp
                if (r.ZipUrl.Length == 0) { error = Loc.F("'{0}' 자산 없음 (태그 {1})", ZipSuffix, tag); return false; }
```
바꾼 뒤:
```csharp
                if (r.ZipUrl.Length == 0) { error = Loc.F("'{0}' 자산 없음 (태그 {1})", ZipSuffix, tag); noClientZip = true; return false; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/DetailToggleModel.cs` — «// (누른 뒤 잠깐 "복사했어요"), 줄을 보일지(글이 있을 때만). »:

바꾸기 전:
```csharp
// (누른 뒤 잠깐 "복사했어요"), 줄을 보일지(글이 있을 때만). 화면 부품은 GUI/Widgets/DetailToggle(EditMode는 GUI를 참조할 수 없어 판정만 여기에).
// EN: Pure rules for the "Details" fold — header text with the open/closed glyph, the Copy button label (briefly "Copied"),
```
바꾼 뒤:
```csharp
// (누른 뒤 잠깐 "복사했어요"), 줄을 보일지(글이 있을 때만). 화면 부품은 GUI/Widgets/DetailToggle(EditMode는 GUI를 참조할 수 없어 판정만 여기에).
// 같은 펼침 표시를 다른 이름의 접힘 줄에도 쓴다 — 정보 탭 '▸ 사용한 라이브러리'(FoldHeader, 캐릭터 앱 C4d).
// EN: Pure rules for the "Details" fold — header text with the open/closed glyph, the Copy button label (briefly "Copied"),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/DetailToggleModel.cs` — `HeaderText` 근처:

바꾸기 전:
```csharp
        public static string HeaderText(bool expanded, bool smallGlyphs)
            => (smallGlyphs ? (expanded ? OpenGlyph : ClosedGlyph) : (expanded ? OpenGlyphWide : ClosedGlyphWide)) + " " + Loc.T("자세히");
```
바꾼 뒤:
```csharp
        public static string HeaderText(bool expanded, bool smallGlyphs) => FoldHeader(expanded, smallGlyphs, Loc.T("자세히"));

        /// <summary>
        /// 이름이 다른 접힘 줄의 머리 글 — 펼침 표시(HeaderText와 같은 글자 규칙) + 한 칸 + label(번역은 부르는 쪽). 정보 탭 '▸ 사용한 라이브러리'(캐릭터 앱 C4d —
        /// 스펙 §3-8, 관리 패널 정보 탭의 접힌 '사용한 라이브러리와 모델'과 같은 모양).
        /// </summary>
        public static string FoldHeader(bool expanded, bool smallGlyphs, string label)
            => (smallGlyphs ? (expanded ? OpenGlyph : ClosedGlyph) : (expanded ? OpenGlyphWide : ClosedGlyphWide)) + " " + (label ?? "");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Diagnostics/DebugTabModel.cs` — «// 설정창 디버그 탭의 표시 문자열 조립(순수 함수) — FPS·메모리»:

바꾸기 전:
```csharp
// 설정창 디버그 탭의 표시 문자열 조립(순수 함수) — FPS·메모리·캐릭터·좌표·포커스 줄과 로그 본문(TMP 리치 텍스트/평문).
```
바꾼 뒤:
```csharp
// 설정창 디버그 탭(지금 이름 '개발자 도구' — 고급 전용)의 표시 문자열 조립(순수 함수) — FPS·메모리·캐릭터·좌표·포커스 줄과 로그 본문(TMP 리치 텍스트/평문),
// 탭 맨 위 경고 한 줄(공통 §4-1 — 기록에 대화 내용이 섞인다, 스펙 2026-10-16 character-app-ui §3-8, 캐릭터 앱 C4d).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Diagnostics/DebugTabModel.cs` — `EmptyText` 근처:

바꾸기 전:
```csharp
        /// <summary>로그가 하나도 없을 때의 본문 문구.</summary>
        public static string EmptyText => Loc.T("(로그 없음)");
```
바꾼 뒤:
```csharp
        /// <summary>앱 기록이 하나도 없을 때의 본문 문구(카드 이름 '앱 기록' — 옛 '로그', 캐릭터 앱 C4d).</summary>
        public static string EmptyText => Loc.T("(기록 없음)");
        /// <summary>탭 맨 위 경고 한 줄 — 문제를 알릴 때 쓰는 화면이고 아래 기록에 대화 내용이 들어 있을 수 있다(공통 §4-1, 스펙 §3-8).</summary>
        public static string WarningText => Loc.T("문제를 알릴 때 쓰는 화면이에요. 아래 기록에는 대화 내용이 들어 있을 수 있으니 공유하기 전에 확인해 주세요.");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — «// -vadmissing(소리·마이크 탭 '말 시작·끝 감지 파일' 카»:

바꾸기 전:
```csharp
// -vadmissing(소리·마이크 탭 '말 시작·끝 감지 파일' 카드만 파일이 없는 화면으로 보인다 — 받기 줄의 글 쏟기·캡처용, 파일·마이크는 건드리지 않는다, 캐릭터 앱 C4b).
// 모두 저장하지 않는다(관리 패널 주소창 ?view=·?lang=과 같은 역할).
// 읽는 곳: GUI/SettingsUi/SettingsViewFilter(-uiview)·GUI/Localize/LocBootstrap(-uilang)·GUI/Localize/UiTextDump(-uitextdump)·Server/ControlPanelFinder(-panelports)·
// Intro/IntroFlowController(-introaction)·GUI/SettingsUi/VadCardView(-vadmissing).
// EN: Pure readers for the test/screenshot flags -uiview, -uilang, -uitextdump, -panelports, -introaction and -vadmissing (never persisted).
```
바꾼 뒤:
```csharp
// -vadmissing(소리·마이크 탭 '말 시작·끝 감지 파일' 카드만 파일이 없는 화면으로 보인다 — 받기 줄의 글 쏟기·캡처용, 파일·마이크는 건드리지 않는다, 캐릭터 앱 C4b),
// -guidebuiltin(도움말 탭이 인터넷의 설명서·캐시를 읽지 않고 앱에 든 요약본을 바로 보인다 — 그 탭의 글 쏟기·캡처가 네트워크와 상관없이 같은 글을 보게, 캐릭터 앱 C4d).
// 모두 저장하지 않는다(관리 패널 주소창 ?view=·?lang=과 같은 역할).
// 읽는 곳: GUI/SettingsUi/SettingsViewFilter(-uiview)·GUI/Localize/LocBootstrap(-uilang)·GUI/Localize/UiTextDump(-uitextdump)·Server/ControlPanelFinder(-panelports)·
// Intro/IntroFlowController(-introaction)·GUI/SettingsUi/VadCardView(-vadmissing)·GUI/Guide/GuideDocument(-guidebuiltin).
// EN: Pure readers for the test/screenshot flags -uiview, -uilang, -uitextdump, -panelports, -introaction, -vadmissing and -guidebuiltin (never persisted).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — «/// <summary>검사·촬영용 인자(-uiview·-uilang·-»:

바꾸기 전:
```csharp
    /// <summary>검사·촬영용 인자(-uiview·-uilang·-uitextdump·-panelports·-introaction·-vadmissing) 읽기 — 값이 틀리거나 없으면 '지정 없음'.</summary>
```
바꾼 뒤:
```csharp
    /// <summary>검사·촬영용 인자(-uiview·-uilang·-uitextdump·-panelports·-introaction·-vadmissing·-guidebuiltin) 읽기 — 값이 틀리거나 없으면 '지정 없음'.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — `VadMissingFlag` 근처:

바꾸기 전:
```csharp
        public const string VadMissingFlag = "-vadmissing";
        /// <summary>-panelports가 받는 포트 수의 상한(찾기가 오래 걸리지 않게).</summary>
```
바꾼 뒤:
```csharp
        public const string VadMissingFlag = "-vadmissing";
        /// <summary>그 실행에서 도움말 탭을 앱에 든 요약본으로 바로 보인다(값 없음 — 있으면 켜짐).</summary>
        public const string GuideBuiltInFlag = "-guidebuiltin";
        /// <summary>-panelports가 받는 포트 수의 상한(찾기가 오래 걸리지 않게).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — `VadMissing` 근처:

바꾸기 전:
```csharp
        public static bool VadMissing(string[] args)
        {
            if (args == null) return false;
            foreach (var a in args)
                if (string.Equals(a, VadMissingFlag, StringComparison.OrdinalIgnoreCase)) return true;
```
바꾼 뒤:
```csharp
        public static bool VadMissing(string[] args) => HasSwitch(args, VadMissingFlag);

        /// <summary>-guidebuiltin이 있는가(대소문자 무시) — 값을 받지 않는 켜기 인자. 도움말 탭이 원격 설명서·캐시를 읽지 않는다(캐시도 쓰지 않는다).</summary>
        public static bool GuideBuiltIn(string[] args) => HasSwitch(args, GuideBuiltInFlag);

        /// <summary>값 없는 켜기 인자가 있는가 — 인자 하나가 이름과 같을 때만(다른 인자의 값 글자 안에 든 것은 아니다). 대소문자 무시.</summary>
        static bool HasSwitch(string[] args, string flag)
        {
            if (args == null) return false;
            foreach (var a in args)
                if (string.Equals(a, flag, StringComparison.OrdinalIgnoreCase)) return true;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs` — «Act(Loc.T("가이드"), a.OpenGuide),»:

바꾸기 전:
```csharp
                Act(Loc.T("가이드"), a.OpenGuide),
```
바꾼 뒤:
```csharp
                // 도움말 탭을 연다 — 탭과 같은 이름(스펙 2026-10-16 character-app-ui §3-8 '탭·트레이 이름만 도움말', 옛 '가이드' — 캐릭터 앱 C4d). 다른 트레이 이름은 C7.
                Act(Loc.T("도움말"), a.OpenGuide),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs` — «Act("About me", a.OpenAbout),»:

바꾸기 전:
```csharp
                Act("About me", a.OpenAbout),
                // 4차 F3: 전원 메뉴 진입점(NavFooter)이 트레이 폴백 전용이 되면서
                // 트레이가 초기화의 상시 경로 — 델리게이트는 기존 확인 팝업 표시.
                // 되돌릴 수 없는 동작이라 자주 누르는 항목(업데이트·가이드) 옆을 피해 묶음 맨 아래에 둔다.
```
바꾼 뒤:
```csharp
                // 정보 탭을 연다 — 탭과 같은 이름(옛 영어 고정 'About me' — 번역도 거치지 않았다, 스펙 §1·§6, 캐릭터 앱 C4d)
                Act(Loc.T("정보"), a.OpenAbout),
                // 4차 F3: 전원 메뉴 진입점(NavFooter)이 트레이 폴백 전용이 되면서
                // 트레이가 초기화의 상시 경로 — 델리게이트는 기존 확인 팝업 표시.
                // 되돌릴 수 없는 동작이라 자주 누르는 항목(업데이트·도움말) 옆을 피해 묶음 맨 아래에 둔다.
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Intro.Tests.UpdateTabModelTests|OpenMascotAI.Intro.Tests.UpdateFlowModelTests|OpenMascotAI.Intro.Tests.ReleaseFeedTests|OpenMascotAI.Layout.Tests.DetailToggleModelTests|OpenMascotAI.Diagnostics.Tests.DebugTabModelTests|OpenMascotAI.Settings.Tests.UiDebugArgsTests|OpenMascotAI.Layout.Tests.TrayMenuModelTests|OpenMascotAI.Layout.Tests.AboutTextTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c4cd_t2.xml", "-logFile", "$Proj\Logs\c4cd_t2.log")
Read-TestRun "$Proj\Logs\c4cd_t2.xml"
Show-CompileErrors "$Proj\Logs\c4cd_t2.log"
```

Expected: `total=153 passed=153 failed=0`(UpdateTabModel 7 + UpdateFlowModel 40 + ReleaseFeed 25 + DetailToggleModel 12 + DebugTabModel 20 + UiDebugArgs 15 + TrayMenuModel 28 + AboutText 5 + PureUiTextDump 1), `error CS` 없음(런타임 쪽 `UpdateTabController`·`IntroFlowController`는 옛 두 겹 `TryParse`·세 인자 `Evaluate`를 그대로 불러 컴파일된다 — Task 5가 새 겹으로 바꾼다).

- [ ] **Step 5: 번역 표 — `sync` 한 번, 채움 하나**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +18 −10 → 1029개`, `web: +0 −0 → 1702개`. 지운 것은 옛 업데이트 글 열 — "{0} 빌드를 내려받고 있습니다…"·"{0} 사용 가능"·"내려받은 파일을 검증하고 있습니다…"·"새 버전이 있습니다: {0} (현재 {1})"·"업데이트 내려받는 중"·"업데이트 파일을 준비하고 있습니다…"·"업데이트를 적용하기 위해 다시 시작합니다…"·"이 업데이트 파일은 무결성을 확인할 수 없습니다. 그래도 설치할까요?"·"최신 버전입니다"·"확인 실패 — {0}"; 더한 것은 아래 채움의 항목이다("변경 내용 보기"는 씬의 업데이트 탭 버튼 글로 남아 Task 3에서 빠진다, '가이드'는 씬의 쓰지 않는 옛 팝업 머리로 남는다). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c4cd_t2_client.json`

```json
{
 "(기록 없음)": "(No records)",
 "{0} 버전을 받는 중이에요…": "Downloading version {0}...",
 "문제를 알릴 때 쓰는 화면이에요. 아래 기록에는 대화 내용이 들어 있을 수 있으니 공유하기 전에 확인해 주세요.": "This screen is for reporting problems. The records below may contain your conversations, so check them before sharing.",
 "바뀐 점 보기 ↗": "What's new ↗",
 "바탕화면 위에서 캐릭터와 이야기하는 캐릭터 앱이에요. 성격·목소리·기억은 서버가 맡고, 이 앱은 서버에 접속해 캐릭터를 보여 줘요.": "A character app for talking with a character on your desktop. The server handles personality, voice and memory; this app connects to the server and shows the character.",
 "받은 파일을 확인하는 중이에요…": "Checking the downloaded file...",
 "사용설명서": "Manual",
 "새 버전 받기": "Get the new version",
 "새 버전 정보를 가져오지 못했어요. 인터넷 연결을 확인해 주세요.": "Couldn't get the new version info. Check your internet connection.",
 "새 버전이 있어요: {0}": "New version available: {0}",
 "새 버전이 있어요: {0} (지금 {1})": "New version available: {0} (now {1})",
 "서버도 같은 버전으로 맞춰 주세요(서버 PC 관리 패널의 '{0}' 탭).": "Update the server to the same version too (the '{0}' tab of the control panel on the server PC).",
 "아직 올라온 새 버전이 없어요": "No new version has been released yet",
 "업데이트 받는 중": "Downloading update",
 "업데이트 파일을 준비하는 중이에요…": "Preparing the update files...",
 "업데이트하려고 다시 시작할게요…": "Restarting to update...",
 "이 업데이트 파일이 온전한지 확인할 방법이 없어요. 그래도 설치할까요?": "There's no way to check that this update file is intact. Install it anyway?",
 "최신 버전이에요": "You're up to date"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c4cd_t2_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `client: 18개 채움`, `[]`, `OK`.

- [ ] **Step 6: 정적 게이트 기준치 줄이기**

옛 업데이트 글이 사라져 기준치 6건(합니다체)이 고쳐졌다:

```powershell
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
```

Expected: 첫 실행 종료 코드 1 — `고쳐짐(기준치에서 지운다 — --prune): …` 6줄, `위반 115건 · 기준치 116건 · 예외 5건 · 새 위반 0 · 고쳐짐 6`; `--prune` → `기준치 −6 · 예외 −0 → 기준치 110건`; 다시 → `위반 115건 · 기준치 110건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`. 새 위반이 나오면 멈추고 그 문구(또는 채움의 영어)를 고친다.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/AboutText.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/AboutText.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/UpdateTabModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/UpdateFlowModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ReleaseFeed.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/DetailToggleModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Diagnostics/DebugTabModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/AboutTextTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/AboutTextTests.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Intro/UpdateTabModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/UpdateFlowModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ReleaseFeedTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/DetailToggleModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Diagnostics/DebugTabModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 업데이트·도움말·정보·개발자 도구 탭 순수 쪽 — 업데이트 확인 실패는 쉬운 말 둘('아직 올라온 새 버전이 없어요' — 404·이 앱의 zip이 없는 릴리스, '새 버전 정보를 가져오지 못했어요')과 원문은 UpdateTabView.Detail, 서버 버전 안내(관리 패널 '업데이트'), 업데이트 창 글 해요체·[바뀐 점 보기 ↗], ReleaseFeed의 zip 없음 알림, DetailToggleModel.FoldHeader, 개발자 도구 빈 기록·경고 글, 검사 인자 -guidebuiltin, 트레이 '도움말'·'정보', 정보 탭 글(Layout/AboutText — 이름과 버전·소개·링크 넷), 순수 글 내보내기, 번역 표 sync, 정적 게이트 기준치 116 → 110 — 스펙 2026-10-16 character-app-ui §3-8·§5·§14, 캐릭터 앱 C4d

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다.

---

### Task 3: 글자 표 — 서버 연결·일반·잠금·업데이트·정보·개발자 도구 탭 씬 글자, 씬 베이크 한 번, 관리 패널의 같은 이름 둘

스펙 §3-5~§3-8·§5·§13. 씬은 손으로 고치지 않는다 — 글자 표 하나를 고치고 베이커를 한 번 돈다(베이커 코드는 단계 하나만 더한다 — 아래 ⑤; 나머지는 C3·C4a·C4b가 만든 씬 글자·카드 머리·드롭다운 선택지·행 라벨 단계가 이 표의 새 줄을 그대로 굽는다). `Settings/SettingsLayoutSpec`: ① 씬 글자 49곳(`SceneTexts` — 옛 글이 지금 씬 글과 같아야 굽는다, 아니면 베이커가 멈춘다): 서버 연결 9(칸 이름 '서버 주소'·'접속 코드'·'포트 번호', 빈칸 안내 둘, 접속 코드 안내(런타임 `AccessTokenRules.DefaultHint`와 같은 글 — 새 `SceneTextSourcesTests`가 지킨다), 상태 줄 첫 글 '확인 중…'(런타임 첫 글 `ServerCauseModel.CheckingLine`과 같다), 그래픽카드 카드 기다림 글(런타임 `GpuCardFormat.WaitingForServer`와 같다), [서버 다시 시작]), 일반 10(창 크기 줄·시작할 때 둘·리얼톡 세부 셋·읽어 줄 알림·감정 상태 함께 보내기·'설정 초기화' 줄과 확인 카드 세 줄), 잠금 11(화면 잠그기·[잠그기]·앱을 켤 때 잠그기·확인 카드 글과 [잠그기]·비밀번호 바꾸기 카드의 칸 이름 둘·빈칸 안내 셋·[바꾸기]), 쓰지 않는 옛 팝업 둘(`Dimmers/AlartDimmerReset`·`AlartDimmerLock` — 탭 안 확인 카드로 바뀐 뒤 옛 베이커의 복제 원본으로만 남았다, 화면에 나오지 않는다)의 본문 비우기, 업데이트 7(옛 `UpdateTabBaker`가 구운 줄 이름·버튼 — 관리 패널 업데이트 탭과 같은 이름), 정보 2(라이선스 두 줄 — 관리 패널 정보 탭과 같은 뜻, 개발자 표기 "개발: 멜리사J (MelissaJSM)"), 개발자 도구 8(카드 '앱 기록', 거르기 넷, '화면 영역'·'마우스 아래 부위', 기록 칸의 자리 글 비우기 — 탭이 보일 때마다 런타임이 다시 쓴다); ② 카드 머리 5(`Pages` — '서버 다시 시작'·'창 크기'·'알림 읽어 주기'·'내 감정'·'비밀번호 바꾸기'); ③ 드롭다운 선택지 2(`DropdownOptions` — 화면 읽는 해상도 낮음·보통·높음·최고, 읽어 줄 알림 끔·Windows 알림·카카오톡 + Windows 알림 — 자리(저장값)는 그대로); ④ 행 라벨 1(`RowLabels` — '캡처에 캐릭터·창 포함'); ⑤ 글 칸 너비 1(새 표 `LabelWidths` — 일반 탭 '마이크·리얼톡을 지난번 상태로 켜기' 라벨 칸 290 → 520px: 계획 확인의 실빌드 그림에서 새 이름이 옛 칸에 한 줄로 들어가지 않아 한글 글자 사이로 '…상태로 켜' / '기'로 갈라졌다 — 같은 '시작할 때' 카드 인사 행의 칸과 같게. `Editor/SettingsLayoutBaker`에 그 단계(3-2b)와 SelfCheck 한 줄을 더한다). 옛 탭 베이커(`UpdateTabBaker`·`DebugTabBaker`·`ServerFeatureUiBaker` — 머리 주석에 '재실행 금지')는 돌리지 않는다. 같은 커밋에 관리 패널의 캐릭터 앱 화면 표(`client_screens.js` — 관리 패널이 "캐릭터 앱 설정 창 '서버 연결' 탭의 '서버 주소' 칸" 꼴로 부르는 이름)의 두 이름을 새 칸 이름으로 맞춘다(관리 패널 정적 테스트가 그 영어를 캐릭터 앱 번역 표와 견준다).

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs`, `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs`(글 칸 너비 단계), `OpenMascotAI_Client/Assets/Scenes/MainScene.unity`(베이커), `OpenMascotAI_Server/Ui/web/js/client_screens.js`, `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `OpenMascotAI_Server/Ui/web/i18n/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs`, `…/Settings/SettingLevelsTests.cs`, 새 `…/UiText/SceneTextSourcesTests.cs` (+ `.meta`)

- [ ] **Step 1: 실패하는 테스트 작성**

표 테스트(새 글자 49곳이 각 탭 페이지 안에서만·한 자리에 한 번, 머리 다섯·선택지 둘·행 라벨·글 칸 너비(이름을 바꾸는 그 자리 하나만 520), 옛 '설정을 처음 상태로 되돌립니다'·'알림 설정'·'서버 재부팅' 글 갈래 고침)와 씬 테스트(베이크 뒤 씬에 새 글·머리·선택지가 있고 옛 글이 없다 — 쓰지 않는 옛 팝업 `LockPasswordChange`의 '비밀번호 변경'·'변경'과 꺼진 옛 제목 오브젝트의 덮어쓰기 값은 그대로 남아 보지 않는다), 단계 표의 지금 모습(서버 연결·일반·잠금·업데이트 줄 — 이 계획은 분류를 바꾸지 않는다):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — «Assert.That(SettingsLayoutSpec.SceneText»:

바꾸기 전:
```csharp
            Assert.That(SettingsLayoutSpec.SceneTexts.Count, Is.EqualTo(5 + 30 + 8), "배지 5 + 캐릭터·그래픽 30 + 소리·마이크·자비스 8 — 다른 탭의 글은 그 탭의 단계에서");
```
바꾼 뒤:
```csharp
            Assert.That(SettingsLayoutSpec.SceneTexts.Count, Is.EqualTo(5 + 30 + 8 + 32 + 17),
                "배지 5 + 캐릭터·그래픽 30 + 소리·마이크·자비스 8 + 서버 연결·일반·잠금과 옛 팝업 둘 32(C4c) + 업데이트·정보·개발자 도구 17(C4d)");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — «Assert.That(SettingsLayoutSpec.HeaderOf(»:

바꾸기 전:
```csharp
            Assert.That(SettingsLayoutSpec.HeaderOf("NotificationFilterCard"), Is.EqualTo("알림 설정"));
            Assert.That(SettingsLayoutSpec.HeaderOf("RebootCard"), Is.EqualTo("서버 재부팅"));
```
바꾼 뒤:
```csharp
            Assert.That(SettingsLayoutSpec.HeaderOf("NotificationFilterCard"), Is.EqualTo("알림 읽어 주기"), "옛 '알림 설정'(캐릭터 앱 C4c)");
            Assert.That(SettingsLayoutSpec.HeaderOf("RebootCard"), Is.EqualTo("서버 다시 시작"), "옛 '서버 재부팅' — 용어 사전 '다시 시작'(캐릭터 앱 C4c)");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — «foreach (var header in new[] { "말풍선·입력",»:

바꾸기 전:
```csharp
            foreach (var header in new[] { "말풍선·입력", "시작할 때", "리얼톡", "알림 설정", "서버 재부팅", SettingsLayoutSpec.CaptureVisibleLabel })
```
바꾼 뒤:
```csharp
            // 알림·서버 다시 시작 머리와 캡처 줄 이름은 캐릭터 앱 C4c가 바꿨다(옛 '알림 설정'·'서버 재부팅'·'캡처에 캐릭터·UI 포함')
            foreach (var header in new[] { "말풍선·입력", "시작할 때", "리얼톡", SettingsLayoutSpec.NotificationHeader, SettingsLayoutSpec.RebootHeader, SettingsLayoutSpec.CaptureVisibleLabel })
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — «SettingsLayoutSpec.CallHeader, SettingsL»:

바꾸기 전:
```csharp
                                SettingsLayoutSpec.CallHeader, SettingsLayoutSpec.VadHeader })   // 소리·마이크 탭 머리 둘(캐릭터 앱 C4b)
```
바꾼 뒤:
```csharp
                                SettingsLayoutSpec.CallHeader, SettingsLayoutSpec.VadHeader,   // 소리·마이크 탭 머리 둘(캐릭터 앱 C4b)
                                SettingsLayoutSpec.RebootHeader, SettingsLayoutSpec.WindowScaleHeader, SettingsLayoutSpec.NotificationHeader,
                                SettingsLayoutSpec.EmotionHeader, SettingsLayoutSpec.PasswordHeader })   // 서버 연결·일반·잠금 탭 머리 다섯(캐릭터 앱 C4c)
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — `MonitoringContent` 근처:

바꾸기 전:
```csharp
            Assert.That(texts.Count(t => t == "설정을 처음 상태로 되돌립니다"), Is.EqualTo(1), "행 템플릿 자리 글 셋을 비우면 '설정 초기화' 줄 하나만 남는다");
```
바꾼 뒤:
```csharp
            Assert.That(texts.Count(t => t == "설정을 처음 상태로 되돌립니다"), Is.EqualTo(0), "행 템플릿 자리 글 셋(C4b)과 '설정 초기화' 줄(C4c — 해요체)을 모두 바꿨다");
        }

        // ── 서버 연결·일반·잠금 탭(캐릭터 앱 C4c — 스펙 2026-10-16 §3-5·§3-6·§3-7·§5) ──────────────────────────
        const string MonitoringContent = "SettingPanel/ContentArea/Monitoring/Viewport/Content/", EtcContent = "SettingPanel/ContentArea/Etc/Viewport/Content/",
                     LockContent = "SettingPanel/ContentArea/Lock/Viewport/Content/";
        const string UpdateContent = "SettingPanel/ContentArea/Update/Viewport/Content/", AboutContent = "SettingPanel/ContentArea/About/Viewport/Content/",
                     DebugContent = "SettingPanel/ContentArea/Debug/Viewport/Content/";

        static string ToOf(string from) => SettingsLayoutSpec.SceneTexts.Single(t => t.From == from).To;

        [Test]
        public void SceneTexts_ServerGeneralLockTabs_ChangeOnlyTheirOwnPages()
        {
            var c4c = SettingsLayoutSpec.SceneTexts.Where(t => !IsBadge(t) && (t.Path.StartsWith(MonitoringContent) || t.Path.StartsWith(EtcContent)
                                                                             || t.Path.StartsWith(LockContent) || t.Path.StartsWith("Dimmers/"))).ToList();
            Assert.That(c4c.Count, Is.EqualTo(32), "서버 연결 9 + 일반 10 + 잠금 11 + 쓰지 않는 옛 팝업 본문 2");
            Assert.That(c4c.Select(t => t.Path).Distinct().Count(), Is.EqualTo(c4c.Count), "한 자리를 두 번 바꾸지 않는다");
            foreach (var (path, oldText, newText) in c4c)
                Assert.That(newText, Is.Not.EqualTo(oldText), path);
            // 스펙 §3-5·§5-3 — 관리 패널이 가리키는 칸 이름(client_screens.js serverIp·autostart와 같은 말)
            Assert.That(ToOf("서버 IP"), Is.EqualTo("서버 주소"));
            Assert.That(ToOf("시작 시 자동 실행"), Is.EqualTo("Windows를 켜면 함께 켜기"));
            Assert.That(ToOf("고유 IP 입력"), Is.EqualTo("비워 두면 이 컴퓨터"));
            Assert.That(ToOf("포트 번호 입력"), Is.EqualTo("비워 두면 3545"));
            Assert.That(ToOf("서버 포트 번호"), Is.EqualTo(SettingLevels.NoticePort), "숨긴 값 알림 이름과 같은 말");
            Assert.That(ToOf("접속 토큰"), Is.EqualTo("접속 코드"));
            Assert.That(ToOf("서버 재부팅"), Is.EqualTo(SettingsLayoutSpec.RebootHeader), "버튼 글 = 카드 머리");
            Assert.That(ToOf("사용자 감정 분석"), Is.EqualTo(SettingLevels.NoticeEmotion), "숨긴 값 알림 이름과 같은 말");
            Assert.That(ToOf("잠금 활성화"), Is.EqualTo("잠그기"));
            Assert.That(ToOf("잠금"), Is.EqualTo("잠그기"), "확인 카드 버튼도 동사");
            Assert.That(ToOf("변경"), Is.EqualTo("바꾸기"));
            var reset = c4c.Single(t => t.Path.EndsWith(SettingsLayoutSpec.ResetConfirmCardId + "/Notice")).To;
            Assert.That(reset, Does.StartWith("설정을 처음 상태로 되돌릴까요? 되돌린 뒤 앱이 다시 시작돼요.").And.Contains("캐릭터 앱 설정").And.Not.Contains("클라이언트"));
            // 쓰지 않는 옛 팝업 둘(지금은 탭 안 확인 카드)의 본문은 비운다 — 번역 표·문구 게이트에 옛 합니다체가 남지 않게
            Assert.That(c4c.Where(t => t.Path.StartsWith("Dimmers/")).Select(t => t.To), Is.EqualTo(new[] { "", "" }));
            foreach (var (path, _, newText) in c4c)
            {
                StringAssert.DoesNotContain("니다", newText, path + " — 해요체");
                StringAssert.DoesNotContain("토큰", newText, path);
            }
        }

        [Test]
        public void SceneTexts_UpdateAboutDeveloperTabs_ChangeOnlyTheirOwnPages()
        {
            var c4d = SettingsLayoutSpec.SceneTexts.Where(t => t.Path.StartsWith(UpdateContent) || t.Path.StartsWith(AboutContent)
                                                               || t.Path.StartsWith(DebugContent)).ToList();
            Assert.That(c4d.Count, Is.EqualTo(17), "업데이트 7 + 정보 2 + 개발자 도구 8");
            Assert.That(c4d.Select(t => t.Path).Distinct().Count(), Is.EqualTo(c4d.Count));
            foreach (var (path, oldText, newText) in c4d)
                Assert.That(newText, Is.Not.EqualTo(oldText), path);
            Assert.That(ToOf("최신 버전 확인"), Is.EqualTo("새 버전 확인"), "관리 패널 업데이트 탭과 같은 이름");
            Assert.That(ToOf("변경 내용 보기"), Is.EqualTo("바뀐 점 보기 ↗"));
            Assert.That(ToOf("시작할 때 업데이트 확인"), Is.EqualTo("앱을 켤 때 새 버전 확인"));
            Assert.That(ToOf("- 닉네임 : 멜리사J"), Is.EqualTo("개발: 멜리사J (MelissaJSM)"), "관리 패널 정보 탭과 같은 개발자 표기");
            Assert.That(ToOf("로그"), Is.EqualTo("앱 기록"), "대화 기록 창이 아니라 앱 기록(스펙 §6)");
            Assert.That(c4d.Where(t => t.Path.Contains("/FilterRow/")).Select(t => t.To), Is.EqualTo(new[] { "자세히", "일반", "경고", "오류" }));
            Assert.That(ToOf("화면 바운즈"), Is.EqualTo("화면 영역"));
            Assert.That(ToOf("히트 파츠"), Is.EqualTo("마우스 아래 부위"));
            foreach (var (path, _, newText) in c4d)
                StringAssert.DoesNotContain("니다", newText, path + " — 해요체");
        }

        [Test]
        public void ServerGeneralLockHeadersAndOptions_FollowTheSpec()
        {
            Assert.That(SettingsLayoutSpec.HeaderOf("WindowScaleCard"), Is.EqualTo("창 크기"));
            Assert.That(SettingsLayoutSpec.HeaderOf("EmotionAnalysisCard"), Is.EqualTo("내 감정"));
            Assert.That(SettingsLayoutSpec.HeaderOf(SettingsLayoutSpec.PasswordCardId), Is.EqualTo("비밀번호 바꾸기"));
            Assert.That(SettingsLayoutSpec.HeaderOf("ConnectionCard"), Is.Null, "'서버 연결 설정'은 그대로");
            Assert.That(SettingsLayoutSpec.HeaderOf("LanguageCard"), Is.Null, "'언어 (Language)'는 그대로");
            // 선택지는 글만 바뀐다 — 저장값은 자리(알림)와 옛 영어 이름(해상도 — Settings/GeneralTabModel.PixelValues)
            Assert.That(SettingsLayoutSpec.DropdownOptions["RealtimePixel"], Is.EqualTo(new[] { "낮음", "보통", "높음", "최고" }));
            Assert.That(SettingsLayoutSpec.DropdownOptions["RealtimePixel"].Length, Is.EqualTo(GeneralTabModel.PixelValues.Length));
            Assert.That(SettingsLayoutSpec.DropdownOptions["AlertNotification"], Is.EqualTo(new[] { "끔", "Windows 알림", "카카오톡 + Windows 알림" }));
            Assert.That(SettingsLayoutSpec.RowLabels["IsCaptureVisible"].To, Is.EqualTo("캡처에 캐릭터·창 포함"));
        }

        [Test]
        public void LabelWidths_WidenOnlyTheRestoreRowLabelToTheGreetingRow()
        {
            // 실빌드 확인(캐릭터 앱 C4c): 새 이름 '마이크·리얼톡을 지난번 상태로 켜기'가 옛 칸(290px)에서 '…켜' / '기'로 갈라졌다 — 그 글 칸만, 이름을 바꾸는
            // 바로 그 자리(SceneTexts의 경로)를 같은 카드 인사 행의 칸(520px)만큼 넓힌다
            var restore = SettingsLayoutSpec.SceneTexts.Single(t => t.To == SettingsLayoutSpec.RestoreLastStateLabel).Path;
            Assert.That(SettingsLayoutSpec.LabelWidths, Is.EqualTo(new[] { (restore, 520f) }));
        }

        [Test]
        public void MainScene_HasNoOldServerGeneralLockUpdateAboutDeveloperTexts()
        {
            // 캐릭터 앱 C4c·C4d — 베이크 뒤 씬 어디에도 남지 않는 옛 글. 옛 머리 '사용자 감정인식 설정'·'서버 그래픽카드 상태 확인'·'서버 상태 확인' 등은 지운 옛 제목
            // 오브젝트(*Title — 비활성)의 덮어쓰기 값에 남아 보지 않는다. 같은 낱말이 다른 곳의 자리 글인 '잠금'·'로그'·'변경'도 뺐다.
            var texts = AllSceneStrings();
            var old = new[]
            {
                "서버 IP", "고유 IP 입력", "접속 토큰", "다른 컴퓨터의 서버에 접속할 때만 넣어요. 관리 패널에서 만든 토큰을 붙여 넣으세요.", "서버 포트 번호", "포트 번호 입력",
                "확인중..", "서버 연결 후 표시됩니다", "서버 재부팅", "창 배율", "설정·로그·매핑 창과 우클릭 메뉴", "시작 시 자동 실행", "시작할 때 마지막 상태로 켜기",
                "분석 해상도", "전송 간격", "캡처 디스플레이", "캡처에 캐릭터·UI 포함", "알림 설정", "알림 감지", "사용자 감정 분석", "Low", "Medium", "Ultra",
                "윈도우", "카톡+윈도우", "잠금을 활성화합니다. 해제하려면 비밀번호가 필요합니다.", "잠금 활성화", "부팅 시 잠금", "화면 잠금", "현재 비밀번호",
                "초기 비밀번호는 3545 입니다.", "신규 비밀번호를 입력하세요.", "새 비밀번호 확인", "다시한번 입력해주세요.", "잠금을 활성화 합니다.",
                "리셋 하시겠습니까?\n리셋 완료 후 자동 재시작\n됩니다.", "GitHub에서 최신 릴리스를 조회합니다", "최신 버전 확인", "이번 릴리스에서 바뀐 점을 봅니다",
                "변경 내용 보기", "시작할 때 업데이트 확인", "내려받아 적용하고 다시 시작합니다", "현재 버전",
                "해당 프로젝트는 MIT 라이선스의 영향을 받으며 일부 라이브러리는 다른 라이선스의 영향을 받습니다.", "- 닉네임 : 멜리사J",
                "Verbose", "Warn", "화면 바운즈", "히트 파츠", "(로그 없음)",
            };
            var left = old.Where(t => texts.Contains(t)).Concat(texts.Where(t => t.StartsWith("설정을 처음 상태로 되돌립니다. 되돌린 뒤"))).ToArray();
            Assert.That(left, Is.Empty, "옛 글이 씬에 남아 있다(베이커 미실행 또는 옛 탭 베이커 재실행): " + string.Join(", ", left));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs` — `SoundMicTab_BasicRowsAndAdvancedNumbers` 근처:

바꾸기 전:
```csharp
        [Test]
        public void SoundMicTab_BasicRowsAndAdvancedNumbers()
```
바꾼 뒤:
```csharp
        [Test]
        public void ServerGeneralLockUpdateTabs_FollowTheSpecLevels()
        {
            // 캐릭터 앱 C4c·C4d(스펙 2026-10-16 §3-5~§3-8) 분류 확정 — 이 단계는 단계 표를 바꾸지 않는다(C1·C2가 넣은 단계가 스펙 표와 같다). [서버 설정 적용]의 숨김은 C5.
            foreach (var id in new[]
            {
                "Monitoring/ConnectionCard/IP", "Monitoring/ConnectionCard/AccessToken", "Monitoring/ConnectionCard/AccessTokenHint", "Monitoring/StatusCard/Status",
                "Etc/LanguageCard/UiLanguage", "Etc/WindowScaleCard/WindowScale", "Etc/StartupCard/IsLaunchOnStartup", "Etc/StartupCard/IsRestoreLastState",
                "Etc/StartupCard/IsDailyGreeting", "Etc/RealTalkCard/SpeakLevel", "Etc/NotificationFilterCard/AlertNotification", "Etc/DoNotDisturbCard/DndScheduleToggle",
                "Etc/DoNotDisturbCard/DndHint", "Etc/HotkeyCard", "Etc/ResetCard/ResetRow", "Etc/ResetConfirmCard",
                "Lock/Card/LockOnRow", "Lock/Card/BootingLockSwitch", "Lock/ConfirmCard", "Lock/PasswordCard/NowPasswordPanel", "Lock/PasswordCard/PasswordApplyRow",
                "Update/Card/CheckRow", "Update/Card/ReleaseNotesRow", "Update/Card/IsUpdateCheckOnStartup", "Update/Card/UpdateNowRow",
            })
                Assert.That(SettingLevels.Find(id)?.Level, Is.EqualTo(SettingLevel.Basic), id);
            foreach (var id in new[]
            {
                "Monitoring/ConnectionCard/ServerPort", "Monitoring/GpuCard", "Monitoring/RebootCard", "Monitoring/RebootConfirmCard",
                "Etc/RealTalkCard/RealtimePixel", "Etc/RealTalkCard/minSendInterval", "Etc/RealTalkCard/CaptureMonitor", "Etc/RealTalkCard/IsRealTalkLookup",
                "Etc/RealTalkCard/IsCaptureVisible", "Etc/NotificationFilterCard/NotiAllowRow", "Etc/NotificationFilterCard/NotiHint", "Etc/EmotionAnalysisCard/Emotion",
            })
                Assert.That(SettingLevels.Find(id)?.Level, Is.EqualTo(SettingLevel.Advanced), id);
            Assert.That(SettingLevels.Find("Monitoring/ConnectionCard/IP/MyIPViewButton").Level, Is.EqualTo(SettingLevel.Hidden), "MyIP — 결정 3");
            Assert.That(SettingLevels.TryGetPageLevel("Debug", out var debug) && debug == SettingLevel.Advanced, Is.True, "개발자 도구 = 고급 전용");
            Assert.That(SettingLevels.TryGetPageLevel("Guide", out var guide) && guide == SettingLevel.Basic, Is.True);
            Assert.That(SettingLevels.TryGetPageLevel("About", out var about) && about == SettingLevel.Basic, Is.True);
            Assert.That(SettingLevels.CardLevel("Etc", "EmotionAnalysisCard", _ => true, out var emotion) && emotion == SettingLevel.Advanced, Is.True,
                "'내 감정' 카드는 통째로 고급 — 런타임 안내 줄(ViewRow_EmotionHint)도 카드와 함께 숨는다");
        }

        [Test]
        public void SoundMicTab_BasicRowsAndAdvancedNumbers()
```

씬 글과 런타임 글이 같아야 하는 넷(접속 코드 안내·상태 줄 첫 글·그래픽카드 기다림 글·[바뀐 점 보기 ↗]) — 런타임이 덮어쓰는 글을 표와 따로 고치다 어긋나지 않게:

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/SceneTextSourcesTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/UiText/SceneTextSourcesTests.cs
// 씬에 구운 자리 글과 런타임이 같은 자리에 다시 쓰는 글이 같은 원문인지(캐릭터 앱 C4c·C4d, 스펙 2026-10-16 character-app-ui §2-5·§3-5·§3-8) — 씬 글자 표
// (Settings/SettingsLayoutSpec)는 순수 어셈블리 Settings에 있어 다른 어셈블리의 상수를 부를 수 없다. 그래서 같은 글을 두 곳에 적고 여기서 맞춘다(한국어 원문 —
// 번역 키가 같으면 영어도 같다). 이 테스트 어셈블리는 Settings·Server.Protocol·Intro·Layout을 함께 참조한다.
// EN: The baked placeholder text and the runtime text written over it must be the same source string (the scene table cannot
//     reference the other pure assemblies, so both keep the literal and this test pins them together).
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;
using OpenMascotAI.Intro;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Server.Protocol;
using OpenMascotAI.Settings;

namespace OpenMascotAI.UiText.Tests
{
    public class SceneTextSourcesTests
    {
        [SetUp]
        public void SetUp() => Loc.ResetForTests();   // 한국어 원문끼리 견준다

        [Test]
        public void BakedPlaceholders_MatchTheRuntimeText()
        {
            Assert.That(SettingsLayoutSpec.AccessCodeHint, Is.EqualTo(AccessTokenRules.DefaultHint), "접속 코드 안내 — AccessTokenRow가 늘 다시 쓴다");
            Assert.That(SettingsLayoutSpec.StatusCheckingText, Is.EqualTo(ServerCauseModel.CheckingLine), "상태 줄 첫 글 — ServerClient가 기동 때 쓴다");
            Assert.That(SettingsLayoutSpec.GpuWaitingText, Is.EqualTo(GpuCardFormat.WaitingForServer), "그래픽카드 카드 기다림 글 — SaveController가 다시 쓴다");
            Assert.That(SettingsLayoutSpec.NotesButtonLabel, Is.EqualTo(UpdateFlowModel.NotesLabel), "[바뀐 점 보기 ↗] — 업데이트 탭(씬)과 업데이트 창(코드)이 같은 이름");
        }

        [Test]
        public void PanelScreenNames_InTheAccessCodeHint_FollowPanelScreens()
        {
            // 접속 코드 안내의 관리 패널 화면 이름은 PanelScreens.Devices와 같은 말(Server.Protocol은 Intro를 참조하지 않아 글로 둔다)
            StringAssert.Contains("'" + PanelScreens.Devices + "'", AccessTokenRules.DefaultHint);
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/SceneTextSourcesTests.cs.meta`

```text
fileFormatVersion: 2
guid: 47dadbf85ab847c9a88c8cc7cf997851
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Settings.Tests.SettingLevelsTests|OpenMascotAI.Layout.Tests.SceneFontScaleTests|OpenMascotAI.UiText.Tests.SceneTextSourcesTests", "-testResults", "$Proj\Logs\c4cd_t3_red.xml", "-logFile", "$Proj\Logs\c4cd_t3_red.log")
Show-CompileErrors "$Proj\Logs\c4cd_t3_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0117`(`'SettingsLayoutSpec'에는 'AccessCodeHint'에 대한 정의가 포함되어 있지 않습니다.` 꼴 — `'StatusCheckingText'`·`'GpuWaitingText'`·`'NotesButtonLabel'`·`'WindowScaleHeader'`·`'EmotionHeader'`·`'PasswordHeader'`·`'RestoreLastStateLabel'`·`'LabelWidths'`). 첫 오류 묶음에서 멈추면 일부 이름만 나온다.

- [ ] **Step 3: 글자 표**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «// 떼어 낸다)·행 안 버튼 옮기기(ButtonMoves)·캐릭터·그래»:

바꾸기 전:
```csharp
// 떼어 낸다)·행 안 버튼 옮기기(ButtonMoves)·캐릭터·그래픽 탭 글자(캐릭터 앱 C4a)·소리·마이크 탭 글자와 받기 프리팹 글자(캐릭터 앱 C4b)를 갖는다. 자비스는 코드가 행을
```
바꾼 뒤:
```csharp
// 떼어 낸다)·행 안 버튼 옮기기(ButtonMoves)·캐릭터·그래픽 탭 글자(캐릭터 앱 C4a)·소리·마이크 탭 글자와 받기 프리팹 글자(캐릭터 앱 C4b)·서버 연결·일반·잠금 탭
// 글자(캐릭터 앱 C4c)·업데이트·정보·개발자 도구 탭 글자(캐릭터 앱 C4d — 그 세 페이지는 카드 순서를 이 표가 갖지 않고 글자만)를 갖는다. 자비스는 코드가 행을
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `NotificationHeader` 근처:

바꾸기 전:
```csharp
        /// <summary>기타 탭 통합 카드 — 알림 감지·필터.</summary>
        public const string NotificationHeader = "알림 설정";   // loc-key — "알림"은 경고창 머리(Notice)와 번역 키를 공유해 피한다
        /// <summary>서버 탭 — 상태 카드에서 떼어 낸 재부팅 카드.</summary>
        public const string RebootHeader = "서버 재부팅";   // loc-key
        /// <summary>리얼톡 카드로 옮긴 캡처 포함 토글의 행 라벨 — "화면 캡처 설정" 머리글이 없어져 "캐릭터·UI 포함"만으로는 뜻이 모호하다.</summary>
        public const string CaptureVisibleLabel = "캡처에 캐릭터·UI 포함";   // loc-key
```
바꾼 뒤:
```csharp
        /// <summary>일반 탭 통합 카드 — 알림 읽어 주기·거르기(옛 '알림 설정' — 캐릭터 앱 C4c, 스펙 §3-6).</summary>
        public const string NotificationHeader = "알림 읽어 주기";   // loc-key — "알림"은 경고창 머리(Notice)와 번역 키를 공유해 피한다
        /// <summary>서버 연결 탭 — 상태 카드에서 떼어 낸 다시 시작 카드(옛 '서버 재부팅' — 용어 사전 '다시 시작', 캐릭터 앱 C4c). 그 카드의 버튼 글도 같은 말이다.</summary>
        public const string RebootHeader = "서버 다시 시작";   // loc-key
        /// <summary>리얼톡 카드로 옮긴 캡처 포함 토글의 행 라벨 — "화면 캡처 설정" 머리글이 없어져 "캐릭터·UI 포함"만으로는 뜻이 모호하다. 'UI' 대신 '창'(캐릭터 앱 C4c).</summary>
        public const string CaptureVisibleLabel = "캡처에 캐릭터·창 포함";   // loc-key
        /// <summary>그 행의 C2가 구운 글(비교용 원문 — RowLabels의 옛 글).</summary>
        const string OldCaptureVisibleLabel = "캡처에 캐릭터·UI 포함";   // loc-ignore — 옛 글자는 비교용 원문
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `VadDownloadButton` 근처:

바꾸기 전:
```csharp
        public const string VadDownloadButton = "받기";   // loc-key

        // 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-2)으로 옛 탭이 합친 탭의 카드가 된 이름 — 베이커가 옮기며 붙이고, 트레이·자비스가 그 카드로 스크롤한다.
        /// <summary>'비밀번호 바꾸기' 카드 — 옛 비밀번호 탭의 카드를 잠금 탭으로 옮긴 이름.</summary>
```
바꾼 뒤:
```csharp
        public const string VadDownloadButton = "받기";   // loc-key

        // 서버 연결·일반·잠금 탭 글자(캐릭터 앱 C4c — 스펙 2026-10-16 character-app-ui §3-5·§3-6·§3-7·§5). 씬 TMP 본문이 되므로 번역 키다.
        /// <summary>서버 연결 — 서버 주소 칸 이름(옛 '서버 IP' — 관리 패널 client_screens.js serverIp와 같은 말, 영어 Server address).</summary>
        public const string ServerAddressLabel = "서버 주소";   // loc-key
        /// <summary>서버 연결 — 서버 주소 빈칸 안내(옛 '고유 IP 입력' — 비워 두면 이 컴퓨터의 서버).</summary>
        public const string ServerAddressPlaceholder = "비워 두면 이 컴퓨터";   // loc-key
        /// <summary>서버 연결 — 접속 코드 칸 이름(옛 '접속 토큰' — 용어 사전). GUI/SettingsUi/AccessTokenRow.LabelText가 이 값을 쓴다.</summary>
        public const string AccessCodeLabel = "접속 코드";   // loc-key
        /// <summary>서버 연결 — 접속 코드 줄 아래 안내. 런타임 AccessTokenRow가 Server/Protocol/AccessTokenRules.DefaultHint로 늘 다시 쓴다 — 같은 글(UiText/SceneTextSourcesTests).</summary>
        public const string AccessCodeHint = "다른 컴퓨터의 서버에 붙을 때만 넣어요. 서버 PC 관리 패널 '기기 연결'에서 만든 코드를 붙여 넣으세요.";   // loc-key
        /// <summary>서버 연결 — 포트 칸 이름(옛 '서버 포트 번호' — 고급, 숨긴 값 알림 이름 SettingLevels.NoticePort와 같은 말).</summary>
        public const string PortLabel = "포트 번호";   // loc-key
        /// <summary>서버 연결 — 포트 빈칸 안내(옛 '포트 번호 입력').</summary>
        public const string PortPlaceholder = "비워 두면 3545";   // loc-key
        /// <summary>서버 연결 — 상태 줄 첫 글(옛 '확인중..'). 런타임이 기동 때 같은 글(Intro/Model/ServerCauseModel.CheckingLine)로 쓴다.</summary>
        public const string StatusCheckingText = "확인 중…";   // loc-key
        /// <summary>서버 연결 — 그래픽카드 카드(고급)의 기다림 글(옛 '서버 연결 후 표시됩니다'). 런타임은 Layout/GpuCardFormat.WaitingForServer — 같은 글.</summary>
        public const string GpuWaitingText = "서버에 연결되면 보여요";   // loc-key
        /// <summary>일반 — 창 크기 카드 머리(옛 '창 배율').</summary>
        public const string WindowScaleHeader = "창 크기";   // loc-key
        /// <summary>일반 — 창 크기 줄 이름(옛 '설정·로그·매핑 창과 우클릭 메뉴' — 창 이름은 C2가 바꾼 대화 기록·표정·모션 설정).</summary>
        public const string WindowScaleRowLabel = "설정·대화 기록·표정·모션 창과 우클릭 메뉴";   // loc-key
        /// <summary>일반 — 시작할 때: Windows를 켜면 함께 켜기(옛 '시작 시 자동 실행' — 관리 패널 client_screens.js autostart와 같은 말, 영어 Start with Windows).</summary>
        public const string LaunchOnStartupLabel = "Windows를 켜면 함께 켜기";   // loc-key
        /// <summary>일반 — 시작할 때: 마이크·리얼톡을 지난번 상태로 켜기(옛 '시작할 때 마지막 상태로 켜기' — 무엇이 되살아나는지 이름에).</summary>
        public const string RestoreLastStateLabel = "마이크·리얼톡을 지난번 상태로 켜기";   // loc-key
        /// <summary>일반 — 리얼톡 세부(고급): 화면 읽는 해상도(옛 '분석 해상도'). 선택지는 DropdownOptions — 저장값은 Settings/GeneralTabModel.PixelValues.</summary>
        public const string RealTalkPixelLabel = "화면 읽는 해상도";   // loc-key
        /// <summary>일반 — 리얼톡 세부(고급): 화면 보는 간격(옛 '전송 간격' — 값 글은 GeneralTabModel.IntervalLabel "10초").</summary>
        public const string RealTalkIntervalLabel = "화면 보는 간격";   // loc-key
        /// <summary>일반 — 리얼톡 세부(고급): 볼 화면(옛 '캡처 디스플레이').</summary>
        public const string CaptureMonitorLabel = "볼 화면";   // loc-key
        /// <summary>일반 — 알림 읽어 주기 카드의 고르기 줄(옛 '알림 감지'). 선택지는 DropdownOptions(끔·Windows 알림·카카오톡 + Windows 알림).</summary>
        public const string NotificationRowLabel = "읽어 줄 알림";   // loc-key
        /// <summary>일반 — '내 감정' 카드 머리(옛 '사용자 감정인식 설정' — 고급 카드).</summary>
        public const string EmotionHeader = "내 감정";   // loc-key
        /// <summary>일반 — 감정 상태 함께 보내기(옛 '사용자 감정 분석' — 숨긴 값 알림 이름 SettingLevels.NoticeEmotion과 같은 말). 안내 줄은 런타임(GeneralTabLines).</summary>
        public const string EmotionRowLabel = "감정 상태 함께 보내기";   // loc-key
        /// <summary>일반 — 맨 아래 '설정 초기화' 카드의 줄(옛 '설정을 처음 상태로 되돌립니다' — 해요체).</summary>
        public const string ResetRowLabel = "설정을 처음 상태로 되돌려요";   // loc-key
        /// <summary>일반 — '설정 초기화' 확인 카드 글(스펙 §5-2 — 하려는 일·다시 시작·지워지는 것·남는 것, 세 줄).</summary>
        public const string ResetConfirmText = "설정을 처음 상태로 되돌릴까요? 되돌린 뒤 앱이 다시 시작돼요.\n지워지는 것: 이 PC의 캐릭터 앱 설정(서버 주소·그래픽·소리·마이크·잠금과 비밀번호·캐릭터 배치·자비스 허용과 '다시 묻지 않기' 목록)\n남는 것: 서버의 대화 기록·기억·서버 설정, 캐릭터 파일, 자비스 메모·타이머, 표시 언어";   // loc-key
        /// <summary>잠금 — 화면 잠그기 줄 이름(옛 '화면 잠금').</summary>
        public const string LockRowLabel = "화면 잠그기";   // loc-key
        /// <summary>잠금 — [잠그기](옛 [잠금 활성화]·확인 카드의 [잠금] — 버튼은 동사).</summary>
        public const string LockButtonLabel = "잠그기";   // loc-key
        /// <summary>잠금 — 앱을 켤 때 잠그기(옛 '부팅 시 잠금').</summary>
        public const string BootLockLabel = "앱을 켤 때 잠그기";   // loc-key
        /// <summary>잠금 — 확인 카드 글(옛 '잠금을 활성화합니다. 해제하려면 비밀번호가 필요합니다.').</summary>
        public const string LockConfirmText = "화면을 잠글까요? 풀려면 비밀번호가 필요해요.";   // loc-key
        /// <summary>잠금 — 비밀번호 바꾸기 카드 머리(옛 '비밀번호 변경').</summary>
        public const string PasswordHeader = "비밀번호 바꾸기";   // loc-key
        /// <summary>잠금 — 지금 비밀번호(옛 '현재 비밀번호').</summary>
        public const string NowPasswordLabel = "지금 비밀번호";   // loc-key
        /// <summary>잠금 — 지금 비밀번호 빈칸 안내(옛 '초기 비밀번호는 3545 입니다.' — 기본 비밀번호가 보이는 것은 2단계 잠금 보안, 문구만).</summary>
        public const string NowPasswordPlaceholder = "처음 비밀번호는 3545예요.";   // loc-key
        /// <summary>잠금 — 새 비밀번호 빈칸 안내(옛 '신규 비밀번호를 입력하세요.').</summary>
        public const string NewPasswordPlaceholder = "새 비밀번호를 넣어 주세요.";   // loc-key
        /// <summary>잠금 — 새 비밀번호 한 번 더(옛 '새 비밀번호 확인').</summary>
        public const string RePasswordLabel = "새 비밀번호 한 번 더";   // loc-key
        /// <summary>잠금 — 한 번 더 빈칸 안내(옛 '다시한번 입력해주세요.').</summary>
        public const string RePasswordPlaceholder = "한 번 더 넣어 주세요.";   // loc-key
        /// <summary>잠금 — [바꾸기](옛 [변경]).</summary>
        public const string PasswordApplyLabel = "바꾸기";   // loc-key

        // 업데이트·정보·개발자 도구 탭 글자(캐릭터 앱 C4d — 스펙 2026-10-16 character-app-ui §3-8·§5). 세 페이지는 옛 탭 베이커(UpdateTabBaker·DebugTabBaker —
        // 재실행 금지)와 손으로 만든 정보 카드가 구웠고 카드 순서를 이 표가 갖지 않는다 — 글자만 이 표(SceneTexts)로 바꾼다.
        /// <summary>업데이트 — 지금 버전 줄 이름(옛 '현재 버전' — 관리 패널 업데이트 탭과 같은 말).</summary>
        public const string CurrentVersionLabel = "지금 버전";   // loc-key
        /// <summary>업데이트 — 새 버전 확인 줄(옛 'GitHub에서 최신 릴리스를 조회합니다').</summary>
        public const string CheckRowLabel = "새 버전이 있는지 확인해요";   // loc-key
        /// <summary>업데이트 — [새 버전 확인](옛 [최신 버전 확인] — 관리 패널과 같은 이름).</summary>
        public const string CheckButtonLabel = "새 버전 확인";   // loc-key
        /// <summary>업데이트 — 바뀐 점 줄(옛 '이번 릴리스에서 바뀐 점을 봅니다').</summary>
        public const string NotesRowLabel = "이번 버전에서 바뀐 점을 봐요";   // loc-key
        /// <summary>업데이트 — [바뀐 점 보기 ↗](옛 [변경 내용 보기] — 업데이트 창의 Intro/Model/UpdateFlowModel.NotesLabel과 같은 글).</summary>
        public const string NotesButtonLabel = "바뀐 점 보기 ↗";   // loc-key
        /// <summary>업데이트 — 앱을 켤 때 새 버전 확인(옛 '시작할 때 업데이트 확인').</summary>
        public const string UpdateCheckOnStartupLabel = "앱을 켤 때 새 버전 확인";   // loc-key
        /// <summary>업데이트 — 지금 업데이트 줄(옛 '내려받아 적용하고 다시 시작합니다').</summary>
        public const string UpdateNowRowLabel = "받아서 적용하고 앱을 다시 시작해요";   // loc-key
        /// <summary>정보 — 라이선스 두 줄(옛 '해당 프로젝트는 MIT 라이선스의 영향을 받으며…' — 관리 패널 정보 탭의 라이선스 카드와 같은 뜻, 해요체).</summary>
        public const string AboutLicenseText = "OpenMascotAI는 MIT 라이선스로 공개해요 — 상업적으로 써도 되지만, 출처(개발자 표기)는 바꾸지 말고 그대로 밝혀야 해요.\n함께 쓰는 외부 라이브러리는 각자의 라이선스를 따라요.";   // loc-key
        /// <summary>정보 — 개발자 표기(옛 '- 닉네임 : 멜리사J' — 관리 패널 정보 탭과 같은 글).</summary>
        public const string AboutDeveloper = "개발: 멜리사J (MelissaJSM)";   // loc-key
        /// <summary>개발자 도구 — 기록 카드 머리(옛 '로그' — 대화 기록 창이 아니라 앱 기록이다, 스펙 §6).</summary>
        public const string AppLogHeader = "앱 기록";   // loc-key
        /// <summary>개발자 도구 — 거르기 버튼(옛 Verbose·Log·Warn·Error).</summary>
        public const string FilterVerboseLabel = "자세히", FilterLogLabel = "일반", FilterWarningLabel = "경고", FilterErrorLabel = "오류";   // loc-key
        /// <summary>개발자 도구 — 화면 영역(옛 '화면 바운즈').</summary>
        public const string ScreenBoundsLabel = "화면 영역";   // loc-key
        /// <summary>개발자 도구 — 마우스 아래 부위(옛 '히트 파츠').</summary>
        public const string HitPartLabel = "마우스 아래 부위";   // loc-key

        // 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-2)으로 옛 탭이 합친 탭의 카드가 된 이름 — 베이커가 옮기며 붙이고, 트레이·자비스가 그 카드로 스크롤한다.
        /// <summary>'비밀번호 바꾸기' 카드 — 옛 비밀번호 탭의 카드를 잠금 탭으로 옮긴 이름.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «/// 자리 글이라 비운다(옛 합니다체 글이 번역 표·문구 게이트에 남지»:

바꾸기 전:
```csharp
        /// 자리 글이라 비운다(옛 합니다체 글이 번역 표·문구 게이트에 남지 않게).
        /// </summary>
```
바꾼 뒤:
```csharp
        /// 자리 글이라 비운다(옛 합니다체 글이 번역 표·문구 게이트에 남지 않게).
        /// C4c는 서버 연결·일반·잠금 탭의 칸 이름·빈칸 안내·안내 글·확인 카드 글, 그리고 쓰지 않는 옛 팝업 둘(AlartDimmerReset·AlartDimmerLock — 지금은 탭 안의
        /// 확인 카드를 쓰고 팝업은 옛 베이커의 복제 원본으로만 남았다)의 본문을 비운다. C4d는 업데이트·정보·개발자 도구 탭의 글(개발자 도구 기록 칸의 자리 글은
        /// 탭이 보일 때마다 런타임이 다시 쓰므로 비운다).
        /// </summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «(PagePath("Jarvis", "Card/RowTemplate/La»:

바꾸기 전:
```csharp
            (PagePath("Jarvis", "Card/RowTemplate/Label"), OldRowTemplateLabel, ""),
        };
```
바꾼 뒤:
```csharp
            (PagePath("Jarvis", "Card/RowTemplate/Label"), OldRowTemplateLabel, ""),
            // ── 서버 연결 탭(캐릭터 앱 C4c — 스펙 §3-5) ──
            (PagePath("Monitoring", "ConnectionCard/IP/IpText"), "서버 IP", ServerAddressLabel),   // loc-ignore — 옛 글자는 비교용 원문
            (PagePath("Monitoring", "ConnectionCard/IP/IpInput/Text Area/Placeholder"), "고유 IP 입력", ServerAddressPlaceholder),   // loc-ignore
            (PagePath("Monitoring", "ConnectionCard/AccessToken/AccessTokenText"), "접속 토큰", AccessCodeLabel),   // loc-ignore
            (PagePath("Monitoring", "ConnectionCard/AccessTokenHint"), OldAccessTokenHint, AccessCodeHint),
            (PagePath("Monitoring", "ConnectionCard/ServerPort/ServerPortText"), "서버 포트 번호", PortLabel),   // loc-ignore
            (PagePath("Monitoring", "ConnectionCard/ServerPort/ServerPortInput/Text Area/Placeholder"), "포트 번호 입력", PortPlaceholder),   // loc-ignore
            (PagePath("Monitoring", "StatusCard/Status/ServerStatusValue"), "확인중..", StatusCheckingText),   // loc-ignore
            (PagePath("Monitoring", "GpuCard/AutoNote"), "서버 연결 후 표시됩니다", GpuWaitingText),   // loc-ignore
            (PagePath("Monitoring", "RebootCard/ForceReset/ForceResetButton/Text (TMP)"), "서버 재부팅", RebootHeader),   // loc-ignore
            // ── 일반 탭(캐릭터 앱 C4c — 스펙 §3-6) ──
            (PagePath("Etc", "WindowScaleCard/WindowScale/WindowScaleText"), "설정·로그·매핑 창과 우클릭 메뉴", WindowScaleRowLabel),   // loc-ignore
            (PagePath("Etc", "StartupCard/IsLaunchOnStartup/Text (TMP)"), "시작 시 자동 실행", LaunchOnStartupLabel),   // loc-ignore
            (PagePath("Etc", "StartupCard/IsRestoreLastState/Text (TMP)"), "시작할 때 마지막 상태로 켜기", RestoreLastStateLabel),   // loc-ignore
            (PagePath("Etc", "RealTalkCard/RealtimePixel/RealtimePixelText"), "분석 해상도", RealTalkPixelLabel),   // loc-ignore
            (PagePath("Etc", "RealTalkCard/minSendInterval/minSendIntervalText"), "전송 간격", RealTalkIntervalLabel),   // loc-ignore
            (PagePath("Etc", "RealTalkCard/CaptureMonitor/CaptureMonitorText"), "캡처 디스플레이", CaptureMonitorLabel),   // loc-ignore
            (PagePath("Etc", "NotificationFilterCard/AlertNotification/Text (TMP)"), "알림 감지", NotificationRowLabel),   // loc-ignore
            (PagePath("Etc", "EmotionAnalysisCard/Emotion/Text (TMP)"), "사용자 감정 분석", EmotionRowLabel),   // loc-ignore
            (PagePath("Etc", ResetCardId + "/ResetRow/Label"), OldRowTemplateLabel, ResetRowLabel),
            (PagePath("Etc", ResetConfirmCardId + "/Notice"), OldResetConfirmText, ResetConfirmText),
            // ── 잠금 탭(캐릭터 앱 C4c — 스펙 §3-7) ──
            (PagePath("Lock", "Card/LockOnRow/Label"), "화면 잠금", LockRowLabel),   // loc-ignore
            (PagePath("Lock", "Card/LockOnRow/LockOn/Text (TMP)"), "잠금 활성화", LockButtonLabel),   // loc-ignore
            (PagePath("Lock", "Card/BootingLockSwitch/Label"), "부팅 시 잠금", BootLockLabel),   // loc-ignore
            (PagePath("Lock", "ConfirmCard/Notice"), OldLockConfirmText, LockConfirmText),
            (PagePath("Lock", "ConfirmCard/ConfirmRow/ConfirmOk/Text (TMP)"), "잠금", LockButtonLabel),   // loc-ignore
            (PagePath("Lock", PasswordCardId + "/NowPasswordPanel/Text (TMP)"), "현재 비밀번호", NowPasswordLabel),   // loc-ignore
            (PagePath("Lock", PasswordCardId + "/NowPasswordPanel/NowPasswordInput/Text Area/Placeholder"), "초기 비밀번호는 3545 입니다.", NowPasswordPlaceholder),   // loc-ignore
            (PagePath("Lock", PasswordCardId + "/NewPasswordPanel/NewPasswordInput/Text Area/Placeholder"), "신규 비밀번호를 입력하세요.", NewPasswordPlaceholder),   // loc-ignore
            (PagePath("Lock", PasswordCardId + "/RePasswordPanel/Text (TMP)"), "새 비밀번호 확인", RePasswordLabel),   // loc-ignore
            (PagePath("Lock", PasswordCardId + "/RePasswordPanel/RePasswordInput/Text Area/Placeholder"), "다시한번 입력해주세요.", RePasswordPlaceholder),   // loc-ignore
            (PagePath("Lock", PasswordCardId + "/PasswordApplyRow/PasswordApplyButton/Text (TMP)"), "변경", PasswordApplyLabel),   // loc-ignore
            // ── 쓰지 않는 옛 팝업 둘의 본문(캐릭터 앱 C4c — 탭 안 확인 카드로 바뀐 뒤 옛 베이커의 복제 원본으로만 남았다, 화면에 나오지 않는다) ──
            ("Dimmers/AlartDimmerReset/Alert/Main/Text (TMP)", OldResetPopupText, ""),
            ("Dimmers/AlartDimmerLock/Alert/Main/Text (TMP)", "잠금을 활성화 합니다.", ""),   // loc-ignore
            // ── 업데이트 탭(캐릭터 앱 C4d — 스펙 §3-8, 옛 UpdateTabBaker가 구운 글) ──
            (PagePath("Update", "Card/CurrentVersionRow/Label"), "현재 버전", CurrentVersionLabel),   // loc-ignore
            (PagePath("Update", "Card/CheckRow/Label"), "GitHub에서 최신 릴리스를 조회합니다", CheckRowLabel),   // loc-ignore
            (PagePath("Update", "Card/CheckRow/CheckButton/Text (TMP)"), "최신 버전 확인", CheckButtonLabel),   // loc-ignore
            (PagePath("Update", "Card/ReleaseNotesRow/Label"), "이번 릴리스에서 바뀐 점을 봅니다", NotesRowLabel),   // loc-ignore
            (PagePath("Update", "Card/ReleaseNotesRow/ReleaseNotesButton/Text (TMP)"), "변경 내용 보기", NotesButtonLabel),   // loc-ignore
            (PagePath("Update", "Card/IsUpdateCheckOnStartup/Text (TMP)"), "시작할 때 업데이트 확인", UpdateCheckOnStartupLabel),   // loc-ignore
            (PagePath("Update", "Card/UpdateNowRow/Label"), "내려받아 적용하고 다시 시작합니다", UpdateNowRowLabel),   // loc-ignore
            // ── 정보 탭(캐릭터 앱 C4d — 스펙 §3-8·§14-16; 이름과 버전·소개·링크 줄·접기는 런타임 GUI/SettingsUi/AboutTabView) ──
            (PagePath("About", "Card/License"), OldAboutLicense, AboutLicenseText),
            (PagePath("About", "Card/name"), "- 닉네임 : 멜리사J", AboutDeveloper),   // loc-ignore
            // ── 개발자 도구 탭(캐릭터 앱 C4d — 스펙 §3-8, 옛 DebugTabBaker가 구운 글) ──
            (PagePath("Debug", "LogCard/CardHeader"), "로그", AppLogHeader),   // loc-ignore
            (PagePath("Debug", "LogCard/FilterRow/FilterVerbose/Text (TMP)"), "Verbose", FilterVerboseLabel),
            (PagePath("Debug", "LogCard/FilterRow/FilterLog/Text (TMP)"), "Log", FilterLogLabel),
            (PagePath("Debug", "LogCard/FilterRow/FilterWarning/Text (TMP)"), "Warn", FilterWarningLabel),
            (PagePath("Debug", "LogCard/FilterRow/FilterError/Text (TMP)"), "Error", FilterErrorLabel),
            (PagePath("Debug", "CharCard/BoundsRow/Label"), "화면 바운즈", ScreenBoundsLabel),   // loc-ignore
            (PagePath("Debug", "WindowCard/HitRow/Label"), "히트 파츠", HitPartLabel),   // loc-ignore
            (PagePath("Debug", "LogCard/LogRow/LogText"), "(로그 없음)", ""),   // loc-ignore — 탭이 보일 때마다 런타임이 다시 쓰는 자리 글
        };
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `OldRowTemplateLabel` 근처:

바꾸기 전:
```csharp
        /// <summary>행 템플릿 라벨의 옛 자리 글(옛 초기화 탭 줄을 복제한 흔적 — 비교용 원문).</summary>
        const string OldRowTemplateLabel = "설정을 처음 상태로 되돌립니다";   // loc-ignore — 옛 글자는 비교용 원문
```
바꾼 뒤:
```csharp
        /// <summary>행 템플릿 라벨의 옛 자리 글(옛 초기화 탭 줄을 복제한 흔적 — 비교용 원문). 일반 탭 '설정 초기화' 줄의 옛 글도 같다(C4c).</summary>
        const string OldRowTemplateLabel = "설정을 처음 상태로 되돌립니다";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 접속 토큰 안내(비교용 원문 — 금지어 '토큰').</summary>
        const string OldAccessTokenHint = "다른 컴퓨터의 서버에 접속할 때만 넣어요. 관리 패널에서 만든 토큰을 붙여 넣으세요.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 '설정 초기화' 확인 카드 글(비교용 원문 — 합니다체·'클라이언트').</summary>
        const string OldResetConfirmText = "설정을 처음 상태로 되돌립니다. 되돌린 뒤 자동으로 재시작됩니다.\n지워지는 것: 이 PC의 클라이언트 설정(서버 주소·그래픽·음성·잠금과 비밀번호·캐릭터 배치·자비스 허용, '다시 묻지 않기' 목록)\n남는 것: 서버의 대화 기록·기억·서버 설정, 캐릭터 파일, 자비스 메모·타이머, 표시 언어";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 잠금 확인 카드 글(비교용 원문 — 합니다체).</summary>
        const string OldLockConfirmText = "잠금을 활성화합니다. 해제하려면 비밀번호가 필요합니다.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>쓰지 않는 옛 초기화 팝업의 본문(비교용 원문 — 합니다체).</summary>
        const string OldResetPopupText = "리셋 하시겠습니까?\n리셋 완료 후 자동 재시작\n됩니다.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 정보 탭 라이선스 글(비교용 원문 — 합니다체).</summary>
        const string OldAboutLicense = "해당 프로젝트는 MIT 라이선스의 영향을 받으며 일부 라이브러리는 다른 라이선스의 영향을 받습니다.";   // loc-ignore — 옛 글자는 비교용 원문
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «["IsCaptureVisible"] = ("캐릭터·UI 포함", Cap»:

바꾸기 전:
```csharp
            ["IsCaptureVisible"] = ("캐릭터·UI 포함", CaptureVisibleLabel),   // loc-ignore — 옛 문구는 비교용 원문
```
바꾼 뒤:
```csharp
            // 옛 글은 C2가 구운 '캡처에 캐릭터·UI 포함'(그 전 원문 '캐릭터·UI 포함'은 C2 베이크로 씬에서 사라졌다) — 캐릭터 앱 C4c가 'UI' → '창'
            ["IsCaptureVisible"] = (OldCaptureVisibleLabel, CaptureVisibleLabel),
        };

        /// <summary>
        /// 글 칸 너비(GUI/TotalCanvas 기준 경로, 가로 px) — 새 이름이 옛 글 칸에 한 줄로 들어가지 않는 자리만 넓힌다(캐릭터 앱 C4c 실빌드 확인).
        /// '마이크·리얼톡을 지난번 상태로 켜기'는 옛 칸(290 — 옛 이름 '시작할 때 마지막 상태로 켜기'에 맞춘 칸)에서 한글 글자 사이로 갈라져 '…켜' / '기'가
        /// 되었다 — 같은 '시작할 때' 카드 인사 행의 칸(520)과 같게 한다. 베이커가 그 TMP의 RectTransform 가로만 바꾼다(멱등).
        /// </summary>
        public static readonly IReadOnlyList<(string Path, float Width)> LabelWidths = new[]
        {
            (PagePath("Etc", "StartupCard/IsRestoreLastState/Text (TMP)"), 520f),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «"일부만",   // loc-key»:

바꾸기 전:
```csharp
                "일부만",   // loc-key
                "켬",       // loc-key
            },
        };

        /// <summary>씬이 굽는 페이지(ContentArea 아래 이름) 순서 — 캐릭터·그래픽·소리·마이크·서버 연결·일반·잠금.</summary>
```
바꾼 뒤:
```csharp
                "일부만",   // loc-key
                "켬",       // loc-key
            },
            // 화면 읽는 해상도(캐릭터 앱 C4c — 옛 Low·Medium·High·Ultra). 저장값은 글이 아니라 자리 → Settings/GeneralTabModel.PixelValues(옛 이름 그대로)
            ["RealtimePixel"] = new[]
            {
                "낮음",        // loc-key
                "보통",        // loc-key
                "높음",        // loc-key
                "최고",        // loc-key
            },
            // 읽어 줄 알림(misc.alertNotification 0 끔·1 Windows·2 카카오톡+Windows — 옛 없음·윈도우·카톡+윈도우, 캐릭터 앱 C4c)
            ["AlertNotification"] = new[]
            {
                "끔",                        // loc-key
                "Windows 알림",              // loc-key
                "카카오톡 + Windows 알림",    // loc-key
            },
        };

        /// <summary>씬이 굽는 페이지(ContentArea 아래 이름) 순서 — 캐릭터·그래픽·소리·마이크·서버 연결·일반·잠금.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «// 서버 연결: 연결 설정(다른 PC 서버면 필수) → 상태 → 그래픽»:

바꾸기 전:
```csharp
            // 서버 연결: 연결 설정(다른 PC 서버면 필수) → 상태 → 그래픽카드(정보) → 재부팅(되돌리기 어려운 버튼, 맨 아래).
```
바꾼 뒤:
```csharp
            // 서버 연결: 연결 설정(다른 PC 서버면 필수) → 상태 → 그래픽카드(정보) → 다시 시작(되돌리기 어려운 버튼, 맨 아래).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «// 일반: 언어·창 배율(첫 실행에 만짐) → 시작할 때 → 리얼톡 묶»:

바꾸기 전:
```csharp
            // 일반: 언어·창 배율(첫 실행에 만짐) → 시작할 때 → 리얼톡 묶음 → 알림 묶음 → 방해 금지 → 감정 분석 → 단축키(한 번 맞추면 끝) →
            // 맨 아래 따로 떨어진 빨간 '설정 초기화' 카드(옛 초기화 탭)와 그 확인 카드. 리얼톡 세부(고급)는 리얼톡 카드 맨 아래.
            ["Etc"] = new[]
            {
                new Card("LanguageCard"),
                new Card("WindowScaleCard"),
```
바꾼 뒤:
```csharp
            // 일반: 언어·창 크기(첫 실행에 만짐) → 시작할 때 → 리얼톡 묶음 → 알림 묶음 → 방해 금지 → 내 감정 → 단축키(한 번 맞추면 끝) →
            // 맨 아래 따로 떨어진 빨간 '설정 초기화' 카드(옛 초기화 탭)와 그 확인 카드. 리얼톡 세부(고급)는 리얼톡 카드 맨 아래. 머리글 셋은 캐릭터 앱 C4c(스펙 §3-6).
            ["Etc"] = new[]
            {
                new Card("LanguageCard"),
                new Card("WindowScaleCard", WindowScaleHeader),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «new Card("EmotionAnalysisCard"),»:

바꾸기 전:
```csharp
                new Card("EmotionAnalysisCard"),
```
바꾼 뒤:
```csharp
                new Card("EmotionAnalysisCard", EmotionHeader),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «new Card(PasswordCardId),»:

바꾸기 전:
```csharp
                new Card(PasswordCardId),
```
바꾼 뒤:
```csharp
                new Card(PasswordCardId, PasswordHeader),
```

베이커에 글 칸 너비 단계(3-2b — 씬 글자 바꾸기 바로 뒤)와 SelfCheck 한 줄, 통과 로그의 수를 더한다:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — «// 캐릭터 탭 3D 보기 카드 나누기(말풍선·입력 카드 복제 + 3D »:

바꾸기 전:
```csharp
// 캐릭터 탭 3D 보기 카드 나누기(말풍선·입력 카드 복제 + 3D 행 옮기기)·행 안 버튼 옮기기(ButtonMoves — [표정·모션 설정])·캐릭터·그래픽 탭 글자(캐릭터 앱 C4a),
// 빈 카드 삭제, 머리글 교체, 행·카드 순서 정렬(기본 카드의 고급 줄은 맨 아래), SelfCheck, 저장.
```
바꾼 뒤:
```csharp
// 캐릭터 탭 3D 보기 카드 나누기(말풍선·입력 카드 복제 + 3D 행 옮기기)·행 안 버튼 옮기기(ButtonMoves — [표정·모션 설정])·캐릭터·그래픽 탭 글자(캐릭터 앱 C4a),
// 글 칸 너비(LabelWidths — 새 이름이 옛 칸에 한 줄로 들어가지 않는 자리, 캐릭터 앱 C4c),
// 빈 카드 삭제, 머리글 교체, 행·카드 순서 정렬(기본 카드의 고급 줄은 맨 아래), SelfCheck, 저장.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — «//     across cards/tabs, split the rebo»:

바꾸기 전:
```csharp
//     across cards/tabs, split the reboot card, replace scene texts, style the red reset card, drop emptied cards, retitle headers,
```
바꾼 뒤:
```csharp
//     across cards/tabs, split the reboot card, replace scene texts, widen label boxes, style the red reset card, drop emptied cards, retitle headers,
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — «if (tmp.text.Trim() != newText) { tmp.te»:

바꾸기 전:
```csharp
                if (tmp.text.Trim() != newText) { tmp.text = newText; MarkDirty(tmp); }
            }
```
바꾼 뒤:
```csharp
                if (tmp.text.Trim() != newText) { tmp.text = newText; MarkDirty(tmp); }
            }

            // 3-2b) 글 칸 너비(스펙 LabelWidths — 새 이름이 옛 칸에 한 줄로 들어가지 않는 자리, 캐릭터 앱 C4c). 그 TMP의 RectTransform 가로만 바꾼다(멱등)
            foreach (var (path, width) in SettingsLayoutSpec.LabelWidths)
            {
                var rect = canvas.Find(path) as RectTransform ?? throw new Exception("너비를 바꿀 글 칸 없음 — " + path);
                if (!Mathf.Approximately(rect.sizeDelta.x, width)) { rect.sizeDelta = new Vector2(width, rect.sizeDelta.y); MarkDirty(rect); }
            }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — «Must(TextAt(canvas, path, to, to).text.T»:

바꾸기 전:
```csharp
                Must(TextAt(canvas, path, to, to).text.Trim() == to, $"{path} 글 ≠ «{to}»");
            foreach (var (window, _, to) in SettingsLayoutSpec.WindowTitles)
```
바꾼 뒤:
```csharp
                Must(TextAt(canvas, path, to, to).text.Trim() == to, $"{path} 글 ≠ «{to}»");
            foreach (var (path, width) in SettingsLayoutSpec.LabelWidths)
                Must(canvas.Find(path) is RectTransform rect && Mathf.Approximately(rect.sizeDelta.x, width), $"{path} 너비 ≠ {width}");
            foreach (var (window, _, to) in SettingsLayoutSpec.WindowTitles)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — «+ SettingsLayoutSpec.WindowTitles.Count »:

바꾸기 전:
```csharp
                      + SettingsLayoutSpec.WindowTitles.Count + "곳·설정 초기화 카드·3D 보기 카드·버튼 옮기기 " + SettingsLayoutSpec.ButtonMoves.Count
                      + "곳·프리팹 글자 " + SettingsLayoutSpec.PrefabTexts.Count + "곳");
```
바꾼 뒤:
```csharp
                      + SettingsLayoutSpec.WindowTitles.Count + "곳·설정 초기화 카드·3D 보기 카드·버튼 옮기기 " + SettingsLayoutSpec.ButtonMoves.Count
                      + "곳·글 칸 너비 " + SettingsLayoutSpec.LabelWidths.Count
                      + "곳·프리팹 글자 " + SettingsLayoutSpec.PrefabTexts.Count + "곳");
```

- [ ] **Step 4: 베이크 전 — 컴파일과 표 테스트**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Settings.Tests.SettingLevelsTests|OpenMascotAI.Layout.Tests.SceneFontScaleTests|OpenMascotAI.UiText.Tests.SceneTextSourcesTests", "-testResults", "$Proj\Logs\c4cd_t3_pre.xml", "-logFile", "$Proj\Logs\c4cd_t3_pre.log")
Read-TestRun "$Proj\Logs\c4cd_t3_pre.xml"
Show-CompileErrors "$Proj\Logs\c4cd_t3_pre.log"
```

Expected: `total=69 passed=65 failed=4`(SettingsLayoutSpec 33 + SettingLevels 32 + SceneFontScale 2 + SceneTextSources 2), 실패는 굽기 전이라 실패하는 넷 `MainScene_CarriesMergedCardHeaders`(새 머리 '알림 읽어 주기'·'서버 다시 시작'과 '캡처에 캐릭터·창 포함'이 씬에 없다)·`MainScene_CarriesCharacterAndGraphicsTexts`(새 글·머리·선택지가 씬에 없다)·`MainScene_HasNoOldServerGeneralLockUpdateAboutDeveloperTexts`(옛 글이 씬에 있다)·`MainScene_HasNoOldSoundMicTexts`(일반 탭 '설정 초기화' 줄의 옛 글 '설정을 처음 상태로 되돌립니다'가 아직 씬에 있다 — 이 Task가 그 테스트의 기대를 1개에서 0개로 바꿨다), `error CS` 없음(에디터 베이커·런타임 모두 컴파일된다). 다른 테스트가 실패하면 표(Step 3)를 고친다 — 굽기 전에 표가 맞아야 SelfCheck가 통과한다.

- [ ] **Step 5: 베이크(스크래치 사본) — `SettingsLayoutBaker` → `SettingTabOrderBaker`**

Step 4의 `Sync-Scratch` 뒤 사본은 실제 저장소와 같다. 베이커를 순서대로 한 번씩 돌린다(각각 Unity 한 번 — 베이커가 씬을 열고 저장한다):

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
$code = Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake", "-logFile", "$Proj\Logs\c4cd_bake_layout.log")
"exit=$code"; Show-CompileErrors "$Proj\Logs\c4cd_bake_layout.log"
Show-BakeLog "$Proj\Logs\c4cd_bake_layout.log" "SettingsLayoutBaker"
```

Expected: `exit=0`, `error CS` 없음, `Exception` 줄 없음, 그리고 이 줄들(`전 …` 줄은 굽기 전 카드 목록이라 넘어간다; `프리팹 글자:` 줄은 없다 — 프리팹 글자 셋은 C3·C4b가 이미 구웠다):
- `[SettingsLayoutBaker] SelfCheck 통과 — 탭 합치기·씬 글자 92곳·창 제목 2곳·설정 초기화 카드·3D 보기 카드·버튼 옮기기 1곳·글 칸 너비 1곳·프리팹 글자 3곳`
- `[SettingsLayoutBaker] OK — Menu: … | Graphic: … | Voice: … | Monitoring: ConnectionCard → StatusCard → GpuCard → RebootCard | Etc: LanguageCard → WindowScaleCard → StartupCard → RealTalkCard → NotificationFilterCard → DoNotDisturbCard → EmotionAnalysisCard → HotkeyCard → ResetCard → ResetConfirmCard | Lock: Card → ConfirmCard → PasswordCard`(카드 순서는 모든 페이지가 C4b 끝과 같다 — 이 Task는 카드·행을 옮기지 않는다)

`SelfCheck 실패: …`나 `…(드리프트)` 예외가 나오면 씬은 저장되지 않았다 — 메시지가 가리키는 표(Step 3)를 고치고 `Sync-Scratch`부터 다시 한다. 예외 `…: 글이 «…» — 옛 «…»도 새 «…»도 아니다(드리프트)`는 C4b 뒤 다른 일이 그 글을 바꾼 것이니 멈추고 보고한다. 이어서:

```powershell
$code = Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingTabOrderBaker.Bake", "-logFile", "$Proj\Logs\c4cd_bake_tabs.log")
"exit=$code"; Show-BakeLog "$Proj\Logs\c4cd_bake_tabs.log" "SettingTabOrderBaker"
Show-BakeChanges
```

Expected: `exit=0`, `[SettingTabOrderBaker] 세로 예산 — …`·`[SettingTabOrderBaker] OK — Nav_Live2D=캐릭터 / …`(11탭 그대로 — 나브 버튼 삭제 줄은 없다), `Show-BakeChanges`: `바뀜: Assets\Scenes\MainScene.unity` 한 줄. 다른 파일(특히 `Assets\Prefabs\…`)이 보이면 옮기지 말고 무엇인지 본다(이 Task의 베이크가 씬 말고 다른 애셋을 고칠 일은 없다).

- [ ] **Step 6: 구운 씬을 실제 저장소로, 멱등 확인**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Copy-BakedFile $Scene
git diff --stat -- OpenMascotAI_Client/Assets/Scenes/MainScene.unity
Sync-Scratch
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake", "-logFile", "$Proj\Logs\c4cd_bake_layout2.log") | Out-Null
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingTabOrderBaker.Bake", "-logFile", "$Proj\Logs\c4cd_bake_tabs2.log") | Out-Null
Show-BakeLog "$Proj\Logs\c4cd_bake_layout2.log" "SettingsLayoutBaker" | Select-String "SelfCheck"
Test-FileSame $Scene
```

Expected: `Copy-BakedFile` `True`; `git diff --stat`에 씬 한 파일 — `1 file changed, 108 insertions(+), 78 deletions(-)`(계획 확인 때 C4b 끝 씬을 실제로 구워 잰 수 — 그 뒤 다른 일이 씬을 고쳤으면 다를 수 있다). 바뀐 줄은 글(`m_text` 45곳)과 긴 글의 이어진 줄, 글 칸 너비 한 줄(`m_SizeDelta: {x: 290, y: 50}` → `{x: 520, y: 50}` — '시작할 때' 카드 `IsRestoreLastState`의 라벨), 프리팹 인스턴스 덮어쓰기 값(`value:` — 드롭다운 선택지 글 포함), 그리고 드롭다운 둘('화면 읽는 해상도' 넷·'읽어 줄 알림' 셋)의 선택지 색 알파 덮어쓰기 새 항목 7개(`- target: …` · `propertyPath: m_Options.m_Options.Array.data[N].m_Color.a` · `value: 1` · `objectReference: {fileID: 0}` — 베이커가 선택지를 새로 넣을 때 Unity가 남기는 값으로, 시작 씬에도 같은 꼴이 40개 있다)뿐이다(글자 표 64곳 — 계획을 쓸 때 같은 표로 씬 글자만 흉내 낸 결과와 같은 자리). `git diff`로 보아 오브젝트·컴포넌트·위치 줄이 바뀌었으면 멈춘다(커밋하지 않는다). 두 번째 굽기에는 `SelfCheck 통과` 줄만 있고, `Test-FileSame` `True`(다시 구워도 같다 — 멱등). `False`면 두 파일을 `git diff --no-index`로 견줘 무엇이 매번 바뀌는지 보고 멈춘다.

- [ ] **Step 7: 베이크 뒤 테스트**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Settings.Tests.SettingLevelsTests|OpenMascotAI.Layout.Tests.SceneFontScaleTests|OpenMascotAI.UiText.Tests.SceneTextSourcesTests", "-testResults", "$Proj\Logs\c4cd_t3.xml", "-logFile", "$Proj\Logs\c4cd_t3.log")
Read-TestRun "$Proj\Logs\c4cd_t3.xml"
```

Expected: `total=69 passed=69 failed=0`.

- [ ] **Step 8: 관리 패널의 캐릭터 앱 화면 표 — 같은 이름 둘**

관리 패널은 캐릭터 앱 화면을 이 표의 이름으로 부른다(예: 기기 연결 탭 "캐릭터 앱 설정 창 '서버 연결' 탭의 '서버 주소' 칸에 넣으세요", 캐릭터 앱 탭의 시작 칸). 칸 이름이 바뀌었으니 같이 바꾼다(스펙 §13 — 이름은 한 곳):

편집 `OpenMascotAI_Server/Ui/web/js/client_screens.js` — `CLIENT_SCREENS` 근처:

바꾸기 전:
```js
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
```
바꾼 뒤:
```js
// (음성 + 사운드), 서버 → 서버 연결. 새 두 이름은 다른 곳의 같은 낱말과 겹치지 않아 문맥 없이 상수로 둔다. 그 탭들의 칸 이름은 덩어리 2 C4c(스펙
// 2026-10-16 character-app-ui §5-3·§13)에서 바뀌었다: 서버 IP → 서버 주소, 시작 시 자동 실행 → Windows를 켜면 함께 켜기.
// 한 낱말 이름(트레이의 '마이크')은 번역 표에서 다른 곳의 같은 낱말과 번역이 섞이지 않게 문맥('캐릭터 앱 화면')을 달아 번역한다 —
// 번역 표 도구(scripts/i18n)는 문맥을 리터럴 t() 호출에서만 뽑고 // loc-key 상수에는 달 수 없어서, 그 이름은 상수가 아니라 wordScreens(t)가 맡는다
// (t는 부르는 쪽이 넘긴다 — 이 모듈은 아무것도 불러오지 않는다).
// 부르는 곳: tabs/monitoring/panel_prefs.js(홈 '켜는 방법' 카드)·tabs/asr.js(목소리·듣기 탭 '듣기' 카드)·tabs/devices/remote.js(기기 연결 탭
// '캐릭터 앱에 넣을 주소'·접속 코드 — 설정 창 '서버 연결' 탭의 '서버 주소' 칸).
// EN: Character-app screen names the control panel's text refers to — one place to update when the app renames them. The one-word
//     name (tray "Microphone") is translated with a context by wordScreens(t) so it never mixes with the same word elsewhere; the
//     caller passes t because this module loads nothing.
// ──────────────────────────────────────────────────────────────────────────────
export const CLIENT_SCREENS = {
  etcTab: "일반", // loc-key — 캐릭터 앱 설정 창의 '일반' 탭(옛 기타, 영어 General)
  autostart: "Windows를 켜면 함께 켜기", // loc-key — 그 탭의 자동 실행 칸(영어 Start with Windows)
  onlyMyVoice: "내 목소리만 듣기", // loc-key — '소리·마이크' 탭의 내 목소리 등록 카드(영어 Respond to my voice only)
  serverIp: "서버 주소", // loc-key — 캐릭터 앱 설정 창 '서버 연결' 탭의 서버 주소 칸(영어 Server address)
```

편집 `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` — «assert "export const CLIENT_SCREENS" in »:

바꾸기 전:
```python
    assert "export const CLIENT_SCREENS" in screens and '"시작 시 자동 실행"' in screens and "import " not in screens
```
바꾼 뒤:
```python
    assert "export const CLIENT_SCREENS" in screens and '"Windows를 켜면 함께 켜기"' in screens and "import " not in screens
```

편집 `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` — `CLIENT_SCREENS` 근처:

바꾸기 전:
```python
    # (덩어리 2 C2)으로 기타 → 일반, 음성 → 소리·마이크, 서버 → 서버 연결 — 새 두 이름은 겹치는 낱말이 아니라 문맥 없는 상수다
    screens_src = _read("client_screens.js")
    # 캐릭터 앱이 아직 쓰지 않는 새 이름(NEXT_CLIENT_SCREENS — 덩어리 2에서 바뀐다)은 캐릭터 앱 번역 표와 맞추지 않는다 — 이 표만 본다(5c)
    block = re.search(r"export const CLIENT_SCREENS = \{([\s\S]*?)\n\};", screens_src).group(1)
    screens = {(ko, "") for ko in re.findall(r'\w+: "([^"]+)", // loc-key', block)}
    screens |= set(re.findall(r't\("([^"]+)", \{ ctx: "([^"]+)" \}\)', screens_src))
    assert screens == {("일반", ""), ("시작 시 자동 실행", ""), ("내 목소리만 듣기", ""), ("마이크", "캐릭터 앱 화면"), ("소리·마이크", ""),
                       ("서버 IP", ""), ("서버 연결", "")}       # 서버 IP·서버 연결 탭 — 기기 연결 탭(5b)
```
바꾼 뒤:
```python
    # (덩어리 2 C2)으로 기타 → 일반, 음성 → 소리·마이크, 서버 → 서버 연결 — 새 두 이름은 겹치는 낱말이 아니라 문맥 없는 상수다. 칸 이름은 C4c에서
    # 서버 IP → 서버 주소, 시작 시 자동 실행 → Windows를 켜면 함께 켜기(스펙 2026-10-16 character-app-ui §13)
    screens_src = _read("client_screens.js")
    # 캐릭터 앱이 아직 쓰지 않는 새 이름(NEXT_CLIENT_SCREENS — 덩어리 2에서 바뀐다)은 캐릭터 앱 번역 표와 맞추지 않는다 — 이 표만 본다(5c)
    block = re.search(r"export const CLIENT_SCREENS = \{([\s\S]*?)\n\};", screens_src).group(1)
    screens = {(ko, "") for ko in re.findall(r'\w+: "([^"]+)", // loc-key', block)}
    screens |= set(re.findall(r't\("([^"]+)", \{ ctx: "([^"]+)" \}\)', screens_src))
    assert screens == {("일반", ""), ("Windows를 켜면 함께 켜기", ""), ("내 목소리만 듣기", ""), ("마이크", "캐릭터 앱 화면"), ("소리·마이크", ""),
                       ("서버 주소", ""), ("서버 연결", "")}       # 서버 주소·서버 연결 탭 — 기기 연결 탭(5b)
```

- [ ] **Step 9: 번역 표 — `sync` 한 번, 채움 둘(캐릭터 앱·관리 패널)**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +44 −46 → 1027개`, `web: +2 −2 → 1702개`. 캐릭터 앱 쪽에서 지운 것은 씬에서 사라진 옛 글 46 — 서버 연결('서버 IP'·'고유 IP 입력'·'접속 토큰' 옛 안내 "다른 컴퓨터의 서버에 접속할 때만 넣어요. 관리 패널에서 만든 토큰을 …"·'서버 포트 번호'·'포트 번호 입력'·'확인중..'·'서버 연결 후 표시됩니다'·'서버 재부팅'), 일반('창 배율'·'설정·로그·매핑 창과 우클릭 메뉴'·'시작 시 자동 실행'·'시작할 때 마지막 상태로 켜기'·'분석 해상도'·'전송 간격'·'캡처 디스플레이'·'캡처에 캐릭터·UI 포함'·'알림 설정'·'알림 감지'·선택지 '윈도우'·'카톡+윈도우'·'사용자 감정 분석'·'설정을 처음 상태로 되돌립니다'와 옛 확인 글), 잠금('화면 잠금'·'잠금 활성화'·'부팅 시 잠금'·옛 확인 글 "잠금을 활성화합니다. …"·'현재 비밀번호'·'초기 비밀번호는 3545 입니다.'·'신규 비밀번호를 입력하세요.'·'새 비밀번호 확인'·'다시한번 입력해주세요.'), 옛 팝업 본문 둘("리셋 하시겠습니까? …"·"잠금을 활성화 합니다."), 업데이트('현재 버전'·'GitHub에서 최신 릴리스를 조회합니다'·'최신 버전 확인'·'이번 릴리스에서 바뀐 점을 봅니다'·'변경 내용 보기'·'시작할 때 업데이트 확인'·'내려받아 적용하고 다시 시작합니다'), 정보(옛 라이선스 글·'- 닉네임 : 멜리사J'), 개발자 도구('화면 바운즈'·'히트 파츠'·'(로그 없음)'); 남는 옛 글: '로그'(트레이 메뉴 — C7)·'비밀번호 변경'·'변경'(쓰지 않는 옛 팝업 `LockPasswordChange`)·'사용자 감정인식 설정'(꺼진 옛 제목 오브젝트) — 지워지지 않는다. 관리 패널 쪽은 옛 이름 둘('서버 IP'·'시작 시 자동 실행')을 지우고 새 이름 둘을 더한다. 더한 것은 아래 채움의 항목이다. 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c4cd_t3_client.json`(그래픽카드 카드 머리와 꺼진 옛 제목의 영어 'Server GPU'·'Check server GPU status'도 고친다 — 금지어 'GPU'; `fill`은 있는 키의 영어를 덮어쓴다)

```json
{
 "OpenMascotAI는 MIT 라이선스로 공개해요 — 상업적으로 써도 되지만, 출처(개발자 표기)는 바꾸지 말고 그대로 밝혀야 해요.\n함께 쓰는 외부 라이브러리는 각자의 라이선스를 따라요.": "OpenMascotAI is released under the MIT License - you may use it commercially, but you must keep the credit (the developer's name) as it is.\nThe external libraries used alongside it follow their own licenses.",
 "Windows 알림": "Windows notifications",
 "Windows를 켜면 함께 켜기": "Start with Windows",
 "개발: 멜리사J (MelissaJSM)": "Developer: MelissaJ (MelissaJSM)",
 "경고": "Warning",
 "내 감정": "My emotions",
 "마우스 아래 부위": "Part under the mouse",
 "마이크·리얼톡을 지난번 상태로 켜기": "Restore the microphone and RealTalk as last used",
 "바꾸기": "Change",
 "받아서 적용하고 앱을 다시 시작해요": "Downloads, applies it and restarts the app",
 "볼 화면": "Screen to watch",
 "비밀번호 바꾸기": "Change password",
 "비워 두면 3545": "Leave empty for 3545",
 "비워 두면 이 컴퓨터": "Leave empty for this computer",
 "새 버전 확인": "Check for updates",
 "새 버전이 있는지 확인해요": "Checks whether a new version is out",
 "새 비밀번호 한 번 더": "New password again",
 "새 비밀번호를 넣어 주세요.": "Enter a new password.",
 "서버 그래픽카드": "Server graphics cards",
 "서버 그래픽카드 상태 확인": "Check the server's graphics cards",
 "서버 다시 시작": "Restart server",
 "서버 주소": "Server address",
 "설정·대화 기록·표정·모션 창과 우클릭 메뉴": "Settings, chat history and expressions & motions windows, and the right-click menu",
 "설정을 처음 상태로 되돌려요": "Resets settings to defaults",
 "설정을 처음 상태로 되돌릴까요? 되돌린 뒤 앱이 다시 시작돼요.\n지워지는 것: 이 PC의 캐릭터 앱 설정(서버 주소·그래픽·소리·마이크·잠금과 비밀번호·캐릭터 배치·자비스 허용과 '다시 묻지 않기' 목록)\n남는 것: 서버의 대화 기록·기억·서버 설정, 캐릭터 파일, 자비스 메모·타이머, 표시 언어": "Reset settings to defaults? The app restarts afterward.\nCleared: this PC's character app settings (server address, graphics, sound and microphone, lock and password, character placement, Jarvis permissions and the 'don't ask again' list)\nKept: chat history, memories and settings on the server, character files, Jarvis notes and timers, display language",
 "알림 읽어 주기": "Read alerts aloud",
 "앱 기록": "App log",
 "앱을 켤 때 새 버전 확인": "Check for updates when the app starts",
 "앱을 켤 때 잠그기": "Lock when the app starts",
 "오류": "Error",
 "이번 버전에서 바뀐 점을 봐요": "See what changed in this version",
 "읽어 줄 알림": "Alerts to read",
 "잠그기": "Lock",
 "접속 코드": "Access code",
 "지금 버전": "Current version",
 "지금 비밀번호": "Current password",
 "창 크기": "Window size",
 "처음 비밀번호는 3545예요.": "The first password is 3545.",
 "카카오톡 + Windows 알림": "KakaoTalk + Windows notifications",
 "캡처에 캐릭터·창 포함": "Include the character and windows in captures",
 "한 번 더 넣어 주세요.": "Enter it once more.",
 "화면 보는 간격": "Screen check interval",
 "화면 영역": "Screen area",
 "화면 읽는 해상도": "Screen reading resolution",
 "화면 잠그기": "Lock the screen",
 "화면을 잠글까요? 풀려면 비밀번호가 필요해요.": "Lock the screen? You'll need the password to unlock it."
}
```

웹 채움 `fill_c4cd_t3_web.json`(관리 패널 번역 표 — 영어는 캐릭터 앱 표와 같은 말이어야 관리 패널 정적 테스트가 통과한다)

```json
{
 "Windows를 켜면 함께 켜기": "Start with Windows",
 "서버 주소": "Server address"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c4cd_t3_client.json
& $PY scripts/i18n/i18n_scan.py fill web <스크래치>\fill_c4cd_t3_web.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py missing web
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `client: 46개 채움`, `web: 2개 채움`, `[]`, `[]`, `OK`. 드롭다운 선택지 '낮음'·'보통'·'높음'·'최고'·'끔'과 '자세히'·'일반'·'포트 번호'·'확인 중…'·'감정 상태 함께 보내기'는 이미 표에 있는 키라 더하지 않는다(그 영어 Low·Normal·High·Highest·Off·Details·General·Port·Checking...·Send emotional state를 그대로 쓴다).

- [ ] **Step 10: 정적 게이트 기준치 줄이기, 스크립트·관리 패널 테스트**

옛 씬 글이 사라지고 영어 둘을 고쳐 기준치 21건이 고쳐졌다(금지어 8 — 'GPU' 영어 둘(그래픽카드 카드 머리·꺼진 옛 제목), '클라이언트' 한국어·영어(옛 초기화 확인 글), '토큰' 한국어·영어(옛 접속 안내), '매핑'(옛 창 크기 줄), '재부팅'; 합니다체 11 — 옛 업데이트 줄 셋·옛 라이선스·'서버 연결 후 표시됩니다'·'초기 비밀번호는 3545 입니다.'·옛 잠금 확인 글 둘(탭 카드·옛 팝업)·옛 초기화 팝업·'설정을 처음 상태로 되돌립니다'와 옛 확인 글; 옛 이름 2 — '클라이언트'·'매핑'):

```powershell
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
```

Expected: 첫 실행 종료 코드 1 — `고쳐짐(기준치에서 지운다 — --prune): …` 21줄(옛 초기화 확인 글·옛 팝업 글은 줄바꿈이 든 글이라 출력이 여러 줄로 보인다), `위반 94건 · 기준치 110건 · 예외 5건 · 새 위반 0 · 고쳐짐 21`; `--prune` → `기준치 −21 · 예외 −0 → 기준치 89건`; 다시 → `위반 94건 · 기준치 89건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`; `P passed, S skipped`(Task 0과 같은 수); 관리 패널 정적 테스트 Task 0과 같은 수 모두 통과(캐릭터 앱 화면 이름의 영어가 두 번역 표에서 같다). 새 위반이 나오면 멈추고 그 문구(또는 채움의 영어)를 고친다.

- [ ] **Step 11: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs OpenMascotAI_Client/Assets/Scenes/MainScene.unity OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/SceneTextSourcesTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/SceneTextSourcesTests.cs.meta OpenMascotAI_Server/Ui/web/js/client_screens.js OpenMascotAI_Server/tests/manager/test_web_ui_static.py OpenMascotAI_Client/Assets/Resources/Localization/en.json OpenMascotAI_Server/Ui/web/i18n/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 서버 연결·일반·잠금·업데이트·정보·개발자 도구 탭 글자 표와 베이크 — 칸 이름 '서버 주소'·'접속 코드'·'포트 번호'·빈칸 안내, 상태 줄 첫 글, 그래픽카드 기다림 글, '서버 다시 시작', 일반 탭 머리 '창 크기'·'알림 읽어 주기'·'내 감정'과 칸 이름·선택지(낮음~최고, 끔·Windows 알림·카카오톡 + Windows 알림 — 저장값 그대로)·'설정 초기화' 줄과 확인 글 해요체, '마이크·리얼톡을 지난번 상태로 켜기' 라벨 칸을 인사 행만큼 넓힘(새 표 LabelWidths·베이커 단계 — 옛 칸에서 '…켜' / '기'로 갈라졌다), 잠금 탭 '화면 잠그기'·[잠그기]·'비밀번호 바꾸기' 카드, 쓰지 않는 옛 팝업 본문 둘 비움, 업데이트 탭 이름(관리 패널과 같게), 정보 탭 라이선스·개발자 표기, 개발자 도구 '앱 기록'·거르기·칸 이름, SettingsLayoutBaker → SettingTabOrderBaker로 MainScene 베이크(멱등 확인), 관리 패널 캐릭터 앱 화면 표 '서버 주소'·'Windows를 켜면 함께 켜기', 번역 표 sync(그래픽카드 머리 영어 'Server graphics cards'), 정적 게이트 기준치 110 → 89 — 스펙 2026-10-16 character-app-ui §3-5~§3-8·§5·§13, 캐릭터 앱 C4c·C4d

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 4: 서버 연결·일반·잠금 탭 런타임 — 접속 코드 칸 이름, 다시 시작 확인 글, 일반 탭 안내 줄 둘, 화면 읽는 해상도를 자리로 묶기·간격 글, 잠금 글

화면에 붙인다(스펙 §3-5·§3-6·§3-7·§5). ① 서버 연결 탭: 접속 코드 칸(`AccessTokenRow` — 런타임이 칸 이름을 다시 쓴다)의 이름을 글자 표의 '접속 코드'(`SettingsLayoutSpec.AccessCodeLabel` — 한 곳)로, [서버 다시 시작] 확인 글 해요체("서버를 다시 시작할까요? 진행 중인 대화가 끊겨요." — 옛 '…끊깁니다'). ② 일반 탭: 새 `GUI/SettingsUi/GeneralTabLines` — 리얼톡 카드 머리 바로 아래 첫 설명(기본 보기)과 '내 감정' 카드(고급 — 카드째 숨는다) 맨 아래 안내를 자비스 탭 카드의 줄 견본을 복제한 안내 줄로(`RuntimeRows.RowTemplate` + `TemplateRowFactory.Note` — 소리·마이크 탭 마이크 안내 줄과 같은 꼴, 이름 앞붙이 `ViewRow_`), 설치는 `UiRuntimeBootstrap.Install`(말 시작·끝 감지 파일 카드 뒤). 화면 읽는 해상도 드롭다운은 선택지 글이 곧 저장값이던 묶기(`AddDropdownText`)를 자리 묶기(`AddDropdown` + `GeneralTabModel.PixelIndexOf`·`PixelValueAt`)로 바꾼다 — Task 3이 선택지 글을 쉬운 말로 구웠으므로 글로 묶으면 저장값이 '높음' 같은 글이 되어 `DesktopObserver`가 읽지 못한다(저장값은 옛 영어 이름 그대로). 화면 보는 간격 값 글은 `GeneralTabModel.IntervalLabel`("10초"). ③ 잠금: 잠금 화면 두 글·비밀번호 바꾸기 결과 넷·복구 안내(`LockController`·`.Recovery`)와 잠금 확인 카드의 기본 비밀번호 안내(`UiRuntimeBootstrap.Tabs`)를 `Settings/LockText`로(Task 1).

이 Task는 런타임 배선이라 새 EditMode 테스트가 없다 — 글은 Task 1이 시험했고, 화면은 Task 7의 실빌드 글 쏟기와 Task 8 캡처가 본다.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GeneralTabLines.cs` (+ `.meta`)
- Modify: `…/GUI/SettingsUi/AccessTokenRow.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.cs`, `…/GUI/SettingsUi/SettingsBindingInstaller.cs`, `…/GUI/Lock/LockController.cs`, `…/GUI/Lock/LockController.Recovery.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구)

- [ ] **Step 1: 서버 연결 탭 — 접속 코드 칸 이름, 다시 시작 확인 글, 기본 비밀번호 안내**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AccessTokenRow.cs` — «// 서버 탭 "접속 토큰" 행(보안 S2 2단계)의 런타임 동작 — 입»:

바꾸기 전:
```csharp
// 서버 탭 "접속 토큰" 행(보안 S2 2단계)의 런타임 동작 — 입력칸은 비밀번호처럼 가려 보이고(ContentType.Password) [보기]로 잠깐 드러냈다가
```
바꾼 뒤:
```csharp
// 서버 연결 탭 "접속 코드" 행(보안 S2 2단계 — 옛 이름 '접속 토큰', 용어 사전 '접속 코드' — 캐릭터 앱 C4c)의 런타임 동작 — 입력칸은 비밀번호처럼 가려 보이고
// (ContentType.Password) [보기]로 잠깐 드러냈다가
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AccessTokenRow.cs` — `LabelText` 근처:

바꾸기 전:
```csharp
        /// <summary>행 라벨(번역 키) — 서버 설명서(monitoring.md)에 적힌 이름 그대로.</summary>
        public const string LabelText = "접속 토큰";   // loc-key
```
바꾼 뒤:
```csharp
        /// <summary>행 라벨 — 씬 글자 표(Settings/SettingsLayoutSpec.AccessCodeLabel '접속 코드' — 베이커가 굽는 글)와 같은 값(옛 Editor/ServerFeatureUiBaker가 이 이름으로 구웠다).</summary>
        public const string LabelText = OpenMascotAI.Settings.SettingsLayoutSpec.AccessCodeLabel;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — «// 서버 재부팅 확인 카드·캡처 토글·설명서 버튼). Install()»:

바꾸기 전:
```csharp
// 서버 재부팅 확인 카드·캡처 토글·설명서 버튼). Install()이 부른다. 그래픽 탭 다이나믹 해상도 안내는 그 줄이 숨김(결정 3)이 되어 캐릭터 앱 C4a에서 지웠다. 2026-10 탭 재구성(스펙 2026-10-16
```
바꾼 뒤:
```csharp
// 서버 다시 시작 확인 카드·캡처 토글·설명서 버튼). Install()이 부른다. 문구는 해요체(캐릭터 앱 C4c — 잠금 안내는 Settings/LockText). 그래픽 탭 다이나믹 해상도 안내는 그 줄이 숨김(결정 3)이 되어 캐릭터 앱 C4a에서 지웠다. 2026-10 탭 재구성(스펙 2026-10-16
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — «/// 잠금 확인 카드의 안내(Notice) 바로 아래에 "비밀번호를 바»:

바꾸기 전:
```csharp
        /// 잠금 확인 카드의 안내(Notice) 바로 아래에 "비밀번호를 바꾼 적이 없다면 3545입니다." 한 줄을 붙인다(R8, 멱등).
```
바꾼 뒤:
```csharp
        /// 잠금 확인 카드의 안내(Notice) 바로 아래에 "비밀번호를 바꾼 적이 없다면 3545예요." 한 줄을 붙인다(R8, 멱등 — 글은 Settings/LockText).
        /// 기본 비밀번호가 화면에 보이는 문제는 2단계(공통 §9 잠금 보안)라 이 단계는 문구만 다듬는다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — «tmp.text = Loc.F("비밀번호를 바꾼 적이 없다면 {0}입니다»:

바꾸기 전:
```csharp
            tmp.text = Loc.F("비밀번호를 바꾼 적이 없다면 {0}입니다.", OpenMascotAI.Settings.LockPasswordHasher.DefaultPassword);
```
바꾼 뒤:
```csharp
            tmp.text = OpenMascotAI.Settings.LockText.DefaultPasswordHint(OpenMascotAI.Settings.LockPasswordHasher.DefaultPassword);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — «Loc.T("서버를 다시 시작할까요? 진행 중인 대화가 끊깁니다."), »:

바꾸기 전:
```csharp
                    Loc.T("서버를 다시 시작할까요? 진행 중인 대화가 끊깁니다."), Loc.T("다시 시작"), Loc.T("취소"),
```
바꾼 뒤:
```csharp
                    Loc.T("서버를 다시 시작할까요? 진행 중인 대화가 끊겨요."), Loc.T("다시 시작"), Loc.T("취소"),
```

- [ ] **Step 2: 일반 탭 — 안내 줄 둘, 해상도 자리 묶기, 간격 글**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GeneralTabLines.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/GeneralTabLines.cs
// 설정 창 '일반' 탭의 런타임 안내 줄 둘(스펙 2026-10-16 character-app-ui §3-6·§5-1, 캐릭터 앱 C4c) — 리얼톡 카드 머리 바로 아래 첫 설명
// "화면을 보고 먼저 말을 걸어요. 켜고 끄기는 트레이 메뉴 '리얼톡'에서 해요."(공통 §5-2 — 처음 나오는 고유 기능 이름에 한 줄 설명, 머리글은 짧게 두고
// 설명은 줄로), '내 감정' 카드(고급 — 카드째 숨는다) 맨 아래 실제 동작 안내. 글은 Settings/GeneralTabModel.
// 줄은 자비스 탭 카드의 비활성 RowTemplate을 복제한 안내 줄(TemplateRowFactory.Note — 글 길이만큼 늘어난다, 소리·마이크 탭 마이크 안내 줄과 같은 꼴)이고 이름 앞붙이
// SettingLevels.RuntimeRowPrefix(베이커 순서 검사·기동 자가 점검·표지 없는 줄 찾기 밖 — 카드의 단계를 따른다). 보이고 숨기는 것은 카드의 SetActive뿐(투명 창).
// 부르는 곳: UiRuntimeBootstrap.Install(말 시작·끝 감지 파일 카드 뒤 — 멱등, 이미 있으면 그대로).
// EN: Two runtime hint lines on the General tab — the RealTalk one-line description under the card header and the note under
//     "Send emotional state" (advanced card). Cloned from the Jarvis row template; reserved runtime-row names.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>'일반' 탭 안내 줄 둘 — 리얼톡 첫 설명·'내 감정' 안내.</summary>
    public static class GeneralTabLines
    {
        /// <summary>리얼톡 카드 첫 설명 줄 이름(카드 머리 바로 아래).</summary>
        public const string RealTalkIntroName = SettingLevels.RuntimeRowPrefix + "RealTalkIntro";
        /// <summary>'내 감정' 카드 안내 줄 이름(카드 맨 아래).</summary>
        public const string EmotionHintName = SettingLevels.RuntimeRowPrefix + "EmotionHint";

        /// <summary>일반 페이지의 두 카드에 줄을 만든다(멱등). Content·자비스 RowTemplate이 없으면 경고 한 줄로 끝낸다.</summary>
        public static void Install(RectTransform settingRt)
        {
            var content = settingRt != null ? settingRt.Find("ContentArea/Etc/Viewport/Content") : null;   // 일반(페이지 이름은 옛 Etc 그대로)
            var template = RuntimeRows.RowTemplate(settingRt);
            if (content == null || template == null)
            {
                Debug.LogWarning("[SettingsView] 일반 탭 안내 줄 생략 — Content " + (content != null) + ", 자비스 RowTemplate " + (template != null));
                return;
            }
            int made = 0;
            var realTalk = content.Find("RealTalkCard");
            if (AddLine(realTalk, template, RealTalkIntroName, GeneralTabModel.RealTalkIntro, 1)) made++;   // 카드 머리(0) 바로 아래
            var emotion = content.Find("EmotionAnalysisCard");
            if (AddLine(emotion, template, EmotionHintName, GeneralTabModel.EmotionHint, emotion != null ? emotion.childCount : 0)) made++;   // 맨 아래
            Debug.Log("[SettingsView] 일반 탭 안내 줄 설치 — " + made + "/2 (리얼톡 첫 설명·'내 감정' 안내)");
        }

        /// <summary>card의 index 자리에 안내 줄 하나 — 이미 있으면 그대로 true, 카드나 템플릿 라벨이 없으면 false.</summary>
        static bool AddLine(Transform card, RectTransform template, string name, string text, int index)
        {
            if (card == null) return false;
            if (card.Find(name) != null) return true;
            var label = TemplateRowFactory.Note(template, card, Loc.T(text));
            if (label == null) return false;
            var row = label.transform.parent;   // Note 줄("Note") — 라벨의 부모
            row.name = name;
            row.SetSiblingIndex(Mathf.Clamp(index, 0, card.childCount - 1));
            return true;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GeneralTabLines.cs.meta`

```text
fileFormatVersion: 2
guid: bdeeb6ac64ef4589a19c8f38ff41c900
```

설치(말 시작·끝 감지 파일 카드 뒤 — 기동 자가 점검은 `ViewRow_` 줄을 건너뛴다):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — «SettingsUi.VadCardView.Install(ctx.Setti»:

바꾸기 전:
```csharp
            SettingsUi.VadCardView.Install(ctx.SettingRt, gm.AudioModelDownloader);
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
```
바꾼 뒤:
```csharp
            SettingsUi.VadCardView.Install(ctx.SettingRt, gm.AudioModelDownloader);
            // 일반 탭 안내 줄 둘(스펙 §3-6, 캐릭터 앱 C4c) — 리얼톡 카드 머리 아래 첫 설명(기본), '내 감정' 카드(고급)의 안내
            SettingsUi.GeneralTabLines.Install(ctx.SettingRt);
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs` — «// 구 SetMinSendInterval 미리보기: 1~60s 표시 +»:

바꾸기 전:
```csharp
                    // 구 SetMinSendInterval 미리보기: 1~60s 표시 + 옵저버 즉시 반영
                    float val = Mathf.Lerp(1f, 60f, t);
                    SetText(gm, UISettingEnums.TextsEnum.MinSendIntervalText, $"{val:F1}s");
                    var observer = Observer;
                    if (observer != null) observer.minSendInterval = val;
                });
            AddDropdownText(Pick(dd, (int)UISettingEnums.DropDownEnum.RealtimePixel, "RealtimePixel"),
                () => S.desktop.realTalkPixel, v => S.desktop.realTalkPixel = v);
```
바꾼 뒤:
```csharp
                    // 구 SetMinSendInterval 미리보기: 1~60초 표시 + 옵저버 즉시 반영. 값 글은 단위를 붙인 정수("10초" — 옛 "10.0s", 캐릭터 앱 C4c)
                    float val = Mathf.Lerp(1f, 60f, t);
                    SetText(gm, UISettingEnums.TextsEnum.MinSendIntervalText, GeneralTabModel.IntervalLabel(val));
                    var observer = Observer;
                    if (observer != null) observer.minSendInterval = val;
                });
            // 화면 읽는 해상도 — 선택지 글은 쉬운 말(씬 — 낮음·보통·높음·최고, 영어 화면은 번역), 저장값은 옛 영어 이름 그대로(DesktopObserver가 읽는다).
            // 글이 아니라 자리로 묶는다(캐릭터 앱 C4c — 전에는 선택지 글이 곧 저장값이라 글을 바꿀 수 없었다)
            AddDropdown(Pick(dd, (int)UISettingEnums.DropDownEnum.RealtimePixel, "RealtimePixel"),
                () => GeneralTabModel.PixelIndexOf(S.desktop.realTalkPixel), v => S.desktop.realTalkPixel = GeneralTabModel.PixelValueAt(v));
```

- [ ] **Step 3: 잠금 — 잠금 화면·결과·복구 글**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/LockController.cs` — «// '비밀번호'로 통일(C16) — 잠금 화면 입력칸·비밀번호 탭과 같»:

바꾸기 전:
```csharp
            // '비밀번호'로 통일(C16) — 잠금 화면 입력칸·비밀번호 탭과 같은 말.
            lockToggleText.text = bootLocked
                ? Loc.T("잠긴 상태로 강제 재시작 되었습니다\n비밀번호를 입력해 주세요")
                : Loc.T("시스템이 잠겨있습니다.\n비밀번호를 입력해 주세요.");
```
바꾼 뒤:
```csharp
            // '비밀번호'로 통일(C16) — 잠금 화면 입력칸·비밀번호 탭과 같은 말. 해요체(캐릭터 앱 C4c — 글은 Settings/LockText)
            lockToggleText.text = bootLocked ? LockText.LockedAfterRestart : LockText.Locked;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/LockController.cs` — «ShowPasswordCheckMsg(Loc.T("입력칸은 비어있으면 안»:

바꾸기 전:
```csharp
                ShowPasswordCheckMsg(Loc.T("입력칸은 비어있으면 안됩니다."));
                return;
            }

            if (!VerifyPassword(oldPw.Trim()))
            {
                ShowPasswordCheckMsg(Loc.T("비밀번호가 틀렸습니다."));
                return;
            }

            if (!string.Equals(newPw.Trim(), newPwCheck.Trim(), StringComparison.Ordinal))
            {
                ShowPasswordCheckMsg(Loc.T("확인용 비밀번호가 일치하지 않습니다."));
```
바꾼 뒤:
```csharp
                ShowPasswordCheckMsg(LockText.EmptyField);
                return;
            }

            if (!VerifyPassword(oldPw.Trim()))
            {
                ShowPasswordCheckMsg(LockText.WrongPassword);
                return;
            }

            if (!string.Equals(newPw.Trim(), newPwCheck.Trim(), StringComparison.Ordinal))
            {
                ShowPasswordCheckMsg(LockText.Mismatch);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/LockController.cs` — «ShowPasswordCheckMsg(Loc.T("비밀번호를 변경했습니다»:

바꾸기 전:
```csharp
            ShowPasswordCheckMsg(Loc.T("비밀번호를 변경했습니다."), success: true);
```
바꾼 뒤:
```csharp
            ShowPasswordCheckMsg(LockText.Changed, success: true);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/LockController.cs` — «if (_unlockAnnounceLabel) _unlockAnnounc»:

바꾸기 전:
```csharp
                if (_unlockAnnounceLabel) _unlockAnnounceLabel.text = Loc.T("비밀번호가 틀렸습니다.");
```
바꾼 뒤:
```csharp
                if (_unlockAnnounceLabel) _unlockAnnounceLabel.text = LockText.WrongPassword;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/LockController.Recovery.cs` — `ForgotLabel` 근처:

바꾸기 전:
```csharp
        const string ForgotLabel = "비밀번호를 잊었나요?";   // loc-key
        const string RecoveryNotice = "설정을 처음 상태로 되돌리면 잠금이 풀립니다.\n대화 기록과 기억은 서버에 그대로 남습니다.";   // loc-key
        const string RecoveryOkLabel = "되돌리기";   // loc-key
```
바꾼 뒤:
```csharp
        const string ForgotLabel = "비밀번호를 잊었나요?";   // loc-key
        const string RecoveryOkLabel = "되돌리기";   // loc-key
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/LockController.Recovery.cs` — «SetChildText(Object.Instantiate(main.gam»:

바꾸기 전:
```csharp
            SetChildText(Object.Instantiate(main.gameObject, view, false), Loc.T(RecoveryNotice));
```
바꾼 뒤:
```csharp
            SetChildText(Object.Instantiate(main.gameObject, view, false), OpenMascotAI.Settings.LockText.RecoveryNotice);   // 해요체(캐릭터 앱 C4c — 2단계 잠금 보안 전까지 문구만)
```

- [ ] **Step 4: 컴파일 확인, 남은 옛 글 찾기**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.GeneralTabModelTests|OpenMascotAI.Settings.Tests.LockTextTests|OpenMascotAI.Settings.Tests.RowTemplateSceneTests|OpenMascotAI.Settings.Tests.SettingLevelsTests", "-testResults", "$Proj\Logs\c4cd_t4.xml", "-logFile", "$Proj\Logs\c4cd_t4.log")
Read-TestRun "$Proj\Logs\c4cd_t4.xml"
Show-CompileErrors "$Proj\Logs\c4cd_t4.log"
$T4 = @("GUI/SettingsUi/AccessTokenRow.cs", "GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs", "GUI/Bootstrap/UiRuntimeBootstrap.cs", "GUI/SettingsUi/SettingsBindingInstaller.cs", "GUI/Lock/LockController.cs", "GUI/Lock/LockController.Recovery.cs", "GUI/SettingsUi/GeneralTabLines.cs") | ForEach-Object { "OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/$_" }
Select-String -Path $T4 -Pattern 'Loc\.[TF]\("[^"]*(니다|니까|토큰|재부팅|가이드|About me|로그 창|매핑|디버그|GPU)|GetComponent<\w+>\(\) \?\? [\w.]*AddComponent' | ForEach-Object { "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
```

Expected: `total=41 passed=41 failed=0`(GeneralTabModel 4 + LockText 3 + RowTemplateScene 2 + SettingLevels 32), `error CS` 없음(서버 연결·일반·잠금 탭 배선과 부트스트랩이 컴파일된다), 찾기는 아무 줄도 없다(이 Task가 고친·만든 파일에 합니다체·옛 이름('토큰'·'재부팅'·'가이드'·'로그 창'·'매핑'·'디버그')·'GPU'가 든 `Loc` 글과 `GetComponent<…>() ?? AddComponent` 꼴이 남지 않았다). 줄이 나오면 그 자리의 옛 글을 위 편집처럼 바꾼다.

- [ ] **Step 5: 번역 표 — `sync` 한 번, 채움 하나**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +1 −10 → 1018개`, `web: +0 −0 → 1702개`. 지운 것은 옛 글 열 — 잠금 화면 둘("시스템이 잠겨있습니다.\n비밀번호를 입력해 주세요."·"잠긴 상태로 강제 재시작 되었습니다\n비밀번호를 입력해 주세요"), 결과 넷("입력칸은 비어있으면 안됩니다."·"비밀번호가 틀렸습니다."·"확인용 비밀번호가 일치하지 않습니다."·"비밀번호를 변경했습니다."), 옛 복구 안내, "비밀번호를 바꾼 적이 없다면 {0}입니다.", "서버를 다시 시작할까요? 진행 중인 대화가 끊깁니다.", '접속 토큰'(옛 칸 이름 상수 — 씬 글은 Task 3에서 빠졌다); 더한 것은 아래 채움의 하나(새 다시 시작 확인 글 — 잠금 글·안내 줄 글은 Task 1에서 넣었다). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c4cd_t4_client.json`

```json
{
 "서버를 다시 시작할까요? 진행 중인 대화가 끊겨요.": "Restart the server? The current conversation will be cut off."
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c4cd_t4_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `client: 1개 채움`, `[]`, `OK`.

- [ ] **Step 6: 정적 게이트 기준치 줄이기**

옛 글이 사라져 기준치 12건이 고쳐졌다(합니다체 9 — 위 잠금·다시 시작 글들; 금지어 '토큰' 한국어·영어 2와 옛 이름 '접속 토큰' 1 — 옛 칸 이름):

```powershell
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
```

Expected: 첫 실행 종료 코드 1 — `고쳐짐(기준치에서 지운다 — --prune): …` 12줄, `위반 82건 · 기준치 89건 · 예외 5건 · 새 위반 0 · 고쳐짐 12`; `--prune` → `기준치 −12 · 예외 −0 → 기준치 77건`; 다시 → `위반 82건 · 기준치 77건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`. 새 위반이 나오면 멈추고 그 문구(또는 채움의 영어)를 고친다.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GeneralTabLines.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GeneralTabLines.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AccessTokenRow.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/LockController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/LockController.Recovery.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 서버 연결·일반·잠금 탭 런타임 — 접속 코드 칸 이름은 글자 표 한 곳, [서버 다시 시작] 확인 글 해요체, 일반 탭 안내 줄 둘(GeneralTabLines — 리얼톡 첫 설명·'내 감정' 안내), 화면 읽는 해상도를 글이 아닌 자리로 묶기(저장값 Low~Ultra 그대로)·간격 값 '10초', 잠금 화면·비밀번호 바꾸기·복구 글을 LockText로, 번역 표 sync, 정적 게이트 기준치 89 → 77 — 스펙 2026-10-16 character-app-ui §3-5·§3-6·§3-7·§5, 캐릭터 앱 C4c

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 5: 업데이트·도움말 탭 런타임 — 아직 없음 판정 전달, '▸ 자세히'·서버 안내 줄, 도움말 불러오는 중 글·`-guidebuiltin`, 내장 요약본 다시 쓰기

화면에 붙인다(스펙 §3-8·§5-1). ① 업데이트: `UpdateChecker.FetchLatest`의 알림이 셋째 값(아직 올라온 버전 없음 — 응답 404이거나 최신 릴리스에 이 앱의 zip이 없음, Task 2의 `ReleaseFeed` 새 겹)을 넘기고, 업데이트 탭(`UpdateTabController`)이 그것을 `UpdateTabModel.Evaluate`에 준다 — '최신 버전' 줄은 쉬운 말 둘 가운데 하나, 원문은 그 줄 바로 아래 C2의 `DetailToggle`('▸ 자세히' — 글이 없으면 줄째 숨는다, 다시 확인하는 동안 접는다), 카드 맨 아래에 서버 버전 안내 줄(자비스 탭 카드의 줄 견본 복제 — 이름 앞붙이 `ViewRow_`). 시작 화면(`IntroFlowController`)은 셋째 값을 쓰지 않는다(지금처럼 조용히 넘어간다). ② 도움말: 불러오는 중 글 "도움말을 불러오는 중…"(옛 '가이드를 …'), 검사 인자 `-guidebuiltin`이면 원격 문서·캐시를 건너뛰고 내장 요약본을 바로 그린다(무인 글 쏟기·캡처용 — 저장 안 함, Task 2의 `UiDebugArgs.GuideBuiltIn`). 내장 요약본(`GuideViewer.Sections` — 인터넷·캐시가 없을 때 탭에 나오는 글, 본문은 지금처럼 한국어 설명서 말투(합니다체 — 문구 게이트 ③ 밖))을 지금 화면에 맞게 다시 쓴다: 설정 창 탭 11개(옛 14개 목록 — 'About me'·'디버그'·'가이드' 등), '고급 설정 보기'와 개발자 도구, '바로 저장'(옛 '즉시 적용'), '표정·모션 설정'(옛 '매핑 편집'), 접속 코드(옛 '접속 토큰'), 소리·마이크·일반 탭, '화면 읽는 해상도는 높음 이상'(옛 'High'), 관리 패널 홈 [시작], 대화 기록 창(옛 '로그 창'), '비밀번호를 잊었나요?', 문제 해결 줄을 지금 이름으로 — 기본 화면 금지어 없이. 트레이 메뉴 절은 지금 트레이에 보이는 이름 그대로 적는다(도움말·정보는 Task 2가 트레이에서도 바꿨다; '마스코트 표시'·'조용한 모드'는 트레이 이름 단계(C7)가 트레이와 이 절을 함께 고친다 — 그 둘은 문구 게이트 ②(옛 이름)에 걸려 예외 둘로 둔다, 이유와 함께). 원격 문서 주소·캐시·3단 폴백은 그대로다(깃북 원본으로 바꾸지 않는다 — 사용자 결정).

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/UpdateChecker.cs`, `…/Intro/IntroFlowController.cs`, `…/GUI/SettingsUi/UpdateTabController.cs`, `…/GUI/Guide/GuideDocument.cs`, `…/GUI/Guide/GuideViewer.Sections.cs`, `scripts/ui/client_copy_gate.json`(예외 둘 + 도구), `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구)

- [ ] **Step 1: 업데이트 — 아직 없음 전달, '▸ 자세히'·서버 안내 줄**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/UpdateChecker.cs` — `FetchLatest` 근처:

바꾸기 전:
```csharp
        /// <summary>latest 릴리스 1회 조회. 실패는 (null, 이유) — 호출부는 조용히 통과한다.
        /// overrideActive: feedUrlOverride 사용 중(https 강제 해제).</summary>
        public static IEnumerator FetchLatest(string apiUrl, bool overrideActive, Action<ReleaseInfo, string> done)
        {
            if (!IsAllowedUrl(apiUrl, overrideActive)) { done(null, Loc.F("허용되지 않는 URL 스킴: {0}", apiUrl)); yield break; }
            using var req = UnityWebRequest.Get(apiUrl);
            req.timeout = ApiTimeoutSec;
            req.SetRequestHeader("Accept", "application/vnd.github+json");
            req.SetRequestHeader("User-Agent", "OpenMascotAI/" + Application.version);
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { done(null, Loc.F("API 실패: {0} {1}", req.responseCode, req.error)); yield break; }
            if (!ReleaseFeed.TryParse(req.downloadHandler.text, out var info, out var err)) { done(null, Loc.F("응답 해석 실패: {0}", err)); yield break; }
            done(info, null);
```
바꾼 뒤:
```csharp
        /// <summary>latest 릴리스 1회 조회. 실패는 (null, 이유, 아직 올라온 버전 없음) — 시작 화면은 조용히 통과하고, 설정창 업데이트 탭만 둘째·셋째 값을 보인다
        /// (셋째 = 응답 404이거나 최신 릴리스에 이 앱의 zip이 없음 — '아직 올라온 새 버전이 없어요', 관리 패널 업데이트 탭과 같은 규칙, 캐릭터 앱 C4d).
        /// overrideActive: feedUrlOverride 사용 중(https 강제 해제).</summary>
        public static IEnumerator FetchLatest(string apiUrl, bool overrideActive, Action<ReleaseInfo, string, bool> done)
        {
            if (!IsAllowedUrl(apiUrl, overrideActive)) { done(null, Loc.F("허용되지 않는 URL 스킴: {0}", apiUrl), false); yield break; }
            using var req = UnityWebRequest.Get(apiUrl);
            req.timeout = ApiTimeoutSec;
            req.SetRequestHeader("Accept", "application/vnd.github+json");
            req.SetRequestHeader("User-Agent", "OpenMascotAI/" + Application.version);
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { done(null, Loc.F("API 실패: {0} {1}", req.responseCode, req.error), req.responseCode == 404); yield break; }
            if (!ReleaseFeed.TryParse(req.downloadHandler.text, out var info, out var err, out var noClientZip)) { done(null, Loc.F("응답 해석 실패: {0}", err), noClientZip); yield break; }
            done(info, null, false);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «yield return UpdateChecker.FetchLatest(U»:

바꾸기 전:
```csharp
            yield return UpdateChecker.FetchLatest(UpdateChecker.ApiUrl(u.feedUrlOverride), overrideActive, (i, e) => { info = i; err = e; });
```
바꾼 뒤:
```csharp
            yield return UpdateChecker.FetchLatest(UpdateChecker.ApiUrl(u.feedUrlOverride), overrideActive, (i, e, _) => { info = i; err = e; });   // 셋째(아직 없음)는 업데이트 탭만 쓴다
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/UpdateTabController.cs` — «// 설정창 '업데이트' 탭 컨트롤러 — 버전 표시·GitHub 최신 확»:

바꾸기 전:
```csharp
// 설정창 '업데이트' 탭 컨트롤러 — 버전 표시·GitHub 최신 확인·[변경 내용 보기](릴리스 페이지, A8 #14)·[지금 업데이트](pendingTag 저장 후 재시작).
// UiRuntimeBootstrap.Tabs가 페이지에 AddComponent 후 Bind를 부른다. 문구·판정은 UpdateTabModel(순수), 조회는 UpdateChecker.
// EN: Settings 'Update' tab: shows current/latest version, checks GitHub releases, and stages an update by saving
//     pendingTag then restarting. Attached and bound by UiRuntimeBootstrap.Tabs; logic lives in UpdateTabModel/UpdateChecker.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using OpenMascotAI.Intro;
using OpenMascotAI.Localization;
```
바꾼 뒤:
```csharp
// 설정창 '업데이트' 탭 컨트롤러 — 버전 표시·GitHub 최신 확인·[바뀐 점 보기 ↗](릴리스 페이지, A8 #14)·[지금 업데이트](pendingTag 저장 후 재시작).
// UiRuntimeBootstrap.Tabs가 페이지에 AddComponent 후 Bind를 부른다. 문구·판정은 UpdateTabModel(순수), 조회는 UpdateChecker.
// 확인 실패는 '최신 버전' 줄에 쉬운 말 둘 중 하나, 원문(응답 코드·오류 글)은 그 줄 바로 아래 '▸ 자세히'(DetailToggle)에만 둔다. 카드 맨 아래에 서버도 같은 버전으로
// 맞추라는 안내 한 줄(스펙 2026-10-16 character-app-ui §3-8, 캐릭터 앱 C4d — 두 줄 모두 런타임 줄, 이름 앞붙이 SettingLevels.RuntimeRowPrefix).
// EN: Settings 'Update' tab: shows current/latest version, checks GitHub releases, and stages an update by saving
//     pendingTag then restarting. Attached and bound by UiRuntimeBootstrap.Tabs; logic lives in UpdateTabModel/UpdateChecker.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Intro;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/UpdateTabController.cs` — `DetailName` 근처:

바꾸기 전:
```csharp
        TMP_Text _current, _latest;
```
바꾼 뒤:
```csharp
        /// <summary>'최신 버전' 줄 아래 '▸ 자세히' 이름(런타임 예약 앞붙이 — 표지 없는 줄 찾기·기동 자가 점검 밖).</summary>
        public const string DetailName = SettingLevels.RuntimeRowPrefix + "UpdateDetail";
        /// <summary>카드 맨 아래 서버 버전 안내 줄 이름.</summary>
        public const string ServerNoteName = SettingLevels.RuntimeRowPrefix + "UpdateServerNote";

        TMP_Text _current, _latest;
        DetailToggle _detail;   // 확인 실패의 원문(응답 코드·오류 글) — 글이 없으면 줄째 숨는다
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/UpdateTabController.cs` — «_latest.text = UpdateTabModel.IdleText;»:

바꾸기 전:
```csharp
            _latest.text = UpdateTabModel.IdleText;
            SetUpdateNowEnabled(false);
```
바꾼 뒤:
```csharp
            _latest.text = UpdateTabModel.IdleText;
            AddRuntimeRows(page, card);
            SetUpdateNowEnabled(false);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/UpdateTabController.cs` — `SetUpdateNowEnabled` 근처:

바꾸기 전:
```csharp
        }

        /// <summary>버튼 interactable과 라벨 색을 함께 맞춘다 — 비활성 상태에서도 Accent로 남아 활성처럼 보이던 문제(리뷰).</summary>
        void SetUpdateNowEnabled(bool on)
```
바꾼 뒤:
```csharp
        }

        /// <summary>
        /// 런타임 줄 둘(멱등) — '최신 버전' 줄 바로 아래 '▸ 자세히'(처음엔 글이 없어 숨는다), 카드 맨 아래 서버 버전 안내(자비스 탭 카드의 RowTemplate을 복제한
        /// 안내 줄 — TemplateRowFactory.Note). 견본이나 글꼴이 없으면 그 줄만 건너뛴다(탭의 다른 배선은 그대로).
        /// </summary>
        void AddRuntimeRows(Transform page, Transform card)
        {
            var latestRow = card.Find("LatestVersionRow");
            var existing = card.Find(DetailName);
            _detail = existing != null ? existing.GetComponent<DetailToggle>() : DetailToggle.Create(card, _latest, DetailName);
            if (_detail != null && latestRow != null) _detail.transform.SetSiblingIndex(latestRow.GetSiblingIndex() + 1);
            if (card.Find(ServerNoteName) != null) return;
            var settingRt = page.parent != null ? page.parent.parent : null;   // ContentArea/Update → SettingPanel
            var template = RuntimeRows.RowTemplate(settingRt);
            var note = template != null ? TemplateRowFactory.Note(template, card, UpdateTabModel.ServerNote) : null;
            if (note != null) note.transform.parent.name = ServerNoteName;   // Note 줄("Note")은 카드 맨 끝에 생긴다
            else Debug.LogWarning("[UpdateTab] 서버 버전 안내 줄 생략 — 자비스 RowTemplate " + (template != null));
        }

        /// <summary>버튼 interactable과 라벨 색을 함께 맞춘다 — 비활성 상태에서도 Accent로 남아 활성처럼 보이던 문제(리뷰).</summary>
        void SetUpdateNowEnabled(bool on)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/UpdateTabController.cs` — «/// <summary>[변경 내용 보기]를 켜고 끈다 — [지금 업데이»:

바꾸기 전:
```csharp
        /// <summary>[변경 내용 보기]를 켜고 끈다 — [지금 업데이트]와 같은 규칙으로 라벨 색도 맞춘다(보조 버튼이라 켜져도 Accent가 아니라 본문 색).</summary>
```
바꾼 뒤:
```csharp
        /// <summary>[바뀐 점 보기 ↗]를 켜고 끈다 — [지금 업데이트]와 같은 규칙으로 라벨 색도 맞춘다(보조 버튼이라 켜져도 Accent가 아니라 본문 색).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/UpdateTabController.cs` — «/// <summary>[변경 내용 보기] — 마지막으로 확인한 릴리스 »:

바꾸기 전:
```csharp
        /// <summary>[변경 내용 보기] — 마지막으로 확인한 릴리스 페이지를 기본 브라우저로 연다(https만). 메인 창 최상위를 먼저 내려 브라우저가
```
바꾼 뒤:
```csharp
        /// <summary>[바뀐 점 보기 ↗] — 마지막으로 확인한 릴리스 페이지를 기본 브라우저로 연다(https만). 메인 창 최상위를 먼저 내려 브라우저가
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/UpdateTabController.cs` — «SetUpdateNowEnabled(false);»:

바꾸기 전:
```csharp
            SetUpdateNowEnabled(false);
            SetNotesEnabled(false);
            var u = S.Current.update;
            bool overrideActive = !string.IsNullOrWhiteSpace(u.feedUrlOverride);
            ReleaseInfo info = null; string err = null;
            yield return UpdateChecker.FetchLatest(UpdateChecker.ApiUrl(u.feedUrlOverride), overrideActive, (i, e) => { info = i; err = e; });
            _info = info;
            var view = UpdateTabModel.Evaluate(Application.version, info?.Tag, err);
            _latest.text = view.LatestText;
```
바꾼 뒤:
```csharp
            if (_detail != null) _detail.SetDetail("");   // 지난 실패의 원문은 다시 확인하는 동안 접는다
            SetUpdateNowEnabled(false);
            SetNotesEnabled(false);
            var u = S.Current.update;
            bool overrideActive = !string.IsNullOrWhiteSpace(u.feedUrlOverride);
            ReleaseInfo info = null; string err = null; bool noRelease = false;
            yield return UpdateChecker.FetchLatest(UpdateChecker.ApiUrl(u.feedUrlOverride), overrideActive, (i, e, none) => { info = i; err = e; noRelease = none; });
            _info = info;
            var view = UpdateTabModel.Evaluate(Application.version, info?.Tag, err, noRelease);
            _latest.text = view.LatestText;
            if (_detail != null) _detail.SetDetail(view.Detail);   // 원문은 '▸ 자세히'에만(글이 없으면 줄째 숨는다)
```

- [ ] **Step 2: 도움말 — 불러오는 중 글·`-guidebuiltin`, 내장 요약본**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Guide/GuideDocument.cs` — «// 설정창 '가이드' 탭 본문 로더 — 원격 마크다운(GuideSour»:

바꾸기 전:
```csharp
// 설정창 '가이드' 탭 본문 로더 — 원격 마크다운(GuideSource 주소)을 받아 GuideMarkdown으로 블록화하고 카드/표/이미지로 그린다.
```
바꾼 뒤:
```csharp
// 설정창 '도움말' 탭(옛 가이드) 본문 로더 — 원격 마크다운(GuideSource 주소)을 받아 GuideMarkdown으로 블록화하고 카드/표/이미지로 그린다.
// 검사·촬영 인자 -guidebuiltin(Settings/UiDebugArgs — 캐릭터 앱 C4d)이면 원격·캐시를 건너뛰고 내장 요약본을 바로 그린다(같은 글을 쏟고 찍게).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Guide/GuideDocument.cs` — «BuildNotice(OpenMascotAI.Localization.Lo»:

바꾸기 전:
```csharp
            BuildNotice(OpenMascotAI.Localization.Loc.T("가이드를 불러오는 중…"));

            string markdown = null;
```
바꾼 뒤:
```csharp
            BuildNotice(OpenMascotAI.Localization.Loc.T("도움말을 불러오는 중…"));

            string markdown = null;
            if (OpenMascotAI.Settings.UiDebugArgs.GuideBuiltIn(System.Environment.GetCommandLineArgs()))
            {
                // -guidebuiltin(검사·촬영용, 저장 안 함) — 네트워크·캐시와 상관없이 앱에 든 요약본(아래 3단 폴백 그대로, 캐시도 쓰지 않는다)
                Debug.Log("[Guide] -guidebuiltin — 원격 문서·캐시를 건너뛰고 내장 요약본으로");
                Clear();
                GuideViewer.BuildInline(_content, _font);
                _complete = true;
                yield break;
            }
```

요약본 표(섹션 여섯 — 시작하기·캐릭터 조작·시스템 트레이 메뉴·설정 창·문제 해결·자세한 설명서):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Guide/GuideViewer.Sections.cs` — «// 바뀌었고 탭은 5개가 아니라 14개다). 이름을 바꿀 때는 이 표도»:

바꾸기 전:
```csharp
        // 바뀌었고 탭은 5개가 아니라 14개다). 이름을 바꿀 때는 이 표도 함께 고친다.
        /// <summary>내장 요약 섹션 — 표시 순서대로 (제목, 본문). BuildBody·BuildInline이 읽는다.</summary>
```
바꾼 뒤:
```csharp
        // 바뀌었고 탭은 5개가 아니라 14개다). 이름을 바꿀 때는 이 표도 함께 고친다.
        // 2026-10-22 갱신(캐릭터 앱 C4d — 스펙 2026-10-16 character-app-ui §3-8): 탭 11개(개발자 도구는 '고급 설정 보기')·관리 패널 홈 [시작]·'바로 저장'·
        // '표정·모션 설정'·접속 코드·소리·마이크·일반·'설정 초기화'(일반 탭 맨 아래)·'화면 읽는 해상도'. 금지어(기본 화면)는 쓰지 않는다. 트레이 메뉴 절은 지금
        // 트레이 이름 그대로 — 도움말·정보는 C4d가 트레이에서도 바꿨고, 나머지(로그·조용한 모드·마스코트 표시 등)는 트레이 이름 단계(C7)가 트레이와 이 절을 함께 고친다.
        /// <summary>내장 요약 섹션 — 표시 순서대로 (제목, 본문). BuildBody·BuildInline이 읽는다.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Guide/GuideViewer.Sections.cs` — «"대답하려면 서버가 켜져 있어야 합니다. 서버 관리 패널의 모니터링 탭에»:

바꾸기 전:
```csharp
             "대답하려면 서버가 켜져 있어야 합니다. 서버 관리 패널의 모니터링 탭에서 '시작'을 " +
```
바꾼 뒤:
```csharp
             "대답하려면 서버가 켜져 있어야 합니다. 관리 패널 홈에서 [시작]을 " +
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Guide/GuideViewer.Sections.cs` — «"· 설정 / 로그 — 각 창을 엽니다.\n" +»:

바꾸기 전:
```csharp
             "· 설정 / 로그 — 각 창을 엽니다.\n" +
             "· 새 대화 시작 — 지금 대화는 목록에 남고 새 대화를 엽니다. 로그 창 왼쪽 목록에서 언제든 돌아갈 수 있습니다.\n" +
             "· 마스코트 표시 — 체크를 끄면 캐릭터를 숨기고, 다시 켜면 보입니다. 잠겨 있어도 쓸 수 있습니다.\n" +
             "· 가운데로 불러오기 — 캐릭터를 화면 가운데로 되돌립니다.\n" +
             "· 위치·크기 초기화 — 캐릭터 위치와 크기를 처음으로 되돌립니다.\n" +
             "· 마이크 / 조용한 모드 / 리얼톡 / 생각 모드 / 자비스 모드 — 기능 켬·끔(체크 표시로 상태 확인). " +
             "조용한 모드는 목소리 없이 글로만 답합니다.\n" +
             "· 상태등 왼쪽에 표시 — 화면 하단 상태등의 위치를 좌/우로 전환합니다.\n" +
             "· 잠금 / 가이드 / About me — 화면 잠금, 이 설명서, 개발자 정보.\n" +
             "· 비밀번호 관리 / 설정 초기화 / 업데이트.\n" +
             "· 재시작 / 종료."),

            ("설정 창",
             "왼쪽에 탭이 위에서부터 이렇게 있습니다.\n" +
             "캐릭터 · 그래픽 · 자비스 · 음성 · 사운드 · 서버 · 기타 · 잠금 · 비밀번호 · " +
             "업데이트 · 초기화 · 디버그 · 가이드 · About me\n" +
             "타이틀바를 끌어 창을 옮기고 모서리를 끌어 크기를 바꿉니다. 하단 '확인'으로 저장하고, " +
             "'취소'는 저장 없이 닫습니다. 저장하지 않은 변경이 있으면 X나 Esc로 닫을 때 한 번 묻습니다. " +
             "'즉시 적용' 표시가 있는 카드는 바꾸는 즉시 저장됩니다.\n" +
             "· 캐릭터 — 캐릭터 가져오기·교체, 감정 이미지, 크기와 움직임. '매핑 편집'에서 " +
             "표정·모션을 조정합니다.\n" +
             "· 서버 — 주소·포트·접속 토큰(다른 컴퓨터의 서버가 토큰을 켰을 때만)과 연결 상태.\n" +
             "· 사운드 — 목소리가 나갈 출력 장치와 볼륨, 마이크. 출력 장치는 고르는 즉시 바뀌니 " +
             "'소리 테스트'로 확인하세요.\n" +
             "· 기타 — 리얼톡(분석 해상도는 High 이상 권장, 캡처 디스플레이, 말 거는 정도), " +
             "하루 첫 인사와 표시 언어."),

            ("문제 해결",
             "· 대답이 없을 때 — 서버가 켜져 있는지 확인한 뒤, 설정 > 서버에서 주소·포트를 " +
             "확인하고 적용하세요. 화면 하단 상태등이 연결 상태를 표시합니다.\n" +
             "· 소리가 안 날 때 — 설정 > 사운드의 출력 장치를 '소리 테스트'로 확인하고, " +
             "서버 관리 패널에서 음성 합성이 켜져 있는지 보세요.\n" +
             "· 마이크가 안 잡힐 때 — 트레이 메뉴의 마이크가 켜져 있는지, 설정 > 사운드의 " +
             "마이크 장치가 맞는지 확인하세요.\n" +
             "· 트레이 아이콘이 안 보일 때 — 캐릭터를 마우스 오른쪽 버튼으로 누르면 같은 메뉴가 " +
             "열립니다. 트레이 등록에 실패하면 프로그램이 작업표시줄에 그대로 남습니다. 재시작하면 " +
             "대부분 복구됩니다.\n" +
             "· 비밀번호를 잊었을 때 — 설정 > 초기화로 설정을 되돌리는 수밖에 없습니다. " +
             "대화 기록은 서버에 있어 지워지지 않습니다."),

            ("자세한 설명서",
             "지금 보이는 글은 인터넷에 연결되지 않았을 때의 요약본입니다.\n" +
             "전체 설명서는 아래 주소에 있습니다 — 설치, 서버 관리 패널, 자비스, 리얼톡, " +
```
바꾼 뒤:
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

            ("설정 창",
             "왼쪽에 탭이 위에서부터 이렇게 있습니다.\n" +
             "캐릭터 · 그래픽 · 자비스 · 소리·마이크 · 서버 연결 · 일반 · " +
             "잠금 · 업데이트 · 도움말 · 정보\n" +
             "메뉴 맨 아래 '고급 설정 보기'를 켜면 탭마다 세부 항목과 '개발자 도구' 탭이 더 나타납니다.\n" +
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
             "대화 기록은 서버에 있어 지워지지 않습니다."),

            ("자세한 설명서",
             "지금 보이는 글은 인터넷에 연결되지 않았을 때의 요약본입니다.\n" +
             "전체 설명서는 아래 주소에 있습니다 — 설치, 관리 패널, 자비스, 리얼톡, " +
```

- [ ] **Step 3: 컴파일 확인, 남은 옛 글 찾기**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Intro.Tests.UpdateTabModelTests|OpenMascotAI.Intro.Tests.UpdateFlowModelTests|OpenMascotAI.Intro.Tests.ReleaseFeedTests|OpenMascotAI.Settings.Tests.UiDebugArgsTests", "-testResults", "$Proj\Logs\c4cd_t5.xml", "-logFile", "$Proj\Logs\c4cd_t5.log")
Read-TestRun "$Proj\Logs\c4cd_t5.xml"
Show-CompileErrors "$Proj\Logs\c4cd_t5.log"
$T5 = @("Intro/UpdateChecker.cs", "Intro/IntroFlowController.cs", "GUI/SettingsUi/UpdateTabController.cs", "GUI/Guide/GuideDocument.cs") | ForEach-Object { "OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/$_" }
Select-String -Path $T5 -Pattern 'Loc\.[TF]\("[^"]*(니다|니까|토큰|재부팅|가이드|About me|로그 창|매핑|디버그|GPU)|GetComponent<\w+>\(\) \?\? [\w.]*AddComponent' | ForEach-Object { "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
```

Expected: `total=87 passed=87 failed=0`(UpdateTabModel 7 + UpdateFlowModel 40 + ReleaseFeed 25 + UiDebugArgs 15), `error CS` 없음(시작 화면·업데이트 탭이 새 세 값 알림으로 컴파일된다), 찾기는 아무 줄도 없다. (요약본 파일은 설명서 말투라 이 찾기에서 뺀다 — 금지어·옛 이름은 아래 정적 게이트가 본다.)

- [ ] **Step 4: 번역 표 — `sync` 한 번, 채움 하나**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +1 −1 → 1018개`, `web: +0 −0 → 1702개` — 지운 것 "가이드를 불러오는 중…", 더한 것 "도움말을 불러오는 중…"(요약본은 번역 표 밖 — 한국어 전용). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c4cd_t5_client.json`

```json
{
 "도움말을 불러오는 중…": "Loading help..."
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c4cd_t5_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `client: 1개 채움`, `[]`, `OK`.

- [ ] **Step 5: 정적 게이트 — 새 위반 둘 확인**

```powershell
& $PY scripts/ui/check_client_copy.py
```

Expected: 종료 코드 1 — 새 위반 둘 `old-name|ko|old-mascot-visible||· 설정 / 로그 — 각 창을 엽니다(로그는 대화 기록 창).…`·`old-name|ko|old-quiet-mode||· 설정 / 로그 — …`(같은 글 — 요약본 '시스템 트레이 메뉴' 절, 줄바꿈이 든 글이라 출력이 여러 줄로 보인다), 고쳐짐 26(옛 요약본 섹션 둘의 금지어·옛 이름 — 'About me'·'디버그'·'매핑'·'모니터링'·'High'·'토큰'·'가이드'·'즉시 적용'·'로그 창' 등, 옛 '가이드를 불러오는 중…'), `위반 58건 · 기준치 77건 · 예외 5건 · 새 위반 2 · 고쳐짐 26`. 새 위반은 트레이에 지금 보이는 이름 둘('마스코트 표시'·'조용한 모드')이다 — 요약본이 화면과 어긋나지 않게 그대로 적었고, 트레이 이름 단계(C7)가 트레이 메뉴와 이 절을 함께 고친다. 그래서 이유와 함께 예외로 둔다. 다른 새 위반이 있으면 멈추고 그 문구를 고친다.

- [ ] **Step 6: 게이트 파일 줄끝을 LF로(이 PC의 `--prune`은 CRLF로 쓴다)**

다음 Step의 편집 블록은 LF다. 앞 Task들의 `--prune`이 이 파일을 CRLF로 다시 썼으므로(작업 환경 '줄끝') 고치기 바로 앞에 LF로 되돌린다 — 내용은 그대로, git은 커밋 때 어차피 LF로 맞춘다:

```powershell
& $PY -c "import pathlib; p = pathlib.Path('scripts/ui/client_copy_gate.json'); p.write_bytes(p.read_bytes().replace(b'\r\n', b'\n'))"
git ls-files --eol scripts/ui/client_copy_gate.json
```

Expected: `i/lf    w/lf …`(작업 트리가 LF가 됐다).

- [ ] **Step 7: 예외 둘, 기준치 줄이기, 스크립트 테스트**

예외 두 줄을 도구가 쓰는 꼴(id 순, 한 칸 들여쓰기 — 기존 예외 다섯 뒤)로 더한다:

편집 `scripts/ui/client_copy_gate.json` — «"reason": "관리 패널 홈 '문제' 카드의 머리글을 그대로 부르는»:

바꾸기 전:
```json
   "reason": "관리 패널 홈 '문제' 카드의 머리글을 그대로 부르는 화면 이름(관리 패널 글이라 합니다체 — 문구 게이트 ④가 관리 패널 번역 표와 대조한다, C3 검토 후속 M8)"
  }
```
바꾼 뒤:
```json
   "reason": "관리 패널 홈 '문제' 카드의 머리글을 그대로 부르는 화면 이름(관리 패널 글이라 합니다체 — 문구 게이트 ④가 관리 패널 번역 표와 대조한다, C3 검토 후속 M8)"
  },
  {
   "id": "old-name|ko|old-mascot-visible||· 설정 / 로그 — 각 창을 엽니다(로그는 대화 기록 창).\n· 새 대화 시작 — 지금 대화는 목록에 남고 새 대화를 엽니다. 대화 기록 창 왼쪽 목록에서 언제든 돌아갈 수 있습니다.\n· 마스코트 표시 — 체크를 끄면 캐릭터를 숨기고, 다시 켜면 보입니다. 잠겨 있어도 쓸 수 있습니다.\n· 가운데로 불러오기 — 캐릭터를 화면 가운데로 되돌립니다.\n· 위치·크기 초기화 — 캐릭터 위치와 크기를 처음으로 되돌립니다.\n· 마이크 / 조용한 모드 / 리얼톡 / 생각 모드 / 자비스 모드 — 기능 켬·끔(체크 표시로 상태 확인). 조용한 모드는 목소리 없이 글로만 답합니다.\n· 상태등 왼쪽에 표시 — 화면 하단 상태등의 위치를 좌/우로 전환합니다.\n· 잠금 / 도움말 / 정보 — 화면 잠금, 이 설명서, 앱 정보.\n· 비밀번호 관리 / 설정 초기화 / 업데이트.\n· 재시작 / 종료.",
   "reason": "도움말 탭 내장 요약본(GUI/Guide/GuideViewer.Sections)의 '시스템 트레이 메뉴' 절 — 트레이에 지금 보이는 이름 '마스코트 표시'를 그대로 적는다(설명이 화면과 어긋나지 않게). 트레이 이름을 바꾸는 단계(C7)가 트레이 메뉴와 이 절을 함께 고치고 이 예외를 지운다(스펙 2026-10-16 character-app-ui §3-8, 캐릭터 앱 C4d)"
  },
  {
   "id": "old-name|ko|old-quiet-mode||· 설정 / 로그 — 각 창을 엽니다(로그는 대화 기록 창).\n· 새 대화 시작 — 지금 대화는 목록에 남고 새 대화를 엽니다. 대화 기록 창 왼쪽 목록에서 언제든 돌아갈 수 있습니다.\n· 마스코트 표시 — 체크를 끄면 캐릭터를 숨기고, 다시 켜면 보입니다. 잠겨 있어도 쓸 수 있습니다.\n· 가운데로 불러오기 — 캐릭터를 화면 가운데로 되돌립니다.\n· 위치·크기 초기화 — 캐릭터 위치와 크기를 처음으로 되돌립니다.\n· 마이크 / 조용한 모드 / 리얼톡 / 생각 모드 / 자비스 모드 — 기능 켬·끔(체크 표시로 상태 확인). 조용한 모드는 목소리 없이 글로만 답합니다.\n· 상태등 왼쪽에 표시 — 화면 하단 상태등의 위치를 좌/우로 전환합니다.\n· 잠금 / 도움말 / 정보 — 화면 잠금, 이 설명서, 앱 정보.\n· 비밀번호 관리 / 설정 초기화 / 업데이트.\n· 재시작 / 종료.",
   "reason": "도움말 탭 내장 요약본(GUI/Guide/GuideViewer.Sections)의 '시스템 트레이 메뉴' 절 — 트레이에 지금 보이는 이름 '조용한 모드'를 그대로 적는다(설명이 화면과 어긋나지 않게). 트레이 이름을 바꾸는 단계(C7)가 트레이 메뉴와 이 절을 함께 고치고 이 예외를 지운다(스펙 2026-10-16 character-app-ui §3-8, 캐릭터 앱 C4d)"
  }
```

```powershell
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: 첫 실행 종료 코드 1 — 새 위반 0, 고쳐짐 26, `위반 58건 · 기준치 77건 · 예외 7건 · 새 위반 0 · 고쳐짐 26`; `--prune` → `기준치 −26 · 예외 −0 → 기준치 51건`; 다시 → `위반 58건 · 기준치 51건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`(예외 7 = C4b의 다섯 + 둘); `P passed, S skipped`(Task 0과 같다).

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/UpdateChecker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/UpdateTabController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Guide/GuideDocument.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Guide/GuideViewer.Sections.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 업데이트·도움말 탭 런타임 — 확인 실패는 '아직 올라온 새 버전이 없어요'(404·이 앱의 zip이 없는 릴리스 — UpdateChecker가 셋째 값으로)·'새 버전 정보를 가져오지 못했어요', 원문은 '최신 버전' 줄 아래 '▸ 자세히', 카드 맨 아래 서버 버전 안내(관리 패널 '업데이트'), 도움말 '불러오는 중' 글·검사 인자 -guidebuiltin, 내장 요약본을 지금 화면에 맞게(탭 11개·고급 설정 보기·바로 저장·표정·모션 설정·접속 코드·관리 패널 홈 [시작] — 금지어 없이, 트레이 절은 지금 트레이 이름이라 예외 둘), 번역 표 sync, 정적 게이트 기준치 77 → 51 — 스펙 2026-10-16 character-app-ui §3-8·§5, 캐릭터 앱 C4d

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 6: 정보·개발자 도구 탭 런타임과 정보 탭 배너 — 관리 패널 정보 탭과 같은 차례, '▸ 사용한 라이브러리' 접기, 개발자 도구 경고 줄, 배너 다시 그리기

화면에 붙인다(스펙 §3-8·§14-16). ① 새 `GUI/SettingsUi/AboutTabView`(정보 페이지에 붙는다 — 설치는 `UiRuntimeBootstrap.Install`, 일반 탭 안내 줄 뒤): 씬의 정보 카드를 관리 패널 정보 탭과 같은 차례로 다시 늘어놓는다 — 배너(`Profile`) → 이름과 버전(꺼져 있던 `Title`을 켜 "OpenMascotAI v…") → 소개 한 줄(라이선스 줄을 복제한 런타임 줄 `ViewRow_AboutIntro`) → 링크 넷(옛 GitHub 줄을 다시 쓴다 — 그 줄의 `TMPLinkManager`가 누른 링크를 `ExternalLinks`로 연다; '문의'는 관리 패널과 같은 메일 링크) → 개발자 표기 → 라이선스 두 줄 → '▸ 사용한 라이브러리'(옛 'Use License' 줄을 접힘 머리로 — 누르면 라이브러리 넷이 펼쳐진다; 펼친 줄은 엔진·부품 이름이라 화면 글 검사 밖 `UiTextRole.Detail` — 관리 패널의 접힌 '사용한 라이브러리와 모델'과 같다). 옛 '문의' 머리와 주소 줄은 숨긴다 — 개인 연락처는 '문의' 링크로만(스펙 §14-16). 접힘 머리의 펼침 표시는 '▸ 자세히'와 같은 규칙(`DetailToggleModel.FoldHeader` + 글꼴이 ▸·▾를 그리는지 — `DetailToggle.DrawsSmallGlyphs`로 연다). 보이고 숨기는 것은 `SetActive`만. ② 개발자 도구(`DebugTabController` — 고급 전용 탭): 탭 맨 위 경고 한 줄(`DebugTabModel.WarningText` — 공통 §4-1, 경고 색), 페이지 표시 중계(`PageVisibilityRelay`)를 `TryGetComponent`로(C3 검토 후속 M11 — C4a가 넘긴 자리). ③ 정보 탭 배너(`Assets/Icons/Brand/openmascotai_about.png`·영어 `Assets/Resources/Localization/openmascotai_about_en.png` — 1280×400, 씬의 `Profile` 그림·영어는 `SceneLocalizer`가 바꿔 낀다): 옛 그림의 슬로건 "모든 AI 추론은 로컬 GPU에서"(외부 서비스 모드에서 틀린 말 — 금지어 'GPU')와 칩 "Client · Unity 6 · Windows"(금지어 'client')를 캐릭터 앱 전용 문구로 — 슬로건 "바탕화면 위의 Live2D / VRM 캐릭터 · 서버와 이어지는 캐릭터 앱"(영어 "Live2D / VRM desktop companion · the character app for your server"), 칩 "캐릭터 앱 · Windows"(영어 "Character app · Windows"). 생성기 `docs/brand/generate.py`에 새 모드 `about-client`(이 배너 둘과 SVG 원본 둘만 — 히어로·아이콘·서버 배너는 그대로; README 히어로 문구는 덩어리 3)를 더하고 다시 그린다. 생성기는 Pillow(conda `ProjectLucia`에 있다)와 Chrome 또는 Edge(헤드리스 스크린샷 — `C:\Program Files\Google\Chrome\Application\chrome.exe` 또는 `C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe`)가 있어야 돈다 — 브라우저를 띄우는 무거운 단계라 Unity가 돌지 않을 때 한 번만.

이 Task는 런타임 배선과 그림이라 새 EditMode 테스트가 없다 — 글은 Task 2가 시험했고, 화면은 Task 7의 실빌드 글 쏟기와 Task 8 캡처가 본다.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs` (+ `.meta`)
- Modify: `…/GUI/Widgets/DetailToggle.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.cs`, `…/GUI/SettingsUi/DebugTabController.cs`, `docs/brand/generate.py`, `docs/brand/about-client.svg`·`docs/brand/about-client-en.svg`(생성기), `OpenMascotAI_Client/Assets/Icons/Brand/openmascotai_about.png`·`OpenMascotAI_Client/Assets/Resources/Localization/openmascotai_about_en.png`(생성기 — `.meta`는 그대로)

- [ ] **Step 1: 접힘 표시 판정을 열고, 정보 탭 배치**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DetailToggle.cs` — «// 쓰는 곳: 시작 화면 실패(Intro/IntroView — C3)·»:

바꾸기 전:
```csharp
// 쓰는 곳: 시작 화면 실패(Intro/IntroView — C3)·서버 연결 탭 상태 카드(GUI/SettingsUi/ServerStatusExtras — C3). 다음 단계: 업데이트 오류·내 목소리 실패 코드·
// 캐릭터 가져오기 실패 창·표정·모션 창 오류·정보 탭 사용한 라이브러리.
```
바꾼 뒤:
```csharp
// 쓰는 곳: 시작 화면 실패(Intro/IntroView — C3)·서버 연결 탭 상태 카드(GUI/SettingsUi/ServerStatusExtras — C3)·업데이트 탭 확인 실패(UpdateTabController — C4d).
// 정보 탭 '▸ 사용한 라이브러리'(GUI/SettingsUi/AboutTabView — C4d)는 링크가 든 씬 줄을 그대로 접으므로 이 부품 대신 같은 펼침 표시 규칙(DrawsSmallGlyphs ·
// DetailToggleModel.FoldHeader)만 쓴다. 다음 단계: 내 목소리 실패 코드·캐릭터 가져오기 실패 창·표정·모션 창 오류.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DetailToggle.cs` — «toggle._smallGlyphs = CanDraw(fontSource»:

바꾸기 전:
```csharp
            toggle._smallGlyphs = CanDraw(fontSource.font, DetailToggleModel.ClosedGlyph + DetailToggleModel.OpenGlyph);
```
바꾼 뒤:
```csharp
            toggle._smallGlyphs = DrawsSmallGlyphs(fontSource.font);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DetailToggle.cs` — `CanDraw` 근처:

바꾸기 전:
```csharp
        }

        /// <summary>글꼴(대체 글꼴 포함, 동적 글꼴이면 원본에서 더해 보고)이 glyphs의 글자를 모두 그리는가 — 글꼴을 모르면 그린다고 본다.</summary>
        static bool CanDraw(TMP_FontAsset font, string glyphs)
```
바꾼 뒤:
```csharp
        }

        /// <summary>글꼴이 작은 펼침 표시(▸·▾)를 그리는가 — 아니면 ▶·▼(DetailToggleModel.HeaderText·FoldHeader의 smallGlyphs). 정보 탭 접힘 줄도 같은 규칙으로 고른다.</summary>
        public static bool DrawsSmallGlyphs(TMP_FontAsset font) => CanDraw(font, DetailToggleModel.ClosedGlyph + DetailToggleModel.OpenGlyph);

        /// <summary>글꼴(대체 글꼴 포함, 동적 글꼴이면 원본에서 더해 보고)이 glyphs의 글자를 모두 그리는가 — 글꼴을 모르면 그린다고 본다.</summary>
        static bool CanDraw(TMP_FontAsset font, string glyphs)
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/AboutTabView.cs
// 설정 창 '정보' 탭(스펙 2026-10-16 character-app-ui §3-8·§14-16, 캐릭터 앱 C4d) — 관리 패널 정보 탭과 같은 차례로 씬의 정보 카드를 런타임에 다시 늘어놓는다
// (씬 구조는 그대로 — 바뀌는 씬 글자 둘(개발자 표기·라이선스)만 Settings/SettingsLayoutSpec 글자 표가 굽는다):
// 배너(Profile) → 이름과 버전(꺼져 있던 Title을 켠다) → 소개 한 줄(License를 복제한 줄) → 링크 넷(github 줄을 다시 쓴다 — 그 줄의 TMPLinkManager가 누른 링크를 연다)
// → 개발자 표기(name) → 라이선스 두 줄(License) → '▸ 사용한 라이브러리'(Use License 줄을 접힘 머리로 — 누르면 라이브러리 넷이 펼쳐진다. 펼친 줄은 엔진·부품 이름이라
// 화면 글 검사 밖 UiTextRole.Detail, 관리 패널의 접힌 '사용한 라이브러리와 모델'과 같다). 옛 '문의' 머리와 주소 줄(email)은 숨긴다 — 개인 연락처는 '문의' 링크로만.
// 글은 Layout/AboutText, 펼침 표시는 Layout/DetailToggleModel.FoldHeader(글꼴에 ▸·▾가 없으면 ▶·▼ — DetailToggle.DrawsSmallGlyphs). 보이고 숨기는 것은 SetActive만(투명 창).
// 부르는 곳: UiRuntimeBootstrap.Install(일반 탭 안내 줄 뒤 — 멱등).
// EN: About tab — rearranges the baked About card at runtime into the control panel's order (banner, name and version, intro, four
//     links, developer credit, license, a folded "Libraries used"); the old contact header and address line are hidden.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Intro;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>정보 탭 배치와 '▸ 사용한 라이브러리' 접힘 — 정보 페이지 오브젝트에 붙는다.</summary>
    public sealed class AboutTabView : MonoBehaviour
    {
        /// <summary>소개 한 줄 이름(카드 직계 자식 — 런타임 예약 앞붙이).</summary>
        public const string IntroName = SettingLevels.RuntimeRowPrefix + "AboutIntro";
        /// <summary>접히는 라이브러리 줄(씬의 링크 줄 넷 — 이름 그대로).</summary>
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
            var title = card != null ? card.Find("Title")?.GetComponent<TMP_Text>() : null;
            var license = card != null ? card.Find("License")?.GetComponent<TMP_Text>() : null;
            var links = card != null ? card.Find("github")?.GetComponent<TMP_Text>() : null;
            var developer = card != null ? card.Find("name")?.GetComponent<TMP_Text>() : null;
            var fold = card != null ? card.Find("Use License")?.GetComponent<TMP_Text>() : null;
            if (profile == null || title == null || license == null || links == null || developer == null || fold == null)
            {
                Debug.LogWarning("[SettingsView] 정보 탭 배치 생략 — 카드 " + (card != null) + ", 배너 " + (profile != null) + ", 이름 " + (title != null)
                                 + ", 라이선스 " + (license != null) + ", 링크 " + (links != null) + ", 개발자 " + (developer != null) + ", 접힘 머리 " + (fold != null));
                return null;
            }
            if (!page.TryGetComponent(out AboutTabView view)) view = page.gameObject.AddComponent<AboutTabView>();   // '?? AddComponent'는 쓰지 않는다(C3 검토 후속 M11)
            view.Build(card, profile, title, license, links, developer, fold);
            return view;
        }

        /// <summary>줄 글·차례·접힘을 맞춘다 — 배너 바로 아래부터 이름·소개·링크·개발자·라이선스·접힘 머리·라이브러리 넷 차례(카드 세로 레이아웃이 그 차례로 쌓는다).</summary>
        void Build(Transform card, Transform profile, TMP_Text title, TMP_Text license, TMP_Text links, TMP_Text developer, TMP_Text fold)
        {
            title.text = AboutText.Title(UpdateFlowModel.Display(Application.version));
            if (!title.gameObject.activeSelf) title.gameObject.SetActive(true);
            var intro = card.Find(IntroName)?.GetComponent<TMP_Text>();
            if (intro == null)
            {
                var go = Instantiate(license.gameObject, card, false);   // 라이선스 줄과 같은 글꼴·크기
                go.name = IntroName;
                intro = go.GetComponent<TMP_Text>();
                if (go.TryGetComponent(out TMPLinkManager stray)) Destroy(stray);
            }
            intro.text = Loc.T(AboutText.Intro);
            intro.color = UiTheme.TextSecondary;
            links.text = AboutText.LinksLine(Loc.Language);
            developer.color = UiTheme.TextSecondary;
            FitHeight(intro);
            FitHeight(license);   // 라이선스 두 줄(영어는 더 길다) — 줄 높이를 글에 맞춘다(카드 세로 레이아웃은 줄 높이를 정하지 않는다)
            FitHeight(links);     // 링크 넷 — 좁은 창·영어에서 두 줄이 되어도 잘리지 않게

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
                libs.Add(row.gameObject);
            }
            _libraries = libs.ToArray();
            foreach (var hidden in new[] { "Contact", "email" })
            {
                var t = card.Find(hidden);
                if (t != null && t.gameObject.activeSelf) t.gameObject.SetActive(false);   // 개인 연락처는 '문의' 링크로만(스펙 §14-16)
            }

            _foldHeader = fold;
            _smallGlyphs = DetailToggle.DrawsSmallGlyphs(fold.font);
            fold.color = UiTheme.Accent;
            fold.raycastTarget = true;
            if (!fold.TryGetComponent(out Button button))
            {
                button = fold.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.targetGraphic = fold;
            }
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => SetExpanded(!_expanded));
            SetExpanded(false);
            Debug.Log("[SettingsView] 정보 탭 배치 — 이름과 버전·소개·링크 넷·개발자 표기·라이선스·'사용한 라이브러리' 접힘(" + _libraries.Length + "줄)");
        }

        /// <summary>'▸ 사용한 라이브러리'를 펼치거나 접는다 — 라이브러리 줄의 SetActive와 머리 글(▸/▾)만.</summary>
        void SetExpanded(bool on)
        {
            _expanded = on;
            if (_libraries != null)
                foreach (var go in _libraries)
                    if (go != null && go.activeSelf != on) go.SetActive(on);
            if (_foldHeader != null) _foldHeader.text = DetailToggleModel.FoldHeader(on, _smallGlyphs, Loc.T(AboutText.LibrariesLabel));
        }

        /// <summary>줄 높이를 글에 맞춘다(세로 ContentSizeFitter — 카드 세로 레이아웃이 자식 높이를 정하지 않아 줄마다 둔다).</summary>
        static void FitHeight(TMP_Text text)
        {
            if (!text.TryGetComponent(out ContentSizeFitter fitter)) fitter = text.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs.meta`

```text
fileFormatVersion: 2
guid: dfb4b14d9b1d46b08acc246736301407
```

설치(일반 탭 안내 줄 뒤):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — «SettingsUi.GeneralTabLines.Install(ctx.S»:

바꾸기 전:
```csharp
            SettingsUi.GeneralTabLines.Install(ctx.SettingRt);
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
```
바꾼 뒤:
```csharp
            SettingsUi.GeneralTabLines.Install(ctx.SettingRt);
            // 정보 탭(스펙 §3-8·§14-16, 캐릭터 앱 C4d) — 관리 패널 정보 탭과 같은 차례: 배너·이름과 버전·소개·링크 넷·개발자 표기·라이선스·'▸ 사용한 라이브러리'
            SettingsUi.AboutTabView.Install(ctx.SettingRt);
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
```

- [ ] **Step 2: 개발자 도구 — 맨 위 경고 줄, `TryGetComponent`**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/DebugTabController.cs` — «// 설정창 '디버그' 탭 컨트롤러 — 성능/캐릭터/창·입력 값과 로그 »:

바꾸기 전:
```csharp
// 설정창 '디버그' 탭 컨트롤러 — 성능/캐릭터/창·입력 값과 로그 링 버퍼를 탭이 보이는 동안 0.25초 틱으로 갱신하고,
// 60초 유휴 측정 모드(PerfProbe)를 돌려 결과 블록을 만든다. UiRuntimeBootstrap.Tabs가 페이지에 AddComponent 후 Bind를 부른다.
```
바꾼 뒤:
```csharp
// 설정창 '디버그' 탭(지금 이름 '개발자 도구' — 고급 전용) 컨트롤러 — 성능/캐릭터/창·입력 값과 로그 링 버퍼(카드 이름 '앱 기록')를 탭이 보이는 동안 0.25초 틱으로
// 갱신하고, 60초 유휴 측정 모드(PerfProbe)를 돌려 결과 블록을 만든다. UiRuntimeBootstrap.Tabs가 페이지에 AddComponent 후 Bind를 부른다. 탭 맨 위에 경고 한 줄
// (공통 §4-1 — 기록에 대화 내용이 섞인다, 스펙 2026-10-16 character-app-ui §3-8, 캐릭터 앱 C4d)을 런타임 줄로 둔다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/DebugTabController.cs` — `MeasureSeconds` 근처:

바꾸기 전:
```csharp
        const float MeasureSeconds = 60f;          // 측정 모드 자동 정지
        const string MeasureStartLabel = "측정 시작", MeasureStopLabel = "측정 정지";   // loc-key

        // 의존(배선 시 주입) — 비어 있으면 해당 값은 "—"
```
바꾼 뒤:
```csharp
        const float MeasureSeconds = 60f;          // 측정 모드 자동 정지
        const string MeasureStartLabel = "측정 시작", MeasureStopLabel = "측정 정지";   // loc-key
        /// <summary>탭 맨 위 경고 줄 이름(Content의 직계 자식 — 런타임 예약 앞붙이, 카드가 아니다).</summary>
        public const string WarningName = SettingLevels.RuntimeRowPrefix + "DeveloperWarning";

        // 의존(배선 시 주입) — 비어 있으면 해당 값은 "—"
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/DebugTabController.cs` — «var content = page != null ? page.Find("»:

바꾸기 전:
```csharp
            var content = page != null ? page.Find("Viewport/Content") : null;
            if (content == null) { Debug.LogError("[DebugTab] 페이지 구성 결손(DebugTabBaker 재실행 필요) — 배선 생략"); return; }

            _fps = Value(content, "PerfCard/FpsRow"); _memory = Value(content, "PerfCard/MemoryRow");
```
바꾼 뒤:
```csharp
            var content = page != null ? page.Find("Viewport/Content") : null;
            if (content == null) { Debug.LogError("[DebugTab] 페이지 구성 결손(DebugTabBaker 재실행 필요) — 배선 생략"); return; }
            AddWarningLine(page, content);

            _fps = Value(content, "PerfCard/FpsRow"); _memory = Value(content, "PerfCard/MemoryRow");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/DebugTabController.cs` — `AddWarningLine` 근처:

바꾸기 전:
```csharp
            _relay = page.GetComponent<PageVisibilityRelay>() ?? page.gameObject.AddComponent<PageVisibilityRelay>();
            _relay.VisibilityChanged += OnVisibility;
            if (_relay.IsVisible) OnVisibility(true);
```
바꾼 뒤:
```csharp
            // 이미 있으면 그것을 — 'GetComponent() ?? AddComponent()'는 Unity의 파괴된 오브젝트 판정을 건너뛴다(C3 검토 후속 M11 — C4a가 넘긴 자리, 캐릭터 앱 C4d)
            if (!page.TryGetComponent(out _relay)) _relay = page.gameObject.AddComponent<PageVisibilityRelay>();
            _relay.VisibilityChanged += OnVisibility;
            if (_relay.IsVisible) OnVisibility(true);
        }

        /// <summary>
        /// 탭 맨 위 경고 한 줄(멱등) — 문제를 알릴 때 쓰는 화면이고 아래 기록에 대화 내용이 섞일 수 있다(DebugTabModel.WarningText). 자비스 탭 카드의 RowTemplate을
        /// 복제한 안내 줄(TemplateRowFactory.Note)을 Content 맨 위에 두고 경고 색으로. Content의 세로 레이아웃이 높이를 정하므로 줄의 높이 맞춤(ContentSizeFitter)은 뺀다.
        /// 견본이 없으면 경고 로그만(탭의 다른 배선은 그대로).
        /// </summary>
        static void AddWarningLine(Transform page, Transform content)
        {
            if (content.Find(WarningName) != null) return;
            var settingRt = page.parent != null ? page.parent.parent : null;   // ContentArea/Debug → SettingPanel
            var template = RuntimeRows.RowTemplate(settingRt);
            var label = template != null ? TemplateRowFactory.Note(template, content, DebugTabModel.WarningText) : null;
            if (label == null) { Debug.LogWarning("[DebugTab] 맨 위 경고 줄 생략 — 자비스 RowTemplate " + (template != null)); return; }
            var row = label.transform.parent;
            row.name = WarningName;
            row.SetSiblingIndex(0);
            label.color = UiTheme.Warning;
            if (row.TryGetComponent(out ContentSizeFitter fitter)) Destroy(fitter);
```

- [ ] **Step 3: 컴파일 확인, 남은 옛 글 찾기, 번역 표·게이트**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.DetailToggleModelTests|OpenMascotAI.Layout.Tests.AboutTextTests|OpenMascotAI.Diagnostics.Tests.DebugTabModelTests", "-testResults", "$Proj\Logs\c4cd_t6.xml", "-logFile", "$Proj\Logs\c4cd_t6.log")
Read-TestRun "$Proj\Logs\c4cd_t6.xml"
Show-CompileErrors "$Proj\Logs\c4cd_t6.log"
$T6 = @("GUI/SettingsUi/AboutTabView.cs", "GUI/SettingsUi/DebugTabController.cs", "GUI/Widgets/DetailToggle.cs") | ForEach-Object { "OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/$_" }
Select-String -Path $T6 -Pattern 'Loc\.[TF]\("[^"]*(니다|니까|토큰|재부팅|가이드|About me|로그 창|매핑|디버그|GPU)|GetComponent<\w+>\(\) \?\? [\w.]*AddComponent' | ForEach-Object { "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `total=37 passed=37 failed=0`(DetailToggleModel 12 + AboutText 5 + DebugTabModel 20), `error CS` 없음, 찾기는 아무 줄도 없다(개발자 도구 컨트롤러의 옛 `?? AddComponent`도 없다); `client: +0 −0 → 1018개`·`web: +0 −0 → 1702개`(정보 탭·경고 줄의 글은 Task 2에서 넣었고 '사용한 라이브러리'·'문의'는 이미 있는 키), `OK`, `위반 58건 · 기준치 51건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`(그대로).

- [ ] **Step 4: 배너 생성기 — 캐릭터 앱 전용 문구와 `about-client` 모드**

편집 `docs/brand/generate.py` — «python docs/brand/generate.py about-en  »:

바꾸기 전:
```python
    python docs/brand/generate.py about-en      # About 배너 영어판만(기존 PNG는 그대로)
    python docs/brand/generate.py about-server  # 서버 About 배너만(한국어·영어 — 관리 패널 정보 탭)

- 색: 클라이언트 UiTheme.Accent #7C5CFF, 서버 --accent #4F8CFF (각 프로젝트의 단일 출처 토큰과 일치)
```
바꾼 뒤:
```python
    python docs/brand/generate.py about-en      # About 배너 영어판만(기존 PNG는 그대로)
    python docs/brand/generate.py about-server  # 서버 About 배너만(한국어·영어 — 관리 패널 정보 탭)
    python docs/brand/generate.py about-client  # 캐릭터 앱 정보 탭 배너만(한국어·영어 — 히어로·아이콘·서버 배너는 그대로)

- 색: 클라이언트 UiTheme.Accent #7C5CFF, 서버 --accent #4F8CFF (각 프로젝트의 단일 출처 토큰과 일치)
```

편집 `docs/brand/generate.py` — «TAGLINE_SERVER_EN = "Live2D / VRM deskto»:

바꾸기 전:
```python
TAGLINE_SERVER_EN = "Live2D / VRM desktop companion · a server on your own computer"
CHIP_SERVER_KO = ("서버", "관리 패널")
CHIP_SERVER_EN = ("Server", "control panel")


def svg_banner(bg: str, chips: str, tagline: str = TAGLINE_KO) -> str:
```
바꾼 뒤:
```python
TAGLINE_SERVER_EN = "Live2D / VRM desktop companion · a server on your own computer"
CHIP_SERVER_KO = ("서버", "관리 패널")
CHIP_SERVER_EN = ("Server", "control panel")
# 캐릭터 앱 정보 탭 배너(스펙 2026-10-16 character-app-ui §3-8·§14-16, 캐릭터 앱 C4d): 옛 슬로건 "모든 AI 추론은 로컬 GPU에서"는 외부 서비스 모드에서 거짓이고
# 칩 "Client · Unity 6 · Windows"와 함께 금지어(GPU·client)라, 서버 배너처럼 그 앱이 무엇인지만 말한다. README 히어로(TAGLINE_KO·CHIP_CLIENT)는 덩어리 3에서.
TAGLINE_CLIENT_KO = "바탕화면 위의 Live2D / VRM 캐릭터 · 서버와 이어지는 캐릭터 앱"
TAGLINE_CLIENT_EN = "Live2D / VRM desktop companion · the character app for your server"
CHIP_CLIENT_KO = ("캐릭터 앱", "Windows")
CHIP_CLIENT_EN = ("Character app", "Windows")


def svg_banner(bg: str, chips: str, tagline: str = TAGLINE_KO) -> str:
```

편집 `docs/brand/generate.py` — «def svg_about_client(tagline: str = TAGL»:

바꾸기 전:
```python
def svg_about_client(tagline: str = TAGLINE_KO) -> str:
    """클라 About me 배너: 배경 = UiTheme.Surface(#262939, About 카드색), Client 칩만."""
    return svg_banner("#262939", CHIP_CLIENT, tagline)
```
바꾼 뒤:
```python
def chip_client_about(name: str, sub: str) -> str:
    """캐릭터 앱 정보 탭 배너의 칩 — 클라이언트 아이콘 + 이름(밝게) · 하는 곳(흐리게). 기술 이름(Unity 6)은 넣지 않는다."""
    return (f'<g transform="scale(0.22)"><rect width="256" height="256" rx="58" fill="{PURPLE}"/>'
            f'<path d="{BUBBLE}" fill="#FFFFFF"/>{EYES.format(c=PURPLE)}</g>'
            f'<text x="72" y="38" font-family="{FONT}" font-size="24" fill="{TEXT}">{name} <tspan fill="{MUTED}">· {sub}</tspan></text>')


def svg_about_client(tagline: str = TAGLINE_CLIENT_KO, chip: tuple = CHIP_CLIENT_KO) -> str:
    """캐릭터 앱 정보 탭 배너: 배경 = UiTheme.Surface(#262939, 정보 카드색), 캐릭터 앱 칩만(기술 이름 없이)."""
    return svg_banner("#262939", chip_client_about(*chip), tagline)
```

편집 `docs/brand/generate.py` — «(BRAND / "about-client-en.svg").write_te»:

바꾸기 전:
```python
    (BRAND / "about-client-en.svg").write_text(svg_about_client(TAGLINE_EN), encoding="utf-8")
    (BRAND / "about-server-en.svg").write_text(svg_about_server(TAGLINE_SERVER_EN, CHIP_SERVER_EN), encoding="utf-8")
    render(svg_about_client(TAGLINE_EN), 1280, 400, CLIENT_LOC_DIR / "openmascotai_about_en.png", chrome)
```
바꾼 뒤:
```python
    (BRAND / "about-client-en.svg").write_text(svg_about_client(TAGLINE_CLIENT_EN, CHIP_CLIENT_EN), encoding="utf-8")
    (BRAND / "about-server-en.svg").write_text(svg_about_server(TAGLINE_SERVER_EN, CHIP_SERVER_EN), encoding="utf-8")
    render(svg_about_client(TAGLINE_CLIENT_EN, CHIP_CLIENT_EN), 1280, 400, CLIENT_LOC_DIR / "openmascotai_about_en.png", chrome)
```

편집 `docs/brand/generate.py` — «def main() -> None:»:

바꾸기 전:
```python
def main() -> None:
    if len(sys.argv) > 1:
        modes = {"about-en": render_about_en, "about-server": render_about_server}
        if sys.argv[1] not in modes:
            sys.exit("사용법: generate.py [about-en | about-server]")
```
바꾼 뒤:
```python
def render_about_client(chrome: str) -> None:
    """캐릭터 앱 정보 탭 배너만(한국어 → Assets/Icons/Brand, 영어 → Assets/Resources/Localization — 언어별 스프라이트 규칙). 히어로·아이콘·서버 배너는 그대로."""
    (BRAND / "about-client.svg").write_text(svg_about_client(), encoding="utf-8")
    (BRAND / "about-client-en.svg").write_text(svg_about_client(TAGLINE_CLIENT_EN, CHIP_CLIENT_EN), encoding="utf-8")
    render(svg_about_client(), 1280, 400, CLIENT_DIR / "openmascotai_about.png", chrome)
    render(svg_about_client(TAGLINE_CLIENT_EN, CHIP_CLIENT_EN), 1280, 400, CLIENT_LOC_DIR / "openmascotai_about_en.png", chrome)


def main() -> None:
    if len(sys.argv) > 1:
        modes = {"about-en": render_about_en, "about-server": render_about_server, "about-client": render_about_client}
        if sys.argv[1] not in modes:
            sys.exit("사용법: generate.py [about-en | about-server | about-client]")
```

- [ ] **Step 5: 배너 다시 그리기(무거운 단계 — 브라우저 헤드리스, Unity가 돌지 않을 때)**

Chrome(또는 Edge)이 창 없이 SVG를 1280×400 PNG로 찍는다. 다른 무거운 작업(Unity·빌드·실빌드)이 돌고 있으면 끝날 때까지 기다린다:

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"
Test-Path "C:\Program Files\Google\Chrome\Application\chrome.exe", "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
& $PY docs/brand/generate.py about-client
& $PY -c "from PIL import Image; [print(p, Image.open(p).size, Image.open(p).mode) for p in ('OpenMascotAI_Client/Assets/Icons/Brand/openmascotai_about.png', 'OpenMascotAI_Client/Assets/Resources/Localization/openmascotai_about_en.png')]"
git status --short
```

Expected: 둘 가운데 하나 이상 `True`(둘 다 `False`면 멈추고 보고한다 — 생성기가 "Chrome/Edge를 찾지 못했습니다."로 끝난다); `OK`; 두 PNG 모두 `(1280, 400) RGB`(지금 그림과 같은 꼴 — 배경이 불투명한 배너); `git status --short`에 ` M docs/brand/about-client.svg`·` M docs/brand/about-client-en.svg`·` M OpenMascotAI_Client/Assets/Icons/Brand/openmascotai_about.png`·` M OpenMascotAI_Client/Assets/Resources/Localization/openmascotai_about_en.png`와 이 Task의 코드 파일만(히어로 `docs/brand/hero.png`·아이콘·서버 배너 `OpenMascotAI_Server/Ui/web/img/…`는 바뀌지 않는다 — 바뀌었으면 `about-client`가 아닌 모드를 돌린 것이니 `git checkout --` 로 그 파일만 되돌린다). 두 PNG를 연다(Read 도구로 그림 보기): 왼쪽에 보라→파랑 말풍선 마크와 "OpenMascotAI", 그 아래 회색 슬로건 "바탕화면 위의 Live2D / VRM 캐릭터 · 서버와 이어지는 캐릭터 앱"(영어 그림은 "Live2D / VRM desktop companion · the character app for your server"), 아래 보라 칩 + "캐릭터 앱 · Windows"("Character app · Windows") — 글이 잘리거나 겹치지 않는다(옛 그림의 'GPU'·'Client · Unity 6'이 없다). 그림이 이상하면(글꼴 네모·잘림) 보고하고 이 Step을 멈춘다(SVG 원본은 `docs/brand/about-client*.svg`에 남아 고칠 수 있다).

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AboutTabView.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Widgets/DetailToggle.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/DebugTabController.cs docs/brand/generate.py docs/brand/about-client.svg docs/brand/about-client-en.svg OpenMascotAI_Client/Assets/Icons/Brand/openmascotai_about.png OpenMascotAI_Client/Assets/Resources/Localization/openmascotai_about_en.png
git status --short
git commit -m "feat(client): 정보·개발자 도구 탭 런타임과 정보 탭 배너 — 정보 카드를 관리 패널 정보 탭과 같은 차례로(AboutTabView — 이름과 버전·소개·링크 넷(사용설명서·GitHub·새 버전 받기·문의)·개발자 표기·라이선스·'▸ 사용한 라이브러리' 접기, 연락처 줄 숨김 — 개인 연락처는 '문의' 링크로만), 개발자 도구 맨 위 경고 줄·TryGetComponent, DetailToggle.DrawsSmallGlyphs, 배너를 캐릭터 앱 전용 문구로 다시 그림(generate.py about-client — 'GPU'·'Client · Unity 6' 없이) — 스펙 2026-10-16 character-app-ui §3-8·§14-16, 캐릭터 앱 C4d

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 7: 전체 확인 — EditMode 전체·게이트·Win64 빌드·실빌드(여섯 탭 기본·고급 × 한국어·영어 글 쏟기와 '후' 캡처)

**Files:** (코드 변경 없음 — 실패가 나오면 고친 커밋을 그 Task의 꼴로 더하고 이 Task를 다시 돈다. 결과 파일·캡처는 스크래치에만)

- [ ] **Step 1: EditMode 전체(스크래치 사본)**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c4cd_full.xml", "-logFile", "$Proj\Logs\c4cd_full.log")
Read-TestRun "$Proj\Logs\c4cd_full.xml"
Show-CompileErrors "$Proj\Logs\c4cd_full.log"
```

Expected: `total=B+32`(C4b 끝이 3540이면 3572), `failed=1`(Task 0과 같은 `OrtUnityEnvTest.GetOrtLibPathExists`만), `error CS` 없음.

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

Expected: `P passed, S skipped`(Task 0과 같다); `[]`; `[]`; `OK`; `위반 58건 · 기준치 51건 · 예외 7건 · 새 위반 0 · 고쳐짐 0`; 관리 패널 정적 테스트 Task 0과 같은 수 모두 통과.

- [ ] **Step 3: Win64 빌드(끝 상태)**

```powershell
. "<스크래치>\c4cdunity\c4cdunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$Tmp\omac6b", "-logFile", "$Proj\Logs\c4cd_build.log") -TimeoutMin 60
Select-String -Path "$Proj\Logs\c4cd_build.log" -Pattern "\[PlayerBuild\]"
Show-CompileErrors "$Proj\Logs\c4cd_build.log"
Select-String -Path "<스크래치>\c4cdbuild\OpenMascotAI_Data\boot.config" -Pattern "^force-d3d11-bitblt-model" | ForEach-Object { $_.Line }
```

Expected: `[PlayerBuild] Succeeded errors=0 …`, `error CS` 없음, `force-d3d11-bitblt-model=` 줄(없으면 실빌드를 띄우지 말고 머리글의 'PC가 멈췄으면' 순서대로 — Task 0 Step 6과 같다).

- [ ] **Step 4: 실빌드 준비 — 확인, 변수**

Task 0 Step 7의 확인 ①·②를 다시 본다(사용자 앱이 꺼져 있다, 스크래치 포트가 비었다). 매 실행 투명 창 검사가 돈다. 도움말 탭은 `-guidebuiltin`으로 원격 문서를 받지 않고 내장 요약본을 본다. 이 Task의 실행은 `--shots`로 '후' 캡처를 함께 남긴다(Task 8이 본다).

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $B = "<스크래치>\c4cdbuild"; $O = "<스크래치>\c4cdout"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$PP = @("-panelports", "47990-47993", "-guidebuiltin")
$A = "$O\after"
$TS = @("-settingstab", "Server,Etc,Etcm,Etcb,Lock,Lockb,Update,Guide,Guidem,Guideb,About,Aboutb", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$TSA = @("-settingstab", "Server,Serverb,Etc,Etcm,Etcb,Lock,Update,About,Aboutb,Debug,Debugm,Debugb", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$GV = @("-settingstab", "Etc,Etcm,Etcb", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$TALL = 'windows=[{\"id\":\"Win_Setting\",\"hasSize\":true,\"w\":920,\"h\":2000}]'
$FIVE = @("[SettingsView] 서버 연결 탭 상태 카드 — 관리 패널 줄·'▸ 자세히' 설치", "[SettingsView] 숨긴 값 알림 줄", "[SettingsView] 캐릭터 탭 안내 줄 설치(ViewRow_ServerHint)", "[SettingsView] 그래픽 탭 '직접 설정' 안내 두 줄 설치", "[SettingsView] '고급 설정 보기' 스위치 설치")
$OK = @("[SettingsView] 일반 탭 안내 줄 설치 — 2/2 (리얼톡 첫 설명·'내 감정' 안내)", "[SettingsView] 정보 탭 배치 — 이름과 버전·소개·링크 넷·개발자 표기·라이선스·'사용한 라이브러리' 접힘(4줄)", "[SettingsLayout] 설정 카드 순서 — 스펙과 일치", "[SettingsLayout] 단계 표 대상 — 씬과 일치", "[UiBootstrap] 잠금 탭 — 인라인 확인 배선 완료", "[UiBootstrap] 서버 탭 '서버 재부팅' — 확인 카드 배선 완료", "[UiBootstrap] '설정 초기화' 카드 배선 완료 (일반 탭 맨 아래, 인라인 확인 카드)") + $FIVE
$BAD = @("단계 표지가 없는 설정 줄", "단계 표에 없는 코드 줄 Id", "일반 탭 안내 줄 생략", "정보 탭 배치 생략", "서버 버전 안내 줄 생략", "맨 위 경고 줄 생략", "위젯 결손", "카드 구성 결손", "페이지 구성 결손", "설정 카드 순서가 스펙(SettingsLayoutSpec)과 다름", "단계 표(SettingLevels)에 있는데 씬에 없는 줄", "[Guide] 깃북 문서", "자비스 RowTemplate 없음", "자비스 RowTemplate의 Label·버튼", "덧붙임 생략", "안내 줄 생략", "숨긴 값 알림 줄 결손", "스위치를 만들 수 없음", "템플릿에 Toggle 없음", "[JarvisTab]")
```

`$OK`의 둘째 무리(`$FIVE`)는 C4b가 남긴 런타임 줄 다섯(자비스 탭의 줄 견본을 복제한다 — Task 0이 자비스 탭을 고친 뒤에도 견본이 그 자리에 있다)이다. 로그의 몇몇 줄은 옛 이름을 그대로 쓴다('서버 재부팅'·'비밀번호 바꾸기 — 변경 버튼' — 로그라 화면 글이 아니다).

- [ ] **Step 5: 실빌드 — 여섯 탭 기본 보기(한국어·영어) 금지어 0건**

```powershell
& $PY "<스크래치>\c4cdrun.py" $B $A s_ko --shots --expect 13 --seconds 170 --log-has @OK "[Guide] -guidebuiltin — 원격 문서·캐시를 건너뛰고 내장 요약본으로" --log-lacks @BAD -- -uitextdump "$A\s_ko.json" @PP @TS
& $PY "<스크래치>\c4cdcheck.py" $R "$A\s_ko.json" --zero settings/Monitoring settings/Etc settings/Lock settings/Update settings/Guide settings/About --where-has "settings/Monitoring=서버 주소" "settings/Monitoring=비워 두면 이 컴퓨터" "settings/Monitoring=접속 코드" "settings/Monitoring=다른 컴퓨터의 서버에 붙을 때만 넣어요." "settings/Etc=창 크기" "settings/Etc=설정·대화 기록·표정·모션 창과 우클릭 메뉴" "settings/Etc=Windows를 켜면 함께 켜기" "settings/Etc=마이크·리얼톡을 지난번 상태로 켜기" "settings/Etc=화면을 보고 먼저 말을 걸어요." "settings/Etc=알림 읽어 주기" "settings/Etc=읽어 줄 알림" "settings/Etc=카카오톡 + Windows 알림" "settings/Etc=설정을 처음 상태로 되돌려요" "settings/Lock=화면 잠그기" "settings/Lock=앱을 켤 때 잠그기" "settings/Lock=비밀번호 바꾸기" "settings/Lock=지금 비밀번호" "settings/Lock=처음 비밀번호는 3545예요." "settings/Lock=새 비밀번호 한 번 더" "settings/Lock=한 번 더 넣어 주세요." "settings/Update=지금 버전" "settings/Update=새 버전 확인" "settings/Update=바뀐 점 보기 ↗" "settings/Update=앱을 켤 때 새 버전 확인" "settings/Update=받아서 적용하고 앱을 다시 시작해요" "settings/Update=서버도 같은 버전으로 맞춰 주세요(서버 PC 관리 패널의 '업데이트' 탭)." "settings/Guide=설정 창" "settings/Guide=관리 패널 홈에서 [시작]을" "settings/Guide=소리·마이크" "settings/About=OpenMascotAI v" "settings/About=바탕화면 위에서 캐릭터와 이야기하는 캐릭터 앱이에요." "settings/About=사용설명서" "settings/About=새 버전 받기" "settings/About=문의" "settings/About=개발: 멜리사J (MelissaJSM)" "settings/About=MIT 라이선스로 공개해요" "settings/About=사용한 라이브러리" --where-lacks "settings/About=@" "settings/About=닉네임" "settings/About=ONNX" "settings/Guide=About me" "settings/Guide=가이드" "settings/Guide=디버그" "settings/Guide=즉시 적용" "settings/Guide=매핑" --absent "서버 IP" "접속 토큰" "창 배율" "시작 시 자동 실행" "알림 설정" "알림 감지" "윈도우" "카톡+윈도우" "화면 잠금" "잠금 활성화" "부팅 시 잠금" "현재 버전" "최신 버전 확인" "변경 내용 보기" "- 닉네임 : 멜리사J"
& $PY "<스크래치>\c4cdrun.py" $B $A s_en --shots --expect 13 --seconds 170 --log-has @OK --log-lacks @BAD -- -uilang en -uitextdump "$A\s_en.json" @PP @TS
& $PY "<스크래치>\c4cdcheck.py" $R "$A\s_en.json" --zero settings/Monitoring settings/Etc settings/Lock settings/Update settings/Guide settings/About --where-has "settings/Monitoring=Server address" "settings/Monitoring=Leave empty for this computer" "settings/Monitoring=Access code" "settings/Monitoring=Only needed for a server on another computer." "settings/Etc=Window size" "settings/Etc=Start with Windows" "settings/Etc=Looks at your screen and starts talking first." "settings/Etc=Read alerts aloud" "settings/Etc=Alerts to read" "settings/Etc=Windows notifications" "settings/Etc=Resets settings to defaults" "settings/Lock=Lock the screen" "settings/Lock=Lock when the app starts" "settings/Lock=Change password" "settings/Lock=Current password" "settings/Lock=The first password is 3545." "settings/Update=Current version" "settings/Update=Check for updates" "settings/Update=What's new ↗" "settings/Update=Update the server to the same version too" "settings/About=A character app for talking with a character on your desktop." "settings/About=Manual" "settings/About=Get the new version" "settings/About=Contact" "settings/About=Developer: MelissaJ (MelissaJSM)" "settings/About=Libraries used" --where-lacks "settings/About=@"
```

Expected: 모든 실행의 `투명 창 검사` 줄이 `통과`(오름 +0.25 미만)이고, 두 실행 모두 `shown 13개`(시작 화면 + 서버 연결 1·일반 3·잠금 2·업데이트 1·도움말 3·정보 2)·`Exception 줄 0개`·종료 코드 0(로그에 일반 탭 안내 줄·정보 탭 배치·기동 자가 점검 "일치" 둘·잠금·서버·설정 초기화 배선과 C4b 런타임 줄 다섯이 있고, 한국어 실행에는 도움말 `-guidebuiltin` 줄도; 표지 없는 줄·결손·생략·원격 문서 요청 줄은 없다), c4cdcheck 둘 모두 종료 코드 0 — **`settings/Monitoring`·`settings/Etc`·`settings/Lock`·`settings/Update`·`settings/Guide`·`settings/About`의 금지어 0건**(스펙 §11의 4 — 이 단계의 끝 기준; '전'은 Task 0 Step 8의 수), 새 이름·안내가 있고 옛 이름이 없으며, 정보 탭 화면 글에 주소('@')·옛 '닉네임' 줄·라이브러리 이름('ONNX' — 접혀 있다)이 없다. 도움말 탭(영어 화면도 본문은 한국어 — 요약본은 한국어 전용)에 옛 이름('About me'·'가이드'·'디버그'·'즉시 적용'·'매핑')이 없다. 금지어가 남으면 그 글(c4cdcheck가 자리·규칙·글을 보인다)을 고친 커밋을 그 Task 꼴로 더한다. (계획 확인 때 잰 값: `s_ko` 항목 120개·`s_en` 119개, 두 실행 모두 76초 안팎에 `shown 13개`, 금지어 0건 — '전'의 기본 보기는 한국어 4건·영어 3건이었다.)

- [ ] **Step 6: 실빌드 — 고급 보기(한국어·영어)**

```powershell
& $PY "<스크래치>\c4cdrun.py" $B $A a_ko --shots --expect 13 --seconds 170 --log-has @OK --log-lacks @BAD -- -uiview advanced -uitextdump "$A\a_ko.json" @PP @TSA
& $PY "<스크래치>\c4cdcheck.py" $R "$A\a_ko.json" --where-has "settings/Monitoring=포트 번호" "settings/Monitoring=비워 두면 3545" "settings/Monitoring=서버 그래픽카드" "settings/Monitoring=서버에 연결되면 보여요" "settings/Monitoring=서버 다시 시작" "settings/Etc=화면 읽는 해상도" "settings/Etc=최고" "settings/Etc=화면 보는 간격" "settings/Etc=볼 화면" "settings/Etc=캡처에 캐릭터·창 포함" "settings/Etc=내 감정" "settings/Etc=감정 상태 함께 보내기" "settings/Etc=켜면 대화 모델에 내 감정 상태를 함께 보내요." "settings/Debug=문제를 알릴 때 쓰는 화면이에요." "settings/Debug=앱 기록" "settings/Debug=경고" "settings/Debug=오류" "settings/Debug=화면 영역" "settings/Debug=마우스 아래 부위" --absent "분석 해상도" "전송 간격" "캡처 디스플레이" "Low" "Ultra" "사용자 감정 분석" "서버 재부팅" "Verbose" "Warn" "화면 바운즈" "히트 파츠"
& $PY "<스크래치>\c4cdrun.py" $B $A a_en --shots --expect 13 --seconds 170 --log-has @OK --log-lacks @BAD -- -uiview advanced -uilang en -uitextdump "$A\a_en.json" @PP @TSA
& $PY "<스크래치>\c4cdcheck.py" $R "$A\a_en.json" --where-has "settings/Monitoring=Port" "settings/Monitoring=Leave empty for 3545" "settings/Monitoring=Server graphics cards" "settings/Monitoring=Restart server" "settings/Etc=Screen reading resolution" "settings/Etc=Highest" "settings/Etc=Screen check interval" "settings/Etc=Screen to watch" "settings/Etc=Include the character and windows in captures" "settings/Etc=My emotions" "settings/Debug=This screen is for reporting problems." "settings/Debug=App log" "settings/Debug=Part under the mouse"
```

Expected: 모든 실행의 `투명 창 검사` 줄이 `통과`이고, 두 실행 모두 `shown 13개`(시작 화면 + 서버 연결 2·일반 3·잠금 1·업데이트 1·정보 2·개발자 도구 3)·`Exception 줄 0개`·종료 코드 0, c4cdcheck 둘 모두 종료 코드 0 — 고급 줄(포트 번호·그래픽카드 카드의 기다림 글·서버 다시 시작, 리얼톡 세부 넷과 선택지 낮음~최고, '내 감정' 카드와 안내 줄, 개발자 도구의 맨 위 경고 줄·'앱 기록'·거르기·칸 이름)이 새 글로 있고 옛 글은 없다. 고급 보기의 금지어(그래픽카드 카드 이름 등 기술 이름, 개발자 도구의 앱 기록 본문 — 이 PC의 로그가 들어 있다)는 검사 대상이 아니다(스펙 §5-1) — 수만 보고에 적는다. (계획 확인 때 잰 값: `a_ko` 157건·`a_en` 154건 — 모두 `settings/Debug`의 앱 기록 본문(파일 경로 등); 서버 연결·일반·정보 탭의 금지어는 '전' `ba_ko`의 9건(일반 5·서버 연결 3·정보 1)에서 0건이 되었다.)

키운 창(Task 0 Step 7의 `$TALL`과 같은 값 — 위 변수 블록에 있다)의 일반 탭 고급 보기 위·가운데·아래 — 기본 크기 창의 그림에는 리얼톡 세부 넷 위 "고급" 소제목과 '내 감정' 카드가 들어가지 않는다:

```powershell
& $PY "<스크래치>\c4cdrun.py" $B $A ga_ko --set $TALL --shots --expect 4 --seconds 150 -- -uiview advanced -uitextdump "$A\ga_ko.json" @PP @GV
& $PY "<스크래치>\c4cdrun.py" $B $A ga_en --set $TALL --shots --expect 4 --seconds 150 -- -uiview advanced -uilang en -uitextdump "$A\ga_en.json" @PP @GV
```

Expected: 두 실행 모두 `투명 창 검사` `통과`·`shown 4개`(시작 화면 + 일반 탭 위·가운데·아래)·`Exception 줄 0개`·종료 코드 0, 로그의 `[DebugArgs] -settingstab Etc shown rect=…` 높이가 580보다 크다(이 PC면 1400). 그림은 Task 8 Step 1이 본다.

- [ ] **Step 7: 정리**

스크래치 빌드만 끈다(경로로 골라 사용자 앱을 끄지 않게):

```powershell
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c4cdbuild*" } | Stop-Process
Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue
```

Expected: 마지막 줄이 비어 있다. 빌드 폴더의 `settings.json`·로그는 Task 8 끝에 지운다.

---

### Task 8: '전'·'후' 캡처 보기(같은 머리 두 번 찾기 포함), 금지어 수(보고용), 정리, 사용자 실측 점검표

스펙 §10-5·§11: 화면이 바뀌는 단계마다 '후' 세트를 찍는다 — 이 단계는 설정 창 서버 연결·일반(위·가운데·아래)·잠금(위·아래)·업데이트·도움말(위·가운데·아래)·정보(위·아래) × 기본·고급 × 한국어·영어, 개발자 도구(고급), 자비스 탭(Task 0). 캡처는 창 사각형만(`--shots`) — 화면에 사용자의 다른 창이 비칠 수 있고 개발자 도구의 앱 기록에는 이 PC의 경로가 찍히므로 캡처·글 쏟기 파일은 스크래치에만 두고 커밋하지 않으며 보고에도 옮기지 않는다.

**Files:** (코드 변경 없음 — 결과는 보고만)

- [ ] **Step 1: '전'·'후' 나란히 보기 — 같은 머리가 잇달아 두 번 나오지 않는다**

`<스크래치>\c4cdout\before\`(Task 0 Step 8·9)·`<스크래치>\c4cdout\t0\`(Task 0 Step 23)·`<스크래치>\c4cdout\after\`(Task 7)의 같은 자리 그림을 열어 본다(번호는 `shown` 차례 — '전' `b_ko_02_settingstab_Server.png` ↔ '후' `s_ko_02_settingstab_Server.png` 꼴). **손댄 모든 탭의 맨 위 그림(서버 연결·일반·잠금·업데이트·도움말·정보·개발자 도구·자비스 — 한국어·영어)에서 카드 머리 바로 아래 같은 글의 머리가 또 나오지 않는다**(C4b 검토 중요 1 — 글 쏟기는 한 화면의 같은 글을 하나로 모아 이것을 잡지 못한다): 일반 탭 리얼톡 카드는 머리 '리얼톡' 아래 회색 첫 설명 한 줄, '내 감정' 카드는 머리 아래 '감정 상태 함께 보내기', 업데이트 카드는 머리 '업데이트' 아래 '지금 버전', 정보 카드는 머리 '정보' 아래 배너, 잠금 카드는 '잠금' 아래 '화면 잠그기', 서버 연결 카드는 '서버 연결 설정' 아래 '서버 주소'. 그 밖에:
- 서버 연결(`…_02_settingstab_Server`): '서버 주소' 칸의 빈칸 안내 "비워 두면 이 컴퓨터", '접속 코드' 칸과 그 아래 안내 두 문장(줄바꿈 — 잘리지 않는다), 상태 줄. 고급(`a_…_Serverb`): '포트 번호'(빈칸 "비워 두면 3545")·그래픽카드 카드("서버에 연결되면 보여요")·맨 아래 '서버 다시 시작' 카드와 같은 이름의 버튼.
- 일반(`…_Etc`·`…_Etcm`·`…_Etcb`): '창 크기'·'Windows를 켜면 함께 켜기'·'마이크·리얼톡을 지난번 상태로 켜기'(한 줄 — 글자 사이로 갈라지지 않는다, 영어 'Restore the microphone and RealTalk as last used'도 한 줄; 전에는 옛 칸에서 '…켜' / '기'로 갈라졌다), 리얼톡 카드 첫 설명 줄(두 줄로 감겨도 잘리지 않는다 — 영어도), '알림 읽어 주기'·'읽어 줄 알림'(드롭다운 글 "끔"), 맨 아래 빨간 '설정 초기화' 줄 "설정을 처음 상태로 되돌려요". 고급(키운 창 `ga_ko`·`ga_en` — 위 그림 `…_02_settingstab_Etc`·가운데 `…_03_…Etcm`): 리얼톡 세부 넷('화면 읽는 해상도' 드롭다운 글 "높음"·'화면 보는 간격' 값 "10초"·'볼 화면'·'캡처에 캐릭터·창 포함') 위 "고급" 소제목, '내 감정' 카드와 그 맨 아래 안내 줄.
- 잠금(`…_Lock`·`…_Lockb`): '화면 잠그기' [잠그기], '앱을 켤 때 잠그기', '비밀번호 바꾸기' 카드의 칸 이름·빈칸 안내('처음 비밀번호는 3545예요.' 등)·[바꾸기]. 칸 글이 버튼과 겹치지 않는다.
- 업데이트(`…_Update`): '지금 버전'·'새 버전이 있는지 확인해요' [새 버전 확인]·'이번 버전에서 바뀐 점을 봐요' [바뀐 점 보기 ↗](꺼진 색)·'앱을 켤 때 새 버전 확인'·[지금 업데이트], 카드 맨 아래 회색 서버 안내 줄. '최신 버전' 줄 아래 '▸ 자세히'는 없다(아직 확인하지 않았다).
- 도움말(`…_Guide`·`…_Guidem`·`…_Guideb`): 섹션 머리 여섯(보라)과 본문 — 탭 목록 줄 "캐릭터 · 그래픽 · 자비스 · 소리·마이크 · 서버 연결 · 일반 · 잠금 · 업데이트 · 도움말 · 정보", 맨 아래 설명서 주소. 영어 화면도 본문은 한국어(요약본은 한국어 전용 — 지금과 같다).
- 정보(`…_About`·`…_Aboutb`): 새 배너(슬로건 "바탕화면 위의 Live2D / VRM 캐릭터 · 서버와 이어지는 캐릭터 앱", 칩 "캐릭터 앱 · Windows" — 영어 화면은 영어 그림), "OpenMascotAI v…", 소개 한 줄, 보라 밑줄 링크 넷(가운뎃점 사이 — 한 줄 또는 두 줄, 잘리지 않는다), "개발: 멜리사J (MelissaJSM)", 라이선스 두 줄, 보라 '▸ 사용한 라이브러리'(접힘 — 라이브러리 줄은 보이지 않는다); 옛 '문의' 머리·주소 줄·'- 닉네임' 줄이 없다.
- 개발자 도구(고급 `a_…_Debug`·`…_Debugm`·`…_Debugb`): 맨 위 주황 경고 한 줄, '앱 기록' 카드의 거르기 '자세히·일반·경고·오류', '화면 영역'·'마우스 아래 부위'.
- 자비스(`t0\jb_…`·`t0\jf_ko`·`t0\jv_…` ↔ `before\…` — Task 0 Step 23에서 이미 본 것): 기본 보기 맨 위 머리 한 번, 파일 색인 하위 칸 글 회색.

이상하면(겹침·잘림·빈 네모 글자·빈 줄 자리·같은 머리 두 번) 무엇이 어디서 그런지 보고에 적는다 — 고칠 것이면 그 Task 꼴의 커밋으로 고치고 Task 7을 다시 돈다.

- [ ] **Step 2: 금지어 수 — '전'과 견주기(보고용)**

Task 0·7의 글 쏟기 파일로(새 셸이어도 돌게 변수를 다시 정한다):

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
foreach ($n in "b_ko", "b_en", "ba_ko", "jb_ko", "jb_en") { & $PY "<스크래치>\c4cdcheck.py" $R "<스크래치>\c4cdout\before\$n.json" }
foreach ($n in "jb_ko", "jb_en") { & $PY "<스크래치>\c4cdcheck.py" $R "<스크래치>\c4cdout\t0\$n.json" }
foreach ($n in "s_ko", "s_en", "a_ko", "a_en") { & $PY "<스크래치>\c4cdcheck.py" $R "<스크래치>\c4cdout\after\$n.json" }
```

Expected: 모두 종료 코드 0(표지 없는 줄 0). 보고에 아래 꼴의 표를 적는다(자리별 수는 c4cdcheck의 `자리별:` 줄 — 기본 보기만 끝 기준):

| 모음 | 전(C4b 끝 — Task 0 Step 8) | 후(C4cd) | 비고 |
|---|---|---|---|
| 서버 연결 기본(`settings/Monitoring`) 한국어·영어 | … | 0 · 0 | 접속 토큰 안내('토큰')·'서버 IP' 빈칸 안내 'IP' 등 |
| 일반 기본(`settings/Etc`) 한국어·영어 | … | 0 · 0 | '설정·로그·매핑 창'·옛 초기화 줄 '클라이언트' 등 |
| 잠금·업데이트·정보 기본 한국어·영어 | … | 0 · 0 | 정보 탭 라이브러리 줄 'ONNX'(펼친 채였다) 등 |
| 도움말 기본(`settings/Guide`) | (찍지 않음 — 옛 요약본의 금지어는 정적 게이트 기준치) | 0 · 0 | 'About me'·'디버그'·'매핑'·'High' 등 |
| 자비스 기본(`settings/Jarvis`) 한국어·영어 | (C4b 끝 0 · 0) | 0 · 0 | Task 0은 금지어가 아니라 머리 겹침·하위 칸 |
| 고급 한국어(`ba_ko` ↔ `a_ko`) | … | … | 기술 이름 — 검사 대상 아님 |
| 정적 게이트 | 124 + 예외 5 | 51 + 예외 7 | 기준치 −73, 예외 +2(요약본 트레이 절의 지금 트레이 이름) |

- [ ] **Step 3: 정리**

스크래치 빌드가 남았으면 끄고(Task 7 Step 7과 같다), 빌드 폴더의 확인용 설정·사본 제품의 레지스트리·LocalLow를 지운다(이름 끝이 `OpenMascotAI C4cd Check`인 것만 — 사용자 앱의 `…\OpenMascotAI` 키·폴더는 있는지만 본다):

```powershell
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c4cdbuild*" } | Stop-Process
Remove-Item "<스크래치>\c4cdbuild\settings.json" -ErrorAction SilentlyContinue
Remove-Item "HKCU:\Software\MelissaIndustry\OpenMascotAI C4cd Check" -Recurse -ErrorAction SilentlyContinue
Remove-Item "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI C4cd Check" -Recurse -ErrorAction SilentlyContinue
Test-Path "<스크래치>\c4cdbuild\settings.json", "HKCU:\Software\MelissaIndustry\OpenMascotAI C4cd Check", "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI C4cd Check"
Test-Path "HKCU:\Software\MelissaIndustry\OpenMascotAI", "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI"
```

Expected: 첫 `Test-Path` 셋 모두 `False`; 둘째 줄은 사용자 앱의 것 — 있으면 `True`(지우지 않았다 — 있는지만 본다; 이 PC에서 사용자 앱을 쓰지 않았으면 `False`일 수 있다). 정션 `%TEMP%\omac6`·`%TEMP%\omac6b`는 다음 단계가 쓸 수 있으니 그대로 둔다(지울 때는 `cmd /c rmdir "%TEMP%\omac6"` — 정션만 지워지고 스크래치 사본은 남는다). 캡처·글 쏟기 파일은 커밋하지 않는다. `git status --short`에 이 계획의 커밋 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

- [ ] **Step 4: 사용자 실측 점검표(보고에 그대로 싣는다)**

이 단계는 C4b 검토 후속(Task 0 — 자비스 탭·내 목소리 [보정] 실패 글)과 설정 창 서버 연결·일반·잠금·업데이트·도움말·정보·개발자 도구 탭, 트레이 '도움말'·'정보', 잠금 화면 글, 업데이트 창 글이 바뀐다. 무인 확인(Task 0 끝·Task 7)이 보지 못하는 손 조작·서버가 켜진 상태를 사용자가 실제 앱(빌드)에서 본다:

1. 자비스 탭(Task 0a): 기본 보기 맨 위가 카드 머리 '자비스 모드' → 회색 "말로 컴퓨터 일을 시켜요." → '자비스 모드 켜기'(보라색 큰 '자비스 모드'가 한 번 더 나오지 않는다 — 영어도 'Jarvis Mode' 한 번).
2. 자비스 탭 고급 보기 '파일 색인'(Task 0a): '파일 이름 색인 사용'을 끄면 그 밑 두 칸('범위를 모든 드라이브로 넓히기'·'상주 감시')의 글이 바로 회색이 되고 스위치를 누를 수 없다(스위치 색은 그대로), 켜면 바로 풀린다(묻기 세부 마스터와 같다). 켠 채 [취소]로 닫았다 다시 열면 저장된 값(꺼짐)에 맞게 다시 회색이다.
3. 내 목소리 [보정] 실패(Task 0b — 서버가 켜진 채, 내 목소리를 등록해 둔 상태 — [보정]은 등록돼 있을 때만 누를 수 있다): [보정]을 누르고 문장 대신 한 낱말만 짧게 말한 뒤 조용히 있으면 "녹음이 너무 짧았어요. [보정]을 다시 누르고 문장을 조금 더 길게 읽어 주세요."(+ '▸ 자세히'를 펼치면 "code: too_short" — 앱이 녹음 길이만 먼저 보므로 앞뒤가 조용한 짧은 말은 서버가 거른다). 다른 코드(등록 없음 — 다른 기기에서 등록을 지운 직후, 모델 없음, 녹음 형식)는 손으로 만들기 어렵다 — 그 글은 Task 0b의 테스트(한국어·영어)가 본다.
4. 서버 연결 탭: '서버 주소'(빈칸 "비워 두면 이 컴퓨터"), '접속 코드'([보기]) 아래 안내 "다른 컴퓨터의 서버에 붙을 때만 넣어요. 서버 PC 관리 패널 '기기 연결'에서 만든 코드를 붙여 넣으세요." — 관리 패널에 '기기 연결' 탭이 있다; 형식에 맞지 않는 코드를 넣으면 "접속 코드는 16~128자의 …". 고급: '포트 번호', 서버에 연결되면 그래픽카드 카드에 "그래픽카드 0 · 이름"·"… GB · 사용률 n%"·역할 "대화 모델 · 목소리 · 감정 분석 · 음성 인식"(쓰는 것만)·"자동으로 고른 그래픽카드: …", [서버 다시 시작] → 확인 "서버를 다시 시작할까요? 진행 중인 대화가 끊겨요." [다시 시작]/[취소](누르지 않아도 된다 — 확인 글만 보고 [취소]).
5. 일반 탭: '창 크기'(100/125/150%), 'Windows를 켜면 함께 켜기'(관리 패널 '캐릭터 앱' 화면 안내의 이름과 같다), '마이크·리얼톡을 지난번 상태로 켜기', 리얼톡 카드 첫 설명. 고급: '화면 읽는 해상도'(낮음·보통·높음·최고)를 바꾸고 [확인] → 다시 열어도 그 값(저장 파일의 `desktop.realTalkPixel`은 Low·Medium·High·Ultra 그대로 — 리얼톡이 그 해상도로 화면을 본다), '화면 보는 간격' 슬라이더 값이 "10초" 꼴, '볼 화면', '캡처에 캐릭터·창 포함'. '알림 읽어 주기' — '읽어 줄 알림' 끔·Windows 알림·카카오톡 + Windows 알림(골라 저장한 뒤 알림이 오면 전과 같이 동작). '내 감정'(고급) 카드의 안내 줄. 단축키가 다른 프로그램과 겹치면 안내가 "설정 '일반' 탭의 '단축키'에서 …"(트레이 풍선도 '일반' 탭). 맨 아래 '설정 초기화' — [초기화] → 확인 카드 세 줄("설정을 처음 상태로 되돌릴까요? 되돌린 뒤 앱이 다시 시작돼요." · 지워지는 것 · 남는 것) — 실제로 되돌리지 않아도 된다(글만 보고 [취소]).
6. 잠금 탭: [잠그기] → 확인 "화면을 잠글까요? 풀려면 비밀번호가 필요해요." + "비밀번호를 바꾼 적이 없다면 3545예요." → [잠그기] → 잠금 화면 "잠겨 있어요.\n비밀번호를 넣어 주세요.", 틀리면 "비밀번호가 맞지 않아요.", '비밀번호를 잊었나요?' → "설정을 처음 상태로 되돌리면 잠금이 풀려요. 대화 기록과 기억은 서버에 그대로 남아요."([취소]). '앱을 켤 때 잠그기'를 켜고 앱을 다시 켜면 "잠긴 채로 다시 시작했어요.\n비밀번호를 넣어 주세요.". 비밀번호 바꾸기: 빈 칸 → "빈 칸이 있어요.", 지금 비밀번호가 틀리면 "비밀번호가 맞지 않아요.", 새 두 칸이 다르면 "새 비밀번호 두 칸이 서로 달라요.", 바꾸면 "비밀번호를 바꿨어요."(잠금 동작은 전과 같다 — 기본 비밀번호가 보이는 문제는 2단계 잠금 보안).
7. 업데이트 탭: [새 버전 확인] → 새 버전이 없으면 "최신 버전이에요" 또는 "아직 올라온 새 버전이 없어요"(릴리스에 이 앱의 zip이 없을 때 — '▸ 자세히'에 원문); 인터넷을 끊고 누르면 "새 버전 정보를 가져오지 못했어요. 인터넷 연결을 확인해 주세요." + 바로 아래 "▸ 자세히"(펼치면 "API 실패: 0 …" 꼴 원문 + [복사]), 다시 누르면 '▸ 자세히'가 접혔다가 결과에 따라 다시 생긴다; 카드 맨 아래 "서버도 같은 버전으로 맞춰 주세요(서버 PC 관리 패널의 '업데이트' 탭)." — 관리 패널에 '업데이트' 탭이 있다. 새 버전이 있을 때 시작 화면의 업데이트 창 글 "새 버전이 있어요: v… (지금 v…)"·"업데이트 받는 중"·"받은 파일을 확인하는 중이에요…"·[바뀐 점 보기 ↗].
8. 도움말 탭: 인터넷이 될 때도 원격 문서를 받지 못하면(지금 저장소 공개 전) 내장 요약본이 보인다 — 탭 이름·버튼 이름이 지금 화면과 같다; 트레이 메뉴 절의 '마스코트 표시'·'조용한 모드'는 트레이 메뉴에 지금 보이는 이름 그대로(트레이 이름 단계 C7에서 함께 바뀐다).
9. 정보 탭: 새 배너(한국어·영어), 이름과 버전이 업데이트 탭의 '지금 버전'과 같다, 링크 넷을 누르면 브라우저(사용설명서 — 영어 화면이면 영어 설명서 주소·GitHub·릴리스 목록)와 메일 앱('문의')이 열린다(설정 창 아래 깔리지 않는다), '▸ 사용한 라이브러리'를 누르면 '▾ …'로 바뀌며 라이브러리 넷(링크)이 펼쳐지고 다시 누르면 접힌다.
10. 개발자 도구 탭(고급): 맨 위 경고 줄, '앱 기록' 거르기 넷(자세히·일반·경고·오류 — 누르면 그 단계만), 기록이 없을 때 "(기록 없음)".
11. 트레이·우클릭 메뉴: '도움말'·'정보'(옛 '가이드'·'About me') — 누르면 그 탭이 열린다; 영어 화면은 'Help'·'About'.
12. 영어(설정 → 언어 English): 바뀐 탭들의 칸 이름·안내가 잘리지 않는다(특히 접속 코드 안내 두 문장, 리얼톡 첫 설명, 설정 초기화 확인 세 줄, 잠금 확인, 업데이트 서버 안내, 정보 소개·링크 줄).
13. 알고 있는 과도기(다음 단계): 잠금 탭 하단 [확인]·[취소]와 [서버 설정 적용](저장 방식 단계 C5), [지우기]·[모두 지우기] 앞의 확인(C6), 트레이 이름('로그'·'조용한 모드'·'마스코트 표시'·'30분 조용히' — C7)과 방해 금지 안내·상태등 풍선의 그 이름, 기본 비밀번호가 화면에 보이는 것(2단계 잠금 보안), 시작 화면의 'VAD 모델 내려받는 중'(C9), README 히어로 문구와 깃북 설명서(덩어리 3).

---

## 이 계획에서 정한 것(스펙이 정하지 않은 부분)

- **Task 나눔(0 + 8개)**: 준비·'전' 세트·C4b 검토 후속(커밋 둘 — 0a·0b)·Task 0 끝 확인(0) → C4c 순수 쪽(1) → C4d 순수 쪽(2) → 글자 표·씬 베이크·관리 패널의 같은 이름 둘(3) → 서버 연결·일반·잠금 런타임(4) → 업데이트·도움말 런타임(5) → 정보·개발자 도구 런타임과 배너(6) → 전체 확인(7) → '전'·'후' 캡처·표·정리·점검표(8). C4c와 C4d를 한 계획으로 묶었다 — 무거운 Unity 확인(빌드·실빌드·캡처)을 한 번에 돌리려고(조정자 지시). Task 0은 C4b처럼 따로 커밋하고 확인할 수 있다(조정자 지시 — C4b 검토가 승인한 뒤 남긴 것).
- **자비스 탭 머리 겹침(Task 0a — C4b 검토 중요 1)**: 고칠 곳은 코드의 구역 머리다 — 씬 카드 머리('자비스 모드')가 탭 맨 위의 머리이고(스펙 §3-3 "머리 아래 한 줄"·§14-12), 그 아래 한 줄 설명이 온다. 번역 키 '자비스 모드'는 씬 카드 머리와 트레이 메뉴가 계속 쓰므로 그대로다. 같은 글은 글 쏟기에서 한 화면에 하나로 모이므로(`UiTextDumpModel`) 이 계획은 손댄 모든 탭의 맨 위 그림에서 '같은 머리가 잇달아 두 번 나오지 않는다'를 눈으로 본다(Task 0 Step 23·Task 8 Step 1 — C4c·C4d의 새 머리 포함).
- **하위 칸 잠그기 일반화(Task 0a — 작은 3)**: 묻기 세부 전용이던 목록 둘·함수 둘(`AddConfirmChild`·`SetConfirmChildrenEnabled`)을 `JarvisTabController` 안의 작은 형식 `ChildGroup`(`Add`·`SetEnabled`) + `AddChild(group, …)` 하나로 바꿔 묻기 세부와 파일 색인 범위(모든 드라이브·상주 감시)가 같이 쓴다(복사하지 않는다). 처음 모습은 행을 만든 뒤 `SetEnabled(저장값)`, 창을 열 때·[취소]·부팅(설정 초기화 뒤 포함)은 마스터 줄의 `onChanged`(바인딩이 값을 읽을 때마다 부른다)가 맞춘다 — 묻기 세부와 같은 길이라 EditMode 테스트는 따로 두지 않고 실빌드 그림(색인 끔 → 회색)으로 본다.
- **[보정] 실패 글(Task 0b — 작은 2, 조정자가 글을 맡겼다)**: 등록 실패와 같은 꼴 — 녹음 형식(`bad_format`) "녹음이 제대로 되지 않았어요. 위 '마이크' 카드에서 장치를 확인해 주세요."(등록과 같은 키 — 두 곳이 함께 쓰는 속성 하나), 모델 없음(`speaker_error`) 상태 줄과 같은 받을 곳 글(다시 해도 소용없다), 등록 없음(`not_enrolled`) "등록한 목소리가 없어요. 먼저 [등록]으로 내 목소리를 등록해 주세요."(영어 "No voice is enrolled yet. Enroll your voice with [Enroll] first."), 너무 짧음(`too_short`) "녹음이 너무 짧았어요. [보정]을 다시 누르고 문장을 조금 더 길게 읽어 주세요."("The recording was too short. Press [Calibrate] again and read the sentence a little longer."), 그 밖 지금 글. 버튼 이름은 카드의 [등록]·[보정](영어 Enroll·Calibrate). 코드는 '▸ 자세히'에 그대로. 영어 테스트가 `Loc`을 쓰도록 `OpenMascotAI.Settings.Tests` 어셈블리가 `OpenMascotAI.Localization`을 참조한다(다른 테스트 어셈블리와 같다).
- **`InsertCodeAdvancedHeader`(Task 0b — 작은 4)**: C4c·C4d는 이 함수를 쓰지 않는다(새 줄은 모두 `ViewRow_` 안내 줄·'▸ 자세히') — 그래서 고치지 않고 한계(보기로만 숨고 아래 줄을 따라가지 않는다 — 늘 보이는 고급 줄 위에만 쓴다)를 문서 주석에 적었다. 잔손질 둘(견본 이름 별칭, `VadMissingText` 주석)은 동작이 같다.
- **접속 코드(스펙 §3-5)**: 칸 이름 '접속 코드'(용어 사전), 안내 "다른 컴퓨터의 서버에 붙을 때만 넣어요. 서버 PC 관리 패널 '기기 연결'에서 만든 코드를 붙여 넣으세요."(만드는 곳 = 관리 패널 '기기 연결' 화면 — C3 `PanelScreens.Devices`와 같은 이름). 씬 글은 런타임이 늘 덮어쓰는 글과 같게 두고(`AccessTokenRules.DefaultHint`) 새 `SceneTextSourcesTests`가 넷(접속 안내·상태 줄 첫 글·그래픽카드 기다림 글·[바뀐 점 보기 ↗])을 지킨다. 칸 이름도 표의 상수 한 곳(`AccessTokenRow.LabelText = SettingsLayoutSpec.AccessCodeLabel`).
- **그래픽카드 카드(고급)**: "그래픽카드 0 · 이름"(옛 'GPU 0'), '사용률'(옛 '부하'), 역할 이름은 서버 태그를 쉬운 말로(LLM → 대화 모델, TTS → 목소리, 서버 태그 '감정분석' → 감정 분석, ASR → 음성 인식 — `GpuCardFormat.RoleName`), "자동으로 고른 그래픽카드: …", 기다림 "서버에 연결되면 보여요". 카드 머리 '서버 그래픽카드'의 영어 'Server GPU'(금지어 'GPU' — 고급 카드지만 정적 게이트는 번역 표 전체를 본다)를 'Server graphics cards'로(`fill`이 있는 영어를 덮어쓴다 — 꺼진 옛 제목 '서버 그래픽카드 상태 확인'의 영어도).
- **'서버 재부팅' → '서버 다시 시작'**(용어 사전): 카드 머리·버튼 글이 같은 말(버튼 글 = 카드 머리 상수), 확인 글 "서버를 다시 시작할까요? 진행 중인 대화가 끊겨요."
- **일반 탭 이름**: 카드 머리 '창 크기'(옛 '창 배율')·'알림 읽어 주기'(옛 '알림 설정' — 무엇을 하는 카드인지)·'내 감정'(옛 '사용자 감정인식 설정'), 칸 'Windows를 켜면 함께 켜기'·'마이크·리얼톡을 지난번 상태로 켜기'(무엇이 되살아나는지)·'화면 읽는 해상도'·'화면 보는 간격'·'볼 화면'·'캡처에 캐릭터·창 포함'('UI' → '창')·'읽어 줄 알림'·'감정 상태 함께 보내기'(숨긴 값 알림 이름과 같은 말)·창 크기 줄 '설정·대화 기록·표정·모션 창과 우클릭 메뉴'(C2가 바꾼 창 이름). 관리 패널이 캐릭터 앱 화면을 부르는 표(`client_screens.js`)의 두 이름('서버 주소'·'Windows를 켜면 함께 켜기')도 같이 바꿨다(관리 패널 정적 테스트가 두 번역 표의 영어가 같은지 본다 — Server address·Start with Windows).
- **글 칸 너비(Task 3 — 계획 확인의 실빌드 그림에서 찾았다)**: 스펙 이름 '마이크·리얼톡을 지난번 상태로 켜기'가 옛 라벨 칸(290px — 옛 이름에 맞춘 칸)에 한 줄로 들어가지 않아 한글 글자 사이로 '…상태로 켜' / '기'로 갈라졌다(영어는 두 줄로 감겼다). 이름(스펙)은 그대로 두고 칸을 같은 '시작할 때' 카드 인사 행의 칸(520px)과 같게 넓힌다 — 씬은 손으로 고치지 않으므로 글자 표 옆에 새 표 `SettingsLayoutSpec.LabelWidths`(자리 = 이름을 바꾸는 그 경로, 너비)를 두고 `SettingsLayoutBaker`에 단계 하나(3-2b — RectTransform 가로만, 멱등)와 SelfCheck 한 줄을 더했다. TMP의 한글 줄바꿈 규칙(전역 설정)이나 `<nobr>` 태그(번역 키가 태그를 품는다)는 쓰지 않았다.
- **드롭다운 선택지(저장값 그대로)**: 화면 읽는 해상도 낮음·보통·높음·최고(옛 Low~Ultra) — 선택지 글이 곧 저장값이던 묶기를 자리 묶기로 바꾸고 저장값은 옛 영어 이름(`DesktopObserver`가 읽는다 — `GeneralTabModel.PixelValues`, 모르는 값은 '높음'), 읽어 줄 알림 끔·Windows 알림·카카오톡 + Windows 알림(옛 없음·윈도우·카톡+윈도우 — 저장값 0·1·2 그대로). 영어 선택지는 번역 표에 이미 있는 Low·Normal·High·Highest·Off를 쓴다.
- **간격 값 글**: "10초"(반올림 정수 + 단위 — 옛 "10.0s"; 영어 "10 sec").
- **안내 줄 둘(스펙 §3-6)**: 리얼톡 카드 머리 바로 아래 첫 설명 "화면을 보고 먼저 말을 걸어요. 켜고 끄기는 트레이 메뉴 '리얼톡'에서 해요."(기본 — 공통 §5-2, 머리는 짧게 두고 설명은 줄로), '내 감정' 카드(고급) 맨 아래 "켜면 대화 모델에 내 감정 상태를 함께 보내요. 지금은 감정을 읽지 않고 늘 '보통'으로 보내요."(실제 동작 그대로). 런타임 줄(`ViewRow_` — 단계 표에 넣지 않고 카드를 따른다).
- **'설정 초기화'**: 줄 "설정을 처음 상태로 되돌려요", 확인 카드 세 줄 해요체 — '지워지는 것: 이 PC의 캐릭터 앱 설정(… 소리·마이크 …)'(옛 '클라이언트'·'음성'), 남는 것은 그대로.
- **잠금(스펙 §3-7 — 문구만)**: 글은 새 `Settings/LockText`(잠금 화면 둘·결과 넷·복구 안내·기본 비밀번호 안내 "비밀번호를 바꾼 적이 없다면 3545예요."), 씬 글자는 칸 이름·빈칸 안내('처음 비밀번호는 3545예요.' 등)·[잠그기]·[바꾸기]. 기본 비밀번호가 화면에 보이는 것과 '비밀번호를 잊었나요?'로 잠금이 풀리는 것은 2단계(공통 §9 잠금 보안)라 그대로 둔다. 잠금 탭 하단 [확인]·[취소] 숨김은 저장 방식 단계(C5).
- **쓰지 않는 옛 팝업**: `Dimmers/AlartDimmerReset`·`AlartDimmerLock`의 본문(합니다체 — 탭 안 확인 카드로 바뀐 뒤 옛 베이커의 복제 원본으로만 남았다)을 비웠다. `InstructionDimmer`의 머리 '가이드'는 같은 경로가 둘이라(글자 표는 한 자리만 받는다) 그대로 두었다 — 정적 게이트 기준치에 '가이드' 하나가 남는다(화면에 나오지 않는다). `LockPasswordChange`의 '비밀번호 변경'·'변경'도 그대로(같은 이유 — 쓰지 않는 팝업).
- **업데이트(스펙 §3-8)**: 응답 404이거나 최신 릴리스에 이 앱의 zip이 없으면 "아직 올라온 새 버전이 없어요"(관리 패널 업데이트 탭 U11과 같은 규칙 — `ReleaseFeed`가 그 경우를 따로 알린다), 그 밖의 실패는 "새 버전 정보를 가져오지 못했어요. 인터넷 연결을 확인해 주세요.", 원문은 '최신 버전' 줄 아래 '▸ 자세히'(C2 `DetailToggle`)에만. 결과 글은 조사 없는 꼴("새 버전이 있어요: v1.2.6"). 줄·버튼 이름은 관리 패널 업데이트 탭과 같은 말('지금 버전'·[새 버전 확인]·[바뀐 점 보기 ↗]·'앱을 켤 때 새 버전 확인'). 카드 맨 아래 서버 버전 안내 줄(관리 패널 '업데이트' 탭 — C3 `PanelScreens.Updates`). 업데이트 창 진행 글 해요체(옛 '무결성' → '온전한지').
- **도움말 요약본**: 지금 화면에 맞게 다시 썼다(탭 11개, '고급 설정 보기'와 개발자 도구, '바로 저장', '표정·모션 설정', 접속 코드, 소리·마이크·일반, '화면 읽는 해상도는 높음 이상', 관리 패널 홈 [시작], 대화 기록 창, '비밀번호를 잊었나요?') — 기본 화면 금지어 없이. 본문은 지금처럼 한국어 설명서 말투(합니다체 — 문구 게이트 ③ 밖)이고 영어 화면에도 한국어(요약본은 한국어 전용 — 원본을 깃북으로 바꾸지 않는다는 사용자 결정 그대로). 트레이 메뉴 절은 지금 트레이에 보이는 이름 그대로 적어(설명과 화면이 어긋나지 않게) '마스코트 표시'·'조용한 모드'가 옛 이름 검사(②)에 걸린다 — 이유를 적은 예외 둘로 두고 트레이 이름 단계(C7)가 트레이와 함께 고치며 지운다. 검사 인자 `-guidebuiltin`(새 — 원격 문서·캐시 없이 요약본을 그리게, 무인 글 쏟기·캡처용).
- **트레이 '도움말'·'정보'**: 옛 '가이드'·'About me'(영어 고정 — 번역도 거치지 않았다)를 탭 이름과 같게 — 스펙 §3-8이 C4d 몫으로 둔 둘만 앞당겼다(다른 트레이 이름은 C7).
- **정보 탭(스펙 §3-8·§14-16)**: 씬 구조는 그대로 두고 런타임(`AboutTabView`)이 관리 패널 정보 탭과 같은 차례로 다시 늘어놓는다 — 이름과 버전(꺼져 있던 제목 켜기)·소개 "바탕화면 위에서 캐릭터와 이야기하는 캐릭터 앱이에요. 성격·목소리·기억은 서버가 맡고, 이 앱은 서버에 접속해 캐릭터를 보여 줘요."(서버와 캐릭터 앱이 하는 일 — 공통 §3)·링크 넷(사용설명서 — 언어별 주소·GitHub·새 버전 받기(릴리스 목록)·문의 — 관리 패널 '문의'와 같은 메일 링크, 가운뎃점 사이)·개발자 표기(스펙의 글 "개발: 멜리사J (MelissaJSM)" — 씬 글자)·라이선스 두 줄(관리 패널과 같은 뜻 — 씬 글자)·'▸ 사용한 라이브러리'(옛 'Use License' 줄을 접힘 머리로, 펼친 링크 넷은 화면 글 검사 밖 `UiTextRole.Detail`). 옛 '문의' 머리와 주소 줄은 숨긴다 — 개인 연락처는 '문의' 링크 주소로만(그 주소는 저장소가 이미 README·관리 패널에 공개한 것). 펼침 표시는 '▸ 자세히'와 같은 규칙(`DetailToggleModel.FoldHeader` — 글꼴이 ▸·▾를 못 그리면 ▶·▼, 그 판정을 `DetailToggle.DrawsSmallGlyphs`로 열었다).
- **정보 탭 배너**: 서버 배너와 같은 꼴로 그 앱이 무엇인지만 — 슬로건 "바탕화면 위의 Live2D / VRM 캐릭터 · 서버와 이어지는 캐릭터 앱"(영어 "Live2D / VRM desktop companion · the character app for your server"), 칩 "캐릭터 앱 · Windows"(기술 이름 'Unity 6' 빼고). 생성기에 새 모드 `about-client`(배너 둘과 SVG 둘만), 전체 생성(`generate.py`만)과 `about-en`도 새 문구를 쓴다. README 히어로(`TAGLINE_KO`·`CHIP_CLIENT`)는 덩어리 3(설명서·README)에서.
- **개발자 도구**: 카드 '앱 기록'(대화 기록 창과 다른 것 — 스펙 §6), 거르기 '자세히·일반·경고·오류'(옛 Verbose·Log·Warn·Error — '자세히'·'일반'은 번역 표에 있는 키, 영어 Details·General), '화면 영역'·'마우스 아래 부위', 빈 기록 "(기록 없음)", 탭 맨 위 경고 한 줄(공통 §4-1 — 경고 색, 탭 Content의 직계 런타임 줄).
- **단축키 안내**: '설정의 기타 탭' → "설정 '일반' 탭의 '단축키'"(C2가 탭 이름을 바꿨다), '윈도우' → 'Windows'.
- **영어(채움)**: 이 앱 번역 표의 관례(' — ' 대신 ' - ')와 관리 패널 번역 표의 같은 말(Access code·Devices·Updates·Chat model·What's new ↗·Check for updates·Current version·Manual·Get the new version·Contact·Developer: MelissaJ (MelissaJSM))에 맞췄다.
- **줄끝(CRLF)**: 정적 게이트 파일만 이 PC의 `--prune`이 CRLF로 다시 쓴다 — 손으로 고치는 Task 5 Step 7 바로 앞(Step 6)에 LF로 되돌리는 한 줄을 두었다(C4b 구현이 블록을 CRLF로 바꿔야 했던 일). 계획 재생도 파일을 바이트 그대로 다뤄 그 단계 없이는 블록이 맞지 않는 것을 확인했다(계획 검증 기록).
- **자비스 탭 고급 보기 그림(조정자 요청)**: 기본 크기 설정 창으로는 '한 번 더 묻기' 세부의 "고급" 소제목과 기록·사용자 별칭·한도가 한 그림에 온전히 들어가지 않아(C4b 캡처), 확인용 `settings.json`의 창 크기(`windows` — `Win_Setting`)를 화면 높이만큼(앱이 화면에 맞게 줄인다) 키워 위·가운데·아래를 찍는다 — 앱 코드를 바꾸지 않고 C4b 끝 빌드로 '전'을 찍기 위해서다.
- **확인 도구**: C4b의 셋을 그대로 옮겨 이름·정션(`omac6`·`omac6b`)·제품 이름(`OpenMascotAI C4cd Check`)·지켜볼 로그 줄만 바꾸고, `c4cdcheck.py`에 `--where-lacks` 하나를 더했다(정보 탭 화면 글에 '@'가 없는지).
- **새 `.meta` GUID 9개**(Task 1 넷·Task 2 둘·Task 3 하나·Task 4 하나·Task 6 하나 — Task 0은 새 파일이 없다)는 시작 상태와 실제 작업 트리의 `.meta`(라이브러리 폴더 빼고) GUID 1876개와 겹치지 않는 것을 골랐다(스크래치 `tools/guid_check.py`).

## 이 단계가 하지 않는 것(다음 단계·후속)

- **C5(저장 방식)**: 잠금 탭 하단 [확인]·[취소] 숨김, 서버 연결 탭 [서버 설정 적용], 줄 옆 '바로 저장' 표시.
- **C6(확인 창)**: [지우기]·[모두 지우기] 앞의 확인, 확인 창 문구들.
- **C7(트레이·풍선 이름)**: 트레이 '로그'·'조용한 모드'·'마스코트 표시'·'30분/1시간 조용히'와 같은 이름이 든 글(방해 금지 안내, 상태등 풍선의 조용한 모드 줄, 자비스 도구 결과, 도움말 요약본 트레이 절 — 그때 예외 둘을 지운다). 알림 읽어 주기 카드의 하위 칸 흐리게(알림을 끔으로 두었을 때)도 하지 않는다.
- **C9**: 시작 화면의 'VAD 모델 내려받는 중'(IntroScene — 기준치에 남는다), 금지어 0건 전체 게이트·번역 정리.
- **2단계 잠금 보안**: 기본 비밀번호가 화면에 보이는 것, '비밀번호를 잊었나요?'로 잠금이 풀리는 것(이 계획은 문구만).
- **덩어리 3**: README 히어로 문구·깃북 설명서. 도움말 원본을 깃북으로 바꾸지 않는다(사용자 결정 — 재제안 금지).
- **C4b 검토가 C6·C7·C9로 넘긴 것**: 지우기 실패 줄, 꺼진 빨간 [지우기], 다시 열었을 때의 받기 실패 이유, 예외 원문, 받기 실패의 할 일, 말 시작·끝 감지 파일 카드의 링크 색·배치.
- `InsertCodeAdvancedHeader`를 아래 줄을 따라가게 고치는 것(지금 쓰는 곳이 늘 보이는 줄 위뿐이라 주석만).
- 관리 패널(덩어리 1)은 캐릭터 앱 화면 이름 둘 말고 고치지 않는다. 말풍선 대사(공통 §10)는 고치지 않는다. 금지된 재제안(방화벽 자동 등록, 캐릭터 앱이 서버 켜기, venv·설치 스크립트, PC 음성 웨이크워드, 유휴 30fps, 감정 카드 그림자, 트레이·위성 배치 되돌리기, 여러 기기 동시 출력 대책, 네이버·카카오·공식 검색 API, 이미지 정체 파악의 비전·유료 검색)은 이 단계와 상관이 없다.

## 계획 검증 기록(2026-10-22)

- **시작 상태**: HEAD `98589b0b`(C4b 구현 끝)의 `git archive`(스크래치 `c4cdplan/start/` — 파일 3559개, 정적 게이트 파일만 작업 트리처럼 CRLF). 계획을 쓰기 시작할 때는 C4b 계획 재생 끝 상태(실제로 구운 씬·프리팹 포함)를 시작으로 썼고, C4b가 들어온 뒤 `git archive 98589b0b`와 견줘 정적 게이트 파일의 줄끝 말고 바이트까지 같은 것을 보았다(씬·받기 프리팹 포함). 번역 표 `report` `OK`·`missing client` `[]`(캐릭터 앱 1001개·관리 패널 1702개), 정적 게이트 `위반 129건 · 기준치 124건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`.
- **C4b 검토 항목 대조**: 조정자가 적은 자리를 HEAD에서 그대로 찾았다 — `JarvisTabController.BuildModeAndExamples`의 `Header(Loc.T("자비스 모드"))`(씬 카드 머리와 같은 글)·`BuildFileIndexRows`의 하위 칸 둘(`indent: true`만, 잠그기 없음)·`AddConfirmChild`/`SetConfirmChildrenEnabled`·`JarvisTabNames` 값 넷, `SoundMicText.CalibrateFailed(code)`(한 글)와 부르는 곳 `VoiceTabController.Flow`, 서버 `/asr/speaker/calibrate`의 코드 넷(`not_enrolled`·`bad_format`·`too_short`(`_decode_sample`)·`speaker_error`), `SettingsViewFilter.InsertCodeAdvancedHeader`(목록에 들지 않음 — 쓰는 곳은 마지막 판정 줄 하나), `SettingsLayoutSpec.VadMissingText` 주석(받기 도구는 버튼·진행 칸만 쓴다). [보정] 버튼은 등록돼 있을 때만 눌린다(`SpeakerCardButtons` — 점검표 글을 그에 맞췄다).
- **재생**(`replay.py --skip-pytest`, 위 시작 상태에 Task 0부터 차례로 — 파일을 바이트 그대로 읽고 쓴다): 편집 131곳·새 파일 18개(`.meta` 9 포함)·채움 7번(웹 채움 1 포함)·씬 베이크 흉내 1번(`tools/bake_sim_c4cd.py` — 글 49·머리 5·드롭다운 2·행 라벨 1, 바꾼 곳 64개 — 글 칸 너비는 흉내 내지 않는다: 무거운 확인의 실제 베이크가 본다) — 모든 '바꾸기 전'이 그 시점에 줄 단위로도 글 조각으로도 정확히 한 번 나왔고(앞뒤 빈 줄로 시작·끝나는 블록 없음) 역슬래시-u가 든 블록은 없다. 번역 표: 캐릭터 앱 1001(시작) → 1001(Task 0a) → 1003(0b) → 1021(Task 1) → 1029(Task 2) → 1027(Task 3) → 1018(Task 4) → 1018(Task 5) → 1018(Task 6), 관리 패널 1702(Task 3에서 +2 −2). 정적 게이트 기준치 124 + 예외 5(C4b 끝 — Task 0 그대로) → 116(Task 1) → 110(Task 2) → 89(Task 3) → 77(Task 4) → 51 + 예외 7(Task 5 — 도움말 요약본 트레이 절의 예외 둘) → 51(Task 6)(예외 5 → 7). Task 끝마다 `report` `OK`, Task 4·5·6 끝의 옛 글·`?? AddComponent` 찾기 없음. **줄끝**: 같은 재생에서 Task 5 Step 6(게이트 파일 LF로)을 빼면 Step 7의 편집이 "(파일이 CRLF)"로 맞지 않는다 — 그 단계가 있어야 한다는 것을 확인했다.
- **끝 상태 대조**(컴파일 대신이 아니다): 재생 끝 상태가 무대 원본(새 파일·고친 파일 68개)과 파일 단위로 같다(`tools/final_cmp.py` — 다른 것은 `scripts/ui/client_copy_gate.json`의 기준치뿐: 무대에는 예외 둘만 넣고 기준치는 계획의 `--prune`이 줄인다), 같은 파일을 여러 Task가 고친 곳은 앞 Task의 줄이 뒤 사본에 있다(`tools/carry_check.py`), 이 계획이 만들거나 고치거나 부르는 형식 52개의 `형식.멤버` 참조가 모두 선언을 찾는다(`tools/xref.py`), 고친·새 C# 파일 54개의 괄호 짝이 맞다(`tools/cs_balance.py`).
- **테스트 수**(파일에서 센 것 — `tools/nunit_count.py`): Task 0 — `SoundMicTextTests` 6 → 8(+2); Task 1 — `AccessTokenTests` 27 → 28, `GpuCardFormatTests` 12 → 14, `GeneralTabModelTests` 4(새), `LockTextTests` 3(새)(+10; `CaptureHotkeyRulesTests` 9·`StatusLightLabelsTests` 14 그대로); Task 2 — `UpdateTabModelTests` 5 → 7, `UpdateFlowModelTests` 39 → 40, `ReleaseFeedTests` 24 → 25, `DetailToggleModelTests` 11 → 12, `DebugTabModelTests` 19 → 20, `UiDebugArgsTests` 14 → 15, `AboutTextTests` 5(새)(+12; `TrayMenuModelTests` 28 그대로); Task 3 — `SettingsLayoutSpecTests` 28 → 33, `SettingLevelsTests` 31 → 32, `SceneTextSourcesTests` 2(새)(+8). 합계 +32.
- **씬 글 대조**(`tools/scene_texts.py`·`tools/bake_sim_c4cd.py --report`): 표의 옛 글 49곳·머리 5·선택지 2·행 라벨 1이 시작 씬의 그 자리에 있고(드리프트 없음), 흉내 뒤 옛 글이 씬에서 사라진다 — 남는 것은 다른 자리의 같은 글뿐('사용자 감정인식 설정'(꺼진 옛 제목 오브젝트)·'비밀번호 변경'·'변경'(쓰지 않는 팝업 `LockPasswordChange`)·'없음'·'잠금'(다른 자리의 같은 낱말)). 테스트 `MainScene_HasNoOldServerGeneralLockUpdateAboutDeveloperTexts`는 그 남는 글을 보지 않는다. 같은 대조에서 기존 테스트 `MainScene_CarriesMergedCardHeaders`가 옛 머리 '알림 설정'·'서버 재부팅'을 씬에서 찾고 있던 것을 찾아 새 머리 상수로 고쳤다(Task 3 Step 1 — 고치지 않았으면 베이크 뒤에 실패했다).
- **기본 화면 금지어 어림(씬 글만 — `tools/page_banned.py`, 실빌드 글 쏟기가 아니다)**: 끝 상태 씬의 서버 연결·일반·잠금·업데이트 페이지(켜진 글과 그 영어) 금지어 0 — 남는 것은 그래픽카드 카드(고급 — 영어 머리도 이제 'Server graphics cards')와 정보 탭 라이브러리 줄 'ONNX'(런타임이 접고 `UiTextRole.Detail` 표지를 단다)뿐. 런타임 글(안내 줄·업데이트 안내·정보 탭 글·도움말 요약본)은 정적 게이트(번역 표·요약본)가 금지어 0을 본다.
- **개인정보**: 계획 글에 실제 주소·이 PC의 사설 주소·장치 이름이 없다(예시 주소는 `192.0.2.x`); 개발자 표기는 스펙의 글, '문의' 메일 주소는 저장소가 이미 공개한 것과 같은 하나(정보 탭 코드의 링크 주소 — 화면 글로는 보이지 않는다).
- **무거운 확인**: 2026-10-22, 이 PC에서 계획의 명령을 그대로 돌렸다 — 계획을 Step 단위로 적용한 작업 트리(HEAD `98589b0b`의 `git archive` + 실제 클라이언트의 추적 밖 파일 1,048개를 읽기만 해 더한 것)를 '실제 저장소' 자리에, Unity는 스크래치 사본(`%TEMP%\omac6`)·빌드 폴더(`%TEMP%\omac6b`)에서, 무거운 실행은 한 번에 하나(`ProcessorAffinity 0xF`·`BelowNormal`, 자기 PID로만 기다림). ① Task 0 — EditMode 기준선 `total=3540 passed=3537 failed=1 skipped=2`(Ort 하나), 스크립트 `277 passed, 3 skipped`·번역 표 `OK`(1001·1702)·게이트 129/124/5·관리 패널 `209 passed`·게이트 파일 `w/crlf`; 시작 상태 빌드 성공(`force-d3d11-bitblt-model=` 있음); '전' 여덟 실행 통과(b_ko·b_en `shown 9개`, ba_ko 12, jb_ko·jb_en·jf_ko 2, jv_ko·jv_en 4 — `jv_…` 창 높이 1400). 처음엔 `jf_ko`·`jv_…`에 글 쏟기 인자가 없어 시작 화면 shown 줄이 찍히지 않고 1·3개에서 멈췄다 → 세 실행(Step 9·23)에 `-uitextdump`를 더하고 Step 7에 그 까닭을 적었다. 0a 컴파일 `33/33`·옛 자리 찾기 없음·`sync +0 −0`; 0b 빨강(CS0117 둘·CS1501)·초록 `9/9`; Task 0 끝 EditMode `3542`(Ort 하나)·스크립트·게이트·관리 패널 같은 수·빌드 성공; '후' 다섯 실행 통과 — 그림: 자비스 탭 맨 위 머리가 한 번(내용이 약 40px 위로), 파일 색인 하위 칸 글이 회색(흰 글 → 회색; 스위치 색은 그대로 — 마스터를 끈 '한 번 더 묻기' 세부를 따로 띄워 같은 모습임을 보고 Step 23 글을 맞췄다). ② Task 1·2 — 빨강(계획의 오류 이름 그대로; Task 2의 `CS1061 'UpdateTabView'…'Detail'`을 Expected에 더했다)·초록 `73/73`·`153/153`. ③ Task 3 — 빨강, 베이크 전 `total=69 passed=65 failed=4`(`MainScene_HasNoOldSoundMicTexts`도 굽기 전에는 실패한다 — 이 Task가 그 기대를 0개로 바꿨다; Expected를 넷으로 고쳤다), 실제 베이크 `SelfCheck 통과 — … 글 칸 너비 1곳 …`·바뀐 파일은 씬 하나·`1 file changed, 108 insertions(+), 78 deletions(-)`·다시 구워도 같음(멱등)·베이크 뒤 `69/69`, 스크립트·관리 패널 같은 수. ④ Task 4·5·6 — `41/41`·`87/87`·`37/37`, 옛 글·`?? AddComponent` 찾기 없음; 배너 생성기 `OK`, PNG 둘 `(1280, 400) RGB`, 바뀐 파일은 SVG 둘·PNG 둘뿐(그림을 열어 보았다 — 글 잘림·네모 글자 없음). ⑤ Task 7 — EditMode `total=3572 passed=3569 failed=1 skipped=2`(B+32, Ort 하나)·스크립트·번역 표·게이트 58/51/7·관리 패널 209·빌드 성공(비트블트 줄), 실빌드 여섯(s_ko·s_en·a_ko·a_en `shown 13개`, ga_ko·ga_en 4) 모두 통과 — 기본 보기 여섯 탭 금지어 0건('전' 한국어 4·영어 3), 고급의 금지어는 개발자 도구 앱 기록 본문뿐(157·154 — '전' 고급의 서버 연결·일반·정보 9건은 0), 투명 창 검사 모든 실행 `+0.000`(띄우기 전 0.000 → 메인 화면 0.000). ⑥ 그림(Task 8 Step 1)에서 찾아 계획을 고친 것: 일반 탭 '마이크·리얼톡을 지난번 상태로 켜기'가 옛 라벨 칸(290px)에서 '…켜' / '기'로 갈라졌다 → Task 3에 글 칸 너비 표(`LabelWidths`)·베이커 단계를 더하고 Task 3부터 다시 돌려 한국어·영어 모두 한 줄임을 보았다; 기본 크기 창의 일반 탭 고급 그림에는 리얼톡 세부 위 '고급' 소제목·'내 감정' 카드가 들어가지 않아 Task 7에 키운 창 실행 둘(`ga_…`)을 더했다. 이 계획이 손댄 모든 탭(서버 연결·일반·잠금·업데이트·도움말·정보·개발자 도구·자비스)의 맨 위 그림(한국어·영어)에서 같은 머리가 잇달아 두 번 나오는 곳은 없다. ⑦ 정리 — 확인용 `settings.json`·레지스트리 `…\OpenMascotAI C4cd Check`·LocalLow의 같은 이름 폴더를 지웠고(사용자 앱의 키·폴더는 있는지만 보았다 — 그대로 있다), 스크래치 포트가 비어 있다.
- **다시 돌려 보는 도구**(검토용, 저장소 밖): 스크래치 `c4cdplan/` — `start/`(`git archive 98589b0b` + 게이트 파일 CRLF)·`stage/tN/`(Task별 고친 파일 원본 — Task 0은 `t0a`·`t0b`)·`new/`·`fills/`·`tmpl/`(계획 조각)·`tasks.json`·`guids.txt`·`numbers.json`·`build.py`(→ `plan.md`)·`replay.py`(→ `trial/`·`snap/tN/`)·`tools/quick.py`·`tools/bake_sim_c4cd.py`·`tools/scene_texts.py`·`tools/page_banned.py`·`tools/final_cmp.py`·`tools/carry_check.py`·`tools/xref.py`·`tools/guid_check.py`·`tools/cs_balance.py`·`tools/nunit_count.py`·`tools/derive_tools.py`(C4b 도구 → C4cd 도구)·`tools/plan/`(계획 글의 도우미 `c4cdunity.ps1`·`c4cdrun.py`·`c4cdcheck.py`). 무거운 확인: `vbase/`(시작 상태 + 추적 밖 클라이언트 파일)·`vreplay.py`(`--work`·`--stop-line`·`--real-bake`)·`vhelp.ps1`·`h_*.ps1`(Task별 Unity·실빌드 차례)·`tools/mk_heavy_multi.py`(계획의 실빌드 블록 → 스크립트)·`tools/cs_errors.py`(빨강 오류 묶기)·`tools/side_by_side.py`('전'·'후' 견줌 그림)·`realbake/`(실제로 구운 씬)·`realbanner/`(다시 그린 배너), 결과 `c4cdout/`(before·t0·t0x·after·compare).
