# 캐릭터 앱 사용자 중심 UI C4a — 탭별 기본 화면: 캐릭터·그래픽(분류 확정·문구·3D 보기 카드·서버 안내 줄·'직접 설정' 안내) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 캐릭터 앱(`OpenMascotAI_Client`) 덩어리 2의 네 번째 단계 첫 조각(스펙 §11의 4 — C4a): 설정 창 **캐릭터·그래픽 탭의 기본 화면**을 스펙 §3-1·§3-2대로 확정하고 문구를 고친다. 캐릭터 탭 — 맨 위 안내 줄 "이름·성격·목소리는 서버에서 정해요." + [관리 패널 열기](서버가 이 컴퓨터일 때 — C3의 찾기 서비스) / 다른 PC면 "서버 PC({주소})의 관리 패널에서 바꿀 수 있어요.", [가져오기] → [캐릭터 가져오기], [매핑 편집] → [표정·모션 설정](가져오기·삭제 줄로 옮김), [폴더 열기] → [캐릭터 폴더 열기](줄째 고급), 3D 행(조명·각도)을 캐릭터 카드에서 떼어 새 카드 '3D 캐릭터 보기'로([초기화] → [처음으로]), 크기 칸 값은 실제 배율("100%" — 지금은 슬라이더 자리 "25%"), 말풍선(끔/알림만/모두)·입력창(항상/캐릭터 가까이 가면/숨김 (목소리로만))·글자 크기·반응(마우스 따라보기)·대기 모션 간격(간격 무작위·가장 길게·가장 짧게·간격)·그림 품질(원본/메모리 절약(BC3)/줄이기(4096)/더 줄이기(2048)) 이름과 선택지, 감정 이미지 안내·'생각 중', [삭제](빨강)/[처음 상태로 되돌리기] 확인 글, 실패 알림(제목 = 하려던 일, 본문 = 무슨 일인지 + 할 일, 원문은 '▸ 자세히'), 가져오기 오류·감정 이미지 결과 해요체, 비어 있는 상태 줄은 숨김. 그래픽 탭 — 머리(화면 품질·프레임·계단 현상 줄이기(안티앨리어싱)·세부)·칸 이름(캐릭터를 띄울 모니터·전체 품질·수직 동기화(VSync)·최대 프레임·방식·비스듬한 면 선명하게(이방성 필터링)·그림 해상도·렌더링 방식(개발용))·선택지(최저~최고·직접 설정, 끔/켬/절반, 끔·FXAA…, 끔/일부만/켬), 최대 프레임 값 "60fps", '직접 설정' 안내 두 줄(기본 보기 + 직접 설정 → "세부 값은 고급 설정에서 바꿀 수 있어요" [보기] / 고급 보기 + 직접 설정 아님 → "세부 값은 화면 품질이 '직접 설정'일 때만 바꿀 수 있어요(최대 프레임 빼고)" [직접 설정으로 바꾸기]), 숨김이 된 다이나믹 해상도 줄의 옛 안내 지우기. 그리고 대화 기록 창의 기본 캐릭터 이름 폴백을 번역한다(스펙 §5-5 — 영어 "Lucia Valentine"). 끝 기준: 두 탭의 기본 화면(고급 끔) 글 쏟기에서 한국어·영어 금지어 0건(스펙 §11의 4). 그 앞에 **Task 0**에서 C3 코드 검토의 후속(배경 찾기 중에 버려지던 [관리 패널 열기]·늦은 결과·낡은 /health 결과·켜는 중 화면의 [서버 없이 시작]·찾지 않았는데 '꺼져 있어요'라던 원인 줄·'꺼져 있음' 줄·0값 결과·주소·포트·'아무 주소'·'문제' 카드 이름 문구·잠긴 채 넘겨받기·`?? AddComponent`·계약 대조)을 따로 커밋하고 확인한다 — C4a의 캐릭터 탭 안내 줄은 고친 찾기·열기 서비스의 세 번째 쓰는 곳이다.

**Architecture:** Task 0은 C3 검토 후속 — 시한부 잠금 `Intro/Model/TimedLease`(순수)로 찾기·열기 서비스(`Server/ControlPanelFinder`)의 열기 표시 `Opening`을 배경 찾기 차례 `Busy`와 나누고, 원인 판정(`Intro/Model/ServerCause`)에 '아직 모름'(`LocalUnchecked`)·다시 보기 판정, 결과(`HealthProbe`)를 0값 안전하게, 시작 화면 흐름(`Intro/IntroFlowController`)·메인 화면 원인(`Server/ServerClient.Cause`)·서버 연결 탭(`GUI/SettingsUi/ServerStatusExtras`)·넘겨받기(`UiRuntimeBootstrap.Handoff`)를 고치며 관리 패널 계약 대조(`scripts/ui/test_client_panel_contract.py`)를 넓힌다. C4a의 판정·문구는 순수 어셈블리(EditMode): `Layout/ScaleMath.PercentLabel`(실제 배율 %), `Settings/GraphicsRules.FpsLabel`, `Settings/SettingsViewRules.CustomDetailsHintVisible`·`CustomOnlyNoteVisible`, `Intro/Model/ServerCauseModel.CharacterTabHint`·`CharacterTabRemoteHint`(C3 문구 표에 더함), 새 `Layout/ChatSpeakerName`, `Characters/Ui/CharacterUiModel`의 카드 문구(삭제 버튼·확인 줄·실패 제목·본문·자세히·부팅 알림·파일 고르기 창 — 확장자 목록은 번역 밖), `Characters/CharacterLibrary.WrongFileTypeMessage`와 가져오기 이유 해요체. 씬은 손으로 고치지 않는다 — 글자 표 `Settings/SettingsLayoutSpec`(씬 글자 30곳·카드 머리 7·드롭다운 선택지 8행·행 안 버튼 옮기기 `ButtonMoves`·3D 보기 카드 `CharacterViewCardId`)과 분류 표 `Settings/SettingLevels`를 고치고, `Editor/SettingsLayoutBaker`에 두 단계(3D 보기 카드 만들기 — 서버 재부팅 카드와 같은 복제, 행 안 버튼 옮기기)를 더해 스크래치 사본에서 `SettingsLayoutBaker.Bake → SettingTabOrderBaker.Bake`로 굽고 씬 하나만 옮긴다(옛 행 베이커는 돌리지 않는다). 런타임(Assembly-CSharp): `GUI/CharacterUi/CharacterCardController`(3D 보기 카드·옮긴 버튼·상태 줄·실패 알림), `CharacterAlert`('▸ 자세히' — C2의 `DetailToggle`), 새 `GUI/SettingsUi/CharacterServerHint`(C3의 `ControlPanelFinder`·`ServerCauseModel`·`ServerStatusExtras.CloneRow` 재사용 — 자비스 탭 RowTemplate 복제, 페이지 맨 위 런타임 줄), 새 `GUI/SettingsUi/GraphicsCustomNotes`(화면 품질 카드 안 런타임 줄 둘), `GUI/SideBarManager`(값 글), `GUI/Log/LogController.Rows`(이름), `UiRuntimeBootstrap*`(설치·검사 인자 `-characteralert`·다이나믹 해상도 안내 지움). 실빌드 확인은 확인용 빌드(제품 이름 `OpenMascotAI C4a Check`)·스크래치 포트 47545·`-panelports 47990-47993`(사용자의 서버·관리 패널을 건드리지 않는다)·`-uitextdump`로 두 탭의 기본·고급 × 한국어·영어 글을 모아 금지어를 센다. 스펙: `docs/superpowers/specs/2026-10-16-character-app-ui-design.md` §2-5·§3-1·§3-2·§4·§5·§10·§11 C4·§14, 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §3·§5.

**Tech Stack:** Unity 6000.3.5f2(C# — 순수 asmdef `OpenMascotAI.Layout`·`OpenMascotAI.Settings`·`OpenMascotAI.Intro`·`OpenMascotAI.Characters` + Assembly-CSharp의 GUI·에디터 베이커, IL2CPP Win64), NUnit EditMode, Python 3.13(conda `ProjectLucia` — `scripts/i18n` 번역 도구, `scripts/ui` 정적 게이트, 확인 도구 `c4arun.py`·`c4acheck.py`·가짜 서버 `c4afake.py`), PIL(캡처).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. **C3 계획(`docs/superpowers/plans/2026-10-16-character-app-c3-start-screen.md`)을 끝까지 구현한 커밋(HEAD `121667a9` — C3 Task 7) 또는 그 뒤의 커밋에서 시작한다**(계획을 마칠 때의 HEAD `f02c27f8`는 그 뒤 관리 패널·설명서 커밋 여섯 — 클라이언트·`scripts/ui`·`scripts/i18n`은 그대로 — 이고 거기서도 '바꾸기 전'이 모두 맞았다) — C3 코드 검토가 남긴 후속(I1·M1~M11)은 이 계획의 Task 0이 고친다. 확인: `Test-Path OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs, OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ControlPanelFinder.cs, OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs`가 모두 `True`이고 `Test-Path OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/TimedLease.cs`가 `False`(Task 0을 아직 하지 않았다 — `True`면 누가 이미 고친 것이니 멈추고 보고한다). 시작 전에 `git status --short`에 이 문서(아직 커밋하지 않았다면 `?? docs/superpowers/plans/2026-10-16-character-app-c4a-character-graphics.md`)와 추적하지 않는 `result.json`(있다면) 말고는 없어야 한다(다른 일의 미커밋 변경이 이 계획의 커밋에 섞이지 않게 — 관리 패널 쪽 일이 `OpenMascotAI_Server/`·`scripts/ui`를 고치는 중이면 그 커밋이 끝날 때까지 기다린다). 이 계획이 고치는 `scripts/` 파일은 `scripts/ui/client_copy_gate.json`(도구 `--prune`과 Task 0·3의 예외 셋)과 `scripts/ui/test_client_panel_contract.py`(Task 0d — 대조 둘을 더한다)뿐이다 — 정적 게이트·번역 도구의 코드는 고치지 않는다.
- 이 계획의 모든 '바꾸기 전' 글은 C3 구현 커밋 `121667a9`의 `git archive`에 Task 0부터 차례로 적용하며 그 시점에 파일 안에서 줄 단위로도 글 조각으로도 정확히 한 번 나오는 것을 스크립트로 확인했다(아래 계획 검증 기록). **그 뒤 다른 일이 같은 파일을 고쳤으면 '바꾸기 전'이 맞지 않을 수 있다 — 실행 전에 각 Task의 '바꾸기 전'을 실제 글에서 한 번 더 확인하고, 맞지 않으면 짐작해 고치지 말고 그 자리의 실제 글을 보고 '바꾸기 전'만 실제 글로 맞춘다(바꾼 뒤의 뜻은 그대로) — 판단이 서지 않으면 멈추고 보고한다.** 같은 파일의 편집은 적힌 순서대로(위에서 아래로) 한다 — 뒤 편집의 '바꾸기 전'은 앞 편집이 끝난 글 기준이다. 새 파일은 처음부터 끝까지 블록 그대로 쓴다(고친 파일을 통째로 다시 쓰지 않는다).
- 표기: "편집 `경로`" = Edit 도구로 '바꾸기 전'을 '바꾼 뒤'로(여러 줄이면 묶음 전체가 한 번에 맞아야 한다), "새 파일 `경로`" = Write 도구로 그 내용 그대로, "채움 `이름`" = 저장소 밖(스크래치 폴더)에 그 이름으로 Write한 뒤 번역 도구 `fill client`에 넘긴다.
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY` — PowerShell `$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"`) — 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`. **번역 도구(`scripts/i18n/i18n_scan.py`)·정적 게이트(`scripts/ui/check_client_copy.py`)는 환경 변수 `PYTHONIOENCODING=utf-8`을 주고 돌린다**(이 PC의 cp949 콘솔에서 '−' 출력 때 멈춘다 — PowerShell `$env:PYTHONIOENCODING = "utf-8"`를 한 번 해 둔다). 관리 패널 테스트는 `OpenMascotAI_Server` 폴더에서 돈다(그 폴더의 `pytest.ini`).
- **번역 표(`OpenMascotAI_Client/Assets/Resources/Localization/en.json`)는 도구로만 바꾼다**(손 편집 금지). 글이 코드·씬에서 바뀌는 Task(0b·0c·1~5)마다 `sync`를 한 번 돈다(남은 옛 항목을 지우고 새 키를 빈 영어로 넣는다) — 그다음 `fill client`로 영어를 채운다. 확인은 `$PY scripts/i18n/i18n_scan.py missing client`가 `[]`, `report`가 `OK`. 채움 파일은 `{"한국어 원문": "영어"}` 모양, 한국어·기호를 글자 그대로(이스케이프 없이) 쓴다. 관리 패널 번역 표(`OpenMascotAI_Server/Ui/web/i18n/en.json`)는 이 계획이 바꾸지 않는다(`missing web`이 늘 `[]`).
- 파일은 Edit·Write 도구로 고친다. **셸 heredoc으로 코드를 쓰지 않는다**(이 환경의 셸은 역슬래시를 바꿔 쓴다). 이 환경의 Write/Edit는 역슬래시-u 이스케이프(`\` 뒤 `u`와 16진 넷)를 풀어 저장한 사고가 있었다 — 이 계획의 코드 블록에는 그 꼴이 없다. C#의 `\n`·`\"`·`\\`·정규식 `\s`는 그대로 쓴다.
- 클라이언트 규칙(`OpenMascotAI_Client/CLAUDE.md`): 네임스페이스 = 폴더, 순수 로직은 asmdef에 두고 EditMode 테스트, MonoBehaviour·런타임 UI는 Assembly-CSharp(런타임 생성 — 안내 줄은 씬에 굽지 않는다). 화면에 보이는 새 한국어는 `Loc.T`/`Loc.F`, 상수로 두는 문구는 선언 줄에 `// loc-key`, 화면에 안 보이는 한국어(로그·오브젝트 이름·비교용 옛 글)는 `Debug.Log*` 안이거나 `// loc-ignore`. `Assets/Tests`는 번역 검사 밖이다. **IL2CPP**: 브라우저는 `GUI/Widgets/ExternalLinks.OpenUrl`(→ `Application.OpenURL`), 창 앞으로는 C3의 `Server/ControlPanelFinder`(→ `Win32.Focus`)만 — `Process.Start`(UseShellExecute)·새 P/Invoke·런타임 리플렉션을 쓰지 않는다.
- **새 `.cs`에는 `.meta`를 계획에 적힌 GUID로 함께 만든다**(Write 도구, 아래 블록 그대로 — 스크립트 `.meta`는 Unity 6 꼴 두 줄, 끝 줄바꿈 없음). Unity 검사는 스크래치 사본에서 돌리므로 Unity가 만든 `.meta`는 실제 저장소로 오지 않는다. 커밋의 `git add`에 `.meta`를 함께 넣는다.
- **씬(`Assets/Scenes/MainScene.unity`)은 베이커로만 바꾼다**(Task 3 한 번): 글자 표를 고친 뒤 스크래치 사본에서 `SettingsLayoutBaker.Bake` → `SettingTabOrderBaker.Bake`(그 베이커의 머리 주석이 정한 순서)를 돌리고, 바뀐 파일이 씬 하나인지 해시로 본 뒤 그 씬만 실제 저장소로 옮기고, 한 번 더 구워 같은지(멱등) 본다. **옛 행·탭 베이커(`CharacterUiBaker`·`SettingsSaveUiBaker` 등 — 머리 주석에 '재실행 금지')는 돌리지 않는다.** 글자 표는 글(`m_text`·선택지)만 바꾸고 글자 크기는 건드리지 않는다(씬 `PrefabInstance`의 글자 크기 덮어쓰기가 프리팹을 이긴다 — 2026-08-31 교훈). **투명 창: 보이고 숨기는 것은 `SetActive`만**(알파 0 프레임 금지 — 안내 줄·상태 줄·3D 보기 카드·'▸ 자세히' 모두). 말풍선 대사(`Live2D/ActionManager.cs`), 말풍선·입력창 머리 기준 배치, 대화 중 모션 쉬기는 손대지 않는다.
- **Unity는 실제 프로젝트가 아니라 스크래치 사본에서만 돌린다**(에디터가 실제 프로젝트를 열고 있어도 되게, 실제 `Library`를 건드리지 않게). Task 0이 사본(`%TEMP%\omac4` 정션)·빌드 폴더(`%TEMP%\omac4b` 정션)·도우미 스크립트를 만든다. 무거운 실행(Unity·빌드·실빌드)은 **한 번에 하나**, CPU를 제한한다(`ProcessorAffinity = 0xFFF`, `PriorityClass = BelowNormal` — 이 PC는 병렬 부하에서 멈춘 이력이 있다). 다른 무거운 작업(다른 에이전트의 빌드·테스트·브라우저 확인)이 돌고 있으면 기다린다.
- **사용자의 실제 서버·관리 패널·데이터는 건드리지 않는다.** 실빌드 확인은 확인용 빌드(제품 이름 `OpenMascotAI C4a Check` — PlayerPrefs·LocalLow를 사용자 앱과 따로 쓴다)의 `settings.json`에 스크래치 포트 47545를 쓰고(Task 0 끝의 C3 검토 후속 확인은 그 포트와 47990~47993에 가짜 서버·가짜 관리 패널 `c4afake.py`를 띄운다 — 127.0.0.1에서만 듣고 3545·3546·3990~4009는 받지 않는다), 관리 패널은 검사 인자 `-panelports 47990-47993`로 아무도 듣지 않는 스크래치 포트만 보게 한다(C3의 시작 화면이 서버를 못 찾으면 관리 패널을 찾는다). 무인 확인은 [관리 패널 열기]를 누르지 않는다(창 제목 찾기가 사용자의 관리 패널 창을 앞으로 가져올 수 있다 — 사용자 실측 점검표로). 사용자의 캐릭터 앱이 켜져 있으면 확인용 빌드가 단일 인스턴스 가드로 끝나므로 멈추고 사용자에게 잠시 꺼 달라고 보고한다(대신 끄지 않는다).
- Expected의 EditMode 수는 Task 0에서 잰 기준선(`B` — C3 끝 상태, C3 계획 검증 기록에서 3479)에 더한 값이다 — 이 계획이 더하는 EditMode 테스트는 38개(Task 0 +11 — 0a +3·0b +8, Task 1 +15, Task 2 +4, Task 3 +8, Task 4·5 0). 기존 실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`(서드파티)는 기준선에 들어 있다. `scripts/i18n`·`scripts/ui` 테스트 수는 Task 0 Step 5에서 잰 수(`P passed, S skipped`)에 더한다: Task 0d부터 `P+2`(건너뜀 `S`는 그대로). 정적 게이트 기준치 206(C3 끝) → 206 + 예외 1(Task 0 — 관리 패널 머리글) → 206(Task 1) → 189(Task 2) → 185 + 예외 3(Task 3 — 고급 칸 VSync 둘) → 172(Task 4) → 171(Task 5). 관리 패널 `tests/manager/test_web_ui_static.py`는 Task 0에서 잰 수 그대로(이 계획은 관리 패널을 고치지 않는다).
- 추적하지 않는 `result.json`(저장소 루트 — 있다면)과 다른 일의 파일은 건드리지 않는다. `git add`는 각 Task에 적은 파일만. 푸시하지 않는다.
- 커밋 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.
- **개인정보**: 이 계획과 커밋에는 실제 주소·장치 이름·이 PC의 사설 주소를 쓰지 않는다(예시 주소는 문서용 `192.0.2.x`). 캡처·글 쏟기·로그 파일은 스크래치에만 둔다 — 화면에 사용자의 다른 창·주소가 찍힐 수 있어 커밋하지 않고 보고에도 옮기지 않는다.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `Intro/Model/TimedLease.cs` (새) | 시한부 잠금(순수 — Task 0a) |
| `Server/ControlPanelFinder.cs` | 열기 표시 `Opening`과 찾기 차례 `Busy` 나누기, 같은 찾기 결과 로그 한 번(Task 0a) |
| `Intro/IntroFlowController.cs` | [관리 패널 열기]는 `Opening`·누른 화면만(Task 0a), 낡은 선행 /health·L5 나 다시 보기·켜는 중 화면의 자식 코루틴·다른 PC 본문(Task 0c) |
| `Intro/Model/ServerCause.cs`·`PanelScreens.cs`·`IntroFlowModel.cs` | '아직 모름'·다시 보기 판정·문구(Task 0b), 0값 결과·'아무 주소'·결과 나이(Task 0b), 캐릭터 탭 안내 줄 글(Task 1) |
| `Server/ServerClient.Cause.cs`·`GUI/SettingsUi/ServerStatusExtras.cs`·`HiddenValuesNotice.cs`·`GUI/Bootstrap/UiRuntimeBootstrap.Handoff.cs`·`Intro/Model/ServerWarmupWait.cs` | 메인 화면 원인 줄·'꺼져 있음' 줄·`TryGetComponent`·잠긴 채 넘겨받기·주석(Task 0c), 서버 연결 탭 버튼(Task 0a), 줄 복제 도우미 공개(Task 4) |
| `scripts/ui/test_client_panel_contract.py` | 관리 패널 계약 대조 — 스냅샷 칸·램프 낱말(Task 0d) |
| `Layout/ScaleMath.cs` | 크기 칸 값 글 `PercentLabel`(실제 배율 % — 원본 "100%", Task 1) |
| `Settings/GraphicsRules.cs` | 최대 프레임 값 글 `FpsLabel`("60fps", Task 1) |
| `Settings/SettingsViewRules.cs` | 그래픽 탭 '직접 설정' 안내 두 줄의 보임 `CustomDetailsHintVisible`·`CustomOnlyNoteVisible`(Task 1) |
| `Layout/ChatSpeakerName.cs` (새) | 대화 기록 창 어시스턴트 이름 — 기본 캐릭터 이름만 번역(스펙 §5-5, Task 1) |
| `Characters/Ui/CharacterUiModel.cs` | 캐릭터 카드 문구 — 삭제 버튼·확인 줄·실패 알림(제목·본문·자세히)·부팅 알림·파일 고르기 창(Task 2), 그림 품질 표시 순서(Task 3) |
| `Characters/CharacterLibrary.cs`·`CharacterHost.cs`·`CharacterLoader.cs`·`Vrm/VrmCharacterLoader.cs`·`CharacterEmotionImageStore.cs`·`EmotionImageSlots.cs` | 가져오기·불러오기 이유와 감정 칸 해요체, '생각 중', 파일 종류 이유 `WrongFileTypeMessage`(Task 2) |
| `Settings/SettingsLayoutSpec.cs` | 캐릭터·그래픽 탭 글자 표 — 씬 글자 30곳·카드 머리 7·드롭다운 선택지 8행·`ButtonMoves`·`CharacterViewCardId`(Task 3) |
| `Settings/SettingLevels.cs` | 캐릭터 카드 분류([캐릭터 폴더 열기] 줄 = 고급, 3D 보기 카드 행 = 기본, Task 3) |
| `Editor/SettingsLayoutBaker.cs` | 3D 보기 카드 만들기·행 안 버튼 옮기기·드롭다운 보이는 글 저장·SelfCheck(Task 3) |
| `Assets/Scenes/MainScene.unity` | 위 베이커가 굽는다(손 편집 없음, Task 3) |
| `GUI/CharacterUi/CharacterCardController.cs` | 3D 보기 카드·옮긴 버튼 찾기(Task 3), 상태 줄 숨김·실패 알림·확인 글·삭제 빨강(Task 4) |
| `GUI/CharacterUi/CharacterAlert.cs` | 실패 알림의 '▸ 자세히'(Task 4) |
| `GUI/SettingsUi/CharacterServerHint.cs` (새) | 캐릭터 탭 맨 위 안내 줄 + [관리 패널 열기]·꺼져 있음 줄(Task 4) |
| `GUI/SideBarManager.cs` | 크기 칸 값(Task 4)·최대 프레임 값(Task 5) |
| `GUI/Bootstrap/UiRuntimeBootstrap.cs`·`.Core.cs`·`.DebugArgs.cs`·`.Tabs.cs` | 안내 줄 설치·부팅 알림 글·검사 인자 `-characteralert`(Task 4), '직접 설정' 안내 설치·다이나믹 해상도 안내 지움(Task 5) |
| `GUI/CharacterUi/EmotionImageCardController.cs`·`GUI/Log/LogController.Rows.cs` | 감정 이미지 결과 해요체, 대화 기록 창 이름(Task 4) |
| `GUI/SettingsUi/GraphicsCustomNotes.cs` (새) | 그래픽 탭 화면 품질 카드의 '직접 설정' 안내 두 줄(Task 5) |
| `Assets/Tests/EditMode/…` | 새 `Intro/TimedLeaseTests`, 고친 `ServerCauseTests`·`IntroFlowModelTests`·`PureUiTextDumpTests`(Task 0), 새 `Layout/ChatSpeakerNameTests`, 고친 `ScaleMathTests`·`GraphicsRulesTests`·`SettingsViewRulesTests`·`ServerCauseTests`·`PureUiTextDumpTests`(Task 1), `CharacterUiModelTests`·`EmotionImageSlotsTests`·`CharacterEmotionImageStoreTests`(Task 2), `SettingsLayoutSpecTests`·`SettingLevelsTests`·`CharacterUiModelTests`(Task 3) |
| `Assets/Resources/Localization/en.json` | 도구가 고친다(Task 0b·1~5) |
| `scripts/ui/client_copy_gate.json` | 기준치 206 → 189 → 185 → 172 → 171(`--prune`), 예외 3(Task 0 — 관리 패널 머리글 '문제가 생겼습니다', Task 3 — 고급 칸 '수직 동기화(VSync)' 둘) |

(경로의 `Layout/…`·`Settings/…`·`Intro/…`·`Server/…`·`Characters/…`·`Editor/…`·`GUI/…`는 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/…` 아래. 새 `.cs`마다 `.meta`가 함께 있다.)

---

### Task 0: 준비(스크래치 Unity 사본·도우미·기준선)와 C3 검토 후속(커밋 넷 — 이 Task만 따로 커밋하고 확인할 수 있다), '전' 세트

C3 코드 검토가 남긴 것을 C4a의 다른 일보다 먼저 고친다. 0a(관리 패널 열기를 배경 찾기가 막던 것 — I1, 늦은 결과가 다음 화면에 앉던 것 — M4, 같은 찾기 결과 로그가 쌓이던 것 — M9) → 0b(원인 판정·문구의 순수 쪽 — 찾지 않은 이 컴퓨터를 '꺼짐'이라 단정하던 것 — M2, 0값 결과의 '▸ 자세히' — M6, 주소·포트·'아무 주소'·다른 PC의 준비 대기·'문제' 카드 이름 — M8, 다시 볼지 정하는 순수 판정 — M1) → 0c(흐름과 연결 — 낡은 /health 결과 — M1, 켜는 중 화면의 [서버 없이 시작] — M3, 메인 화면의 원인 줄 — M2, 서버 연결 탭의 '꺼져 있음' 줄 — M5, 잠긴 채 넘겨받기 — M10, `?? AddComponent` — M11, 주석 하나) → 0d(관리 패널 계약 대조를 스냅샷 칸·램프 낱말까지 — M7) 순으로 하나씩 커밋하고, 끝(Task 0 끝 확인)에 EditMode 전체·게이트·Win64 빌드·실빌드로 이 Task만 확인한다 — 여기서 멈춰 검토를 받아도 된다. 같은 빌드로 C4a가 바꾸기 전의 캐릭터·그래픽 탭 '전' 세트(글 쏟기·캡처)도 남긴다(C3 검토 후속은 두 탭을 바꾸지 않는다 — Task 7에서 '후'와 나란히 본다). 검토 항목마다 C3 구현 커밋(`121667a9`)에서 그대로인지 먼저 보았다(계획 검증 기록).

Unity 검사는 실제 프로젝트가 아니라 스크래치 사본에서 돌린다(작업 환경). 사본은 한 번 만들고, 검사 때마다 실제 저장소의 `Assets`·`Packages`·`ProjectSettings`를 사본에 맞춘 뒤(`/MIR` — 바뀐 파일만 복사) Unity를 배치로 한 번 돌린다. 스크래치패드 경로가 길어 Unity·IL2CPP가 260자를 넘을 수 있으므로 `%TEMP%\omac4`(사본)·`%TEMP%\omac4b`(빌드) 정션으로 짧게 부른다. C3의 사본(`omac3`)은 그 세션의 스크래치에 있어 쓰지 않는다 — 첫 복사가 실제 `Library`까지 가져오므로 다시 만드는 데 1분이 안 걸린다.

**Files:** Step 1~5는 저장소 변경 없음(스크래치만). 0a·0b·0c·0d의 파일은 각 커밋 Step에 적었다.

- [ ] **Step 1: 스크래치 폴더와 정션**

`<스크래치>`는 이 세션의 스크래치패드 폴더다(시스템 안내의 Scratchpad directory). PowerShell:

```powershell
$S = "<스크래치>\c4aunity"; $SB = "<스크래치>\c4abuild"
New-Item -ItemType Directory -Force $S, $SB | Out-Null
if (-not (Test-Path "$env:TEMP\omac4")) { cmd /c mklink /J "$env:TEMP\omac4" "$S" }
if (-not (Test-Path "$env:TEMP\omac4b")) { cmd /c mklink /J "$env:TEMP\omac4b" "$SB" }
Get-Item "$env:TEMP\omac4", "$env:TEMP\omac4b" | Select-Object FullName, LinkType, Target
```

Expected: 둘 다 `LinkType`이 `Junction`이고 `Target`이 `<스크래치>\c4aunity`·`<스크래치>\c4abuild`. (이미 다른 곳을 가리키면 `cmd /c rmdir "%TEMP%\omac4"`로 정션만 지우고 다시 만든다.)

- [ ] **Step 2: 도우미 스크립트**

`<스크래치>\c4aunity\c4aunity.ps1`을 아래 내용으로 만든다(Write 도구 — 저장소 밖이라 커밋하지 않는다). C3 도우미와 같은 꼴(사본 맞추기·Unity 한 번·결과 XML·컴파일 오류·베이크 로그·바뀐 파일 보기·베이크한 파일 하나 옮기기·멱등 보기)에 씬 경로 `$Scene`을 두었다. 제품 이름은 사본에서만 `OpenMascotAI C4a Check`.

```powershell
# c4aunity.ps1 — 캐릭터 앱 C4a 계획의 Unity 검사 도우미(스크래치 전용). 쓰는 법: . "<스크래치>\c4aunity\c4aunity.ps1"
# 실제 저장소의 클라이언트를 스크래치 사본에 맞추고(Sync-Scratch), Unity를 배치로 한 번 돌리며(Invoke-ScratchUnity — CPU 제한), 결과 XML을 읽는다(Read-TestRun).
# 씬 베이크(Task 3 — SettingsLayoutBaker.Bake → SettingTabOrderBaker.Bake)는 사본에서 돌리고, 바뀐 파일을 보고(Show-BakeChanges) 씬 하나만 실제 저장소로 옮긴다(Copy-BakedFile).
$Repo   = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$Live   = "$Repo\OpenMascotAI_Client"
# %TEMP%는 8.3 짧은 이름(사용자 이름이 길면 "…~1" 꼴)일 수 있다 — Unity에 짧은 이름 경로를 주면 에디터의 Resources.Load가 null을 돌려
# GraphicsPresetDesignTests 등 9개가 실패한다(2026-10-16 확인). 그래서 긴 이름으로 바꾼 정션 경로를 Unity에 준다.
$Tmp    = (Get-Item $env:TEMP).FullName
$Proj   = "$Tmp\omac4\OpenMascotAI_Client"     # 정션 경로(긴 이름) — Unity에는 늘 이 경로를 준다
$Unity  = "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe"
$Scene  = "Assets\Scenes\MainScene.unity"

function Sync-Scratch {
  foreach ($d in "Assets", "Packages", "ProjectSettings") {
    robocopy "$Live\$d" "$Proj\$d" /MIR /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy 실패($d): 종료 코드 $LASTEXITCODE" }
  }
  # ReleaseLayoutTests가 <프로젝트>\..\scripts\package-release.ps1을 읽는다 — 저장소와 같은 자리(사본 옆)에 둔다
  robocopy "$Repo\scripts" "$Tmp\omac4\scripts" package-release.ps1 /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
  if ($LASTEXITCODE -ge 8) { throw "robocopy 실패(scripts): 종료 코드 $LASTEXITCODE" }
  # 사본은 제품 이름을 따로 쓴다 — 같으면 사본의 Unity(EditMode의 TestResults.xml)와 확인용 빌드가 사용자 앱의 LocalLow 폴더(persistentDataPath)와
  # PlayerPrefs 레지스트리 키를 함께 쓴다. exe 이름·창 고르기·단일 인스턴스 뮤텍스는 제품 이름을 쓰지 않는다.
  $ps = "$Proj\ProjectSettings\ProjectSettings.asset"
  $t = [IO.File]::ReadAllText($ps)
  $u = $t -replace '(?m)^  productName: OpenMascotAI$', '  productName: OpenMascotAI C4a Check'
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
$f = "<스크래치>\c4aunity\c4aunity.ps1"
Set-Content -Path $f -Value (Get-Content -Raw -Encoding UTF8 $f) -Encoding UTF8 -NoNewline
. $f; Read-TestRun "$Proj\Logs\없음.xml"
```

Expected: `결과 XML 없음 — 컴파일 실패일 수 있다(로그의 error CS를 본다)`(글자가 깨지지 않는다).

확인 도구 셋도 지금 만든다(Write — 커밋하지 않는다, 이 Task 끝과 Task 6·7이 쓴다). `<스크래치>\c4arun.py` — 빌드 폴더 exe 옆에 확인용 `settings.json`(서버 주소 비움·포트 47545 — 아무도 듣지 않는 스크래치 포트, 자비스·업데이트 확인 끔, 칸 하나씩 `--set`)을 쓰고 인자를 주어 띄운 뒤 로그의 `shown rect=` 줄(`[DebugArgs]`·`[IntroDump]`·`[Handoff]`)마다 그 사각형만 캡처하고(`--shots`), 기대한 줄 수를 보면 끈다. 로그에 있어야 할 글·없어야 할 글(`--log-has`·`--log-lacks`)도 본다. 화면을 누르거나 글을 치지 않는다:

```python
# c4arun.py — 캐릭터 앱 C4a 실빌드 확인·'후' 캡처(스크래치 전용, 커밋하지 않는다).
# 스크래치 빌드 폴더의 exe 옆에 확인용 settings.json을 쓰고(서버 주소 비움·포트 47545(스크래치 포트 — 사용자의 서버 3545가 아니다)·자비스·업데이트 확인 끔,
# '고급 설정 보기' 저장값은 --advanced, 칸 하나씩 --set — 사용자 설정은 건드리지 않는다), 인자를 주어 띄운 뒤 로그의
# "[DebugArgs] … shown rect=x0,y0,x1,y1" 줄마다 그 사각형만 캡처한다(--shots — 창 밖 바탕화면은 찍지 않는다).
# 끝나는 조건: 기대한 "shown" 줄 수(--expect)를 다 보거나 --seconds가 지나면 프로세스를 끈다. 로그에 있어야 할 글(--log-has)·없어야 할 글(--log-lacks)을 보고,
# 마지막에 확인할 로그 줄을 요약한다(주소가 든 줄은 옮기지 않는다 — 요약은 표식 줄만).
# 사용: python c4arun.py <빌드 폴더> <출력 폴더> <이름> [--lang ko|en] [--advanced] [--set 경로=JSON값 …] [--expect N] [--seconds S] [--shots]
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
WATCH = ("[SettingsView]", "[SettingsLayout]", "[CharacterCard]", "[CharacterAlert", "[UiTextDump]", "[DebugArgs]", "[Intro] 원인 화면",
         "[Intro] 관리 패널은 준비됨", "[ControlPanel]", "[Handoff]")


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
                tag = (m.group(2).strip("-") + ("_" + m.group(3) if m.group(3) else "")).replace("/", "_").replace("+", "_")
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

`<스크래치>\c4acheck.py` — 글 쏟기 파일의 자리별 수·표지 없는 줄·있어야 할/없어야 할 글·자리, 자리별로 있어야 할 글(`--where-has 자리=글`), 금지어 위반 — 그리고 `--zero 자리`(그 자리의 금지어 위반이 0이어야 한다 — 이 단계가 끝낸 두 탭의 기본 보기):

```python
# c4acheck.py — 캐릭터 앱 C4a 글 쏟기 파일 확인(스크래치 전용, 커밋하지 않는다).
# 글 쏟기(-uitextdump) 파일을 읽어 자리별 글 수, 단계 표지 없는 줄("unclassified"), 있어야 할 글·없어야 할 글, 있어야 할 자리·없어야 할 자리,
# 금지어 검사(scripts/ui/check_simple_view.py) 결과를 자리·규칙별로 센다. 실패(표지 없는 줄이 있거나, 있어야 할 글·자리가 없거나, 없어야 할 글·자리가
# 있거나, --zero 자리의 금지어 위반이 0이 아니면) 종료 코드 1. --where-has 자리=글 은 그 자리(예: settings/Menu)의 글 가운데 하나가 그 글을 품어야 한다
# (부분 일치). --zero 자리 … 는 그 자리(앞부분 일치 — 예: settings/Menu)의 금지어 위반이 0이어야 한다(이 단계가 끝낸 탭의 기본 보기 — 스펙 §11의 4).
# 사용: python c4acheck.py <저장소 루트> <파일> [--present 글 …] [--absent 글 …] [--where 자리 …] [--no-where 자리 …] [--where-has 자리=글 …] [--zero 자리 …]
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

`<스크래치>\c4afake.py` — 가짜 서버(`/health`)·가짜 관리 패널(`/api/state`) — C3 계획의 것과 같다. 127.0.0.1에서만 듣고 사용자의 실제 서버·관리 패널 포트(3545·3546·3990~4009)는 받지 않는다(이 Task 끝의 C3 검토 후속 실빌드 확인이 쓴다):

```python
# c4afake.py — 캐릭터 앱 C4a 실빌드 확인용 가짜 서버·가짜 관리 패널(스크래치 전용, 커밋하지 않는다 — C3 계획의 것과 같다). 127.0.0.1에서만 듣는다.
#   --health-port P --health MODE : GET /health에 MODE로 답한다 — ok(200), warming(503 {"status":"warming_up"}), 401, 429, 404, 500, none(이 포트를 열지 않는다)
#   --panel-port Q --panel STATE  : GET /api/state에 관리 패널 계약(최상위 status·downloads)으로 답한다 — stopped·starting·failed·ready·unknown·notpanel(계약 밖 JSON)·none
# 사용자의 실제 서버·관리 패널 포트(3545·3546·3990~4009)는 받지 않는다(그 포트를 주면 멈춘다). --seconds가 지나면 끝난다(기본 600초).
# 상태 견본은 관리 패널 홈과 같은 판정(Intro/Model/ControlPanelState.Classify)으로 각각 멈춤·켜는 중·켜지 못함·준비됨·모름이 된다(계획 검증 기록 — 파이썬 옮김으로 확인).
# 사용: python c4afake.py --health-port 47545 --health warming --panel-port 47990 --panel stopped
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
    print(f"c4afake: health {a.health}@{a.health_port or '-'} · panel {a.panel}@{a.panel_port or '-'} · {a.seconds:.0f}초", flush=True)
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
. "<스크래치>\c4aunity\c4aunity.ps1"
robocopy $Live $Proj /E /XD Temp Logs Builds Build obj .vs UserSettings /XF *.csproj *.sln *.log /NFL /NDL /NJH /NJS /NP /R:1 /W:1
Test-Path "$Proj\Assets\Scripts\OpenMascotAI\GUI\SettingsUi\ServerStatusExtras.cs"
```

Expected: `True`. robocopy의 종료 코드는 0~7이 성공이다(1 = 파일을 복사함 — 실행 도구가 "exit code 1"을 실패로 보여도 괜찮다).

- [ ] **Step 4: EditMode 기준선(스크래치 사본, 시작 커밋 그대로)**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c4a_base.xml", "-logFile", "$Proj\Logs\c4a_base.log")
Read-TestRun "$Proj\Logs\c4a_base.xml"
Select-String -Path "$Proj\Logs\c4a_base.log" -Pattern "Saving results to"
```

Expected: `Saving results to` 두 줄 — 테스트 러너가 늘 남기는 사본(`…\LocalLow\MelissaIndustry\OpenMascotAI C4a Check\TestResults.xml` — 끝이 `\OpenMascotAI\TestResults.xml`이면 사본의 제품 이름이 바뀌지 않은 것이니 멈추고 `Sync-Scratch`를 본다)과 `-testResults`의 `c4a_base.xml`. `failed=1`이고 실패 줄은 `FAILED …OrtUnityEnvTest.GetOrtLibPathExists`(서드파티 기존) 하나. `total`을 이 계획의 기준선 `B`로 적어 둔다(C3 계획 검증 기록의 C3 끝 수 3479 — C3 구현 커밋 `121667a9`의 클라이언트 파일은 C3 계획 끝 상태와 같다). 실패가 `GraphicsPresetDesignTests`·`FrameLimitMigrationRulesTests`(9개)나 `ReleaseLayoutTests.PackageScript_*`(3개)로 더 나오면 사본 환경 문제다 — 앞의 것은 Unity에 8.3 짧은 이름 경로를 준 것(`$Proj`가 `~1` 꼴인지 본다), 뒤의 것은 `Sync-Scratch`가 `scripts\package-release.ps1`을 사본 옆에 두지 않은 것. 첫 실행은 사본의 가져오기·컴파일 때문에 오래 걸린다(시간 초과 40분, 넘으면 `-TimeoutMin 90`으로 한 번 더).

- [ ] **Step 5: 스크립트 게이트·번역 표·관리 패널 테스트 기준선**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
```

Expected: 모두 통과 — 수를 `P passed, S skipped`로 적어 둔다(뒤 Task의 Expected가 이 수에 더한다 — `121667a9`에서 `272 passed, 3 skipped`; playwright가 없는 환경이라 건너뜀이 있다); `report` `OK`; 정적 게이트 `위반 206건 · 기준치 206건 · 예외 0건 · 새 위반 0 · 고쳐짐 0`(C3 Task 7의 기준치 — 관리 패널 쪽 일이 `scripts/ui/terms.json`을 바꿨으면 수가 다를 수 있다: 그때는 그 수를 출발점으로 적고, 아래 Task의 '고쳐짐' 항목이 같은지만 본다); 관리 패널 정적 테스트 모두 통과(`N passed` — 수를 적어 둔다, `121667a9`에서 208 passed, `f02c27f8`에서 209 passed). 관리 패널 테스트가 실패하면 그쪽 일이 끝나지 않은 것이니 이 계획을 시작하지 않는다.

#### 0a — [관리 패널 열기]는 배경 찾기 중에도 받는다, 늦은 결과는 누른 화면에만, 같은 찾기 결과는 한 번만 로그(C3 검토 후속 I1·M4·M9)

C3의 [관리 패널 열기]는 `ControlPanelFinder.Busy`(찾는 중 — 시한부 7초)를 보고 막아, 켜는 중 화면·서버 연결 탭이 5초마다 도는 배경 찾기와 겹치면 누른 것이 소리 없이 버려졌다(끊긴 찾기는 7초 동안 잠금을 쥔다). 열기 처리 중 표시를 따로 둔다 — `Opening`(시한부, 순수 `Intro/Model/TimedLease`): 열기를 시작할 때 잡고 끝나는 모든 길에서 놓으며, 버튼(시작 화면·서버 연결 탭, 그리고 C4a Task 4의 캐릭터 탭 안내 줄)은 이것만 본다. `Busy`는 배경 찾기를 겹쳐 띄우지 않는 데만 쓰고, 열기는 이미 하던 대로 돌고 있는 찾기가 끝나기를 기다렸다가 제 찾기를 한다(기다리는 동안·포트를 물을 때마다 `Opening`을 늘린다). 시작 화면은 누른 화면의 일련번호를 잡아 두고 찾는 사이 화면이 바뀌었으면 최상위 내리기와 '꺼져 있음' 줄을 건너뛴다(M4 — 창·브라우저는 그대로 연다). 찾기 결과 로그는 앞과 다를 때만 남긴다(M9 — 같으면 `DebugLog.Verbose`).

- [ ] **Step 6: 실패하는 테스트 작성**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/TimedLeaseTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Intro/TimedLeaseTests.cs
// 시한부 잠금(Intro/Model/TimedLease — 캐릭터 앱 C3 검토 후속 I1) — 처음엔 풀려 있고, 잡으면 정한 때까지 잡혀 있다가 저절로 풀리며(버려진 잠금),
// 놓으면 바로 풀리고, 다시 잡으면 끝이 늘어난다.
// EN: Time-boxed lock — free by default, held until its deadline, released at once, extended by holding again.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;

namespace OpenMascotAI.Intro.Tests
{
    public class TimedLeaseTests
    {
        [Test]
        public void NewLease_IsFree()
        {
            var lease = new TimedLease();
            Assert.That(lease.IsHeld(0), Is.False);
            Assert.That(lease.IsHeld(1000), Is.False);
        }

        [Test]
        public void Hold_LastsUntilTheDeadline_ThenFreesItself()
        {
            var lease = new TimedLease();
            lease.Hold(10, 7);
            Assert.That(lease.IsHeld(10), Is.True);
            Assert.That(lease.IsHeld(16.9), Is.True);
            Assert.That(lease.IsHeld(17), Is.False, "놓지 못하고 버려진 잠금도 때가 지나면 풀린다");
        }

        [Test]
        public void Release_FreesAtOnce_AndHoldingAgainExtends()
        {
            var lease = new TimedLease();
            lease.Hold(10, 7);
            lease.Release();
            Assert.That(lease.IsHeld(10), Is.False);
            lease.Hold(20, 7);
            lease.Hold(25, 7);
            Assert.That(lease.IsHeld(31), Is.True, "다시 잡으면 끝이 늘어난다");
            Assert.That(lease.IsHeld(32), Is.False);
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/TimedLeaseTests.cs.meta`

```text
fileFormatVersion: 2
guid: cf63993a429345ebaafa021e3276bc53
```

- [ ] **Step 7: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Intro.Tests.TimedLeaseTests", "-testResults", "$Proj\Logs\c4a_t0a_red.xml", "-logFile", "$Proj\Logs\c4a_t0a_red.log")
Show-CompileErrors "$Proj\Logs\c4a_t0a_red.log"
```

Expected: 컴파일 실패 — `CS0246`(`'TimedLease' 형식 또는 네임스페이스 이름을 찾을 수 없습니다.`), 결과 XML 없음. (로그에는 같은 오류가 두 벌 — 앞 벌은 글자가 깨진다.)

- [ ] **Step 8: 시한부 잠금과 찾기·열기 서비스, 두 버튼**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/TimedLease.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/TimedLease.cs
// 시한부 잠금(순수 — 시각을 받는다, 캐릭터 앱 C3 검토 후속 I1) — 잡은 쪽이 다 쓰면 놓고(Release), 놓지 못하고 버려져도(코루틴이 오브젝트 꺼짐·씬 바뀜으로 끊기면
// Unity는 finally를 돌리지 않는다) 정한 때가 지나면 저절로 풀린다. 오래 걸리는 일은 단계마다 다시 잡아 끝을 늘린다(Hold).
// Server/ControlPanelFinder가 둘을 쓴다 — 배경 찾기의 차례(Busy — 서버 연결 탭·켜는 중 화면의 5초 간격 찾기를 겹쳐 띄우지 않게)와 [관리 패널 열기] 처리 중
// (Opening — 누른 것을 배경 찾기 때문에 버리지 않게, 열기는 한 번에 하나). EditMode TimedLeaseTests.
// EN: Pure time-boxed lock — released explicitly, or by itself once its deadline passes (an abandoned coroutine never runs its finally).
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Intro
{
    /// <summary>시한부 잠금 — 값 형식이라 필드로 두고 그 자리에서 고친다(복사본을 고치면 원본은 그대로다).</summary>
    public struct TimedLease
    {
        double _until;   // 풀리는 시각(부르는 쪽 시계 — Time.realtimeSinceStartup 등). 0값은 잡히지 않음.

        /// <summary>now에 잡혀 있는가.</summary>
        public bool IsHeld(double now) => now < _until;

        /// <summary>지금부터 seconds 동안 잡는다 — 이미 잡혀 있으면 끝을 now + seconds로 옮긴다(단계마다 다시 잡아 늘린다).</summary>
        public void Hold(double now, double seconds) => _until = now + seconds;

        /// <summary>바로 놓는다.</summary>
        public void Release() => _until = 0;
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/TimedLease.cs.meta`

```text
fileFormatVersion: 2
guid: cdb17910583e425f983203b534dd9189
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ControlPanelFinder.cs` — «// 한 번에 하나만 찾는다(Busy — 겹쳐 부르면 앞의 찾기가 끝나기»:

바꾸기 전:
```csharp
// 한 번에 하나만 찾는다(Busy — 겹쳐 부르면 앞의 찾기가 끝나기를 기다렸다가 다시 찾는다). 찾는 중 표시는 시한부다(포트 하나를 묻는 동안만 늘린다) — 찾던 코루틴이
// 오브젝트가 꺼지거나 씬이 바뀌어 중간에 버려져도(Unity는 그때 finally를 돌리지 않는다) 몇 초 뒤 저절로 풀린다. 코루틴이라 부르는 쪽 MonoBehaviour가
// StartCoroutine으로 돌린다. 메인스레드 전용.
```
바꾼 뒤:
```csharp
// 한 번에 하나만 찾는다(Busy — 겹쳐 부르면 앞의 찾기가 끝나기를 기다렸다가 다시 찾는다). 찾는 중 표시는 시한부다(포트 하나를 묻는 동안만 늘린다 —
// Intro/Model/TimedLease) — 찾던 코루틴이 오브젝트가 꺼지거나 씬이 바뀌어 중간에 버려져도(Unity는 그때 finally를 돌리지 않는다) 몇 초 뒤 저절로 풀린다.
// Busy는 배경 찾기(5초 간격)를 겹쳐 띄우지 않는 데만 쓴다 — [관리 패널 열기] 버튼은 따로 둔 시한부 표시 Opening만 본다(C3 검토 후속 I1: 전에는 배경 찾기
// 중이면 누른 것을 버렸다). 열기는 돌고 있는 찾기가 끝나기를 기다렸다가 제 찾기를 하고, 그동안 Opening을 단계마다 늘린다. 찾기 결과 로그는 앞과 다를 때만
// 남긴다(같으면 DebugLog.Verbose — C3 검토 후속 M9). 코루틴이라 부르는 쪽 MonoBehaviour가 StartCoroutine으로 돌린다. 메인스레드 전용.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ControlPanelFinder.cs` — `LeaseSlackSec` 근처:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
        /// <summary>찾는 중·여는 중 표시를 늘릴 여유(초) — 포트 하나를 묻는 시간(ProbeTimeoutSec)에 더한다.</summary>
        const float LeaseSlackSec = 2f;
        /// <summary>표시를 한 번 잡을 때의 길이(초) — 포트 하나를 묻는 시간 + 여유.</summary>
        const float LeaseSec = ControlPanelState.ProbeTimeoutSec + LeaseSlackSec;

        static int s_start = -1, s_count;   // 이번 실행의 포트 대역(-panelports 또는 3990~4009)
        static int s_lastPort;              // 마지막으로 찾은 관리 패널 포트(0 = 없음)
        static TimedLease s_lookup;         // 찾는 중 표시(Busy) — 버려진 찾기도 때가 지나면 풀린다
        static TimedLease s_open;           // [관리 패널 열기] 처리 중 표시(Opening) — 버려진 열기도 때가 지나면 풀린다
        static string s_lastReport;         // 마지막으로 남긴 찾기 결과 줄 — 같은 결과는 자세한 로그로만(C3 검토 후속 M9 — 5초마다 같은 줄이 쌓였다)

        /// <summary>찾는 중인가 — 배경 찾기(서버 연결 탭·켜는 중 화면의 5초 간격)를 겹쳐 띄우지 않는 데만 쓴다(시한부 표시).</summary>
        public static bool Busy => s_lookup.IsHeld(Now);

        /// <summary>
        /// [관리 패널 열기]를 처리하는 중인가(시한부 표시) — 버튼은 이것만 보고 막는다(C3 검토 후속 I1 — 배경 찾기 중에 누른 것을 버리지 않는다; 열기는 그 찾기가
        /// 끝나기를 기다린다). 열기를 시작할 때 잡고 끝나는 모든 길에서 놓는다.
        /// </summary>
        public static bool Opening => s_open.IsHeld(Now);

        /// <summary>표시의 시계(초).</summary>
        static double Now => Time.realtimeSinceStartupAsDouble;

        /// <summary>
        /// 관리 패널을 찾아 상태까지 읽는다(아무것도 실행하지 않는다). done은 끝까지 돌면 꼭 한 번 불린다 — 못 찾았으면 Finding NotFound·Url null.
        /// 겹쳐 부르면 앞의 찾기가 끝나기를(버려졌으면 표시가 풀리기를) 기다린 뒤 다시 찾는다.
        /// </summary>
        public static IEnumerator Locate(Action<PanelLocateResult> done) => LocateCore(done, forOpen: false);

        /// <summary>찾기 본체 — forOpen이면(열기의 찾기) 앞의 찾기를 기다리는 동안과 포트를 물을 때마다 열기 표시(Opening)도 늘린다.</summary>
        static IEnumerator LocateCore(Action<PanelLocateResult> done, bool forOpen)
        {
            while (Busy)
            {
                if (forOpen) HoldOpen();   // 앞의 찾기를 기다리는 동안 열기 표시가 풀리지 않게
                yield return null;
            }
            Hold(forOpen);
            var result = new PanelLocateResult();
            EnsureRange();
            foreach (int port in PortOrder())
            {
                if (IsPortFree(port)) continue;   // 아무도 쓰지 않는 포트 — 묻지 않는다
                Hold(forOpen);                     // 이 포트를 묻는 동안 표시를 늘린다
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ControlPanelFinder.cs` — `Hold` 근처:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
            s_lookup.Release();   // 끝 — 찾는 중 표시를 푼다(열기 표시는 열기가 푼다)
            Report(result);
            done?.Invoke(result);
        }

        /// <summary>찾는 중 표시를(열기의 찾기면 열기 표시도) 지금부터 포트 하나를 묻는 시간만큼 늘린다.</summary>
        static void Hold(bool forOpen)
        {
            s_lookup.Hold(Now, LeaseSec);
            if (forOpen) HoldOpen();
        }

        /// <summary>열기 표시(Opening)를 지금부터 포트 하나를 묻는 시간만큼 잡는다(늘린다).</summary>
        static void HoldOpen() => s_open.Hold(Now, LeaseSec);

        /// <summary>찾기 결과 한 줄 — 앞의 결과와 다를 때만 로그에 남긴다(같으면 DebugLog.Verbose).</summary>
        static void Report(PanelLocateResult result)
        {
            string line = result.Url != null
                ? "[ControlPanel] 찾음 " + result.Url + " — " + result.Finding                    // loc-ignore — 로그 줄
                : "[ControlPanel] 못 찾음 — 포트 " + s_start + "~" + (s_start + s_count - 1);   // loc-ignore — 로그 줄
            if (line == s_lastReport) { DebugLog.Verbose(line); return; }
            s_lastReport = line;
            Debug.Log(line);
        }

        /// <summary>
        /// [관리 패널 열기] — 창 제목으로 관리 패널 창을 찾아 앞으로 → 없으면 포트에서 찾아 기본 브라우저로 → 둘 다 없으면 NotRunning(부르는 쪽이 "관리 패널이 꺼져 있어요"
        /// 줄을 보인다). beforeOpen = 다른 창을 띄우기 직전에 우리 창의 최상위를 내리는 일(메인 화면 GUI/Widgets/ExternalLinks.BeforeExternalWindow, 시작 화면 IntroTopmostRule).
        /// 시작하자마자 열기 표시(Opening)를 잡고(부르는 쪽이 StartCoroutine하는 그 프레임 — 두 번 누름을 막는다) 끝나는 모든 길에서 놓는다.
        /// </summary>
        public static IEnumerator Open(Action beforeOpen, Action<PanelOpenOutcome> done)
        {
            HoldOpen();
            var window = FindPanelWindow();
            if (window != IntPtr.Zero)
            {
                s_open.Release();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ControlPanelFinder.cs` — «yield return Locate(r => found = r);»:

바꾸기 전:
```csharp
            yield return Locate(r => found = r);
```
바꾼 뒤:
```csharp
            yield return LocateCore(r => found = r, forOpen: true);   // 배경 찾기가 돌고 있으면 그것이 끝난 뒤에 찾는다
            s_open.Release();
```

시작 화면 — 버튼은 `Opening`만 보고, 누른 화면의 일련번호를 잡아 둔다:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «if (!ControlPanelFinder.Busy) StartCorou»:

바꾸기 전:
```csharp
                    if (!ControlPanelFinder.Busy) StartCoroutine(OpenPanelFromIntro());
```
바꾼 뒤:
```csharp
                    // 배경 찾기(켜는 중 화면의 5초 간격) 중에 눌러도 받는다 — 열기가 그 찾기를 기다린다(C3 검토 후속 I1). 막는 것은 열기 중일 때뿐
                    if (!ControlPanelFinder.Opening) StartCoroutine(OpenPanelFromIntro());
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — `OpenPanelFromIntro` 근처:

바꾸기 전:
```csharp
        /// <summary>[관리 패널 열기] — 다른 창을 띄우기 직전 최상위를 내리고(IntroTopmostRule) 창 제목 → 포트 → 브라우저로 연다. 창도 포트도 없으면 버튼 아래 안내 줄 + 켜는 방법 링크.</summary>
        private IEnumerator OpenPanelFromIntro()
        {
            PauseAutoContinue();
            yield return ControlPanelFinder.Open(LowerTopmost, outcome =>
            {
                if (outcome == PanelOpenOutcome.NotRunning && _screen != null)
```
바꾼 뒤:
```csharp
        /// <summary>
        /// [관리 패널 열기] — 다른 창을 띄우기 직전 최상위를 내리고(IntroTopmostRule) 창 제목 → 포트 → 브라우저로 연다. 창도 포트도 없으면 버튼 아래 안내 줄 + 켜는 방법 링크.
        /// 누른 화면의 일련번호를 잡아 두고, 찾는 사이 화면이 바뀌었으면(다시 시도·자동 진행·켜는 중 끝) 최상위 내리기와 안내 줄을 건너뛴다(C3 검토 후속 M4 — 늦은 결과가
        /// 다음 화면에 앉았다). 창·브라우저는 그대로 연다(누른 일이다).
        /// </summary>
        private IEnumerator OpenPanelFromIntro()
        {
            PauseAutoContinue();
            int serial = _screenSerial;
            yield return ControlPanelFinder.Open(() => { if (serial == _screenSerial) LowerTopmost(); }, outcome =>
            {
                if (outcome == PanelOpenOutcome.NotRunning && serial == _screenSerial && _screen != null)
```

서버 연결 탭 — 버튼은 `Opening`만 본다:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs` — «if (ControlPanelFinder.Busy || !isActive»:

바꾸기 전:
```csharp
            if (ControlPanelFinder.Busy || !isActiveAndEnabled) return;
```
바꾼 뒤:
```csharp
            // 배경 찾기(5초 간격) 중에 눌러도 받는다 — 열기가 그 찾기를 기다린다(C3 검토 후속 I1). 막는 것은 열기 중일 때뿐
            if (ControlPanelFinder.Opening || !isActiveAndEnabled) return;
```

- [ ] **Step 9: 테스트 통과 확인(프로젝트 전체가 컴파일된다)**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Intro.Tests.TimedLeaseTests|OpenMascotAI.Intro.Tests.ControlPanelStateTests", "-testResults", "$Proj\Logs\c4a_t0a.xml", "-logFile", "$Proj\Logs\c4a_t0a.log")
Read-TestRun "$Proj\Logs\c4a_t0a.xml"
Show-CompileErrors "$Proj\Logs\c4a_t0a.log"
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `total=24 passed=24 failed=0`(TimedLease 3 + ControlPanelState 21), `error CS` 없음(찾기·열기 서비스·시작 화면·서버 연결 탭이 컴파일된다); `report` `OK`(로그 줄로 옮긴 찾기 결과 글은 `// loc-ignore`).

- [ ] **Step 10: 커밋(0a)**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/TimedLease.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/TimedLease.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ControlPanelFinder.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/TimedLeaseTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/TimedLeaseTests.cs.meta
git status --short
git commit -m "fix(client): [관리 패널 열기]를 배경 찾기 중에도 받는다 — 열기 처리 중 표시 Opening(시한부 TimedLease, 시작할 때 잡고 끝나는 모든 길에서 놓는다)을 버튼이 보고 Busy는 5초 간격 찾기에만, 열기는 돌고 있는 찾기를 기다린다, 시작 화면은 누른 화면의 일련번호를 잡아 찾는 사이 화면이 바뀌면 최상위 내리기·'꺼져 있음' 줄을 건너뛴다, 같은 찾기 결과 로그는 한 번만 — C3 검토 후속 I1·M4·M9, 캐릭터 앱 C4a Task 0

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

#### 0b — 원인 판정·문구의 순수 쪽: 찾지 않은 이 컴퓨터, 0값 결과, 주소·포트·'아무 주소'·다른 PC·'문제' 카드 이름(C3 검토 후속 M2·M6·M8, M1의 판정)

메인 화면은 서버 연결 탭이 보일 때만 관리 패널을 찾는데, 찾지 않았을 때(`NotSearched`)도 원인을 '서버가 꺼져 있어요'(L1)로 단정해 상태등 풍선이 그렇게 말했다 — 새 원인 `LocalUnchecked`(이 컴퓨터 · 응답 없음 · 아직 찾지 않음, 제목 "서버에 연결하지 못했어요")를 두고 상태 줄·풍선의 짧은 한 줄은 할 일 "관리 패널에서 서버가 켜져 있는지 확인해 주세요"로(M2). 0값 `HealthProbe`의 주소·원문은 null이라 '▸ 자세히'가 터졌다 — 그 둘을 빈 글을 돌려주는 속성으로(M6). 문구(M8 — 사용자 대신 정한 것): L5 나는 주소와 포트를 함께 — '기기 연결'에서 다른 기기 접속을 켜면 서버가 이 컴퓨터의 네트워크 주소로 열릴 수 있다("서버 주소와 포트 번호가 관리 패널 '기기 연결'에 나오는 것과 같은지 …"), 0.0.0.0·::(서버가 듣는 '아무 주소' — 연결 대상이 아니다)는 요청을 만들지 않고 주소 형식 원인으로(`IntroFlowModel.IsUnspecifiedHost`) 쉬운 할 일과 함께("이 컴퓨터의 서버면 서버 주소 칸을 비워 두고, …" — 화면 금지어 '127.0.0.1'을 쓰지 않는다), 다른 PC의 준비 대기 넘김(L5 가)은 그 PC를 말한다(`Body(cause, isLocal, address)`), L4의 카드 이름은 관리 패널 홈의 실제 머리글 "문제가 생겼습니다"(`OpenMascotAI_Server/Ui/web/js/tabs/monitoring/problem_card.js`)를 `PanelScreens.ProblemCard`에 두어 정적 게이트 ④가 관리 패널 번역 표와 대조한다(관리 패널 글이라 합니다체 — 해요체 검사는 근거와 함께 예외). L5 나에서 /health를 한 번 더 볼지(`ShouldRecheckHealth`)와 먼저 받은 결과의 나이(`IsProbeFresh` — 3초)는 순수 판정으로 둔다(흐름은 0c).

- [ ] **Step 11: 실패하는 테스트 작성**

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ServerCauseTests.cs` — «[TestCase(PanelFinding.NotSearched, Serv»:

바꾸기 전:
```csharp
        [TestCase(PanelFinding.NotSearched, ServerCause.LocalOff)]
```
바꾼 뒤:
```csharp
        [TestCase(PanelFinding.NotSearched, ServerCause.LocalUnchecked)]   // 찾지 않았으면 꺼짐이라 단정하지 않는다(C3 검토 후속 M2)
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ServerCauseTests.cs` — «[TestCase(ServerCause.OtherProgram, Caus»:

바꾸기 전:
```csharp
        [TestCase(ServerCause.OtherProgram, CauseAction.ChangeAddress, CauseAction.ChangeAddress)]
        [TestCase(ServerCause.None, CauseAction.None, CauseAction.None)]
```
바꾼 뒤:
```csharp
        [TestCase(ServerCause.OtherProgram, CauseAction.ChangeAddress, CauseAction.ChangeAddress)]
        [TestCase(ServerCause.LocalUnchecked, CauseAction.OpenPanel, CauseAction.None)]
        [TestCase(ServerCause.None, CauseAction.None, CauseAction.None)]
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ServerCauseTests.cs` — «var want = c == ServerCause.LocalOff ? C»:

바꾸기 전:
```csharp
                var want = c == ServerCause.LocalOff ? CauseLink.InstallServer : c == ServerCause.RemoteUnreachable ? CauseLink.Firewall : CauseLink.None;
```
바꾼 뒤:
```csharp
                var want = c == ServerCause.LocalOff || c == ServerCause.LocalUnchecked ? CauseLink.InstallServer
                         : c == ServerCause.RemoteUnreachable ? CauseLink.Firewall : CauseLink.None;
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ServerCauseTests.cs` — «Assert.That(ServerCauseModel.Body(Server»:

바꾸기 전:
```csharp
            Assert.That(ServerCauseModel.Body(ServerCause.LocalFailed), Does.Contain("'문제' 카드"));
            Assert.That(ServerCauseModel.Body(ServerCause.LocalReadyUnreachable), Does.Contain("(기본 3545)"));
            Assert.That(ServerCauseModel.Body(ServerCause.RemoteRefused), Does.Contain("'기기 연결'에서 '다른 기기에서 접속 허용'을 켰는지").And.Contain("(기본 3545)"));
            Assert.That(ServerCauseModel.Body(ServerCause.RemoteUnreachable), Does.Contain("Windows 방화벽"));
            Assert.That(ServerCauseModel.Body(ServerCause.AccessRejected), Does.Contain("접속 코드").And.Contain("'기기 연결'"));
            Assert.That(ServerCauseModel.Body(ServerCause.AddressNotFound), Is.EqualTo(ServerCauseModel.Body(ServerCause.AddressInvalid)));
```
바꾼 뒤:
```csharp
            Assert.That(ServerCauseModel.Body(ServerCause.LocalFailed), Is.EqualTo("관리 패널 홈의 '문제가 생겼습니다' 카드에서 원인과 해결 방법을 확인해 주세요."),
                "관리 패널 홈의 카드 머리글 그대로(C3 검토 후속 M8)");
            Assert.That(ServerCauseModel.Body(ServerCause.LocalReadyUnreachable), Does.Contain("서버 주소와 포트 번호").And.Contain("'기기 연결'").And.Contain("(기본 포트 3545)"));
            Assert.That(ServerCauseModel.Body(ServerCause.RemoteRefused), Does.Contain("'기기 연결'에서 '다른 기기에서 접속 허용'을 켰는지").And.Contain("(기본 3545)"));
            Assert.That(ServerCauseModel.Body(ServerCause.RemoteUnreachable), Does.Contain("Windows 방화벽"));
            Assert.That(ServerCauseModel.Body(ServerCause.AccessRejected), Does.Contain("접속 코드").And.Contain("'기기 연결'"));
            Assert.That(ServerCauseModel.Body(ServerCause.AddressNotFound), Is.EqualTo("서버 PC 관리 패널의 '기기 연결'에 나오는 주소를 넣어 주세요."));
            Assert.That(ServerCauseModel.Body(ServerCause.AddressInvalid), Does.Contain("서버 주소 칸을 비워 두고").And.Contain("'기기 연결'"),
                "형식 오류·'아무 주소'(0.0.0.0)는 할 일을 쉽게(C3 검토 후속 M8)");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ServerCauseTests.cs` — `LocalServer_NotLookedUp_IsNeutral_AndSaysTheNextStep` 근처:

바꾸기 전:
```csharp
            Assert.That(ServerCauseModel.ShortLine(ServerCause.None, ""), Is.Empty);
        }
```
바꾼 뒤:
```csharp
            Assert.That(ServerCauseModel.ShortLine(ServerCause.None, ""), Is.Empty);
            Assert.That(ServerCauseModel.DisconnectedLine(ServerCause.LocalUnchecked, ""), Is.EqualTo("연결 끊김 — 관리 패널에서 서버가 켜져 있는지 확인해 주세요"));
        }

        // ── C3 검토 후속(캐릭터 앱 C4a Task 0) ──
        [Test]
        public void LocalServer_NotLookedUp_IsNeutral_AndSaysTheNextStep()
        {
            // 메인 화면은 서버 연결 탭이 보일 때만 관리 패널을 찾는다 — 찾지 않았으면 "서버가 꺼져 있어요"라고 단정하지 않는다(M2)
            Assert.That(ServerCauseModel.Decide(true, ServerHealthStatus.Refused, PanelFinding.NotSearched), Is.EqualTo(ServerCause.LocalUnchecked));
            Assert.That(ServerCauseModel.Title(ServerCause.LocalUnchecked, ""), Is.EqualTo("서버에 연결하지 못했어요"));
            Assert.That(ServerCauseModel.ShortLine(ServerCause.LocalUnchecked, ""), Is.EqualTo("관리 패널에서 서버가 켜져 있는지 확인해 주세요"));
            Assert.That(ServerCauseModel.ShortLine(ServerCause.LocalUnchecked, ""), Does.Not.Contain("꺼져 있어요"));
        }

        [Test]
        public void ReadyButUnreachable_IsTheOnlyCauseToRecheck()
        {
            // 관리 패널을 찾는 사이 서버가 막 준비됐을 수 있다 — L5 나만 /health를 한 번 더 본다(M1)
            foreach (ServerCause c in Enum.GetValues(typeof(ServerCause)))
                Assert.That(ServerCauseModel.ShouldRecheckHealth(c), Is.EqualTo(c == ServerCause.LocalReadyUnreachable), c.ToString());
        }

        [Test]
        public void NotReadyTooLong_NamesTheServerPc_WhenRemote()
        {
            Assert.That(ServerCauseModel.Body(ServerCause.NotReadyTooLong), Is.EqualTo("관리 패널에서 진행 상황을 확인해 주세요."));
            Assert.That(ServerCauseModel.Body(ServerCause.NotReadyTooLong, false, " 192.0.2.10 "), Is.EqualTo("서버 PC(192.0.2.10)의 관리 패널에서 진행 상황을 확인해 주세요."));
            Assert.That(ServerCauseModel.Body(ServerCause.LocalOff, false, "192.0.2.10"), Is.EqualTo(ServerCauseModel.Body(ServerCause.LocalOff)), "다른 원인은 주소와 상관없다");
        }

        [Test]
        public void Detail_IsSafe_OnAnEmptyProbe()
        {
            // 확인 전의 0값 결과(M6) — 주소·원문은 빈 글이고 '▸ 자세히'는 결과 한 줄
            Assert.That(default(HealthProbe).Url, Is.Empty);
            Assert.That(default(HealthProbe).Error, Is.Empty);
            Assert.That(ServerCauseModel.Detail(default(HealthProbe), PanelFinding.NotSearched, null), Is.EqualTo("결과: Failed"));
        }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ServerCauseTests.cs` — «Assert.That(PanelScreens.Updates, Is.Equ»:

바꾸기 전:
```csharp
            Assert.That(PanelScreens.Updates, Is.EqualTo("업데이트"));
            Assert.That(PanelScreens.ChatModel + PanelScreens.PerformanceMemory + PanelScreens.VoiceListening + PanelScreens.Data + PanelScreens.SpeakerModel,
```
바꾼 뒤:
```csharp
            Assert.That(PanelScreens.Updates, Is.EqualTo("업데이트"));
            Assert.That(PanelScreens.ProblemCard, Is.EqualTo("문제가 생겼습니다"), "관리 패널 홈 '문제' 카드의 머리글 그대로(C3 검토 후속 M8)");
            Assert.That(PanelScreens.ChatModel + PanelScreens.PerformanceMemory + PanelScreens.VoiceListening + PanelScreens.Data + PanelScreens.SpeakerModel,
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs` — «Assert.AreEqual("", p.Error);»:

바꾸기 전:
```csharp
            Assert.AreEqual("", p.Error);
        }
```
바꾼 뒤:
```csharp
            Assert.AreEqual("", p.Error);
            Assert.AreEqual("", default(HealthProbe).Url, "0값도 빈 글(C3 검토 후속 M6)");
            Assert.AreEqual("", default(HealthProbe).Error);
        }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs` — «[TestCase("http://192.0.2.10:abc/health"»:

바꾸기 전:
```csharp
        [TestCase("http://192.0.2.10:abc/health", false)]
        [TestCase("", false)]
```
바꾼 뒤:
```csharp
        [TestCase("http://192.0.2.10:abc/health", false)]
        [TestCase("http://0.0.0.0:3545/health", false)]   // 연결할 수 없는 '아무 주소' — 주소 형식 원인으로(C3 검토 후속 M8)
        [TestCase("http://[::]:3545/health", false)]
        [TestCase("", false)]
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs` — `HealthUrl_공백이_든_주소는_형식_오류` 근처:

바꾸기 전:
```csharp
        [Test] public void HealthUrl_공백이_든_주소는_형식_오류()
            => Assert.IsFalse(IntroFlowModel.IsWellFormedHealthUrl(IntroFlowModel.HealthUrl("bad host", "3545")));

        [Test] public void WarmingUpSkipLabel_실패화면과_같은_서버없이시작()
```
바꾼 뒤:
```csharp
        [Test] public void HealthUrl_공백이_든_주소는_형식_오류()
            => Assert.IsFalse(IntroFlowModel.IsWellFormedHealthUrl(IntroFlowModel.HealthUrl("bad host", "3545")));

        [Test] public void 먼저_받은_헬스결과는_요청시간_안에서만_그대로_쓴다()
        {
            // 업데이트 질문 화면에서 기다린 사이 서버가 켜졌을 수 있다 — 3초보다 오래된 결과는 다시 묻는다(C3 검토 후속 M1)
            Assert.AreEqual(3f, IntroFlowModel.HealthProbeFreshSec);
            Assert.IsTrue(IntroFlowModel.IsProbeFresh(10, 10));
            Assert.IsTrue(IntroFlowModel.IsProbeFresh(10, 13));
            Assert.IsFalse(IntroFlowModel.IsProbeFresh(10, 13.5));
            Assert.IsTrue(IntroFlowModel.IsProbeFresh(10, 9), "시계가 거꾸로 가면(드묾) 새것으로 본다");
        }

        [Test] public void WarmingUpSkipLabel_실패화면과_같은_서버없이시작()
```

순수 모델 글 내보내기에 다른 PC일 때의 본문을 더한다:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «Add("intro", ServerCauseModel.Body(cause»:

바꾸기 전:
```csharp
                Add("intro", ServerCauseModel.Body(cause));
                Add("intro", ServerCauseModel.ActionLabel(ServerCauseModel.ActionOf(cause, true)));
```
바꾼 뒤:
```csharp
                Add("intro", ServerCauseModel.Body(cause));
                Add("intro", ServerCauseModel.Body(cause, false, "192.0.2.10"));   // 다른 PC일 때의 본문(준비 대기 넘김이 서버 PC를 말한다 — C3 검토 후속 M8)
                Add("intro", ServerCauseModel.ActionLabel(ServerCauseModel.ActionOf(cause, true)));
```

- [ ] **Step 12: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Intro.Tests.ServerCauseTests|OpenMascotAI.Intro.Tests.IntroFlowModelTests", "-testResults", "$Proj\Logs\c4a_t0b_red.xml", "-logFile", "$Proj\Logs\c4a_t0b_red.log")
Show-CompileErrors "$Proj\Logs\c4a_t0b_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0117`(`'ServerCause'에는 'LocalUnchecked'에 대한 정의가 포함되어 있지 않습니다.` — `ServerCauseTests`의 `[TestCase]` 인수 두 곳)·`CS1501`(`인수 3개를 사용하는 'Body' 메서드에 대한 오버로드가 없습니다.` — `PureUiTextDumpTests`). 특성 인수의 오류에서 그 어셈블리의 검사가 멈춰 다른 이름(`'ServerCauseModel'`의 `'ShouldRecheckHealth'`, `'PanelScreens'`의 `'ProblemCard'`, `'IntroFlowModel'`의 `'HealthProbeFreshSec'`·`'IsProbeFresh'`)은 나오지 않는다(2026-10-17 실측 — 위 둘만).

- [ ] **Step 13: 원인·문구·결과 구현**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs` — «// 문구: 해요체, 무슨 일인지 + 할 일, 대괄호는 화면의 버튼 이름»:

바꾸기 전:
```csharp
// 문구: 해요체, 무슨 일인지 + 할 일, 대괄호는 화면의 버튼 이름에만, 원문(주소·오류 글·패널 찾은 결과)은 '▸ 자세히'(Detail)에만.
// 부르는 곳: Intro/IntroFlowController·IntroView(시작 화면), Server/ServerClient(상태 줄·상태등 줄), GUI/SettingsUi/ServerStatusExtras(서버 연결 탭). EditMode ServerCauseTests.
```
바꾼 뒤:
```csharp
// 문구: 해요체, 무슨 일인지 + 할 일, 대괄호는 화면의 버튼 이름에만, 원문(주소·오류 글·패널 찾은 결과)은 '▸ 자세히'(Detail)에만.
// C3 검토 후속(캐릭터 앱 C4a Task 0): 관리 패널을 찾지 않은 이 컴퓨터는 '꺼짐'이라 단정하지 않는다(LocalUnchecked — 메인 화면, M2), L5 나는 /health를 한 번 더
// 보고 정한다(ShouldRecheckHealth, M1), 0값 결과의 '▸ 자세히'(M6), 주소·포트·주소 형식·다른 PC의 준비 대기·'문제' 카드 이름 문구(M8).
// 부르는 곳: Intro/IntroFlowController·IntroView(시작 화면), Server/ServerClient(상태 줄·상태등 줄), GUI/SettingsUi/ServerStatusExtras(서버 연결 탭). EditMode ServerCauseTests.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs` — «OtherProgram,»:

바꾸기 전:
```csharp
        OtherProgram,
    }
```
바꾼 뒤:
```csharp
        OtherProgram,
        /// <summary>
        /// 이 컴퓨터 · 응답 없음 · 관리 패널을 찾지 않았다(메인 화면 — 서버 연결 탭이 보일 때만 찾는다; 시작 화면은 늘 찾는다). 꺼짐이라고 단정하지 않고 할 일을 말한다
        /// (C3 검토 후속 M2).
        /// </summary>
        LocalUnchecked,
    }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs` — «/// (없음 → 꺼짐, 멈춤 → 시작 안 됨, 켜는 중 → 켜는 중, »:

바꾸기 전:
```csharp
        /// (없음 → 꺼짐, 멈춤 → 시작 안 됨, 켜는 중 → 켜는 중, 켜지 못함 → 켜지 못함, 준비됨 → 포트, 모름 → 홈에서 확인, 찾지 않음 → 꺼짐), 다른 PC면 거절·닿지 않음.
```
바꾼 뒤:
```csharp
        /// (없음 → 꺼짐, 멈춤 → 시작 안 됨, 켜는 중 → 켜는 중, 켜지 못함 → 켜지 못함, 준비됨 → 주소·포트, 모름 → 홈에서 확인, 찾지 않음 → 아직 모름 — 단정하지 않는다),
        /// 다른 PC면 거절·닿지 않음.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs` — `ShouldRecheckHealth` 근처:

바꾸기 전:
```csharp
                default: return ServerCause.LocalOff;   // 패널 없음·찾지 않음(가장 흔한 원인)
            }
        }
```
바꾼 뒤:
```csharp
                case PanelFinding.NotFound: return ServerCause.LocalOff;   // 관리 패널도 없다(가장 흔한 원인)
                default: return ServerCause.LocalUnchecked;                // 찾지 않았다 — 꺼짐이라 단정하지 않는다(C3 검토 후속 M2)
            }
        }

        /// <summary>
        /// 원인을 정하기 전에 /health를 한 번 더 볼까 — 관리 패널은 '준비됨'인데 닿지 못함(L5 나)일 때만. 관리 패널을 찾는 사이(포트마다 몇 초) 서버가 막 준비됐을 수
        /// 있다(C3 검토 후속 M1 — 낡은 결과로 틀린 원인을 보였다).
        /// </summary>
        public static bool ShouldRecheckHealth(ServerCause cause) => cause == ServerCause.LocalReadyUnreachable;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs` — «case ServerCause.NotReadyTooLong:»:

바꾸기 전:
```csharp
                case ServerCause.NotReadyTooLong:
                    return isLocal ? CauseAction.OpenPanel : CauseAction.None;
```
바꾼 뒤:
```csharp
                case ServerCause.NotReadyTooLong:
                case ServerCause.LocalUnchecked:
                    return isLocal ? CauseAction.OpenPanel : CauseAction.None;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs` — `LinkOf` 근처:

바꾸기 전:
```csharp
        /// <summary>원인별 설명서 링크 — 꺼짐(L1)은 켜는 방법, 닿지 않음(R2)은 방화벽.</summary>
        public static CauseLink LinkOf(ServerCause cause)
            => cause == ServerCause.LocalOff ? CauseLink.InstallServer
```
바꾼 뒤:
```csharp
        /// <summary>원인별 설명서 링크 — 꺼짐(L1)·아직 모름은 켜는 방법, 닿지 않음(R2)은 방화벽.</summary>
        public static CauseLink LinkOf(ServerCause cause)
            => cause == ServerCause.LocalOff || cause == ServerCause.LocalUnchecked ? CauseLink.InstallServer
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs` — `Body` 근처:

바꾸기 전:
```csharp
                default: return "";
            }
        }

        /// <summary>본문(시작 화면 둘째 줄부터 — 할 일 한두 문장). 원인 없음은 "".</summary>
        public static string Body(ServerCause cause)
        {
```
바꾼 뒤:
```csharp
                case ServerCause.LocalUnchecked: return Loc.T("서버에 연결하지 못했어요");
                default: return "";
            }
        }

        /// <summary>
        /// 본문(시작 화면 둘째 줄부터 — 할 일 한두 문장). isLocal·address = 서버 주소가 이 컴퓨터인가와 화면에 보일 주소 — 다른 PC의 준비 대기 넘김(L5 가)은 그 PC를
        /// 말한다(C3 검토 후속 M8). 원인 없음은 "".
        /// </summary>
        public static string Body(ServerCause cause, bool isLocal = true, string address = "")
        {
            string a = (address ?? "").Trim();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs` — `ShortLine` 근처:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
                case ServerCause.LocalFailed:   // 카드 이름은 관리 패널 홈의 그 카드 머리글 그대로(PanelScreens.ProblemCard — 게이트 ④가 대조, C3 검토 후속 M8)
                    return Loc.F("관리 패널 {0}의 '{1}' 카드에서 원인과 해결 방법을 확인해 주세요.", PanelScreens.Home, PanelScreens.ProblemCard);
                case ServerCause.NotReadyTooLong:
                    return isLocal ? Loc.T("관리 패널에서 진행 상황을 확인해 주세요.") : Loc.F("서버 PC({0})의 관리 패널에서 진행 상황을 확인해 주세요.", a);
                case ServerCause.LocalReadyUnreachable:   // '기기 연결'에서 다른 기기 접속을 켜면 서버가 이 컴퓨터의 네트워크 주소로 열릴 수 있다 — 주소와 포트를 함께(M8)
                    return Loc.F("서버 주소와 포트 번호가 관리 패널 '{0}'에 나오는 것과 같은지 확인해 주세요(기본 포트 {1}).", PanelScreens.Devices, IntroFlowModel.DefaultServerPort);
                case ServerCause.RemoteRefused:
                    return Loc.F("서버 PC 관리 패널에서 [{0}]을 눌렀는지, '{1}'에서 '{2}'을 켰는지, 포트 번호가 맞는지(기본 {3}) 확인해 주세요.",
                        PanelScreens.Start, PanelScreens.Devices, PanelScreens.AllowRemote, IntroFlowModel.DefaultServerPort);
                case ServerCause.RemoteUnreachable:
                    return Loc.T("주소가 맞는지, 두 컴퓨터가 같은 공유기(네트워크)에 있는지, 서버 PC의 Windows 방화벽이 막고 있지 않은지 확인해 주세요.");
                case ServerCause.AddressNotFound:
                    return Loc.F("서버 PC 관리 패널의 '{0}'에 나오는 주소를 넣어 주세요.", PanelScreens.Devices);
                case ServerCause.AddressInvalid:   // 형식 오류와 연결할 수 없는 '아무 주소'(0.0.0.0·:: — IntroFlowModel.IsUnspecifiedHost, M8)
                    return Loc.F("이 컴퓨터의 서버면 서버 주소 칸을 비워 두고, 다른 PC의 서버면 그 PC 관리 패널의 '{0}'에 나오는 주소를 넣어 주세요.", PanelScreens.Devices);
                case ServerCause.AccessRejected:
                    return Loc.F("접속 코드가 맞지 않아요. 서버 PC 관리 패널의 '{0}'에서 코드를 확인해 넣어 주세요.", PanelScreens.Devices);
                case ServerCause.AccessThrottled:
                    return Loc.T("접속 코드가 여러 번 틀렸어요. 1분쯤 뒤에 다시 시도해 주세요.");
                case ServerCause.OtherProgram:
                    return Loc.T("서버 주소와 포트 번호를 확인해 주세요.");
                case ServerCause.LocalUnchecked:
                    return Loc.F("서버(관리 패널)가 켜져 있는지 확인해 주세요. 관리 패널 {0}에서 서버 상태를 볼 수 있어요.", PanelScreens.Home);
                default:
                    return "";
            }
        }

        /// <summary>
        /// 서버 연결 탭 상태 줄·상태등 풍선에 붙이는 짧은 원인 한 줄(스펙 §8-6) — 제목에서 초를 뺀 것. 관리 패널을 찾지 않은 이 컴퓨터(LocalUnchecked)는 원인을
        /// 단정하지 않고 할 일을 말한다(C3 검토 후속 M2 — 찾지 않았는데 "서버가 꺼져 있어요"라고 했다). 원인 없음은 "".
        /// </summary>
        public static string ShortLine(ServerCause cause, string address)
            => cause == ServerCause.LocalUnchecked ? Loc.T("관리 패널에서 서버가 켜져 있는지 확인해 주세요") : Title(cause, address);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs` — «/// '▸ 자세히'에 펼칠 원문 — 시도한 주소, 결과(응답 코드 또는»:

바꾸기 전:
```csharp
        /// '▸ 자세히'에 펼칠 원문 — 시도한 주소, 결과(응답 코드 또는 갈래 이름), 원문 오류 글, 관리 패널을 찾은 결과(찾았으면 주소와 판정). 화면 글 검사 밖(UiTextRole.Detail).
        /// </summary>
```
바꾼 뒤:
```csharp
        /// '▸ 자세히'에 펼칠 원문 — 시도한 주소, 결과(응답 코드 또는 갈래 이름), 원문 오류 글, 관리 패널을 찾은 결과(찾았으면 주소와 판정). 화면 글 검사 밖(UiTextRole.Detail).
        /// 0값 결과(아직 확인 전)도 받는다 — HealthProbe의 주소·원문은 0값에서도 빈 글이다(C3 검토 후속 M6).
        /// </summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/PanelScreens.cs` — `SpeakerModel` 근처:

바꾸기 전:
```csharp
        public static string SpeakerModel => Loc.T("내 목소리 인식 모델", ctx: "관리 패널 화면");
    }
```
바꾼 뒤:
```csharp
        public static string SpeakerModel => Loc.T("내 목소리 인식 모델", ctx: "관리 패널 화면");
        /// <summary>
        /// 홈의 '문제' 카드 머리글(관리 패널 Ui/web/js/tabs/monitoring/problem_card.js — 관리 패널 글 그대로라 합니다체다; 캐릭터 앱 문구는 따옴표로 부른다,
        /// C3 검토 후속 M8). 문구 게이트의 해요체 검사는 이 이름을 근거와 함께 예외로 둔다(scripts/ui/client_copy_gate.json).
        /// </summary>
        public static string ProblemCard => Loc.T("문제가 생겼습니다", ctx: "관리 패널 화면");
    }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs` — `HealthProbe` 근처:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
    /// <summary>
    /// /health 한 번의 결과와 '▸ 자세히'에 보일 원문 — 시도한 주소·응답 코드·전송 오류 글(스펙 §8-2). 0값은 실패이고, 0값에서도 주소·원문은 빈 글이다(C3 검토 후속 M6 —
    /// 확인 전의 0값을 읽으면 null이었다).
    /// </summary>
    public readonly struct HealthProbe
    {
        /// <summary>결과 갈래.</summary>
        public readonly ServerHealthStatus Status;
        /// <summary>응답 코드(응답이 없으면 0).</summary>
        public readonly long Code;
        readonly string _url, _error;

        /// <summary>시도한 주소(/health URL — 접속 코드는 머리글이라 들어 있지 않다). 없으면 "".</summary>
        public string Url => _url ?? "";
        /// <summary>전송 오류·응답 줄의 원문(UnityWebRequest.error 등). 없으면 "".</summary>
        public string Error => _error ?? "";

        /// <summary>필드를 그대로 채운다(null 글은 "").</summary>
        public HealthProbe(ServerHealthStatus status, string url, long code, string error)
        {
            Status = status;
            Code = code;
            _url = url ?? "";
            _error = error ?? "";
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs` — `AutoContinueSec` 근처:

바꾸기 전:
```csharp
        /// <summary>서버 실패 화면에서 자동으로 [서버 없이 시작]하기까지(초) — 메인 씬이 어차피 다시 접속한다. 원인별 버튼·'▸ 자세히'를 누르면 멈춘다(스펙 §8-3).</summary>
        public const float AutoContinueSec = 30f;

        /// <summary>서버가 준비 중일 때 주는 503 본문의 표지 — {"status":"warming_up"}(서버 /health). JSON 키 기준으로 본다(콜론 앞뒤 공백 허용).</summary>
```
바꾼 뒤:
```csharp
        /// <summary>서버 실패 화면에서 자동으로 [서버 없이 시작]하기까지(초) — 메인 씬이 어차피 다시 접속한다. 원인별 버튼·'▸ 자세히'를 누르면 멈춘다(스펙 §8-3).</summary>
        public const float AutoContinueSec = 30f;
        /// <summary>
        /// 먼저 띄워 둔 /health 결과를 그대로 쓸 수 있는 나이(초) — 요청 시간 제한(IntroFlowController.HealthTimeoutSec)과 같다. 업데이트 질문 화면에서 기다린 사이 서버가
        /// 켜졌을 수 있어 그보다 오래된 결과는 버리고 다시 묻는다(C3 검토 후속 M1).
        /// </summary>
        public const float HealthProbeFreshSec = 3f;

        /// <summary>takenAt(초)에 받은 /health 결과를 now(초)에 그대로 써도 되는가 — HealthProbeFreshSec 안이면(시계가 거꾸로 가도 쓴다).</summary>
        public static bool IsProbeFresh(double takenAt, double now) => now - takenAt <= HealthProbeFreshSec;

        /// <summary>서버가 준비 중일 때 주는 503 본문의 표지 — {"status":"warming_up"}(서버 /health). JSON 키 기준으로 본다(콜론 앞뒤 공백 허용).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs` — `IsWellFormedHealthUrl` 근처:

바꾸기 전:
```csharp
        /// 이름을 찾을 수 있는지는 요청이 가린다(주소 못 찾음).
        /// </summary>
        public static bool IsWellFormedHealthUrl(string url)
            => System.Uri.TryCreate(url, System.UriKind.Absolute, out var u) && u.Scheme == System.Uri.UriSchemeHttp && u.Host.Length > 0;
```
바꾼 뒤:
```csharp
        /// 이름을 찾을 수 있는지는 요청이 가린다(주소 못 찾음). 연결할 수 없는 '아무 주소'(0.0.0.0·:: — 서버가 듣는 자리로는 쓰지만 연결 대상은 아니다)도 false
        /// (C3 검토 후속 M8 — Windows는 연결을 거절해 '서버가 꺼져 있어요'로 잘못 보였다).
        /// </summary>
        public static bool IsWellFormedHealthUrl(string url)
            => System.Uri.TryCreate(url, System.UriKind.Absolute, out var u) && u.Scheme == System.Uri.UriSchemeHttp && u.Host.Length > 0
               && !IsUnspecifiedHost(u.Host);

        /// <summary>'아무 주소'(0.0.0.0·::, 대괄호 IPv6 표기 포함)인가.</summary>
        public static bool IsUnspecifiedHost(string host)
        {
            var h = (host ?? "").Trim();
            if (h.Length >= 2 && h[0] == '[' && h[h.Length - 1] == ']') h = h.Substring(1, h.Length - 2);
            return System.Net.IPAddress.TryParse(h, out var a)
                   && (a.Equals(System.Net.IPAddress.Any) || a.Equals(System.Net.IPAddress.IPv6Any));
        }
```

- [ ] **Step 14: 테스트 통과 확인**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Intro.Tests.ServerCauseTests|OpenMascotAI.Intro.Tests.IntroFlowModelTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c4a_t0b.xml", "-logFile", "$Proj\Logs\c4a_t0b.log")
Read-TestRun "$Proj\Logs\c4a_t0b.xml"
Show-CompileErrors "$Proj\Logs\c4a_t0b.log"
```

Expected: `total=128 passed=128 failed=0`(ServerCause 47 + IntroFlowModel 80 + PureUiTextDump 1), `error CS` 없음.

- [ ] **Step 15: 번역 표 — `sync` 한 번, 채움 하나**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +8 −2 → 975개`, `web: +0 −0 → 1702개`(전체 수는 시작 때 표 크기에 따라 다르다 — 더하고 지운 수가 맞으면 된다). 지운 것은 옛 L4 본문("관리 패널 {0}의 '문제' 카드에서 …")·옛 L5 나 본문("캐릭터 앱의 포트 번호가 …") 둘, 더한 것은 아래 채움의 여덟이다. 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c4a_t0b_client.json`(관리 패널 화면 이름 하나에 문맥이 있어 목록 모양이다 — 그 영어는 관리 패널 번역 표의 "Something went wrong"과 글자까지 같아야 한다, 게이트 ④)

```json
[
 {"ko": "관리 패널 {0}의 '{1}' 카드에서 원인과 해결 방법을 확인해 주세요.", "ctx": "", "en": "Check the cause and how to fix it on the '{1}' card on the control panel {0}."},
 {"ko": "관리 패널에서 서버가 켜져 있는지 확인해 주세요", "ctx": "", "en": "Check in the control panel that the server is on"},
 {"ko": "문제가 생겼습니다", "ctx": "관리 패널 화면", "en": "Something went wrong"},
 {"ko": "서버 PC({0})의 관리 패널에서 진행 상황을 확인해 주세요.", "ctx": "", "en": "Check the progress in the control panel on the server PC ({0})."},
 {"ko": "서버 주소와 포트 번호가 관리 패널 '{0}'에 나오는 것과 같은지 확인해 주세요(기본 포트 {1}).", "ctx": "", "en": "Check that the server address and port match what '{0}' shows in the control panel (default port {1})."},
 {"ko": "서버(관리 패널)가 켜져 있는지 확인해 주세요. 관리 패널 {0}에서 서버 상태를 볼 수 있어요.", "ctx": "", "en": "Check that the server (control panel) is on. You can see the server status on the control panel {0}."},
 {"ko": "서버에 연결하지 못했어요", "ctx": "", "en": "Couldn't connect to the server"},
 {"ko": "이 컴퓨터의 서버면 서버 주소 칸을 비워 두고, 다른 PC의 서버면 그 PC 관리 패널의 '{0}'에 나오는 주소를 넣어 주세요.", "ctx": "", "en": "For a server on this computer, leave the server address empty. For a server on another PC, enter the address shown in '{0}' on that PC's control panel."}
]
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c4a_t0b_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `client: 8개 채움`, `[]`, `OK`.

- [ ] **Step 16: 정적 게이트 — 관리 패널 머리글 예외 하나**

```powershell
& $PY scripts/ui/check_client_copy.py
```

Expected: 종료 코드 1 — `새 위반: haeyo|ko|hamnida|관리 패널 화면|문제가 생겼습니다` 한 줄(관리 패널 홈 카드 머리글을 그대로 부르는 화면 이름 — 관리 패널 글이라 합니다체다), `위반 207건 · 기준치 206건 · 예외 0건 · 새 위반 1 · 고쳐짐 0`. 이 이름은 바꿀 수 없으므로(관리 패널의 글과 같아야 게이트 ④를 지난다) 근거와 함께 예외로 둔다. 다른 새 위반(특히 `panel-name|en|…|문제가 생겼습니다` — 채움의 영어가 관리 패널과 다르다)이 있으면 멈추고 고친다.

편집 `scripts/ui/client_copy_gate.json` — 예외 하나(도구가 쓰는 꼴 — 한 칸 들여쓰기):

바꾸기 전:
```json
 "exceptions": [],
```
바꾼 뒤:
```json
 "exceptions": [
  {
   "id": "haeyo|ko|hamnida|관리 패널 화면|문제가 생겼습니다",
   "reason": "관리 패널 홈 '문제' 카드의 머리글을 그대로 부르는 화면 이름(관리 패널 글이라 합니다체 — 문구 게이트 ④가 관리 패널 번역 표와 대조한다, C3 검토 후속 M8)"
  }
 ],
```

```powershell
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: `위반 207건 · 기준치 206건 · 예외 1건 · 새 위반 0 · 고쳐짐 0`(기준치는 그대로 — 이 Task는 옛 위반을 고치지 않는다); `P passed, S skipped`(Task 0 Step 5와 같은 수).

- [ ] **Step 17: 커밋(0b)**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/PanelScreens.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ServerCauseTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "fix(client): 원인 판정·문구 — 관리 패널을 찾지 않은 이 컴퓨터는 '꺼짐'이라 단정하지 않는다(LocalUnchecked — 상태 줄·풍선은 할 일 '관리 패널에서 서버가 켜져 있는지 확인해 주세요'), 0값 /health 결과의 주소·원문은 빈 글('▸ 자세히'), L5 나는 서버 주소와 포트를 함께, 0.0.0.0·::는 주소 형식 원인으로(서버 주소 칸을 비우거나 그 PC의 주소), 다른 PC의 준비 대기 넘김은 그 PC를, L4 카드 이름은 관리 패널 홈 머리글 '문제가 생겼습니다'(PanelScreens.ProblemCard — 게이트 ④, 해요체 예외 하나), /health를 다시 볼지·먼저 받은 결과의 나이 판정, 번역 표 sync — C3 검토 후속 M1·M2·M6·M8, 캐릭터 앱 C4a Task 0

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

#### 0c — 흐름과 연결: 낡은 /health 결과, 켜는 중 화면의 [서버 없이 시작], 메인 화면의 원인 줄, '꺼져 있음' 줄, 잠긴 채 넘겨받기(C3 검토 후속 M1·M2·M3·M5·M10·M11)

시작 화면: 먼저 띄워 둔 /health 결과는 3초(`HealthProbeFreshSec`) 안의 것만 쓰고 그보다 오래되면 다시 묻는다(업데이트 질문 화면에서 기다린 사이 서버가 켜졌을 수 있다), 관리 패널은 '준비됨'인데 닿지 못하면(L5 나) /health를 한 번 더 보고 가른다(M1). 켜는 중 화면의 /health 확인·관리 패널 찾기는 자식 코루틴으로 돌리고 기다리는 동안에도 매 프레임 [서버 없이 시작]을 본다(M3 — 전에는 확인 최대 3초·찾기 포트마다 몇 초가 끝나야 먹었다; 자식은 끊지 않고 결과만 버린다). 다른 PC의 원인 화면 본문은 주소를 받는다(0b). 메인 화면: 붙어 있는 동안 늦게 온 관리 패널 찾기 결과는 받지 않고, 서버 연결 탭이 닫히면 그 탭이 찾은 결과를 버린다(닫힌 동안은 찾지 않아 낡는다 — 원인은 '아직 모름'으로, M2 — 사용자 대신 정한 것: 10초 만료 대신 탭 닫힘). 서버 연결 탭의 '꺼져 있음' 줄은 페이지를 다시 열 때·붙었을 때·배경 찾기가 관리 패널을 찾았을 때 접는다(M5). [서버 주소 바꾸기]·[접속 코드 넣기]로 넘긴 칸은 잠긴 채로 시작했으면 버리지 않고 잠금이 풀릴 때까지 들고 기다렸다가 연다(M10 — 사용자 대신 정한 것: 한 줄 안내보다 단순하고 누른 일을 끝까지 한다; 0.5초마다 잠금을 본다). `GetComponent() ?? AddComponent()`(Unity의 파괴된 오브젝트 판정을 건너뛴다)는 `TryGetComponent`로(M11 — 서버 연결 탭 덧붙임·숨긴 값 알림). `ServerWarmupWait`의 머리 주석을 지금 흐름에 맞춘다.

- [ ] **Step 18: 시작 화면 흐름**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «// -panelports(관리 패널을 찾을 포트 — ControlPan»:

바꾸기 전:
```csharp
// -panelports(관리 패널을 찾을 포트 — ControlPanelFinder). 그때 "[IntroDump] intro/<원인> shown rect=x0,y0,x1,y1" 로그를 남긴다(무인 캡처).
// EN: MonoBehaviour that drives the intro scene as one coroutine (settings → update check → server health → VAD → MainScene).
```
바꾼 뒤:
```csharp
// -panelports(관리 패널을 찾을 포트 — ControlPanelFinder). 그때 "[IntroDump] intro/<원인> shown rect=x0,y0,x1,y1" 로그를 남긴다(무인 캡처).
// C3 검토 후속(캐릭터 앱 C4a Task 0): 먼저 받은 /health 결과는 3초 안의 것만 쓰고 관리 패널이 '준비됨'인데 닿지 못하면 한 번 더 본다(M1), 켜는 중 화면의
// 확인·찾기는 자식 코루틴이라 [서버 없이 시작]이 바로 먹는다(M3), [관리 패널 열기]는 배경 찾기 중에도 받고 늦은 결과는 누른 화면에만(I1·M4).
// EN: MonoBehaviour that drives the intro scene as one coroutine (settings → update check → server health → VAD → MainScene).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «/// UpdateCheck를 재시도하면 Begin()으로 세대가 바뀌어»:

바꾸기 전:
```csharp
        /// UpdateCheck를 재시도하면 Begin()으로 세대가 바뀌어 이전 검사의 늦은 결과는 버려진다(순차 실행과 같은 '업데이트 뒤의 최신 상태').</summary>
        private readonly PrefetchSlot<HealthProbe> _healthPrefetch = new PrefetchSlot<HealthProbe>();

        /// <summary>클릭 투과 게이트가 동작 중인가 — 페이드인 뒤부터(그 전에는 창 스타일을 건드리지 않는다).</summary>
```
바꾼 뒤:
```csharp
        /// UpdateCheck를 재시도하면 Begin()으로 세대가 바뀌어 이전 검사의 늦은 결과는 버려진다(순차 실행과 같은 '업데이트 뒤의 최신 상태').</summary>
        private readonly PrefetchSlot<HealthProbe> _healthPrefetch = new PrefetchSlot<HealthProbe>();
        /// <summary>선행 검사 결과가 들어온 시각(realtimeSinceStartup) — 그보다 HealthProbeFreshSec 넘게 지났으면 다시 묻는다(IntroFlowModel.IsProbeFresh, C3 검토 후속 M1).</summary>
        private float _healthPrefetchAt;

        /// <summary>클릭 투과 게이트가 동작 중인가 — 페이드인 뒤부터(그 전에는 창 스타일을 건드리지 않는다).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «Body = ServerCauseModel.Body(o.Cause),»:

바꾸기 전:
```csharp
                Body = ServerCauseModel.Body(o.Cause),
```
바꾼 뒤:
```csharp
                Body = ServerCauseModel.Body(o.Cause, o.IsLocal, ServerAddress()),   // 다른 PC의 준비 대기 넘김은 그 PC를 말한다(C3 검토 후속 M8)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «StartCoroutine(CheckServerHealth(probe =»:

바꾸기 전:
```csharp
            StartCoroutine(CheckServerHealth(probe => _healthPrefetch.Complete(token, probe)));
```
바꾼 뒤:
```csharp
            StartCoroutine(CheckServerHealth(probe =>
            {
                if (_healthPrefetch.Complete(token, probe)) _healthPrefetchAt = Time.realtimeSinceStartup;   // 이번 세대의 결과만 시각을 남긴다
            }));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «var cause = ServerCauseModel.Decide(loca»:

바꾸기 전:
```csharp
            var cause = ServerCauseModel.Decide(local, probe.Status, panel != null ? panel.Finding : PanelFinding.NotSearched);
            if (!ServerCauseModel.IsWaiting(cause)) { onDone(StepOutcome.ServerFail(cause, local, probe, panel)); yield break; }
```
바꾼 뒤:
```csharp
            var cause = ServerCauseModel.Decide(local, probe.Status, panel != null ? panel.Finding : PanelFinding.NotSearched);
            if (ServerCauseModel.ShouldRecheckHealth(cause))
            {
                // 관리 패널은 '준비됨'인데 닿지 못함(L5 나) — 찾는 사이 서버가 막 준비됐을 수 있다: /health를 한 번 더 보고 다시 가른다(C3 검토 후속 M1)
                Debug.Log("[Intro] 관리 패널은 준비됨인데 닿지 못함 — /health를 한 번 더 본다");
                yield return CheckServerHealth(p => probe = p);
                if (probe.Status == ServerHealthStatus.Ready) { onDone(StepOutcome.Success()); yield break; }
                cause = ServerCauseModel.Decide(local, probe.Status, panel != null ? panel.Finding : PanelFinding.NotSearched);
            }
            if (!ServerCauseModel.IsWaiting(cause)) { onDone(StepOutcome.ServerFail(cause, local, probe, panel)); yield break; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «if (wait.TakeSecondChange(Time.realtimeS»:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
                        TickWarmupTitle(wait, start);   // 멈춘 것이 아님을 초로 보인다
                        yield return null;
                    }
                    // /health 확인과 관리 패널 찾기는 자식 코루틴으로 돌리고 기다리는 동안에도 매 프레임 [서버 없이 시작]을 본다(C3 검토 후속 M3 — 전에는 확인(최대 3초)·
                    // 찾기(포트마다 몇 초)가 끝나야 누른 것이 먹었다). 건너뛰면 자식은 끝까지 돌고 그 결과는 버린다(요청을 중간에 끊으면 정리가 돌지 않는다).
                    bool healthDone = false;
                    var nextProbe = probe;
                    StartCoroutine(CheckServerHealth(p => { nextProbe = p; healthDone = true; }));
                    while (!healthDone)
                    {
                        if (_decision == Decision.Continue) { SkipWarmup(onDone); yield break; }
                        TickWarmupTitle(wait, start);
                        yield return null;
                    }
                    probe = nextProbe;
                    if (local && Time.realtimeSinceStartup >= nextPanel)
                    {
                        nextPanel = Time.realtimeSinceStartup + IntroFlowModel.PanelRecheckSec;
                        bool panelDone = false;
                        var nextPanelResult = panel;
                        StartCoroutine(ControlPanelFinder.Locate(r => { nextPanelResult = r; panelDone = true; }));
                        while (!panelDone)
                        {
                            if (_decision == Decision.Continue) { SkipWarmup(onDone); yield break; }
                            TickWarmupTitle(wait, start);
                            yield return null;
                        }
                        panel = nextPanelResult;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — `TickWarmupTitle` 근처:

바꾸기 전:
```csharp
        }

        /// <summary>선행 결과가 있으면(또는 곧 오면) 그것을 쓰고, 없으면(이 단계 [다시 시도] 등) 직접 검사한다.
        /// 선행 코루틴이 어떤 이유로 죽어 영영 안 오면 요청 타임아웃+여유 뒤 직접 검사로 폴백 — 인트로가 멈추지 않게.</summary>
```
바꾼 뒤:
```csharp
        }

        /// <summary>켜는 중 화면 제목의 초를 지금 시간으로 — 보이는 초가 바뀔 때만 다시 쓴다(ServerWarmupWait.TakeSecondChange).</summary>
        private void TickWarmupTitle(ServerWarmupWait wait, float start)
        {
            if (wait.TakeSecondChange(Time.realtimeSinceStartup - start, out int sec))
                view.SetCauseTitle(IntroFlowModel.WarmingUpText(sec));
        }

        /// <summary>선행 결과가 있으면(또는 곧 오면) 그것을 쓰고, 없으면(이 단계 [다시 시도] 등) 직접 검사한다.
        /// 선행 코루틴이 어떤 이유로 죽어 영영 안 오면 요청 타임아웃+여유 뒤 직접 검사로 폴백 — 인트로가 멈추지 않게.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «if (_healthPrefetch.TryTake(out var pref»:

바꾸기 전:
```csharp
            if (_healthPrefetch.TryTake(out var prefetched)) { onDone(prefetched); yield break; }
```
바꾼 뒤:
```csharp
            // 먼저 받은 결과는 HealthProbeFreshSec 안일 때만 쓴다 — 업데이트 질문 화면에서 기다린 사이 서버가 켜졌을 수 있다(C3 검토 후속 M1)
            if (_healthPrefetch.TryTake(out var prefetched) && IntroFlowModel.IsProbeFresh(_healthPrefetchAt, Time.realtimeSinceStartup))
            { onDone(prefetched); yield break; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerWarmupWait.cs` — «/// 서버 준비 대기(인트로 ServerHealth 단계). 첫 결과가»:

바꾸기 전:
```csharp
    /// 서버 준비 대기(인트로 ServerHealth 단계). 첫 결과가 준비 중일 때만 만든다 — 첫 결과가 연결 실패면 서버가 없는 것이라 바로 실패다.
```
바꾼 뒤:
```csharp
    /// 서버 준비 대기(인트로 ServerHealth 단계). 첫 결과가 준비 중(503)이거나, 응답이 없어도 이 컴퓨터의 관리 패널이 '켜는 중'일 때 만든다(원인이 Starting —
    /// IntroFlowController.WaitForServer). 그 밖의 첫 실패는 기다리지 않고 바로 원인 화면이다(C3 검토 후속 — 옛 설명은 503만 말했다).
```

- [ ] **Step 19: 메인 화면의 원인 줄, 서버 연결 탭, 숨긴 값 알림, 넘겨받기**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Cause.cs` — «// 얻을 수 있는지는 확인하지 못했다(스펙 §15). 붙으면 원인을 비»:

바꾸기 전:
```csharp
// 얻을 수 있는지는 확인하지 못했다(스펙 §15). 붙으면 원인을 비운다(다음에 끊기면 새로 확인한다). [서버 다시 시작] 실패의 '▸ 자세히' 원문도 여기 둔다.
// 메인 스레드에서만 읽고 쓴다(ConnectLoop는 _main 큐로 넘긴다).
```
바꾼 뒤:
```csharp
// 얻을 수 있는지는 확인하지 못했다(스펙 §15). 붙으면 원인을 비운다(다음에 끊기면 새로 확인한다). [서버 다시 시작] 실패의 '▸ 자세히' 원문도 여기 둔다.
// 관리 패널 찾기 결과는 서버 연결 탭이 보이는 동안만 새것이다 — 탭이 닫히면 버리고(ForgetPanelFinding), 붙어 있는 동안 늦게 온 결과는 받지 않는다. 찾지 않았으면
// 원인은 '아직 모름'(ServerCause.LocalUnchecked — 할 일을 말한다)이다(C3 검토 후속 M2 — 전에는 찾지 않아도 "서버가 꺼져 있어요"였고 결과가 낡지 않았다).
// 메인 스레드에서만 읽고 쓴다(ConnectLoop는 _main 큐로 넘긴다).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Cause.cs` — `ForgetPanelFinding` 근처:

바꾸기 전:
```csharp
            if (_panelFinding == finding && _panelUrl == url) return;
            _panelFinding = finding;
            _panelUrl = url;
```
바꾼 뒤:
```csharp
            if (IsOpen) return;   // 붙어 있는 동안 늦게 온 결과 — 다음 끊김의 원인으로 남기지 않는다(C3 검토 후속 M2)
            if (_panelFinding == finding && _panelUrl == url) return;
            _panelFinding = finding;
            _panelUrl = url;
            RecomputeCause();
            if (!IsIntroScene()) RefreshCauseLine();
        }

        /// <summary>
        /// 서버 연결 탭이 닫혔다 — 그 탭이 찾은 관리 패널 결과를 버린다(닫혀 있는 동안은 찾지 않아 낡는다 — C3 검토 후속 M2). 원인은 '아직 모름'으로 돌아가고, 탭을 다시 열면
        /// 바로 찾는다(ServerStatusExtras.OnDisable).
        /// </summary>
        public void ForgetPanelFinding()
        {
            if (_panelFinding == PanelFinding.NotSearched && _panelUrl == null) return;
            _panelFinding = PanelFinding.NotSearched;
            _panelUrl = null;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs` — «// 찾아 ServerClient.NotePanelFinding으로 넘긴»:

바꾸기 전:
```csharp
// 찾아 ServerClient.NotePanelFinding으로 넘긴다(상태 줄·상태등 풍선의 원인이 L2~L5로 바뀐다 — 늘 돌지 않는다, 스펙 §8-4).
```
바꾼 뒤:
```csharp
// 찾아 ServerClient.NotePanelFinding으로 넘긴다(상태 줄·상태등 풍선의 원인이 L2~L5로 바뀐다 — 늘 돌지 않는다, 스펙 §8-4). 페이지가 닫히면 그 결과를 버린다
// (ServerClient.ForgetPanelFinding — 닫힌 동안은 낡는다). '꺼져 있음' 줄은 페이지를 다시 열 때·붙었을 때·배경 찾기가 관리 패널을 찾았을 때 접는다(C3 검토 후속 M2·M5).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs` — «var extras = page.GetComponent<ServerSta»:

바꾸기 전:
```csharp
            var extras = page.GetComponent<ServerStatusExtras>() ?? page.gameObject.AddComponent<ServerStatusExtras>();
```
바꾼 뒤:
```csharp
            // 이미 있으면 그것을 — 'GetComponent() ?? AddComponent()'는 Unity의 파괴된 오브젝트 판정을 건너뛴다(C3 검토 후속 M11)
            if (!page.TryGetComponent(out ServerStatusExtras extras)) extras = page.gameObject.AddComponent<ServerStatusExtras>();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs` — `OnEnable` 근처:

바꾸기 전:
```csharp
        /// <summary>페이지가 다시 보이면 바로 맞추고 바로 찾는다.</summary>
        void OnEnable()
        {
            _nextRefresh = 0f;
            _nextLookup = 0f;
```
바꾼 뒤:
```csharp
        /// <summary>페이지가 다시 보이면 바로 맞추고 바로 찾는다 — 지난번의 '꺼져 있음' 줄은 접는다(다시 누르면 다시 찾는다 — C3 검토 후속 M5).</summary>
        void OnEnable()
        {
            _nextRefresh = 0f;
            _nextLookup = 0f;
            if (_noteRow != null && _noteRow.gameObject.activeSelf) _noteRow.gameObject.SetActive(false);
        }

        /// <summary>페이지가 닫히면 이 탭이 찾은 관리 패널 결과를 버린다 — 닫혀 있는 동안은 찾지 않아 낡는다(C3 검토 후속 M2, ServerClient.ForgetPanelFinding).</summary>
        void OnDisable()
        {
            if (_server != null) _server.ForgetPanelFinding();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs` — «StartCoroutine(ControlPanelFinder.Locate»:

바꾸기 전:
```csharp
                StartCoroutine(ControlPanelFinder.Locate(r => { if (_server != null) _server.NotePanelFinding(r.Finding, r.Url); }));
```
바꾼 뒤:
```csharp
                StartCoroutine(ControlPanelFinder.Locate(r =>
                {
                    if (_server != null) _server.NotePanelFinding(r.Finding, r.Url);
                    if (r.Url != null && _noteRow != null) _noteRow.gameObject.SetActive(false);   // 관리 패널이 켜졌다 — '꺼져 있음' 줄을 접는다(M5)
                }));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs` — «if (!local && _noteRow != null && _noteR»:

바꾸기 전:
```csharp
            if (!local && _noteRow != null && _noteRow.gameObject.activeSelf) _noteRow.gameObject.SetActive(false);
```
바꾼 뒤:
```csharp
            if ((!local || _server.IsConnected) && _noteRow != null && _noteRow.gameObject.activeSelf) _noteRow.gameObject.SetActive(false);   // 다른 PC거나 붙었다(M5)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs` — «var le = row.GetComponent<LayoutElement>»:

바꾸기 전:
```csharp
            var le = row.GetComponent<LayoutElement>() ?? row.gameObject.AddComponent<LayoutElement>();
```
바꾼 뒤:
```csharp
            if (!row.TryGetComponent(out LayoutElement le)) le = row.gameObject.AddComponent<LayoutElement>();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs` — «var notice = pageTr.GetComponent<HiddenV»:

바꾸기 전:
```csharp
                var notice = pageTr.GetComponent<HiddenValuesNotice>() ?? pageTr.gameObject.AddComponent<HiddenValuesNotice>();
```
바꾼 뒤:
```csharp
                // 이미 있으면 그것을 — 'GetComponent() ?? AddComponent()'는 Unity의 파괴된 오브젝트 판정을 건너뛴다(C3 검토 후속 M11)
                if (!pageTr.TryGetComponent(out HiddenValuesNotice notice)) notice = pageTr.gameObject.AddComponent<HiddenValuesNotice>();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs` — «var le = _row.GetComponent<LayoutElement»:

바꾸기 전:
```csharp
            var le = _row.GetComponent<LayoutElement>() ?? _row.gameObject.AddComponent<LayoutElement>();
```
바꾼 뒤:
```csharp
            if (!_row.TryGetComponent(out LayoutElement le)) le = _row.gameObject.AddComponent<LayoutElement>();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Handoff.cs` — «// 잠겨 있으면 열지 않는다(잠금 화면 위에 설정 창을 띄우지 않는다)»:

바꾸기 전:
```csharp
// 잠겨 있으면 열지 않는다(잠금 화면 위에 설정 창을 띄우지 않는다). 검사용 로그 "[Handoff] <칸> shown rect=x0,y0,x1,y1"(설정 창 사각형 — 무인 캡처, -introaction address|code),
```
바꾼 뒤:
```csharp
// 잠긴 채로 시작했으면 풀릴 때까지 칸을 들고 기다렸다가 연다(잠금 화면 위에는 설정 창을 띄우지 않는다 — C3 검토 후속 M10: 전에는 버렸다). 검사용 로그
// "[Handoff] <칸> shown rect=x0,y0,x1,y1"(설정 창 사각형 — 무인 캡처, -introaction address|code),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Handoff.cs` — `HandoffDelaySec` 근처:

바꾸기 전:
```csharp
        /// <summary>부팅 잠금 판정과 첫 레이아웃을 기다리는 시간(초).</summary>
        const float HandoffDelaySec = 1f;

        /// <summary>넘겨받은 칸이 있으면 한 번 꺼내 비우고(다시 올린 씬에서 또 열지 않게) 잠시 뒤 설정 창을 연다 — Install 끝.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>부팅 잠금 판정과 첫 레이아웃을 기다리는 시간(초).</summary>
        const float HandoffDelaySec = 1f;
        /// <summary>잠금이 풀렸는지 보는 간격(초).</summary>
        const float LockPollSec = 0.5f;

        /// <summary>지금 잠겨 있는가(잠금 화면이 떠 있다 — locking.lockingOn).</summary>
        static bool IsLocked() => SettingsService.Current != null && SettingsService.Current.locking.lockingOn;

        /// <summary>넘겨받은 칸이 있으면 한 번 꺼내 비우고(다시 올린 씬에서 또 열지 않게) 잠시 뒤 설정 창을 연다 — Install 끝.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Handoff.cs` — `OpenHandoffSoon` 근처:

바꾸기 전:
```csharp
        /// <summary>HandoffDelaySec 뒤 잠겨 있지 않으면 '서버 연결' 탭의 그 칸에 커서를 두고, 창이 자리를 잡으면 사각형을 남긴다.</summary>
        static IEnumerator OpenHandoffSoon(GameManager gm, SettingController settingCtrl, RectTransform settingRt, SettingsHandoff target)
        {
            yield return new WaitForSecondsRealtime(HandoffDelaySec);
            if (settingCtrl == null) yield break;
            if (SettingsService.Current != null && SettingsService.Current.locking.lockingOn)
            { Debug.Log("[Handoff] 잠긴 채로 시작 — 설정 창을 열지 않는다: " + target); yield break; }
```
바꾼 뒤:
```csharp
        /// <summary>HandoffDelaySec 뒤(잠겨 있으면 풀린 뒤) '서버 연결' 탭의 그 칸에 커서를 두고, 창이 자리를 잡으면 사각형을 남긴다.</summary>
        static IEnumerator OpenHandoffSoon(GameManager gm, SettingController settingCtrl, RectTransform settingRt, SettingsHandoff target)
        {
            yield return new WaitForSecondsRealtime(HandoffDelaySec);
            if (settingCtrl == null) yield break;
            if (IsLocked())
            {
                Debug.Log("[Handoff] 잠긴 채로 시작 — 잠금을 풀면 연다: " + target);
                while (IsLocked())
                {
                    yield return new WaitForSecondsRealtime(LockPollSec);
                    if (settingCtrl == null) yield break;
                }
            }
```

- [ ] **Step 20: 컴파일 확인**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Intro.Tests.ServerWarmupWaitTests|OpenMascotAI.Intro.Tests.ServerCauseTests", "-testResults", "$Proj\Logs\c4a_t0c.xml", "-logFile", "$Proj\Logs\c4a_t0c.log")
Read-TestRun "$Proj\Logs\c4a_t0c.xml"
Show-CompileErrors "$Proj\Logs\c4a_t0c.log"
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `total=59 passed=59 failed=0`(ServerWarmupWait 12 + ServerCause 47), `error CS` 없음(시작 화면·서버 클라이언트·서버 연결 탭·숨긴 값 알림·넘겨받기가 컴파일된다); `client: +0 −0`(새 화면 글 없음 — 로그 글뿐); `OK`; `위반 207건 · 기준치 206건 · 예외 1건 · 새 위반 0 · 고쳐짐 0`.

- [ ] **Step 21: 커밋(0c)**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerWarmupWait.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Cause.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Handoff.cs
git status --short
git commit -m "fix(client): 시작 화면은 3초보다 오래된 선행 /health 결과를 버리고 관리 패널이 준비됨인데 닿지 못하면 /health를 한 번 더 본다, 켜는 중 화면의 확인·찾기는 자식 코루틴이라 [서버 없이 시작]이 바로 먹는다, 메인 화면은 붙은 뒤 늦게 온 관리 패널 결과를 받지 않고 서버 연결 탭이 닫히면 그 결과를 버린다, '꺼져 있음' 줄은 다시 열 때·붙었을 때·관리 패널을 찾았을 때 접는다, 잠긴 채로 시작해도 넘겨받은 칸을 잠금이 풀리면 연다, TryGetComponent — C3 검토 후속 M1·M2·M3·M5·M10·M11, 캐릭터 앱 C4a Task 0

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

#### 0d — 관리 패널 계약 대조를 스냅샷 칸·램프 낱말까지(C3 검토 후속 M7)

`scripts/ui/test_client_panel_contract.py`는 창 제목·포트·시간·overall 낱말만 서버 원문과 견줬다. 캐릭터 앱의 판정(`Intro/Model/ControlPanelState`)이 읽는 status 칸(overall·in·llm·tts·asr·running·error_hint·diagnosis)이 감독자 스냅샷(`Core/manager/supervisor.py` `snapshot()` — 서비스 램프는 `_service` 사전째)에 있는지, 판정이 견주는 램프 낱말(running(ready)·booting·error)을 감독자가 내는지(`_set_service(_quiet)`·`self._service[…] =`)도 본다. 서버 파일은 읽기만 한다. 지금 원문에 맞는 대조라 처음부터 통과한다(드리프트를 잡는지는 계획 검증 기록 — 칸·낱말 하나를 바꾸면 둘 다 실패).

- [ ] **Step 22: 대조 테스트 더하기**

편집 `scripts/ui/test_client_panel_contract.py` — «# Core/manager/supervisor*.py(overall 값)»:

바꾸기 전:
```python
# Core/manager/supervisor*.py(overall 값)와 대조한다. 서버 쪽을 바꾸면 이 테스트가 캐릭터 앱도 보게 한다(서버 파일은 읽기만 한다).
```
바꾼 뒤:
```python
# Core/manager/supervisor*.py(overall 값)와 대조한다. 판정이 읽는 status 칸(overall·in·llm·tts·asr·running·error_hint·diagnosis)이 감독자 스냅샷(snapshot())에
# 있는지, 판정이 견주는 램프 낱말(running(ready)·booting·error)을 감독자가 내는지도 본다(C3 검토 후속 M7). 서버 쪽을 바꾸면 이 테스트가 캐릭터 앱도 보게 한다
# (서버 파일은 읽기만 한다).
```

편집 `scripts/ui/test_client_panel_contract.py` — «+ ", ".join(sorted(emitted - words)))»:

바꾸기 전:
```python
                              + ", ".join(sorted(emitted - words)))
```
바꾼 뒤:
```python
                              + ", ".join(sorted(emitted - words)))


def _client_status_keys(cs: str) -> set:
    """ControlPanelState.TryParse가 status(감독자 스냅샷)에서 읽는 칸 이름."""
    body = re.search(r"public static bool TryParse\(.*?\n        \}", cs, re.S)
    assert body, "ControlPanelState.TryParse를 찾지 못했다"
    keys = set(re.findall(r'(?:StringOf|BoolOf)\(s,\s*"([^"]+)"\)', body.group(0)))
    keys |= set(re.findall(r's\.TryGetValue\("([^"]+)"', body.group(0)))
    return keys


def test_status_keys_the_client_reads_are_in_the_supervisor_snapshot():
    keys = _client_status_keys(CLIENT.read_text(encoding="utf-8"))
    assert {"overall", "in", "llm", "tts", "asr", "running", "error_hint", "diagnosis"} <= keys, keys
    src = (SUPERVISOR_DIR / "supervisor.py").read_text(encoding="utf-8")
    snap = re.search(r"def snapshot\(self\)[^\n]*\n(.*?)\n    def ", src, re.S)
    assert snap, "감독자 snapshot()을 찾지 못했다"
    emitted = set(re.findall(r'"([a-z_]+)":', snap.group(1)))
    if "**self._service" in snap.group(1):   # 서비스별 램프 칸은 _service 사전째 펼친다
        service = re.search(r"self\._service\s*=\s*\{([^}]*)\}", src)
        assert service, "감독자 _service 초기값을 찾지 못했다"
        emitted |= set(re.findall(r'"([a-z_]+)":', service.group(1)))
    assert keys <= emitted, "캐릭터 앱이 읽는 status 칸이 감독자 스냅샷에 없다: " + ", ".join(sorted(keys - emitted))


def test_lamp_words_the_client_compares_are_emitted_by_the_supervisor():
    cs = CLIENT.read_text(encoding="utf-8")
    rules = cs.split("// ── 작은 JSON 읽기")[0]   # 판정(Classify·Launching·IsProblem) — JSON 읽기의 "true"·"null"은 빼고
    overall = set(re.findall(r'"([^"]+)"', re.search(r"KnownOverall\s*=\s*\{([^}]*)\}", rules).group(1)))
    compared = set(re.findall(r'==\s*"([^"]+)"', rules)) - overall   # in·llm·tts·asr 램프 낱말(overall 낱말은 위 테스트가 본다)
    assert {"running(ready)", "booting", "error"} <= compared, compared
    emitted = set()
    for path in SUPERVISOR_DIR.glob("supervisor*.py"):
        text = path.read_text(encoding="utf-8")
        emitted |= set(re.findall(r'_set_service(?:_quiet)?\(\s*"\w+"\s*,\s*"([^"]+)"', text))
        emitted |= set(re.findall(r'self\._service\["\w+"\]\s*=\s*\(?"([^"]+)"', text))
    assert compared <= emitted, "캐릭터 앱이 견주는 램프 낱말을 감독자가 내지 않는다: " + ", ".join(sorted(compared - emitted))
```

- [ ] **Step 23: 실행**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY -m pytest scripts/ui/test_client_panel_contract.py -q -p no:cacheprovider
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: `5 passed`(옛 셋 + 새 둘); `P+2 passed, S skipped`.

- [ ] **Step 24: 커밋(0d)**

```bash
git add scripts/ui/test_client_panel_contract.py
git status --short
git commit -m "test(ui): 관리 패널 계약 대조에 판정이 읽는 status 칸(감독자 snapshot — _service 램프 포함)과 판정이 견주는 램프 낱말(running(ready)·booting·error)을 더한다 — C3 검토 후속 M7, 캐릭터 앱 C4a Task 0

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

#### Task 0 끝 확인 — 여기서 멈춰 검토를 받아도 된다

- [ ] **Step 25: EditMode 전체·게이트**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c4a_t0_full.xml", "-logFile", "$Proj\Logs\c4a_t0_full.log")
Read-TestRun "$Proj\Logs\c4a_t0_full.xml"
Show-CompileErrors "$Proj\Logs\c4a_t0_full.log"
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
& $PY scripts/ui/check_client_copy.py
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
```

Expected: `total=B+11`(C3 끝이 3479면 3490), `failed=1`(Step 4와 같은 `OrtUnityEnvTest.GetOrtLibPathExists`만), `error CS` 없음; `P+2 passed, S skipped`; `위반 207건 · 기준치 206건 · 예외 1건 · 새 위반 0 · 고쳐짐 0`; 관리 패널 정적 테스트 Step 5와 같은 수.

- [ ] **Step 26: Win64 빌드(스크래치 사본 → 스크래치 빌드 폴더)**

빌드 출력도 짧은 정션으로(IL2CPP 산출물 경로 260자). 확인용 빌드의 제품 이름은 `Sync-Scratch`가 사본에서만 `OpenMascotAI C4a Check`로 바꿔 둔다(exe 이름은 그대로 `OpenMascotAI.exe`).

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Select-String -Path "$Proj\ProjectSettings\ProjectSettings.asset" -Pattern "^  productName:"
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$Tmp\omac4b", "-logFile", "$Proj\Logs\c4a_t0_build.log") -TimeoutMin 60
Select-String -Path "$Proj\Logs\c4a_t0_build.log" -Pattern "\[PlayerBuild\]"
Show-CompileErrors "$Proj\Logs\c4a_t0_build.log"
```

Expected: `productName: OpenMascotAI C4a Check`, `[PlayerBuild] Succeeded errors=0 …`, `error CS` 없음. 빌드 폴더 `<스크래치>\c4abuild`에 `OpenMascotAI.exe`가 있다.

- [ ] **Step 27: 실빌드 준비 — 확인, 변수, 가짜 서버**

먼저 확인한다: ① 사용자의 캐릭터 앱이 켜져 있지 않아야 한다 — `Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Select-Object Id, Path`에 `c4abuild`가 아닌 경로가 보이면 멈추고 사용자에게 잠시 꺼 달라고 보고한다(사용자 앱을 대신 끄지 않는다). ② 스크래치 포트 47545·47990~47993을 다른 프로그램이 쓰지 않는다: `Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue`가 비어 있어야 한다(무엇이 있으면 멈추고 보고한다 — 그 프로그램을 끄지 않는다). 확인용 빌드는 서버 포트 47545(`c4arun.py`의 기본)·관리 패널 포트 47990~47993(`-panelports`)만 본다 — 사용자의 서버·관리 패널은 켜져 있어도 건드리지 않는다. 무인 확인은 [관리 패널 열기]·[서버 없이 시작]을 누르지 않는다(사용자 실측 점검표). 앱은 바탕화면 위에 1~2분씩 뜬다(누르지 않는다). `-uitextdump`가 있으면 시작 화면이 `[IntroDump] intro/<원인> shown rect=…` 한 줄을 남겨 `shown`이 하나 센다.

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $B = "<스크래치>\c4abuild"; $O = "<스크래치>\c4aout"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
function Start-Fake([string[]]$FakeArgs) { Start-Process -FilePath $PY -ArgumentList (@("<스크래치>\c4afake.py") + $FakeArgs) -PassThru -WindowStyle Hidden }
$PP = @("-panelports", "47990-47993")
```

- [ ] **Step 28: 실빌드 — C3 검토 후속**

```powershell
$f = Start-Fake @("--panel-port", "47990", "--panel", "ready")
& $PY "<스크래치>\c4arun.py" $B $O t0_L5b --expect 1 --seconds 90 --log-has "[Intro] 관리 패널은 준비됨인데 닿지 못함 — /health를 한 번 더 본다" "원인 화면 — LocalReadyUnreachable" -- -uitextdump "$O\t0_L5b.json" @PP
Stop-Process -Id $f.Id
& $PY "<스크래치>\c4acheck.py" $R "$O\t0_L5b.json" --where-has "intro/LocalReadyUnreachable=서버 주소와 포트 번호가 관리 패널 '기기 연결'에 나오는 것과 같은지"
$f = Start-Fake @("--panel-port", "47990", "--panel", "failed")
& $PY "<스크래치>\c4arun.py" $B $O t0_L4 --expect 1 --seconds 90 --log-has "원인 화면 — LocalFailed" -- -uitextdump "$O\t0_L4.json" @PP
Stop-Process -Id $f.Id
& $PY "<스크래치>\c4acheck.py" $R "$O\t0_L4.json" --where-has "intro/LocalFailed='문제가 생겼습니다' 카드에서"
& $PY "<스크래치>\c4arun.py" $B $O t0_any --set server.ip=s:0.0.0.0 --expect 1 --seconds 90 --log-has "원인 화면 — AddressInvalid (BadAddress" -- -uitextdump "$O\t0_any.json" @PP
& $PY "<스크래치>\c4acheck.py" $R "$O\t0_any.json" --where-has "intro/AddressInvalid=서버 주소 칸을 비워 두고" --zero intro
& $PY "<스크래치>\c4arun.py" $B $O t0_lock --set locking.lockingOn=true --seconds 45 --log-has "[Handoff] 잠긴 채로 시작 — 잠금을 풀면 연다: ServerAddress" --log-lacks "[Handoff] ServerAddress shown" -- -uitextdump "$O\t0_lock.json" @PP -introaction address
& $PY "<스크래치>\c4arun.py" $B $O t0_tab --expect 4 --seconds 150 -- -uitextdump "$O\t0_tab.json" @PP -settingstab "Server,Server,Server" -settingstabdelay 6 -settingstabstep 6
(Select-String -Path "$O\t0_tab.log" -Pattern "[ControlPanel] 못 찾음" -SimpleMatch).Count
& $PY "<스크래치>\c4acheck.py" $R "$O\t0_tab.json" --where-has "settings/Monitoring=연결 끊김 — 서버가 꺼져 있어요"
```

Expected: 다섯 실행 모두 `Exception 줄 0개`·종료 코드 0, c4acheck 넷 모두 종료 코드 0. `t0_L5b` — 가짜 관리 패널이 '준비됨'인데 서버 포트가 닫혀 있다: 로그에 "/health를 한 번 더 본다" 한 줄 뒤 원인 화면 L5 나, 본문이 주소와 포트를 함께 말한다. `t0_L4` — 본문의 카드 이름이 관리 패널 머리글 그대로. `t0_any` — 서버 주소 0.0.0.0은 요청 없이 주소 형식 원인(괄호 안 첫 낱말 `BadAddress`), 본문이 "서버 주소 칸을 비워 두고 …", 시작 화면 글의 금지어 0건('127.0.0.1'·'0.0.0.0'을 화면에 쓰지 않는다 — 주소는 '▸ 자세히'에만). `t0_lock` — 45초 동안 돈다(시작 화면 L1에서 1초 뒤 [서버 주소 바꾸기]를 대신 누르고 메인 화면이 잠긴 채로 뜬다 — `shown` 1개), 잠긴 채로 시작하면 넘겨받은 칸을 들고 기다린다는 로그가 있고 설정 창은 열리지 않는다(풀면 열리는지는 사용자 점검표). `t0_tab` — `shown 4개`(시작 화면 L1 + 서버 연결 탭 셋, 탭이 보이는 동안 5초마다 관리 패널을 찾는다), 둘째 줄의 수가 `1`(같은 찾기 결과 "못 찾음"은 처음 한 번만 로그에 — 시작 화면의 찾기 포함; 그 뒤는 자세한 로그로만), 상태 줄 "연결 끊김 — 서버가 꺼져 있어요"(탭이 찾아 관리 패널 없음 — L1).

- [ ] **Step 29: 실빌드 '전' 세트 — 캐릭터·그래픽 탭 글 쏟기·캡처(C4a 바꾸기 전)**

같은 빌드로 C4a가 바꿀 두 탭의 지금 모습을 남긴다. 확인용 설정은 서버 포트 47545(아무도 듣지 않는다)라 시작 화면이 원인 화면 '서버가 꺼져 있어요'(C3 — L1)를 보이다 30초 뒤 스스로 넘어가고, 그 뒤 설정 창이 캐릭터 탭(위·가운데·아래)·그래픽 탭(위·아래)을 차례로 연다.

```powershell
$TABS = @("-settingstab", "Live2D,Live2Dm,Live2Db,Graphic,Graphicb", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$W = "$O\before"
& $PY "<스크래치>\c4arun.py" $B $W simple_ko --shots --expect 6 --seconds 150 -- -uitextdump "$W\simple_ko.json" @PP @TABS
& $PY "<스크래치>\c4arun.py" $B $W simple_en --shots --expect 6 --seconds 150 -- -uilang en -uitextdump "$W\simple_en.json" @PP @TABS
& $PY "<스크래치>\c4arun.py" $B $W adv_ko --shots --expect 6 --seconds 150 -- -uiview advanced -uitextdump "$W\adv_ko.json" @PP @TABS
foreach ($n in "simple_ko", "simple_en", "adv_ko") { & $PY "<스크래치>\c4acheck.py" $R "$W\$n.json" --where settings/Menu settings/Graphic }
```

Expected: 세 실행 모두 `shown 6개`(시작 화면 1 + 설정 창 5)·`Exception 줄 0개`, c4acheck 셋 모두 종료 코드 0(표지 없는 줄 0). 금지어 위반은 기준이라 실패로 세지 않는다 — 자리별 수를 보고에 적는다: C2 끝의 실빌드 글 쏟기와 같다면(C3와 그 검토 후속은 두 탭을 바꾸지 않았다) 기본 보기 한국어 `settings/Menu` 1(`'매핑 편집'`)·`settings/Graphic` 7(화면 품질 선택지 VeryLow…Custom — 규칙 `g-preset-names-ko`), 영어 `settings/Graphic` 2(VeryLow·VeryHigh — `g-preset-names-en`). `<스크래치>\c4aout\before\`의 그림(`simple_ko_02_settingstab_Live2D.png` 꼴 — 창 사각형만)은 Task 7에서 '후'와 나란히 본다.

- [ ] **Step 30: 정리**

가짜 서버가 남았으면 끄고(명령 줄에 `c4afake.py`가 든 파이썬만), 스크래치 빌드만 끈다(경로로 골라 사용자 앱을 끄지 않게):

```powershell
Get-CimInstance Win32_Process -Filter "Name = 'python.exe'" | Where-Object { $_.CommandLine -like "*c4afake.py*" } | ForEach-Object { Stop-Process -Id $_.ProcessId }
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c4abuild*" } | Stop-Process
Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue
```

Expected: 마지막 줄이 비어 있다. 빌드 폴더의 확인용 `settings.json`(잠금 켬이 남는다)은 Task 7 끝에 지운다. 손으로 눌러 봐야 하는 C3 검토 후속(배경 찾기 중 [관리 패널 열기], 켜는 중 화면의 [서버 없이 시작], 상태등 풍선의 '아직 모름' 줄, 잠금을 풀면 열리는 넘겨받은 칸)은 Task 7 Step 4의 사용자 실측 점검표 1~4에 있다. **여기까지가 Task 0이다** — C3 검토 후속만 따로 내보내려면 이 상태에서 멈춘다.

---

### Task 1: 순수 쪽 값 글·보임 규칙·안내 글 — 크기 %·fps·'직접 설정' 안내 보임·캐릭터 탭 안내 줄·대화 기록 창 이름

화면에 붙이기 전에 엔진 없이 시험할 수 있는 것을 먼저 만든다(스펙 §10-4). ① 크기 칸 값(스펙 §3-1): 지금 `SideBarManager`는 슬라이더 자리(0~1)에 100을 곱해 원본 크기(배율 1)를 "25%"쯤으로 보인다 — 실제 배율의 백분율 `ScaleMath.PercentLabel(factor)`("100%", 30%~300%로 자름, NaN은 100%). ② 최대 프레임 값(§3-2·§5-1 숫자에는 단위): `GraphicsRules.FpsLabel(t)` = "60fps"(단위는 번역하지 않는다). ③ 그래픽 탭 '직접 설정' 안내 두 줄의 보임(§3-2): 기본 보기 + 직접 설정이면 "세부 값은 고급 설정에서 바꿀 수 있어요", 고급 보기 + 직접 설정이 아니면 "세부 값은 화면 품질이 '직접 설정'일 때만 바꿀 수 있어요" — `SettingsViewRules.CustomDetailsHintVisible`·`CustomOnlyNoteVisible`. ④ 캐릭터 탭 맨 위 안내 줄 글(§3-1): C3의 원인 문구 표(`ServerCauseModel`)에 "이름·성격·목소리는 서버에서 정해요."와 다른 PC일 때의 두 문장(그 뒤에 C3의 "서버 PC({0})의 관리 패널에서 바꿀 수 있어요.")을 더한다. ⑤ 대화 기록 창의 말한 사람 이름(§5-5): 서버가 캐릭터 이름을 아직 주지 않았거나 기본 이름 그대로면 기본 이름을 번역해 보인다(영어 "Lucia Valentine" — 번역 표에 이미 있다), 다른 이름은 사용자 데이터라 그대로 — 새 `Layout/ChatSpeakerName`(값 `voice.callName`·말풍선 대사는 그대로). 순수 모델 글 내보내기(스펙 §10-1 가)에 안내 줄 글·이름 폴백을 더한다. 화면에 붙이는 것은 Task 4·5.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/ChatSpeakerName.cs` (+ `.meta`)
- Modify: `…/Layout/ScaleMath.cs`, `…/Settings/GraphicsRules.cs`, `…/Settings/SettingsViewRules.cs`, `…/Intro/Model/ServerCause.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/ChatSpeakerNameTests.cs` (+ `.meta`), `…/Layout/ScaleMathTests.cs`, `…/Settings/GraphicsRulesTests.cs`, `…/Settings/SettingsViewRulesTests.cs`, `…/Intro/ServerCauseTests.cs`, `…/UiText/PureUiTextDumpTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/ScaleMathTests.cs` — `PreserveFoot_KeepsFootWorldPositionFixed` 근처:

바꾸기 전:
```csharp
        [Test]
        public void PreserveFoot_KeepsFootWorldPositionFixed()
```
바꾼 뒤:
```csharp
        [Test]
        public void PercentLabel_ShowsTheRealFactor_NotTheSliderPosition()
        {
            // 스펙 2026-10-16 character-app-ui §3-1 — 모델 원본 크기(배율 1)는 슬라이더 자리(약 26%)가 아니라 "100%"
            Assert.That(ScaleMath.PercentLabel(1f), Is.EqualTo("100%"));
            Assert.That(ScaleMath.PercentLabel(ScaleMath.SliderToFactor(ScaleMath.FactorToSlider(1f))), Is.EqualTo("100%"), "슬라이더를 거쳐도 같다");
            Assert.That(ScaleMath.PercentLabel(ScaleMath.MinFactor), Is.EqualTo("30%"));
            Assert.That(ScaleMath.PercentLabel(ScaleMath.MaxFactor), Is.EqualTo("300%"));
            Assert.That(ScaleMath.PercentLabel(1.234f), Is.EqualTo("123%"), "반올림한 정수");
        }

        [Test]
        public void PercentLabel_ClampsOutOfRange_AndTreatsNaNAsOriginalSize()
        {
            Assert.That(ScaleMath.PercentLabel(5f), Is.EqualTo("300%"));
            Assert.That(ScaleMath.PercentLabel(0.05f), Is.EqualTo("30%"));
            Assert.That(ScaleMath.PercentLabel(float.NaN), Is.EqualTo("100%"));
        }

        [Test]
        public void PreserveFoot_KeepsFootWorldPositionFixed()
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/GraphicsRulesTests.cs` — `PostProcessLayerNeeded_OnlyForPostProcessAa` 근처:

바꾸기 전:
```csharp
        [Test]
        public void PostProcessLayerNeeded_OnlyForPostProcessAa()
```
바꾼 뒤:
```csharp
        [Test]
        public void FpsLabel_PutsTheUnitOnTheTargetFps()
        {
            // 스펙 2026-10-16 character-app-ui §3-2 — 최대 프레임 "60fps"(숫자에는 단위)
            Assert.AreEqual("60fps", GraphicsRules.FpsLabel(GraphicsRules.DefaultFrameLimit01));
            Assert.AreEqual("30fps", GraphicsRules.FpsLabel(0f));
            Assert.AreEqual("300fps", GraphicsRules.FpsLabel(1f));
            Assert.AreEqual("300fps", GraphicsRules.FpsLabel(7f), "슬라이더 밖은 자른다(TargetFps)");
        }

        [Test]
        public void PostProcessLayerNeeded_OnlyForPostProcessAa()
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsViewRulesTests.cs` — «// 버튼과 그 바로 앞 구분선이 함께 숨으며 다른 칸은 그대로, 끄는데»:

바꾸기 전:
```csharp
// 버튼과 그 바로 앞 구분선이 함께 숨으며 다른 칸은 그대로, 끄는데 숨은 탭을 보던 중이면 캐릭터 탭으로, "고급" 소제목은 뒤 줄이 하나라도 보일 때만.
```
바꾼 뒤:
```csharp
// 버튼과 그 바로 앞 구분선이 함께 숨으며 다른 칸은 그대로, 끄는데 숨은 탭을 보던 중이면 캐릭터 탭으로, "고급" 소제목은 뒤 줄이 하나라도 보일 때만,
// 그래픽 탭 '직접 설정' 안내 두 줄은 보기 × 직접 설정 여부로(캐릭터 앱 C4a).
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsViewRulesTests.cs` — `CustomDetailsHintVisible_OnlyInTheSimpleViewWithCustom` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        // 그래픽 탭 '직접 설정' 안내 두 줄(캐릭터 앱 C4a, 스펙 §3-2) — 기본 보기 + 직접 설정이면 "고급에서 바꿀 수 있어요", 고급 보기 + 직접 설정 아님이면 "직접 설정일 때만"
        [TestCase(false, true, true)]
        [TestCase(false, false, false)]
        [TestCase(true, true, false)]
        [TestCase(true, false, false)]
        public void CustomDetailsHintVisible_OnlyInTheSimpleViewWithCustom(bool advanced, bool custom, bool shown)
        {
            Assert.That(SettingsViewRules.CustomDetailsHintVisible(advanced, custom), Is.EqualTo(shown));
        }

        [TestCase(true, false, true)]
        [TestCase(true, true, false)]
        [TestCase(false, false, false)]
        [TestCase(false, true, false)]
        public void CustomOnlyNoteVisible_OnlyInTheAdvancedViewWithoutCustom(bool advanced, bool custom, bool shown)
        {
            Assert.That(SettingsViewRules.CustomOnlyNoteVisible(advanced, custom), Is.EqualTo(shown));
        }
    }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ServerCauseTests.cs` — `Detail_CarriesTheRawFacts_ForTheDetailsFold` 근처:

바꾸기 전:
```csharp
        [Test]
        public void Detail_CarriesTheRawFacts_ForTheDetailsFold()
```
바꾼 뒤:
```csharp
        [Test]
        public void CharacterTabHint_SaysWhereTheCharacterIsSet()
        {
            // 스펙 §3-1(캐릭터 앱 C4a) — 이 컴퓨터면 글 + [관리 패널 열기], 다른 PC면 버튼 없이 그 PC의 관리 패널을 말한다
            Assert.That(ServerCauseModel.CharacterTabHint, Is.EqualTo("이름·성격·목소리는 서버에서 정해요."));
            Assert.That(ServerCauseModel.CharacterTabRemoteHint(" 192.0.2.10 "),
                Is.EqualTo("이름·성격·목소리는 서버에서 정해요. 서버 PC(192.0.2.10)의 관리 패널에서 바꿀 수 있어요."));
        }

        [Test]
        public void Detail_CarriesTheRawFacts_ForTheDetailsFold()
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/ChatSpeakerNameTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Layout/ChatSpeakerNameTests.cs
// 대화 기록 창 어시스턴트 이름(Layout/ChatSpeakerName, 스펙 2026-10-16 character-app-ui §5-5 — 캐릭터 앱 C4a) — 비었거나 기본 이름이면 기본 이름(영어 화면은
// 번역 "Lucia Valentine"), 그 밖의 이름은 사용자 데이터라 그대로.
// EN: Assistant display name — the default name is translated, other names are shown as given.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout.Tests
{
    public class ChatSpeakerNameTests
    {
        [TearDown]
        public void TearDown() => Loc.ResetForTests();

        [Test]
        public void EmptyOrDefaultName_ShowsTheDefaultName()
        {
            Assert.That(ChatSpeakerName.Assistant(null), Is.EqualTo("루시아 발렌타인"));
            Assert.That(ChatSpeakerName.Assistant("   "), Is.EqualTo("루시아 발렌타인"));
            Assert.That(ChatSpeakerName.Assistant(" 루시아 발렌타인 "), Is.EqualTo("루시아 발렌타인"));
        }

        [Test]
        public void OtherNames_AreUserData_ShownAsGiven()
        {
            Assert.That(ChatSpeakerName.Assistant(" 히요리 "), Is.EqualTo("히요리"));
        }

        [Test]
        public void EnglishScreen_TranslatesOnlyTheDefaultName()
        {
            Assert.That(Loc.Init(Loc.English, "{\"entries\":[{\"ko\":\"루시아 발렌타인\",\"en\":\"Lucia Valentine\",\"ctx\":\"\"}]}"), Is.True);   // loc-ignore — 테스트 표
            Assert.That(ChatSpeakerName.Assistant(""), Is.EqualTo("Lucia Valentine"));
            Assert.That(ChatSpeakerName.Assistant("루시아 발렌타인"), Is.EqualTo("Lucia Valentine"), "서버가 기본 이름을 그대로 준 경우");
            Assert.That(ChatSpeakerName.Assistant("히요리"), Is.EqualTo("히요리"));
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/ChatSpeakerNameTests.cs.meta`

```text
fileFormatVersion: 2
guid: 19d44cfd4480430ebb43585c1e4d60bd
```

순수 모델 글 내보내기에 안내 줄 글(이 컴퓨터·다른 PC)과 이름 폴백을 더한다:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «// 접속 코드 안내, 대화 실패·새 대화·캡처·단축키 안내, 설정 창 »:

바꾸기 전:
```csharp
// 접속 코드 안내, 대화 실패·새 대화·캡처·단축키 안내, 설정 창 폴백 안내·숨긴 값 알림 이름. 이 테스트는 모으기만 한다(검사는 파이썬 검사기 —
```
바꾼 뒤:
```csharp
// 접속 코드 안내, 대화 실패·새 대화·대화 기록 창 이름 폴백·캡처·단축키 안내, 설정 창 폴백 안내·숨긴 값 알림 이름·캐릭터 탭 안내 줄. 이 테스트는 모으기만 한다(검사는 파이썬 검사기 —
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «Add("settings", ServerCauseModel.LocalPa»:

바꾸기 전:
```csharp
            Add("settings", ServerCauseModel.LocalPanelHint);
            Add("settings", ServerCauseModel.RemotePanelHint("192.0.2.10"));

            // ── 업데이트 창(시작 화면)·업데이트 탭 ──
```
바꾼 뒤:
```csharp
            Add("settings", ServerCauseModel.LocalPanelHint);
            Add("settings", ServerCauseModel.RemotePanelHint("192.0.2.10"));
            // ── 캐릭터 탭 맨 위 안내 줄(스펙 §3-1, 캐릭터 앱 C4a) ──
            Add("settings", ServerCauseModel.CharacterTabHint);
            Add("settings", ServerCauseModel.CharacterTabRemoteHint("192.0.2.10"));

            // ── 업데이트 창(시작 화면)·업데이트 탭 ──
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «Add("chat", Loc.T(NewConversationRequest»:

바꾸기 전:
```csharp
            Add("chat", Loc.T(NewConversationRequest.ConfirmOk));
            Add("chat", Loc.T(NewConversationRequest.ConfirmCancel));

            // ── 캡처·단축키 안내 ──
```
바꾼 뒤:
```csharp
            Add("chat", Loc.T(NewConversationRequest.ConfirmOk));
            Add("chat", Loc.T(NewConversationRequest.ConfirmCancel));
            Add("chat", ChatSpeakerName.Assistant(""));   // 대화 기록 창 말한 사람 이름 폴백(스펙 §5-5 — 영어 화면 "Lucia Valentine", 캐릭터 앱 C4a)

            // ── 캡처·단축키 안내 ──
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.ScaleMathTests|OpenMascotAI.Settings.Tests.GraphicsRulesTests|OpenMascotAI.Settings.Tests.SettingsViewRulesTests|OpenMascotAI.Intro.Tests.ServerCauseTests|OpenMascotAI.Layout.Tests.ChatSpeakerNameTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c4a_t1_red.xml", "-logFile", "$Proj\Logs\c4a_t1_red.log")
Show-CompileErrors "$Proj\Logs\c4a_t1_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0117`(`'ScaleMath'에는 'PercentLabel'에 대한 정의가 포함되어 있지 않습니다.` 꼴 — `'GraphicsRules'`의 `'FpsLabel'`, `'SettingsViewRules'`의 `'CustomDetailsHintVisible'`·`'CustomOnlyNoteVisible'`, `'ServerCauseModel'`의 `'CharacterTabHint'`·`'CharacterTabRemoteHint'`)와 `CS0103`(`'ChatSpeakerName' 이름이 현재 컨텍스트에 없습니다.`). 컴파일러가 첫 오류 묶음(어셈블리 하나)에서 멈추면 다른 이름은 나오지 않을 수 있다 — 위 이름 가운데 하나 이상이 나오고 다른 까닭의 오류가 없으면 된다. (로그에는 같은 오류가 두 벌 — 앞 벌은 글자가 깨진다.)

- [ ] **Step 3: 구현**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/ScaleMath.cs` — «// 캐릭터 배율(factor) 계산 — 슬라이더 환산·휠 곱셈·구 저장»:

바꾸기 전:
```csharp
// 캐릭터 배율(factor) 계산 — 슬라이더 환산·휠 곱셈·구 저장값 이관·발밑 고정 피벗 보정. 순수 함수.
```
바꾼 뒤:
```csharp
// 캐릭터 배율(factor) 계산 — 슬라이더 환산·휠 곱셈·구 저장값 이관·발밑 고정 피벗 보정·크기 칸 값 글(실제 배율 %). 순수 함수.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/ScaleMath.cs` — `PercentLabel` 근처:

바꾸기 전:
```csharp
        /// <summary>
        /// 휠 델타를 곱셈식으로 적용. 휠 이벤트마다 해당 이벤트의 델타로 호출하고
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 설정 창 크기 칸의 값 글(스펙 2026-10-16 character-app-ui §3-1) — 슬라이더 자리(0~100%)가 아니라 실제 배율의 백분율. 배율을 [MinFactor, MaxFactor]로
        /// 자르고 반올림한 정수 + "%"(모델 원본 크기 1 = "100%", NaN은 1로 본다). GUI/SideBarManager가 슬라이더·Ctrl+휠 두 길에서 같은 글을 쓴다.
        /// </summary>
        public static string PercentLabel(float factor)
        {
            if (float.IsNaN(factor)) factor = 1f;
            return Mathf.RoundToInt(ClampFactor(factor) * 100f).ToString(System.Globalization.CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>
        /// 휠 델타를 곱셈식으로 적용. 휠 이벤트마다 해당 이벤트의 델타로 호출하고
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/GraphicsRules.cs` — `FrameLimitFor` 근처:

바꾸기 전:
```csharp
            => Mathf.RoundToInt(Mathf.Lerp(MinFps, MaxFps, Mathf.Clamp01(t)));

        /// <summary>fps → 프레임 제한 슬라이더 값(TargetFps의 역함수, 0~1로 자른다).</summary>
        public static float FrameLimitFor(int fps)
```
바꾼 뒤:
```csharp
            => Mathf.RoundToInt(Mathf.Lerp(MinFps, MaxFps, Mathf.Clamp01(t)));

        /// <summary>
        /// 그래픽 탭 '최대 프레임' 칸의 값 글 — 목표 fps에 단위를 붙인다("60fps", 스펙 2026-10-16 character-app-ui §3-2·§5-1 숫자에는 단위). 단위는 번역하지 않는다.
        /// GUI/SideBarManager가 쓴다.
        /// </summary>
        public static string FpsLabel(float t)
            => TargetFps(t).ToString(System.Globalization.CultureInfo.InvariantCulture) + "fps";

        /// <summary>fps → 프레임 제한 슬라이더 값(TargetFps의 역함수, 0~1로 자른다).</summary>
        public static float FrameLimitFor(int fps)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsViewRules.cs` — «// 상황으로 모두 숨으면 소제목도 숨는다 — 대기 모션을 끄면 반응 카»:

바꾸기 전:
```csharp
// 상황으로 모두 숨으면 소제목도 숨는다 — 대기 모션을 끄면 반응 카드의 무작위·고정 칸이 다 숨는다). 씬에서 찾고 SetActive 하는 쪽은
// GUI/SettingsUi/SettingsViewFilter. EditMode SettingsViewRulesTests가 순서와 경우를 고정한다.
```
바꾼 뒤:
```csharp
// 상황으로 모두 숨으면 소제목도 숨는다 — 대기 모션을 끄면 반응 카드의 무작위·고정 칸이 다 숨는다), 그래픽 탭 '직접 설정' 안내 두 줄이 보일지(캐릭터 앱 C4a).
// 씬에서 찾고 SetActive 하는 쪽은 GUI/SettingsUi/SettingsViewFilter·GraphicsCustomNotes. EditMode SettingsViewRulesTests가 순서와 경우를 고정한다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsViewRules.cs` — `CustomDetailsHintVisible` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        /// <summary>
        /// 그래픽 탭 기본 보기의 '직접 설정' 안내 줄("세부 값은 고급 설정에서 바꿀 수 있어요" [보기] — 스펙 §3-2)이 보일지 — 고급을 끈 보기에서 화면 품질이
        /// '직접 설정'일 때만(세부 값이 쓰이는데 그 칸들이 고급이라 숨어 있다).
        /// </summary>
        public static bool CustomDetailsHintVisible(bool advanced, bool custom) => !advanced && custom;

        /// <summary>
        /// 그래픽 탭 고급 보기의 안내 줄("세부 값은 화면 품질이 '직접 설정'일 때만 바꿀 수 있어요…" [직접 설정으로 바꾸기] — 스펙 §3-2)이 보일지 — 고급을 켠 보기에서
        /// 화면 품질이 '직접 설정'이 아닐 때만(세부 칸이 흐려진 까닭을 알린다).
        /// </summary>
        public static bool CustomOnlyNoteVisible(bool advanced, bool custom) => advanced && !custom;
    }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs` — `CharacterTabHint` 근처:

바꾸기 전:
```csharp
        /// <summary>
        /// '▸ 자세히'에 펼칠 원문 — 시도한 주소, 결과(응답 코드 또는 갈래 이름), 원문 오류 글, 관리 패널을 찾은 결과(찾았으면 주소와 판정). 화면 글 검사 밖(UiTextRole.Detail).
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 캐릭터 탭 맨 위 안내 줄(스펙 §3-1, 캐릭터 앱 C4a — 공통 §3 "캐릭터가 누구인지는 서버에") — 서버가 이 컴퓨터면 이 글 옆에 [관리 패널 열기].
        /// </summary>
        public static string CharacterTabHint => Loc.T("이름·성격·목소리는 서버에서 정해요.");

        /// <summary>캐릭터 탭 안내 줄 — 서버가 다른 PC일 때(버튼 없이 두 문장: 안내 + 그 PC의 관리 패널).</summary>
        public static string CharacterTabRemoteHint(string address) => CharacterTabHint + " " + RemotePanelHint(address);

        /// <summary>
        /// '▸ 자세히'에 펼칠 원문 — 시도한 주소, 결과(응답 코드 또는 갈래 이름), 원문 오류 글, 관리 패널을 찾은 결과(찾았으면 주소와 판정). 화면 글 검사 밖(UiTextRole.Detail).
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/ChatSpeakerName.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Layout/ChatSpeakerName.cs
// 대화 기록 창 어시스턴트 행의 이름(스펙 2026-10-16 character-app-ui §5-5, 캐릭터 앱 C4a) — 서버가 준 캐릭터 이름(voice.callName)이 비었거나 기본 캐릭터 이름
// 그대로면 기본 이름을 번역해 보인다(영어 화면 "Lucia Valentine" — 관리 패널의 영어 캐릭터 이름 "Lucia"와 같은 캐릭터). 그 밖의 이름(서버에서 바꾼 이름)은
// 사용자 데이터라 그대로다. 값(voice.callName — 이름 부르기 매칭에 쓰인다)·한국어 이름·말풍선 대사는 바꾸지 않는다(공통 설계 §10). 순수 — EditMode ChatSpeakerNameTests.
// 부르는 곳: GUI/Log/LogController.Rows(어시스턴트 행).
// EN: Assistant name in the chat history window — the default character name is translated (English "Lucia Valentine"); any other
//     name given by the server is user data and shown as is. The stored value and the balloon lines stay untouched.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout
{
    /// <summary>대화 기록 창 어시스턴트 행 이름(순수).</summary>
    public static class ChatSpeakerName
    {
        /// <summary>
        /// 기본 캐릭터 이름 — Settings/AppSettings의 voice.callName 기본값·Settings/LegacyMigration의 기본값과 같은 글(그쪽은 저장값이라 번역하지 않는다).
        /// </summary>
        public const string DefaultCharacterName = "루시아 발렌타인";   // loc-key — 표시할 때 Loc.T(영어 "Lucia Valentine")

        /// <summary>어시스턴트 행 이름 — 비었거나(앞뒤 공백 무시) 기본 이름 그대로면 기본 이름의 번역, 아니면 받은 이름(앞뒤 공백만 뗀다).</summary>
        public static string Assistant(string callName)
        {
            var name = (callName ?? "").Trim();
            return name.Length == 0 || name == DefaultCharacterName ? Loc.T(DefaultCharacterName) : name;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/ChatSpeakerName.cs.meta`

```text
fileFormatVersion: 2
guid: 6d712ea3dc534fa8b4c2b8f55d5dad19
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.ScaleMathTests|OpenMascotAI.Settings.Tests.GraphicsRulesTests|OpenMascotAI.Settings.Tests.SettingsViewRulesTests|OpenMascotAI.Intro.Tests.ServerCauseTests|OpenMascotAI.Layout.Tests.ChatSpeakerNameTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c4a_t1.xml", "-logFile", "$Proj\Logs\c4a_t1.log")
Read-TestRun "$Proj\Logs\c4a_t1.xml"
Show-CompileErrors "$Proj\Logs\c4a_t1.log"
```

Expected: `total=93 passed=93 failed=0`(ScaleMath 10 + GraphicsRules 18 + SettingsViewRules 13 + ServerCause 48 + ChatSpeakerName 3 + PureUiTextDump 1), `error CS` 없음.

- [ ] **Step 5: 번역 표 — `sync` 한 번, 채움 하나**

새 글은 안내 줄 첫 문장 하나다(이름 폴백 "루시아 발렌타인"은 번역 표에 이미 있다 — 영어 "Lucia Valentine"):

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +1 −0 → 976개`, `web: +0 −0 → 1702개`(전체 수는 시작 때 표 크기에 따라 다르다 — 더하고 지운 수가 맞으면 된다). 더한 것은 아래 채움의 한 항목이다. 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c4a_t1_client.json`

```json
{
 "이름·성격·목소리는 서버에서 정해요.": "The name, personality and voice are set on the server."
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c4a_t1_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 1개 채움`, `[]`, `OK`, `위반 207건 · 기준치 206건 · 예외 1건 · 새 위반 0 · 고쳐짐 0`(Task 0과 같다 — 이 Task는 옛 문구를 고치지 않는다 — 새 글이 금지어·합니다체에 걸리지 않는다).

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/ChatSpeakerName.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/ChatSpeakerName.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/ScaleMath.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/GraphicsRules.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsViewRules.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/ChatSpeakerNameTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/ChatSpeakerNameTests.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Layout/ScaleMathTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/GraphicsRulesTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsViewRulesTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ServerCauseTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json
git status --short
git commit -m "feat(client): 캐릭터·그래픽 탭 순수 쪽 — 크기 칸 값은 실제 배율(ScaleMath.PercentLabel — 원본 100%), 최대 프레임 값에 단위(GraphicsRules.FpsLabel — 60fps), 그래픽 탭 '직접 설정' 안내 두 줄의 보임(SettingsViewRules), 캐릭터 탭 안내 줄 글(ServerCauseModel.CharacterTabHint·CharacterTabRemoteHint), 대화 기록 창 이름 폴백 번역(Layout/ChatSpeakerName — 영어 Lucia Valentine), 순수 글 내보내기 — 스펙 2026-10-16 character-app-ui §3-1·§3-2·§5-5, 캐릭터 앱 C4a

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---

### Task 2: 캐릭터 카드 문구를 순수 모델로 — 삭제·처음 상태로 되돌리기 확인, 실패 알림(제목·본문·자세히), 가져오기·불러오기 이유 해요체, '생각 중'

스펙 §3-1·§5-1·§5-2: 오류는 "무슨 일인지. 무엇을 하면 되는지." + '▸ 자세히'(원문·경로는 여기에만). 지금 캐릭터 카드는 실패 알림 제목에 "가져오기 실패"·"재로드 실패", 본문에 라이브러리의 원문("model3.json을 해석할 수 없습니다." — 개발 파일 이름·합니다체)을 그대로 쓴다. 문구를 `Characters/Ui/CharacterUiModel`에 모은다(EditMode가 본다 — 런타임 배선은 Task 4): [삭제] 자리 버튼 글(기본 캐릭터면 [처음 상태로 되돌리기])·확인 줄 글(무엇이 사라지는지 + 되돌릴 수 있는지 — 공통 §5-4)·확인 버튼 글, 실패 알림 `CardFailure`(가져오기·바꾸기·그림 품질 다시 불러오기·처음 상태로 되돌리기·지우기 전 기본 캐릭터로 바꾸기·지우기)마다 제목 = 하려던 일(버튼 이름과 같은 말)·본문 = 쉬운 말 한두 문장·자세히 = 이유 원문, 부팅 때 캐릭터를 하나도 불러오지 못한 알림 본문(고치는 버튼 이름 [처음 상태로 되돌리기]), 파일 고르기 창 제목·필터(번역하는 것은 "캐릭터 파일"뿐 — 확장자 목록은 운영체제 창이 읽는 필터 문법이라 번역 표 밖에 둔다; 옛 통째 키는 개발 파일 이름 규칙에 걸렸다). 가져오기에서 파일 종류가 틀렸을 때의 이유(`CharacterLibrary.WrongFileTypeMessage` — "Live2D 캐릭터 파일(model3)이나 VRM 파일을 골라 주세요.")는 그 자체가 할 일이라 본문으로 쓰고 자세히에 또 쓰지 않는다. 라이브러리·호스트·로더·감정 이미지 저장소의 이유 글은 '▸ 자세히'로 가므로 원문(파일 이름·경로)을 두되 해요체로 바꾼다("moc3 파일이 없어요: {0}", "알 수 없는 감정 칸이에요: {0}" — '슬롯'은 금지어). 감정 칸 이름 '생각중' → '생각 중'(표정·모션 창과 같은 이름). `ManifestSaveFailedMessage`·진단 꼬리는 표정·모션 창 쪽 글이라 C8 몫이다.

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs`, `…/Characters/CharacterLibrary.cs`, `…/Characters/CharacterHost.cs`, `…/Characters/CharacterLoader.cs`, `…/Characters/Vrm/VrmCharacterLoader.cs`, `…/Characters/CharacterEmotionImageStore.cs`, `…/Characters/EmotionImageSlots.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs`, `…/Characters/EmotionImageSlotsTests.cs`, `…/Characters/CharacterEmotionImageStoreTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs` — `DeleteButtonAndConfirm_SayWhatIsLost` 근처:

바꾸기 전:
```csharp
                CharacterUiModel.YawRange, 1e-5f);
        }
```
바꾼 뒤:
```csharp
                CharacterUiModel.YawRange, 1e-5f);
        }

        // ── 캐릭터 카드 문구(스펙 2026-10-16 character-app-ui §3-1·§5-2, 캐릭터 앱 C4a) ──
        [Test]
        public void DeleteButtonAndConfirm_SayWhatIsLost()
        {
            Assert.AreEqual("처음 상태로 되돌리기", CharacterUiModel.DeleteButtonLabel(true));
            Assert.AreEqual("삭제", CharacterUiModel.DeleteButtonLabel(false));
            Assert.AreEqual("기본 캐릭터를 처음 받은 상태로 되돌릴까요? 바꾼 표정·모션 설정이 사라져요.", CharacterUiModel.ConfirmText(true, "루시아"));
            Assert.AreEqual("'히요리' 캐릭터를 지울까요? 캐릭터 폴더가 통째로 지워지고 되돌릴 수 없어요.", CharacterUiModel.ConfirmText(false, "히요리"));
            Assert.AreEqual("되돌리기", CharacterUiModel.ConfirmOkLabel(true));
            Assert.AreEqual("삭제", CharacterUiModel.ConfirmOkLabel(false));
        }

        [Test]
        public void ImportFailure_WrongFileIsTheBody_OtherReasonsGoToDetails()
        {
            var wrong = CharacterLibrary.WrongFileTypeMessage;
            Assert.AreEqual("Live2D 캐릭터 파일(model3)이나 VRM 파일을 골라 주세요.", wrong);
            Assert.AreEqual(wrong, CharacterUiModel.FailureBody(CharacterUiModel.CardFailure.Import, wrong));
            Assert.AreEqual("", CharacterUiModel.FailureDetail(CharacterUiModel.CardFailure.Import, wrong), "본문으로 쓴 이유는 자세히에 또 쓰지 않는다");
            Assert.AreEqual("캐릭터 파일을 읽지 못했어요.", CharacterUiModel.FailureBody(CharacterUiModel.CardFailure.Import, "moc3 파일이 없어요: a.moc3"));
            Assert.AreEqual("moc3 파일이 없어요: a.moc3", CharacterUiModel.FailureDetail(CharacterUiModel.CardFailure.Import, "moc3 파일이 없어요: a.moc3"));
        }

        [Test]
        public void EveryCardFailure_HasATitleAndAPoliteBody_AndKeepsTheReasonForDetails()
        {
            foreach (CharacterUiModel.CardFailure f in System.Enum.GetValues(typeof(CharacterUiModel.CardFailure)))
            {
                Assert.That(CharacterUiModel.FailureTitle(f), Is.Not.Empty, f.ToString());
                var body = CharacterUiModel.FailureBody(f, "x");
                Assert.That(body, Is.Not.Empty.And.Not.EqualTo("x"), f + " — 본문은 이유 원문이 아니다");
                Assert.That(body, Does.EndWith("요."), f + " — 해요체");
                Assert.AreEqual("x", CharacterUiModel.FailureDetail(f, "x"), f.ToString());
                Assert.AreEqual("", CharacterUiModel.FailureDetail(f, null), f.ToString());
            }
            Assert.AreEqual("캐릭터 가져오기", CharacterUiModel.FailureTitle(CharacterUiModel.CardFailure.Import), "버튼 이름과 같은 말");
            Assert.AreEqual("처음 상태로 되돌리기", CharacterUiModel.FailureTitle(CharacterUiModel.CardFailure.Restore));
        }

        [Test]
        public void ImportDialogFilter_KeepsThePatterns_AndBootAlertNamesTheNewButton()
        {
            var filter = CharacterUiModel.ImportDialogFilter;
            StringAssert.Contains("*.model3.json;*.vrm", filter);
            Assert.AreEqual(6, filter.Split('|').Length, "운영체제 파일 고르기 창의 필터 꼴 — 설명|패턴 세 쌍");
            Assert.That(CharacterUiModel.ImportDialogTitle, Is.Not.Empty);
            StringAssert.Contains("[처음 상태로 되돌리기]", CharacterUiModel.BootLoadFailedBody);
            StringAssert.DoesNotContain("니다", CharacterUiModel.BootLoadFailedBody);
        }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/EmotionImageSlotsTests.cs` — «Assert.AreEqual("생각중", EmotionImageSlots»:

바꾸기 전:
```csharp
            Assert.AreEqual("생각중", EmotionImageSlots.Label("Loading"));
```
바꾼 뒤:
```csharp
            Assert.AreEqual("생각 중", EmotionImageSlots.Label("Loading"), "표정·모션 창과 같은 이름(스펙 2026-10-16 character-app-ui §3-1)");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterEmotionImageStoreTests.cs` — «StringAssert.Contains("찾을 수 없습니다", err);»:

바꾸기 전:
```csharp
            StringAssert.Contains("찾을 수 없습니다", err);
            Assert.IsFalse(CharacterEmotionImageStore.Assign(_charDir, "Bogus", MakeSrc("y.png"), out _, out err));
            StringAssert.Contains("슬롯", err);
```
바꾼 뒤:
```csharp
            StringAssert.Contains("찾을 수 없어요", err);
            Assert.IsFalse(CharacterEmotionImageStore.Assign(_charDir, "Bogus", MakeSrc("y.png"), out _, out err));
            StringAssert.Contains("감정 칸", err);
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Characters.Tests.CharacterUiModelTests|OpenMascotAI.Characters.Tests.EmotionImageSlotsTests|OpenMascotAI.Characters.Tests.CharacterEmotionImageStoreTests", "-testResults", "$Proj\Logs\c4a_t2_red.xml", "-logFile", "$Proj\Logs\c4a_t2_red.log")
Show-CompileErrors "$Proj\Logs\c4a_t2_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0117`(`'CharacterUiModel'에는 'DeleteButtonLabel'에 대한 정의가 포함되어 있지 않습니다.` 꼴 — `'ConfirmText'`·`'ConfirmOkLabel'`·`'FailureBody'`·`'ImportDialogFilter'`…, `'CharacterLibrary'`의 `'WrongFileTypeMessage'`)·`CS0426`(`'CardFailure'` 형식 이름이 `'CharacterUiModel'` 형식에 없습니다). 첫 오류 묶음에서 멈추면 일부 이름만 나온다. 감정 칸·감정 이미지 저장소 테스트의 바뀐 글('생각 중'·'찾을 수 없어요'·'감정 칸')은 컴파일이 막혀 아직 돌지 않는다(Step 4에서 본다).

- [ ] **Step 3: 구현**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs` — «// 진단 텍스트 조립, 모션 체크리스트 후보/내장 키/프리셋 일괄 선택»:

바꾸기 전:
```csharp
// 진단 텍스트 조립, 모션 체크리스트 후보/내장 키/프리셋 일괄 선택. Unity 위젯을 모르므로 EditMode 테스트가 덮는다.
```
바꾼 뒤:
```csharp
// 진단 텍스트 조립, 모션 체크리스트 후보/내장 키/프리셋 일괄 선택, 캐릭터 카드 문구(삭제·되돌리기 확인·실패 알림 — 캐릭터 앱 C4a). Unity 위젯을 모르므로 EditMode 테스트가 덮는다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs` — `StatusText` 근처:

바꾸기 전:
```csharp
        public static string StatusText(bool loading, string error) => loading ? LoadingLabel : (error ?? "");

        /// <summary>진단 텍스트(재빌드 구획 없는 판): 경고 → 로드 진단. 비면 "(진단 없음)".</summary>
        public static string BuildDiagnosticsText(CharacterEntry entry, IEnumerable<string> diagnostics)
```
바꾼 뒤:
```csharp
        public static string StatusText(bool loading, string error) => loading ? LoadingLabel : (error ?? "");

        // ── 캐릭터 카드 문구(스펙 2026-10-16 character-app-ui §3-1·§5-2, 캐릭터 앱 C4a) — 해요체, 무슨 일인지 + 할 일, 원문(이유·경로)은 '▸ 자세히' ──
        /// <summary>[캐릭터 가져오기] 파일 고르기 창 제목.</summary>
        public static string ImportDialogTitle => Loc.T("캐릭터 파일 고르기");

        /// <summary>
        /// [캐릭터 가져오기] 파일 고르기 창의 확장자 필터("설명|패턴" 세 쌍) — 번역하는 것은 첫 설명 "캐릭터 파일"뿐이다. 확장자 목록은 필터 문법(운영체제 창이 읽는다)이라
        /// 번역표에 두지 않는다(캐릭터 앱 C4a — 옛 통째 키는 개발 파일 이름 규칙에 걸렸다).
        /// </summary>
        public static string ImportDialogFilter => Loc.T("캐릭터 파일") + FilterPatterns;

        /// <summary>필터의 번역하지 않는 부분 — 첫 설명 뒤 확장자, 그 뒤 Live2D·VRM 두 쌍(제품 이름이라 그대로).</summary>
        const string FilterPatterns = " (*.model3.json;*.vrm)|*.model3.json;*.vrm|Live2D (*.model3.json)|*.model3.json|VRM (*.vrm)|*.vrm";

        /// <summary>[삭제] 자리 버튼 글 — 기본 캐릭터는 지우지 않고 처음 받은 상태로 되돌린다.</summary>
        public static string DeleteButtonLabel(bool isDefault) => isDefault ? Loc.T("처음 상태로 되돌리기") : Loc.T("삭제");

        /// <summary>[삭제]·[처음 상태로 되돌리기]를 누르면 카드 안에 펼쳐지는 확인 줄의 글 — 무엇이 사라지는지 + 되돌릴 수 있는지(공통 §5-4).</summary>
        public static string ConfirmText(bool isDefault, string displayName)
            => isDefault
                ? Loc.T("기본 캐릭터를 처음 받은 상태로 되돌릴까요? 바꾼 표정·모션 설정이 사라져요.")
                : Loc.F("'{0}' 캐릭터를 지울까요? 캐릭터 폴더가 통째로 지워지고 되돌릴 수 없어요.", displayName ?? "");

        /// <summary>확인 줄의 실행 버튼 글 — 동사, 짧게(확인 줄 버튼은 베이크 때 정한 좁은 폭이다).</summary>
        public static string ConfirmOkLabel(bool isDefault) => isDefault ? Loc.T("되돌리기") : Loc.T("삭제");

        /// <summary>부팅 때 캐릭터를 하나도 불러오지 못했을 때의 알림 본문(GUI/Bootstrap — 제목 "캐릭터") — 고치는 버튼 이름을 화면 그대로 쓴다.</summary>
        public static string BootLoadFailedBody => Loc.T("캐릭터를 불러오지 못했어요. 설정 창 '캐릭터' 탭에서 [처음 상태로 되돌리기]를 눌러 주세요.");

        /// <summary>캐릭터 카드가 실패를 알리는 곳(GUI/CharacterUi/CharacterAlert — 제목 = 하려던 일, 본문 = 무슨 일인지 + 할 일, 이유 원문 = '▸ 자세히').</summary>
        public enum CardFailure
        {
            /// <summary>[캐릭터 가져오기].</summary>
            Import,
            /// <summary>캐릭터 고르기(바꾸기).</summary>
            Switch,
            /// <summary>그림 품질을 바꾼 뒤 다시 불러오기.</summary>
            Reload,
            /// <summary>[처음 상태로 되돌리기](기본 캐릭터).</summary>
            Restore,
            /// <summary>[삭제] 전에 기본 캐릭터로 바꾸기.</summary>
            DeleteSwitch,
            /// <summary>[삭제] — 캐릭터 폴더 지우기.</summary>
            Delete,
        }

        /// <summary>실패 알림 제목 — 하려던 일(버튼·칸 이름과 같은 말).</summary>
        public static string FailureTitle(CardFailure f)
        {
            switch (f)
            {
                case CardFailure.Import: return Loc.T("캐릭터 가져오기");
                case CardFailure.Switch: return Loc.T("캐릭터 바꾸기");
                case CardFailure.Reload: return Loc.T("캐릭터 그림 품질");
                case CardFailure.Restore: return Loc.T("처음 상태로 되돌리기");
                default: return Loc.T("캐릭터 지우기");
            }
        }

        /// <summary>
        /// 실패 알림 본문 — 무슨 일인지 + 할 일(한두 문장). 가져오기에서 파일 종류가 틀렸으면 그 이유(CharacterLibrary.WrongFileTypeMessage)가 곧 할 일이라 본문으로 쓴다.
        /// </summary>
        public static string FailureBody(CardFailure f, string reason)
        {
            switch (f)
            {
                case CardFailure.Import:
                    return reason == CharacterLibrary.WrongFileTypeMessage ? reason : Loc.T("캐릭터 파일을 읽지 못했어요.");
                case CardFailure.Switch: return Loc.T("그 캐릭터를 불러오지 못했어요. 다른 캐릭터를 골라 보세요.");
                case CardFailure.Reload: return Loc.T("바꾼 그림 품질로 다시 불러오지 못했어요.");
                case CardFailure.Restore: return Loc.T("기본 캐릭터를 처음 상태로 되돌리지 못했어요.");
                case CardFailure.DeleteSwitch: return Loc.T("기본 캐릭터로 바꾸지 못해 캐릭터를 지우지 않았어요.");
                default: return Loc.T("캐릭터 폴더를 지우지 못했어요. 다른 프로그램이 그 폴더를 쓰고 있지 않은지 확인해 주세요.");
            }
        }

        /// <summary>실패 알림의 '▸ 자세히' 글 — 이유 원문(파일·경로 포함). 본문으로 쓴 이유(파일 종류)와 이유가 없으면 "".</summary>
        public static string FailureDetail(CardFailure f, string reason)
        {
            if (string.IsNullOrEmpty(reason)) return "";
            return f == CardFailure.Import && reason == CharacterLibrary.WrongFileTypeMessage ? "" : reason;
        }

        /// <summary>진단 텍스트(재빌드 구획 없는 판): 경고 → 로드 진단. 비면 "(진단 없음)".</summary>
        public static string BuildDiagnosticsText(CharacterEntry entry, IEnumerable<string> diagnostics)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLibrary.cs` — «/// <summary>기본 캐릭터를 동봉 원본으로 되돌린다 — 런타임 »:

바꾸기 전:
```csharp
        /// <summary>기본 캐릭터를 동봉 원본으로 되돌린다 — 런타임 사본을 지우고 다시 복사(설정창 "기본 캐릭터 복원").</summary>
```
바꾼 뒤:
```csharp
        /// <summary>기본 캐릭터를 동봉 원본으로 되돌린다 — 런타임 사본을 지우고 다시 복사(설정 창 [처음 상태로 되돌리기]).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLibrary.cs` — `WrongFileTypeMessage` 근처:

바꾸기 전:
```csharp
        // ── 가져오기 / 삭제 ──────────────────────────────────────────────────
        /// <summary>검증 → 복사 → 마무리를 그대로 이어 붙인 동기 가져오기(동작은 분할 전과 동일).</summary>
```
바꾼 뒤:
```csharp
        // ── 가져오기 / 삭제 ──────────────────────────────────────────────────
        /// <summary>
        /// 가져올 파일이 Live2D(model3)·VRM이 아닐 때의 이유 — 그 자체가 사용자에게 보일 할 일이라 캐릭터 카드가 '▸ 자세히'로 접지 않고 본문으로 쓴다
        /// (Characters/Ui/CharacterUiModel.FailureBody, 스펙 2026-10-16 character-app-ui §5-2 — 캐릭터 앱 C4a). 다른 이유(해요체)는 '▸ 자세히'로 간다.
        /// </summary>
        public static string WrongFileTypeMessage => Loc.T("Live2D 캐릭터 파일(model3)이나 VRM 파일을 골라 주세요.");

        /// <summary>검증 → 복사 → 마무리를 그대로 이어 붙인 동기 가져오기(동작은 분할 전과 동일).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLibrary.cs` — «if (string.IsNullOrEmpty(model3Path) || »:

바꾸기 전:
```csharp
            if (string.IsNullOrEmpty(model3Path) || !File.Exists(model3Path)) { error = Loc.F("model3.json 파일이 없습니다: {0}", model3Path); return false; }
            if (!model3Path.EndsWith(".model3.json", StringComparison.OrdinalIgnoreCase)) { error = Loc.T("*.model3.json 파일을 선택하세요."); return false; }
            var srcDir = Path.GetDirectoryName(Path.GetFullPath(model3Path));
            if (CharacterPaths.IsInside(RuntimeRoot, srcDir)) { error = Loc.T("이미 캐릭터 폴더 안에 있는 모델입니다."); return false; }
            // srcDir이 RuntimeRoot의 상위(조상) 폴더인 경우도 막는다 — 이 방향을 허용하면 RuntimeRoot 자신을
            // 자기 안에 복사하려는 셈이 된다. 위 검사와 상호 배타적으로 반대 방향을 막는다.
            if (CharacterPaths.IsInside(srcDir, RuntimeRoot)) { error = Loc.T("캐릭터 폴더의 상위 폴더는 가져올 수 없습니다."); return false; }

            var info = Model3Reader.FromFile(model3Path);
            if (info == null) { error = Loc.T("model3.json을 해석할 수 없습니다."); return false; }

            if (string.IsNullOrEmpty(info.Moc)) { error = Loc.F("moc3 파일이 없습니다: {0}", info.Moc); return false; }
            if (!IsSelfContained(srcDir, info.Moc)) { error = Loc.F("모델 파일이 폴더 밖을 참조합니다(자기완결 폴더만 가져올 수 있음): {0}", info.Moc); return false; }
            if (!File.Exists(Path.Combine(srcDir, info.Moc))) { error = Loc.F("moc3 파일이 없습니다: {0}", info.Moc); return false; }

            foreach (var t in info.Textures)
            {
                if (!IsSelfContained(srcDir, t)) { error = Loc.F("모델 파일이 폴더 밖을 참조합니다(자기완결 폴더만 가져올 수 있음): {0}", t); return false; }
                if (!File.Exists(Path.Combine(srcDir, t))) { error = Loc.F("텍스처 파일이 없습니다: {0}", t); return false; }
            }

            var baseName = CharacterPaths.SafeFolderName(Path.GetFileName(srcDir));
            var id = baseName; int n = 2;
            while (Directory.Exists(DirOf(id))) id = baseName + "_" + n++;
            var dst = DirOf(id);
            if (!CharacterPaths.IsInside(RuntimeRoot, dst)) { error = Loc.T("대상 경로가 캐릭터 폴더 밖입니다."); return false; }
```
바꾼 뒤:
```csharp
            if (string.IsNullOrEmpty(model3Path) || !File.Exists(model3Path)) { error = Loc.F("고른 파일이 없어요: {0}", model3Path); return false; }
            if (!model3Path.EndsWith(".model3.json", StringComparison.OrdinalIgnoreCase)) { error = WrongFileTypeMessage; return false; }
            var srcDir = Path.GetDirectoryName(Path.GetFullPath(model3Path));
            if (CharacterPaths.IsInside(RuntimeRoot, srcDir)) { error = Loc.T("이미 캐릭터 폴더 안에 있는 캐릭터예요."); return false; }
            // srcDir이 RuntimeRoot의 상위(조상) 폴더인 경우도 막는다 — 이 방향을 허용하면 RuntimeRoot 자신을
            // 자기 안에 복사하려는 셈이 된다. 위 검사와 상호 배타적으로 반대 방향을 막는다.
            if (CharacterPaths.IsInside(srcDir, RuntimeRoot)) { error = Loc.T("캐릭터 폴더의 상위 폴더는 가져올 수 없어요."); return false; }

            var info = Model3Reader.FromFile(model3Path);
            if (info == null) { error = Loc.T("캐릭터 파일(model3)을 읽지 못했어요."); return false; }

            if (string.IsNullOrEmpty(info.Moc)) { error = Loc.F("moc3 파일이 없어요: {0}", info.Moc); return false; }
            if (!IsSelfContained(srcDir, info.Moc)) { error = Loc.F("캐릭터 파일이 폴더 밖의 파일을 써요 — 필요한 파일이 모두 한 폴더 안에 있어야 가져올 수 있어요: {0}", info.Moc); return false; }
            if (!File.Exists(Path.Combine(srcDir, info.Moc))) { error = Loc.F("moc3 파일이 없어요: {0}", info.Moc); return false; }

            foreach (var t in info.Textures)
            {
                if (!IsSelfContained(srcDir, t)) { error = Loc.F("캐릭터 파일이 폴더 밖의 파일을 써요 — 필요한 파일이 모두 한 폴더 안에 있어야 가져올 수 있어요: {0}", t); return false; }
                if (!File.Exists(Path.Combine(srcDir, t))) { error = Loc.F("그림 파일(텍스처)이 없어요: {0}", t); return false; }
            }

            var baseName = CharacterPaths.SafeFolderName(Path.GetFileName(srcDir));
            var id = baseName; int n = 2;
            while (Directory.Exists(DirOf(id))) id = baseName + "_" + n++;
            var dst = DirOf(id);
            if (!CharacterPaths.IsInside(RuntimeRoot, dst)) { error = Loc.T("옮길 자리가 캐릭터 폴더 밖이에요."); return false; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLibrary.cs` — «if (!File.Exists(vrmPath)) { error = Loc»:

바꾸기 전:
```csharp
            if (!File.Exists(vrmPath)) { error = Loc.F(".vrm 파일이 없습니다: {0}", vrmPath); return false; }
            var srcDir = Path.GetDirectoryName(Path.GetFullPath(vrmPath));
            if (CharacterPaths.IsInside(RuntimeRoot, srcDir)) { error = Loc.T("이미 캐릭터 폴더 안에 있는 모델입니다."); return false; }
            if (Vrm.VrmInfo.FromFile(vrmPath) == null) { error = Loc.F("VRM 파일이 아니거나 읽을 수 없습니다(VRM 0.x/1.0 GLB만 지원): {0}", Path.GetFileName(vrmPath)); return false; }
```
바꾼 뒤:
```csharp
            if (!File.Exists(vrmPath)) { error = Loc.F("VRM 파일이 없어요: {0}", vrmPath); return false; }
            var srcDir = Path.GetDirectoryName(Path.GetFullPath(vrmPath));
            if (CharacterPaths.IsInside(RuntimeRoot, srcDir)) { error = Loc.T("이미 캐릭터 폴더 안에 있는 캐릭터예요."); return false; }
            if (Vrm.VrmInfo.FromFile(vrmPath) == null) { error = Loc.F("VRM 파일이 아니거나 읽지 못했어요(VRM 0.x·1.0 GLB만 돼요): {0}", Path.GetFileName(vrmPath)); return false; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLibrary.cs` — «if (!CharacterPaths.IsInside(RuntimeRoot»:

바꾸기 전:
```csharp
            if (!CharacterPaths.IsInside(RuntimeRoot, dst)) { error = Loc.T("대상 경로가 캐릭터 폴더 밖입니다."); return false; }
```
바꾼 뒤:
```csharp
            if (!CharacterPaths.IsInside(RuntimeRoot, dst)) { error = Loc.T("옮길 자리가 캐릭터 폴더 밖이에요."); return false; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLibrary.cs` — «if (plan == null) return ImportResult.Fa»:

바꾸기 전:
```csharp
            if (plan == null) return ImportResult.Fail(Loc.T("가져오기 계획이 없습니다."));
```
바꾼 뒤:
```csharp
            if (plan == null) return ImportResult.Fail(Loc.T("가져올 준비가 되지 않았어요."));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLibrary.cs` — «{ error = Loc.T("기본 캐릭터는 삭제할 수 없습니다."); »:

바꾸기 전:
```csharp
            { error = Loc.T("기본 캐릭터는 삭제할 수 없습니다."); return false; }
```
바꾼 뒤:
```csharp
            { error = Loc.T("기본 캐릭터는 지울 수 없어요."); return false; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterHost.cs` — «if (Library == null) { done?.Invoke(Impo»:

바꾸기 전:
```csharp
            if (Library == null) { done?.Invoke(ImportResult.Fail(Loc.T("캐릭터 라이브러리가 준비되지 않았습니다."))); return; }
```
바꾼 뒤:
```csharp
            if (Library == null) { done?.Invoke(ImportResult.Fail(Loc.T("캐릭터 목록이 아직 준비되지 않았어요."))); return; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.cs` — «if (entry?.Manifest != null && entry.Man»:

바꾸기 전:
```csharp
            if (entry?.Manifest != null && entry.Manifest.Kind == CharacterKind.Vrm) { result = null; error = Loc.T("VRM 캐릭터는 비동기 로드만 지원합니다."); return false; }
```
바꾼 뒤:
```csharp
            if (entry?.Manifest != null && entry.Manifest.Kind == CharacterKind.Vrm) { result = null; error = Loc.T("VRM 캐릭터는 이 방법으로 불러올 수 없어요(비동기로만 불러와요)."); return false; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/VrmCharacterLoader.cs` — «if (m == null || m.Kind != CharacterKind»:

바꾸기 전:
```csharp
            if (m == null || m.Kind != CharacterKind.Vrm || string.IsNullOrEmpty(m.vrm)) { done(null, Loc.T("VRM 매니페스트가 아닙니다.")); yield break; }
            ctx = ctx ?? new LoaderContext();
            var path = Path.Combine(entry.Dir, m.vrm);
            if (!File.Exists(path)) { done(null, Loc.F(".vrm 파일이 없습니다: {0}", m.vrm)); yield break; }
```
바꾼 뒤:
```csharp
            if (m == null || m.Kind != CharacterKind.Vrm || string.IsNullOrEmpty(m.vrm)) { done(null, Loc.T("VRM 캐릭터 설정이 아니에요.")); yield break; }
            ctx = ctx ?? new LoaderContext();
            var path = Path.Combine(entry.Dir, m.vrm);
            if (!File.Exists(path)) { done(null, Loc.F("VRM 파일이 없어요: {0}", m.vrm)); yield break; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/VrmCharacterLoader.cs` — «if (c.Root == null) { c.Dispose(); done(»:

바꾸기 전:
```csharp
                if (c.Root == null) { c.Dispose(); done(null, Loc.T("로드 중 캐릭터가 폐기되었습니다.")); yield break; }
```
바꾼 뒤:
```csharp
                if (c.Root == null) { c.Dispose(); done(null, Loc.T("불러오는 사이 캐릭터가 바뀌었어요.")); yield break; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterEmotionImageStore.cs` — «if (!EmotionImageSlots.IsValid(slot)) { »:

바꾸기 전:
```csharp
            if (!EmotionImageSlots.IsValid(slot)) { error = Loc.F("알 수 없는 슬롯: {0}", slot); return false; }
            if (string.IsNullOrWhiteSpace(srcPath) || !File.Exists(srcPath)) { error = Loc.F("파일을 찾을 수 없습니다: {0}", srcPath); return false; }
            if (!IsAllowedExtension(srcPath)) { error = Loc.F("PNG/JPG 파일만 사용할 수 있습니다: {0}", Path.GetFileName(srcPath)); return false; }
```
바꾼 뒤:
```csharp
            if (!EmotionImageSlots.IsValid(slot)) { error = Loc.F("알 수 없는 감정 칸이에요: {0}", slot); return false; }
            if (string.IsNullOrWhiteSpace(srcPath) || !File.Exists(srcPath)) { error = Loc.F("파일을 찾을 수 없어요: {0}", srcPath); return false; }
            if (!IsAllowedExtension(srcPath)) { error = Loc.F("PNG/JPG 파일만 쓸 수 있어요: {0}", Path.GetFileName(srcPath)); return false; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/EmotionImageSlots.cs` — `Labels` 근처:

바꾸기 전:
```csharp
        static readonly string[] Labels = { "평상", "기쁨", "슬픔", "화남", "생각중" };   // loc-key — Label()이 Loc.T
```
바꾼 뒤:
```csharp
        static readonly string[] Labels = { "평상", "기쁨", "슬픔", "화남", "생각 중" };   // loc-key — Label()이 Loc.T('생각 중' — 표정·모션 창과 같은 이름, 캐릭터 앱 C4a)
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Characters.Tests.CharacterUiModelTests|OpenMascotAI.Characters.Tests.EmotionImageSlotsTests|OpenMascotAI.Characters.Tests.CharacterEmotionImageStoreTests", "-testResults", "$Proj\Logs\c4a_t2.xml", "-logFile", "$Proj\Logs\c4a_t2.log")
Read-TestRun "$Proj\Logs\c4a_t2.xml"
Show-CompileErrors "$Proj\Logs\c4a_t2.log"
```

Expected: `total=57 passed=57 failed=0`(CharacterUiModel 30 + EmotionImageSlots 19 + CharacterEmotionImageStore 8), `error CS` 없음. 이 시점의 캐릭터 카드(`GUI/CharacterUi/CharacterCardController.cs`)는 아직 옛 글을 쓴다 — Task 4가 이 모델로 바꾼다.

- [ ] **Step 5: 번역 표 — `sync` 한 번, 채움 하나**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +37 −20 → 993개`, `web: +0 −0 → 1702개`. 지운 것은 라이브러리·호스트·로더·감정 이미지 저장소의 옛 이유 글 20개("*.model3.json 파일을 선택하세요."·"model3.json을 해석할 수 없습니다."·"moc3 파일이 없습니다: {0}"·"알 수 없는 슬롯: {0}"·"파일을 찾을 수 없습니다: {0}"·"PNG/JPG 파일만 사용할 수 있습니다: {0}" 등 — '생각중'은 씬 감정 이미지 카드에 남아 Task 3에서 지워진다), 더한 것은 아래 채움의 항목이다. 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c4a_t2_client.json`

```json
{
 "'{0}' 캐릭터를 지울까요? 캐릭터 폴더가 통째로 지워지고 되돌릴 수 없어요.": "Delete the character '{0}'? Its whole folder will be deleted, and this can't be undone.",
 "Live2D 캐릭터 파일(model3)이나 VRM 파일을 골라 주세요.": "Choose a Live2D character file (model3) or a VRM file.",
 "PNG/JPG 파일만 쓸 수 있어요: {0}": "Only PNG or JPG files can be used: {0}",
 "VRM 캐릭터 설정이 아니에요.": "This isn't a VRM character's settings.",
 "VRM 캐릭터는 이 방법으로 불러올 수 없어요(비동기로만 불러와요).": "VRM characters can't be loaded this way (they only load asynchronously).",
 "VRM 파일이 아니거나 읽지 못했어요(VRM 0.x·1.0 GLB만 돼요): {0}": "Not a VRM file, or it couldn't be read (only VRM 0.x and 1.0 GLB files work): {0}",
 "VRM 파일이 없어요: {0}": "VRM file not found: {0}",
 "moc3 파일이 없어요: {0}": "moc3 file not found: {0}",
 "가져올 준비가 되지 않았어요.": "The import isn't ready.",
 "고른 파일이 없어요: {0}": "The chosen file doesn't exist: {0}",
 "그 캐릭터를 불러오지 못했어요. 다른 캐릭터를 골라 보세요.": "Couldn't load that character. Try choosing another one.",
 "그림 파일(텍스처)이 없어요: {0}": "Image file (texture) not found: {0}",
 "기본 캐릭터는 지울 수 없어요.": "The default character can't be deleted.",
 "기본 캐릭터로 바꾸지 못해 캐릭터를 지우지 않았어요.": "Couldn't switch to the default character, so nothing was deleted.",
 "기본 캐릭터를 처음 받은 상태로 되돌릴까요? 바꾼 표정·모션 설정이 사라져요.": "Restore the default character to its original state? Your expression and motion changes will be lost.",
 "기본 캐릭터를 처음 상태로 되돌리지 못했어요.": "Couldn't restore the default character to its original state.",
 "바꾼 그림 품질로 다시 불러오지 못했어요.": "Couldn't reload the character with the new image quality.",
 "불러오는 사이 캐릭터가 바뀌었어요.": "The character changed while it was loading.",
 "생각 중": "Thinking",
 "알 수 없는 감정 칸이에요: {0}": "Unknown emotion: {0}",
 "옮길 자리가 캐릭터 폴더 밖이에요.": "The destination is outside the character folder.",
 "이미 캐릭터 폴더 안에 있는 캐릭터예요.": "This character is already in the character folder.",
 "처음 상태로 되돌리기": "Restore original",
 "캐릭터 가져오기": "Import character",
 "캐릭터 그림 품질": "Character image quality",
 "캐릭터 목록이 아직 준비되지 않았어요.": "The character list isn't ready yet.",
 "캐릭터 바꾸기": "Switch character",
 "캐릭터 지우기": "Delete character",
 "캐릭터 파일": "Character files",
 "캐릭터 파일 고르기": "Choose a character file",
 "캐릭터 파일(model3)을 읽지 못했어요.": "Couldn't read the character file (model3).",
 "캐릭터 파일을 읽지 못했어요.": "Couldn't read the character file.",
 "캐릭터 파일이 폴더 밖의 파일을 써요 — 필요한 파일이 모두 한 폴더 안에 있어야 가져올 수 있어요: {0}": "The character file uses a file outside its folder — every file it needs must be in one folder to import it: {0}",
 "캐릭터 폴더를 지우지 못했어요. 다른 프로그램이 그 폴더를 쓰고 있지 않은지 확인해 주세요.": "Couldn't delete the character folder. Check that no other program is using it.",
 "캐릭터 폴더의 상위 폴더는 가져올 수 없어요.": "A folder that contains the character folder can't be imported.",
 "캐릭터를 불러오지 못했어요. 설정 창 '캐릭터' 탭에서 [처음 상태로 되돌리기]를 눌러 주세요.": "Couldn't load the character. Press [Restore original] on the 'Character' tab of the settings window.",
 "파일을 찾을 수 없어요: {0}": "File not found: {0}"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c4a_t2_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `client: 37개 채움`, `[]`, `OK`.

- [ ] **Step 6: 정적 게이트 기준치 줄이기, 스크립트 테스트**

옛 이유 글이 사라져 기준치 17건이 고쳐졌다(개발 파일 이름 `model3.json` 한국어·영어 3씩, '슬롯' 1, 합니다체 10):

```powershell
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: 첫 실행 종료 코드 1 — `고쳐짐(기준치에서 지운다 — --prune): …` 17줄, `위반 190건 · 기준치 206건 · 예외 1건 · 새 위반 0 · 고쳐짐 17`; `--prune` → `기준치 −17 · 예외 −0 → 기준치 189건`; 다시 → `위반 190건 · 기준치 189건 · 예외 1건 · 새 위반 0 · 고쳐짐 0`; `P+2 passed, S skipped`(Task 0 Step 5의 수 + Task 0d의 둘). `새 위반`이 0이 아니면 이 Task가 더한 문구가 금지어·합니다체에 걸린 것 — 기준치에 넣지 말고 문구(또는 채움의 영어)를 고친다.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLibrary.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterHost.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/VrmCharacterLoader.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterEmotionImageStore.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/EmotionImageSlots.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/EmotionImageSlotsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterEmotionImageStoreTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 캐릭터 카드 문구를 순수 모델로(CharacterUiModel — [삭제]/[처음 상태로 되돌리기] 버튼·확인 줄·실패 알림 제목·본문·자세히·부팅 알림·파일 고르기 창, 확장자 목록은 번역 밖), 가져오기·불러오기 이유와 감정 칸 해요체(파일 종류 이유 CharacterLibrary.WrongFileTypeMessage, '슬롯' → '감정 칸'), '생각중' → '생각 중', 번역 표 sync, 정적 게이트 기준치 206 → 189 — 스펙 2026-10-16 character-app-ui §3-1·§5-1·§5-2, 캐릭터 앱 C4a

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 3: 글자 표·분류·베이커 — 3D 보기 카드 나누기·[표정·모션 설정] 옮기기·두 탭 글자와 선택지, 씬 베이크 한 번

스펙 §2-5(카드 나누기·버튼 옮기기 — 표에 줄을 더하고 같은 베이커를 다시 돌린다)·§3-1·§3-2·§5. 씬은 손으로 고치지 않는다 — 표 셋을 고치고 베이커를 한 번 돈다.
① `Settings/SettingsLayoutSpec`: 캐릭터 탭 카드 순서에 새 카드 `CharacterViewCard`('3D 캐릭터 보기' — 캐릭터 카드 바로 아래, 행 조명·위아래·좌우), 캐릭터 카드 행 순서(고르기 → [캐릭터 가져오기]·[삭제]·[표정·모션 설정] → 확인 줄 → 상태 줄 → 고급 줄 [캐릭터 폴더 열기]·그림 품질), 행 안 버튼 옮기기 `ButtonMoves`([표정·모션 설정]을 [캐릭터 폴더 열기] 줄에서 [캐릭터 가져오기] 줄 끝으로), 카드 머리 7(3D 캐릭터 보기·크기·반응·화면 품질·프레임·계단 현상 줄이기(안티앨리어싱)·세부), 씬 글자 30곳(옮긴 뒤 자리 — 버튼·칸 이름·[처음으로]·감정 이미지 안내·'생각 중', 확인 줄 본문은 런타임이 누를 때마다 덮어쓰는 자리 글이라 비운다), 드롭다운 선택지 8행(인덱스가 곧 저장값이라 글만 바꾼다 — 입력창·말풍선·그림 품질·화면 품질·수직 동기화·계단 현상 방식·SMAA 품질·이방성 필터링). 고급 화면은 금지어 검사 대상이 아니라 기술 이름을 쉬운 말과 함께 쓴다(§5-1 — "수직 동기화(VSync)"는 정적 게이트에서 근거와 함께 예외로 둔다). ② `Settings/SettingLevels`: [캐릭터 폴더 열기] 줄(`CharacterButtons2`)은 통째로 고급, [캐릭터 가져오기] 줄은 기본, 3D 보기 카드의 세 행은 기본(3D일 때만 — 상황). ③ `Editor/SettingsLayoutBaker`: 1-1) 3D 보기 카드 만들기(없으면 말풍선·입력 카드를 복제해 머리만 남긴다 — 서버 재부팅 카드와 같은 길; 그 카드는 머리에 '바로 저장' 배지가 없어 [확인]·[취소]를 따르는 3D 보기와 맞다) → 2) 행 이동에 3D 행 셋 → 2-0) 행 안 버튼 옮기기 → 2-1) 드롭다운 선택지(보이는 글 `captionText`도 저장 표시 — 프리팹 인스턴스 안의 드롭다운은 그 덮어쓰기가 남아야 저장된다) …, SelfCheck에 옮긴 버튼·3D 보기 카드(행마다 슬라이더·[처음으로], 배지 없음). 런타임 `CharacterCardController`는 옮긴 버튼과 3D 보기 카드를 새 자리에서 찾고 2D 캐릭터면 카드째 숨긴다(`SetContext`). 그림 품질 표시 순서 `CharacterUiModel.TextureQualityLabels`도 새 선택지로(테스트가 두 표를 견준다).

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs`, `…/Settings/SettingLevels.cs`, `…/Editor/SettingsLayoutBaker.cs`, `…/GUI/CharacterUi/CharacterCardController.cs`, `…/Characters/Ui/CharacterUiModel.cs`, `OpenMascotAI_Client/Assets/Scenes/MainScene.unity`(베이커), `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(예외 두 줄 + 도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs`, `…/Settings/SettingLevelsTests.cs`, `…/Characters/CharacterUiModelTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

표 테스트(카드·행 순서, 씬 글자 30곳이 두 탭 안에서만·한 자리에 한 번, 선택지 개수·자리 뜻, 버튼 옮기기, 머리글)와 씬 테스트 둘(베이크 뒤 씬에 새 글이 모두 있고 옛 글이 없다 — 캐릭터·그래픽 탭의 행은 대부분 프리팹 인스턴스라 글이 덮어쓰기 값에 있어 그것까지 읽는다):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — «Assert.That(Ids("Menu"), Is.EqualTo(new[»:

바꾸기 전:
```csharp
            Assert.That(Ids("Menu"), Is.EqualTo(new[] { "CharacterCard", "SizeCard", "BubbleInputCard", "ReactionCard", "EmotionImageCard" }));
            // 말풍선·입력 = 말풍선 표시 → 입력창 표시(그래픽 탭에서, 숨김 포함) → 폰트 크기. 키보드 입력 토글은 입력창 표시의 "숨김"으로 합쳤다.
            Assert.That(Rows("Menu", "BubbleInputCard"), Is.EqualTo(new[] { "BubbleText", "IconFade", "FontSize" }));
            // 기본 카드 안의 고급 줄은 맨 아래(스펙 2026-10-16 §2-5) — 그림 품질, 대기 모션 간격 넷
            Assert.That(Rows("Menu", "CharacterCard").Last(), Is.EqualTo("TextureQuality"));
```
바꾼 뒤:
```csharp
            // 캐릭터 앱 C4a — 3D 보기 카드(조명·각도)를 캐릭터 카드 바로 아래로 떼어 냈다(스펙 2026-10-16 §2-5 카드 나누기)
            Assert.That(Ids("Menu"), Is.EqualTo(new[] { "CharacterCard", SettingsLayoutSpec.CharacterViewCardId, "SizeCard", "BubbleInputCard", "ReactionCard", "EmotionImageCard" }));
            Assert.That(Rows("Menu", SettingsLayoutSpec.CharacterViewCardId), Is.EqualTo(new[] { "LightIntensity", "CameraPitch", "CameraYaw" }));
            // 말풍선·입력 = 말풍선 표시 → 입력창 표시(그래픽 탭에서, 숨김 포함) → 폰트 크기. 키보드 입력 토글은 입력창 표시의 "숨김"으로 합쳤다.
            Assert.That(Rows("Menu", "BubbleInputCard"), Is.EqualTo(new[] { "BubbleText", "IconFade", "FontSize" }));
            // 기본 카드 안의 고급 줄은 맨 아래(스펙 2026-10-16 §2-5) — [캐릭터 폴더 열기] 줄·그림 품질, 대기 모션 간격 넷
            Assert.That(Rows("Menu", "CharacterCard"), Is.EqualTo(new[]
                { "CharacterSelect", "CharacterButtons", "CharacterConfirm", "CharacterStatus", "CharacterButtons2", "TextureQuality" }));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — «Assert.That(SettingsLayoutSpec.SceneText»:

바꾸기 전:
```csharp
            Assert.That(SettingsLayoutSpec.SceneTexts.Count, Is.EqualTo(5));
            foreach (var (path, oldText, newText) in SettingsLayoutSpec.SceneTexts)
            {
                Assert.That(path, Does.EndWith("/CardHeader/ImmediateBadge/Label"), path);
```
바꾼 뒤:
```csharp
            var badges = SettingsLayoutSpec.SceneTexts.Where(t => t.Path.EndsWith("/CardHeader/ImmediateBadge/Label")).ToList();
            Assert.That(badges.Count, Is.EqualTo(5));
            foreach (var (path, oldText, newText) in badges)
            {
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — `SceneTexts_CharacterAndGraphicsTabs_ChangeOnlyTheirOwnPages` 근처:

바꾸기 전:
```csharp
                ("LogPanel", "로그", "대화 기록"),
                ("CharacterMappingPanel", "캐릭터 매핑", "표정·모션 설정"),
            }));
        }

        [Test]
```
바꾼 뒤:
```csharp
                ("LogPanel", "로그", "대화 기록"),
                ("CharacterMappingPanel", "캐릭터 매핑", "표정·모션 설정"),
            }));
        }

        // ── 캐릭터·그래픽 탭 글자(캐릭터 앱 C4a — 스펙 2026-10-16 §3-1·§3-2·§5) ──────────────────
        [Test]
        public void SceneTexts_CharacterAndGraphicsTabs_ChangeOnlyTheirOwnPages()
        {
            var c4a = SettingsLayoutSpec.SceneTexts.Where(t => !t.Path.EndsWith("/CardHeader/ImmediateBadge/Label")).ToList();
            Assert.That(c4a.Count, Is.EqualTo(30), "캐릭터 탭 22곳(버튼 3·확인 줄 자리 글 1·그림 품질 1·3D 보기 6·크기 1·말풍선·입력 3·반응 5·감정 이미지 2) + 그래픽 탭 8곳");
            foreach (var (path, oldText, newText) in c4a)
            {
                Assert.That(path, Does.StartWith("SettingPanel/ContentArea/Menu/Viewport/Content/").Or.StartWith("SettingPanel/ContentArea/Graphic/Viewport/Content/"), path);
                Assert.That(newText, Is.Not.EqualTo(oldText), path);
            }
            Assert.That(c4a.Select(t => t.Path).Distinct().Count(), Is.EqualTo(c4a.Count), "한 자리를 두 번 바꾸지 않는다");
            // 옮긴 뒤 자리를 쓴다 — [표정·모션 설정]은 [캐릭터 가져오기] 줄, 3D 행은 3D 보기 카드
            Assert.That(c4a.Single(t => t.From == "매핑 편집").Path, Does.EndWith("CharacterCard/CharacterButtons/MappingButton/Label"));
            Assert.That(c4a.Single(t => t.From == "매핑 편집").To, Is.EqualTo(SettingsLayoutSpec.MappingWindowTitle), "창 이름과 같은 말");
            Assert.That(c4a.Count(t => t.Path.Contains("/" + SettingsLayoutSpec.CharacterViewCardId + "/")), Is.EqualTo(6));
            Assert.That(c4a.Single(t => t.Path.EndsWith("CharacterConfirm/ConfirmText")).To, Is.Empty, "런타임이 덮어쓰는 자리 글은 비운다");
            Assert.That(c4a.Single(t => t.From == "VSync").To, Is.EqualTo("수직 동기화(VSync)"), "고급 화면 — 쉬운 말(기술 이름)");
        }

        [Test]
        public void DropdownOptions_ChangeOnlyTheWords_NotTheStoredIndexes()
        {
            // 인덱스가 곧 저장값 — 개수와 자리의 뜻이 그대로여야 한다
            Assert.That(SettingsLayoutSpec.DropdownOptions["Preset"], Is.EqualTo(new[] { "최저", "낮음", "보통", "높음", "매우 높음", "최고", "직접 설정" }));
            Assert.That(SettingsLayoutSpec.DropdownOptions["Preset"][GraphicsSettings.CustomPresetId], Is.EqualTo("직접 설정"));
            Assert.That(SettingsLayoutSpec.DropdownOptions["BubbleText"], Is.EqualTo(new[] { "끔", "알림만", "모두" }));
            Assert.That(SettingsLayoutSpec.DropdownOptions["IconFade"], Is.EqualTo(new[] { "항상", "캐릭터 가까이 가면", "숨김 (목소리로만)" }));
            Assert.That(SettingsLayoutSpec.DropdownOptions["TextureQuality"], Is.EqualTo(new[] { "원본", "메모리 절약(BC3)", "줄이기(4096)", "더 줄이기(2048)" }));
            Assert.That(SettingsLayoutSpec.DropdownOptions["Vsync"], Is.EqualTo(new[] { "끔", "켬", "절반" }));
            Assert.That(SettingsLayoutSpec.DropdownOptions["Anti"], Is.EqualTo(new[] { "끔", "FXAA", "SMAA", "TAA", "MSAA" }));
            Assert.That(SettingsLayoutSpec.DropdownOptions["Anti"][GraphicsRules.AntiModeMsaa], Is.EqualTo("MSAA"));
            Assert.That(SettingsLayoutSpec.DropdownOptions["SMAA"], Is.EqualTo(new[] { "낮음", "보통", "높음" }));
            Assert.That(SettingsLayoutSpec.DropdownOptions["AnisotropicFiltering"], Is.EqualTo(new[] { "끔", "일부만", "켬" }));
        }

        [Test]
        public void ButtonMoves_PutTheMappingButtonOnTheMainButtonRow()
        {
            Assert.That(SettingsLayoutSpec.ButtonMoves, Is.EqualTo(new[] { ("Menu", "CharacterCard/CharacterButtons2", "MappingButton", "CharacterCard/CharacterButtons") }));
            foreach (var (page, fromRow, _, toRow) in SettingsLayoutSpec.ButtonMoves)
                foreach (var row in new[] { fromRow, toRow })
                {
                    var parts = row.Split('/');
                    Assert.That(Rows(page, parts[0]), Has.Member(parts[1]), row + " — 스펙 행 순서에 있는 행이어야 한다");
                }
        }

        [Test]
        public void CharacterAndGraphicsHeaders_FollowTheSpec()
        {
            Assert.That(SettingsLayoutSpec.HeaderOf(SettingsLayoutSpec.CharacterViewCardId), Is.EqualTo("3D 캐릭터 보기"));
            Assert.That(SettingsLayoutSpec.HeaderOf("SizeCard"), Is.EqualTo("크기"));
            Assert.That(SettingsLayoutSpec.HeaderOf("ReactionCard"), Is.EqualTo("반응"));
            Assert.That(SettingsLayoutSpec.HeaderOf("PresetCard"), Is.EqualTo("화면 품질"));
            Assert.That(SettingsLayoutSpec.HeaderOf("FrameRateCard"), Is.EqualTo("프레임"));
            Assert.That(SettingsLayoutSpec.HeaderOf("AntiAliasingCard"), Is.EqualTo("계단 현상 줄이기(안티앨리어싱)"));
            Assert.That(SettingsLayoutSpec.HeaderOf("GraphicsEtcCard"), Is.EqualTo("세부"));
            Assert.That(SettingsLayoutSpec.HeaderOf("TargetMonitorCard"), Is.Null, "'표시 모니터'는 그대로");
        }

        [Test]
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — `AnyTextLine` 근처:

바꾸기 전:
```csharp
        }

        // ── 프리팹 글자(캐릭터 앱 C3 — C1 검토 후속 I1) ──────────────────────────
        [Test]
```
바꾼 뒤:
```csharp
        }

        // ── 캐릭터·그래픽 탭 씬 글자(캐릭터 앱 C4a) — 덮어쓰기 값·드롭다운 선택지까지 본다 ──────────────
        static readonly Regex AnyTextLine = new Regex(@"^\s*(?:- )?m_[tT]ext: ?(.*)$");
        static readonly Regex OverridePath = new Regex(@"^\s*propertyPath: (?:m_text|m_Options\.m_Options\.Array\.data\[\d+\]\.m_Text)\s*$");
        static readonly Regex OverrideValue = new Regex(@"^\s*value: ?(.*)$");

        /// <summary>
        /// MainScene의 글 전부 — TMP 본문(m_text)·씬에 직접 있는 드롭다운 선택지(- m_Text)·프리팹 인스턴스 덮어쓰기 값(m_text·선택지). 캐릭터·그래픽 탭의 행은 대부분 프리팹
        /// 인스턴스라 글이 덮어쓰기 값에 있다(SceneTexts()는 m_text 줄만 본다). Unity가 긴 큰따옴표 글을 여러 줄로 접어 쓰면 닫는 따옴표까지 이어 붙인다(줄바꿈 = 띄어쓰기).
        /// </summary>
        static List<string> AllSceneStrings()
        {
            var lines = File.ReadAllLines(Path.Combine(Application.dataPath, "Scenes", "MainScene.unity"));
            var list = new List<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                string raw = null;
                var m = AnyTextLine.Match(lines[i]);
                if (m.Success) raw = m.Groups[1].Value;
                else if (OverridePath.IsMatch(lines[i]) && i + 1 < lines.Length)
                {
                    var v = OverrideValue.Match(lines[i + 1]);
                    if (v.Success) { raw = v.Groups[1].Value; i++; }
                }
                if (raw == null) continue;
                var value = raw.Trim();
                while (value.StartsWith("\"") && !ClosedQuote(value) && i + 1 < lines.Length) value += " " + lines[++i].Trim();
                list.Add(Unquote(value));
            }
            return list;
        }

        /// <summary>큰따옴표 글이 닫혔는가(역슬래시로 이스케이프한 따옴표는 닫는 따옴표가 아니다).</summary>
        static bool ClosedQuote(string v)
        {
            for (int k = 1; k < v.Length; k++)
            {
                if (v[k] == '\\') { k++; continue; }
                if (v[k] == '"') return true;
            }
            return false;
        }

        /// <summary>YAML 글 하나를 푼다 — 큰따옴표면 역슬래시 이스케이프(유니코드 네 자리·바이트 두 자리·따옴표·역슬래시), 작은따옴표면 겹친 작은따옴표.</summary>
        static string Unquote(string v)
        {
            if (v.Length >= 2 && v[0] == '"' && v[v.Length - 1] == '"')
                return Regex.Replace(v.Substring(1, v.Length - 2), @"\\(u[0-9A-Fa-f]{4}|x[0-9A-Fa-f]{2}|.)", mm =>
                {
                    var g = mm.Groups[1].Value;
                    if (g.Length > 1) return ((char)System.Convert.ToInt32(g.Substring(1), 16)).ToString();
                    return g == "n" ? "\n" : g;
                });
            if (v.Length >= 2 && v[0] == '\'' && v[v.Length - 1] == '\'') return v.Substring(1, v.Length - 2).Replace("''", "'");
            return v;
        }

        [Test]
        public void MainScene_CarriesCharacterAndGraphicsTexts()
        {
            // SettingsLayoutBaker(캐릭터 앱 C4a)가 굽는다 — 행 라벨·버튼·안내 글·카드 머리·드롭다운 선택지
            var texts = AllSceneStrings();
            var wanted = SettingsLayoutSpec.SceneTexts.Select(t => t.To).Where(t => t.Length > 0)
                .Concat(new[] { SettingsLayoutSpec.CharacterViewHeader, SettingsLayoutSpec.SizeHeader, SettingsLayoutSpec.ReactionHeader, SettingsLayoutSpec.QualityHeader,
                                SettingsLayoutSpec.FrameHeader, SettingsLayoutSpec.AntiAliasingHeader, SettingsLayoutSpec.GraphicsDetailHeader })
                .Concat(SettingsLayoutSpec.DropdownOptions.Values.SelectMany(o => o))
                .Distinct().ToList();
            var missing = wanted.Where(t => !texts.Contains(t)).ToArray();
            Assert.That(missing, Is.Empty, "씬에 없는 글 — SettingsLayoutBaker → SettingTabOrderBaker 실행: " + string.Join(", ", missing));
        }

        [Test]
        public void MainScene_HasNoOldCharacterAndGraphicsTexts()
        {
            // 베이크 뒤 씬 어디에도 남지 않는 옛 글(같은 글이 다른 곳에 남는 것 — '초기화'·'기타 설정' 등의 옛 제목 잔재 — 은 뺐다). 'VeryLow'·'Custom'은 화면 품질 영어 선택지
            var texts = AllSceneStrings();
            var old = new[]
            {
                "매핑 편집", "가져오기", "폴더 열기", "정말 삭제할까요? 폴더가 통째로 지워집니다.", "텍스처 품질", "조명 밝기 (3D)", "상하 회전 (3D)", "좌우 회전 (3D)",
                "사이즈", "말풍선 표시", "입력창 표시", "폰트 크기", "마우스 추적", "랜덤 속도", "최대 시간", "최소 시간", "재생 간격", "생각중",
                "말풍선과 채팅 로그 프로필에 함께 쓰입니다. PNG/JPG, 투명 배경 권장. 비어 있으면 기본 이미지.",
                "모니터 선택", "프리셋", "VSync", "프레임 제한", "안티앨리어싱", "이방성텍스쳐", "렌더링 품질",
                "VeryLow", "VeryHigh", "Custom", "None", "제거", "전부", "끄기", "켜기", "중간", "압축(BC3)", "축소 4096", "축소 2048",
                "입력창 항상 표시", "입력창 근접 시 표시", "입력창 숨김 (목소리로만)",
            };
            var left = old.Where(t => texts.Contains(t)).ToArray();
            Assert.That(left, Is.Empty, "옛 글이 씬에 남아 있다(베이커 미실행 또는 옛 행 베이커 재실행): " + string.Join(", ", left));
        }

        // ── 프리팹 글자(캐릭터 앱 C3 — C1 검토 후속 I1) ──────────────────────────
        [Test]
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs` — «Assert.That(SettingLevels.Find("Menu/Cha»:

바꾸기 전:
```csharp
            Assert.That(SettingLevels.Find("Menu/CharacterCard/CharacterButtons2").Level, Is.EqualTo(SettingLevel.Basic));
            Assert.That(SettingLevels.Find("Menu/CharacterCard/CharacterButtons2/OpenFolderButton").Level, Is.EqualTo(SettingLevel.Advanced));
```
바꾼 뒤:
```csharp
            // 캐릭터 앱 C4a(스펙 §2-5·§3-1): [표정·모션 설정]은 [캐릭터 가져오기]·[삭제] 줄로 옮겨 기본, 남은 [캐릭터 폴더 열기] 줄은 통째로 고급, 3D 보기는 기본(3D일 때만)
            Assert.That(SettingLevels.Find("Menu/CharacterCard/CharacterButtons").Level, Is.EqualTo(SettingLevel.Basic));
            Assert.That(SettingLevels.Find("Menu/CharacterCard/CharacterButtons2").Level, Is.EqualTo(SettingLevel.Advanced));
            Assert.That(SettingLevels.Find("Menu/CharacterCard/CharacterButtons2/OpenFolderButton"), Is.Null, "줄째 고급이라 버튼 줄을 따로 두지 않는다");
            Assert.That(SettingLevels.Find("Menu/" + SettingsLayoutSpec.CharacterViewCardId + "/LightIntensity").Level, Is.EqualTo(SettingLevel.Basic));
            Assert.That(SettingLevels.LevelOfPath("characters.states[].cameraYaw"), Is.EqualTo(SettingLevel.Basic));
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs` — `CharacterCard_AdvancedTailStartsAtTheFolderRow_AndTheViewCardIsAllBasic` 근처:

바꾸기 전:
```csharp
        }

        // ── 카드 단계·따로 다는 표지(C1 검토 후속 I2 — SettingsViewFilter에서 옮긴 판정) ──
        [Test]
```
바꾼 뒤:
```csharp
        }

        [Test]
        public void CharacterCard_AdvancedTailStartsAtTheFolderRow_AndTheViewCardIsAllBasic()
        {
            // 캐릭터 앱 C4a — "고급" 소제목은 [캐릭터 폴더 열기] 줄 바로 앞(그 뒤 그림 품질), 3D 보기 카드는 고급 줄이 없어 소제목이 없다
            var card = SettingsLayoutSpec.CardsOf("Menu").First(c => c.Id == "CharacterCard");
            int start = SettingLevels.AdvancedTailStart(SettingLevels.SpecRowLevels("Menu", card));
            Assert.That(start, Is.GreaterThan(0));
            Assert.That(card.Rows[start], Is.EqualTo("CharacterButtons2"));
            Assert.That(card.Rows.Skip(start), Is.EqualTo(new[] { "CharacterButtons2", "TextureQuality" }));
            var view = SettingsLayoutSpec.CardsOf("Menu").First(c => c.Id == SettingsLayoutSpec.CharacterViewCardId);
            Assert.That(SettingLevels.SpecRowLevels("Menu", view), Is.All.EqualTo(SettingLevel.Basic));
            Assert.That(SettingLevels.AdvancedTailStart(SettingLevels.SpecRowLevels("Menu", view)), Is.EqualTo(-1));
        }

        // ── 카드 단계·따로 다는 표지(C1 검토 후속 I2 — SettingsViewFilter에서 옮긴 판정) ──
        [Test]
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs` — «var openFolder = SettingLevels.Find("Men»:

바꾸기 전:
```csharp
            var openFolder = SettingLevels.Find("Menu/CharacterCard/CharacterButtons2/OpenFolderButton");   // 고급 자식
            Assert.That(SettingLevels.NeedsOwnTag(openFolder, SettingLevel.Basic), Is.True);
            Assert.That(SettingLevels.NeedsOwnTag(openFolder, SettingLevel.Advanced), Is.True, "자식은 단계가 기본이 아니면 늘");
            var myIp = SettingLevels.Find("Monitoring/ConnectionCard/IP/MyIPViewButton");    // 숨김 자식
            Assert.That(SettingLevels.NeedsOwnTag(myIp, SettingLevel.Basic), Is.True);
```
바꾼 뒤:
```csharp
            var folderRow = SettingLevels.Find("Menu/CharacterCard/CharacterButtons2");   // 고급 행([캐릭터 폴더 열기] — C4a에서 줄째 고급)
            Assert.That(SettingLevels.NeedsOwnTag(folderRow, SettingLevel.Basic), Is.True, "기본 카드 안의 고급 행");
            var myIp = SettingLevels.Find("Monitoring/ConnectionCard/IP/MyIPViewButton");    // 숨김 자식
            Assert.That(SettingLevels.NeedsOwnTag(myIp, SettingLevel.Basic), Is.True);
            Assert.That(SettingLevels.NeedsOwnTag(myIp, SettingLevel.Advanced), Is.True, "자식은 단계가 기본이 아니면 늘");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs` — `ImportDialogFilter_KeepsThePatterns_AndBootAlertNamesTheNewButton` 근처:

바꾸기 전:
```csharp
        [Test]
        public void ImportDialogFilter_KeepsThePatterns_AndBootAlertNamesTheNewButton()
```
바꾼 뒤:
```csharp
        [Test]
        public void TextureQualityLabels_MatchTheBakedDropdown()
        {
            // 인덱스 ↔ enum 대응(TextureQualityOrder)이 씬 드롭다운 선택지(SettingsLayoutBaker가 굽는다)와 같은 순서여야 한다(캐릭터 앱 C4a)
            CollectionAssert.AreEqual(OpenMascotAI.Settings.SettingsLayoutSpec.DropdownOptions["TextureQuality"], CharacterUiModel.TextureQualityLabels);
            Assert.AreEqual(TextureQuality.Down4096, CharacterUiModel.TextureQualityFromIndex(2));
        }

        [Test]
        public void ImportDialogFilter_KeepsThePatterns_AndBootAlertNamesTheNewButton()
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Settings.Tests.SettingLevelsTests|OpenMascotAI.Characters.Tests.CharacterUiModelTests|OpenMascotAI.Layout.Tests.SceneFontScaleTests", "-testResults", "$Proj\Logs\c4a_t3_red.xml", "-logFile", "$Proj\Logs\c4a_t3_red.log")
Show-CompileErrors "$Proj\Logs\c4a_t3_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0117`(`'SettingsLayoutSpec'에는 'CharacterViewCardId'에 대한 정의가 포함되어 있지 않습니다.` 꼴 — `'ButtonMoves'`·`'CharacterViewHeader'`·`'SizeHeader'`·`'QualityHeader'`·`'FrameHeader'`·`'AntiAliasingHeader'`·`'GraphicsDetailHeader'`·`'ReactionHeader'`), 그리고 `ButtonMoves`를 분해하는 줄에서 따라 나오는 `CS8130`(`암시적으로 형식화된 분해 변수 'page'의 형식을 유추할 수 없습니다.` 꼴)·`CS8183`(2026-10-17 실측). 첫 오류 묶음에서 멈추면 일부 이름만 나온다.

- [ ] **Step 3: 글자 표·분류·그림 품질 표시 순서**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «// 씬·프리팹 글자 바꾸기(SceneTexts·WindowTitles·»:

바꾸기 전:
```csharp
// 씬·프리팹 글자 바꾸기(SceneTexts·WindowTitles·PrefabTexts)·'설정 초기화' 빨간 카드 앞 간격을 갖는다. 자비스는 코드가 행을 만들어 그 코드 순서가 진실이다
```
바꾼 뒤:
```csharp
// 씬·프리팹 글자 바꾸기(SceneTexts·WindowTitles·PrefabTexts)·'설정 초기화' 빨간 카드 앞 간격, 캐릭터 탭의 3D 보기 카드(CharacterViewCardId — 캐릭터 카드에서
// 떼어 낸다)·행 안 버튼 옮기기(ButtonMoves)·캐릭터·그래픽 탭 글자(캐릭터 앱 C4a)를 갖는다. 자비스는 코드가 행을 만들어 그 코드 순서가 진실이다
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `CaptureVisibleLabel` 근처:

바꾸기 전:
```csharp
        /// <summary>리얼톡 카드로 옮긴 캡처 포함 토글의 행 라벨 — "화면 캡처 설정" 머리글이 없어져 "캐릭터·UI 포함"만으로는 뜻이 모호하다.</summary>
        public const string CaptureVisibleLabel = "캡처에 캐릭터·UI 포함";   // loc-key

        // 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-2)으로 옛 탭이 합친 탭의 카드가 된 이름 — 베이커가 옮기며 붙이고, 트레이·자비스가 그 카드로 스크롤한다.
```
바꾼 뒤:
```csharp
        /// <summary>리얼톡 카드로 옮긴 캡처 포함 토글의 행 라벨 — "화면 캡처 설정" 머리글이 없어져 "캐릭터·UI 포함"만으로는 뜻이 모호하다.</summary>
        public const string CaptureVisibleLabel = "캡처에 캐릭터·UI 포함";   // loc-key

        // 캐릭터·그래픽 탭 카드(캐릭터 앱 C4a — 스펙 2026-10-16 character-app-ui §2-5 카드 나누기·§3-1·§3-2·§5).
        /// <summary>캐릭터 탭 '3D 캐릭터 보기' 카드 — 캐릭터 카드에서 3D 행(조명·각도)을 떼어 낸 카드. 3D 캐릭터일 때만 보이고 [확인]·[취소]를 따른다('바로 저장' 배지 없음).</summary>
        public const string CharacterViewCardId = "CharacterViewCard";
        /// <summary>그 카드의 머리글.</summary>
        public const string CharacterViewHeader = "3D 캐릭터 보기";   // loc-key
        /// <summary>캐릭터 탭 크기 카드 머리글(옛 '캐릭터 사이즈 설정').</summary>
        public const string SizeHeader = "크기";   // loc-key
        /// <summary>캐릭터 탭 반응 카드 머리글(옛 '캐릭터 반응 설정').</summary>
        public const string ReactionHeader = "반응";   // loc-key
        /// <summary>그래픽 탭 화면 품질 카드 머리글(옛 '미리 설정' — 용어 사전 '화면 품질').</summary>
        public const string QualityHeader = "화면 품질";   // loc-key
        /// <summary>그래픽 탭 프레임 카드 머리글(옛 '재생 빈도 설정').</summary>
        public const string FrameHeader = "프레임";   // loc-key
        /// <summary>그래픽 탭 계단 현상 카드 머리글(옛 '안티앨리어싱 설정' — 고급 화면은 "쉬운 말(기술 이름)", 스펙 §5-1).</summary>
        public const string AntiAliasingHeader = "계단 현상 줄이기(안티앨리어싱)";   // loc-key
        /// <summary>그래픽 탭 세부 카드 머리글(옛 '기타 설정').</summary>
        public const string GraphicsDetailHeader = "세부";   // loc-key

        // 캐릭터·그래픽 탭 씬 글자의 새 글(SceneTexts — 씬 TMP 본문이 되므로 번역 키다, 캐릭터 앱 C4a). 옛 글은 표 줄에 비교용 원문으로만 둔다.
        /// <summary>[가져오기] → [캐릭터 가져오기].</summary>
        public const string ImportButtonLabel = "캐릭터 가져오기";   // loc-key
        /// <summary>[폴더 열기] → [캐릭터 폴더 열기](고급).</summary>
        public const string OpenFolderButtonLabel = "캐릭터 폴더 열기";   // loc-key
        /// <summary>텍스처 품질 → 캐릭터 그림 품질(고급, 캐릭터 파일 값).</summary>
        public const string TextureQualityLabel = "캐릭터 그림 품질";   // loc-key
        /// <summary>3D 보기 — 조명 밝기(옛 '조명 밝기 (3D)' — 카드 머리가 3D를 말한다).</summary>
        public const string LightLabel = "조명 밝기";   // loc-key
        /// <summary>3D 보기 — 위아래 각도(옛 '상하 회전 (3D)').</summary>
        public const string PitchLabel = "위아래 각도";   // loc-key
        /// <summary>3D 보기 — 좌우 각도(옛 '좌우 회전 (3D)').</summary>
        public const string YawLabel = "좌우 각도";   // loc-key
        /// <summary>3D 보기 행의 [초기화] → [처음으로].</summary>
        public const string ViewResetLabel = "처음으로";   // loc-key
        /// <summary>크기 카드 행 라벨(옛 '사이즈').</summary>
        public const string SizeRowLabel = "캐릭터 크기";   // loc-key
        /// <summary>말풍선 행 라벨(옛 '말풍선 표시').</summary>
        public const string BubbleRowLabel = "말풍선";   // loc-key
        /// <summary>입력창 행 라벨(옛 '입력창 표시').</summary>
        public const string InputRowLabel = "입력창";   // loc-key
        /// <summary>글자 크기 행 라벨(옛 '폰트 크기').</summary>
        public const string FontSizeLabel = "글자 크기";   // loc-key
        /// <summary>반응 — 마우스 따라보기(옛 '마우스 추적').</summary>
        public const string MouseFollowLabel = "마우스 따라보기";   // loc-key
        /// <summary>대기 모션 간격 — 간격 무작위(옛 '랜덤 속도' — 실제로는 간격을 무작위로 고른다).</summary>
        public const string IdleRandomLabel = "간격 무작위";   // loc-key
        /// <summary>대기 모션 간격 — 가장 길게(옛 '최대 시간').</summary>
        public const string IdleLongestLabel = "가장 길게";   // loc-key
        /// <summary>대기 모션 간격 — 가장 짧게(옛 '최소 시간').</summary>
        public const string IdleShortestLabel = "가장 짧게";   // loc-key
        /// <summary>대기 모션 간격 — 간격(옛 '재생 간격').</summary>
        public const string IdleIntervalLabel = "간격";   // loc-key
        /// <summary>감정 이미지 카드 안내(스펙 §5-2).</summary>
        public const string EmotionImageHintText = "감정 카드와 대화 기록 창 프로필에 쓰여요. PNG·JPG(배경이 투명하면 좋아요). 비워 두면 기본 그림을 써요.";   // loc-key
        /// <summary>감정 이미지 '생각중' → '생각 중'(Characters/EmotionImageSlots와 같은 글).</summary>
        public const string ThinkingSlotLabel = "생각 중";   // loc-key
        /// <summary>그래픽 탭 표시 모니터 행 라벨(옛 '모니터 선택').</summary>
        public const string MonitorRowLabel = "캐릭터를 띄울 모니터";   // loc-key
        /// <summary>그래픽 탭 화면 품질 행 라벨(옛 '프리셋').</summary>
        public const string QualityRowLabel = "전체 품질";   // loc-key
        /// <summary>그래픽 탭 수직 동기화 행 라벨(옛 'VSync' — 고급).</summary>
        public const string VsyncLabel = "수직 동기화(VSync)";   // loc-key
        /// <summary>그래픽 탭 최대 프레임 행 라벨(옛 '프레임 제한' — 숨긴 값 알림 이름 SettingLevels.NoticeMaxFrame과 같은 말).</summary>
        public const string FrameLimitLabel = "최대 프레임";   // loc-key
        /// <summary>그래픽 탭 계단 현상 방식 행 라벨(옛 '안티앨리어싱' — 머리글이 기술 이름을 단다).</summary>
        public const string AntiModeLabel = "방식";   // loc-key
        /// <summary>그래픽 탭 세부 — 이방성 필터링(옛 '이방성텍스쳐').</summary>
        public const string AnisotropicLabel = "비스듬한 면 선명하게(이방성 필터링)";   // loc-key
        /// <summary>그래픽 탭 세부 — 그림 해상도(옛 '텍스처 품질' — 밉맵 단계).</summary>
        public const string MipMapLabel = "그림 해상도";   // loc-key
        /// <summary>그래픽 탭 세부 — 렌더링 방식(옛 '렌더링 품질' — 품질이 아니라 방식이고 개발용).</summary>
        public const string RenderingPathLabel = "렌더링 방식(개발용)";   // loc-key

        // 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-2)으로 옛 탭이 합친 탭의 카드가 된 이름 — 베이커가 옮기며 붙이고, 트레이·자비스가 그 카드로 스크롤한다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «/// 씬 글자 바꾸기(스펙 §2-5 — RowLabels를 넓힌 것):»:

바꾸기 전:
```csharp
        /// 씬 글자 바꾸기(스펙 §2-5 — RowLabels를 넓힌 것): (GUI/TotalCanvas 기준 경로, 옛 글자, 새 글자). 베이커는 지금 글이 옛 글자나 새 글자일 때만
        /// 바꾼다(그 밖이면 씬 드리프트로 멈춘다). 이 단계(C2)는 '즉시 적용' 배지 5개 — 카드 머리·행 라벨·빈칸 안내 글은 탭별 단계(C4)가 더한다.
```
바꾼 뒤:
```csharp
        /// 행 안의 버튼 옮기기(캐릭터 앱 C4a — 스펙 §2-5 버튼 옮기기): (페이지, 출발 행 "카드/행", 버튼 이름, 도착 행 "카드/행"). 베이커가 도착 행 맨 끝으로 옮긴다(이미 옮겼으면
        /// 건너뜀). [표정·모션 설정](기본)을 [캐릭터 가져오기]·[삭제] 줄로 — 남는 [캐릭터 폴더 열기] 줄은 통째로 고급 줄이 된다(Settings/SettingLevels).
        /// 두 줄 모두 버튼이 줄 폭을 고르게 나누는 가로 레이아웃(CharacterUiBaker의 버튼 줄)이라 폭은 저절로 다시 나뉜다.
        /// </summary>
        public static readonly IReadOnlyList<(string Page, string FromRow, string Button, string ToRow)> ButtonMoves = new[]
        {
            ("Menu", "CharacterCard/CharacterButtons2", "MappingButton", "CharacterCard/CharacterButtons"),
        };

        /// <summary>
        /// 씬 글자 바꾸기(스펙 §2-5 — RowLabels를 넓힌 것): (GUI/TotalCanvas 기준 경로, 옛 글자, 새 글자). 베이커는 지금 글이 옛 글자나 새 글자일 때만
        /// 바꾼다(그 밖이면 씬 드리프트로 멈춘다). C2는 '즉시 적용' 배지 5개, C4a는 캐릭터·그래픽 탭의 행 라벨·버튼·안내 글(경로는 옮긴 뒤 자리 — 베이커가 3D 보기
        /// 카드 만들기·행·버튼 옮기기를 먼저 한다). 카드 머리는 아래 Pages의 Card 머리글, 드롭다운 선택지는 DropdownOptions가 바꾼다.
        /// 캐릭터 카드 확인 줄의 본문(CharacterConfirm/ConfirmText)은 런타임이 누를 때마다 덮어쓰는 자리 글이라 비운다(옛 합니다체 글이 번역 표·문구 게이트에 남지 않게).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `OldEmotionImageHint` 근처:

바꾸기 전:
```csharp
            (BadgePath("Lock", "Card"), OldBadge, SaveInstantlyBadge),
            (BadgePath("Lock", PasswordCardId), OldBadge, SaveInstantlyBadge),
        };

        /// <summary>창 제목 바꾸기: (GUI/TotalCanvas 아래 창 이름, 옛 제목, 새 제목) — 제목 글자(ChromeTitleBar/Title)와 크롬의 Title 값을 함께 바꾼다.</summary>
```
바꾼 뒤:
```csharp
            (BadgePath("Lock", "Card"), OldBadge, SaveInstantlyBadge),
            (BadgePath("Lock", PasswordCardId), OldBadge, SaveInstantlyBadge),
            // ── 캐릭터 탭(캐릭터 앱 C4a — 스펙 §3-1) ──
            (PagePath("Menu", "CharacterCard/CharacterButtons/ImportButton/Label"), "가져오기", ImportButtonLabel),   // loc-ignore — 옛 글자는 비교용 원문
            (PagePath("Menu", "CharacterCard/CharacterButtons/MappingButton/Label"), "매핑 편집", MappingWindowTitle),   // loc-ignore — 창 이름과 같은 말
            (PagePath("Menu", "CharacterCard/CharacterButtons2/OpenFolderButton/Label"), "폴더 열기", OpenFolderButtonLabel),   // loc-ignore
            (PagePath("Menu", "CharacterCard/CharacterConfirm/ConfirmText"), "정말 삭제할까요? 폴더가 통째로 지워집니다.", ""),   // loc-ignore — 런타임이 덮어쓰는 자리 글
            (PagePath("Menu", "CharacterCard/TextureQuality/Text (TMP)"), "텍스처 품질", TextureQualityLabel),   // loc-ignore
            (PagePath("Menu", CharacterViewCardId + "/LightIntensity/Text (TMP)"), "조명 밝기 (3D)", LightLabel),   // loc-ignore
            (PagePath("Menu", CharacterViewCardId + "/LightIntensity/ResetButton/Label"), "초기화", ViewResetLabel),   // loc-ignore
            (PagePath("Menu", CharacterViewCardId + "/CameraPitch/Text (TMP)"), "상하 회전 (3D)", PitchLabel),   // loc-ignore
            (PagePath("Menu", CharacterViewCardId + "/CameraPitch/ResetButton/Label"), "초기화", ViewResetLabel),   // loc-ignore
            (PagePath("Menu", CharacterViewCardId + "/CameraYaw/Text (TMP)"), "좌우 회전 (3D)", YawLabel),   // loc-ignore
            (PagePath("Menu", CharacterViewCardId + "/CameraYaw/ResetButton/Label"), "초기화", ViewResetLabel),   // loc-ignore
            (PagePath("Menu", "SizeCard/L2dSize/Text (TMP)"), "사이즈", SizeRowLabel),   // loc-ignore
            (PagePath("Menu", "BubbleInputCard/BubbleText/Text (TMP)"), "말풍선 표시", BubbleRowLabel),   // loc-ignore
            (PagePath("Menu", "BubbleInputCard/IconFade/Text (TMP)"), "입력창 표시", InputRowLabel),   // loc-ignore
            (PagePath("Menu", "BubbleInputCard/FontSize/FontSizeText"), "폰트 크기", FontSizeLabel),   // loc-ignore
            (PagePath("Menu", "ReactionCard/IsMouseChaser/Text (TMP)"), "마우스 추적", MouseFollowLabel),   // loc-ignore
            (PagePath("Menu", "ReactionCard/IdleMotionRandom/Text (TMP)"), "랜덤 속도", IdleRandomLabel),   // loc-ignore
            (PagePath("Menu", "ReactionCard/IdleMotionRandomMax/IdleMotionRandomMaxSideBarText"), "최대 시간", IdleLongestLabel),   // loc-ignore
            (PagePath("Menu", "ReactionCard/IdleMotionRandomMin/IdleMotionRandomMinSideBarText"), "최소 시간", IdleShortestLabel),   // loc-ignore
            (PagePath("Menu", "ReactionCard/IdleMotionFixed/IdleMotionFixedSideBarText"), "재생 간격", IdleIntervalLabel),   // loc-ignore
            (PagePath("Menu", "EmotionImageCard/EmotionImageHint/Text"), OldEmotionImageHint, EmotionImageHintText),
            (PagePath("Menu", "EmotionImageCard/Slot_Loading/Label"), "생각중", ThinkingSlotLabel),   // loc-ignore
            // ── 그래픽 탭(캐릭터 앱 C4a — 스펙 §3-2) ──
            (PagePath("Graphic", "TargetMonitorCard/TargetMonitor/TargetMonitorText"), "모니터 선택", MonitorRowLabel),   // loc-ignore
            (PagePath("Graphic", "PresetCard/Preset/Text (TMP)"), "프리셋", QualityRowLabel),   // loc-ignore
            (PagePath("Graphic", "FrameRateCard/Vsync/Text (TMP)"), "VSync", VsyncLabel),
            (PagePath("Graphic", "FrameRateCard/FrameLimit/FrameLimitSideBarText"), "프레임 제한", FrameLimitLabel),   // loc-ignore
            (PagePath("Graphic", "AntiAliasingCard/Anti/Text (TMP)"), "안티앨리어싱", AntiModeLabel),   // loc-ignore
            (PagePath("Graphic", "GraphicsEtcCard/AnisotropicFiltering/Text (TMP)"), "이방성텍스쳐", AnisotropicLabel),   // loc-ignore
            (PagePath("Graphic", "GraphicsEtcCard/MipMap/Text (TMP)"), "텍스처 품질", MipMapLabel),   // loc-ignore
            (PagePath("Graphic", "GraphicsEtcCard/RenderingPath/Text (TMP)"), "렌더링 품질", RenderingPathLabel),   // loc-ignore
        };

        /// <summary>옛 감정 이미지 안내 글(비교용 원문 — 합니다체).</summary>
        const string OldEmotionImageHint = "말풍선과 채팅 로그 프로필에 함께 쓰입니다. PNG/JPG, 투명 배경 권장. 비어 있으면 기본 이미지.";   // loc-ignore — 옛 글자는 비교용 원문

        /// <summary>창 제목 바꾸기: (GUI/TotalCanvas 아래 창 이름, 옛 제목, 새 제목) — 제목 글자(ChromeTitleBar/Title)와 크롬의 Title 값을 함께 바꾼다.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `PagePath` 근처:

바꾸기 전:
```csharp
            => "SettingPanel/ContentArea/" + page + "/Viewport/Content/" + card + "/CardHeader/ImmediateBadge/Label";
```
바꾼 뒤:
```csharp
            => PagePath(page, card + "/CardHeader/ImmediateBadge/Label");

        /// <summary>설정 페이지 Content 아래 경로(GUI/TotalCanvas 기준) — rest = "카드/행/…".</summary>
        static string PagePath(string page, string rest)
            => "SettingPanel/ContentArea/" + page + "/Viewport/Content/" + rest;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `DropdownOptions` 근처:

바꾸기 전:
```csharp
        /// 베이커가 씬 드롭다운에 굽는 옵션 문구(행 이름 → 인덱스 순 문구). 인덱스가 곧 저장값이다. 씬 TMP 본문이 되므로 번역표에도 같은 원문이 있어야 한다.
        /// IconFade = 입력창 표시(ChatInputModeModel 순서: 항상·근접·숨김).
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string[]> DropdownOptions = new Dictionary<string, string[]>
        {
            ["IconFade"] = new[]
            {
                "입력창 항상 표시",            // loc-key
                "입력창 근접 시 표시",         // loc-key
                "입력창 숨김 (목소리로만)",    // loc-key
```
바꾼 뒤:
```csharp
        /// 베이커가 씬 드롭다운에 굽는 옵션 문구(행 이름 → 인덱스 순 문구). 인덱스가 곧 저장값이다 — 글자만 바뀌고 순서·개수는 그대로. 씬 TMP 본문이 되므로 번역표에도
        /// 같은 원문이 있어야 한다. 캐릭터 앱 C4a가 캐릭터·그래픽 탭의 선택지를 쉬운 말로(스펙 §3-1·§3-2 — 영어 일반 낱말 값은 한국어로, 기술 이름 값 FXAA 등은 그대로).
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string[]> DropdownOptions = new Dictionary<string, string[]>
        {
            // 입력창(ChatInputModeModel 순서: 항상·근접·숨김)
            ["IconFade"] = new[]
            {
                "항상",                  // loc-key
                "캐릭터 가까이 가면",    // loc-key
                "숨김 (목소리로만)",     // loc-key
            },
            // 말풍선(저장값 순서: 끔·알림만·모두 — 옛 제거·알림만·전부)
            ["BubbleText"] = new[]
            {
                "끔",       // loc-key
                "알림만",   // loc-key
                "모두",     // loc-key
            },
            // 캐릭터 그림 품질(Characters/Ui/CharacterUiModel.TextureQualityLabels와 같은 순서 — 원본·BC3·4096·2048)
            ["TextureQuality"] = new[]
            {
                "원본",               // loc-key
                "메모리 절약(BC3)",   // loc-key
                "줄이기(4096)",       // loc-key
                "더 줄이기(2048)",    // loc-key
            },
            // 화면 품질(presetId 0~5 = 프리셋 에셋 VeryLow..Ultra, 6 = 직접 설정 — 용어 사전)
            ["Preset"] = new[]
            {
                "최저",        // loc-key
                "낮음",        // loc-key
                "보통",        // loc-key
                "높음",        // loc-key
                "매우 높음",   // loc-key
                "최고",        // loc-key
                "직접 설정",   // loc-key
            },
            // 수직 동기화(GraphicsConfig.vsync 0 끔·1 켬·2 절반)
            ["Vsync"] = new[]
            {
                "끔",     // loc-key
                "켬",     // loc-key
                "절반",   // loc-key
            },
            // 계단 현상 방식(GraphicsConfig.antiMode — 0 끔, 1~4 FXAA·SMAA·TAA·MSAA는 기술 이름 그대로)
            ["Anti"] = new[] { "끔", "FXAA", "SMAA", "TAA", "MSAA" },   // loc-key
            // SMAA 품질(옛 낮음·중간·높음 — 다른 화면과 같은 '보통')
            ["SMAA"] = new[]
            {
                "낮음",   // loc-key
                "보통",   // loc-key
                "높음",   // loc-key
            },
            // 이방성 필터링(GraphicsConfig.anisotropic 0 끔·1 일부만·2 켬)
            ["AnisotropicFiltering"] = new[]
            {
                "끔",       // loc-key
                "일부만",   // loc-key
                "켬",       // loc-key
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «// 캐릭터: 캐릭터 파일(필수) → 크기(자주) → 말풍선·입력(자주)»:

바꾸기 전:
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
                new Card("EmotionImageCard"),
            },
            // 그래픽: 표시 모니터(여러 모니터면 필수) → 프리셋(스위치) → 재생 빈도 → 안티앨리어싱 → 기타. 입력창 표시는 캐릭터 탭으로.
            ["Graphic"] = new[]
            {
                new Card("TargetMonitorCard"),
                new Card("PresetCard"),
                new Card("FrameRateCard"),
                new Card("AntiAliasingCard"),
                new Card("GraphicsEtcCard"),
```
바꾼 뒤:
```csharp
            // 캐릭터: 캐릭터 파일(필수) → 3D 캐릭터 보기(3D일 때만) → 크기(자주) → 말풍선·입력(자주) → 반응(가끔) → 감정 이미지(꾸미기, 드묾).
            // 캐릭터 카드: 고르기 → [캐릭터 가져오기]·[삭제]·[표정·모션 설정] → 확인 줄 → 상태 줄 → 고급 줄([캐릭터 폴더 열기]·그림 품질 — 런타임이 그 앞에
            // "고급" 소제목을 끼운다, 스펙 §2-5 행 순서). 3D 행(조명·각도)은 캐릭터 앱 C4a에서 3D 보기 카드로 옮겼다(베이커가 말풍선·입력 카드를 복제해 만든다).
            ["Menu"] = new[]
            {
                new Card("CharacterCard", null, new[]
                {
                    "CharacterSelect", "CharacterButtons", "CharacterConfirm", "CharacterStatus", "CharacterButtons2", "TextureQuality",
                }),
                new Card(CharacterViewCardId, CharacterViewHeader, new[] { "LightIntensity", "CameraPitch", "CameraYaw" }),
                new Card("SizeCard", SizeHeader),
                new Card("BubbleInputCard", BubbleInputHeader, new[] { "BubbleText", "IconFade", "FontSize" }),
                new Card("ReactionCard", ReactionHeader, new[]
                {
                    "IsMouseChaser", "IsIdleMotion", "IsTouchMotion", "IsThinkBalloon",
                    "IdleMotionRandom", "IdleMotionRandomMax", "IdleMotionRandomMin", "IdleMotionFixed",
                }),
                new Card("EmotionImageCard"),
            },
            // 그래픽: 표시 모니터(여러 모니터면 필수) → 화면 품질(기본) → 프레임 → 계단 현상 줄이기 → 세부(셋 다 고급). 입력창 표시는 캐릭터 탭으로.
            ["Graphic"] = new[]
            {
                new Card("TargetMonitorCard"),
                new Card("PresetCard", QualityHeader),
                new Card("FrameRateCard", FrameHeader),
                new Card("AntiAliasingCard", AntiAliasingHeader),
                new Card("GraphicsEtcCard", GraphicsDetailHeader),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs` — «Row("Menu", "CharacterCard/CharacterButt»:

바꾸기 전:
```csharp
            Row("Menu", "CharacterCard/CharacterButtons", SettingLevel.Basic),
            Row("Menu", "CharacterCard/CharacterButtons2", SettingLevel.Basic),                 // [매핑 편집] = 표정·모션 설정(결정 3 — 기본)
            Row("Menu", "CharacterCard/CharacterButtons2/OpenFolderButton", SettingLevel.Advanced),
            Row("Menu", "CharacterCard/TextureQuality", SettingLevel.Advanced),                // 캐릭터 파일 값(AppSettings 아님)
            Row("Menu", "CharacterCard/LightIntensity", SettingLevel.Basic, "characters.states[].lightIntensity"),   // 3D일 때만(상황)
            Row("Menu", "CharacterCard/CameraPitch", SettingLevel.Basic, "characters.states[].cameraPitch"),
            Row("Menu", "CharacterCard/CameraYaw", SettingLevel.Basic, "characters.states[].cameraYaw"),
            Row("Menu", "CharacterCard/CharacterConfirm", SettingLevel.Basic),
            Row("Menu", "CharacterCard/CharacterStatus", SettingLevel.Basic),
```
바꾼 뒤:
```csharp
            Row("Menu", "CharacterCard/CharacterButtons", SettingLevel.Basic),                  // [캐릭터 가져오기]·[삭제]·[표정·모션 설정](결정 3 — 기본, C4a에서 이 줄로 옮김)
            Row("Menu", "CharacterCard/CharacterButtons2", SettingLevel.Advanced),              // 남은 [캐릭터 폴더 열기] 줄 — 통째로 고급(스펙 §2-5)
            Row("Menu", "CharacterCard/TextureQuality", SettingLevel.Advanced),                // 캐릭터 파일 값(AppSettings 아님)
            Row("Menu", "CharacterCard/CharacterConfirm", SettingLevel.Basic),
            Row("Menu", "CharacterCard/CharacterStatus", SettingLevel.Basic),
            // 3D 캐릭터 보기 카드(C4a — 캐릭터 카드에서 떼어 냄) — 3D일 때만(상황 — CharacterCardController가 카드째 SetContext), [확인]·[취소]를 따른다
            Row("Menu", SettingsLayoutSpec.CharacterViewCardId + "/LightIntensity", SettingLevel.Basic, "characters.states[].lightIntensity"),
            Row("Menu", SettingsLayoutSpec.CharacterViewCardId + "/CameraPitch", SettingLevel.Basic, "characters.states[].cameraPitch"),
            Row("Menu", SettingsLayoutSpec.CharacterViewCardId + "/CameraYaw", SettingLevel.Basic, "characters.states[].cameraYaw"),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs` — `TextureQualityLabels` 근처:

바꾸기 전:
```csharp
        /// <summary>텍스처 품질 드롭다운의 표시 순서(TextureQualityOrder와 같은 인덱스) — 실제 표시 문구는 씬 드롭다운 옵션이 가진다.</summary>
        public static readonly string[] TextureQualityLabels = { "원본", "압축(BC3)", "축소 4096", "축소 2048" };   // loc-ignore — 런타임 미사용(표시는 씬 드롭다운 옵션)
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 그림 품질 드롭다운의 표시 순서(TextureQualityOrder와 같은 인덱스) — 실제 표시 문구는 씬 드롭다운 옵션(Settings/SettingsLayoutSpec.DropdownOptions["TextureQuality"]가
        /// 굽는다, 캐릭터 앱 C4a)이 가진다. EditMode CharacterUiModelTests가 두 표가 같은지 본다.
        /// </summary>
        public static readonly string[] TextureQualityLabels = { "원본", "메모리 절약(BC3)", "줄이기(4096)", "더 줄이기(2048)" };   // loc-ignore — 런타임 미사용(표시는 씬 드롭다운 옵션)
```

- [ ] **Step 4: 베이커 — 3D 보기 카드 만들기·행 안 버튼 옮기기·SelfCheck**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — 머리 주석 — 새 단계:

바꾸기 전:
```csharp
// '설정 초기화' 빨간 카드(머리·버튼 위험색, 위 간격), 프리팹 글자 바꾸기(PrefabTexts — 프리팹 에셋을 열어 고친 뒤 저장, 씬을 열지 않는 BakePrefabTexts도 있다),
// 빈 카드 삭제, 머리글 교체, 행·카드 순서 정렬(기본 카드의 고급 줄은 맨 아래), SelfCheck, 저장.
```
바꾼 뒤:
```csharp
// '설정 초기화' 빨간 카드(머리·버튼 위험색, 위 간격), 프리팹 글자 바꾸기(PrefabTexts — 프리팹 에셋을 열어 고친 뒤 저장, 씬을 열지 않는 BakePrefabTexts도 있다),
// 캐릭터 탭 3D 보기 카드 나누기(말풍선·입력 카드 복제 + 3D 행 옮기기)·행 안 버튼 옮기기(ButtonMoves — [표정·모션 설정])·캐릭터·그래픽 탭 글자(캐릭터 앱 C4a),
// 빈 카드 삭제, 머리글 교체, 행·카드 순서 정렬(기본 카드의 고급 줄은 맨 아래), SelfCheck, 저장.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — 행 이동 표 `RowMoves` — 3D 행 셋을 3D 보기 카드로:

바꾸기 전:
```csharp
        {
            ("IconFade", "Graphic", "Menu", "BubbleInputCard"),
```
바꾼 뒤:
```csharp
        {
            // 캐릭터 탭 3D 행 → 3D 보기 카드(캐릭터 앱 C4a — 카드는 바로 앞 1-1)가 만든다)
            ("LightIntensity", "Menu", "Menu", SettingsLayoutSpec.CharacterViewCardId),
            ("CameraPitch", "Menu", "Menu", SettingsLayoutSpec.CharacterViewCardId),
            ("CameraYaw", "Menu", "Menu", SettingsLayoutSpec.CharacterViewCardId),
            ("IconFade", "Graphic", "Menu", "BubbleInputCard"),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — 1-1) 3D 보기 카드 만들기:

바꾸기 전:
```csharp
            }

            // 2) 행 이동(이미 도착 카드에 있으면 건너뜀)
            foreach (var (row, fromPage, toPage, toCard) in RowMoves)
```
바꾼 뒤:
```csharp
            }

            // 1-1) 캐릭터 탭 3D 보기 카드(캐릭터 앱 C4a — 스펙 §2-5 카드 나누기). 3D 행은 아래 행 이동이 옮겨 온다
            EnsureCharacterViewCard(pages["Menu"]);

            // 2) 행 이동(이미 도착 카드에 있으면 건너뜀)
            foreach (var (row, fromPage, toPage, toCard) in RowMoves)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — 2-0) 행 안 버튼 옮기기, 2-1) 드롭다운의 보이는 글도 저장 표시:

바꾸기 전:
```csharp
            // 2-1) 드롭다운 옵션 문구(스펙 DropdownOptions — 인덱스가 저장값)
            foreach (var kv in SettingsLayoutSpec.DropdownOptions)
            {
                var dd = DropdownOfRow(pages, kv.Key);
                if (dd.options.Select(o => o.text).SequenceEqual(kv.Value)) continue;
                dd.options = kv.Value.Select(t => new TMP_Dropdown.OptionData(t)).ToList();
                MarkDirty(dd);
```
바꾼 뒤:
```csharp
            // 2-0) 행 안 버튼 옮기기(스펙 ButtonMoves — [표정·모션 설정]을 [캐릭터 가져오기]·[삭제] 줄로, 캐릭터 앱 C4a)
            MoveButtons(pages);

            // 2-1) 드롭다운 옵션 문구(스펙 DropdownOptions — 인덱스가 저장값). 옵션을 바꾸면 TMP_Dropdown이 보이는 글(caption)도 지금 값의 새 글로 바꾼다 —
            //      프리팹 인스턴스 안의 드롭다운은 그 글의 덮어쓰기도 남겨야 저장된다(C4a)
            foreach (var kv in SettingsLayoutSpec.DropdownOptions)
            {
                var dd = DropdownOfRow(pages, kv.Key);
                if (dd.options.Select(o => o.text).SequenceEqual(kv.Value)) continue;
                dd.options = kv.Value.Select(t => new TMP_Dropdown.OptionData(t)).ToList();
                MarkDirty(dd);
                if (dd.captionText != null) MarkDirty(dd.captionText);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — 새 단계 `EnsureCharacterViewCard`·`MoveButtons`:

바꾸기 전:
```csharp
        }

        /// <summary>스펙 RetiredRows의 행을 지운다 — 그 행 아래 토글·드롭다운이 차지하던 위젯 배열 자리를 null로 비운 뒤 행을 파괴.
        /// 비운 자리 수(토글, 드롭다운)를 돌려준다(SelfCheck가 null 증가를 그만큼 허용).</summary>
```
바꾼 뒤:
```csharp
        }

        /// <summary>
        /// 캐릭터 탭 3D 보기 카드(캐릭터 앱 C4a — 스펙 §2-5 카드 나누기) — 없으면 말풍선·입력 카드(머리에 '바로 저장' 배지가 없는 카드 — 3D 보기는 [확인]·[취소]를
        /// 따른다)를 복제해 CardHeader만 남기고 이름을 붙인다(재부팅 카드와 같은 길). 3D 행(조명·각도)은 행 이동(RowMoves)이 캐릭터 카드에서 옮겨 오고, 머리글은
        /// 스펙 Card 머리글(5)이 바꾼다. 재실행이면 이미 있어 건너뛴다.
        /// </summary>
        static void EnsureCharacterViewCard(RectTransform menuContent)
        {
            if (CardById(menuContent, SettingsLayoutSpec.CharacterViewCardId) != null) return;
            var source = CardById(menuContent, "BubbleInputCard") ?? throw new Exception("Menu: BubbleInputCard 없음 — 3D 보기 카드를 만들 원본이 없다");
            var clone = Object.Instantiate(source.gameObject, menuContent).transform;
            clone.name = SettingsLayoutSpec.CharacterViewCardId;
            if (PrefabUtility.IsAnyPrefabInstanceRoot(clone.gameObject))
                PrefabUtility.UnpackPrefabInstance(clone.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var child in clone.Cast<Transform>().Where(c => c.name != HeaderName).ToArray())
                Object.DestroyImmediate(child.gameObject);
            MarkDirty(clone);
            Debug.Log("[SettingsLayoutBaker] 3D 보기 카드를 만들었다(말풍선·입력 카드 복제 — 머리만 남김)");
        }

        /// <summary>
        /// 행 안 버튼 옮기기(스펙 SettingsLayoutSpec.ButtonMoves — 캐릭터 앱 C4a): 출발 행("카드/행")의 버튼을 도착 행 맨 끝으로 옮긴다(이미 도착 행에 있으면 건너뜀 — 멱등).
        /// 두 행 모두 버튼이 줄 폭을 고르게 나누는 가로 레이아웃(CharacterUiBaker의 버튼 줄)이라 폭은 저절로 다시 나뉜다.
        /// </summary>
        static void MoveButtons(Dictionary<string, RectTransform> pages)
        {
            foreach (var (page, fromRow, button, toRow) in SettingsLayoutSpec.ButtonMoves)
            {
                var content = pages[page];
                var to = content.Find(toRow) ?? throw new Exception($"{page}: 도착 행 없음 — {toRow}");
                if (to.Find(button) != null) continue;
                var from = content.Find(fromRow) ?? throw new Exception($"{page}: 출발 행 없음 — {fromRow}");
                var b = from.Find(button) ?? throw new Exception($"{page}/{fromRow}: 버튼 없음 — {button}");
                b.SetParent(to, false);
                b.SetAsLastSibling();
                MarkDirty(b);
                Debug.Log($"[SettingsLayoutBaker] 버튼 옮김: {page}/{fromRow}/{button} → {toRow}");
            }
        }

        /// <summary>스펙 RetiredRows의 행을 지운다 — 그 행 아래 토글·드롭다운이 차지하던 위젯 배열 자리를 null로 비운 뒤 행을 파괴.
        /// 비운 자리 수(토글, 드롭다운)를 돌려준다(SelfCheck가 null 증가를 그만큼 허용).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — SelfCheck 요약 주석:

바꾸기 전:
```csharp
        /// 옮긴 카드)·씬 글자·창 제목·빨간 '설정 초기화' 카드. 어긋나면 예외. retired = 이번 실행에 없앤 행 때문에 비운 위젯 자리 수(그만큼만 null이 늘어도 된다).</summary>
```
바꾼 뒤:
```csharp
        /// 옮긴 카드)·씬 글자·창 제목·빨간 '설정 초기화' 카드·3D 보기 카드와 옮긴 버튼(C4a). 어긋나면 예외. retired = 이번 실행에 없앤 행 때문에 비운 위젯 자리 수(그만큼만 null이 늘어도 된다).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs` — SelfCheck — 옮긴 버튼·3D 보기 카드:

바꾸기 전:
```csharp
            // 프리팹 글자(스펙 PrefabTexts) — 저장된 에셋을 다시 열어 본다
            CheckPrefabTexts();
            Debug.Log("[SettingsLayoutBaker] SelfCheck 통과 — 탭 합치기·씬 글자 " + SettingsLayoutSpec.SceneTexts.Count + "곳·창 제목 "
                      + SettingsLayoutSpec.WindowTitles.Count + "곳·설정 초기화 카드·프리팹 글자 " + SettingsLayoutSpec.PrefabTexts.Count + "곳");
```
바꾼 뒤:
```csharp
            // 캐릭터 탭 구조(캐릭터 앱 C4a) — 옮긴 버튼이 도착 행에만 있고, 3D 보기 카드의 행마다 슬라이더·[처음으로]가 있으며(GUI/CharacterUi/CharacterCardController가
            // 이름으로 찾는다) 그 카드 머리에 '바로 저장' 배지가 없다([확인]·[취소]를 따른다)
            foreach (var (page, fromRow, button, toRow) in SettingsLayoutSpec.ButtonMoves)
            {
                Must(pages[page].Find(toRow + "/" + button) != null, $"{page}/{toRow}에 {button}이 없다");
                Must(pages[page].Find(fromRow + "/" + button) == null, $"{page}/{fromRow}에 {button}이 남아 있다");
            }
            var view = CardById(pages["Menu"], SettingsLayoutSpec.CharacterViewCardId);
            Must(view != null, "Menu에 3D 보기 카드(" + SettingsLayoutSpec.CharacterViewCardId + ")가 없다");
            foreach (var row in new[] { "LightIntensity", "CameraPitch", "CameraYaw" })
                Must(view.Find(row)?.GetComponentInChildren<Scrollbar>(true) != null && view.Find(row + "/ResetButton") != null,
                     $"3D 보기 카드 {row}에 슬라이더·[처음으로]가 없다");
            Must(view.Find(HeaderName + "/ImmediateBadge") == null, "3D 보기 카드 머리에 '바로 저장' 배지가 있다");

            // 프리팹 글자(스펙 PrefabTexts) — 저장된 에셋을 다시 열어 본다
            CheckPrefabTexts();
            Debug.Log("[SettingsLayoutBaker] SelfCheck 통과 — 탭 합치기·씬 글자 " + SettingsLayoutSpec.SceneTexts.Count + "곳·창 제목 "
                      + SettingsLayoutSpec.WindowTitles.Count + "곳·설정 초기화 카드·3D 보기 카드·버튼 옮기기 " + SettingsLayoutSpec.ButtonMoves.Count
                      + "곳·프리팹 글자 " + SettingsLayoutSpec.PrefabTexts.Count + "곳");
```

- [ ] **Step 5: 캐릭터 카드 — 새 자리에서 찾기**

[표정·모션 설정]은 [캐릭터 가져오기] 줄에서, 3D 행은 같은 Content의 '3D 캐릭터 보기' 카드에서 찾고, 2D 캐릭터면 카드째 숨긴다(상황 — 단계 표지와 합친다). 문구는 Task 4가 바꾼다:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — «// 3D 뷰 슬라이더(조명·피치·요, 디바운스 저장·취소 시 원복)를 »:

바꾸기 전:
```csharp
// 3D 뷰 슬라이더(조명·피치·요, 디바운스 저장·취소 시 원복)를 다룬다. 위젯 구조는 CharacterUiBaker가 굽고,
```
바꾼 뒤:
```csharp
// 3D 뷰 슬라이더(조명·피치·요, 디바운스 저장·취소 시 원복)를 다룬다. 위젯 구조는 CharacterUiBaker가 굽고, 3D 행은 캐릭터 카드 바로 아래 '3D 캐릭터 보기' 카드
// (SettingsLayoutSpec.CharacterViewCardId — SettingsLayoutBaker가 떼어 냈다, 캐릭터 앱 C4a)에, [표정·모션 설정]은 [캐릭터 가져오기]·[삭제] 줄에 있다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — «// 3D(VRM) 전용 뷰 슬라이더 — 즉시 반영 + 디바운스 저장(배»:

바꾸기 전:
```csharp
        // 3D(VRM) 전용 뷰 슬라이더 — 즉시 반영 + 디바운스 저장(배율 컨트롤러와 같은 취지). 2D 캐릭터면 행을 접는다.
        Scrollbar _light, _pitch, _yaw; Transform _lightRow, _pitchRow, _yawRow;
```
바꾼 뒤:
```csharp
        // 3D(VRM) 전용 뷰 슬라이더 — 즉시 반영 + 디바운스 저장(배율 컨트롤러와 같은 취지). 2D 캐릭터면 3D 보기 카드째 접는다.
        Scrollbar _light, _pitch, _yaw; Transform _lightRow, _pitchRow, _yawRow, _viewCard;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — «_openFolder = Btn("CharacterButtons2/Ope»:

바꾸기 전:
```csharp
            _openFolder = Btn("CharacterButtons2/OpenFolderButton"); _mapping = Btn("CharacterButtons2/MappingButton");
            _confirmRow = card.Find("CharacterConfirm")?.gameObject;
            _confirmText = card.Find("CharacterConfirm/ConfirmText")?.GetComponent<TMP_Text>();
            _confirmOk = Btn("CharacterConfirm/ConfirmOk"); _confirmCancel = Btn("CharacterConfirm/ConfirmCancel");
            _status = card.Find("CharacterStatus")?.GetComponentInChildren<TMP_Text>(true);
            _deleteLabel = _delete != null ? _delete.GetComponentInChildren<TMP_Text>(true) : null;
            _lightRow = card.Find("LightIntensity"); _light = _lightRow?.GetComponentInChildren<Scrollbar>(true);
            _pitchRow = card.Find("CameraPitch"); _pitch = _pitchRow?.GetComponentInChildren<Scrollbar>(true);
            _yawRow = card.Find("CameraYaw"); _yaw = _yawRow?.GetComponentInChildren<Scrollbar>(true);
            // 필수 검사에는 넣지 않는다 — 베이크 전 씬과의 호환(경고만).
            if (_light == null || _pitch == null || _yaw == null)
                Debug.LogWarning("[CharacterCard] 3D 뷰 슬라이더 행 없음 — Bake Character UI 재실행 필요");
```
바꾼 뒤:
```csharp
            _openFolder = Btn("CharacterButtons2/OpenFolderButton"); _mapping = Btn("CharacterButtons/MappingButton");   // [표정·모션 설정] — C4a에서 [캐릭터 가져오기] 줄로
            _confirmRow = card.Find("CharacterConfirm")?.gameObject;
            _confirmText = card.Find("CharacterConfirm/ConfirmText")?.GetComponent<TMP_Text>();
            _confirmOk = Btn("CharacterConfirm/ConfirmOk"); _confirmCancel = Btn("CharacterConfirm/ConfirmCancel");
            _status = card.Find("CharacterStatus")?.GetComponentInChildren<TMP_Text>(true);
            _deleteLabel = _delete != null ? _delete.GetComponentInChildren<TMP_Text>(true) : null;
            // 3D 행은 캐릭터 카드 바로 아래 '3D 캐릭터 보기' 카드에 있다(같은 Content의 형제 — 캐릭터 앱 C4a)
            _viewCard = card.parent != null ? card.parent.Find(OpenMascotAI.Settings.SettingsLayoutSpec.CharacterViewCardId) : null;
            _lightRow = _viewCard != null ? _viewCard.Find("LightIntensity") : null; _light = _lightRow?.GetComponentInChildren<Scrollbar>(true);
            _pitchRow = _viewCard != null ? _viewCard.Find("CameraPitch") : null; _pitch = _pitchRow?.GetComponentInChildren<Scrollbar>(true);
            _yawRow = _viewCard != null ? _viewCard.Find("CameraYaw") : null; _yaw = _yawRow?.GetComponentInChildren<Scrollbar>(true);
            // 필수 검사에는 넣지 않는다 — 베이크 전 씬과의 호환(경고만).
            if (_light == null || _pitch == null || _yaw == null)
                Debug.LogWarning("[CharacterCard] 3D 보기 카드(CharacterViewCard) 또는 그 슬라이더 행 없음 — SettingsLayoutBaker 재실행 필요");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — «// 상황 줄(3D일 때만) — 단계 표지와 합친다(SettingsUi.»:

바꾸기 전:
```csharp
            // 상황 줄(3D일 때만) — 단계 표지와 합친다(SettingsUi.SettingLevelTag, 스펙 2026-10-16 §4-5)
            if (_lightRow != null) SettingsUi.SettingLevelTag.SetContext(_lightRow.gameObject, is3d);
            if (_pitchRow != null) SettingsUi.SettingLevelTag.SetContext(_pitchRow.gameObject, is3d);
            if (_yawRow != null) SettingsUi.SettingLevelTag.SetContext(_yawRow.gameObject, is3d);
```
바꾼 뒤:
```csharp
            // 상황 카드(3D일 때만 — '3D 캐릭터 보기' 카드째) — 단계 표지와 합친다(SettingsUi.SettingLevelTag, 스펙 2026-10-16 §4-5)
            if (_viewCard != null) SettingsUi.SettingLevelTag.SetContext(_viewCard.gameObject, is3d);
```

- [ ] **Step 6: 베이크 전 — 컴파일과 표 테스트**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Settings.Tests.SettingLevelsTests|OpenMascotAI.Characters.Tests.CharacterUiModelTests|OpenMascotAI.Layout.Tests.SceneFontScaleTests", "-testResults", "$Proj\Logs\c4a_t3_pre.xml", "-logFile", "$Proj\Logs\c4a_t3_pre.log")
Read-TestRun "$Proj\Logs\c4a_t3_pre.xml"
Show-CompileErrors "$Proj\Logs\c4a_t3_pre.log"
```

Expected: `total=88 passed=86 failed=2`(SettingsLayoutSpec 25 + SettingLevels 30 + CharacterUiModel 31 + SceneFontScale 2), 실패는 씬 검사 둘 `MainScene_CarriesCharacterAndGraphicsTexts`·`MainScene_HasNoOldCharacterAndGraphicsTexts`(아직 굽지 않았다), `error CS` 없음(에디터 베이커·런타임 모두 컴파일된다). 다른 테스트가 실패하면 표(Step 3)를 고친다 — 굽기 전에 표가 맞아야 SelfCheck가 통과한다.

- [ ] **Step 7: 베이크(스크래치 사본) — `SettingsLayoutBaker` → `SettingTabOrderBaker`**

Step 6의 `Sync-Scratch` 뒤 사본은 실제 저장소와 같다. 베이커를 순서대로 한 번씩 돌린다(각각 Unity 한 번 — 베이커가 씬을 열고 저장한다):

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
$code = Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake", "-logFile", "$Proj\Logs\c4a_bake_layout.log")
"exit=$code"; Show-CompileErrors "$Proj\Logs\c4a_bake_layout.log"
Show-BakeLog "$Proj\Logs\c4a_bake_layout.log" "SettingsLayoutBaker"
```

Expected: `exit=0`, `error CS` 없음, `Exception` 줄 없음, 그리고 이 줄들(`전 …` 줄은 굽기 전 카드 목록이라 넘어간다):
- `[SettingsLayoutBaker] 3D 보기 카드를 만들었다(말풍선·입력 카드 복제 — 머리만 남김)`
- `[SettingsLayoutBaker] 버튼 옮김: Menu/CharacterCard/CharacterButtons2/MappingButton → CharacterCard/CharacterButtons`
- `[SettingsLayoutBaker] SelfCheck 통과 — 탭 합치기·씬 글자 35곳·창 제목 2곳·설정 초기화 카드·3D 보기 카드·버튼 옮기기 1곳·프리팹 글자 1곳`
- `[SettingsLayoutBaker] OK — Menu: CharacterCard → CharacterViewCard → SizeCard → BubbleInputCard → ReactionCard → EmotionImageCard | Graphic: TargetMonitorCard → PresetCard → FrameRateCard → AntiAliasingCard → GraphicsEtcCard | …`(뒤 페이지 — 소리·마이크·서버 연결·일반·잠금 — 의 카드 순서는 C3 끝과 같다)

`SelfCheck 실패: …`나 `…씬 드리프트…` 예외가 나오면 씬은 저장되지 않았다 — 메시지가 가리키는 표(Step 3)나 베이커(Step 4)를 고치고, `Sync-Scratch`(사본의 씬을 실제 것으로 되돌린다)부터 다시 한다. 이어서:

```powershell
$code = Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingTabOrderBaker.Bake", "-logFile", "$Proj\Logs\c4a_bake_tabs.log")
"exit=$code"; Show-BakeLog "$Proj\Logs\c4a_bake_tabs.log" "SettingTabOrderBaker"
Show-BakeChanges
```

Expected: `exit=0`, `[SettingTabOrderBaker] 세로 예산 — …`·`[SettingTabOrderBaker] OK — Nav_Live2D=캐릭터 / Nav_그래픽=그래픽 / …`(11탭 그대로 — 나브 버튼 삭제 줄은 없다), `Show-BakeChanges`: `바뀜: Assets\Scenes\MainScene.unity` 한 줄. 다른 파일이 보이면 옮기지 말고 무엇인지 본다(베이커가 씬 말고 다른 애셋을 고칠 일은 없다 — 프리팹 글자는 C3에서 이미 구웠다).

- [ ] **Step 8: 구운 씬을 실제 저장소로, 멱등 확인**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Copy-BakedFile $Scene
git diff --stat -- OpenMascotAI_Client/Assets/Scenes/MainScene.unity
Sync-Scratch
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake", "-logFile", "$Proj\Logs\c4a_bake_layout2.log") | Out-Null
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingTabOrderBaker.Bake", "-logFile", "$Proj\Logs\c4a_bake_tabs2.log") | Out-Null
Show-BakeLog "$Proj\Logs\c4a_bake_layout2.log" "SettingsLayoutBaker" | Select-String "만들었다|버튼 옮김|SelfCheck"
Test-FileSame $Scene
```

Expected: `Copy-BakedFile`이 `True`; `git diff --stat`에 `MainScene.unity` 한 줄(수백 줄 바뀜 — 카드를 복제하고 행·버튼을 옮기면 그 아래 오브젝트의 부모·순서가 바뀐다); 두 번째 굽기에는 `만들었다`·`버튼 옮김` 줄이 없고 `SelfCheck 통과` 줄만 있다; `Test-FileSame`이 `True`(다시 구워도 씬이 같다 — 멱등). `False`면 두 씬을 `git diff --no-index`로 견줘 무엇이 매번 바뀌는지 보고 멈춘다(커밋하지 않는다).

- [ ] **Step 9: 베이크 뒤 테스트**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Settings.Tests.SettingLevelsTests|OpenMascotAI.Characters.Tests.CharacterUiModelTests|OpenMascotAI.Layout.Tests.SceneFontScaleTests", "-testResults", "$Proj\Logs\c4a_t3.xml", "-logFile", "$Proj\Logs\c4a_t3.log")
Read-TestRun "$Proj\Logs\c4a_t3.xml"
```

Expected: `total=88 passed=88 failed=0`.

- [ ] **Step 10: 번역 표 — `sync` 한 번, 채움 하나**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +42 −36 → 999개`, `web: +0 −0 → 1702개`. 지운 것은 씬에서 사라진 옛 칸 이름·버튼·선택지 36개("가져오기"·"매핑 편집"·"폴더 열기"·"텍스처 품질"·"조명 밝기 (3D)"·"상하 회전 (3D)"·"좌우 회전 (3D)"·"사이즈"·"말풍선 표시"·"입력창 표시"·"폰트 크기"·"마우스 추적"·"랜덤 속도"·"최대 시간"·"최소 시간"·"재생 간격"·"생각중"·옛 감정 이미지 안내·옛 확인 줄 자리 글·"모니터 선택"·"프리셋"·"프레임 제한"·"안티앨리어싱"·"이방성텍스쳐"·"렌더링 품질"·선택지 "제거"·"전부"·"입력창 항상 표시"·"입력창 근접 시 표시"·"입력창 숨김 (목소리로만)"·"압축(BC3)"·"축소 4096"·"축소 2048"·"끄기"·"켜기"·"중간"), 더한 것은 아래 채움의 항목이다(옛 카드 머리 "캐릭터 사이즈 설정"·"미리 설정" 등은 씬의 다른 옛 제목 잔재에 남아 지워지지 않는다). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c4a_t3_client.json`

```json
{
 "3D 캐릭터 보기": "3D character view",
 "가장 길게": "Longest",
 "가장 짧게": "Shortest",
 "간격": "Interval",
 "간격 무작위": "Random interval",
 "감정 카드와 대화 기록 창 프로필에 쓰여요. PNG·JPG(배경이 투명하면 좋아요). 비워 두면 기본 그림을 써요.": "Used for the emotion card and the profile in the chat history window. PNG or JPG (a transparent background works best). Leave it empty to use the default image.",
 "계단 현상 줄이기(안티앨리어싱)": "Smooth jagged edges (anti-aliasing)",
 "그림 해상도": "Texture resolution",
 "글자 크기": "Text size",
 "끔": "Off",
 "더 줄이기(2048)": "Reduce more (2048)",
 "렌더링 방식(개발용)": "Render path (dev)",
 "마우스 따라보기": "Follow the mouse",
 "말풍선": "Speech bubble",
 "매우 높음": "Very high",
 "메모리 절약(BC3)": "Save memory (BC3)",
 "모두": "All",
 "반응": "Reactions",
 "방식": "Method",
 "비스듬한 면 선명하게(이방성 필터링)": "Anisotropic filtering",
 "세부": "Details",
 "수직 동기화(VSync)": "Vertical sync (VSync)",
 "숨김 (목소리로만)": "Hidden (voice only)",
 "위아래 각도": "Vertical angle",
 "입력창": "Input box",
 "전체 품질": "Overall quality",
 "조명 밝기": "Light brightness",
 "좌우 각도": "Horizontal angle",
 "줄이기(4096)": "Reduce (4096)",
 "직접 설정": "Custom",
 "처음으로": "Reset",
 "최고": "Highest",
 "최저": "Lowest",
 "캐릭터 가까이 가면": "Near the character",
 "캐릭터 크기": "Character size",
 "캐릭터 폴더 열기": "Open character folder",
 "캐릭터를 띄울 모니터": "Show the character on",
 "켬": "On",
 "크기": "Size",
 "프레임": "Frame rate",
 "항상": "Always",
 "화면 품질": "Display quality"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c4a_t3_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `client: 42개 채움`, `[]`, `OK`. 화면 품질 선택지 '보통'은 소리·마이크·일반 탭과 같은 키라 번역 표의 영어 그대로 "Normal"이다(이 계획에서 정한 것).

- [ ] **Step 11: 정적 게이트 — 고급 칸 예외 둘, 기준치 줄이기, 스크립트 테스트**

```powershell
& $PY scripts/ui/check_client_copy.py
```

Expected: 종료 코드 1 — `새 위반: banned|ko|vsync||수직 동기화(VSync)`·`새 위반: banned|en|vsync||수직 동기화(VSync)`(그래픽 탭 '프레임' 카드 — 고급 전용 칸의 기술 이름)과 고쳐짐 4(아래), `위반 188건 · 기준치 189건 · 예외 1건 · 새 위반 2 · 고쳐짐 4`. 고급 화면은 금지어 검사 대상이 아니므로 이 둘을 근거와 함께 예외로 둔다(정적 게이트의 머리 주석 — "고급 전용·사용자 데이터 틀은 exceptions에 근거와 함께"). 다른 새 위반이 있으면 멈추고 그 문구(또는 채움의 영어)를 고친다.

편집 `scripts/ui/client_copy_gate.json` — 예외 두 줄을 Task 0의 예외 앞에(도구가 쓰는 꼴 — id 순, 한 칸 들여쓰기):

바꾸기 전:
```json
 "exceptions": [
  {
   "id": "haeyo|ko|hamnida|관리 패널 화면|문제가 생겼습니다",
```
바꾼 뒤:
```json
 "exceptions": [
  {
   "id": "banned|en|vsync||수직 동기화(VSync)",
   "reason": "그래픽 탭 '프레임' 카드(고급 전용) 칸 이름 — 고급 화면은 기술 이름을 쉬운 말과 함께 쓴다(스펙 2026-10-16 character-app-ui §3-2·§5-1, 캐릭터 앱 C4a)"
  },
  {
   "id": "banned|ko|vsync||수직 동기화(VSync)",
   "reason": "그래픽 탭 '프레임' 카드(고급 전용) 칸 이름 — 고급 화면은 기술 이름을 쉬운 말과 함께 쓴다(스펙 2026-10-16 character-app-ui §3-2·§5-1, 캐릭터 앱 C4a)"
  },
  {
   "id": "haeyo|ko|hamnida|관리 패널 화면|문제가 생겼습니다",
```

옛 씬 글이 사라져 기준치 4건이 고쳐졌다('매핑 편집' 금지어·옛 이름 2, 합니다체 2 — 옛 감정 이미지 안내·옛 확인 줄 자리 글):

```powershell
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: 첫 실행 종료 코드 1 — `고쳐짐(기준치에서 지운다 — --prune): …` 4줄, `위반 188건 · 기준치 189건 · 예외 3건 · 새 위반 0 · 고쳐짐 4`; `--prune` → `기준치 −4 · 예외 −0 → 기준치 185건`; 다시 → `위반 188건 · 기준치 185건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`(위반 188 = 기준치 185 + 예외 3); `P+2 passed, S skipped`.

- [ ] **Step 12: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SettingsLayoutBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs OpenMascotAI_Client/Assets/Scenes/MainScene.unity OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 캐릭터·그래픽 탭 글자 표와 베이크 — 3D 행을 새 '3D 캐릭터 보기' 카드로 떼어 내기(말풍선·입력 카드 복제, [처음으로]), [표정·모션 설정]을 [캐릭터 가져오기]·[삭제] 줄로(ButtonMoves), [캐릭터 폴더 열기] 줄 고급, 칸 이름 30곳·카드 머리 7·선택지 8행 쉬운 말(화면 품질 최저~직접 설정, 끔/켬/절반, 말풍선 끔/알림만/모두 등 — 인덱스 그대로), 확인 줄 자리 글 비움, SettingsLayoutBaker → SettingTabOrderBaker로 MainScene 베이크(멱등 확인), 번역 표 sync, 정적 게이트 기준치 189 → 185·고급 칸 '수직 동기화(VSync)' 예외 — 스펙 2026-10-16 character-app-ui §2-5·§3-1·§3-2·§5, 캐릭터 앱 C4a

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 4: 캐릭터 탭 런타임 — 맨 위 안내 줄·[관리 패널 열기], 카드 문구·상태 줄·실패 알림('▸ 자세히'), 크기 %, 감정 이미지 결과, 대화 기록 창 이름

화면에 붙인다(스펙 §3-1·§5-1·§5-5·§8-4). ① 캐릭터 탭 맨 위 안내 줄 — 새 `GUI/SettingsUi/CharacterServerHint`: 자비스 탭의 비활성 RowTemplate(라벨 + 버튼)을 C3의 `ServerStatusExtras.CloneRow`로 복제해 캐릭터 페이지 Content 맨 위에 둔다(카드가 아니다 — 이름 앞붙이 `SettingLevels.RuntimeRowPrefix`라 기동 자가 점검·표지 없는 줄 찾기 밖, 어느 보기에서나 보인다). 서버가 이 컴퓨터면 "이름·성격·목소리는 서버에서 정해요." + [관리 패널 열기](C3의 `ControlPanelFinder.Open` — 창 제목 → 포트 → 브라우저, **아무것도 실행하지 않는다**; 찾지 못하면 그 아래 "관리 패널이 꺼져 있어요. …" + [켜는 방법 보기 ↗] — 서버 연결 탭 상태 카드와 같은 말·같은 서비스), 다른 PC면 버튼 없이 두 문장("… 서버 PC({주소})의 관리 패널에서 바꿀 수 있어요."). 관리 패널 찾기는 버튼을 눌렀을 때만 한다(스펙 §8-4 '늘 돌지 않는다'); 글은 페이지가 보이는 동안 0.5초마다 서버 주소를 따라간다. 그래서 `ServerStatusExtras`의 복제·버튼 글 도우미 둘을 `internal`로 열고, 복제한 줄의 라벨을 줄 높이(44px)만큼 위아래로 늘린다 — 템플릿 라벨은 가운데 앵커에 높이 34px 고정이라 두 줄(16pt 약 40px)이 들어가지 못해 첫 줄 끝에서 말줄임이 됐다(2026-10-17 무거운 확인의 실빌드 캡처 — 다른 PC 두 문장이 "… 서버 PC(192.0.2.1)의 관리…", '직접 설정' 안내가 "…(최대…"로 잘렸다; 서버 연결 탭의 C3 줄도 같은 도우미라 함께 두 줄이 된다). ② 캐릭터 카드(`CharacterCardController`): [삭제] 자리 버튼 글·색([삭제]는 위험색, [처음 상태로 되돌리기]는 씬의 평소 색)·확인 줄 글·확인 버튼 글·파일 고르기 창을 Task 2의 모델로, 실패는 `ShowFailure`(알림 제목·본문·'▸ 자세히' + 상태 줄에 본문)로 — [처음 상태로 되돌리기] 실패에도 카드를 다시 맞춘다(전에는 잠긴 채 남을 수 있었다), 상태 줄은 글이 있을 때만 보인다(기본 보기에서 카드 아래 빈 줄 자리 — C2 계획이 미룬 것; 가져오기 진행률은 파일마다 글을 바꾸므로 보임이 바뀔 때만 `SetContext`). ③ `CharacterAlert`: 세 번째 인자 detail(이유 원문)이 있으면 본문과 [확인] 줄 사이에 C2의 `DetailToggle`('▸ 자세히' — 접힌 채, 펼친 글은 기본 화면 글 검사 밖)을 보이고, 판(Alert)의 세로 레이아웃이 자식 높이를 정하게 바꾸고(붙박이 줄 — 머리·본문·[확인] 줄 — 은 지금 높이를 LayoutElement로 고정, ✕는 그대로 레이아웃 밖) 판에 세로 맞춤을 달아 자세히만큼 늘게 한다 — 높이를 제어하지 않는 그룹 아래 자세히의 맞춤만으로는 펼친 높이가 판에 한 박자 늦게 들어가 원문·[복사]가 [확인] 줄과 겹쳤다(2026-10-17 실빌드 캡처 — '그룹 밑 맞춤' 교훈과 같다). [확인] 버튼 글은 보일 때마다 `Loc.T("확인")`(씬의 알림이 프리팹 글 'Ok'를 그대로 갖고 있었다 — 같은 캡처). 부팅 알림 본문도 모델로(`UiRuntimeBootstrap.Core`). ④ 크기 칸 값(`SideBarManager`)은 슬라이더·Ctrl+휠 두 길 모두 `ScaleMath.PercentLabel`. ⑤ 감정 이미지 카드 결과 글 해요체, 대화 기록 창 어시스턴트 이름은 `ChatSpeakerName.Assistant`. ⑥ 검사 인자 `-characteralert [-characteralertdelay 초]`: 예시 실패(가져오기 — 본문 + 자세히 원문)를 띄워 접힌 판의 사각형을 로그로 남기고 1.5초 뒤(바깥 촬영이 로그를 읽고 찍을 시간 — 바로 펼치면 두 장 모두 펼친 판이 됐다) 펼친 판의 사각형을 남기며 `-uitextdump`면 "alert/character"로 글을 모은다(Task 6·7의 무인 확인 — 저장하지 않는다).

이 Task는 런타임 배선이라 새 EditMode 테스트가 없다 — 판정·문구는 Task 1·2가 시험했고, 화면은 Task 6의 실빌드 글 쏟기와 Task 7 캡처가 본다.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/CharacterServerHint.cs` (+ `.meta`)
- Modify: `…/GUI/SettingsUi/ServerStatusExtras.cs`, `…/GUI/CharacterUi/CharacterAlert.cs`, `…/GUI/CharacterUi/CharacterCardController.cs`, `…/GUI/SideBarManager.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.Core.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs`, `…/GUI/CharacterUi/EmotionImageCardController.cs`, `…/GUI/Log/LogController.Rows.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구)

- [ ] **Step 1: 실패 알림의 '▸ 자세히'(`CharacterAlert`)**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterAlert.cs` — «// UiRuntimeBootstrap.Windows가 부팅 시 Wire»:

바꾸기 전:
```csharp
// UiRuntimeBootstrap.Windows가 부팅 시 Wire(dimmers)로 ok 버튼을 걸고, 이후 어디서든 Show(title, message).
// EN: Static helper for the baked character alert popup. Wired once at boot by UiRuntimeBootstrap.Windows;
//     CharacterUi controllers call Show(title, message) to report failures.
// ──────────────────────────────────────────────────────────────────────────────
```
바꾼 뒤:
```csharp
// UiRuntimeBootstrap.Windows가 부팅 시 Wire(dimmers)로 ok 버튼을 걸고, 이후 어디서든 Show(title, message[, detail]).
// detail(이유 원문·파일·경로)이 있으면 본문과 [확인] 사이에 '▸ 자세히'(GUI/Widgets/DetailToggle — 접힌 채, 펼친 글은 기본 화면 글 검사 밖)를 보인다
// (스펙 2026-10-16 character-app-ui §5-1, 캐릭터 앱 C4a). 팝업 판(Alert)의 세로 레이아웃이 자식 높이를 정하게 하고(붙박이 줄은 지금 높이로 고정) 판에 맞춤
// (ContentSizeFitter)을 달아 자세히가 보이거나 펼쳐지면 그만큼 늘고, 없으면 원래 높이로 돌아온다. [확인] 글은 보일 때마다 지금 언어로(프리팹 글 'Ok'가 남아 있었다).
// 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// EN: Static helper for the baked character alert popup. Wired once at boot by UiRuntimeBootstrap.Windows;
//     CharacterUi controllers call Show(title, message[, detail]) to report failures — the raw detail goes into a Details fold.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Localization;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterAlert.cs` — `Name` 근처:

바꾸기 전:
```csharp
        const string Name = "CharacterAlert";   // Dimmers 아래 팝업 오브젝트 이름(베이커와 합의)
        static Transform s_dimmers;             // Wire가 받은 Dimmers 루트 — 팝업은 매번 여기서 다시 찾는다(씬 재로드 대비)
```
바꾼 뒤:
```csharp
        const string Name = "CharacterAlert";   // Dimmers 아래 팝업 오브젝트 이름(베이커와 합의)
        const string DetailName = "Detail";      // Alert 아래 '▸ 자세히' 오브젝트 이름(런타임 생성)
        const float DetailFontSize = 16f;        // 팝업 버튼 글과 같은 크기(본문 20 · 버튼 16)
        static Transform s_dimmers;             // Wire가 받은 Dimmers 루트 — 팝업은 매번 여기서 다시 찾는다(씬 재로드 대비)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterAlert.cs` — `Show` 근처:

바꾸기 전:
```csharp
        public static void Show(string title, string message)
        {
            var popup = Popup();
            if (popup == null) { Debug.LogWarning($"[CharacterAlert:{title}] {message}"); return; }
            var head = popup.Find("Alert/Head/Text (TMP)")?.GetComponent<TMP_Text>();
            var main = popup.Find("Alert/Main/Text (TMP)")?.GetComponent<TMP_Text>();
            if (head != null) head.text = title;
            if (main != null) main.text = message;
            popup.gameObject.SetActive(true);
            popup.SetAsLastSibling();
```
바꾼 뒤:
```csharp
        public static void Show(string title, string message) => Show(title, message, null);

        /// <summary>
        /// 제목·본문을 채우고 detail(이유 원문 — 비면 숨김)을 '▸ 자세히'에 접어 둔 채 팝업을 맨 위에 띄운다(캐릭터 앱 C4a). 팝업이 없으면 경고 로그로 대신한다.
        /// 메인스레드 전용.
        /// </summary>
        public static void Show(string title, string message, string detail)
        {
            var popup = Popup();
            if (popup == null) { Debug.LogWarning($"[CharacterAlert:{title}] {message}" + (string.IsNullOrEmpty(detail) ? "" : " — " + detail)); return; }
            var head = popup.Find("Alert/Head/Text (TMP)")?.GetComponent<TMP_Text>();
            var main = popup.Find("Alert/Main/Text (TMP)")?.GetComponent<TMP_Text>();
            if (head != null) head.text = title;
            if (main != null) main.text = message;
            var okLabel = popup.Find("Alert/Bottom/ok")?.GetComponentInChildren<TMP_Text>(true);
            if (okLabel != null) okLabel.text = Loc.T("확인");   // 프리팹 글 'Ok'가 남아 있었다(2026-10-17 실빌드 캡처) — 보일 때마다 지금 언어로
            var toggle = EnsureDetail(popup, main);
            if (toggle != null)
            {
                toggle.SetExpanded(false);
                toggle.SetDetail(detail ?? "");   // 비면 접힘 줄째 숨는다(DetailToggle)
            }
            popup.gameObject.SetActive(true);
            popup.SetAsLastSibling();
        }

        /// <summary>팝업 판(Alert)의 화면 사각형용 — 무인 촬영(-characteralert)이 쓴다. 팝업이 없으면 null.</summary>
        public static RectTransform Panel() => Popup() != null ? Popup().Find("Alert") as RectTransform : null;

        /// <summary>그 팝업의 '▸ 자세히'(없으면 만든 것) — 무인 촬영이 펼칠 때 쓴다. 팝업·본문 글이 없으면 null.</summary>
        public static DetailToggle DetailFold()
        {
            var popup = Popup();
            return popup != null ? EnsureDetail(popup, popup.Find("Alert/Main/Text (TMP)")?.GetComponent<TMP_Text>()) : null;
        }

        /// <summary>
        /// Alert 아래 '▸ 자세히'를 찾거나 본문과 [확인] 줄(Bottom) 사이에 만든다(글꼴은 본문에서 빌린다 — 런타임 TMP 기본 글꼴에는 한글이 없다). Alert의 세로 레이아웃을
        /// 높이 제어형으로 바꾸고(MakeHeightDriven) 세로 맞춤을 달아 자세히 높이만큼 늘게 한다. 만들 수 없으면 null.
        /// </summary>
        static DetailToggle EnsureDetail(Transform popup, TMP_Text fontSource)
        {
            var alert = popup.Find("Alert");
            if (alert == null) return null;
            var existing = alert.Find(DetailName);
            if (existing != null) return existing.GetComponent<DetailToggle>();
            var toggle = DetailToggle.Create(alert, fontSource, DetailName, DetailFontSize);
            if (toggle == null) return null;
            var inset = toggle.GetComponent<VerticalLayoutGroup>();
            if (inset != null) inset.padding = new RectOffset(20, 20, 0, 6);   // 판 가장자리에서 띄운다
            var bottom = alert.Find("Bottom");
            if (bottom != null) toggle.transform.SetSiblingIndex(bottom.GetSiblingIndex());
            MakeHeightDriven(alert, toggle.transform);
            if (alert.GetComponent<ContentSizeFitter>() == null)
                alert.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return toggle;
        }

        /// <summary>
        /// 판(Alert)의 세로 레이아웃이 자식 높이를 정하게 한다 — 붙박이 줄(머리·본문·[확인] 줄)은 지금 높이를 LayoutElement로 고정하고(레이아웃을 건너뛰는 ✕는 그대로)
        /// 자세히는 제 선호 높이를 쓴다. 높이를 제어하지 않는 그룹 아래 자세히의 맞춤만으로는 펼친 높이가 판에 한 박자 늦게 들어가 [확인] 줄과 겹쳤다(2026-10-17
        /// 실빌드 캡처 — '그룹 밑 맞춤' 교훈과 같다). 이미 높이를 제어하면 그대로 둔다.
        /// </summary>
        static void MakeHeightDriven(Transform alert, Transform detail)
        {
            var group = alert.GetComponent<VerticalLayoutGroup>();
            if (group == null || group.childControlHeight) return;
            foreach (Transform child in alert)
            {
                if (child == detail || !(child is RectTransform rt)) continue;
                if (!child.TryGetComponent(out LayoutElement le)) le = child.gameObject.AddComponent<LayoutElement>();
                if (le.ignoreLayout) continue;
                if (le.preferredHeight < 0f) { le.minHeight = rt.rect.height; le.preferredHeight = rt.rect.height; }
            }
            group.childControlHeight = true;
            group.childForceExpandHeight = false;
```

- [ ] **Step 2: 캐릭터 카드 — 문구·삭제 빨강·상태 줄·실패 알림**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — `ViewSaveDebounce` 근처:

바꾸기 전:
```csharp
    /// 설정창 캐릭터 탭 "캐릭터" 카드 배선(스펙 §6.2). 선택·가져오기·삭제/기본 복원·폴더 열기·텍스처 품질·매핑 창 열기.
    /// 즉시 반영·즉시 저장 — 설정창 Draft/Apply/Cancel 대상이 아니다(스펙 예외).
    /// </summary>
    public sealed class CharacterCardController : MonoBehaviour
    {
        CharacterHost _host; CharacterScaleController _scale; Transform _card; GameObject _mappingPanel;
        RectTransform _settingsWindow;   // 첫 열기 배치 기준(설정창) — 없으면 배치를 생략한다
        TMP_Dropdown _select, _quality; Button _import, _delete, _openFolder, _mapping, _confirmOk, _confirmCancel;
        GameObject _confirmRow; TMP_Text _confirmText, _status, _deleteLabel;
        // 3D(VRM) 전용 뷰 슬라이더 — 즉시 반영 + 디바운스 저장(배율 컨트롤러와 같은 취지). 2D 캐릭터면 3D 보기 카드째 접는다.
        Scrollbar _light, _pitch, _yaw; Transform _lightRow, _pitchRow, _yawRow, _viewCard;
        bool _viewSaveDirty; float _viewSaveDue; const float ViewSaveDebounce = 0.5f;
        /// <summary>설정창 수명 동안의 3D 뷰 원복용 스냅숏 — 규칙과 검증은 CharacterViewSnapshot에 있다.</summary>
        readonly OpenMascotAI.Settings.CharacterViewSnapshot _viewSnapshot = new OpenMascotAI.Settings.CharacterViewSnapshot();
        CharacterUiModel.Options _options = new CharacterUiModel.Options();   // 선택 드롭다운의 라벨↔id 대응(Refresh마다 재생성)
        string _lastError = "";                   // 상태줄에 보여 줄 마지막 실패 메시지(성공 시 비움)
```
바꾼 뒤:
```csharp
    /// 설정창 캐릭터 탭 "캐릭터" 카드 배선(스펙 §6.2). 선택·가져오기·삭제/처음 상태로 되돌리기·폴더 열기·그림 품질·표정·모션 창 열기.
    /// 즉시 반영·즉시 저장 — 설정창 Draft/Apply/Cancel 대상이 아니다(스펙 예외). 문구는 Characters/Ui/CharacterUiModel(캐릭터 앱 C4a — 해요체, 실패는 제목·본문 + 이유 원문 '▸ 자세히').
    /// </summary>
    public sealed class CharacterCardController : MonoBehaviour
    {
        CharacterHost _host; CharacterScaleController _scale; Transform _card; GameObject _mappingPanel;
        RectTransform _settingsWindow;   // 첫 열기 배치 기준(설정창) — 없으면 배치를 생략한다
        TMP_Dropdown _select, _quality; Button _import, _delete, _openFolder, _mapping, _confirmOk, _confirmCancel;
        GameObject _confirmRow, _statusRow; TMP_Text _confirmText, _status, _deleteLabel;   // 상태 줄은 글이 있을 때만 보인다(C4a — 빈 줄 자리)
        Color _deleteLabelColor;   // [삭제] 자리 버튼 글의 씬 색 — [처음 상태로 되돌리기]일 때 되돌린다([삭제]는 위험색, C4a)
        // 3D(VRM) 전용 뷰 슬라이더 — 즉시 반영 + 디바운스 저장(배율 컨트롤러와 같은 취지). 2D 캐릭터면 3D 보기 카드째 접는다.
        Scrollbar _light, _pitch, _yaw; Transform _lightRow, _pitchRow, _yawRow, _viewCard;
        bool _viewSaveDirty; float _viewSaveDue; const float ViewSaveDebounce = 0.5f;
        /// <summary>설정창 수명 동안의 3D 뷰 원복용 스냅숏 — 규칙과 검증은 CharacterViewSnapshot에 있다.</summary>
        readonly OpenMascotAI.Settings.CharacterViewSnapshot _viewSnapshot = new OpenMascotAI.Settings.CharacterViewSnapshot();
        CharacterUiModel.Options _options = new CharacterUiModel.Options();   // 선택 드롭다운의 라벨↔id 대응(Refresh마다 재생성)
        string _lastError = "";                   // 상태줄에 보여 줄 마지막 실패 본문(쉬운 말 — 이유 원문은 알림의 '▸ 자세히', 성공 시 비움)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — «_status = card.Find("CharacterStatus")?.»:

바꾸기 전:
```csharp
            _status = card.Find("CharacterStatus")?.GetComponentInChildren<TMP_Text>(true);
            _deleteLabel = _delete != null ? _delete.GetComponentInChildren<TMP_Text>(true) : null;
```
바꾼 뒤:
```csharp
            _statusRow = card.Find("CharacterStatus")?.gameObject;
            _status = _statusRow != null ? _statusRow.GetComponentInChildren<TMP_Text>(true) : null;
            _deleteLabel = _delete != null ? _delete.GetComponentInChildren<TMP_Text>(true) : null;
            if (_deleteLabel != null) _deleteLabelColor = _deleteLabel.color;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — «if (_deleteLabel != null) _deleteLabel.t»:

바꾸기 전:
```csharp
            if (_deleteLabel != null) _deleteLabel.text = isDefault ? Loc.T("기본 캐릭터 복원") : Loc.T("삭제");
```
바꾼 뒤:
```csharp
            if (_deleteLabel != null)
            {
                _deleteLabel.text = CharacterUiModel.DeleteButtonLabel(isDefault);
                // 지우기는 되돌릴 수 없는 일이라 빨강(공통 §6-2), 처음 상태로 되돌리기는 씬의 평소 색(스펙 §3-1 — '삭제(빨강)')
                _deleteLabel.color = isDefault ? _deleteLabelColor : OpenMascotAI.Layout.UiTheme.Danger;
            }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — `ShowStatus` 근처:

바꾸기 전:
```csharp
            if (_status != null) _status.text = CharacterUiModel.StatusText(busy, _lastError);
```
바꾼 뒤:
```csharp
            ShowStatus(CharacterUiModel.StatusText(busy, _lastError));
        }

        /// <summary>
        /// 상태 줄 글을 바꾸고, 글이 있을 때만 줄을 보인다(캐릭터 앱 C4a — 기본 보기에서 캐릭터 카드 아래 빈 줄 자리를 없앤다, C2 계획이 미룬 것). 기본 줄이라
        /// 단계 표지가 없어 SetContext가 바로 SetActive한다(투명 창 알파 0 프레임 금지). 보임이 바뀔 때만 부른다 — 가져오기 진행률은 파일마다 글을 바꾼다.
        /// </summary>
        void ShowStatus(string text)
        {
            if (_status != null) _status.text = text ?? "";
            bool show = !string.IsNullOrEmpty(text);
            if (_statusRow != null && SettingsUi.SettingLevelTag.IsContextVisible(_statusRow) != show) SettingsUi.SettingLevelTag.SetContext(_statusRow, show);
        }

        /// <summary>실패 알림(CharacterAlert — 제목 = 하려던 일, 본문 = 무슨 일인지 + 할 일, 이유 원문 = '▸ 자세히')을 띄우고 상태 줄에 본문을 남긴다.</summary>
        void ShowFailure(CharacterUiModel.CardFailure failure, string reason)
        {
            _lastError = CharacterUiModel.FailureBody(failure, reason);
            CharacterAlert.Show(CharacterUiModel.FailureTitle(failure), _lastError, CharacterUiModel.FailureDetail(failure, reason));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — «if (!ok) { _lastError = err; CharacterAl»:

바꾸기 전:
```csharp
                if (!ok) { _lastError = err; CharacterAlert.Show(Loc.T("캐릭터 교체 실패"), err); }
```
바꾼 뒤:
```csharp
                if (!ok) ShowFailure(CharacterUiModel.CardFailure.Switch, err);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — «_host.ReloadCurrent((ok, err) => { if (!»:

바꾸기 전:
```csharp
            _host.ReloadCurrent((ok, err) => { if (!ok) { _lastError = err; CharacterAlert.Show(Loc.T("재로드 실패"), err); } Refresh(); });
```
바꾼 뒤:
```csharp
            _host.ReloadCurrent((ok, err) => { if (!ok) ShowFailure(CharacterUiModel.CardFailure.Reload, err); Refresh(); });
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — «/// <summary>[가져오기] — 파일 대화상자(앱 창을 소유자로)»:

바꾸기 전:
```csharp
        /// <summary>[가져오기] — 파일 대화상자(앱 창을 소유자로)로 model3.json/.vrm을 고르면 워커 스레드 복사 뒤 그 캐릭터로 교체한다.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>[캐릭터 가져오기] — 파일 대화상자(앱 창을 소유자로)로 model3.json/.vrm을 고르면 워커 스레드 복사 뒤 그 캐릭터로 교체한다.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — `OnDeleteOrRestore` 근처:

바꾸기 전:
```csharp
            try { picked = WindowsFileBrowser.ShowDialog(Loc.T("캐릭터 모델 선택"), Loc.T("캐릭터 모델 (*.model3.json;*.vrm)|*.model3.json;*.vrm|Live2D (*.model3.json)|*.model3.json|VRM (*.vrm)|*.vrm"), "json", null, owner); }
            finally { if (app != null && owner != System.IntPtr.Zero) app.SetWindows(); }   // 최상위·클릭스루 상태 복원
            if (picked == null || picked.Length == 0) return;
            // 복사는 워커 스레드에서 돈다 — 그동안 카드를 잠그고 진행률을 상태줄에 보여 준다.
            _lastError = ""; SetBusy(true);
            _host.ImportAsync(picked[0],
                (d, t) => { if (_status != null) _status.text = t > 0 ? Loc.F("복사 중… {0}/{1}", d, t) : Loc.T("복사 중…"); },
                r =>
                {
                    if (!r.Success) { _lastError = r.Error; CharacterAlert.Show(Loc.T("가져오기 실패"), r.Error); Refresh(); return; }
                    Switch(r.Entry.Id);   // 가져온 캐릭터로 곧바로 교체(Switch가 다시 잠그고 끝나면 Refresh)
                });
        }

        /// <summary>[삭제]/[기본 캐릭터 복원] — 바로 실행하지 않고 확인 행을 켠다(문구·확인 버튼 라벨은 기본 캐릭터 여부로 갈린다).</summary>
        void OnDeleteOrRestore()
        {
            if (_host.Current == null || _confirmRow == null) return;
            bool isDefault = _host.Current.Entry.IsDefault;
            if (_confirmText != null) _confirmText.text = isDefault
                ? Loc.T("기본 캐릭터를 동봉 원본으로 되돌릴까요? 매핑 변경이 사라집니다.")
                : Loc.F("'{0}' 캐릭터를 삭제할까요? 폴더가 통째로 지워집니다.", _host.Current.Entry.DisplayName);
            var okLabel = _confirmOk != null ? _confirmOk.GetComponentInChildren<TMP_Text>(true) : null;
            if (okLabel != null) okLabel.text = isDefault ? Loc.T("복원") : Loc.T("삭제");
```
바꾼 뒤:
```csharp
            try { picked = WindowsFileBrowser.ShowDialog(CharacterUiModel.ImportDialogTitle, CharacterUiModel.ImportDialogFilter, "json", null, owner); }
            finally { if (app != null && owner != System.IntPtr.Zero) app.SetWindows(); }   // 최상위·클릭스루 상태 복원
            if (picked == null || picked.Length == 0) return;
            // 복사는 워커 스레드에서 돈다 — 그동안 카드를 잠그고 진행률을 상태줄에 보여 준다.
            _lastError = ""; SetBusy(true);
            _host.ImportAsync(picked[0],
                (d, t) => ShowStatus(t > 0 ? Loc.F("복사 중… {0}/{1}", d, t) : Loc.T("복사 중…")),
                r =>
                {
                    if (!r.Success) { ShowFailure(CharacterUiModel.CardFailure.Import, r.Error); Refresh(); return; }
                    Switch(r.Entry.Id);   // 가져온 캐릭터로 곧바로 교체(Switch가 다시 잠그고 끝나면 Refresh)
                });
        }

        /// <summary>[삭제]/[처음 상태로 되돌리기] — 바로 실행하지 않고 확인 행을 켠다(문구·확인 버튼 라벨은 기본 캐릭터 여부로 갈린다 — CharacterUiModel).</summary>
        void OnDeleteOrRestore()
        {
            if (_host.Current == null || _confirmRow == null) return;
            bool isDefault = _host.Current.Entry.IsDefault;
            if (_confirmText != null) _confirmText.text = CharacterUiModel.ConfirmText(isDefault, _host.Current.Entry.DisplayName);
            var okLabel = _confirmOk != null ? _confirmOk.GetComponentInChildren<TMP_Text>(true) : null;
            if (okLabel != null) okLabel.text = CharacterUiModel.ConfirmOkLabel(isDefault);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — «if (!_host.Library.RestoreDefault(out va»:

바꾸기 전:
```csharp
                if (!_host.Library.RestoreDefault(out var err)) { CharacterAlert.Show(Loc.T("복원 실패"), err); return; }
```
바꾼 뒤:
```csharp
                if (!_host.Library.RestoreDefault(out var err)) { ShowFailure(CharacterUiModel.CardFailure.Restore, err); Refresh(); return; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — «if (!ok) { _lastError = err; CharacterAl»:

바꾸기 전:
```csharp
                if (!ok) { _lastError = err; CharacterAlert.Show(Loc.T("교체 실패"), err); Refresh(); return; }
                if (!_host.Library.Delete(id, out var derr)) CharacterAlert.Show(Loc.T("삭제 실패"), derr);
```
바꾼 뒤:
```csharp
                if (!ok) { ShowFailure(CharacterUiModel.CardFailure.DeleteSwitch, err); Refresh(); return; }
                if (!_host.Library.Delete(id, out var derr)) ShowFailure(CharacterUiModel.CardFailure.Delete, derr);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — «/// <summary>[폴더 열기] — 현재 캐릭터 폴더를 탐색기로 연»:

바꾸기 전:
```csharp
        /// <summary>[폴더 열기] — 현재 캐릭터 폴더를 탐색기로 연다.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>[캐릭터 폴더 열기](고급) — 현재 캐릭터 폴더를 탐색기로 연다.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — «/// <summary>[매핑] — 캐릭터 매핑 창을 켠다. 저장된 위치»:

바꾸기 전:
```csharp
        /// <summary>[매핑] — 캐릭터 매핑 창을 켠다. 저장된 위치가 없는 첫 열기면 설정창 오른쪽 옆에 붙이고 화면 안으로 클램프한다.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>[표정·모션 설정] — 표정·모션 설정 창을 켠다. 저장된 위치가 없는 첫 열기면 설정창 오른쪽 옆에 붙이고 화면 안으로 클램프한다.</summary>
```

- [ ] **Step 3: 캐릭터 탭 맨 위 안내 줄**

C3의 줄 복제·버튼 글 도우미를 같은 어셈블리의 다른 줄도 쓰게 연다:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs` — `CloneRow` 근처:

바꾸기 전:
```csharp
        /// <summary>RowTemplate을 복제한 줄(이미 있으면 그 줄) — 높이 RowHeight, 라벨은 회색 보조 글·두 줄까지, 템플릿에 남은 영속 호출은 버린다.</summary>
        static RectTransform CloneRow(Transform card, RectTransform template, string name, int index, out TMP_Text label, out Button button)
```
바꾼 뒤:
```csharp
        /// <summary>
        /// RowTemplate을 복제한 줄(이미 있으면 그 줄) — 높이 RowHeight, 라벨은 회색 보조 글·두 줄까지, 템플릿에 남은 영속 호출은 버린다. 캐릭터 탭 안내 줄·그래픽 탭 '직접 설정'
        /// 안내 줄(CharacterServerHint·GraphicsCustomNotes — 캐릭터 앱 C4a)도 같은 모양으로 쓴다.
        /// </summary>
        internal static RectTransform CloneRow(Transform card, RectTransform template, string name, int index, out TMP_Text label, out Button button)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs` — «{»:

바꾸기 전:
```csharp
            {
                label.color = UiTheme.TextSecondary;
```
바꾼 뒤:
```csharp
            {
                // 템플릿 라벨은 가운데 앵커에 높이 34px 고정이라 두 줄(16pt 약 40px)이 들어가지 못하고 첫 줄 끝에서 말줄임이 됐다(2026-10-17 실빌드 캡처 — 캐릭터 탭
                // 안내 줄의 다른 PC 두 문장·그래픽 탭 '직접 설정' 안내) — 라벨을 줄 높이(RowHeight)만큼 위아래로 늘린다(가로 자리·버튼 몫은 그대로)
                var lrt = label.rectTransform;
                lrt.anchorMin = new Vector2(lrt.anchorMin.x, 0f);
                lrt.anchorMax = new Vector2(lrt.anchorMax.x, 1f);
                lrt.sizeDelta = new Vector2(lrt.sizeDelta.x, 0f);
                lrt.anchoredPosition = new Vector2(lrt.anchoredPosition.x, 0f);
                label.color = UiTheme.TextSecondary;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs` — `SetButtonLabel` 근처:

바꾸기 전:
```csharp
        /// <summary>버튼 글(번역은 부르는 쪽 — ServerCauseModel).</summary>
        static void SetButtonLabel(Button button, string text)
```
바꾼 뒤:
```csharp
        /// <summary>버튼 글(번역은 부르는 쪽 — ServerCauseModel 등).</summary>
        internal static void SetButtonLabel(Button button, string text)
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/CharacterServerHint.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/CharacterServerHint.cs
// 캐릭터 탭 맨 위 안내 줄(스펙 2026-10-16 character-app-ui §3-1, 캐릭터 앱 C4a — 공통 설계 §3 "캐릭터가 누구인지는 서버에 둔다") — 서버가 이 컴퓨터면
// "이름·성격·목소리는 서버에서 정해요." + [관리 패널 열기](창 제목 → 포트 → 브라우저, Server/ControlPanelFinder — 아무것도 실행하지 않는다), 다른 PC면 버튼 없이
// "… 서버 PC({주소})의 관리 패널에서 바꿀 수 있어요."(문구는 Intro/Model/ServerCauseModel). [관리 패널 열기]가 창도 포트도 찾지 못하면 그 아래
// "관리 패널이 꺼져 있어요. …" + [켜는 방법 보기 ↗](설명서 getting-started/install-server) — 서버 연결 탭 상태 카드(ServerStatusExtras)와 같은 말·같은 서비스
// (찾기·열기 서비스의 세 번째 쓰는 곳 — 버튼은 열기 표시 ControlPanelFinder.Opening만 보고 막는다, C3 검토 후속 I1). 꺼져 있음 줄은 페이지를 다시 열거나
// 붙거나 다른 PC로 바뀌면 접는다(C3 검토 후속 M5와 같은 규칙).
// 줄은 자비스 탭의 비활성 RowTemplate(라벨 + 버튼)을 복제해(ServerStatusExtras.CloneRow) 캐릭터 페이지 Content 맨 위에 둔다 — 카드가 아니다(이름 앞붙이
// SettingLevels.RuntimeRowPrefix — 베이커 순서 검사·기동 자가 점검·표지 없는 줄 찾기 밖, 어느 보기에서나 보이는 기본 줄). 관리 패널 찾기는 버튼을 눌렀을 때만
// 한다(스펙 §8-4 '늘 돌지 않는다'). 글은 캐릭터 페이지가 보이는 동안 0.5초마다 서버 주소(이 컴퓨터·다른 PC)를 따라간다. 보이고 숨기는 것은 SetActive만.
// 부르는 곳: UiRuntimeBootstrap.Install(서버 연결 탭 덧붙임 뒤).
// EN: Top-of-tab hint on the Character tab — the name, personality and voice are set on the server; on this computer an [Open
//     control panel] button (window → port → browser, never launches anything), for a remote server a hint naming that PC.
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
    /// <summary>캐릭터 탭 맨 위 '서버에서 정해요' 안내 줄과 관리 패널이 꺼져 있다는 줄 — 캐릭터 페이지 오브젝트에 붙는다.</summary>
    public sealed class CharacterServerHint : MonoBehaviour
    {
        /// <summary>안내 줄 이름(캐릭터 페이지 Content의 직계 자식 — 카드가 아니다).</summary>
        public const string RowName = SettingLevels.RuntimeRowPrefix + "ServerHint";
        /// <summary>관리 패널이 꺼져 있다는 줄 이름(안내 줄 바로 아래, 처음엔 숨김).</summary>
        public const string NoteRowName = SettingLevels.RuntimeRowPrefix + "ServerHintNote";

        const float RefreshInterval = 0.5f;   // 글을 서버 주소에 맞추는 간격(초)

        ServerClient _server;
        TMP_Text _text;
        Button _open;
        RectTransform _noteRow;
        float _next;

        /// <summary>
        /// 캐릭터 페이지 Content 맨 위에 줄 둘을 만든다(멱등 — 이미 있으면 그 줄을 쓴다). Content·자비스 RowTemplate·ServerClient 가운데 하나라도 없으면 경고 한 줄과 null.
        /// </summary>
        public static CharacterServerHint Install(RectTransform settingRt, ServerClient server)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/Menu") : null;
            var content = page != null ? page.Find("Viewport/Content") : null;
            var template = settingRt != null
                ? settingRt.Find("ContentArea/Jarvis/Viewport/Content/Card/" + JarvisTabNames.RowTemplate) as RectTransform
                : null;
            if (content == null || template == null || server == null)
            {
                Debug.LogWarning("[SettingsView] 캐릭터 탭 안내 줄 생략 — Content " + (content != null) + ", 자비스 RowTemplate " + (template != null)
                                 + ", ServerClient " + (server != null));
                return null;
            }
            if (!page.TryGetComponent(out CharacterServerHint hint)) hint = page.gameObject.AddComponent<CharacterServerHint>();   // '?? AddComponent'는 쓰지 않는다(C3 검토 후속 M11)
            return hint.Build(content, template, server) ? hint : null;
        }

        /// <summary>안내 줄(맨 위) → 꺼져 있음 줄(그 아래, 숨김). 템플릿 결손이면 false.</summary>
        bool Build(Transform content, RectTransform template, ServerClient server)
        {
            _server = server;
            ServerStatusExtras.CloneRow(content, template, RowName, 0, out _text, out _open);
            _noteRow = ServerStatusExtras.CloneRow(content, template, NoteRowName, 1, out var noteText, out var guideButton);
            if (_text == null || _open == null || noteText == null || guideButton == null)
            {
                Debug.LogWarning("[SettingsView] 캐릭터 탭 안내 줄 결손(자비스 RowTemplate의 Label·버튼)");
                return false;
            }
            ServerStatusExtras.SetButtonLabel(_open, ServerCauseModel.ActionLabel(CauseAction.OpenPanel));
            _open.onClick.AddListener(OnOpenPanel);
            noteText.text = ServerCauseModel.PanelNotRunning;
            ServerStatusExtras.SetButtonLabel(guideButton, ServerCauseModel.LinkLabel(CauseLink.InstallServer));
            guideButton.onClick.AddListener(() => ExternalLinks.OpenUrl(GuideSource.DocPageUrl(ServerCauseModel.LinkPage(CauseLink.InstallServer), Loc.Language)));
            _noteRow.gameObject.SetActive(false);
            Refresh();
            Debug.Log("[SettingsView] 캐릭터 탭 안내 줄 설치(" + RowName + ")");
            return true;
        }

        /// <summary>페이지가 다시 보이면 바로 맞추고, 지난번의 꺼져 있음 줄은 접는다(다시 누르면 다시 찾는다).</summary>
        void OnEnable()
        {
            _next = 0f;
            if (_noteRow != null && _noteRow.gameObject.activeSelf) _noteRow.gameObject.SetActive(false);
        }

        /// <summary>캐릭터 페이지가 보이는 동안 RefreshInterval마다 글을 서버 주소에 맞춘다(설정 창에서 서버 주소를 바꾼 뒤에도 따라간다).</summary>
        void Update()
        {
            if (_server == null || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + RefreshInterval;
            Refresh();
        }

        /// <summary>이 컴퓨터 — 안내 글 + [관리 패널 열기], 다른 PC — 안내 + 그 PC의 관리 패널 글(버튼·꺼져 있음 줄 없음).</summary>
        void Refresh()
        {
            bool local = _server.IsLocalServer;
            string text = local ? ServerCauseModel.CharacterTabHint : ServerCauseModel.CharacterTabRemoteHint(_server.ConnectedHost);
            if (_text != null && _text.text != text) _text.text = text;
            if (_open != null && _open.gameObject.activeSelf != local) _open.gameObject.SetActive(local);
            if ((!local || _server.IsConnected) && _noteRow != null && _noteRow.gameObject.activeSelf) _noteRow.gameObject.SetActive(false);   // 다른 PC거나 붙었다
        }

        /// <summary>[관리 패널 열기] — 창 제목 → 포트 → 브라우저(다른 창을 띄우기 직전 메인 창의 최상위를 내린다). 창도 포트도 없으면 꺼져 있음 줄을 보인다.</summary>
        void OnOpenPanel()
        {
            if (ControlPanelFinder.Opening || !isActiveAndEnabled) return;   // 배경 찾기 중에도 받는다 — 열기가 그 찾기를 기다린다
            StartCoroutine(ControlPanelFinder.Open(ExternalLinks.BeforeExternalWindow, outcome =>
            {
                if (_noteRow != null) _noteRow.gameObject.SetActive(outcome == PanelOpenOutcome.NotRunning);
            }));
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/CharacterServerHint.cs.meta`

```text
fileFormatVersion: 2
guid: f6d4dd3b636e402b85f18e2ee40030e6
```

설치(서버 연결 탭 덧붙임 바로 뒤)와 검사 인자 `-characteralert` 설치:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — «InstallDebugSettingsTab(gm, ctx);   // -»:

바꾸기 전:
```csharp
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
            InstallDebugLogWindow(gm, ctx);   // -logwindow — 로그 창 스크린샷 무인 촬영용(인자 없으면 무동작)
            InstallDebugMappingWindow(gm, ctx);   // -mappingwindow — 매핑(표정·모션) 창 무인 촬영·글 쏟기용(인자 없으면 무동작)
```
바꾼 뒤:
```csharp
            // 캐릭터 탭 맨 위 안내 줄(스펙 §3-1, 캐릭터 앱 C4a) — "이름·성격·목소리는 서버에서 정해요." + [관리 패널 열기](이 컴퓨터) 또는 그 PC의 관리 패널 안내(다른 PC)
            SettingsUi.CharacterServerHint.Install(ctx.SettingRt, gm.ServerClient);
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
            InstallDebugLogWindow(gm, ctx);   // -logwindow — 로그 창 스크린샷 무인 촬영용(인자 없으면 무동작)
            InstallDebugMappingWindow(gm, ctx);   // -mappingwindow — 매핑(표정·모션) 창 무인 촬영·글 쏟기용(인자 없으면 무동작)
            InstallDebugCharacterAlert(gm);   // -characteralert — 캐릭터 실패 알림('▸ 자세히' 포함) 무인 촬영·글 쏟기용(인자 없으면 무동작, 캐릭터 앱 C4a)
```

- [ ] **Step 4: 부팅 알림 본문, 검사 인자 `-characteralert`**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Core.cs` — `ShowBootLoadFailedAlert` 근처:

바꾸기 전:
```csharp
        /// <summary>캐릭터 로드 실패 안내 팝업(CharacterAlert)을 띄운다 — 복구 경로(기본 캐릭터 복원)를 알려 준다.</summary>
        static void ShowBootLoadFailedAlert()
            => CharacterUi.CharacterAlert.Show(OpenMascotAI.Localization.Loc.T("캐릭터"), OpenMascotAI.Localization.Loc.T("캐릭터를 불러오지 못했습니다. 설정 > 캐릭터 탭에서 '기본 캐릭터 복원'을 눌러 주세요."));
```
바꾼 뒤:
```csharp
        /// <summary>캐릭터 로드 실패 안내 팝업(CharacterAlert)을 띄운다 — 복구 경로([처음 상태로 되돌리기], 문구는 CharacterUiModel — 캐릭터 앱 C4a)를 알려 준다.</summary>
        static void ShowBootLoadFailedAlert()
            => CharacterUi.CharacterAlert.Show(OpenMascotAI.Localization.Loc.T("캐릭터"), OpenMascotAI.Characters.Ui.CharacterUiModel.BootLoadFailedBody);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — «// -mappingwindow [-mappingwindowdelay <»:

바꾸기 전:
```csharp
// -mappingwindow [-mappingwindowdelay <초>] [-mappingwindowsettle <초>]: 같은 꼴로 캐릭터 매핑(표정·모션) 창을 [매핑 편집] 버튼과 같은 길로 열고 사각형을 남긴다.
```
바꾼 뒤:
```csharp
// -mappingwindow [-mappingwindowdelay <초>] [-mappingwindowsettle <초>]: 같은 꼴로 표정·모션 설정 창을 [표정·모션 설정] 버튼과 같은 길로 열고 사각형을 남긴다.
// -characteralert [-characteralertdelay <초>](캐릭터 앱 C4a): 캐릭터 실패 알림을 예시 글(캐릭터 가져오기 실패 — 본문 + '▸ 자세히' 이유)로 띄워 접힌 판·펼친 판의 사각형을 남긴다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — «/// <summary>UiRuntimeBootstrap의 진단 인자 부»:

바꾸기 전:
```csharp
    /// <summary>UiRuntimeBootstrap의 진단 인자 부분(partial) — -settingstab·-logwindow·-mappingwindow·-uitextdump.</summary>
```
바꾼 뒤:
```csharp
    /// <summary>UiRuntimeBootstrap의 진단 인자 부분(partial) — -settingstab·-logwindow·-mappingwindow·-characteralert·-uitextdump.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — «/// 명령행에 -mappingwindow가 있으면 지연 뒤 캐릭터 매핑»:

바꾸기 전:
```csharp
        /// 명령행에 -mappingwindow가 있으면 지연 뒤 캐릭터 매핑(표정·모션) 창을 [매핑 편집] 버튼과 같은 길(CharacterCardController.OnOpenMapping — 첫 열기면
```
바꾼 뒤:
```csharp
        /// 명령행에 -mappingwindow가 있으면 지연 뒤 표정·모션 설정 창을 [표정·모션 설정] 버튼과 같은 길(CharacterCardController.OnOpenMapping — 첫 열기면
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — «{ Debug.LogWarning("[DebugArgs] -mapping»:

바꾸기 전:
```csharp
            { Debug.LogWarning("[DebugArgs] -mappingwindow — [매핑 편집] 버튼 또는 매핑 창 없음"); return; }
            gm.StartCoroutine(ShowMappingWindow(button, ctx.MappingRt, delay, settle));
        }

        /// <summary>delay초 뒤 [매핑 편집]을 누른 것처럼 창을 열고 settle초 뒤 화면 사각형을 로그로 남긴다(-uitextdump면 창 글도 모은다).</summary>
```
바꾼 뒤:
```csharp
            { Debug.LogWarning("[DebugArgs] -mappingwindow — [표정·모션 설정] 버튼 또는 그 창 없음"); return; }
            gm.StartCoroutine(ShowMappingWindow(button, ctx.MappingRt, delay, settle));
        }

        /// <summary>delay초 뒤 [표정·모션 설정]을 누른 것처럼 창을 열고 settle초 뒤 화면 사각형을 로그로 남긴다(-uitextdump면 창 글도 모은다).</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — `InstallDebugCharacterAlert` 근처:

바꾸기 전:
```csharp
            Localize.UiTextDump.Collect("mapping", mappingRt);   // -uitextdump가 있을 때만
        }
```
바꾼 뒤:
```csharp
            Localize.UiTextDump.Collect("mapping", mappingRt);   // -uitextdump가 있을 때만
        }

        /// <summary>
        /// 명령행에 -characteralert가 있으면 지연(-characteralertdelay, 기본 8초) 뒤 캐릭터 실패 알림을 예시 글로 띄우고 접힌 판과 '▸ 자세히'를 펼친 판의 화면 사각형을
        /// 로그로 남긴다(캐릭터 앱 C4a — 알림 판이 자세히만큼 느는지 무인 촬영, -uitextdump면 "alert/character"로 접힌 판의 글도 모은다). 없으면 아무것도 하지 않는다.
        /// </summary>
        static void InstallDebugCharacterAlert(GameManager gm)
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-characteralert") < 0) return;
            if (gm == null) { Debug.LogWarning("[DebugArgs] -characteralert — GameManager 없음"); return; }
            gm.StartCoroutine(ShowCharacterAlert(ArgFloat(args, "-characteralertdelay", 8f)));
        }

        /// <summary>delay초 뒤 알림을 띄우고 1초 뒤 사각형·글(접힌 판), '▸ 자세히'를 펼치고 1초 뒤 사각형(펼친 판)을 남긴다.</summary>
        static IEnumerator ShowCharacterAlert(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            var failure = OpenMascotAI.Characters.Ui.CharacterUiModel.CardFailure.Import;
            var reason = OpenMascotAI.Localization.Loc.F("moc3 파일이 없어요: {0}", "sample.moc3");   // 캐릭터 라이브러리의 이유와 같은 꼴
            CharacterUi.CharacterAlert.Show(OpenMascotAI.Characters.Ui.CharacterUiModel.FailureTitle(failure),
                OpenMascotAI.Characters.Ui.CharacterUiModel.FailureBody(failure, reason), OpenMascotAI.Characters.Ui.CharacterUiModel.FailureDetail(failure, reason));
            yield return new WaitForSecondsRealtime(1f);
            var panel = CharacterUi.CharacterAlert.Panel();
            if (panel == null) { Debug.LogWarning("[DebugArgs] -characteralert — 알림 팝업 없음"); yield break; }
            Debug.Log($"[DebugArgs] -characteralert shown rect={ScreenRectOf(panel)}");
            Localize.UiTextDump.Collect("alert/character", panel);   // -uitextdump가 있을 때만(펼친 원문은 표지로 빠진다)
            yield return new WaitForSecondsRealtime(1.5f);   // 바깥 촬영이 로그를 읽고 접힌 판을 찍을 시간 — 바로 펼치면 두 장 모두 펼친 판이 된다(2026-10-17)
            var fold = CharacterUi.CharacterAlert.DetailFold();
            if (fold == null) yield break;
            fold.SetExpanded(true);
            yield return new WaitForSecondsRealtime(1f);
            Debug.Log($"[DebugArgs] -characteralert+details shown rect={ScreenRectOf(panel)}");
        }
```

- [ ] **Step 5: 크기 칸 값, 감정 이미지 결과 글, 대화 기록 창 이름**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SideBarManager.cs` — «SetText((int)UISettingEnums.TextsEnum.L2»:

바꾸기 전:
```csharp
                    SetText((int)UISettingEnums.TextsEnum.L2dSizeText, $"{(int)(tNew * 100)}%");
```
바꾼 뒤:
```csharp
                    // 크기 칸 값 = 실제 배율(슬라이더 자리가 아니다 — 원본 크기 "100%", 캐릭터 앱 C4a)
                    SetText((int)UISettingEnums.TextsEnum.L2dSizeText, OpenMascotAI.Layout.ScaleMath.PercentLabel(OpenMascotAI.Layout.ScaleMath.SliderToFactor(tNew)));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SideBarManager.cs` — «SetText((int)UISettingEnums.TextsEnum.L2»:

바꾸기 전:
```csharp
            SetText((int)UISettingEnums.TextsEnum.L2dSizeText, $"{(int)(t * 100)}%");
```
바꾼 뒤:
```csharp
            SetText((int)UISettingEnums.TextsEnum.L2dSizeText, OpenMascotAI.Layout.ScaleMath.PercentLabel(factor));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/EmotionImageCardController.cs` — «{ CharacterAlert.Show(Loc.T("이미지 열기 실패")»:

바꾸기 전:
```csharp
            { CharacterAlert.Show(Loc.T("이미지 열기 실패"), string.IsNullOrEmpty(probeDiag) ? Loc.T("이미지를 읽을 수 없습니다.") : probeDiag); return; }
```
바꾼 뒤:
```csharp
            { CharacterAlert.Show(Loc.T("이미지 열기 실패"), string.IsNullOrEmpty(probeDiag) ? Loc.T("이미지를 읽지 못했어요.") : probeDiag); return; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/EmotionImageCardController.cs` — «CharacterAlert.Show(Loc.T("이미지 적용 실패"), »:

바꾸기 전:
```csharp
                CharacterAlert.Show(Loc.T("이미지 적용 실패"), string.IsNullOrEmpty(diag) ? Loc.T("이미지를 적용하지 못했습니다.") : diag);
                Refresh();
                return;
            }
            if (!saved) CharacterAlert.Show(Loc.T("저장 실패"), Loc.F("{0}\n이미지는 적용됐고 다음 저장 때 함께 기록됩니다.", CharacterUiModel.ManifestSaveFailedMessage(m.displayName)));
            // 성공하되 경고 진단(예: 4096 초과 축소)이 있으면 괄호로 덧붙인다.
            _lastMessage = string.IsNullOrEmpty(diag)
                ? Loc.F("{0} 이미지를 바꿨습니다.", EmotionImageSlots.Label(slot))
                : Loc.F("{0} 이미지를 바꿨습니다. ({1})", EmotionImageSlots.Label(slot), diag);
```
바꾼 뒤:
```csharp
                CharacterAlert.Show(Loc.T("이미지 적용 실패"), string.IsNullOrEmpty(diag) ? Loc.T("이미지를 적용하지 못했어요.") : diag);
                Refresh();
                return;
            }
            if (!saved) CharacterAlert.Show(Loc.T("저장 실패"), Loc.F("{0}\n이미지는 바뀌었고 다음에 저장할 때 함께 기록돼요.", CharacterUiModel.ManifestSaveFailedMessage(m.displayName)));
            // 성공하되 경고 진단(예: 4096 초과 축소)이 있으면 괄호로 덧붙인다.
            _lastMessage = string.IsNullOrEmpty(diag)
                ? Loc.F("{0} 이미지를 바꿨어요.", EmotionImageSlots.Label(slot))
                : Loc.F("{0} 이미지를 바꿨어요. ({1})", EmotionImageSlots.Label(slot), diag);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/EmotionImageCardController.cs` — «_lastMessage = Loc.F("{0} 이미지를 기본으로 되돌렸습»:

바꾸기 전:
```csharp
            _lastMessage = Loc.F("{0} 이미지를 기본으로 되돌렸습니다.", EmotionImageSlots.Label(slot));
```
바꾼 뒤:
```csharp
            _lastMessage = Loc.F("{0} 이미지를 기본으로 되돌렸어요.", EmotionImageSlots.Label(slot));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Rows.cs` — «string assistantName = S.Current.voice.c»:

바꾸기 전:
```csharp
            string assistantName = S.Current.voice.callName == null || S.Current.voice.callName.Trim() == ""
                ? "루시아 발렌타인" : S.Current.voice.callName;   // loc-ignore — 기본 캐릭터 이름(VoiceSettings.callName 기본값과 같음)
```
바꾼 뒤:
```csharp
            // 기본 캐릭터 이름(비었거나 기본값 그대로)이면 번역해 보인다 — 영어 화면 "Lucia Valentine"(스펙 2026-10-16 §5-5, 캐릭터 앱 C4a). 다른 이름은 그대로(사용자 데이터)
            string assistantName = OpenMascotAI.Layout.ChatSpeakerName.Assistant(S.Current.voice.callName);
```

- [ ] **Step 6: 컴파일 확인, 남은 옛 글 찾기**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Characters.Tests.CharacterUiModelTests|OpenMascotAI.Intro.Tests.ServerCauseTests|OpenMascotAI.Layout.Tests.ScaleMathTests|OpenMascotAI.Layout.Tests.ChatSpeakerNameTests", "-testResults", "$Proj\Logs\c4a_t4.xml", "-logFile", "$Proj\Logs\c4a_t4.log")
Read-TestRun "$Proj\Logs\c4a_t4.xml"
Show-CompileErrors "$Proj\Logs\c4a_t4.log"
Get-ChildItem OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI -Recurse -Filter *.cs | Select-String -Pattern 'Loc\.T\("(기본 캐릭터 복원|캐릭터 모델 선택|재로드 실패|교체 실패|복원 실패|삭제 실패|가져오기 실패|캐릭터 교체 실패|복원)"\)|매핑 편집|L2dSizeText, \$"' | ForEach-Object { "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
```

Expected: `total=92 passed=92 failed=0`(CharacterUiModel 31 + ServerCause 48 + ScaleMath 10 + ChatSpeakerName 3), `error CS` 없음(카드·알림·안내 줄·부트스트랩이 컴파일된다), 옛 글 찾기(GUI 아래의 옛 실패 제목·옛 버튼 글·'매핑 편집'·크기 칸의 슬라이더 자리 %)는 한 줄만 — 도움말 요약본 `…\GUI\Guide\GuideViewer.Sections.cs:63: "· 캐릭터 — 캐릭터 가져오기·교체, 감정 이미지, 크기와 움직임. '매핑 편집'에서 " +`(도움말 요약본은 도움말 단계 몫 — 이 계획이 하지 않는 것). 다른 줄이 나오면 그 자리의 옛 글을 위 편집처럼 모델의 글로 바꾼다.

- [ ] **Step 7: 번역 표 — `sync` 한 번, 채움 하나**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +6 −19 → 986개`, `web: +0 −0 → 1702개`. 지운 것은 캐릭터 카드·부팅 알림·감정 이미지 카드의 옛 글 19개(옛 실패 제목 "가져오기 실패"·"캐릭터 교체 실패"·"재로드 실패"·"복원 실패"·"교체 실패"·"삭제 실패", "기본 캐릭터 복원"·"복원"·"캐릭터 모델 선택"·옛 파일 고르기 필터·옛 확인 글 둘·옛 부팅 알림, 감정 이미지 결과 글 여섯), 더한 것은 아래 채움의 항목이다(카드의 새 글은 Task 2에서 넣었다). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c4a_t4_client.json`

```json
{
 "{0}\n이미지는 바뀌었고 다음에 저장할 때 함께 기록돼요.": "{0}\nThe image was changed and will be recorded the next time it saves.",
 "{0} 이미지를 기본으로 되돌렸어요.": "Reset the {0} image to the default.",
 "{0} 이미지를 바꿨어요.": "Changed the {0} image.",
 "{0} 이미지를 바꿨어요. ({1})": "Changed the {0} image. ({1})",
 "이미지를 읽지 못했어요.": "Couldn't read the image.",
 "이미지를 적용하지 못했어요.": "Couldn't apply the image."
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c4a_t4_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `client: 6개 채움`, `[]`, `OK`.

- [ ] **Step 8: 정적 게이트 기준치 줄이기, 스크립트 테스트**

옛 글이 사라져 기준치 13건이 고쳐졌다(옛 파일 고르기 필터의 개발 파일 이름 한국어·영어 2, 옛 기본 캐릭터 확인 글의 '매핑' 금지어·옛 이름 2, 합니다체 9 — 확인 글 둘·부팅 알림·감정 이미지 결과 글 여섯):

```powershell
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: 첫 실행 종료 코드 1 — `고쳐짐(기준치에서 지운다 — --prune): …` 13줄, `위반 175건 · 기준치 185건 · 예외 3건 · 새 위반 0 · 고쳐짐 13`; `--prune` → `기준치 −13 · 예외 −0 → 기준치 172건`; 다시 → `위반 175건 · 기준치 172건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`; `P+2 passed, S skipped`.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/CharacterServerHint.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/CharacterServerHint.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterAlert.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SideBarManager.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Core.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/EmotionImageCardController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Rows.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 캐릭터 탭 런타임 — 맨 위 안내 줄(CharacterServerHint — '이름·성격·목소리는 서버에서 정해요.' + [관리 패널 열기](C3 찾기 서비스, 누를 때만)·꺼져 있음 줄 / 다른 PC는 그 PC의 관리 패널 안내), 카드 문구를 모델로([삭제] 위험색·[처음 상태로 되돌리기]·확인 줄), 실패 알림 제목·할 일·'▸ 자세히'(CharacterAlert), 빈 상태 줄 숨김, 크기 칸 실제 배율 %, 감정 이미지 결과 해요체, 대화 기록 창 기본 이름 번역, 검사 인자 -characteralert, 번역 표 sync, 정적 게이트 기준치 185 → 172 — 스펙 2026-10-16 character-app-ui §3-1·§5-1·§5-5·§8-4, 캐릭터 앱 C4a

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 5: 그래픽 탭 런타임 — '직접 설정' 안내 두 줄, 최대 프레임 "60fps", 다이나믹 해상도 안내 지우기

스펙 §3-2: 화면 품질이 '직접 설정'이 아닐 때 세부 칸이 흐린데 까닭이 없고, '직접 설정'일 때 기본 보기에서는 세부 칸(고급)이 숨어 바꿀 곳이 보이지 않는다. 새 `GUI/SettingsUi/GraphicsCustomNotes`가 화면 품질 카드(PresetCard)의 '전체 품질' 줄 바로 아래에 런타임 줄 둘을 둔다(자비스 RowTemplate 복제 — `ServerStatusExtras.CloneRow`, 이름 앞붙이 `SettingLevels.RuntimeRowPrefix`라 단계 표지·기동 자가 점검 밖): 기본 보기 + 직접 설정 → "세부 값은 고급 설정에서 바꿀 수 있어요" + [보기]('고급 설정 보기'를 켜고(바로 저장 — `SettingsViewFilter.SetAdvanced`) 다음 프레임에 첫 고급 카드 '프레임'으로 스크롤 — `InlineConfirmCard.Reveal`), 고급 보기 + 직접 설정 아님 → "세부 값은 화면 품질이 '직접 설정'일 때만 바꿀 수 있어요(최대 프레임 빼고)" + [직접 설정으로 바꾸기](드롭다운 값을 직접 설정으로 — 사용자가 고른 것과 같은 길: 씬 onValueChanged → `DropdownManager.DropdownController` → `GraphicsPanelController.OnPresetChanged`, 저장은 [확인]). 보일지는 Task 1의 순수 규칙, 직접 설정인지는 [확인]이면 저장될 값(`SettingsService.Active` — 편집 중이면 Draft). 줄은 그래픽 페이지가 보이는 동안 0.5초마다, '고급 설정 보기'가 바뀌면 바로 맞춘다(`SetActive`만). 최대 프레임은 '직접 설정'이 아니어도 바꿀 수 있다(`GraphicsPanelController.SetCustomInteractable`이 건드리지 않는 칸) — 그래서 안내 글에 "(최대 프레임 빼고)"를 붙였다. 최대 프레임 값 글은 `GraphicsRules.FpsLabel`. 다이나믹 해상도 줄은 C2에서 숨김(결정 3 — 효과 없는 칸)이 되어 그 줄에 붙이던 "현재 그래픽 API에서는 효과가 없습니다"(합니다체)는 보일 일이 없다 — 붙이던 코드를 지운다.

이 Task도 런타임 배선이라 새 EditMode 테스트가 없다(보임 규칙·값 글은 Task 1).

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GraphicsCustomNotes.cs` (+ `.meta`)
- Modify: `…/GUI/SideBarManager.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구)

- [ ] **Step 1: '직접 설정' 안내 두 줄**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GraphicsCustomNotes.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/GraphicsCustomNotes.cs
// 그래픽 탭 '직접 설정' 안내 두 줄(스펙 2026-10-16 character-app-ui §3-2, 캐릭터 앱 C4a) — 화면 품질 카드(PresetCard)의 '전체 품질' 줄 바로 아래에:
// ① 기본 보기 + 화면 품질이 '직접 설정' — "세부 값은 고급 설정에서 바꿀 수 있어요" + [보기]('고급 설정 보기'를 켜고(바로 저장) 첫 고급 카드 '프레임'으로 스크롤).
// ② 고급 보기 + '직접 설정'이 아님 — "세부 값은 화면 품질이 '직접 설정'일 때만 바꿀 수 있어요(최대 프레임 빼고)" + [직접 설정으로 바꾸기](드롭다운을 직접 설정으로 —
//    사용자가 고른 것과 같은 길: 씬 onValueChanged → DropdownManager.DropdownController → GraphicsPanelController.OnPresetChanged, 저장은 [확인]).
// 보일지는 순수 Settings/SettingsViewRules(CustomDetailsHintVisible·CustomOnlyNoteVisible), 직접 설정인지는 [확인]이면 저장될 값(SettingsService.Active — 편집 중이면 Draft).
// 줄은 자비스 탭의 비활성 RowTemplate 복제(ServerStatusExtras.CloneRow) — 카드 안 런타임 줄(이름 앞붙이 SettingLevels.RuntimeRowPrefix — 기동 자가 점검·표지 없는 줄
// 찾기 밖, 단계 표지 없이 이 컴포넌트가 보기를 따라 켜고 끈다). 그래픽 페이지(ContentArea/Graphic)에 붙어 그 페이지가 보이는 동안 0.5초마다, '고급 설정 보기'가
// 바뀌면 바로 맞춘다. 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// 부르는 곳: UiRuntimeBootstrap.Install(캐릭터 탭 안내 줄 뒤).
// EN: Two notes under the Display quality preset row — in the simple view with Custom, details live in advanced settings [Show];
//     in the advanced view without Custom, details only change with Custom [Switch to Custom] (same path as picking it).
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>그래픽 탭 화면 품질 카드의 '직접 설정' 안내 두 줄 — 그래픽 페이지 오브젝트에 붙는다.</summary>
    public sealed class GraphicsCustomNotes : MonoBehaviour
    {
        /// <summary>기본 보기 안내 줄 이름(화면 품질 카드의 직계 자식).</summary>
        public const string HintRowName = SettingLevels.RuntimeRowPrefix + "CustomHint";
        /// <summary>고급 보기 안내 줄 이름.</summary>
        public const string NoteRowName = SettingLevels.RuntimeRowPrefix + "CustomOnly";
        /// <summary>기본 보기 + 직접 설정 — 세부 칸이 고급이라 숨어 있다.</summary>
        public const string HintText = "세부 값은 고급 설정에서 바꿀 수 있어요";   // loc-key
        /// <summary>고급 보기 + 직접 설정 아님 — 세부 칸이 흐린 까닭(최대 프레임은 언제나 바꿀 수 있다 — GraphicsPanelController.SetFrameLimit).</summary>
        public const string NoteText = "세부 값은 화면 품질이 '직접 설정'일 때만 바꿀 수 있어요(최대 프레임 빼고)";   // loc-key
        /// <summary>[직접 설정으로 바꾸기].</summary>
        public const string SwitchLabel = "직접 설정으로 바꾸기";   // loc-key

        const float RefreshInterval = 0.5f;   // 페이지가 보이는 동안 다시 맞추는 간격(초)

        RectTransform _hint, _note, _firstAdvanced;
        TMP_Dropdown _preset;
        float _next;

        /// <summary>
        /// 화면 품질 카드에 두 줄을 만든다(멱등 — 이미 있으면 그 줄을 쓴다). 카드·'전체 품질' 줄과 그 드롭다운·자비스 RowTemplate 가운데 하나라도 없으면 경고 한 줄과 null.
        /// </summary>
        public static GraphicsCustomNotes Install(RectTransform settingRt)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/Graphic") : null;
            var card = page != null ? page.Find("Viewport/Content/PresetCard") : null;
            var row = card != null ? card.Find("Preset") : null;
            var preset = row != null ? row.GetComponentInChildren<TMP_Dropdown>(true) : null;   // DropdownManager의 PresetDropDown과 같은 위젯
            var template = settingRt != null
                ? settingRt.Find("ContentArea/Jarvis/Viewport/Content/Card/" + JarvisTabNames.RowTemplate) as RectTransform
                : null;
            if (row == null || template == null || preset == null)
            {
                Debug.LogWarning("[SettingsView] 그래픽 탭 '직접 설정' 안내 생략 — 화면 품질 줄 " + (row != null) + ", 자비스 RowTemplate " + (template != null)
                                 + ", 드롭다운 " + (preset != null));
                return null;
            }
            if (!page.TryGetComponent(out GraphicsCustomNotes notes)) notes = page.gameObject.AddComponent<GraphicsCustomNotes>();   // '?? AddComponent'는 쓰지 않는다(C3 검토 후속 M11)
            return notes.Build(card, row, template, preset, page.Find("Viewport/Content/FrameRateCard") as RectTransform) ? notes : null;
        }

        /// <summary>'전체 품질' 줄 바로 아래에 기본 보기 줄 → 고급 보기 줄. 템플릿 결손이면 false.</summary>
        bool Build(Transform card, Transform row, RectTransform template, TMP_Dropdown preset, RectTransform firstAdvanced)
        {
            _preset = preset;
            _firstAdvanced = firstAdvanced;
            int at = row.GetSiblingIndex() + 1;
            _hint = ServerStatusExtras.CloneRow(card, template, HintRowName, at, out var hintText, out var showButton);
            _note = ServerStatusExtras.CloneRow(card, template, NoteRowName, at + 1, out var noteText, out var switchButton);
            if (hintText == null || showButton == null || noteText == null || switchButton == null)
            {
                Debug.LogWarning("[SettingsView] 그래픽 탭 '직접 설정' 안내 결손(자비스 RowTemplate의 Label·버튼)");
                return false;
            }
            hintText.text = Loc.T(HintText);
            ServerStatusExtras.SetButtonLabel(showButton, Loc.T(HiddenValuesNotice.ShowLabel));
            showButton.onClick.AddListener(OnShowDetails);
            noteText.text = Loc.T(NoteText);
            ServerStatusExtras.SetButtonLabel(switchButton, Loc.T(SwitchLabel));
            switchButton.onClick.AddListener(OnSwitchToCustom);
            SettingsViewFilter.ViewChanged -= OnViewChanged;   // 다시 설치해도 한 번만
            SettingsViewFilter.ViewChanged += OnViewChanged;
            Refresh();
            Debug.Log("[SettingsView] 그래픽 탭 '직접 설정' 안내 두 줄 설치");
            return true;
        }

        /// <summary>페이지가 다시 보이면 바로 맞춘다.</summary>
        void OnEnable() => _next = 0f;

        /// <summary>구독을 푼다(정적 이벤트 — 오브젝트가 사라진 뒤 부르지 않게).</summary>
        void OnDestroy() => SettingsViewFilter.ViewChanged -= OnViewChanged;

        /// <summary>'고급 설정 보기'가 바뀌면 바로 맞춘다.</summary>
        void OnViewChanged(bool advanced) => Refresh();

        /// <summary>그래픽 페이지가 보이는 동안 RefreshInterval마다 맞춘다(화면 품질을 바꾸거나 [취소]로 되돌린 Draft를 따라간다).</summary>
        void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + RefreshInterval;
            Refresh();
        }

        /// <summary>지금 보기 × 직접 설정 여부로 두 줄을 켜고 끈다(SettingsViewRules).</summary>
        void Refresh()
        {
            bool advanced = SettingsViewFilter.Advanced;
            bool custom = SettingsService.Active != null && SettingsService.Active.graphics.IsCustom;
            Show(_hint, SettingsViewRules.CustomDetailsHintVisible(advanced, custom));
            Show(_note, SettingsViewRules.CustomOnlyNoteVisible(advanced, custom));
        }

        /// <summary>줄을 켜고 끈다(같으면 그대로 — SetActive만).</summary>
        static void Show(RectTransform row, bool on)
        {
            if (row != null && row.gameObject.activeSelf != on) row.gameObject.SetActive(on);
        }

        /// <summary>[보기] — '고급 설정 보기'를 켜고(바로 저장) 레이아웃이 바뀐 다음 프레임에 첫 고급 카드(프레임)가 보이게 스크롤한다.</summary>
        void OnShowDetails()
        {
            SettingsViewFilter.SetAdvanced(true);
            if (isActiveAndEnabled && _firstAdvanced != null) StartCoroutine(RevealNextFrame());
        }

        /// <summary>보기를 적용한 다음 프레임에 스크롤한다(숨은 카드가 막 켜진 레이아웃을 InlineConfirmCard.Reveal이 확정한다).</summary>
        IEnumerator RevealNextFrame()
        {
            yield return null;
            if (_firstAdvanced != null && _firstAdvanced.gameObject.activeInHierarchy) InlineConfirmCard.Reveal(_firstAdvanced);
        }

        /// <summary>[직접 설정으로 바꾸기] — 화면 품질 드롭다운을 직접 설정으로(onValueChanged가 사용자가 고른 것과 같은 길로 세부 칸을 켠다). 저장은 [확인].</summary>
        void OnSwitchToCustom()
        {
            if (_preset == null) return;
            _preset.value = GraphicsSettings.CustomPresetId;
            Refresh();
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GraphicsCustomNotes.cs.meta`

```text
fileFormatVersion: 2
guid: a4b5de883b1f42fdb27fcf4f37f77fe3
```

설치(캐릭터 탭 안내 줄 바로 뒤)와 다이나믹 해상도 안내 부르기 지우기:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — «? gm.ToggleManager : Object.FindFirstObj»:

바꾸기 전:
```csharp
                ? gm.ToggleManager : Object.FindFirstObjectByType<ToggleManager>());

            // ── 11-5) 그래픽 탭 다이나믹 해상도 — D3D11에서는 효과가 없다는 안내 (P22) ──
            AddDynamicResolutionHint(gm.ToggleManager != null
                ? gm.ToggleManager : Object.FindFirstObjectByType<ToggleManager>());

            // ── 11-6) 음성 탭 호출 활성화 — 어떤 이름에 반응하는지 안내 줄 (C11) ──
            AddCallNameHint(gm.ToggleManager != null
```
바꾼 뒤:
```csharp
                ? gm.ToggleManager : Object.FindFirstObjectByType<ToggleManager>());

            // ── 11-6) 음성 탭 호출 활성화 — 어떤 이름에 반응하는지 안내 줄 (C11) ──
            AddCallNameHint(gm.ToggleManager != null
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — «SettingsUi.CharacterServerHint.Install(c»:

바꾸기 전:
```csharp
            SettingsUi.CharacterServerHint.Install(ctx.SettingRt, gm.ServerClient);
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
```
바꾼 뒤:
```csharp
            SettingsUi.CharacterServerHint.Install(ctx.SettingRt, gm.ServerClient);
            // 그래픽 탭 '직접 설정' 안내 두 줄(스펙 §3-2, 캐릭터 앱 C4a) — 기본 보기 + 직접 설정이면 [보기], 고급 보기 + 직접 설정 아님이면 [직접 설정으로 바꾸기]
            SettingsUi.GraphicsCustomNotes.Install(ctx.SettingRt);
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
```

- [ ] **Step 2: 다이나믹 해상도 안내 코드 지우기, 최대 프레임 값 글**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — «// 서버 재부팅 확인 카드·캡처 토글·그래픽 탭 다이나믹 해상도 안내·»:

바꾸기 전:
```csharp
// 서버 재부팅 확인 카드·캡처 토글·그래픽 탭 다이나믹 해상도 안내·설명서 버튼). Install()이 부른다. 2026-10 탭 재구성(스펙 2026-10-16
// character-app-ui §2-5)으로 사운드 카드는 소리·마이크(Voice) 페이지, 비밀번호 카드는 잠금 페이지, 초기화 카드는 일반(Etc) 페이지 맨 아래에 있다.
// EN: Settings-tab slice — wires the 11 NavRail buttons (TabsEnum) and the per-tab widgets (help body, reset confirm card, update,
//     speaker card, developer tools, lock incl. password change, server-reboot confirm card, capture toggle, dynamic-resolution
//     hint on the graphics tab). Called from Install().
```
바꾼 뒤:
```csharp
// 서버 재부팅 확인 카드·캡처 토글·설명서 버튼). Install()이 부른다. 그래픽 탭 다이나믹 해상도 안내는 그 줄이 숨김(결정 3)이 되어 캐릭터 앱 C4a에서 지웠다. 2026-10 탭 재구성(스펙 2026-10-16
// character-app-ui §2-5)으로 사운드 카드는 소리·마이크(Voice) 페이지, 비밀번호 카드는 잠금 페이지, 초기화 카드는 일반(Etc) 페이지 맨 아래에 있다.
// EN: Settings-tab slice — wires the 11 NavRail buttons (TabsEnum) and the per-tab widgets (help body, reset confirm card, update,
//     speaker card, developer tools, lock incl. password change, server-reboot confirm card, capture toggle). Called from Install().
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs` — `DynamicResolutionHintName` 근처:

바꾸기 전:
```csharp
        }

        /// <summary>그래픽 탭 '다이나믹 해상도' 행에 붙이는 안내 줄의 오브젝트 이름(런타임 생성).</summary>
        const string DynamicResolutionHintName = "DynamicResolutionHint";
        /// <summary>안내 줄 오른쪽 끝 = 행 오른쪽에서 스위치(여백 16 + 폭 56)와 간격 12를 뺀 자리 — 씬의 토글 행(Toggle 프리팹 인스턴스) 실측.</summary>
        const float DynamicResolutionHintRightInset = 16f + 56f + 12f;

        /// <summary>
        /// 그래픽 탭 '다이나믹 해상도' 토글 행에 "현재 그래픽 API에서는 효과가 없습니다" 안내를 붙인다(P22, 멱등).
        /// 동적 해상도는 Windows에서 DirectX 12 전용(Unity 문서)인데 이 앱은 투명 창 때문에 D3D11 고정이라, 토글이 실제로는 아무것도 바꾸지 않는다.
        /// 행은 씬에 구운 Toggle 프리팹 인스턴스(라벨 왼쪽·스위치 오른쪽)라 베이커가 없다 — 라벨 글자 끝과 스위치 사이에 오른쪽 정렬 보조 텍스트를 런타임에 둔다.
        /// 행과 함께 켜지고 꺼지며(MSAA일 때만 보이는 행), 클릭은 막지 않는다(raycastTarget 끔 — 투명 창 클릭 통과).
        /// </summary>
        static void AddDynamicResolutionHint(ToggleManager toggleManager)
        {
            var toggles = toggleManager != null ? toggleManager.Toggles : null;
            int index = (int)UISettingEnums.TogglesEnum.IsDynamicResolution;
            var toggle = toggles != null && index < toggles.Count ? toggles[index] : null;
            if (toggle == null)
            { Debug.LogWarning("[UiBootstrap] 다이나믹 해상도 토글 미발견 — 효과 없음 안내 생략"); return; }
            var row = toggle.transform as RectTransform;
            if (row == null || row.Find(DynamicResolutionHintName) != null) return;

            var label = row.Find("Text (TMP)")?.GetComponent<TMPro.TMP_Text>();
            // 안내 왼쪽 끝 = 라벨 글자가 실제로 끝나는 곳 + 12(라벨 상자는 290px라 상자 끝이 아니라 글자 끝을 쓴다 — 영어 라벨 길이도 따라간다).
            float left = 16f;
            if (label != null)
            {
                var labelRt = label.rectTransform;
                float textWidth = Mathf.Min(labelRt.rect.width, label.GetPreferredValues(label.text).x);
                left = labelRt.anchoredPosition.x - labelRt.pivot.x * labelRt.rect.width + textWidth;
            }
            left += 12f;

            var go = new GameObject(DynamicResolutionHintName, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(row, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(1f, 0.5f);
            rt.offsetMin = new Vector2(left, 0f);
            rt.offsetMax = new Vector2(-DynamicResolutionHintRightInset, 0f);
            var tmp = go.AddComponent<TMPro.TextMeshProUGUI>();
            if (label != null) { tmp.font = label.font; tmp.fontSharedMaterial = label.fontSharedMaterial; }
            tmp.text = Loc.T("현재 그래픽 API에서는 효과가 없습니다");
            tmp.fontSize = OpenMascotAI.Layout.UiTheme.FontSmall;
            tmp.color = OpenMascotAI.Layout.UiTheme.TextSecondary;
            tmp.alignment = TMPro.TextAlignmentOptions.MidlineRight;
            tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            tmp.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
        }

        /// <summary>
        /// 가이드 팝업의 '설명서' 버튼을 인앱 뷰어(GuideViewer)로 배선 (4차 F5, R2).
```
바꾼 뒤:
```csharp
        }

        /// <summary>
        /// 가이드 팝업의 '설명서' 버튼을 인앱 뷰어(GuideViewer)로 배선 (4차 F5, R2).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SideBarManager.cs` — «SetText((int)UISettingEnums.TextsEnum.Fr»:

바꾸기 전:
```csharp
            SetText((int)UISettingEnums.TextsEnum.FrameLimitSidebarText,
                OpenMascotAI.Settings.GraphicsRules.TargetFps(
                    Scrollbars[(int)UISettingEnums.ScrollbarEnum.FrameLimitScrollbar].value).ToString());
```
바꾼 뒤:
```csharp
            // 최대 프레임 값 글 — 단위를 붙인다("60fps", 캐릭터 앱 C4a)
            SetText((int)UISettingEnums.TextsEnum.FrameLimitSidebarText,
                OpenMascotAI.Settings.GraphicsRules.FpsLabel(Scrollbars[(int)UISettingEnums.ScrollbarEnum.FrameLimitScrollbar].value));
```

- [ ] **Step 3: 컴파일 확인, 남은 것 찾기**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.GraphicsRulesTests|OpenMascotAI.Settings.Tests.SettingsViewRulesTests|OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests", "-testResults", "$Proj\Logs\c4a_t5.xml", "-logFile", "$Proj\Logs\c4a_t5.log")
Read-TestRun "$Proj\Logs\c4a_t5.xml"
Show-CompileErrors "$Proj\Logs\c4a_t5.log"
Get-ChildItem OpenMascotAI_Client/Assets/Scripts/OpenMascotAI -Recurse -Filter *.cs | Where-Object { $_.FullName -notmatch '\\Editor\\' } | Select-String -Pattern 'DynamicResolutionHint|효과가 없습니다|TargetFps\([^)]*\)\.ToString\(\)' | ForEach-Object { "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
```

Expected: `total=56 passed=56 failed=0`(GraphicsRules 18 + SettingsViewRules 13 + SettingsLayoutSpec 25), `error CS` 없음, 찾기는 아무 줄도 없다(옛 안내 줄·옛 값 글).

- [ ] **Step 4: 번역 표 — `sync` 한 번, 채움 하나**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +3 −1 → 988개`, `web: +0 −0 → 1702개`. 지운 것은 "현재 그래픽 API에서는 효과가 없습니다" 하나, 더한 것은 아래 채움의 셋([보기]는 숨긴 값 알림과 같은 키 "보기"라 이미 있다). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c4a_t5_client.json`

```json
{
 "세부 값은 고급 설정에서 바꿀 수 있어요": "You can change the details in advanced settings",
 "세부 값은 화면 품질이 '직접 설정'일 때만 바꿀 수 있어요(최대 프레임 빼고)": "Details can only be changed when Display quality is 'Custom' (except Max frame rate)",
 "직접 설정으로 바꾸기": "Switch to Custom"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c4a_t5_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `client: 3개 채움`, `[]`, `OK`.

- [ ] **Step 5: 정적 게이트 기준치 줄이기, 스크립트 테스트**

옛 안내가 사라져 기준치 1건(합니다체)이 고쳐졌다:

```powershell
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: 첫 실행 종료 코드 1 — `고쳐짐(기준치에서 지운다 — --prune): haeyo|ko|hamnida||현재 그래픽 API에서는 효과가 없습니다`, `위반 174건 · 기준치 172건 · 예외 3건 · 새 위반 0 · 고쳐짐 1`; `--prune` → `기준치 −1 · 예외 −0 → 기준치 171건`; 다시 → `위반 174건 · 기준치 171건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`; `P+2 passed, S skipped`.

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GraphicsCustomNotes.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GraphicsCustomNotes.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SideBarManager.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 그래픽 탭 런타임 — 화면 품질 카드의 '직접 설정' 안내 두 줄(GraphicsCustomNotes — 기본 보기 + 직접 설정이면 '세부 값은 고급 설정에서' [보기], 고급 보기 + 직접 설정 아님이면 '직접 설정일 때만(최대 프레임 빼고)' [직접 설정으로 바꾸기]), 최대 프레임 값 60fps, 숨김이 된 다이나믹 해상도 줄의 옛 안내 지움, 번역 표 sync, 정적 게이트 기준치 172 → 171 — 스펙 2026-10-16 character-app-ui §3-2·§5-1, 캐릭터 앱 C4a

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 6: 전체 확인 — EditMode 전체·게이트·Win64 빌드·실빌드(두 탭 기본·고급 × 한국어·영어 글 쏟기와 '후' 캡처, '직접 설정' 안내, 다른 PC 안내, 실패 알림, 표정·모션 설정 버튼)

**Files:** (코드 변경 없음 — 실패가 나오면 고친 커밋을 그 Task의 꼴로 더하고 이 Task를 다시 돈다. 결과 파일·캡처는 스크래치에만)

- [ ] **Step 1: EditMode 전체(스크래치 사본)**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c4a_full.xml", "-logFile", "$Proj\Logs\c4a_full.log")
Read-TestRun "$Proj\Logs\c4a_full.xml"
Show-CompileErrors "$Proj\Logs\c4a_full.log"
```

Expected: `total=B+38`(C3 끝이 3479면 3517), `failed=1`(Task 0과 같은 `OrtUnityEnvTest.GetOrtLibPathExists`만), `error CS` 없음.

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

Expected: `P+2 passed, S skipped`(Task 0 Step 5의 수 + Task 0d의 둘); `[]`; `[]`; `OK`; `위반 174건 · 기준치 171건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`; 관리 패널 정적 테스트 Task 0과 같은 수 모두 통과.

- [ ] **Step 3: Win64 빌드(스크래치 사본 → 스크래치 빌드 폴더)**

```powershell
. "<스크래치>\c4aunity\c4aunity.ps1"
Sync-Scratch
Select-String -Path "$Proj\ProjectSettings\ProjectSettings.asset" -Pattern "^  productName:"
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$Tmp\omac4b", "-logFile", "$Proj\Logs\c4a_build.log") -TimeoutMin 60
Select-String -Path "$Proj\Logs\c4a_build.log" -Pattern "\[PlayerBuild\]"
Show-CompileErrors "$Proj\Logs\c4a_build.log"
```

Expected: `productName: OpenMascotAI C4a Check`, `[PlayerBuild] Succeeded errors=0 …`, `error CS` 없음.

- [ ] **Step 4: 실빌드 준비 — 확인, 변수**

먼저 확인한다(Task 0 Step 27과 같다): ① 사용자의 캐릭터 앱이 켜져 있지 않아야 한다(켜져 있으면 멈추고 보고, 대신 끄지 않는다). ② 스크래치 포트 47545·47990~47993을 다른 프로그램이 쓰지 않는다. 확인용 빌드는 서버 포트 47545·관리 패널 포트 47990~47993(`-panelports`)만 본다 — 사용자의 서버·관리 패널은 켜져 있어도 건드리지 않는다. 무인 확인은 [관리 패널 열기]·[보기]·[직접 설정으로 바꾸기]를 누르지 않는다(사용자 실측 점검표). 앱은 바탕화면 위에 1~2분씩 뜬다(누르지 않는다). 매 실행의 첫 `shown`은 시작 화면 원인 화면(`[IntroDump] intro/…`)이고, 30초 뒤 메인 화면이 뜬 다음 검사 인자가 돈다. 이 Task의 실행은 `--shots`로 '후' 캡처를 함께 남긴다(Task 7이 본다).

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $B = "<스크래치>\c4abuild"; $O = "<스크래치>\c4aout"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$PP = @("-panelports", "47990-47993")
$TABS = @("-settingstab", "Live2D,Live2Dm,Live2Db,Graphic,Graphicb", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$A = "$O\after"
$OK = @("[SettingsView] 캐릭터 탭 안내 줄 설치(ViewRow_ServerHint)", "[SettingsView] 그래픽 탭 '직접 설정' 안내 두 줄 설치", "[SettingsLayout] 설정 카드 순서 — 스펙과 일치", "[SettingsLayout] 단계 표 대상 — 씬과 일치")
$BAD = @("3D 보기 카드(CharacterViewCard) 또는 그 슬라이더 행 없음", "단계 표지가 없는 설정 줄", "캐릭터 탭 안내 줄 생략", "'직접 설정' 안내 생략", "카드 위젯 결손")
```

- [ ] **Step 5: 실빌드 — 두 탭 기본 보기(한국어·영어) 금지어 0건**

```powershell
& $PY "<스크래치>\c4arun.py" $B $A s_ko --shots --expect 6 --seconds 150 --log-has @OK --log-lacks @BAD -- -uitextdump "$A\s_ko.json" @PP @TABS
& $PY "<스크래치>\c4acheck.py" $R "$A\s_ko.json" --zero settings/Menu settings/Graphic --where-has "settings/Menu=이름·성격·목소리는 서버에서 정해요." "settings/Menu=관리 패널 열기" "settings/Menu=캐릭터 가져오기" "settings/Menu=표정·모션 설정" "settings/Menu=크기" "settings/Menu=캐릭터 크기" "settings/Menu=100%" "settings/Menu=말풍선" "settings/Menu=모두" "settings/Menu=입력창" "settings/Menu=캐릭터 가까이 가면" "settings/Menu=글자 크기" "settings/Menu=반응" "settings/Menu=마우스 따라보기" "settings/Graphic=캐릭터를 띄울 모니터" "settings/Graphic=화면 품질" "settings/Graphic=전체 품질" "settings/Graphic=최저" "settings/Graphic=직접 설정" --absent "매핑 편집" "가져오기" "폴더 열기" "캐릭터 폴더 열기" "캐릭터 그림 품질" "3D 캐릭터 보기" "25%" "세부 값은 고급 설정에서 바꿀 수 있어요" "세부 값은 화면 품질이 '직접 설정'일 때만 바꿀 수 있어요(최대 프레임 빼고)"
& $PY "<스크래치>\c4arun.py" $B $A s_en --shots --expect 6 --seconds 150 --log-has @OK --log-lacks @BAD -- -uilang en -uitextdump "$A\s_en.json" @PP @TABS
& $PY "<스크래치>\c4acheck.py" $R "$A\s_en.json" --zero settings/Menu settings/Graphic --where-has "settings/Menu=The name, personality and voice are set on the server." "settings/Menu=Open control panel" "settings/Menu=Import character" "settings/Menu=Expressions & motions" "settings/Menu=Character size" "settings/Menu=Follow the mouse" "settings/Graphic=Display quality" "settings/Graphic=Overall quality" "settings/Graphic=Lowest" "settings/Graphic=Custom"
```

Expected: 두 실행 모두 `shown 6개`·`Exception 줄 0개`·종료 코드 0(로그에 안내 줄 설치·'직접 설정' 안내 설치·기동 자가 점검 "일치" 두 줄이 있고, 3D 보기 카드 경고·표지 없는 줄·설치 생략·위젯 결손이 없다), c4acheck 둘 모두 종료 코드 0 — **`settings/Menu`·`settings/Graphic`의 금지어 0건**(스펙 §11의 4 — 이 단계의 끝 기준; '전'은 한국어 1·7, 영어 0·2), 안내 줄·옮긴 버튼·새 이름·실제 배율 "100%"(옛 슬라이더 자리 "25%"가 아니다)가 있고, 고급 줄([캐릭터 폴더 열기]·그림 품질)·3D 보기 카드(기본 캐릭터는 2D)·'직접 설정' 안내(기본 화면 품질은 직접 설정이 아니다)는 없다. 금지어가 남으면 그 글(c4acheck가 자리·규칙·글을 보인다)을 고친 커밋을 그 Task 꼴로 더한다.

- [ ] **Step 6: 실빌드 — 두 탭 고급 보기(한국어·영어)**

```powershell
& $PY "<스크래치>\c4arun.py" $B $A a_ko --shots --expect 6 --seconds 150 --log-has @OK --log-lacks @BAD -- -uiview advanced -uitextdump "$A\a_ko.json" @PP @TABS
& $PY "<스크래치>\c4acheck.py" $R "$A\a_ko.json" --where-has "settings/Menu=캐릭터 폴더 열기" "settings/Menu=캐릭터 그림 품질" "settings/Menu=원본" "settings/Menu=더 줄이기(2048)" "settings/Menu=간격 무작위" "settings/Graphic=프레임" "settings/Graphic=수직 동기화(VSync)" "settings/Graphic=최대 프레임" "settings/Graphic=60fps" "settings/Graphic=계단 현상 줄이기(안티앨리어싱)" "settings/Graphic=방식" "settings/Graphic=세부" "settings/Graphic=비스듬한 면 선명하게(이방성 필터링)" "settings/Graphic=그림 해상도" "settings/Graphic=렌더링 방식(개발용)" "settings/Graphic=세부 값은 화면 품질이 '직접 설정'일 때만 바꿀 수 있어요(최대 프레임 빼고)" "settings/Graphic=직접 설정으로 바꾸기"
& $PY "<스크래치>\c4arun.py" $B $A a_en --shots --expect 6 --seconds 150 --log-has @OK --log-lacks @BAD -- -uiview advanced -uilang en -uitextdump "$A\a_en.json" @PP @TABS
& $PY "<스크래치>\c4acheck.py" $R "$A\a_en.json" --where-has "settings/Menu=Open character folder" "settings/Graphic=Vertical sync (VSync)" "settings/Graphic=60fps" "settings/Graphic=Smooth jagged edges (anti-aliasing)" "settings/Graphic=Switch to Custom"
```

Expected: 두 실행 모두 `shown 6개`·`Exception 줄 0개`·종료 코드 0, c4acheck 둘 모두 종료 코드 0 — 고급 줄과 '직접 설정' 안내(고급 보기 + 직접 설정 아님)가 있다. 고급 보기의 금지어(계단 현상 방식의 FXAA·SMAA·TAA·MSAA, '수직 동기화(VSync)' 등 — 기술 이름)는 검사 대상이 아니다(스펙 §5-1) — 수만 보고에 적는다.

- [ ] **Step 7: 실빌드 — 화면 품질이 '직접 설정'일 때(기본·고급)**

```powershell
& $PY "<스크래치>\c4arun.py" $B $A c_simple --shots --set graphics.presetId=6 --expect 2 --seconds 150 --log-has @OK -- -uitextdump "$A\c_simple.json" @PP -settingstab "Graphic" -settingstabdelay 10
& $PY "<스크래치>\c4acheck.py" $R "$A\c_simple.json" --zero settings/Graphic --where-has "settings/Graphic=세부 값은 고급 설정에서 바꿀 수 있어요" "settings/Graphic=보기" "settings/Graphic=직접 설정" --absent "세부 값은 화면 품질이 '직접 설정'일 때만 바꿀 수 있어요(최대 프레임 빼고)"
& $PY "<스크래치>\c4arun.py" $B $A c_adv --shots --set graphics.presetId=6 --set graphics.custom.vsync=0 --set graphics.frameLimit=1 --expect 2 --seconds 150 --log-has @OK -- -uiview advanced -uitextdump "$A\c_adv.json" @PP -settingstab "Graphic" -settingstabdelay 10
& $PY "<스크래치>\c4acheck.py" $R "$A\c_adv.json" --where-has "settings/Graphic=300fps" --absent "세부 값은 고급 설정에서 바꿀 수 있어요" "세부 값은 화면 품질이 '직접 설정'일 때만 바꿀 수 있어요(최대 프레임 빼고)"
```

Expected: 두 실행 모두 `shown 2개`(시작 화면 + 그래픽 탭)·종료 코드 0, c4acheck 둘 모두 종료 코드 0 — 기본 보기 + 직접 설정이면 화면 품질 카드에 "세부 값은 고급 설정에서 바꿀 수 있어요" + [보기](금지어 0건), 고급 보기 + 직접 설정이면 두 안내 모두 없고 최대 프레임 값이 "300fps"(직접 설정의 수직 동기화를 끔으로 둬야 최대 프레임 줄이 보인다 — 값 칸이 가장 긴 글, Task 7에서 칸을 넘지 않는지 본다).

- [ ] **Step 8: 실빌드 — 서버가 다른 PC일 때 캐릭터 탭 안내 줄**

```powershell
& $PY "<스크래치>\c4arun.py" $B $A r_ko --shots --set server.ip=s:192.0.2.1 --expect 2 --seconds 150 --log-has "[SettingsView] 캐릭터 탭 안내 줄 설치(ViewRow_ServerHint)" -- -uitextdump "$A\r_ko.json" @PP -settingstab "Live2D" -settingstabdelay 10
& $PY "<스크래치>\c4acheck.py" $R "$A\r_ko.json" --zero settings/Menu --where-has "settings/Menu=이름·성격·목소리는 서버에서 정해요. 서버 PC(192.0.2.1)의 관리 패널에서 바꿀 수 있어요." --absent "관리 패널 열기"
```

Expected: `shown 2개`(시작 화면 '서버 PC(192.0.2.1)에 닿지 못했어요'(C3 — R2) + 캐릭터 탭)·종료 코드 0, c4acheck 종료 코드 0 — 다른 PC면 버튼 없이 두 문장(주소는 문서용 192.0.2.1).

- [ ] **Step 9: 실빌드 — 캐릭터 실패 알림('▸ 자세히')**

```powershell
& $PY "<스크래치>\c4arun.py" $B $A al_ko --shots --expect 3 --seconds 150 --log-has "[DebugArgs] -characteralert shown" "[DebugArgs] -characteralert+details shown" -- -uitextdump "$A\al_ko.json" @PP -characteralert -characteralertdelay 8
& $PY "<스크래치>\c4acheck.py" $R "$A\al_ko.json" --zero alert/character --where-has "alert/character=캐릭터 가져오기" "alert/character=캐릭터 파일을 읽지 못했어요." "alert/character=자세히" "alert/character=확인" --absent "moc3 파일이 없어요: sample.moc3" "Ok"
& $PY "<스크래치>\c4arun.py" $B $A al_en --shots --expect 3 --seconds 150 -- -uilang en -uitextdump "$A\al_en.json" @PP -characteralert -characteralertdelay 8
& $PY "<스크래치>\c4acheck.py" $R "$A\al_en.json" --zero alert/character --where-has "alert/character=Import character" "alert/character=Couldn't read the character file." "alert/character=Details" "alert/character=Confirm" --absent "Ok"
```

Expected: 두 실행 모두 `shown 3개`(시작 화면 + 접힌 알림 + 펼친 알림)·종료 코드 0, c4acheck 둘 모두 종료 코드 0 — 제목 = 하려던 일, 본문 = 쉬운 말, 머리 "▶ 자세히"(앱 글꼴에 ▸가 없으면 ▶ — C3), 버튼 [확인](영어 "Confirm" — 프리팹 글 'Ok'가 아니다), 이유 원문(파일 이름)은 화면 글 검사 밖('▸ 자세히' 안 — 접힌 판에서는 보이지 않는다). 둘째·셋째 그림의 판 높이가 다르면(펼친 판이 원문 한 줄과 [복사]만큼 길다) 세로 맞춤이 돈 것이다 — Task 7에서 본다.

- [ ] **Step 10: 실빌드 — [표정·모션 설정] 버튼(옮긴 자리에서 창이 열린다)**

```powershell
& $PY "<스크래치>\c4arun.py" $B $A mp --shots --expect 2 --seconds 150 --log-has "[DebugArgs] -mappingwindow shown" --log-lacks "버튼 또는 그 창 없음" -- @PP -uitextdump "$A\mp.json" -mappingwindow -mappingwindowdelay 10
```

Expected: `shown 2개`(시작 화면 + 표정·모션 설정 창)·`Exception 줄 0개`·종료 코드 0 — 검사 인자가 [표정·모션 설정] 버튼을 이름으로 찾아(새 줄 `CharacterButtons`) 그 버튼의 `onClick`으로 창을 연다(캐릭터 카드가 새 자리의 버튼에 배선했다).

- [ ] **Step 11: 정리**

스크래치 빌드만 끈다(경로로 골라 사용자 앱을 끄지 않게):

```powershell
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c4abuild*" } | Stop-Process
Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue
```

Expected: 마지막 줄이 비어 있다. 빌드 폴더의 `settings.json`·로그는 Task 7 끝에 지운다.

---

### Task 7: '전'·'후' 캡처 보기, 금지어 수(보고용), 정리, 사용자 실측 점검표

스펙 §10-5·§11: 화면이 바뀌는 단계마다 '후' 세트를 찍는다 — 이 단계는 설정 창 캐릭터 탭(위·가운데·아래)·그래픽 탭(위·아래) × 기본·고급 × 한국어·영어, '직접 설정' 둘, 다른 PC 안내, 실패 알림 접힘·펼침, 표정·모션 설정 창. 캡처는 창 사각형만(Task 6의 `--shots`) — 화면에 사용자의 다른 창이 비칠 수 있어 캡처·글 쏟기 파일은 스크래치에만 두고 커밋하지 않으며 보고에도 옮기지 않는다. 확인용 `settings.json`은 표시 모니터를 바꾸지 않는다(주 모니터 — 사각형이 화면 좌표와 맞는다).

**Files:** (코드 변경 없음 — 결과는 보고만)

- [ ] **Step 1: '전'·'후' 나란히 보기**

`<스크래치>\c4aout\before\`(Task 0)와 `<스크래치>\c4aout\after\`(Task 6)의 같은 이름 그림(`simple_ko_02_settingstab_Live2D.png` ↔ `s_ko_02_settingstab_Live2D.png` 꼴 — 번호는 `shown` 차례)을 열어 본다:
- 캐릭터 탭 위(`…_02_settingstab_Live2D`): 맨 위 안내 줄(회색 글 두 줄까지 + 오른쪽 [관리 패널 열기]) 아래 캐릭터 카드 — 고르기, [캐릭터 가져오기]·[처음 상태로 되돌리기](기본 캐릭터 — 평소 색)·[표정·모션 설정] 세 버튼이 한 줄에 고르게 나뉘고 글이 버튼 안에 들어간다(영어 "Import character"·"Restore original"·"Expressions & motions"가 잘리면 보고), 빈 상태 줄 자리가 없다(전에는 버튼 줄 아래 빈 줄이 있었다), 그 아래 '크기' 카드 "캐릭터 크기 … 100%".
- 가운데·아래(`…_03_…Live2Dm`·`…_04_…Live2Db`): 말풍선 끔/알림만/모두, 입력창, 글자 크기, '반응' 카드. 고급(`a_…`)에서는 캐릭터 카드 맨 아래 "고급" 소제목 밑에 [캐릭터 폴더 열기] 한 줄·'캐릭터 그림 품질', 반응 카드의 간격 무작위·가장 길게·가장 짧게, 감정 이미지 카드의 새 안내 글·'생각 중'.
- 그래픽 탭(`…_05_settingstab_Graphic`·`…_06_settingstab_Graphicb`): 기본은 '표시 모니터'·'화면 품질'(전체 품질 — 선택된 값 "높음"·영어 "High") 두 카드뿐; 고급은 화면 품질 카드 아래 회색 안내 "세부 값은 화면 품질이 '직접 설정'일 때만 …" + [직접 설정으로 바꾸기], 프레임(수직 동기화(VSync) 끔·최대 프레임 60fps)·계단 현상 줄이기(안티앨리어싱)(방식 끔)·세부(비스듬한 면 선명하게(이방성 필터링) — 칸 이름이 두 줄로 감겨도 드롭다운과 겹치지 않는다, 그림 해상도, 렌더링 방식(개발용)). 영어 고급의 긴 이름("Show the character on"·"Vertical sync (VSync)"·"Max frame rate"는 두 줄, "Anisotropic filtering"도 두 줄)도 겹치지 않는다. 화면 품질 카드의 회색 안내는 두 줄로 감겨 "(최대 프레임 빼고)"까지 보인다(영어 "… 'Custom' (except max frame rate)").
- '직접 설정'(`c_simple_02_…`·`c_adv_02_…`): 기본 보기 화면 품질 카드에 "세부 값은 고급 설정에서 바꿀 수 있어요" + [보기]; 고급 보기에는 안내가 없고 최대 프레임 값 "300fps"가 값 칸 안에 들어간다(넘치면 보고 — 값 칸 폭은 C1 `SettingsWordingBaker`가 정했다).
- 다른 PC(`r_ko_02_…`): 안내 줄이 버튼 없이 두 문장 "… 서버 PC(192.0.2.1)의 관리 패널에서 바꿀 수 있어요."(두 줄로 감겨도 잘리지 않는다 — 넘치면 말줄임).
- 실패 알림(`al_ko_02_characteralert`·`al_ko_03_characteralert_details`, 영어 `al_en_…`): 제목 "캐릭터 가져오기", 본문 "캐릭터 파일을 읽지 못했어요.", 본문과 [확인] 사이 "▶ 자세히"; 펼친 그림은 판이 그만큼 길어지고 회색 원문 "moc3 파일이 없어요: sample.moc3" + [복사]가 [확인] 위에 보인다(겹치지 않는다).
- 표정·모션 설정 창(`mp_02_mappingwindow`): 창이 열린다(창 안 문구는 C8 몫).

이상하면(겹침·잘림·빈 네모 글자·빈 줄 자리) 무엇이 어디서 그런지 보고에 적는다 — 고칠 것이면 그 Task 꼴의 커밋으로 고치고 Task 6을 다시 돈다.

- [ ] **Step 2: 금지어 수 — '전'과 견주기(보고용)**

Task 0·6의 글 쏟기 파일로(새 셸이어도 돌게 변수를 다시 정한다):

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
foreach ($n in "simple_ko", "simple_en", "adv_ko") { & $PY "<스크래치>\c4acheck.py" $R "<스크래치>\c4aout\before\$n.json" }
foreach ($n in "s_ko", "s_en", "a_ko", "a_en", "c_simple", "r_ko", "al_ko", "al_en") { & $PY "<스크래치>\c4acheck.py" $R "<스크래치>\c4aout\after\$n.json" }
```

Expected: 모두 종료 코드 0(표지 없는 줄 0). 보고에 아래 꼴의 표를 적는다(자리별 수는 c4acheck의 `자리별:` 줄):

| 모음 | 전(C3 끝) | 후(C4a) | 비고 |
|---|---|---|---|
| 캐릭터 탭 기본(`settings/Menu`) 한국어·영어 | 1 · 0 | 0 · 0 | '매핑 편집' |
| 그래픽 탭 기본(`settings/Graphic`) 한국어·영어 | 7 · 2 | 0 · 0 | 화면 품질 영어 선택지 |
| 두 탭 고급 한국어 | … | … | 기술 이름(FXAA 등·VSync) — 검사 대상 아님 |
| 실패 알림(`alert/character`) 한국어·영어 | — | 0 · 0 | 새 화면 |
| 정적 게이트 | 206 | 171 + 예외 3 | 기준치 −35, 예외 +3(관리 패널 머리글 1 — Task 0, 고급 칸 VSync 2) |

- [ ] **Step 3: 정리**

스크래치 빌드가 남았으면 끄고(Task 6 Step 11과 같다), 빌드 폴더의 확인용 설정·사본 제품의 레지스트리·LocalLow를 지운다:

```powershell
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c4abuild*" } | Stop-Process
Remove-Item "<스크래치>\c4abuild\settings.json" -ErrorAction SilentlyContinue
Remove-Item "HKCU:\Software\MelissaIndustry\OpenMascotAI C4a Check" -Recurse -ErrorAction SilentlyContinue
Remove-Item "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI C4a Check" -Recurse -ErrorAction SilentlyContinue
Test-Path "<스크래치>\c4abuild\settings.json", "HKCU:\Software\MelissaIndustry\OpenMascotAI C4a Check", "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI C4a Check"
```

Expected: `False`·`False`·`False`(경로 끝이 `OpenMascotAI C4a Check`인 것만 지운다 — 사용자 앱의 `…\OpenMascotAI`는 건드리지 않는다). 정션 `%TEMP%\omac4`·`%TEMP%\omac4b`는 다음 단계가 쓸 수 있으니 그대로 둔다(지울 때는 `cmd /c rmdir "%TEMP%\omac4"` — 정션만 지워지고 스크래치 사본은 남는다). 캡처·글 쏟기 파일은 커밋하지 않는다. `git status --short`에 이 계획의 커밋 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

- [ ] **Step 4: 사용자 실측 점검표(보고에 그대로 싣는다)**

이 단계는 Task 0(C3 검토 후속)의 시작 화면·서버 연결 탭 동작과 설정 창 캐릭터·그래픽 탭·캐릭터 실패 알림이 바뀐다. 무인 확인(Task 0 끝·Task 6)이 보지 못하는 손 조작을 사용자가 실제 앱(빌드)에서 본다(1~4 — C3 검토 후속, 5~ — C4a):

1. **[관리 패널 열기]가 매번 먹는다(I1·M4)**: 관리 패널은 켜 두고 서버는 멈춘 채 설정 → 서버 연결 탭을 열어 둔다(탭이 5초마다 관리 패널을 찾는다). [관리 패널 열기]를 몇 초 간격으로 여러 번 누르면 누를 때마다 관리 패널 창이 앞으로 온다(전에는 찾는 중에 누르면 아무 일도 없었다). 관리 패널까지 끄고 시작 화면('서버가 꺼져 있어요')에서 [관리 패널 열기]를 누르자마자 [다시 시도]를 누르면, 다음 화면에 '관리 패널이 꺼져 있어요' 줄이 끼어들지 않는다.
2. **켜는 중 화면의 [서버 없이 시작](M3)**: 관리 패널에서 [서버 시작]을 누른 직후 캐릭터 앱을 켜 '서버를 켜는 중이에요… N초' 화면이 뜨면 [서버 없이 시작]을 누른다 — 곧바로(1초 안) 메인 화면으로 넘어간다(전에는 /health 확인·관리 패널 찾기가 끝날 때까지 몇 초 걸렸다).
3. **상태 줄·상태등 풍선의 원인(M2·M5)**: 서버와 관리 패널을 모두 끈 채 앱을 켜 [서버 없이 시작]하고 화면 아래 서버 상태등에 마우스를 올리면 "서버: 연결 끊김 — 관리 패널에서 서버가 켜져 있는지 확인해 주세요"(관리 패널을 아직 찾지 않았다 — 전에는 "서버가 꺼져 있어요"라고 단정했다). 설정 → 서버 연결 탭을 열면 몇 초 안에 상태 줄이 "연결 끊김 — 서버가 꺼져 있어요"가 되고, 설정 창을 닫으면 풍선은 다시 앞의 줄로 돌아간다. 서버 연결 탭에서 [관리 패널 열기] → "관리 패널이 꺼져 있어요. …" 줄이 나온 뒤 관리 패널을 켜면 몇 초 안에 그 줄이 접힌다(탭을 다시 열어도 접혀 있다).
4. **잠긴 채 넘겨받기(M10)**: 설정 → 잠금 탭에서 '부팅 시 잠금'을 켜고(비밀번호를 아는 상태로) 서버를 끈 채 앱을 다시 켠다. 시작 화면 '서버가 꺼져 있어요'에서 [서버 주소 바꾸기] → 메인 화면이 잠긴 채 뜬다(설정 창은 열리지 않는다) → 비밀번호로 잠금을 풀면 곧 설정 창이 '서버 연결' 탭으로 열리고 서버 주소 칸에 커서가 있다(전에는 잠겨 있으면 넘긴 칸을 버렸다). 확인한 뒤 '부팅 시 잠금'을 원래대로 돌려 둔다.
5. 캐릭터 탭 맨 위 [관리 패널 열기]: 관리 패널이 켜져 있으면 그 창이 설정 창 위로 온다(최소화돼 있으면 복원) — 관리 패널 창을 닫고(브라우저 모드) 누르면 기본 브라우저로 열린다 — 관리 패널까지 끄고 누르면 아무것도 켜지지 않고 그 아래 "관리 패널이 꺼져 있어요. …" + [켜는 방법 보기 ↗](누르면 설명서). 서버 주소를 다른 PC로 바꾸고 [서버 설정 적용]하면 몇 초 안에 안내 줄이 버튼 없는 두 문장으로 바뀐다.
6. VRM(3D) 캐릭터로 바꾸면 캐릭터 카드 바로 아래 '3D 캐릭터 보기' 카드(조명 밝기·위아래 각도·좌우 각도 + 각 [처음으로])가 나타나고 2D로 돌아가면 사라진다. 슬라이더를 움직인 뒤 [취소]하면 처음 값으로 돌아간다(카드에 '바로 저장' 표시가 없다 — [확인]·[취소]를 따른다).
7. [표정·모션 설정](이제 [캐릭터 가져오기]·[삭제] 줄) → 표정·모션 설정 창이 설정 창 옆에 열린다. '고급 설정 보기'를 끄면 [캐릭터 폴더 열기] 줄과 '캐릭터 그림 품질'이 사라지고, 켜면 캐릭터 카드 맨 아래 "고급" 소제목 밑에 나온다.
8. 기본 캐릭터에서 [처음 상태로 되돌리기](평소 색) → 카드 안 확인 줄 "기본 캐릭터를 처음 받은 상태로 되돌릴까요? 바꾼 표정·모션 설정이 사라져요." + [되돌리기]·[취소]. 가져온 캐릭터에서는 [삭제](빨강) → "'이름' 캐릭터를 지울까요? 캐릭터 폴더가 통째로 지워지고 되돌릴 수 없어요." + [삭제] → [취소]로 닫힌다(지우지 않는다).
9. [캐릭터 가져오기] → 파일 고르기 창 제목 "캐릭터 파일 고르기", 형식 "캐릭터 파일 (*.model3.json;*.vrm)". 아무 `.txt`나 고르면 알림 "캐릭터 가져오기 / Live2D 캐릭터 파일(model3)이나 VRM 파일을 골라 주세요."('▸ 자세히' 없음); 깨진 model3(예: moc3를 뺀 폴더)를 고르면 "캐릭터 파일을 읽지 못했어요." + "▶ 자세히"(펼치면 원문 "moc3 파일이 없어요: …" + [복사]). 캐릭터 카드 아래 상태 줄은 실패한 동안에만 보인다.
10. Ctrl+휠로 캐릭터 크기를 바꾸면 설정 창 '크기' 칸 값이 실제 배율(원본 100%, 30~300%)로 함께 바뀐다.
11. 그래픽 탭에서 화면 품질을 '직접 설정'으로 고르고 '고급 설정 보기'를 끈 채 보면 "세부 값은 고급 설정에서 바꿀 수 있어요" + [보기] → 누르면 고급이 켜지고 '프레임' 카드로 스크롤된다. 고급에서 화면 품질을 '높음'으로 바꾸면 "세부 값은 화면 품질이 '직접 설정'일 때만 바꿀 수 있어요(최대 프레임 빼고)" + [직접 설정으로 바꾸기] → 누르면 화면 품질이 '직접 설정'이 되고 세부 칸이 진해진다(저장은 [확인], [취소]면 되돌아간다). 최대 프레임 값은 "60fps"처럼 단위가 붙는다.
12. 대화 기록 창(영어 화면): 서버가 캐릭터 이름을 주기 전 말한 사람 이름이 "Lucia Valentine"(한국어 화면은 "루시아 발렌타인"), 서버가 다른 이름을 주면 그 이름 그대로.
13. 영어(설정 → 언어 English): 캐릭터·그래픽 탭의 버튼·칸 이름이 잘리지 않는다(특히 버튼 줄 "Import character · Delete · Expressions & motions"와 고급 세부 칸 이름).
14. 알고 있는 과도기(다음 단계): 영어 실패 알림 제목 "Import character"가 머리 칸 ✕에 붙어 보인다(알림 머리 여백 — C6), 도움말 탭 요약본의 '매핑 편집'(도움말 단계), 표정·모션 설정 창 안 문구(C8), 소리·마이크·자비스 탭(C4b), 서버 연결·일반·잠금 탭(C4c), 업데이트·도움말·정보·개발자 도구 탭(C4d), [서버 설정 적용]과 하단 줄(C5).

---

## 이 계획에서 정한 것(스펙이 정하지 않은 부분)

**C3 검토 후속(Task 0)** — 조정자가 C3 코드 검토 결과(I1·M1~M11·주석 하나)를 C4a 앞에 두라고 했다. 캐릭터 탭 안내 줄(Task 4)이 고친 찾기·열기 서비스의 세 번째 쓰는 곳이라 먼저 고친다. 검토 항목마다 C3 구현 커밋 `121667a9`에서 그 자리가 그대로인지 먼저 보았다(계획 검증 기록). 아래 가운데 '사용자 대신 정한 것'은 검토가 두 길을 내놓았거나 문구를 정해야 했던 것이다.

- **커밋 넷(0a~0d)과 끝 확인**: 버튼(0a) → 순수 판정·문구(0b — EditMode가 본다) → 흐름·연결(0c) → 파이썬 대조(0d), 그다음 이 Task만의 EditMode 전체·게이트·Win64 빌드·실빌드(Task 0 끝). 그 상태에서 멈추면 C3 검토 후속만 따로 내보낼 수 있다. C4a의 '전' 세트는 같은 빌드로 찍는다(Task 0은 캐릭터·그래픽 탭을 바꾸지 않는다 — 빌드를 한 번 아낀다).
- **열기 표시와 찾기 차례(I1)**: 시한부 표시를 순수 구조체 `Intro/Model/TimedLease`로 뺐다(잡기·늘리기·놓기 — 시계는 부르는 쪽이 넘겨 EditMode가 본다). `Opening`은 [관리 패널 열기]가 시작될 때 잡고(부르는 쪽이 `StartCoroutine`한 그 프레임 — 두 번 누름을 막는다) 끝나는 모든 길(창을 찾음·브라우저로 엶·꺼져 있음)에서 놓으며, 앞의 찾기를 기다리는 동안과 포트를 물을 때마다 늘린다 — 코루틴이 중간에 버려지면(Unity는 finally를 돌리지 않는다) 때가 지나 저절로 풀린다. 버튼 셋(시작 화면·서버 연결 탭·캐릭터 탭 안내 줄)은 `Opening`만 보고, `Busy`는 서버 연결 탭의 5초 간격 배경 찾기를 겹쳐 띄우지 않는 데만 쓴다. 열기가 돌고 있는 찾기를 기다렸다가 제 찾기를 하는 것은 C3 그대로(포트 하나를 두 번 묻지 않게).
- **늦은 결과(M4)**: 누를 때 화면 일련번호를 잡아 두고, 찾는 사이 화면이 바뀌었으면 최상위 내리기와 '꺼져 있음' 줄만 건너뛴다 — 창을 앞으로 가져오거나 브라우저로 여는 것은 그대로 한다(사용자가 누른 일이다).
- **찾기 결과 로그(M9)**: 결과 줄이 앞과 같으면 `DebugLog.Verbose`(개발자 도구 탭의 자세한 로그 — Player.log에는 가지 않는다). 첫 결과와 바뀐 결과만 로그에 남는다.
- **찾지 않은 이 컴퓨터(M2)**: 새 원인 `LocalUnchecked`(enum 끝에 더했다 — 값을 저장하는 곳은 없지만 기존 값을 밀지 않게). 메인 화면은 서버 연결 탭이 보일 때만 관리 패널을 찾으므로 그 밖에서는 원인을 단정하지 않는다 — 짧은 한 줄은 할 일 "관리 패널에서 서버가 켜져 있는지 확인해 주세요", 원인 화면 제목은 "서버에 연결하지 못했어요"(시작 화면은 늘 찾으므로 거기서는 찾기가 버려졌을 때만 쓰인다), 버튼·링크는 L1과 같다([관리 패널 열기]·설치 설명서).
- **관리 패널 결과의 수명(M2 — 사용자 대신 정한 것)**: 검토가 낸 두 길(서버 연결 탭이 닫히면 버린다 / 10초 뒤 만료) 가운데 탭 닫힘을 골랐다 — 찾는 곳이 그 탭뿐이라 탭이 보이는 동안은 5초마다 새로 찾아 낡지 않고, 닫히면 더 찾지 않으니 그때 버리는 것이 정확하다(시계가 필요 없다). 붙어 있는 동안 늦게 온 결과는 받지 않는다.
- **'꺼져 있음' 줄(M5)**: 페이지를 다시 열 때·붙었을 때·다른 PC로 바뀌었을 때·배경 찾기가 관리 패널을 찾았을 때 접는다. 캐릭터 탭 안내 줄(Task 4)도 같은 규칙(배경 찾기가 없어 앞의 셋).
- **낡은 /health 결과(M1)**: 먼저 띄워 둔 결과는 3초(`HealthProbeFreshSec` — 요청 시간 제한과 같다) 안의 것만 쓰고, 관리 패널이 '준비됨'인데 닿지 못함(L5 나)이면 /health를 한 번 더 본다(`ShouldRecheckHealth` — 찾는 사이 서버가 막 준비됐을 수 있다). 다시 본 결과가 준비됨이면 그대로 들어간다.
- **켜는 중 화면의 [서버 없이 시작](M3)**: /health 확인·관리 패널 찾기를 자식 코루틴으로 돌리고 매 프레임 누름을 본다 — 자식은 끊지 않고 결과만 버린다(요청을 중간에 끊으면 시한부 표시만 남는다).
- **문구(M8 — 사용자 대신 정한 것)**: L5 나 본문은 주소와 포트를 함께("서버 주소와 포트 번호가 관리 패널 '기기 연결'에 나오는 것과 같은지 … (기본 포트 3545)" — '기기 연결'에서 다른 기기 접속을 켜면 서버가 이 컴퓨터의 네트워크 주소로 열릴 수 있다). 0.0.0.0·::(서버가 듣는 '아무 주소')는 요청을 만들지 않고 주소 형식 원인으로 — 시작 화면과 메인 화면(`ServerClient.Access`)이 같은 판정(`IntroFlowModel.IsWellFormedHealthUrl` → `IsUnspecifiedHost`)을 쓰므로 둘 다 같은 원인이다. 그 본문은 "이 컴퓨터의 서버면 서버 주소 칸을 비워 두고, 다른 PC의 서버면 그 PC 관리 패널의 '기기 연결'에 나오는 주소를 넣어 주세요."(빈 칸 = 이 컴퓨터 — 화면 금지어 '127.0.0.1'을 쓰지 않는다). 다른 PC의 준비 대기 넘김(L5 가)은 "서버 PC({주소})의 관리 패널에서 진행 상황을 확인해 주세요."(`Body`가 이 컴퓨터인가·주소를 받는다 — 시작 화면만 넘긴다). L4의 카드 이름은 관리 패널 홈 카드의 실제 머리글 "문제가 생겼습니다"(`OpenMascotAI_Server/Ui/web/js/tabs/monitoring/problem_card.js`)를 `PanelScreens.ProblemCard`(문맥 '관리 패널 화면')로 — 영어 "Something went wrong"은 관리 패널 번역 표와 글자까지 같아 게이트 ④가 지킨다. 관리 패널 글이라 합니다체이므로 해요체 검사는 근거와 함께 예외 하나.
- **잠긴 채 넘겨받기(M10 — 사용자 대신 정한 것)**: 검토가 낸 두 길(풀릴 때까지 들고 있기 / 한 줄 안내) 가운데 들고 있기를 골랐다 — 새 화면 글이 없어 더 단순하고 사용자가 누른 일을 끝까지 한다. 0.5초마다 잠금을 보고, 잠금 화면 위에는 설정 창을 띄우지 않는다는 C3 규칙은 그대로다.
- **`TryGetComponent`(M11)**: 검토가 짚은 두 파일(서버 연결 탭 덧붙임 `ServerStatusExtras` — 설치와 줄 복제, 숨긴 값 알림 `HiddenValuesNotice`)과 C4a의 새 두 파일(`CharacterServerHint`·`GraphicsCustomNotes`). `?? AddComponent`는 Unity의 파괴된 오브젝트 판정(`==` 재정의)을 건너뛴다.
- **계약 대조(M7)**: 서버 원문은 읽기만 한다 — 칸 이름은 감독자 `snapshot()`이 돌려주는 사전과 서비스 램프 사전(`_service`)에서, 램프 낱말은 `_set_service`류 부름과 `self._service[…] =` 대입에서 찾는다. 처음부터 통과하는 대조라 드리프트를 잡는지는 계획 검증 기록에서 보았다.

**C4a(Task 1~7)**

- **Task 나눔(0 + 7개)**: 준비·C3 검토 후속·'전' 세트(0) → 순수 값 글·보임 규칙·안내 글(1) → 캐릭터 카드 문구 모델·이유 해요체(2) → 글자 표·분류·베이커와 씬 베이크 한 번(3) → 캐릭터 탭 런타임(4) → 그래픽 탭 런타임(5) → 전체 확인과 실빌드 '후' 세트(6) → 캡처 보기·금지어 표·정리·점검표(7). 문구를 모델에 먼저 두고(Task 2) 런타임이 나중에 부르게 해(Task 4) 문구는 EditMode가 보고, 씬은 한 번만 굽는다(Task 3). 스펙 §10-5의 '지금 → 바뀐 뒤'를 나란히 보려고 Task 0 끝의 빌드로 '전' 세트를 남긴다(금지어 수의 출발점도 실측이 된다).
- **3D 캐릭터 보기 카드(스펙 §3-1·§2-5 카드 나누기)**: 캐릭터 카드 바로 아래. 베이커가 없으면 말풍선·입력 카드를 복제해 머리만 남긴다 — 서버 재부팅 카드와 같은 길이고, 말풍선·입력 카드는 머리에 '바로 저장' 배지가 없어 [확인]·[취소]를 따르는 3D 보기와 맞다(SelfCheck가 배지 없음을 본다). 행 이름의 "(3D)"는 뺐다(카드 머리가 3D를 말한다), 스펙의 "위아래 각도·좌우 각도"와 [처음으로]. 2D 캐릭터면 카드째 숨긴다(`SetContext`를 행 셋 대신 카드에 — 카드·행이 모두 기본이라 단계 표지가 없어 그대로 `SetActive`).
- **[표정·모션 설정] 옮기기**: 베이커의 새 단계(`ButtonMoves` — 출발 행의 버튼을 도착 행 맨 끝으로, 멱등). 두 버튼 줄은 버튼이 줄 폭을 고르게 나누는 가로 레이아웃이라 폭은 저절로 다시 나뉜다(세 버튼 — 영어 글이 들어가는지는 캡처로 본다). 남은 [캐릭터 폴더 열기] 줄은 통째로 고급(단계 표의 버튼 자식 항목을 지우고 줄 항목을 고급으로) — "고급" 소제목이 그 줄 앞에 선다(행 순서도 고르기 → 버튼 줄 → 확인 줄 → 상태 줄 → 고급 줄 둘로 바꿨다).
- **크기 카드**: 머리 '크기'(스펙), 행 이름은 '캐릭터 크기'(머리와 같은 낱말을 두 번 쓰지 않고 무엇의 크기인지 말한다). 값은 실제 배율의 백분율 — 슬라이더·Ctrl+휠 두 길 모두 같은 함수.
- **그래픽 탭 이름**: 화면 품질 카드의 행 이름 '전체 품질'(머리 '화면 품질'과 겹치지 않게), 계단 현상 카드의 첫 행 '방식'(머리가 기술 이름을 단다), SMAA 품질 '중간' → '보통'(다른 화면과 같은 말). 기술 이름인 선택지(FXAA·SMAA·TAA·MSAA, 2X·4X·8X, 버텍스릿·포워드·디퍼드, 1/2·1/4·1/8)와 고급 세부 행(품질·빠른 모드·알파값 유지·노이즈 확산·정적 블렌딩·동적 블렌딩·선명도)은 그대로 둔다 — 고급 화면은 금지어 검사 대상이 아니다(§5-1).
- **'수직 동기화(VSync)'**: 스펙이 정한 고급 칸 이름이 정적 게이트의 'VSync' 금지 규칙에 걸린다 — 문구를 바꾸지 않고 게이트 예외(근거와 함께, 한국어·영어 둘)로 둔다(게이트 머리 주석이 정한 '고급 전용' 예외 자리). 기본 보기 글 쏟기(Task 6)에는 나오지 않는다.
- **화면 품질 '보통'의 영어**: 번역 표의 '보통'은 소리·마이크(내 목소리 엄격도)·일반(말 거는 정도) 탭과 같은 키이고 씬 선택지에는 번역 문맥을 달 수 없어, 영어는 지금 그대로 "Normal"이다(용어 사전은 "Medium" — 영어 선택지는 Lowest·Low·Normal·High·Very high·Highest·Custom). 다른 탭의 영어를 이 단계에서 바꾸지 않으려고 고른 것 — 통일은 C9 번역 정리에서 정한다.
- **영어 이름(고급 칸)**: 게임 설정에서 익숙한 기술 이름을 함께 — Vertical sync (VSync)·Smooth jagged edges (anti-aliasing)·Anisotropic filtering·Texture resolution·Render path (dev). 이방성 필터링 칸은 쉬운 말을 붙인 "Sharpen angled surfaces (anisotropic filtering)"가 행 이름 칸(약 200px)에서 네 줄로 감겨 '세부' 머리와 아래 칸에 겹쳤다(2026-10-17 무거운 확인의 영어 고급 캡처) — 게임 설정에서 쓰는 이름 그대로 두 줄로 줄였다(한국어는 두 줄이라 그대로). 기본 칸은 쉬운 말 — Import character·Restore original·Expressions & motions(용어 사전)·Open character folder·Character image quality·3D character view·Light brightness·Vertical angle·Horizontal angle·Reset([처음으로] — [되돌리기]와 같은 영어)·Size·Character size·Speech bubble(Off·Notifications only·All)·Input box(Always·Near the character·Hidden (voice only))·Text size·Reactions·Follow the mouse·Random interval·Longest·Shortest·Interval·Thinking·Show the character on·Display quality·Overall quality·Frame rate·Method·Details.
- **캐릭터 카드 실패 알림**: 제목 = 하려던 일(버튼·칸 이름과 같은 말 — 캐릭터 가져오기·캐릭터 바꾸기·캐릭터 그림 품질·처음 상태로 되돌리기·캐릭터 지우기), 본문 = 쉬운 말 한두 문장(할 일이 있으면 그것까지), '▸ 자세히' = 이유 원문(파일 이름·경로 — 해요체로 고쳤다). 파일 종류가 틀린 가져오기는 이유가 곧 할 일이라 본문으로 쓰고 자세히를 두지 않는다. 상태 줄에는 본문을 남긴다(원문은 알림에만). 알림 판은 높이 제어형 세로 레이아웃으로 바꿔(붙박이 줄은 지금 높이로 고정) 펼친 자세히가 [확인] 줄을 밀어내게 했다 — 처음 계획대로 판에 맞춤만 달았더니 펼친 원문·[복사]가 [확인] 줄과 겹쳤다(2026-10-17 실빌드 캡처). [확인] 버튼 글은 보일 때마다 `Loc.T("확인")`(영어 "Confirm" — 씬의 알림에 프리팹 글 'Ok'가 남아 있었다; 외관 베이커 표의 '확인'은 그 뒤 캐릭터 UI 베이커가 알림을 다시 만들며 사라진 것으로 보인다 — 재실행 금지 베이커라 런타임에서 맞춘다). [삭제]는 위험색, [처음 상태로 되돌리기]는 씬의 평소 색(부를 때 기억한 색), 확인 버튼 [되돌리기]의 영어는 이미 있는 키의 "Reset".
- **상태 줄**: 글이 있을 때만 보인다(C2 계획이 미룬 '기본 보기 캐릭터 카드 아래 빈 줄 자리'). 진행률은 파일마다 글을 바꾸므로 보임이 바뀔 때만 `SetContext`(소제목 다시 맞추기를 파일마다 돌리지 않게).
- **파일 고르기 창 필터**: 번역하는 것은 첫 설명 "캐릭터 파일"뿐, 확장자 목록은 코드 상수(운영체제 창이 읽는 필터 문법 — 번역 표에 두면 개발 파일 이름 규칙에 걸린다; 스펙 §10-1이 그 창을 앱 화면 밖으로 둔 것과 같은 뜻).
- **캐릭터 탭 안내 줄**: 탭 맨 위 런타임 줄(카드가 아니다 — 스펙 '탭 맨 위'), 자비스 RowTemplate 복제(C3의 서버 연결 탭 줄과 같은 모양·같은 도우미). 다른 PC면 버튼 없이 두 문장 — 스펙 표의 "서버 PC({주소})의 관리 패널에서 바꿀 수 있어요." 앞에 첫 문장을 남겨 무엇을 거기서 바꾸는지 말한다. 줄 라벨은 두 줄까지 보인다 — C3 복제 도우미가 템플릿 라벨(가운데 앵커·높이 34px 고정)을 그대로 두어 두 문장이 첫 줄 끝에서 말줄임이 됐으므로(2026-10-17 실빌드 캡처) 도우미가 라벨을 줄 높이(44px)로 늘린다('직접 설정' 안내·서버 연결 탭의 줄도 같은 도우미라 함께 고쳐진다). 관리 패널 찾기는 누를 때만(스펙 §8-4), 버튼은 열기 표시 `Opening`만 본다(Task 0), 꺼져 있음 줄·[켜는 방법 보기 ↗]는 서버 연결 탭과 같은 말·같은 접기 규칙.
- **'직접 설정' 안내**: 두 줄 모두 화면 품질 카드 안 '전체 품질' 줄 바로 아래(스펙의 '고급 카드 위' — 고급 카드들 바로 앞이다). 고급 안내에 "(최대 프레임 빼고)"를 붙였다 — 최대 프레임은 '직접 설정'이 아니어도 바꿀 수 있다(`SetCustomInteractable` 밖). [보기]는 숨긴 값 알림의 [보기]와 같은 키·같은 동작(고급 켜기 — 바로 저장)에 첫 고급 카드로 스크롤, [직접 설정으로 바꾸기]는 드롭다운 값을 바꿔 사용자가 고른 것과 같은 길을 탄다(저장은 [확인], [취소]면 되돌아간다).
- **다이나믹 해상도 안내**: 그 줄이 C2에서 숨김(결정 3)이 되어 보일 일이 없는 안내 코드를 지웠다(합니다체 문구도 함께 번역 표에서 빠진다).
- **대화 기록 창 이름(§5-5)**: 비었거나(공백 무시) 기본 이름 그대로면 기본 이름의 번역, 그 밖은 그대로(사용자 데이터). 값·말풍선 대사·캐릭터 고르기 목록의 표시 이름은 그대로.
- **검사 인자 `-characteralert`**(새): 예시 실패(가져오기 — 이유 "moc3 파일이 없어요: sample.moc3")로 알림을 띄워 접힌 판·펼친 판의 사각형을 남긴다(저장하지 않는다). 접힌 판의 사각형을 남긴 뒤 1.5초 기다렸다 펼친다 — 바깥 촬영은 로그를 읽고 찍으므로 바로 펼치면 두 장 모두 펼친 판이 됐다(2026-10-17). 무인 확인은 [관리 패널 열기]·[보기]·[직접 설정으로 바꾸기]를 누르지 않는다(사용자 점검표 5·11 — 사용자 창·저장값을 건드리지 않게).
- **고치지 않은 생성·재실행 금지 파일**: 외관 베이커의 생성 표 `Editor/ControlSkinOriginals.cs`(손 편집 금지)는 [표정·모션 설정]의 옛 자리 키를 그대로 둔다 — 그 베이커를 다시 돌리면 옮긴 버튼의 스킨 되돌리기를 건너뛸 뿐 값은 같다. 재실행 금지 베이커 `CharacterUiBaker`의 SelfCheck 경로(옛 자리)도 그대로 둔다(돌리지 않는다).
- **새 `.meta` GUID 6개**(Task 0의 2개 포함)는 시작 상태와 실제 작업 트리의 `.meta`(라이브러리 폴더 빼고) GUID 1864개와 겹치지 않는 것을 골랐다(스크래치 `tools/guid_check.py`).

## 이 단계가 하지 않는 것(다음 단계·후속)

- **C3 검토 후속의 범위 밖**: 검토가 짚지 않은 `GetComponent<…>() ?? AddComponent<…>()` 자리(설정 탭 컨트롤러들의 `PageVisibilityRelay` — 개발자 도구·자비스·소리·마이크 탭, `JarvisTabController.Lists`, `SaveController`)는 그대로 둔다(그 탭의 단계 — C4b·C4d — 에서 함께 본다). 관리 패널 결과의 10초 만료는 두지 않았다(위 '정한 것'). 서버 쪽 감독자 코드는 고치지 않는다(대조만).
- **C4b**: 소리·마이크·자비스 탭(C3이 넘긴 말 감지 파일 받기 실패 '오류 발생' 포함).
- **C4c**: 서버 연결·일반·잠금 탭(행 이름 '서버 IP'·'접속 토큰'·[MyIP]·상태 줄 첫 글 "확인중.." 등 — C3 목록).
- **C4d**: 업데이트·도움말·정보·개발자 도구 탭.
- **C5(저장 방식)**: [서버 설정 적용] 숨김과 하단 줄 규칙(3D 보기 카드는 이미 [확인]·[취소]를 따른다).
- **C6**: 확인 창 넷(표정·모션 창의 만든 것 지우기 등), 알림 머리 칸의 오른쪽 여백(영어 실패 알림 제목 "Import character"가 ✕에 붙어 보인다 — 2026-10-17 캡처).
- **C7**: 도움말 요약본(`GUI/Guide/GuideViewer.Sections.cs`)의 '매핑 편집'과 탭 안내, 자비스 도구 결과의 옛 이름.
- **C8(표정·모션 설정 창)**: 창 안 문구 — `CharacterUiModel.ManifestSaveFailedMessage`·진단 꼬리("(텍스처·파라미터 배선 정보는 캐릭터 재로드 후 갱신됩니다)" — 합니다체, 기준치에 남는다)·창 안 '로딩' 등. 감정 이미지 카드가 저장 실패 때 부르는 `ManifestSaveFailedMessage`도 그때.
- **C9**: 금지어 0건 전체 게이트·번역 정리('보통'의 영어 통일 포함), '후' 캡처 검토.
- **덩어리 3(설명서)**: `docs/release-checklist.md`의 옛 그림 품질 이름("축소 4096" 등)과 설명서 그림·문구.
- 3D 보기 카드의 무인 캡처 — 기본 캐릭터가 2D라 확인용 빌드에서 보이지 않는다(구조는 베이커 SelfCheck·기동 자가 점검·EditMode 씬 검사가 보고, 모양은 사용자 점검표 6).
- 말풍선 대사(공통 §10)와 관리 패널(덩어리 1)은 고치지 않는다.

## 계획 검증 기록(2026-10-17 — 가벼운 검증과 무거운 확인)

- **시작 상태**: C3 구현 커밋 HEAD `121667a9`(C3 Task 7까지)의 `git archive`. 계획을 마칠 때 HEAD는 `f02c27f8`(관리 패널 웹·설명서·촬영 도구 커밋 여섯 — 클라이언트·`scripts/ui`·`scripts/i18n` 무변경)였고, 그 `git archive`에서도 '바꾸기 전' 152곳이 그대로 맞았다(`replay.py plan.md --base headnow --no-tests`); 명령까지 돌린 재생도 관리 패널 정적 테스트가 209 passed(하나 늘었다)인 것 말고 같다. 번역 표 `report` `OK`·`missing client` `[]`, 정적 게이트 `위반 206건 · 기준치 206건 · 예외 0건 · 새 위반 0 · 고쳐짐 0`, scripts pytest `272 passed, 3 skipped`, 관리 패널 정적 테스트 `208 passed`. 계획을 쓰는 동안 실제 작업 트리에서는 관리 패널 쪽 일이 진행 중이었다(이 계획은 작업 트리를 읽지 않고 커밋만 `git archive`로 읽었다).
- **C3 검토 자리 대조**: 검토가 짚은 자리(I1 — 시작 화면·서버 연결 탭의 `if (!ControlPanelFinder.Busy)`·`if (ControlPanelFinder.Busy || …)`와 찾기의 시한부 표시, M1 — 선행 결과를 그대로 쓰는 `TakeOrCheckServerHealth`, M2 — `Decide`의 `default: return ServerCause.LocalOff`와 조건 없는 `NotePanelFinding`, M3 — 켜는 중 화면의 `yield return CheckServerHealth`·`yield return ControlPanelFinder.Locate`, M4 — `OpenPanelFromIntro`의 결과 콜백, M5 — '꺼져 있음' 줄을 다른 PC일 때만 접는 줄, M6 — `HealthProbe`의 `readonly string Url`·`Error` 필드와 `Detail`의 `.Length`, M9 — 매번 `Debug.Log`, M10 — 잠겨 있으면 `yield break`, M11 — `?? AddComponent` 둘·넷, 주석 — `ServerWarmupWait` 머리)가 모두 `121667a9`에 검토 때의 줄 번호(몇 줄 차이) 그대로 있었다. L4의 카드 머리글은 관리 패널 `problem_card.js`의 "문제가 생겼습니다"이고 관리 패널 번역 표의 영어는 "Something went wrong"이다.
- **재생**(`replay.py`, 위 시작 상태에 Task 0부터 차례로): 편집 152곳·새 파일 12개(`.meta` 6 포함)·채움 6번·씬 베이크 흉내 1번 — 모든 '바꾸기 전'이 그 시점에 줄 단위로도 글 조각으로도 정확히 한 번 나왔고(앞뒤 빈 줄로 시작·끝나는 블록 없음) 역슬래시-u가 든 블록은 없다. 베이크 흉내(`tools/bake_sim.py`)는 글자만 바꾼다 — 씬 글 30곳·카드 머리 6·드롭다운 선택지 8행(지금 보이는 글 포함)을 표의 옛 글 → 새 글로; 3D 보기 카드 만들기·행·버튼 옮기기는 흉내 내지 않는다(글이 자리만 바뀌어 번역 키가 같다 — 새 카드 머리는 `// loc-key` 상수가 키를 낸다). 그래서 씬 구조와 씬 검사 둘은 무거운 확인(Task 3 Step 6~9)이 본다. Task 끝마다 `report` `OK`·정적 게이트 통과, 번역 표 Task 0 +8 −2 → 975개(0b — 0a·0c·0d는 `+0 −0`) → Task 1 +1 −0 → 976개 → +37 −20 → 993개 → +42 −36 → 999개 → +6 −19 → 986개 → +3 −1 → 988개(관리 패널 표는 늘 `+0 −0 → 1702개`), 채움 8·1·37·42·6·3개, 정적 게이트 기준치 206 + 예외 1(Task 0) → 206 → 189 → 185(+ 예외 3) → 172 → 171(고쳐진 35건이 각 Task의 Expected 목록과 같다), scripts pytest는 Task 0d부터 시작보다 2 많다(`274 passed, 3 skipped`), 관리 패널 정적 테스트는 시작과 끝이 같다. Task 0 끝: `ControlPanelFinder.Busy`를 보는 곳은 서버 연결 탭 배경 찾기뿐, 고친 두 파일에 `?? AddComponent` 없음; Task 4 끝 옛 글 찾기는 도움말 요약본 한 줄; Task 5 끝 옛 안내·값 글 없음, `Busy`는 그대로 한 곳, 새 두 파일까지 `?? AddComponent` 없음.
- **Task 0 순수 쪽의 손 검산**(EditMode 대신이 아니다 — 계획 글의 기대값을 맞춰 본 것): Task 0이 더하거나 바꾼 화면 문구(제목·본문·짧은 한 줄·상태 줄)와 0.0.0.0 원인 화면에 함께 보이는 글(버튼·맨 아래 안내)을 실빌드 글 쏟기의 금지어 검사(`scripts/ui/check_simple_view.py`)에 한국어 17줄·영어 11줄(채움과 번역 표의 영어, 화면 이름을 끼운 꼴)로 넣으면 위반 0건이다 — Task 0 끝 실빌드의 `--zero intro`(0.0.0.0 원인 화면)가 같은 것을 실제 화면에서 본다. 관리 패널 계약 대조 둘(Task 0d)은 지금 서버 원문에서 통과하고, 감독자 원문에서 칸 이름 하나(`error_hint`)나 램프 낱말 하나(`booting`)를 바꾼 사본에서는 그 테스트만 실패한다(드리프트를 잡는다 — 스크래치 `tools/drift_t0d.py`).
- **끝 상태 대조**(컴파일 대신이 아니다): 재생 끝 상태가 계획을 쓸 때의 무대 원본(새 파일·고친 파일 50개 — `.meta` 빼고)과 파일 단위로 같다(`tools/final_cmp.py`). 이 계획이 만들거나 고치거나 부르는 형식 56개의 '형식.멤버' 참조가 끝 상태에서 모두 선언을 찾는다(`tools/xref.py` — 느슨한 대조, 시작 상태에서도 0건). 같은 파일을 여러 Task가 고칠 때 앞 Task가 더한 줄이 뒤 Task의 글에 그대로 있다(`tools/carry_check.py` — Task 0과 C4a가 함께 고치는 `ServerCause.cs`·`ServerCauseTests.cs`·`PureUiTextDumpTests.cs`·`ServerStatusExtras.cs` 포함). 계획의 C# 블록·새 파일의 괄호 짝이 맞다(`tools/cs_balance.py`).
- **테스트 수**(파일에서 센 것): Task 0 — `TimedLeaseTests` 3(새), `ServerCauseTests` 42 → 47, `IntroFlowModelTests` 77 → 80(합계 +11); C4a — `ScaleMathTests` 8 → 10, `GraphicsRulesTests` 17 → 18, `SettingsViewRulesTests` 5 → 13, `ServerCauseTests` 47 → 48, `ChatSpeakerNameTests` 3(새), `CharacterUiModelTests` 26 → 30 → 31, `SettingsLayoutSpecTests` 19 → 25, `SettingLevelsTests` 29 → 30(합계 +27); 모두 +38. `PureUiTextDumpTests`·`EmotionImageSlotsTests`·`CharacterEmotionImageStoreTests`·`ControlPanelStateTests`·`ServerWarmupWaitTests`는 수가 그대로다(글·부름만 바뀐다).
- **씬 검사의 파이썬 옮김**(`tools/scene_strings.py` — 새 C# `AllSceneStrings`와 같은 읽기: TMP 본문·씬 드롭다운 선택지·프리팹 인스턴스 덮어쓰기 값, 여러 줄로 접힌 큰따옴표 글 잇기): 시작 씬에서 두 씬 검사가 빨강(새 글 없음·옛 글 있음), 베이크 흉내 뒤 초록(새 카드 머리는 흉내 밖이라 무거운 확인에서 보았다 — 실제 베이크 뒤 C# 씬 검사 88/88).
- **금지어 '전' 수**: C2 끝의 실빌드 글 쏟기(C3·Task 0은 두 탭을 바꾸지 않았다)를 `c4acheck.py`로 다시 세면 기본 보기 한국어 캐릭터 탭 1('매핑 편집')·그래픽 탭 7(화면 품질 영어 선택지), 영어 그래픽 탭 2(VeryLow·VeryHigh) — Task 6 Step 5의 0건과 Task 7의 표가 이것과 견준다.
- **글 폭 어림**(Galmuri11-Bold 글꼴 파일의 글자 너비 합 — TMP 자간 빼고): '비스듬한 면 선명하게(이방성 필터링)'는 18pt에서 약 307px로 행 이름 칸(약 200px)보다 길어 두 줄로 감긴다(드롭다운 행은 감기는 칸이다 — 무거운 확인의 캡처에서 두 줄로 감겨 아래 칸과 겹치지 않았다), 값 칸 59px에 "300fps"는 어림 62px(TMP 실측은 어림보다 좁다 — 캡처에서 값 칸 안에 들었다).
- **무거운 확인(2026-10-17 — 스크래치 사본, 실제 저장소는 Step 3의 첫 복사 때 읽기만 했다)**: 계획을 그 Step 바로 앞까지 적용한 트리(스크래치 `vreplay.py --stop-line` — 시작은 `git archive 121667a9`에 실제 클라이언트의 `Assets`·`Packages`·`ProjectSettings`(추적 밖 SDK·패키지 포함)를 얹은 것, 계획의 파이썬 명령도 그 트리에서 돈다)를 '실제 저장소' 자리에 두고 계획의 `c4aunity.ps1` 명령을 그대로 돌렸다(`$Repo`·`$Live`만 바꿔 끼움 — Unity 6000.3.5f2 배치, 한 번에 하나, CPU 제한). Task 0: 기준선 `B` = 3479(passed 3476 · failed 1 `OrtUnityEnvTest` · skipped 2, 첫 실행 3분), Step 5는 `272 passed, 3 skipped`·`OK`·206/206/0·관리 패널 208; 0a 빨강 `CS0246` → 초록 24/24·`report OK`; 0b 빨강 `CS0117`·`CS1501`(실제 오류 글로 Step 12를 고쳤다) → 초록 128/128; 0c 59/59·`client: +8 −2 → 975개`; Task 0 끝 EditMode 3490(`B+11`) · failed 1, 파이썬 `274 passed, 3 skipped` · 게이트 207/206/1 · 관리 패널 208, Win64 빌드 `Succeeded`(2분); 실빌드 다섯 모두 Expected대로 — `t0_L5b`(관리 패널 '준비됨' 찾음 → "/health를 한 번 더 본다" → `LocalReadyUnreachable (Refused, 이 컴퓨터, 관리 패널 Ready)`, 본문 주소·포트), `t0_L4`(본문 "관리 패널 홈의 '문제가 생겼습니다' 카드에서 …"), `t0_any`(`AddressInvalid (BadAddress, 이 컴퓨터, 관리 패널 NotFound)` — 0.0.0.0도 이 컴퓨터로 보고 관리 패널을 찾은 뒤 주소 형식 원인, 시작 화면 금지어 0), `t0_lock`(잠긴 채 "잠금을 풀면 연다: ServerAddress" · 설정 창 안 열림), `t0_tab`(shown 4 · "못 찾음" 로그 1줄 · 상태 줄 "연결 끊김 — 서버가 꺼져 있어요"); '전' 세트 셋 shown 6 · Exception 0, 금지어 한국어 캐릭터 탭 1 · 그래픽 탭 7, 영어 그래픽 탭 2(위 '전' 수와 같다), 고급 한국어 14(그래픽 13 · 캐릭터 1). Task 1~3: 빨강 셋 모두 컴파일 실패(Expected의 이름 그대로 — Task 3은 `ButtonMoves` 분해 줄의 `CS8130`·`CS8183`이 따라 나와 Step 2 글에 더했다), 초록 93/93 · 57/57, Task 3 베이크 전 88 중 86(씬 검사 둘만 실패); 실제 베이크는 로그 네 줄이 계획 글과 글자까지 같고 `Show-BakeChanges`가 씬 하나(435줄 더함 · 75줄 지움), 다시 구우면 `SelfCheck 통과` 줄만 나오고 씬이 같다(`Test-FileSame` True, 바뀐 파일 없음), 베이크 뒤 88/88; 실제로 구운 씬으로 Task 3의 번역 표·게이트를 다시 돌려도 `+42 −36 → 999개` · 채움 42 · 새 위반 2(VSync) · 고쳐짐 4 · 기준치 185 — 베이크 흉내와 같다. Task 4·5 컴파일 확인 92/92 · 56/56, 옛 글 찾기는 도움말 요약본 한 줄 · 없음. Task 6: EditMode 3517(`B+38`) · failed 1, 빌드 `Succeeded`, 실빌드 열 번 모두 기대한 shown 수 · Exception 0 · c4acheck 종료 코드 0 — **두 탭 기본 보기의 금지어 한국어·영어 0건**(끝 기준), 고급 5건(기술 이름 acronym 4 · vsync 1 — 검사 밖), c_adv "300fps"는 값 칸 안. **무거운 확인이 찾아 계획을 고친 것**: ① 캐릭터 탭 안내 줄의 다른 PC 두 문장과 그래픽 탭 '직접 설정' 안내가 한 줄에서 말줄임("… 서버 PC(192.0.2.1)의 관리…"·"…(최대…") — C3 복제 도우미가 템플릿 라벨(높이 34px 고정)을 그대로 둔 탓, 도우미가 라벨을 줄 높이로 늘린다(Task 4); ② 영어 고급 그래픽 탭의 "Sharpen angled surfaces (anisotropic filtering)"가 네 줄로 감겨 'Details' 머리와 아래 칸에 겹침 — 영어를 "Anisotropic filtering"로(Task 3 채움); ③ 실패 알림의 펼친 원문·[복사]가 [확인] 줄과 겹치고 판이 늘지 않음 — 판을 높이 제어형으로, [확인] 글이 프리팹 글 'Ok' — 보일 때마다 번역(Task 4); ④ 무인 촬영의 '접힌 판' 그림이 펼친 판 — 1.5초 뒤에 펼친다(Task 4); ⑤ 빨강 Step의 Expected 글(0b·Task 3). 고친 뒤 Task 4 컴파일 92/92, EditMode 3517, 빌드, 실빌드 열 번을 다시 돌려 모두 통과했고 캡처에서 네 곳(두 줄 안내 셋 · 영어 세부 칸 · 알림 접힘/펼침)이 고쳐진 것을 보았다. 남은 것: 영어 실패 알림 제목 "Import character"가 머리 칸 ✕에 붙어 보인다(알림 머리의 오른쪽 여백 — 확인 창 단계 C6, 사용자 점검표 14). 정리: 확인용 `settings.json`·`OpenMascotAI C4a Check` 레지스트리 키·LocalLow 폴더·가짜 서버 사본을 지웠다(사용자 앱의 키·폴더는 그대로), 정션 둘은 다음 단계용으로 남겼다.
- **도우미**: 계획 글의 도우미(`c4aunity.ps1`·`c4arun.py`·`c4acheck.py`·`c4afake.py`)는 C3에서 무거운 확인을 거친 도우미를 이름·포트·자리만 바꿔 옮겼고(`c4arun.py`는 Task 0 로그 줄 셋을 요약에 더했다) 위 무거운 확인에서 계획 글 그대로 돌았다.
- **다시 돌려 보는 도구**(검토용, 저장소 밖): 스크래치 `c4aplan/` — `start/`·`headc3/`(둘 다 `git archive` 121667a9 — `replay.py plan.md`·`replay.py plan.md --base headc3`)·`headnow/`(`git archive` f02c27f8 — `--base headnow`)·`stage/tN/`(Task별 고친 파일 원본 — Task 0은 `t0a`~`t0d`)·`new/`(새 파일 원본)·`fills/`·`rules/`(무대를 만든 바꿔 쓰기 규칙)·`tmpl/`(계획 조각)·`tasks.json`·`guids.txt`·`numbers.json`·`build.py`(→ `plan.md` — `tools/mkedits.py`가 무대 차이를 '바꾸기 전/바꾼 뒤' 묶음으로)·`replay.py`(→ `trial/`·`snap/tN/`·`replay.log`)·`tools/quick.py`(무대 빠른 확인 — Task별 번역 표 키·게이트 고쳐짐 목록)·`tools/rebase_stages.py`(C4a 무대를 Task 0 위로 3-way 합치기)·`tools/bake_sim.py`·`tools/scene_strings.py`·`tools/final_cmp.py`·`tools/xref.py`·`tools/carry_check.py`·`tools/guid_check.py`·`tools/cs_balance.py`·`tools/nunit_count.py`·`tools/c4a*.py`·`tools/c4aunity.ps1` — 무거운 확인용: `vbase/`(시작 + 실제 클라이언트 애셋)·`vreplay.py`(→ `vwork/`, `--stop-line`·`--real-bake`)·`vhelp.ps1`(계획의 도우미에 `$Repo`·`$Live` 바꿔 끼우기)·`vruns.ps1`(Task 6 실빌드 열 번)·`baked/`(실제로 구운 씬)·`tools/scene_row.py`(씬 줄 구성 보기)·`tools/drift_t0d.py`, 결과는 스크래치 `c4aout/before`·`c4aout/after`(그림·글 쏟기 — 커밋하지 않는다).
