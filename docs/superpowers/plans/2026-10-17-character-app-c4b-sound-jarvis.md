# 캐릭터 앱 사용자 중심 UI C4b — 탭별 기본 화면: 소리·마이크·자비스(분류 확정·문구·안내 줄·말 시작·끝 감지 파일 카드·자비스 구역 순서) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 캐릭터 앱(`OpenMascotAI_Client`) 덩어리 2의 네 번째 단계 두 번째 조각(스펙 §11의 4 — C4b): 설정 창 **소리·마이크·자비스 탭의 기본 화면**을 스펙 §3-3·§3-4대로 확정하고 문구를 고친다. 소리·마이크 탭 — 스피커 카드 칸 이름 '출력 장치' → '소리 나올 장치'와 안내 "캐릭터 목소리는 서버에서 켜요(관리 패널 '목소리·듣기')."(지금은 합니다체 장치 설명), 마이크 카드의 새 안내 줄 "말로 대화하려면 서버에서 음성 인식을 켜고(관리 패널 '목소리·듣기') 트레이 메뉴 '마이크'를 켜세요.", 카드 머리 '호출 명령어 설정' → '이름 부르면 대답'·칸 '호출 활성화' → '이름을 부를 때만 대답하기'(이름은 바로 아래 안내 줄이 보인다 — 그대로), '내 목소리만 듣기' 카드의 상태 줄(해요체 — 서버 모델이 없으면 관리 패널 화면 이름 '내 목소리 인식 모델'·'다운로드'로 할 일을 말한다, 옛 '라이브러리 탭'·'서버 관리 화면'), 등록·보정 결과(무슨 일인지 + 할 일 — 서버가 준 실패 코드는 상태 줄 아래 '▸ 자세히'에만), [등록 지우기](위험색 — 옛 '등록 삭제'·[삭제]), 엄격도 값(기본 보기 "보통", 고급 보기 "0.45 · 보통"), 마지막 판정(고급 — 카드 맨 아래 "고급" 소제목 밑 "마지막 판정 0.71 · 통과", 옛 '최근 판정: 유사도 …'), 녹음 실패 글 해요체, '말 시작·끝 감지 파일' 카드(머리 'VAD 안내' → '말 시작·끝 감지 파일', 파일이 없을 때만 "말 시작·끝 감지 파일이 없어요 — 음성 인식에 필요해요." + 사용 조건 동의 + [받기], 파일이 있으면 기본 보기에서 카드째 숨기고 고급 보기에는 "말 시작·끝 감지 파일: 있음" 한 줄 — 지금은 파일이 있어도 머리만 남은 빈 카드 'VAD 안내'가 늘 보인다), 받기 진행·실패 글 해요체(C3이 넘긴 기본 갈래 '오류 발생' 포함), 상태등 풍선의 말 감지·내 목소리 줄. 자비스 탭 — 기본 구역을 위로(모드·예시 → 한 번 더 묻기 → 예약·메모 목록) 고급 구역을 아래로(도구 허용·기록·사용자 별칭·한도·파일 색인·캐릭터 말투), 첫 설명 "말로 컴퓨터 일을 시켜요.", 켜기 줄 '자비스 모드 켜기'와 안내 "켜고 끄면 바로 저장돼요. 트레이·우클릭 메뉴에서도 켜고 끌 수 있어요."(옛 안내의 서버 컨텍스트 문장은 고급 '한도' 구역의 대화 길이 안내로 — 관리 패널 '대화 모델' 탭의 고급 설정 '성능·메모리'), 묻기 세부는 "고급" 소제목 밑 들여쓰기(옛 '├/└' 기호), 기록 '실행 기록을 개발자 도구에 남기기'·"'다시 묻지 않기'로 허용한 것"·빈 목록 "아직 없어요", 한도 '한 번에 할 수 있는 일 수'·'일 하나의 시간 한도', 파일 색인 들여쓰기와 안내 줄이기, 캐릭터 말투 머리 '캐릭터 말투'·칸 '컴퓨터 일 할 때도 캐릭터 말투(LoRA) 쓰기'와 안내 "보통은 켜 두세요. 컴퓨터 일을 배우지 않은 옛 말투 파일을 쓸 때만 끄세요."(**값 `jarvis.useLora`·기본값·동작은 그대로** — LoRA·도구 호출 설정은 사용자 결정이라 분류·이름·안내만 바꾼다), 안내 글 해요체. 끝 기준: 두 탭의 기본 화면(고급 끔) 글 쏟기에서 한국어·영어 금지어 0건(스펙 §11의 4) — 말 시작·끝 감지 파일이 없는 화면(새 검사 인자 `-vadmissing`)까지. 그 앞에 **Task 0**에서 C4a 코드 검토의 후속(승인 — 캐릭터를 하나도 불러오지 못했을 때 부팅 알림이 누르라는 [처음 상태로 되돌리기] 대신 빨간 [삭제]가 보이고 아무 일도 없던 것, 다섯 기능이 같은 하드코딩 경로로 자비스 탭의 줄 견본을 찾던 것 — C4b가 자비스 탭을 고치므로 먼저 한 곳으로 모으고 장면 테스트로 지킨다, 숨긴 값 알림 두 줄, 시작 화면 일련번호, 되돌리기 확인 글, 가져오기 실패 글, 탭을 닫으면 사라지던 [관리 패널 열기], C3 I1 지킴 테스트, 영어 "them" 등)을 커밋 셋으로 따로 고치고 확인한다.

**Architecture:** Task 0은 C4a 검토 후속 — 순수 `Characters/Ui/CharacterUiModel.IsRestoreCase`(캐릭터가 없거나 기본 캐릭터면 되돌리기)를 캐릭터 카드(`GUI/CharacterUi/CharacterCardController`)가 쓰고, 가져오기·되돌리기·지우기 실패 글은 이유별로(`CharacterLibrary`·`CharacterHost`의 이유 글에 이름), 런타임 줄 견본 자리는 순수 `Settings/RowTemplateSource`·찾기·복제·버튼 글·[관리 패널 열기]는 새 공용 도우미 `GUI/SettingsUi/RuntimeRows`(다섯 기능이 그것만 부른다 — EditMode `RowTemplateSceneTests`가 씬 파일에서 견본을 찾고, 원문 읽기 pytest `scripts/ui/test_client_panel_open_gate.py`가 C3 I1 고침을 지킨다), 시작 화면(`Intro/IntroFlowController`)은 원인 화면을 떠날 때도 일련번호를 늘린다. C4b의 판정·문구는 순수 어셈블리(EditMode): 새 `Settings/SoundMicText`(소리·마이크 탭 문구 표 — 상태 줄은 서버 답의 판정 `SpeakerCardButtons.Status`로 고르고, 등록·보정 결과는 본문과 '▸ 자세히' 원문을 함께 돌려주는 `SpeakerFlowNotice`, 관리 패널 화면 이름은 C3의 `Intro/Model/PanelScreens` 값을 인자로 받는다 — `OpenMascotAI.Settings` 어셈블리는 `OpenMascotAI.Intro`를 참조하지 않는다), `Settings/SpeakerThresholdModel.Display(t, showNumber)`, `Settings/SettingsViewRules.VoiceDetectionCardVisible`, 검사 인자 `Settings/UiDebugArgs.VadMissing`, `Layout/StatusLightLabels`의 두 줄. 씬·프리팹은 손으로 고치지 않는다 — 글자 표 `Settings/SettingsLayoutSpec`(씬 글자 8곳·카드 머리 2·받기 프리팹 글자 2)과 분류 표 `Settings/SettingLevels`(마이크 안내 줄 기본, '있음' 줄 고급 코드 줄)를 고치고, 베이커 코드는 그대로 둔 채 스크래치 사본에서 `SettingsLayoutBaker.Bake → SettingTabOrderBaker.Bake`로 구워 씬과 받기 프리팹(`Assets/Prefabs/DownLoad.prefab`) 둘만 옮긴다(옛 행·탭 베이커는 돌리지 않는다). 런타임(Assembly-CSharp): `GUI/SettingsUi/SoundTabController`(스피커 안내), `GUI/Bootstrap/UiRuntimeBootstrap.Voice`(마이크 안내 줄), 새 `GUI/SettingsUi/VadCardView`(말 시작·끝 감지 파일 카드의 보임 — `SettingController.OnTabVoice`의 두 줄을 옮겨 '고급 설정 보기'·받기 끝도 따른다), `GUI/SettingsUi/VoiceTabController*`(문구·'▸ 자세히'(C2 `DetailToggle`)·위험색·엄격도 보기·"고급" 소제목 — 새 `SettingsViewFilter.InsertCodeAdvancedHeader`), `AudioBridge/UtteranceSampler`·`MicrophoneRecord`·`Server/Downloads/AudioModelDownloader`(해요체·[받기]), `GUI/SettingsUi/JarvisTabController*`(구역 순서·문구·들여쓰기·"고급" 소제목·`TryGetComponent`). 실빌드 확인은 확인용 빌드(제품 이름 `OpenMascotAI C4b Check`)·스크래치 포트 47545·`-panelports 47990-47993`(사용자의 서버·관리 패널을 건드리지 않는다)·`-uitextdump`로 두 탭의 기본·고급 × 한국어·영어와 파일 없음 화면의 글을 모아 금지어를 센다. 스펙: `docs/superpowers/specs/2026-10-16-character-app-ui-design.md` §3-3·§3-4·§4·§5·§10·§11 C4·§14, 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §3·§5.

**Tech Stack:** Unity 6000.3.5f2(C# — 순수 asmdef `OpenMascotAI.Layout`·`OpenMascotAI.Settings` + Assembly-CSharp의 GUI·오디오·받기, IL2CPP Win64), NUnit EditMode, Python 3.13(conda `ProjectLucia` — `scripts/i18n` 번역 도구, `scripts/ui` 정적 게이트, 확인 도구 `c4brun.py`·`c4bcheck.py`), PIL(캡처).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. **C4a 계획(`docs/superpowers/plans/2026-10-16-character-app-c4a-character-graphics.md`)을 구현한 커밋(HEAD `0da7d8a5` — C4a Task 5의 커밋, Task 6·7은 코드를 바꾸지 않는다) 또는 그 뒤의 커밋에서 시작한다** — C4a 코드 검토가 남긴 후속은 이 계획의 Task 0이 고친다. 확인: `Test-Path OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GraphicsCustomNotes.cs, OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/ChatSpeakerName.cs`가 모두 `True`이고 `Test-Path OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/RuntimeRows.cs, OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs`가 모두 `False`(Task 0·이 계획을 아직 하지 않았다 — `True`면 누가 이미 한 것이니 멈추고 보고한다). 시작 전에 `git status --short`에 이 문서(아직 커밋하지 않았다면 `?? docs/superpowers/plans/2026-10-17-character-app-c4b-sound-jarvis.md`)와 추적하지 않는 `result.json`(있다면) 말고는 없어야 한다(다른 일의 미커밋 변경이 이 계획의 커밋에 섞이지 않게 — 관리 패널 쪽 일이 `OpenMascotAI_Server/`·`scripts/ui`를 고치는 중이면 그 커밋이 끝날 때까지 기다린다). 이 계획이 고치는 `scripts/` 파일은 `scripts/ui/client_copy_gate.json`(Task 2의 예외 둘과 도구 `--prune`)과 새 원문 읽기 테스트 `scripts/ui/test_client_panel_open_gate.py`(Task 0b)뿐이다 — 정적 게이트·번역 도구의 코드는 고치지 않는다.
- 이 계획의 모든 '바꾸기 전' 글은 C4a 구현 커밋 `0da7d8a5`의 `git archive`에 Task 0부터 차례로 적용하며 그 시점에 파일 안에서 줄 단위로도 글 조각으로도 정확히 한 번 나오는 것을 스크립트로 확인했다(아래 계획 검증 기록 — 무거운 확인도 그 트리에서 돌았다). **그 뒤 다른 일이 같은 파일을 고쳤으면 '바꾸기 전'이 맞지 않을 수 있다 — 실행 전에 각 Task의 '바꾸기 전'을 실제 글에서 한 번 더 확인하고, 맞지 않으면 짐작해 고치지 말고 그 자리의 실제 글을 보고 '바꾸기 전'만 실제 글로 맞춘다(바꾼 뒤의 뜻은 그대로) — 판단이 서지 않으면 멈추고 보고한다.** 같은 파일의 편집은 적힌 순서대로(위에서 아래로) 한다 — 뒤 편집의 '바꾸기 전'은 앞 편집이 끝난 글 기준이다. 새 파일은 처음부터 끝까지 블록 그대로 쓴다(고친 파일을 통째로 다시 쓰지 않는다).
- 표기: "편집 `경로`" = Edit 도구로 '바꾸기 전'을 '바꾼 뒤'로(여러 줄이면 묶음 전체가 한 번에 맞아야 한다), "새 파일 `경로`" = Write 도구로 그 내용 그대로, "채움 `이름`" = 저장소 밖(스크래치 폴더)에 그 이름으로 Write한 뒤 번역 도구 `fill client`에 넘긴다.
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY` — PowerShell `$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"`) — 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`. **번역 도구(`scripts/i18n/i18n_scan.py`)·정적 게이트(`scripts/ui/check_client_copy.py`)는 환경 변수 `PYTHONIOENCODING=utf-8`을 주고 돌린다**(이 PC의 cp949 콘솔에서 '−' 출력 때 멈춘다 — PowerShell `$env:PYTHONIOENCODING = "utf-8"`를 한 번 해 둔다). 관리 패널 테스트는 `OpenMascotAI_Server` 폴더에서 돈다(그 폴더의 `pytest.ini`).
- **번역 표(`OpenMascotAI_Client/Assets/Resources/Localization/en.json`)는 도구로만 바꾼다**(손 편집 금지). 글이 코드·씬에서 바뀌는 Task(0a·0b·0c·1~4)마다 `sync`를 한 번 돈다(남은 옛 항목을 지우고 새 키를 빈 영어로 넣는다) — 그다음 `fill client`로 영어를 채운다. 확인은 `$PY scripts/i18n/i18n_scan.py missing client`가 `[]`, `report`가 `OK`. 채움 파일은 `{"한국어 원문": "영어"}` 모양(Task 1만 문맥이 있는 항목 하나 — [지우기] — 때문에 `[{"ko", "ctx", "en"}]` 목록 모양), 한국어·기호를 글자 그대로(이스케이프 없이) 쓴다. 관리 패널 번역 표(`OpenMascotAI_Server/Ui/web/i18n/en.json`)는 이 계획이 바꾸지 않는다(`missing web`이 늘 `[]`).
- 파일은 Edit·Write 도구로 고친다. **셸 heredoc으로 코드를 쓰지 않는다**(이 환경의 셸은 역슬래시를 바꿔 쓴다). 이 환경의 Write/Edit는 역슬래시-u 이스케이프(`\` 뒤 `u`와 16진 넷)를 풀어 저장한 사고가 있었다 — 이 계획의 코드 블록에는 그 꼴이 없다. C#의 `\n`·`\"`·`\\`는 그대로 쓴다.
- 클라이언트 규칙(`OpenMascotAI_Client/CLAUDE.md`): 네임스페이스 = 폴더, 순수 로직은 asmdef에 두고 EditMode 테스트, MonoBehaviour·런타임 UI는 Assembly-CSharp(런타임 생성 — 안내 줄·'있음' 줄·"고급" 소제목은 씬에 굽지 않는다). 화면에 보이는 새 한국어는 `Loc.T`/`Loc.F`, 상수로 두는 문구는 선언 줄에 `// loc-key`, 화면에 안 보이는 한국어(로그·오브젝트 이름·비교용 옛 글)는 `Debug.Log*` 안이거나 `// loc-ignore`. `Assets/Tests`는 번역 검사 밖이다. **IL2CPP**: `Process.Start`(UseShellExecute)·새 P/Invoke·런타임 리플렉션을 쓰지 않는다(이 계획은 새 외부 호출이 없다 — 받기·녹음·서버 요청은 지금 코드 그대로).
- **새 `.cs`에는 `.meta`를 계획에 적힌 GUID로 함께 만든다**(Write 도구, 아래 블록 그대로 — 스크립트 `.meta`는 Unity 6 꼴 두 줄, 끝 줄바꿈 없음). Unity 검사는 스크래치 사본에서 돌리므로 Unity가 만든 `.meta`는 실제 저장소로 오지 않는다. 커밋의 `git add`에 `.meta`를 함께 넣는다.
- **씬(`Assets/Scenes/MainScene.unity`)과 받기 프리팹(`Assets/Prefabs/DownLoad.prefab`)은 베이커로만 바꾼다**(Task 2 한 번): 글자 표를 고친 뒤 스크래치 사본에서 `SettingsLayoutBaker.Bake` → `SettingTabOrderBaker.Bake`(그 베이커의 머리 주석이 정한 순서)를 돌리고, 바뀐 파일이 그 둘인지 해시로 본 뒤 그 둘만 실제 저장소로 옮기고, 한 번 더 구워 같은지(멱등) 본다. **옛 행·탭 베이커(`VoiceTabBaker`·`SoundTabBaker`·`JarvisTabBaker` 등 — 머리 주석에 '재실행 금지')는 돌리지 않는다.** 글자 표는 글(`m_text`)만 바꾸고 글자 크기는 건드리지 않는다(씬 `PrefabInstance`의 글자 크기 덮어쓰기가 프리팹을 이긴다 — 2026-08-31 교훈). **투명 창: 보이고 숨기는 것은 `SetActive`만**(알파 0 프레임 금지 — 안내 줄·'있음' 줄·카드·"고급" 소제목·'▸ 자세히' 모두 `SettingLevelTag.SetContext`/표지로). 말풍선 대사(`Live2D/ActionManager.cs`), 말풍선·입력창 머리 기준 배치, 대화 중 모션 쉬기는 손대지 않는다.
- **Unity는 실제 프로젝트가 아니라 스크래치 사본에서만 돌린다**(에디터가 실제 프로젝트를 열고 있어도 되게, 실제 `Library`를 건드리지 않게). Task 0이 사본(`%TEMP%\omac5` 정션)·빌드 폴더(`%TEMP%\omac5b` 정션)·도우미 스크립트를 만든다. 무거운 실행(Unity·빌드·실빌드)은 **한 번에 하나**, CPU를 제한한다 — **`ProcessorAffinity = 0xF`(논리 프로세서 4개)**, `PriorityClass = BelowNormal`, 모든 Unity 실행(테스트·베이크·빌드)에, Unity가 띄우는 컴파일러·IL2CPP 자식 프로세스까지(`Invoke-ScratchUnity`가 띄울 때 셸의 제한을 물려주게 한다). 이 PC는 무거운 부하에서 멈춘다 — 이 계획을 확인하던 2026-10-22에 IL2CPP 빌드 넷 가운데 둘에서 꺼졌다(`0xFFF`(12개) 09:23 버그체크 0x1E, `0xFF`(8개) 10:52), 부팅 직후 유휴 때도 한 번. Unity가 도는 동안 pytest·gradle·브라우저 확인도 겹쳐 돌리지 않는다(Task의 파이썬 명령은 Unity 명령이 끝난 뒤에). 다른 무거운 작업(다른 에이전트의 빌드·테스트·브라우저 확인)이 돌고 있으면 기다린다. Unity를 기다릴 때는 띄운 그 PID로만(`Invoke-ScratchUnity`가 `Unity PID …` 줄을 찍는다 — 이름으로 기다리지 않는다: 사용자의 Unity 에디터가 열려 있을 수 있다). **PC가 멈췄으면(무엇을 하던 중이든) 다시 켠 뒤**: ① 스크래치 사본을 통째로 지운다 — 정션을 거치지 말고 대상 폴더 `<스크래치>\c4bunity`를 지운다(도우미 `c4bunity.ps1`도 그 안이라 함께 지워진다); ② 스크래치 빌드 폴더 `<스크래치>\c4bbuild`를 비운다; ③ Task 0의 Step 1~3(폴더·정션 — 이미 있으면 그대로, 도우미, 첫 복사 — 이 계획 확인 때 약 3분)을 다시 한다; ④ 멈춘 그 Step을 처음부터 다시 한다(Step 첫 줄의 `Sync-Scratch`가 사본을 그때의 실제 저장소로 맞춘다 — 커밋한 앞 Task는 다시 하지 않는다). 실제 프로젝트·저장소는 건드리지 않는다. 까닭: 멈출 때 쓰던 파일은 크기만 남고 내용이 0이 될 수 있고(NTFS는 파일 내용을 저널링하지 않는다), Unity의 증분 빌드·캐시는 크기·시각이 같으면 그 파일을 다시 쓰지 않는다 — 2026-10-22에 빌드 폴더의 `boot.config`가 그렇게 비어 확인용 빌드가 플립 모델로 떠 주 모니터 전체를 검게 덮었고, 두 번째로 멈췄을 때는 사본의 `Library\Bee` 상태 파일·`Temp`·로그가 0으로 남았다.
- **사용자의 실제 서버·관리 패널·데이터는 건드리지 않는다.** 실빌드 확인은 확인용 빌드(제품 이름 `OpenMascotAI C4b Check` — PlayerPrefs·LocalLow를 사용자 앱과 따로 쓴다)의 `settings.json`에 스크래치 포트 47545를 쓰고(아무도 듣지 않는다 — 소리·마이크 탭의 상태 줄은 '서버 연결 필요'), 관리 패널은 검사 인자 `-panelports 47990-47993`로 아무도 듣지 않는 스크래치 포트만 보게 한다. 무인 확인은 아무것도 누르지 않는다 — [내 목소리 등록]·[보정]·[지우기](마이크 녹음·서버 요청), [받기](인터넷에서 내려받기), [파일 편집], 자비스 켜기, [관리 패널 열기]·[처음 상태로 되돌리기]는 사용자 실측 점검표로. Task 0 끝의 '캐릭터를 불러오지 못한 화면'은 확인용 빌드 폴더의 기본 캐릭터 사본(그 빌드가 앱에 든 원본에서 만든 것 — 사용자 앱의 캐릭터가 아니다)의 moc3 이름만 잠시 바꿔 만들고 끝에 그 사본을 지운다. 확인용 빌드에는 실제 저장소의 말 시작·끝 감지 파일(`Assets/StreamingAssets/Vad/silero_vad.onnx` — git 밖, 사본에 함께 복사된다)이 들어 있어 시작 화면이 그 파일을 내려받지 않는다 — 파일 없는 화면은 그 파일을 지우지 않고 `-vadmissing`으로 본다. 사용자의 캐릭터 앱이 켜져 있으면 확인용 빌드가 단일 인스턴스 가드로 끝나므로 멈추고 사용자에게 잠시 꺼 달라고 보고한다(대신 끄지 않는다).
- Expected의 EditMode 수는 Task 0에서 잰 기준선(`B` — C4a 구현 커밋 `0da7d8a5`, C4a 계획 검증 기록에서 3517)에 더한 값이다 — 이 계획이 더하는 EditMode 테스트는 23개(Task 0 +7 — 0a +5·0b +2, Task 1 +12, Task 2 +4, Task 3·4 0). 기존 실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`(서드파티)는 기준선에 들어 있다. `scripts/i18n`·`scripts/ui` 테스트 수는 Task 0 Step 5에서 잰 수(`P passed, S skipped` — C4a 끝 `274 passed, 3 skipped`)에 Task 0b부터 셋을 더한다(`P+3` — 건너뜀 `S`는 그대로). 정적 게이트 기준치 171 + 예외 3(C4a 끝) → 171(Task 0·1 — 그대로) → 162 + 예외 5(Task 2 — 받기 카드의 사용 조건 동의 줄 둘) → 142(Task 3) → 124(Task 4). 관리 패널 `tests/manager/test_web_ui_static.py`는 Task 0에서 잰 수 그대로(이 계획은 관리 패널을 고치지 않는다).
- 추적하지 않는 `result.json`(저장소 루트 — 있다면)과 다른 일의 파일은 건드리지 않는다. `git add`는 각 Task에 적은 파일만. 푸시하지 않는다.
- 커밋 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.
- **개인정보**: 이 계획과 커밋에는 실제 주소·장치 이름·이 PC의 사설 주소를 쓰지 않는다(예시 주소는 문서용 `192.0.2.x`). 캡처·글 쏟기·로그 파일은 스크래치에만 둔다 — 화면에 사용자의 다른 창·주소·장치 이름(스피커·마이크 드롭다운)이 찍힐 수 있어 커밋하지 않고 보고에도 옮기지 않는다.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `Characters/Ui/CharacterUiModel.cs` | [삭제] 자리가 되돌리기인지 `IsRestoreCase`(캐릭터 없음·기본 캐릭터), 되돌리기 확인 글, 가져오기 실패 본문을 이유별로·실패 본문의 할 일(Task 0a) |
| `Characters/CharacterLibrary.cs`·`Characters/CharacterHost.cs` | 견줄 이유 글에 이름(`AlreadyInLibraryMessage`·`LibraryParentMessage`·`CopyFailedMessage`·`BusyMessage`), 되돌리기·지우기·거절 이유 해요체(Task 0a) |
| `GUI/CharacterUi/CharacterCardController.cs` | [삭제] 자리·확인·실행이 `IsRestoreCase`를 쓴다, 설정 창을 열면 지난 실패 줄을 비운다(Task 0a) |
| `Settings/RowTemplateSource.cs` (새) | 런타임 줄 견본의 자리(자비스 탭 카드의 RowTemplate·ToggleTemplate — 순수 상수, Task 0b) |
| `GUI/SettingsUi/RuntimeRows.cs` (새) | 견본 찾기·줄 복제(라벨 늘리기)·버튼 글·[관리 패널 열기](GameManager에서 — Task 0b) |
| `GUI/SettingsUi/ServerStatusExtras.cs`·`HiddenValuesNotice.cs`·`CharacterServerHint.cs`·`GraphicsCustomNotes.cs`·`AdvancedViewSwitch.cs` | 견본·복제·버튼 글·열기를 `RuntimeRows`로(옮긴 `CloneRow`·`SetButtonLabel`을 지운다 — Task 0b) |
| `scripts/ui/test_client_panel_open_gate.py` (새) | C3 I1 지킴 — 열기 버튼은 `Opening`만, 배경 찾기는 `Busy`, `Open`의 모든 끝에서 놓기(원문 읽기, Task 0b) |
| `Intro/IntroFlowController.cs`·`Intro/Model/ServerCause.cs`·`GUI/SettingsUi/CharacterServerHint.cs`·`GUI/Bootstrap/UiRuntimeBootstrap.Handoff.cs` | 원인 화면을 떠날 때 일련번호, 캐릭터 탭 다른 PC 안내 한 키(영어 "them")와 버튼이 숨을 때 줄 너비를 다 쓰는 라벨, 넘겨받기 기다림 하나(Task 0c) |
| `Settings/SoundMicText.cs` (새) | 소리·마이크 탭 문구 표(순수 — Task 1): 스피커·마이크 안내, 내 목소리 상태 줄·흐름 결과(`SpeakerFlowNotice` — 본문 + '▸ 자세히' 원문)·판정 줄·안내, 등록 지우기 줄, 말 시작·끝 감지 파일 '있음' 줄 |
| `Settings/SpeakerThresholdModel.cs` | 엄격도 값 글 `Display(t, showNumber)` — 기본 보기 낱말, 고급 보기 숫자 · 낱말(Task 1) |
| `Settings/SettingsViewRules.cs` | 말 시작·끝 감지 파일 카드의 보임 `VoiceDetectionCardVisible`(Task 1) |
| `Settings/UiDebugArgs.cs` | 검사 인자 `-vadmissing`(Task 1) |
| `Layout/StatusLightLabels.cs` | 상태등 풍선의 말 감지·내 목소리 줄(Task 1) |
| `Settings/SettingsLayoutSpec.cs` | 소리·마이크 탭 글자 표 — 씬 글자 8곳(칸 이름 2·받기 줄 3·행 템플릿 자리 글 3 — 자비스 하나 포함)·카드 머리 2·받기 프리팹 글자 2(Task 2) |
| `Settings/SettingLevels.cs` | 마이크 안내 줄 `MicCard/MicHint` 기본, '있음' 줄 코드 Id `voice.vadPresent` 고급(Task 2) |
| `Assets/Scenes/MainScene.unity`·`Assets/Prefabs/DownLoad.prefab` | 베이커(`SettingsLayoutBaker` → `SettingTabOrderBaker`)가 굽는다(손 편집 없음, Task 2) |
| `GUI/SettingsUi/SoundTabController.cs` | 스피커 안내 글, `TryGetComponent`(Task 3) |
| `GUI/Bootstrap/UiRuntimeBootstrap.Voice.cs`·`UiRuntimeBootstrap.cs` | 마이크 안내 줄 `AddMicHint`, 말 시작·끝 감지 파일 카드 설치(Task 3) |
| `GUI/SettingsUi/VadCardView.cs` (새) | 말 시작·끝 감지 파일 카드의 보임 — 받기 줄·'있음' 줄·카드(Task 3) |
| `GUI/SettingsUi/SettingController.Tabs.cs` | 소리·마이크 탭을 열 때의 받기 줄 두 줄을 `VadCardView`로 옮김(Task 3) |
| `GUI/SettingsUi/SettingsViewFilter.cs` | 코드로 만든 카드의 "고급" 소제목 `InsertCodeAdvancedHeader`(Task 3) |
| `GUI/SettingsUi/VoiceTabController.cs`·`.Status.cs`·`.Flow.cs` | 내 목소리 카드 — 문구를 모델로, 상태 줄 '▸ 자세히', [등록 지우기] 위험색, 엄격도 보기, 마지막 판정 줄(고급 — 카드 맨 아래 소제목 밑), `TryGetComponent`(Task 3) |
| `AudioBridge/UtteranceSampler.cs`·`AudioBridge/MicrophoneRecord.cs` | 녹음 실패 글 해요체(Task 3) |
| `Server/Downloads/AudioModelDownloader.cs` | 받기 진행·실패 글 해요체, [받기]·[다시 받기](Task 3) |
| `GUI/SettingsUi/JarvisTabController.cs`·`.Lists.cs` | 구역 순서·첫 설명·문구 해요체·묻기 세부 "고급" 소제목과 들여쓰기·캐릭터 말투 구역, `TryGetComponent`(Task 4) |
| `Assets/Tests/EditMode/…` | 고친 `Characters/CharacterUiModelTests`·`CharacterLibraryTests`(Task 0a), 새 `Settings/RowTemplateSceneTests`(Task 0b), 새 `Settings/SoundMicTextTests`, 고친 `SpeakerThresholdModelTests`·`SettingsViewRulesTests`·`UiDebugArgsTests`·`Layout/StatusLightLabelsTests`·`UiText/PureUiTextDumpTests`(Task 1), `Settings/SettingsLayoutSpecTests`·`SettingLevelsTests`(Task 2) |
| `Assets/Resources/Localization/en.json` | 도구가 고친다(Task 0a·0c·1~4) |
| `scripts/ui/client_copy_gate.json` | 예외 2(Task 2 — 받기 카드 사용 조건 동의 줄의 보이지 않는 링크 주소), 기준치 171 → 162 → 142 → 124(`--prune`) |

(경로의 `Characters/…`·`Intro/…`·`Layout/…`·`Settings/…`·`Server/…`·`AudioBridge/…`·`GUI/…`는 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/…` 아래. 새 `.cs`마다 `.meta`가 함께 있다.)

---

### Task 0: 준비(스크래치 Unity 사본·도우미·기준선)와 C4a 검토 후속(커밋 셋 — 이 Task만 따로 커밋하고 확인할 수 있다), '전' 세트

C4a 코드 검토(91f28e6d~0da7d8a5, 승인 — `.superpowers/ui-audit/followups.md` '캐릭터 앱 C4a 품질 검토')가 남긴 것을 C4b의 다른 일보다 먼저 고친다. 0a(캐릭터 카드 — 캐릭터를 하나도 불러오지 못했을 때 부팅 알림이 누르라는 [처음 상태로 되돌리기] 대신 빨간 [삭제]가 보이고 눌러도 아무 일이 없던 것(중요 1), 되돌리기 확인 글이 감정 이미지가 사라지는 것을 빠뜨린 것(작은 3), 가져오기 실패 본문이 읽고 나서 거절한 경우에도 "읽지 못했어요"였고 그림 품질·되돌리기·지우기 전 바꾸기 실패에 할 일이 없던 것과 '▸ 자세히' 이유 글의 명사형(작은 4), 설정 창을 다시 열어도 지난 실패 줄이 남던 것(잔손질)) → 0b(런타임 줄 견본 — 다섯 기능이 같은 하드코딩 경로로 자비스 탭의 견본을 찾아 C4b가 자비스 탭을 고치면 함께 사라질 수 있던 것을 공용 도우미 하나와 견본 장면 테스트로(중요 2), 숨긴 값 알림만 라벨 늘리기를 빠뜨려 두 줄 글이 잘리던 것(작은 1), 탭을 닫으면 [관리 패널 열기] 클릭이 사라지고 열기 표시가 7초까지 남던 것(작은 5), C3 I1 고침을 지키는 테스트가 없던 것(작은 6)) → 0c(시작 화면이 원인 화면을 떠날 때 일련번호를 늘리지 않아 늦은 결과가 다음 화면에서 최상위를 내릴 수 있던 것(작은 2), 영어 캐릭터 탭 안내 둘째 문장이 "it"이던 것(작은 7), 넘겨받기 대기가 0.5초마다 기다림을 새로 만들던 것(잔손질)) 순으로 하나씩 커밋하고, 끝(Task 0 끝 확인)에 EditMode 전체·게이트·Win64 빌드·실빌드로 이 Task만 확인한다 — 여기서 멈춰 검토를 받아도 된다. 같은 빌드로 C4b가 바꾸기 전의 소리·마이크·자비스 탭 '전' 세트(글 쏟기·캡처)도 남긴다(Task 0은 두 탭의 글을 바꾸지 않는다 — Task 6에서 '후'와 나란히 본다). 검토 항목마다 C4a 구현 커밋(`0da7d8a5`)에서 그 자리가 그대로인지 먼저 보았다(계획 검증 기록).

Unity 검사는 실제 프로젝트가 아니라 스크래치 사본에서 돌린다(작업 환경). 사본은 한 번 만들고, 검사 때마다 실제 저장소의 `Assets`·`Packages`·`ProjectSettings`를 사본에 맞춘 뒤(`/MIR` — 바뀐 파일만 복사) Unity를 배치로 한 번 돌린다. 스크래치패드 경로가 길어 Unity·IL2CPP가 260자를 넘을 수 있으므로 `%TEMP%\omac5`(사본)·`%TEMP%\omac5b`(빌드) 정션으로 짧게 부른다. C4a의 사본(`omac4`)은 그 세션의 스크래치에 있어 쓰지 않는다 — 첫 복사가 실제 `Library`까지 가져오므로 다시 만드는 데 1분이 안 걸린다.

**Files:** Step 1~5는 저장소 변경 없음(스크래치만). 0a·0b·0c의 파일은 각 커밋 Step에 적었다.

- [ ] **Step 1: 스크래치 폴더와 정션**

`<스크래치>`는 이 세션의 스크래치패드 폴더다(시스템 안내의 Scratchpad directory). PowerShell:

```powershell
$S = "<스크래치>\c4bunity"; $SB = "<스크래치>\c4bbuild"
New-Item -ItemType Directory -Force $S, $SB | Out-Null
if (-not (Test-Path "$env:TEMP\omac5")) { cmd /c mklink /J "$env:TEMP\omac5" "$S" }
if (-not (Test-Path "$env:TEMP\omac5b")) { cmd /c mklink /J "$env:TEMP\omac5b" "$SB" }
Get-Item "$env:TEMP\omac5", "$env:TEMP\omac5b" | Select-Object FullName, LinkType, Target
```

Expected: 둘 다 `LinkType`이 `Junction`이고 `Target`이 `<스크래치>\c4bunity`·`<스크래치>\c4bbuild`. (이미 다른 곳을 가리키면 `cmd /c rmdir "%TEMP%\omac5"`로 정션만 지우고 다시 만든다.)

- [ ] **Step 2: 도우미 스크립트**

`<스크래치>\c4bunity\c4bunity.ps1`을 아래 내용으로 만든다(Write 도구 — 저장소 밖이라 커밋하지 않는다). C4a 도우미와 같은 꼴(사본 맞추기·Unity 한 번·결과 XML·컴파일 오류·베이크 로그·바뀐 파일 보기·베이크한 파일 하나 옮기기·멱등 보기)에 씬 경로 `$Scene`과 받기 프리팹 경로 `$Prefab`을 두었다. 제품 이름은 사본에서만 `OpenMascotAI C4b Check`.

```powershell
# c4bunity.ps1 — 캐릭터 앱 C4b 계획의 Unity 검사 도우미(스크래치 전용). 쓰는 법: . "<스크래치>\c4bunity\c4bunity.ps1"
# 실제 저장소의 클라이언트를 스크래치 사본에 맞추고(Sync-Scratch), Unity를 배치로 한 번 돌리며(Invoke-ScratchUnity — CPU 제한: 논리 프로세서 4개·낮은 우선순위,
# 자식 프로세스까지), 결과 XML을 읽는다(Read-TestRun).
# 씬 베이크(Task 2 — SettingsLayoutBaker.Bake → SettingTabOrderBaker.Bake)는 사본에서 돌리고, 바뀐 파일을 보고(Show-BakeChanges) 씬과 받기 프리팹만 실제 저장소로 옮긴다(Copy-BakedFile).
$Repo   = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$Live   = "$Repo\OpenMascotAI_Client"
# %TEMP%는 8.3 짧은 이름(사용자 이름이 길면 "…~1" 꼴)일 수 있다 — Unity에 짧은 이름 경로를 주면 에디터의 Resources.Load가 null을 돌려
# GraphicsPresetDesignTests 등 9개가 실패한다(2026-10-16 확인). 그래서 긴 이름으로 바꾼 정션 경로를 Unity에 준다.
$Tmp    = (Get-Item $env:TEMP).FullName
$Proj   = "$Tmp\omac5\OpenMascotAI_Client"     # 정션 경로(긴 이름) — Unity에는 늘 이 경로를 준다
$Unity  = "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe"
$Scene  = "Assets\Scenes\MainScene.unity"
$Prefab = "Assets\Prefabs\DownLoad.prefab"     # 받기 프리팹(말 시작·끝 감지 파일 카드) — Task 2의 베이크가 씬과 함께 고친다

function Sync-Scratch {
  foreach ($d in "Assets", "Packages", "ProjectSettings") {
    robocopy "$Live\$d" "$Proj\$d" /MIR /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy 실패($d): 종료 코드 $LASTEXITCODE" }
  }
  # ReleaseLayoutTests가 <프로젝트>\..\scripts\package-release.ps1을 읽는다 — 저장소와 같은 자리(사본 옆)에 둔다
  robocopy "$Repo\scripts" "$Tmp\omac5\scripts" package-release.ps1 /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
  if ($LASTEXITCODE -ge 8) { throw "robocopy 실패(scripts): 종료 코드 $LASTEXITCODE" }
  # 사본은 제품 이름을 따로 쓴다 — 같으면 사본의 Unity(EditMode의 TestResults.xml)와 확인용 빌드가 사용자 앱의 LocalLow 폴더(persistentDataPath)와
  # PlayerPrefs 레지스트리 키를 함께 쓴다. exe 이름·창 고르기·단일 인스턴스 뮤텍스는 제품 이름을 쓰지 않는다.
  $ps = "$Proj\ProjectSettings\ProjectSettings.asset"
  $t = [IO.File]::ReadAllText($ps)
  $u = $t -replace '(?m)^  productName: OpenMascotAI$', '  productName: OpenMascotAI C4b Check'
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
$f = "<스크래치>\c4bunity\c4bunity.ps1"
Set-Content -Path $f -Value (Get-Content -Raw -Encoding UTF8 $f) -Encoding UTF8 -NoNewline
. $f; Read-TestRun "$Proj\Logs\없음.xml"
```

Expected: `결과 XML 없음 — 컴파일 실패일 수 있다(로그의 error CS를 본다)`(글자가 깨지지 않는다).

확인 도구 둘도 지금 만든다(Write — 커밋하지 않는다, 이 Task 끝과 Task 5·6이 쓴다). `<스크래치>\c4brun.py` — 빌드 폴더 exe 옆에 확인용 `settings.json`(서버 주소 비움·포트 47545 — 아무도 듣지 않는 스크래치 포트, 자비스·파일 색인·업데이트 확인 끔, 칸 하나씩 `--set`)을 쓰고 인자를 주어 띄운 뒤 로그의 `shown rect=` 줄(`[DebugArgs]`·`[IntroDump]`)마다 그 사각형만 캡처하고(`--shots`), 기대한 줄 수를 보면 끈다. 로그에 있어야 할 글·없어야 할 글(`--log-has`·`--log-lacks`)도 본다. 화면을 누르거나 글을 치지 않는다(C4a의 `c4arun.py`와 같고, 요약에 옮기는 로그 줄만 이 단계 것이다):

```python
# c4brun.py — 캐릭터 앱 C4b 실빌드 확인·'전'·'후' 캡처(스크래치 전용, 커밋하지 않는다 — C4a의 c4arun.py와 같은 꼴, 지켜볼 로그 줄만 C4b 것).
# 스크래치 빌드 폴더의 exe 옆에 확인용 settings.json을 쓰고(서버 주소 비움·포트 47545(스크래치 포트 — 사용자의 서버 3545가 아니다)·자비스·업데이트 확인 끔,
# '고급 설정 보기' 저장값은 --advanced, 칸 하나씩 --set — 사용자 설정은 건드리지 않는다), 인자를 주어 띄운 뒤 로그의
# "[DebugArgs] … shown rect=x0,y0,x1,y1" 줄마다 그 사각형만 캡처한다(--shots — 창 밖 바탕화면은 찍지 않는다).
# 끝나는 조건: 기대한 "shown" 줄 수(--expect)를 다 보거나 --seconds가 지나면 프로세스를 끈다. 로그에 있어야 할 글(--log-has)·없어야 할 글(--log-lacks)을 보고,
# 마지막에 확인할 로그 줄을 요약한다(주소가 든 줄은 옮기지 않는다 — 요약은 표식 줄만).
# 투명 창 검사(늘 — 창 사각형 캡처로는 보이지 않는다): 띄우기 전과 메인 화면이 뜬 뒤(첫 "[DebugArgs] -settingstab … shown" 줄) 주 모니터 전체를 잡아
# 거의 검은 픽셀의 비율(1/8로 줄여 채널 최댓값 < 12)을 재고, BLACK_RISE 이상 오르면 실패한다 — 투명 창이 깨지면(예: 플립 모델 스왑체인) 앱이 주 모니터를
# 검게 덮는다(2026-10-22 — 빌드 중 PC가 멈춰 비어 버린 boot.config). 화면 그림은 저장하지 않는다(사용자의 다른 창이 비친다 — 비율만 쓴다).
# 사용: python c4brun.py <빌드 폴더> <출력 폴더> <이름> [--lang ko|en] [--advanced] [--set 경로=JSON값 …] [--expect N] [--seconds S] [--shots]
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
WATCH = ("[SettingsView]", "[SettingsLayout]", "[UiTextDump]", "[DebugArgs]", "[Intro] 원인 화면", "[VoiceTab]", "[SoundTab]", "[JarvisTab]",
         "[UiBootstrap] 마이크 카드", "[UiBootstrap] 화자 카드", "[UiBootstrap] 호출 활성화")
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

`<스크래치>\c4bcheck.py` — 글 쏟기 파일의 자리별 수·표지 없는 줄·있어야 할/없어야 할 글(글 통째로 같은 것)·자리, 자리별로 있어야 할 글(`--where-has 자리=글` — 그 자리의 글 가운데 하나가 품으면 된다), 금지어 위반 — 그리고 `--zero 자리`(그 자리의 금지어 위반이 0이어야 한다 — 이 단계가 끝낸 두 탭의 기본 보기):

```python
# c4bcheck.py — 캐릭터 앱 C4b 글 쏟기 파일 확인(스크래치 전용, 커밋하지 않는다 — C4a의 c4acheck.py와 같다).
# 글 쏟기(-uitextdump) 파일을 읽어 자리별 글 수, 단계 표지 없는 줄("unclassified"), 있어야 할 글·없어야 할 글, 있어야 할 자리·없어야 할 자리,
# 금지어 검사(scripts/ui/check_simple_view.py) 결과를 자리·규칙별로 센다. 실패(표지 없는 줄이 있거나, 있어야 할 글·자리가 없거나, 없어야 할 글·자리가
# 있거나, --zero 자리의 금지어 위반이 0이 아니면) 종료 코드 1. --where-has 자리=글 은 그 자리(예: settings/Menu)의 글 가운데 하나가 그 글을 품어야 한다
# (부분 일치). --zero 자리 … 는 그 자리(앞부분 일치 — 예: settings/Menu)의 금지어 위반이 0이어야 한다(이 단계가 끝낸 탭의 기본 보기 — 스펙 §11의 4).
# 사용: python c4bcheck.py <저장소 루트> <파일> [--present 글 …] [--absent 글 …] [--where 자리 …] [--no-where 자리 …] [--where-has 자리=글 …] [--zero 자리 …]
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

- [ ] **Step 3: 첫 복사(한 번만)**

실제 클라이언트 폴더를 통째로(빌드 산출물·임시 폴더 빼고, `Library` 포함 — 처음 가져오기를 줄인다) 사본으로 복사한다. 수 GB라 몇십 초 걸린다. 에디터가 실제 프로젝트를 열고 있으면 `Library`의 잠긴 파일 몇 개가 실패로 남을 수 있다(종료 코드 8 이상) — Unity가 다시 만드므로 괜찮다.

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
robocopy $Live $Proj /E /XD Temp Logs Builds Build obj .vs UserSettings /XF *.csproj *.sln *.log /NFL /NDL /NJH /NJS /NP /R:1 /W:1
Test-Path "$Proj\Assets\Scripts\OpenMascotAI\GUI\SettingsUi\GraphicsCustomNotes.cs", "$Proj\Assets\StreamingAssets\Vad\silero_vad.onnx"
```

Expected: `True`·`True`(둘째 — 말 시작·끝 감지 파일이 사본에도 있다: 확인용 빌드가 시작할 때 그 파일을 인터넷에서 내려받지 않는다. `False`면 실제 저장소에도 없는 것이니 멈추고 보고한다 — 빌드가 첫 실행에 그 파일을 받으러 나간다). robocopy의 종료 코드는 0~7이 성공이다(1 = 파일을 복사함 — 실행 도구가 "exit code 1"을 실패로 보여도 괜찮다).

- [ ] **Step 4: EditMode 기준선(스크래치 사본, 시작 커밋 그대로)**

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c4b_base.xml", "-logFile", "$Proj\Logs\c4b_base.log")
Read-TestRun "$Proj\Logs\c4b_base.xml"
Select-String -Path "$Proj\Logs\c4b_base.log" -Pattern "Saving results to"
```

Expected: `Saving results to` 두 줄 — 테스트 러너가 늘 남기는 사본(`…\LocalLow\MelissaIndustry\OpenMascotAI C4b Check\TestResults.xml` — 끝이 `\OpenMascotAI\TestResults.xml`이면 사본의 제품 이름이 바뀌지 않은 것이니 멈추고 `Sync-Scratch`를 본다)과 `-testResults`의 `c4b_base.xml`. `failed=1`이고 실패 줄은 `FAILED …OrtUnityEnvTest.GetOrtLibPathExists`(서드파티 기존) 하나. `total`을 이 계획의 기준선 `B`로 적어 둔다(C4a 구현 커밋 `0da7d8a5`에서 3517). 실패가 `GraphicsPresetDesignTests`·`FrameLimitMigrationRulesTests`(9개)나 `ReleaseLayoutTests.PackageScript_*`(3개)로 더 나오면 사본 환경 문제다 — 앞의 것은 Unity에 8.3 짧은 이름 경로를 준 것(`$Proj`가 `~1` 꼴인지 본다), 뒤의 것은 `Sync-Scratch`가 `scripts\package-release.ps1`을 사본 옆에 두지 않은 것. 첫 실행은 사본의 가져오기·컴파일 때문에 오래 걸린다(시간 초과 40분, 넘으면 `-TimeoutMin 90`으로 한 번 더).

- [ ] **Step 5: 스크립트 게이트·번역 표·관리 패널 테스트 기준선**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
```

Expected: 모두 통과 — 수를 `P passed, S skipped`로 적어 둔다(`0da7d8a5`에서 `274 passed, 3 skipped` — playwright가 없는 환경이라 건너뜀이 있다; 이 계획은 Task 0b에서 셋을 더한다); `report` `OK`; 정적 게이트 `위반 174건 · 기준치 171건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`(C4a Task 5의 기준치 — 관리 패널 쪽 일이 `scripts/ui/terms.json`을 바꿨으면 수가 다를 수 있다: 그때는 그 수를 출발점으로 적고, 아래 Task의 '고쳐짐' 항목이 같은지만 본다); 관리 패널 정적 테스트 모두 통과(`N passed` — 수를 적어 둔다, `0da7d8a5`에서 209 passed). 관리 패널 테스트가 실패하면 그쪽 일이 끝나지 않은 것이니 이 계획을 시작하지 않는다.

#### 0a — 캐릭터 카드: 캐릭터가 없으면 [처음 상태로 되돌리기], 되돌리기 확인 글, 가져오기·실패 글과 '▸ 자세히' 이유(C4a 검토 중요 1·작은 3·작은 4·잔손질)

캐릭터를 하나도 불러오지 못하면 부팅 알림(`CharacterUiModel.BootLoadFailedBody`)이 "설정 창 '캐릭터' 탭에서 [처음 상태로 되돌리기]를 눌러 주세요."라고 하는데, 카드는 '기본 캐릭터인가'만 보고 버튼을 골라 빨간 [삭제]가 보였고 `OnDeleteOrRestore`·`OnConfirmOk`가 캐릭터가 없으면 바로 돌아가 빠져나갈 길이 없었다(C4a 테스트 `…BootAlertNamesTheNewButton`이 알림 글만 보고 그 상태를 고정했다). 규칙을 순수 도우미 `CharacterUiModel.IsRestoreCase(hasCurrent, currentIsDefault)`(캐릭터가 없거나 기본 캐릭터면 되돌리기)로 두고 카드의 `Refresh`·`OnDeleteOrRestore`·`OnConfirmOk`가 그것을 쓴다 — 되돌리기는 앱에 든 원본으로 기본 캐릭터를 되돌린 뒤(`CharacterLibrary.RestoreDefault`) 기본 캐릭터를 불러온다. 되돌리기는 기본 캐릭터 폴더를 통째로 다시 만들어 감정 이미지까지 사라지므로 확인 글을 "…바꾼 표정·모션 설정과 감정 이미지가 사라져요."로(조정자가 정한 글 — 스펙 §5-2 표의 글을 바꾼다, 아래 '이 계획에서 정한 것'). 가져오기 실패 본문은 이유에 따라 — 이미 가져온 캐릭터(`CharacterLibrary.AlreadyInLibraryMessage`)·캐릭터 폴더를 품은 폴더(`LibraryParentMessage`)·다른 캐릭터를 불러오는 중(`CharacterHost.BusyMessage`)은 할 일을 말하고(그 이유는 '▸ 자세히'에 다시 쓰지 않는다), 캐릭터 폴더로 옮기지 못했으면(`CharacterLibrary.CopyFailedMessage` — 원문은 '▸ 자세히') 디스크 공간·쓰기 권한을, 나머지(파일 내용)는 지금처럼 "캐릭터 파일을 읽지 못했어요."; 그림 품질·되돌리기·지우기 전 바꾸기 실패 본문에 할 일을 붙인다. '▸ 자세히'에 가는 이유 글 가운데 앱이 만든 말(`CharacterHost`의 거절 이유·`CharacterLibrary`의 되돌리기·지우기 이유)은 해요체로, 끝의 원문(예외 글·경로)은 그대로(스펙 §5-1 — 원문은 '▸ 자세히'에만; C4a가 가져오기 이유를 해요체로 고친 것과 같은 규칙). 설정 창을 열면 지난 세션의 실패 줄을 비운다(실패는 그때 알림으로 보였다).

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs`, `…/Characters/CharacterLibrary.cs`, `…/Characters/CharacterHost.cs`, `…/GUI/CharacterUi/CharacterCardController.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs`, `…/Characters/CharacterLibraryTests.cs`

- [ ] **Step 6: 실패하는 테스트 작성**

되돌리기 경우의 규칙(캐릭터 없음·기본 캐릭터), 부팅 알림이 누르라는 버튼 = 캐릭터가 없을 때의 [삭제] 자리 글(C4a 테스트를 고친다), 새 확인 글, 가져오기 실패의 이유별 본문·자세히, 라이브러리가 그 이유 글을 그대로 돌려주는지:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs` — «Assert.AreEqual("기본 캐릭터를 처음 받은 상태로 되돌릴까요»:

바꾸기 전:
```csharp
            Assert.AreEqual("기본 캐릭터를 처음 받은 상태로 되돌릴까요? 바꾼 표정·모션 설정이 사라져요.", CharacterUiModel.ConfirmText(true, "루시아"));
```
바꾼 뒤:
```csharp
            Assert.AreEqual("기본 캐릭터를 처음 받은 상태로 되돌릴까요? 바꾼 표정·모션 설정과 감정 이미지가 사라져요.", CharacterUiModel.ConfirmText(true, "루시아"),
                "되돌리기는 기본 캐릭터 폴더를 통째로 다시 만든다 — 감정 이미지도 사라진다(C4a 검토 후속)");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs` — `ImportFailure_RejectedFilesSayWhatToDo_AndCopyFailureNamesDiskAndPermission` 근처:

바꾸기 전:
```csharp
            Assert.AreEqual("moc3 파일이 없어요: a.moc3", CharacterUiModel.FailureDetail(CharacterUiModel.CardFailure.Import, "moc3 파일이 없어요: a.moc3"));
        }
```
바꾼 뒤:
```csharp
            Assert.AreEqual("moc3 파일이 없어요: a.moc3", CharacterUiModel.FailureDetail(CharacterUiModel.CardFailure.Import, "moc3 파일이 없어요: a.moc3"));
        }

        [Test]
        public void ImportFailure_RejectedFilesSayWhatToDo_AndCopyFailureNamesDiskAndPermission()
        {
            // C4a 검토 후속 — 파일을 읽고 나서 거절한 경우(이미 가져온 캐릭터·캐릭터 폴더를 품은 폴더·다른 캐릭터를 불러오는 중)는 "읽지 못했어요"가 아니라 할 일을 말한다
            Assert.AreEqual("이미 가져온 캐릭터예요. 캐릭터 고르기 목록에서 골라 주세요.",
                CharacterUiModel.FailureBody(CharacterUiModel.CardFailure.Import, CharacterLibrary.AlreadyInLibraryMessage));
            Assert.AreEqual("", CharacterUiModel.FailureDetail(CharacterUiModel.CardFailure.Import, CharacterLibrary.AlreadyInLibraryMessage), "본문이 이유를 말하면 자세히는 없다");
            StringAssert.Contains("다른 곳에 두고", CharacterUiModel.FailureBody(CharacterUiModel.CardFailure.Import, CharacterLibrary.LibraryParentMessage));
            Assert.AreEqual("", CharacterUiModel.FailureDetail(CharacterUiModel.CardFailure.Import, CharacterLibrary.LibraryParentMessage));
            Assert.AreEqual("다른 캐릭터를 불러오는 중이에요. 끝난 뒤 다시 해 주세요.",
                CharacterUiModel.FailureBody(CharacterUiModel.CardFailure.Import, CharacterHost.BusyMessage));
            // 캐릭터 폴더로 옮기지 못했으면 디스크 공간·쓰기 권한을 말하고, 원문(예외 글)은 자세히로
            var copy = CharacterLibrary.CopyFailedMessage("디스크가 가득 찼다");
            Assert.IsTrue(CharacterLibrary.IsCopyFailedMessage(copy));
            Assert.IsFalse(CharacterLibrary.IsCopyFailedMessage("moc3 파일이 없어요: a.moc3"));
            Assert.IsFalse(CharacterLibrary.IsCopyFailedMessage(null));
            StringAssert.Contains("디스크 공간", CharacterUiModel.FailureBody(CharacterUiModel.CardFailure.Import, copy));
            Assert.AreEqual(copy, CharacterUiModel.FailureDetail(CharacterUiModel.CardFailure.Import, copy));
        }

        // [삭제] 자리: 캐릭터가 없거나 기본 캐릭터면 [처음 상태로 되돌리기] — 부팅 알림이 그 버튼을 누르라고 한다(C4a 검토 후속 — 전에는 캐릭터가 없으면 빨간 [삭제]가 보이고 아무 일도 없었다)
        [TestCase(false, false, true)]
        [TestCase(false, true, true)]
        [TestCase(true, true, true)]
        [TestCase(true, false, false)]
        public void RestoreCase_IsNoCharacterOrTheDefault(bool hasCurrent, bool currentIsDefault, bool restore)
        {
            Assert.AreEqual(restore, CharacterUiModel.IsRestoreCase(hasCurrent, currentIsDefault));
        }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs` — «StringAssert.Contains("[처음 상태로 되돌리기]", C»:

바꾸기 전:
```csharp
            StringAssert.Contains("[처음 상태로 되돌리기]", CharacterUiModel.BootLoadFailedBody);
```
바꾼 뒤:
```csharp
            // 부팅 알림이 누르라는 버튼 = 캐릭터를 하나도 불러오지 못했을 때 카드의 [삭제] 자리 글(C4a 검토 후속 — 전에는 그때 빨간 [삭제]가 보였다)
            var noCharacterButton = CharacterUiModel.DeleteButtonLabel(CharacterUiModel.IsRestoreCase(hasCurrent: false, currentIsDefault: false));
            Assert.AreEqual("처음 상태로 되돌리기", noCharacterButton);
            StringAssert.Contains("[" + noCharacterButton + "]", CharacterUiModel.BootLoadFailedBody);
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterLibraryTests.cs` — «Assert.IsFalse(r.Success);»:

바꾸기 전:
```csharp
            Assert.IsFalse(r.Success);
        }
```
바꾼 뒤:
```csharp
            Assert.IsFalse(r.Success);
            Assert.AreEqual(CharacterLibrary.AlreadyInLibraryMessage, r.Error, "캐릭터 카드가 이 이유로 할 일을 고른다(C4a 검토 후속)");
        }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterLibraryTests.cs` — «Assert.IsFalse(r.Success);»:

바꾸기 전:
```csharp
            Assert.IsFalse(r.Success);
            Assert.AreEqual(before, Directory.GetDirectories(_runtime).Length);
```
바꾼 뒤:
```csharp
            Assert.IsFalse(r.Success);
            Assert.AreEqual(CharacterLibrary.LibraryParentMessage, r.Error, "캐릭터 카드가 이 이유로 할 일을 고른다(C4a 검토 후속)");
            Assert.AreEqual(before, Directory.GetDirectories(_runtime).Length);
```

- [ ] **Step 7: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Characters.Tests.CharacterUiModelTests|OpenMascotAI.Characters.Tests.CharacterLibraryTests|OpenMascotAI.Characters.Tests.CharacterHostTests", "-testResults", "$Proj\Logs\c4b_t0a_red.xml", "-logFile", "$Proj\Logs\c4b_t0a_red.log")
Show-CompileErrors "$Proj\Logs\c4b_t0a_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0117`(`'CharacterUiModel'에는 'IsRestoreCase'에 대한 정의가 포함되어 있지 않습니다.` 꼴 — `'CharacterLibrary'`의 `'AlreadyInLibraryMessage'`·`'LibraryParentMessage'`·`'CopyFailedMessage'`·`'IsCopyFailedMessage'`, `'CharacterHost'`의 `'BusyMessage'`). 첫 오류 묶음에서 멈추면 일부 이름만 나온다 — 위 이름 가운데 하나 이상이 나오고 다른 까닭의 오류가 없으면 된다.

- [ ] **Step 8: 구현**

규칙과 문구(순수):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs` — «// 진단 텍스트 조립, 모션 체크리스트 후보/내장 키/프리셋 일괄 선택»:

바꾸기 전:
```csharp
// 진단 텍스트 조립, 모션 체크리스트 후보/내장 키/프리셋 일괄 선택, 캐릭터 카드 문구(삭제·되돌리기 확인·실패 알림 — 캐릭터 앱 C4a). Unity 위젯을 모르므로 EditMode 테스트가 덮는다.
```
바꾼 뒤:
```csharp
// 진단 텍스트 조립, 모션 체크리스트 후보/내장 키/프리셋 일괄 선택, 캐릭터 카드 문구(삭제·되돌리기 확인·실패 알림 — 캐릭터 앱 C4a)와 [삭제] 자리가 되돌리기인지
// (캐릭터가 없거나 기본 캐릭터 — C4a 검토 후속). Unity 위젯을 모르므로 EditMode 테스트가 덮는다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs` — `DeleteButtonLabel` 근처:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
        /// <summary>
        /// [삭제] 자리 버튼이 '처음 상태로 되돌리기'인가 — 지금 캐릭터가 기본 캐릭터이거나 캐릭터를 하나도 불러오지 못했을 때(부팅 알림 BootLoadFailedBody가 이 버튼을
        /// 누르라고 한다 — C4a 검토 후속: 전에는 캐릭터가 없으면 빨간 [삭제]가 보이고 눌러도 아무 일이 없어 빠져나갈 길이 없었다). 불러온 다른 캐릭터면 지우기.
        /// </summary>
        public static bool IsRestoreCase(bool hasCurrent, bool currentIsDefault) => !hasCurrent || currentIsDefault;

        /// <summary>[삭제] 자리 버튼 글 — 되돌리기 경우(IsRestoreCase)면 지우지 않고 처음 받은 상태로 되돌린다.</summary>
        public static string DeleteButtonLabel(bool isDefault) => isDefault ? Loc.T("처음 상태로 되돌리기") : Loc.T("삭제");

        /// <summary>
        /// [삭제]·[처음 상태로 되돌리기]를 누르면 카드 안에 펼쳐지는 확인 줄의 글 — 무엇이 사라지는지 + 되돌릴 수 있는지(공통 §5-4). 되돌리기는 기본 캐릭터 폴더를 통째로
        /// 다시 만들어(CharacterLibrary.RestoreDefault) 감정 이미지까지 사라진다(C4a 검토 후속 — 스펙 §5-2의 "바꾼 표정·모션 설정이 사라져요."에 감정 이미지를 더했다).
        /// </summary>
        public static string ConfirmText(bool isDefault, string displayName)
            => isDefault
                ? Loc.T("기본 캐릭터를 처음 받은 상태로 되돌릴까요? 바꾼 표정·모션 설정과 감정 이미지가 사라져요.")
                : Loc.F("'{0}' 캐릭터를 지울까요? 캐릭터 폴더가 통째로 지워지고 되돌릴 수 없어요.", displayName ?? "");

        /// <summary>확인 줄의 실행 버튼 글 — 동사, 짧게(확인 줄 버튼은 베이크 때 정한 좁은 폭이다).</summary>
        public static string ConfirmOkLabel(bool isDefault) => isDefault ? Loc.T("되돌리기") : Loc.T("삭제");

        /// <summary>
        /// 부팅 때 캐릭터를 하나도 불러오지 못했을 때의 알림 본문(GUI/Bootstrap — 제목 "캐릭터") — 고치는 버튼 이름을 화면 그대로 쓴다. 캐릭터가 없으면 카드의 [삭제] 자리가
        /// 바로 그 버튼이고 누르면 기본 캐릭터를 되돌린 뒤 불러온다(IsRestoreCase — C4a 검토 후속).
        /// </summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs` — `FailureBody` 근처:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
        /// 실패 알림 본문 — 무슨 일인지 + 할 일(한두 문장). 가져오기는 이유에 따라 고른다(ImportBody — C4a 검토 후속: 전에는 파일을 읽고 나서 거절한 경우에도
        /// "캐릭터 파일을 읽지 못했어요."였다). 그림 품질·되돌리기·지우기 전 바꾸기 실패에도 할 일을 붙였다.
        /// </summary>
        public static string FailureBody(CardFailure f, string reason)
        {
            switch (f)
            {
                case CardFailure.Import: return ImportBody(reason);
                case CardFailure.Switch: return Loc.T("그 캐릭터를 불러오지 못했어요. 다른 캐릭터를 골라 보세요.");
                case CardFailure.Reload: return Loc.T("바꾼 그림 품질로 다시 불러오지 못했어요. 그림 품질을 '원본'으로 되돌려 보세요.");
                case CardFailure.Restore: return Loc.T("기본 캐릭터를 처음 상태로 되돌리지 못했어요. 캐릭터 폴더를 쓰는 프로그램을 닫고 다시 해 주세요.");
                case CardFailure.DeleteSwitch: return Loc.T("기본 캐릭터로 바꾸지 못해 캐릭터를 지우지 않았어요. 앱을 다시 시작한 뒤 다시 해 주세요.");
                default: return Loc.T("캐릭터 폴더를 지우지 못했어요. 다른 프로그램이 그 폴더를 쓰고 있지 않은지 확인해 주세요.");
            }
        }

        /// <summary>
        /// 가져오기 실패 본문 — 이유가 곧 할 일인 넷(파일 종류 — 그 이유 그대로, 이미 가져온 캐릭터, 캐릭터 폴더를 품은 폴더, 다른 캐릭터를 불러오는 중)은 그에 맞는 말로,
        /// 캐릭터 폴더로 옮기지 못했으면 디스크 공간·쓰기 권한을, 나머지(파일 내용 — moc3·그림 파일·VRM이 없거나 읽지 못함)는 "캐릭터 파일을 읽지 못했어요."(C4a 검토 후속).
        /// </summary>
        static string ImportBody(string reason)
        {
            if (reason == CharacterLibrary.WrongFileTypeMessage) return reason;
            if (reason == CharacterLibrary.AlreadyInLibraryMessage) return Loc.T("이미 가져온 캐릭터예요. 캐릭터 고르기 목록에서 골라 주세요.");
            if (reason == CharacterLibrary.LibraryParentMessage)
                return Loc.T("캐릭터 폴더를 품은 폴더에서는 가져올 수 없어요. 캐릭터 파일이 든 폴더를 다른 곳에 두고 다시 가져와 주세요.");
            if (reason == CharacterHost.BusyMessage) return Loc.T("다른 캐릭터를 불러오는 중이에요. 끝난 뒤 다시 해 주세요.");
            if (CharacterLibrary.IsCopyFailedMessage(reason))
                return Loc.T("캐릭터 파일을 캐릭터 폴더로 옮기지 못했어요. 디스크 공간과 폴더 쓰기 권한을 확인해 주세요.");
            return Loc.T("캐릭터 파일을 읽지 못했어요.");
        }

        /// <summary>가져오기 이유를 본문이 그대로·바꿔 말했는가(ImportBody의 앞 넷) — 그때는 '▸ 자세히'에 다시 쓰지 않는다.</summary>
        static bool ImportReasonIsTheBody(string reason)
            => reason == CharacterLibrary.WrongFileTypeMessage || reason == CharacterLibrary.AlreadyInLibraryMessage
               || reason == CharacterLibrary.LibraryParentMessage || reason == CharacterHost.BusyMessage;

        /// <summary>실패 알림의 '▸ 자세히' 글 — 이유 원문(파일·경로 포함). 본문이 말한 가져오기 이유(ImportReasonIsTheBody)와 이유가 없으면 "".</summary>
        public static string FailureDetail(CardFailure f, string reason)
        {
            if (string.IsNullOrEmpty(reason)) return "";
            return f == CardFailure.Import && ImportReasonIsTheBody(reason) ? "" : reason;
```

라이브러리의 이유 글 — 견줄 이유 셋에 이름을 붙이고, 되돌리기·지우기 이유를 해요체로:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLibrary.cs` — «if (!Directory.Exists(src)) { error = Lo»:

바꾸기 전:
```csharp
            if (!Directory.Exists(src)) { error = Loc.F("동봉 원본 없음: {0}", src); return false; }
            var dst = DirOf(CharacterPaths.DefaultId);
            try { if (Directory.Exists(dst)) Directory.Delete(dst, true); }
            catch (Exception e) { error = Loc.F("기본 캐릭터 폴더 삭제 실패: {0}", e.Message); return false; }
```
바꾼 뒤:
```csharp
            if (!Directory.Exists(src)) { error = Loc.F("앱에 든 기본 캐릭터 원본이 없어요: {0}", src); return false; }
            var dst = DirOf(CharacterPaths.DefaultId);
            try { if (Directory.Exists(dst)) Directory.Delete(dst, true); }
            catch (Exception e) { error = Loc.F("기본 캐릭터 폴더를 지우지 못했어요: {0}", e.Message); return false; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLibrary.cs` — «if (!Directory.Exists(src)) { error = Lo»:

바꾸기 전:
```csharp
            if (!Directory.Exists(src)) { error = Loc.F("동봉 원본 없음: {0}", src); return false; }
            try { CopyDirectory(src, dst); return true; }
            catch (Exception e) { error = Loc.F("기본 캐릭터 복사 실패: {0}", e.Message); return false; }
```
바꾼 뒤:
```csharp
            if (!Directory.Exists(src)) { error = Loc.F("앱에 든 기본 캐릭터 원본이 없어요: {0}", src); return false; }
            try { CopyDirectory(src, dst); return true; }
            catch (Exception e) { error = Loc.F("기본 캐릭터를 복사하지 못했어요: {0}", e.Message); return false; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLibrary.cs` — `WrongFileTypeMessage` 근처:

바꾸기 전:
```csharp
        public static string WrongFileTypeMessage => Loc.T("Live2D 캐릭터 파일(model3)이나 VRM 파일을 골라 주세요.");

        /// <summary>검증 → 복사 → 마무리를 그대로 이어 붙인 동기 가져오기(동작은 분할 전과 동일).</summary>
        public ImportResult Import(string model3Path)
```
바꾼 뒤:
```csharp
        public static string WrongFileTypeMessage => Loc.T("Live2D 캐릭터 파일(model3)이나 VRM 파일을 골라 주세요.");

        /// <summary>고른 캐릭터가 이미 캐릭터 폴더 안에 있을 때의 이유(이미 가져온 캐릭터) — 카드가 본문에서 목록에서 고르라고 한다(CharacterUiModel.FailureBody, C4a 검토 후속).</summary>
        public static string AlreadyInLibraryMessage => Loc.T("이미 캐릭터 폴더 안에 있는 캐릭터예요.");

        /// <summary>고른 파일의 폴더가 캐릭터 폴더를 품을 때의 이유(그 폴더를 가져오면 캐릭터 폴더를 자기 안에 복사하는 셈이다) — 카드가 본문에서 할 일을 말한다.</summary>
        public static string LibraryParentMessage => Loc.T("캐릭터 폴더의 상위 폴더는 가져올 수 없어요.");

        /// <summary>
        /// 파일을 캐릭터 폴더로 옮기거나 가져온 캐릭터를 준비하다 실패한 이유 — 끝에 원문(예외 글)을 붙인다. 카드는 본문에서 디스크 공간·쓰기 권한을 말하고 이 글은
        /// '▸ 자세히'로 보낸다(C4a 검토 후속).
        /// </summary>
        public static string CopyFailedMessage(string detail) => Loc.F(CopyFailedFormat, detail ?? "");

        /// <summary>CopyFailedMessage로 만든 이유인가 — 원문 앞의 고정 글로 견준다(번역문도 {0}이 맨 끝이라 같은 방법이 된다).</summary>
        public static bool IsCopyFailedMessage(string reason)
            => !string.IsNullOrEmpty(reason) && reason.StartsWith(Loc.F(CopyFailedFormat, ""), StringComparison.Ordinal);

        /// <summary>옮기기 실패 이유의 틀 — {0}(원문)은 맨 끝이어야 한다(IsCopyFailedMessage가 앞 글자로 견준다).</summary>
        const string CopyFailedFormat = "캐릭터 폴더로 옮기지 못했어요: {0}";   // loc-key

        /// <summary>검증 → 복사 → 마무리를 그대로 이어 붙인 동기 가져오기(동작은 분할 전과 동일).</summary>
        public ImportResult Import(string model3Path)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLibrary.cs` — «{»:

바꾸기 전:
```csharp
            {
                DeleteQuietly(plan.DestinationDir);
                return ImportResult.Fail(Loc.F("가져오기 실패: {0}", e.Message));
            }
            return FinishImport(plan);
```
바꾼 뒤:
```csharp
            {
                DeleteQuietly(plan.DestinationDir);
                return ImportResult.Fail(CopyFailedMessage(e.Message));
            }
            return FinishImport(plan);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLibrary.cs` — «if (CharacterPaths.IsInside(RuntimeRoot,»:

바꾸기 전:
```csharp
            if (CharacterPaths.IsInside(RuntimeRoot, srcDir)) { error = Loc.T("이미 캐릭터 폴더 안에 있는 캐릭터예요."); return false; }
            // srcDir이 RuntimeRoot의 상위(조상) 폴더인 경우도 막는다 — 이 방향을 허용하면 RuntimeRoot 자신을
            // 자기 안에 복사하려는 셈이 된다. 위 검사와 상호 배타적으로 반대 방향을 막는다.
            if (CharacterPaths.IsInside(srcDir, RuntimeRoot)) { error = Loc.T("캐릭터 폴더의 상위 폴더는 가져올 수 없어요."); return false; }
```
바꾼 뒤:
```csharp
            if (CharacterPaths.IsInside(RuntimeRoot, srcDir)) { error = AlreadyInLibraryMessage; return false; }
            // srcDir이 RuntimeRoot의 상위(조상) 폴더인 경우도 막는다 — 이 방향을 허용하면 RuntimeRoot 자신을
            // 자기 안에 복사하려는 셈이 된다. 위 검사와 상호 배타적으로 반대 방향을 막는다.
            if (CharacterPaths.IsInside(srcDir, RuntimeRoot)) { error = LibraryParentMessage; return false; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLibrary.cs` — «if (CharacterPaths.IsInside(RuntimeRoot,»:

바꾸기 전:
```csharp
            if (CharacterPaths.IsInside(RuntimeRoot, srcDir)) { error = Loc.T("이미 캐릭터 폴더 안에 있는 캐릭터예요."); return false; }
```
바꾼 뒤:
```csharp
            if (CharacterPaths.IsInside(RuntimeRoot, srcDir)) { error = AlreadyInLibraryMessage; return false; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLibrary.cs` — «return ImportResult.Fail(Loc.F("가져오기 실패:»:

바꾸기 전:
```csharp
                return ImportResult.Fail(Loc.F("가져오기 실패: {0}", e.Message));
```
바꾼 뒤:
```csharp
                return ImportResult.Fail(CopyFailedMessage(e.Message));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLibrary.cs` — «{ error = Loc.F("잘못된 캐릭터 ID: {0}", id); »:

바꾸기 전:
```csharp
            { error = Loc.F("잘못된 캐릭터 ID: {0}", id); return false; }
            if (!Directory.Exists(dir)) { error = Loc.F("폴더 없음: {0}", dir); return false; }
            try { Directory.Delete(dir, true); return true; }
            catch (Exception e) { error = Loc.F("삭제 실패: {0}", e.Message); return false; }
```
바꾼 뒤:
```csharp
            { error = Loc.F("지울 수 없는 캐릭터 폴더 이름이에요: {0}", id); return false; }
            if (!Directory.Exists(dir)) { error = Loc.F("캐릭터 폴더가 없어요: {0}", dir); return false; }
            try { Directory.Delete(dir, true); return true; }
            catch (Exception e) { error = Loc.F("캐릭터 폴더를 지우지 못했어요: {0}", e.Message); return false; }
```

교체·가져오기 거절 이유(해요체, '다른 캐릭터를 불러오는 중'에 이름):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterHost.cs` — `IsLoading` 근처:

바꾸기 전:
```csharp
        /// <summary>교체·가져오기 진행 중 — true면 SwitchTo/SwitchToSync/ImportAsync가 "이미 로드 중"으로 거절한다.</summary>
        public bool IsLoading { get; private set; }
```
바꾼 뒤:
```csharp
        /// <summary>교체·가져오기 진행 중 — true면 SwitchTo/SwitchToSync/ImportAsync가 BusyMessage로 거절한다.</summary>
        public bool IsLoading { get; private set; }

        /// <summary>
        /// 교체·가져오기를 거절한 이유(이미 다른 캐릭터를 불러오는 중 — IsLoading). 캐릭터 카드는 가져오기가 이 이유로 실패하면 본문에서 끝난 뒤 다시 하라고 한다
        /// (Characters/Ui/CharacterUiModel.FailureBody — C4a 검토 후속: 이유 글을 해요체로 바꾸고 견줄 수 있게 이름을 붙였다).
        /// </summary>
        public static string BusyMessage => Loc.T("다른 캐릭터를 불러오는 중이에요");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterHost.cs` — «if (IsLoading) { error = Loc.T("이미 로드 중"»:

바꾸기 전:
```csharp
            if (IsLoading) { error = Loc.T("이미 로드 중"); return false; }
            var entry = Library?.Get(id);
            if (entry == null) { error = Loc.F("캐릭터 없음: {0}", id); return false; }
```
바꾼 뒤:
```csharp
            if (IsLoading) { error = BusyMessage; return false; }
            var entry = Library?.Get(id);
            if (entry == null) { error = Loc.F("캐릭터 폴더에 그 캐릭터가 없어요: {0}", id); return false; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterHost.cs` — «if (IsLoading) { error = Loc.T("이미 로드 중"»:

바꾸기 전:
```csharp
            if (IsLoading) { error = Loc.T("이미 로드 중"); return false; }
            if (entry == null) { error = Loc.T("캐릭터 없음"); return false; }
```
바꾼 뒤:
```csharp
            if (IsLoading) { error = BusyMessage; return false; }
            if (entry == null) { error = Loc.T("불러올 캐릭터가 없어요"); return false; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterHost.cs` — `ReloadCurrent` 근처:

바꾸기 전:
```csharp
            if (IsLoading) { done?.Invoke(false, Loc.T("이미 로드 중")); return; }
            var entry = Library?.Get(id);
            if (entry == null) { done?.Invoke(false, Loc.F("캐릭터 없음: {0}", id)); return; }
            StartCoroutine(SwitchRoutine(entry, done));
        }

        /// <summary>현재 캐릭터 재로드(텍스처 품질 변경 등).</summary>
        public void ReloadCurrent(Action<bool, string> done)
        {
            if (Current == null) { done?.Invoke(false, Loc.T("현재 캐릭터 없음")); return; }
```
바꾼 뒤:
```csharp
            if (IsLoading) { done?.Invoke(false, BusyMessage); return; }
            var entry = Library?.Get(id);
            if (entry == null) { done?.Invoke(false, Loc.F("캐릭터 폴더에 그 캐릭터가 없어요: {0}", id)); return; }
            StartCoroutine(SwitchRoutine(entry, done));
        }

        /// <summary>현재 캐릭터 재로드(텍스처 품질 변경 등).</summary>
        public void ReloadCurrent(Action<bool, string> done)
        {
            if (Current == null) { done?.Invoke(false, Loc.T("지금 불러온 캐릭터가 없어요")); return; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterHost.cs` — «if (IsLoading) { done?.Invoke(ImportResu»:

바꾸기 전:
```csharp
            if (IsLoading) { done?.Invoke(ImportResult.Fail(Loc.T("이미 로드 중"))); return; }
```
바꾼 뒤:
```csharp
            if (IsLoading) { done?.Invoke(ImportResult.Fail(BusyMessage)); return; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterHost.cs` — «done?.Invoke(ImportResult.Fail(Loc.F("가져»:

바꾸기 전:
```csharp
                done?.Invoke(ImportResult.Fail(Loc.F("가져오기 시작 실패: {0}", e.Message)));
```
바꾼 뒤:
```csharp
                done?.Invoke(ImportResult.Fail(Loc.F("가져오기를 시작하지 못했어요: {0}", e.Message)));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterHost.cs` — «var msg = task.Exception != null ? task.»:

바꾸기 전:
```csharp
                var msg = task.Exception != null ? task.Exception.GetBaseException().Message : Loc.T("알 수 없는 오류");
                done?.Invoke(ImportResult.Fail(Loc.F("가져오기 실패: {0}", msg)));
```
바꾼 뒤:
```csharp
                var msg = task.Exception != null ? task.Exception.GetBaseException().Message : Loc.T("까닭을 알 수 없어요");
                done?.Invoke(ImportResult.Fail(CharacterLibrary.CopyFailedMessage(msg)));
```

카드 — [삭제] 자리·확인·실행이 같은 규칙을 쓴다, 설정 창을 열면 지난 실패 줄을 비운다:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — «// UiRuntimeBootstrap.Core가 Host에 붙여 Bin»:

바꾸기 전:
```csharp
// UiRuntimeBootstrap.Core가 Host에 붙여 Bind(...)하고 SettingController의 Opened/Committed/Reverted 이벤트에 세션 메서드를 건다.
// EN: Runtime wiring for the "Character" card in the settings window: select/import/delete/restore/open folder/
```
바꾼 뒤:
```csharp
// UiRuntimeBootstrap.Core가 Host에 붙여 Bind(...)하고 SettingController의 Opened/Committed/Reverted 이벤트에 세션 메서드를 건다.
// 캐릭터를 하나도 불러오지 못했으면 [삭제] 자리가 [처음 상태로 되돌리기]다(부팅 알림의 할 일 — CharacterUiModel.IsRestoreCase, C4a 검토 후속).
// EN: Runtime wiring for the "Character" card in the settings window: select/import/delete/restore/open folder/
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — «bool isDefault = _host.Current != null &»:

바꾸기 전:
```csharp
            bool isDefault = _host.Current != null && _host.Current.Entry != null && _host.Current.Entry.IsDefault;
            if (_deleteLabel != null)
            {
                _deleteLabel.text = CharacterUiModel.DeleteButtonLabel(isDefault);
                // 지우기는 되돌릴 수 없는 일이라 빨강(공통 §6-2), 처음 상태로 되돌리기는 씬의 평소 색(스펙 §3-1 — '삭제(빨강)')
                _deleteLabel.color = isDefault ? _deleteLabelColor : OpenMascotAI.Layout.UiTheme.Danger;
```
바꾼 뒤:
```csharp
            // [삭제] 자리 — 기본 캐릭터이거나 캐릭터를 하나도 불러오지 못했으면 [처음 상태로 되돌리기](부팅 알림이 이 버튼을 누르라고 한다 — C4a 검토 후속)
            bool restore = RestoreCase();
            if (_deleteLabel != null)
            {
                _deleteLabel.text = CharacterUiModel.DeleteButtonLabel(restore);
                // 지우기는 되돌릴 수 없는 일이라 빨강(공통 §6-2), 처음 상태로 되돌리기는 씬의 평소 색(스펙 §3-1 — '삭제(빨강)')
                _deleteLabel.color = restore ? _deleteLabelColor : OpenMascotAI.Layout.UiTheme.Danger;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — «if (!_host.IsLoading) _quality.interacta»:

바꾸기 전:
```csharp
            if (!_host.IsLoading) _quality.interactable = !is3d;
        }
```
바꾼 뒤:
```csharp
            if (!_host.IsLoading) _quality.interactable = !is3d;
        }

        /// <summary>[삭제] 자리가 '처음 상태로 되돌리기'인가 — 캐릭터가 없거나 기본 캐릭터(규칙은 CharacterUiModel.IsRestoreCase).</summary>
        bool RestoreCase()
        {
            var cur = _host.Current != null ? _host.Current.Entry : null;
            return CharacterUiModel.IsRestoreCase(cur != null, cur != null && cur.IsDefault);
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — `BeginSettingsSession` 근처:

바꾸기 전:
```csharp
        /// <summary>설정창을 열 때 — 이전 세션의 스냅숏을 버린다.</summary>
        public void BeginSettingsSession() => _viewSnapshot.Clear();
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 설정창을 열 때 — 이전 세션의 스냅숏과 실패 글을 버린다(실패는 그때 알림으로 보였다 — 다시 연 창의 상태 줄에 지난 실패가 남지 않게, C4a 검토 후속).
        /// </summary>
        public void BeginSettingsSession()
        {
            _viewSnapshot.Clear();
            _lastError = "";
            if (_host != null && !_host.IsLoading) ShowStatus(CharacterUiModel.StatusText(false, _lastError));
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs` — `OnDeleteOrRestore` 근처:

바꾸기 전:
```csharp
        /// <summary>[삭제]/[처음 상태로 되돌리기] — 바로 실행하지 않고 확인 행을 켠다(문구·확인 버튼 라벨은 기본 캐릭터 여부로 갈린다 — CharacterUiModel).</summary>
        void OnDeleteOrRestore()
        {
            if (_host.Current == null || _confirmRow == null) return;
            bool isDefault = _host.Current.Entry.IsDefault;
            if (_confirmText != null) _confirmText.text = CharacterUiModel.ConfirmText(isDefault, _host.Current.Entry.DisplayName);
            var okLabel = _confirmOk != null ? _confirmOk.GetComponentInChildren<TMP_Text>(true) : null;
            if (okLabel != null) okLabel.text = CharacterUiModel.ConfirmOkLabel(isDefault);
            _confirmRow.SetActive(true);
        }

        /// <summary>확인 행의 [확인] — 기본 캐릭터면 동봉 원본으로 복원 후 재로드, 아니면 기본 캐릭터로 먼저 교체한 뒤 폴더와 저장 상태를 지운다.</summary>
        void OnConfirmOk()
        {
            if (_confirmRow != null) _confirmRow.SetActive(false);
            if (_host.Current == null) return;
            var cur = _host.Current.Entry;
            if (cur.IsDefault)
            {
                if (!_host.Library.RestoreDefault(out var err)) { ShowFailure(CharacterUiModel.CardFailure.Restore, err); Refresh(); return; }
                Switch(CharacterPaths.DefaultId);
                return;
            }
            var id = cur.Id;
```
바꾼 뒤:
```csharp
        /// <summary>
        /// [삭제]/[처음 상태로 되돌리기] — 바로 실행하지 않고 확인 행을 켠다(문구·확인 버튼 라벨은 되돌리기 경우인지로 갈린다 — CharacterUiModel.IsRestoreCase: 캐릭터를
        /// 하나도 불러오지 못했을 때도 되돌리기다, C4a 검토 후속).
        /// </summary>
        void OnDeleteOrRestore()
        {
            if (_confirmRow == null) return;
            bool restore = RestoreCase();
            var cur = _host.Current != null ? _host.Current.Entry : null;
            if (_confirmText != null) _confirmText.text = CharacterUiModel.ConfirmText(restore, cur != null ? cur.DisplayName : "");
            var okLabel = _confirmOk != null ? _confirmOk.GetComponentInChildren<TMP_Text>(true) : null;
            if (okLabel != null) okLabel.text = CharacterUiModel.ConfirmOkLabel(restore);
            _confirmRow.SetActive(true);
        }

        /// <summary>
        /// 확인 행의 [확인] — 되돌리기 경우(기본 캐릭터, 또는 캐릭터를 하나도 불러오지 못한 채 — 부팅 알림의 할 일)면 앱에 든 원본으로 되돌린 뒤 기본 캐릭터를 불러오고,
        /// 아니면 기본 캐릭터로 먼저 교체한 뒤 폴더와 저장 상태를 지운다.
        /// </summary>
        void OnConfirmOk()
        {
            if (_confirmRow != null) _confirmRow.SetActive(false);
            if (RestoreCase())
            {
                if (!_host.Library.RestoreDefault(out var err)) { ShowFailure(CharacterUiModel.CardFailure.Restore, err); Refresh(); return; }
                Switch(CharacterPaths.DefaultId);
                return;
            }
            var id = _host.Current.Entry.Id;
```

- [ ] **Step 9: 테스트 통과 확인(프로젝트 전체가 컴파일된다)**

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Characters.Tests.CharacterUiModelTests|OpenMascotAI.Characters.Tests.CharacterLibraryTests|OpenMascotAI.Characters.Tests.CharacterHostTests", "-testResults", "$Proj\Logs\c4b_t0a.xml", "-logFile", "$Proj\Logs\c4b_t0a.log")
Read-TestRun "$Proj\Logs\c4b_t0a.xml"
Show-CompileErrors "$Proj\Logs\c4b_t0a.log"
```

Expected: `total=62 passed=62 failed=0`(CharacterUiModel 36 + CharacterLibrary 17 + CharacterHost 9), `error CS` 없음(카드·부트스트랩이 컴파일된다).

- [ ] **Step 10: 번역 표 — `sync` 한 번, 채움 하나, 게이트**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +21 −16 → 993개`, `web: +0 −0 → 1702개`. 지운 것은 옛 글 16개 — 거절 이유 다섯("이미 로드 중"·"캐릭터 없음"·"캐릭터 없음: {0}"·"현재 캐릭터 없음"·"가져오기 시작 실패: {0}"), 옮기기 실패 "가져오기 실패: {0}", 되돌리기·지우기 이유 여섯("동봉 원본 없음: {0}"·"기본 캐릭터 폴더 삭제 실패: {0}"·"기본 캐릭터 복사 실패: {0}"·"잘못된 캐릭터 ID: {0}"·"폴더 없음: {0}"·"삭제 실패: {0}"), 할 일이 없던 본문 셋("바꾼 그림 품질로 다시 불러오지 못했어요."·"기본 캐릭터를 처음 상태로 되돌리지 못했어요."·"기본 캐릭터로 바꾸지 못해 캐릭터를 지우지 않았어요."), 옛 확인 글 하나; 더한 것은 아래 채움의 항목이다("알 수 없는 오류"는 다른 곳이 써서 남는다). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c4b_t0a_client.json`

```json
{
 "가져오기를 시작하지 못했어요: {0}": "Couldn't start the import: {0}",
 "기본 캐릭터 폴더를 지우지 못했어요: {0}": "Couldn't delete the default character folder: {0}",
 "기본 캐릭터로 바꾸지 못해 캐릭터를 지우지 않았어요. 앱을 다시 시작한 뒤 다시 해 주세요.": "Couldn't switch to the default character, so nothing was deleted. Restart the app and try again.",
 "기본 캐릭터를 복사하지 못했어요: {0}": "Couldn't copy the default character: {0}",
 "기본 캐릭터를 처음 받은 상태로 되돌릴까요? 바꾼 표정·모션 설정과 감정 이미지가 사라져요.": "Restore the default character to its original state? Your expression and motion changes and emotion images will be lost.",
 "기본 캐릭터를 처음 상태로 되돌리지 못했어요. 캐릭터 폴더를 쓰는 프로그램을 닫고 다시 해 주세요.": "Couldn't restore the default character to its original state. Close any program using the character folder and try again.",
 "까닭을 알 수 없어요": "Unknown reason",
 "다른 캐릭터를 불러오는 중이에요": "Another character is loading",
 "다른 캐릭터를 불러오는 중이에요. 끝난 뒤 다시 해 주세요.": "Another character is loading. Try again when it's done.",
 "바꾼 그림 품질로 다시 불러오지 못했어요. 그림 품질을 '원본'으로 되돌려 보세요.": "Couldn't reload the character with the new image quality. Try setting the image quality back to 'Original'.",
 "불러올 캐릭터가 없어요": "There's no character to load",
 "앱에 든 기본 캐릭터 원본이 없어요: {0}": "The app's original default character is missing: {0}",
 "이미 가져온 캐릭터예요. 캐릭터 고르기 목록에서 골라 주세요.": "This character is already imported. Choose it from the character list.",
 "지금 불러온 캐릭터가 없어요": "No character is loaded right now",
 "지울 수 없는 캐릭터 폴더 이름이에요: {0}": "That character folder name can't be deleted: {0}",
 "캐릭터 파일을 캐릭터 폴더로 옮기지 못했어요. 디스크 공간과 폴더 쓰기 권한을 확인해 주세요.": "Couldn't move the character files into the character folder. Check the free disk space and the folder's write permission.",
 "캐릭터 폴더가 없어요: {0}": "The character folder is missing: {0}",
 "캐릭터 폴더로 옮기지 못했어요: {0}": "Couldn't move it into the character folder: {0}",
 "캐릭터 폴더를 지우지 못했어요: {0}": "Couldn't delete the character folder: {0}",
 "캐릭터 폴더를 품은 폴더에서는 가져올 수 없어요. 캐릭터 파일이 든 폴더를 다른 곳에 두고 다시 가져와 주세요.": "You can't import from a folder that contains the character folder. Put the folder with the character files somewhere else and import it again.",
 "캐릭터 폴더에 그 캐릭터가 없어요: {0}": "That character isn't in the character folder: {0}"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c4b_t0a_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 21개 채움`, `[]`, `OK`, `위반 174건 · 기준치 171건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`(지운 옛 글은 기준치에 없던 글이다 — 새 글이 금지어·합니다체에 걸리지 않는다). 옮기기 실패 이유의 영어 "Couldn't move it into the character folder: {0}"은 한국어처럼 `{0}`이 맨 끝이어야 한다(`IsCopyFailedMessage`가 앞 글자로 견준다).

- [ ] **Step 11: 커밋(0a)**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLibrary.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterHost.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterCardController.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterLibraryTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json
git status --short
git commit -m "fix(client): 캐릭터를 하나도 불러오지 못했으면 [삭제] 자리가 부팅 알림이 누르라는 [처음 상태로 되돌리기]다(CharacterUiModel.IsRestoreCase — 카드의 버튼·확인·실행이 같은 규칙, 되돌린 뒤 기본 캐릭터를 불러온다), 되돌리기 확인 글에 감정 이미지, 가져오기 실패 본문을 이유별로(이미 가져온 캐릭터·캐릭터 폴더를 품은 폴더·다른 캐릭터를 불러오는 중·옮기기 실패 — 할 일), 그림 품질·되돌리기·지우기 전 바꾸기 실패에 할 일, '▸ 자세히' 이유 글 해요체(CharacterHost·CharacterLibrary — 원문은 그대로), 설정 창을 열면 지난 실패 줄을 비운다, 번역 표 sync — C4a 검토 후속 중요 1·작은 3·작은 4, 캐릭터 앱 C4b Task 0

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

#### 0b — 런타임 줄 견본: 공용 도우미 하나와 견본 장면 테스트, 숨긴 값 알림 두 줄, [관리 패널 열기]를 페이지 밖에서, C3 I1 지킴 테스트(C4a 검토 중요 2·작은 1·작은 5·작은 6)

서버 연결 탭 상태 카드 줄(`ServerStatusExtras`)·숨긴 값 알림(`HiddenValuesNotice`)·캐릭터 탭 안내 줄(`CharacterServerHint`)·그래픽 탭 '직접 설정' 안내(`GraphicsCustomNotes`)·'고급 설정 보기' 스위치(`AdvancedViewSwitch`)가 같은 하드코딩 경로 `"ContentArea/Jarvis/Viewport/Content/Card/…Template"`으로 자비스 탭의 견본을 찾았다 — 자비스 탭을 고치는 단계(이 계획의 Task 4)가 견본을 옮기면 다섯 기능이 함께 사라진다. 견본 자리를 순수 상수 `Settings/RowTemplateSource`로 두고, 찾기·복제(라벨 늘리기 포함)·버튼 글을 새 공용 도우미 `GUI/SettingsUi/RuntimeRows`로 모으며(다섯 곳이 그것만 부른다 — 숨긴 값 알림도 같은 복제라 두 줄 글이 잘리지 않는다), EditMode `RowTemplateSceneTests`가 씬 파일에서 두 견본이 그 자리에 하나씩 있고 복제가 찾는 자식(라벨·버튼, 라벨·스위치)을 가졌는지 본다. [관리 패널 열기]는 `RuntimeRows.OpenPanel`이 열기를 페이지 밖의 `GameManager`에서 돌린다 — 페이지 오브젝트에서 돌면 탭을 닫을 때 코루틴이 멈춰 클릭이 사라지고 열기 표시가 7초까지 남았다. C3 I1 고침(버튼은 열기 중 표시 `Opening`만 보고 막고, 배경 찾기는 `Busy`를 따로 쓰며, `ControlPanelFinder.Open`은 끝나는 모든 길에서 열기 표시를 놓는다)을 원문 읽기 pytest `scripts/ui/test_client_panel_open_gate.py`가 지킨다.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/RowTemplateSource.cs` (+ `.meta`), `…/GUI/SettingsUi/RuntimeRows.cs` (+ `.meta`), `scripts/ui/test_client_panel_open_gate.py`
- Modify: `…/GUI/SettingsUi/ServerStatusExtras.cs`, `…/GUI/SettingsUi/HiddenValuesNotice.cs`, `…/GUI/SettingsUi/CharacterServerHint.cs`, `…/GUI/SettingsUi/GraphicsCustomNotes.cs`, `…/GUI/SettingsUi/AdvancedViewSwitch.cs`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/RowTemplateSceneTests.cs` (+ `.meta`), `scripts/ui/test_client_panel_open_gate.py`

- [ ] **Step 12: 실패하는 테스트 작성**

견본 장면 테스트(EditMode — 씬 파일의 이름·부모 사슬을 읽는다):

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/RowTemplateSceneTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/RowTemplateSceneTests.cs
// 런타임 줄의 견본(Settings/RowTemplateSource — 자비스 탭 카드의 RowTemplate·ToggleTemplate)이 MainScene의 그 자리에 하나씩 있고, 복제가 찾는 자식(라벨·버튼,
// 라벨·스위치)을 가졌는지 씬 파일(YAML)로 본다(C4a 검토 후속). 서버 연결 탭 상태 카드 줄·숨긴 값 알림·캐릭터 탭 안내 줄·그래픽 탭 '직접 설정' 안내·'고급 설정 보기'
// 스위치가 이 견본을 복제한다(GUI/SettingsUi/RuntimeRows) — 자비스 탭을 고치는 단계가 견본을 지우거나 옮기면 다섯 기능이 함께 사라지므로 여기서 먼저 걸린다.
// 씬의 이름 사슬은 프리팹 인스턴스 안쪽에서 끊긴다(그 안의 이름은 씬에 없다) — 견본과 그 위 ContentArea까지는 씬에 직접 있는 오브젝트다.
// EN: Guards, in MainScene's YAML, that the runtime row templates the settings helpers clone sit at RowTemplateSource's paths with
//     the children the clones look up.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace OpenMascotAI.Settings.Tests
{
    public class RowTemplateSceneTests
    {
        static readonly Regex DocHeader = new Regex(@"^--- !u!(\d+) &(-?\d+)");
        static readonly Regex NameLine = new Regex(@"^  m_Name: (.*)$");
        static readonly Regex GameObjectLine = new Regex(@"^  m_GameObject: \{fileID: (-?\d+)\}");
        static readonly Regex FatherLine = new Regex(@"^  m_Father: \{fileID: (-?\d+)\}");

        /// <summary>씬의 GameObject 이름과 트랜스폼 부모 사슬(오브젝트 id 기준).</summary>
        sealed class SceneTree
        {
            readonly Dictionary<string, string> _name = new Dictionary<string, string>();         // GameObject → 이름
            readonly Dictionary<string, string> _transformOf = new Dictionary<string, string>();  // GameObject → Transform
            readonly Dictionary<string, string> _objectOf = new Dictionary<string, string>();     // Transform → GameObject
            readonly Dictionary<string, string> _father = new Dictionary<string, string>();       // Transform → 부모 Transform

            public static SceneTree Load()
            {
                var tree = new SceneTree();
                string type = null, id = null;
                foreach (var line in File.ReadLines(Path.Combine(Application.dataPath, "Scenes", "MainScene.unity")))
                {
                    var h = DocHeader.Match(line);
                    if (h.Success) { type = h.Groups[1].Value; id = h.Groups[2].Value; continue; }
                    if (type == "1")
                    {
                        var n = NameLine.Match(line);
                        if (n.Success) tree._name[id] = n.Groups[1].Value.Trim();
                    }
                    else if (type == "4" || type == "224")   // Transform · RectTransform
                    {
                        var g = GameObjectLine.Match(line);
                        if (g.Success) { tree._objectOf[id] = g.Groups[1].Value; tree._transformOf[g.Groups[1].Value] = id; }
                        var f = FatherLine.Match(line);
                        if (f.Success) tree._father[id] = f.Groups[1].Value;
                    }
                }
                return tree;
            }

            /// <summary>그 오브젝트의 이름 경로 — 위로 이름이 씬에 있는 데까지(프리팹 인스턴스 경계에서 끊긴다).</summary>
            string PathOf(string go)
            {
                var parts = new List<string> { _name[go] };
                _transformOf.TryGetValue(go, out var t);
                while (t != null && _father.TryGetValue(t, out var up) && _objectOf.TryGetValue(up, out var parent) && _name.ContainsKey(parent))
                {
                    parts.Insert(0, _name[parent]);
                    t = up;
                }
                return string.Join("/", parts);
            }

            /// <summary>이름 경로가 path로 끝나는 오브젝트들.</summary>
            public List<string> Find(string path)
            {
                var last = path.Substring(path.LastIndexOf('/') + 1);
                return _name.Where(kv => kv.Value == last && PathOf(kv.Key).EndsWith(path)).Select(kv => kv.Key).ToList();
            }

            /// <summary>직계 자식 이름들.</summary>
            public List<string> ChildNames(string go)
            {
                var t = _transformOf[go];
                return _father.Where(kv => kv.Value == t && _objectOf.ContainsKey(kv.Key) && _name.ContainsKey(_objectOf[kv.Key]))
                              .Select(kv => _name[_objectOf[kv.Key]]).ToList();
            }
        }

        [Test]
        public void RowTemplate_SitsInTheJarvisCard_WithLabelAndButton()
        {
            var tree = SceneTree.Load();
            var found = tree.Find(RowTemplateSource.RowTemplatePath);
            Assert.That(found.Count, Is.EqualTo(1),
                RowTemplateSource.RowTemplatePath + " — 견본이 그 자리에 하나 있어야 한다(자비스 탭 카드를 바꿨다면 견본을 함께 옮기고 RowTemplateSource를 고친다)");
            Assert.That(tree.ChildNames(found[0]), Is.SupersetOf(new[] { RowTemplateSource.Label, RowTemplateSource.Button }));
        }

        [Test]
        public void ToggleTemplate_SitsInTheJarvisCard_WithLabelAndSwitch()
        {
            var tree = SceneTree.Load();
            var found = tree.Find(RowTemplateSource.ToggleTemplatePath);
            Assert.That(found.Count, Is.EqualTo(1),
                RowTemplateSource.ToggleTemplatePath + " — 견본이 그 자리에 하나 있어야 한다('고급 설정 보기' 스위치가 복제한다)");
            Assert.That(tree.ChildNames(found[0]), Is.SupersetOf(new[] { RowTemplateSource.Label, RowTemplateSource.SwitchTrack }));
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/RowTemplateSceneTests.cs.meta`

```text
fileFormatVersion: 2
guid: 3221ffc7380d4e77ba1c02e89e48bfb5
```

C3 I1 지킴(원문 읽기 — 열기를 시작하는 곳·막는 표시, `Open`의 모든 끝에서 놓기, 찾기의 `Busy` 놓기):

새 파일 `scripts/ui/test_client_panel_open_gate.py`

```python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/test_client_panel_open_gate.py
# 캐릭터 앱의 [관리 패널 열기]와 배경 찾기의 갈림(C3 검토 후속 I1)을 캐릭터 앱 원문에서 지킨다(C4a 검토 후속 — 그 고침을 지키는 테스트가 없었다):
#  ① 열기를 시작하는 곳은 시작 화면(Intro/IntroFlowController.OnCauseAction)과 설정 창 도우미(GUI/SettingsUi/RuntimeRows.OpenPanel — 서버 연결 탭·캐릭터 탭
#    줄이 부른다) 둘뿐이고 둘 다 열기 중 표시(ControlPanelFinder.Opening)만 보고 막는다. 찾는 중 표시(ControlPanelFinder.Busy)는 배경 찾기(Locate)를 띄우는
#    줄에서만 쓴다 — 배경 찾기 중에 누른 것을 버리지 않는다.
#  ② ControlPanelFinder.Open은 시작하자마자 열기 표시를 잡고(HoldOpen) 끝나는 모든 길(done을 부르기 전·yield break 전·메서드 끝)에서 놓는다(s_open.Release) —
#    줄 차례로 '잡음 → 놓음'을 따라간다(가지가 늘어 이 읽기가 맞지 않게 되면 이 테스트가 먼저 깨진다 — 그때 판정을 다시 본다).
#  ③ 찾기(LocateCore)는 done을 부르기 전에 찾는 중 표시를 놓고, 중간에 빠져나가지 않는다(yield break 없음).
# 캐릭터 앱 원문은 읽기만 한다. 실행: (저장소 루트, conda ProjectLucia 환경의 파이썬) python -m pytest scripts/ui -q -p no:cacheprovider
# EN: Source checks that keep the control-panel open/busy split — open buttons wait only for Opening, background lookups use Busy,
#     every exit of ControlPanelFinder.Open releases the open lease and LocateCore releases Busy before reporting.
# ──────────────────────────────────────────────────────────────────────────────
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SCRIPTS = ROOT / "OpenMascotAI_Client/Assets/Scripts/OpenMascotAI"
FINDER = SCRIPTS / "Server/ControlPanelFinder.cs"
STRING = re.compile(r'"(?:[^"\\]|\\.)*"')


def _code(line: str) -> str:
    """글 리터럴을 비우고 // 주석을 뗀 코드 부분."""
    return STRING.sub('""', line).split("//")[0]


def _method(src: str, signature: str) -> list[str]:
    """signature가 든 줄부터 그 메서드의 닫는 중괄호까지(코드 부분의 중괄호 짝으로) — 코드 부분 줄 목록."""
    lines = [_code(ln) for ln in src.split("\n")]
    start = next((i for i, ln in enumerate(lines) if signature in ln), None)
    assert start is not None, signature + " 를 찾지 못했다"
    depth, opened, body = 0, False, []
    for ln in lines[start:]:
        body.append(ln)
        depth += ln.count("{") - ln.count("}")
        opened = opened or "{" in ln
        if opened and depth == 0:
            return body
    raise AssertionError(signature + " 의 끝을 찾지 못했다")


def test_open_buttons_wait_only_for_an_open_in_progress():
    starters = set()
    for path in SCRIPTS.rglob("*.cs"):
        lines = [_code(ln) for ln in path.read_text(encoding="utf-8-sig").split("\n")]
        rel = path.relative_to(SCRIPTS).as_posix()
        for i, ln in enumerate(lines):
            if "ControlPanelFinder.Open(" in ln:
                starters.add(rel)
            if "ControlPanelFinder.Busy" in ln:
                ahead = "\n".join(lines[i:i + 4])
                assert "ControlPanelFinder.Locate(" in ahead, f"{rel}:{i + 1} — Busy는 배경 찾기에만 쓴다(열기 버튼은 Opening만 본다)"
    assert starters == {"GUI/SettingsUi/RuntimeRows.cs", "Intro/IntroFlowController.cs"}, \
        f"[관리 패널 열기]를 시작하는 곳이 바뀌었다: {sorted(starters)} — 새 곳도 Opening만 보고 막는지 본 뒤 이 목록을 고친다"
    gates = {
        "Intro/IntroFlowController.cs": ("private void OnCauseAction()", "OpenPanelFromIntro"),
        "GUI/SettingsUi/RuntimeRows.cs": ("public static bool OpenPanel(", "ControlPanelFinder.Open("),
    }
    for rel, (signature, starts) in gates.items():
        body = "\n".join(_method((SCRIPTS / rel).read_text(encoding="utf-8-sig"), signature))
        assert "ControlPanelFinder.Opening" in body and starts in body, rel + " — 열기 버튼은 열기 중 표시(Opening)를 보고 막는다"
        assert "ControlPanelFinder.Busy" not in body, rel + " — 열기 버튼은 배경 찾기(Busy) 때문에 막지 않는다(C3 검토 후속 I1)"


def test_every_exit_of_open_releases_the_open_lease():
    body = _method(FINDER.read_text(encoding="utf-8-sig"), "public static IEnumerator Open(")
    held, exits = False, 0
    for n, ln in enumerate(body[1:], 2):
        if "HoldOpen()" in ln or ("LocateCore(" in ln and "forOpen: true" in ln):
            held = True
        if "s_open.Release()" in ln:
            held = False
        if "done?.Invoke(" in ln or "yield break" in ln:
            assert not held, f"Open의 {n}번째 줄 — 열기 표시를 놓기 전에 끝난다: {ln.strip()}"
            exits += 1
    assert not held, "Open이 열기 표시를 잡은 채 끝난다"
    assert exits >= 5, "창을 찾음·브라우저로 엶·꺼져 있음 — 세 길의 끝을 모두 읽지 못했다"


def test_lookup_releases_its_busy_flag_before_reporting():
    body = _method(FINDER.read_text(encoding="utf-8-sig"), "static IEnumerator LocateCore(")
    release = next((i for i, ln in enumerate(body) if "s_lookup.Release()" in ln), None)
    done = next((i for i, ln in enumerate(body) if "done?.Invoke(" in ln), None)
    assert release is not None and done is not None and release < done, "찾기는 done을 부르기 전에 찾는 중 표시를 놓는다"
    assert not any("yield break" in ln for ln in body), "찾기가 중간에 빠져나가면 찾는 중 표시가 남는다"
```

- [ ] **Step 13: 테스트가 실패하는지 확인**

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.RowTemplateSceneTests", "-testResults", "$Proj\Logs\c4b_t0b_red.xml", "-logFile", "$Proj\Logs\c4b_t0b_red.log")
Show-CompileErrors "$Proj\Logs\c4b_t0b_red.log"
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY -m pytest scripts/ui/test_client_panel_open_gate.py -q -p no:cacheprovider
```

Expected: EditMode 컴파일 실패, 결과 XML 없음 — `CS0103`(`'RowTemplateSource' 이름이 현재 컨텍스트에 없습니다.` 꼴). pytest `1 failed, 2 passed` — 실패는 `test_open_buttons_wait_only_for_an_open_in_progress`("[관리 패널 열기]를 시작하는 곳이 바뀌었다: ['GUI/SettingsUi/CharacterServerHint.cs', 'GUI/SettingsUi/ServerStatusExtras.cs', 'Intro/IntroFlowController.cs']" — 두 탭이 아직 페이지 오브젝트에서 연다), 나머지 둘(`Open`의 모든 끝에서 놓기·찾기의 `Busy` 놓기)은 C3 I1 고침이 이미 지키고 있어 통과한다.

- [ ] **Step 14: 견본 자리·공용 도우미, 다섯 기능**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/RowTemplateSource.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Settings/RowTemplateSource.cs
// 설정 창 런타임 줄의 견본 자리(순수 상수, C4a 검토 후속) — 설정 창 루트(SettingPanel) 기준 자비스 탭 카드의 RowTemplate(라벨 + 버튼)·ToggleTemplate(라벨 + 스위치).
// 서버 연결 탭 상태 카드 줄·숨긴 값 알림·캐릭터 탭 안내 줄·그래픽 탭 '직접 설정' 안내·'고급 설정 보기' 스위치가 이 견본을 복제한다(GUI/SettingsUi/RuntimeRows —
// 전에는 다섯 곳이 경로를 따로 적었다). 자비스 탭 카드를 바꾸는 단계는 이 자리와 견본의 자식 이름을 지키거나 여기를 함께 고친다 — EditMode RowTemplateSceneTests가
// 씬 파일에서 견본을 찾는다.
// EN: Where the runtime settings rows find their templates (the Jarvis tab card's RowTemplate and ToggleTemplate) — shared by the
//     runtime helper and the scene test that guards it.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Settings
{
    /// <summary>런타임 줄 견본의 자리와 자식 이름(설정 창 루트 기준).</summary>
    public static class RowTemplateSource
    {
        /// <summary>견본이 든 카드 — 자비스 탭 페이지 Content의 카드("Card").</summary>
        public const string CardPath = "ContentArea/Jarvis/Viewport/Content/Card";
        /// <summary>라벨 + 버튼 줄 견본 이름(비활성).</summary>
        public const string RowTemplate = "RowTemplate";
        /// <summary>라벨 + 스위치 줄 견본 이름(비활성).</summary>
        public const string ToggleTemplate = "ToggleTemplate";
        /// <summary>두 견본의 라벨 자식 이름.</summary>
        public const string Label = "Label";
        /// <summary>RowTemplate의 버튼 자식 이름.</summary>
        public const string Button = "ResetButton";
        /// <summary>ToggleTemplate의 스위치 자식 이름('고급 설정 보기' 스위치가 자리를 옮긴다).</summary>
        public const string SwitchTrack = "SwitchTrack";
        /// <summary>RowTemplate 경로(설정 창 루트 기준).</summary>
        public const string RowTemplatePath = CardPath + "/" + RowTemplate;
        /// <summary>ToggleTemplate 경로(설정 창 루트 기준).</summary>
        public const string ToggleTemplatePath = CardPath + "/" + ToggleTemplate;
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/RowTemplateSource.cs.meta`

```text
fileFormatVersion: 2
guid: f27b13fae1c7460a86d92471358836f0
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/RuntimeRows.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/RuntimeRows.cs
// 설정 창 런타임 줄의 공용 도우미(C4a 검토 후속) — ① 견본 찾기: 자비스 탭 카드의 RowTemplate·ToggleTemplate(자리는 순수 Settings/RowTemplateSource, EditMode
// RowTemplateSceneTests가 씬에서 본다). ② 줄 복제: 높이 RowHeight, 라벨은 줄 높이로 늘린 회색 보조 글(두 줄까지), 템플릿에 남은 영속 호출은 버린다. ③ 버튼 글.
// ④ [관리 패널 열기]: 열기를 페이지 밖의 GameManager에서 돌린다. 쓰는 곳: 서버 연결 탭 상태 카드(ServerStatusExtras)·숨긴 값 알림(HiddenValuesNotice)·캐릭터 탭
// 안내 줄(CharacterServerHint)·그래픽 탭 '직접 설정' 안내(GraphicsCustomNotes)·'고급 설정 보기' 스위치(AdvancedViewSwitch — 견본 찾기만). 전에는 다섯 곳이 견본
// 경로를 따로 적었고, 숨긴 값 알림만 라벨 늘리기를 빠뜨려 두 줄 글이 첫 줄 끝에서 말줄임이 됐다. 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// EN: Shared helper for runtime settings rows — template lookup (Jarvis card RowTemplate/ToggleTemplate, path in Settings/RowTemplateSource),
//     row cloning with a stretched two-line label, button labels, and opening the control panel on a long-lived host.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>설정 창 런타임 줄 공용 도우미 — 견본 찾기·줄 복제·라벨 늘리기·버튼 글·[관리 패널 열기].</summary>
    public static class RuntimeRows
    {
        /// <summary>복제한 줄의 높이(px) — 글이 두 줄까지.</summary>
        public const float RowHeight = 44f;

        /// <summary>라벨 + 버튼 줄 견본(자비스 탭 카드의 비활성 RowTemplate). 설정 창 루트가 없거나 견본이 없으면 null.</summary>
        public static RectTransform RowTemplate(Transform settingRt)
            => settingRt != null ? settingRt.Find(RowTemplateSource.RowTemplatePath) as RectTransform : null;

        /// <summary>라벨 + 스위치 줄 견본(자비스 탭 카드의 비활성 ToggleTemplate). 없으면 null.</summary>
        public static RectTransform ToggleTemplate(Transform settingRt)
            => settingRt != null ? settingRt.Find(RowTemplateSource.ToggleTemplatePath) as RectTransform : null;

        /// <summary>
        /// 견본을 복제한 줄(이미 있으면 그 줄)을 parent의 index 자리에 둔다 — 높이 RowHeight, 라벨은 StretchLabel, 버튼의 영속 호출은 버린다. 줄을 켜서 돌려준다
        /// (보일지는 부르는 쪽이 SetActive로 정한다). 라벨·버튼이 없으면 그 out은 null.
        /// </summary>
        public static RectTransform CloneRow(Transform parent, RectTransform template, string name, int index, out TMP_Text label, out Button button)
        {
            var existing = parent.Find(name) as RectTransform;
            var row = existing != null ? existing : (RectTransform)UnityEngine.Object.Instantiate(template.gameObject, parent, false).transform;   // 템플릿이 비활성이라 복제본도 비활성
            row.name = name;
            row.SetSiblingIndex(Mathf.Min(index, parent.childCount - 1));
            if (!row.TryGetComponent(out LayoutElement le)) le = row.gameObject.AddComponent<LayoutElement>();
            le.minHeight = RowHeight;
            le.preferredHeight = RowHeight;
            row.sizeDelta = new Vector2(row.sizeDelta.x, RowHeight);
            label = row.Find(RowTemplateSource.Label)?.GetComponent<TMP_Text>();
            if (label != null) StretchLabel(label);
            button = row.Find(RowTemplateSource.Button)?.GetComponent<Button>();
            if (button != null) button.onClick = new Button.ButtonClickedEvent();
            if (!row.gameObject.activeSelf) row.gameObject.SetActive(true);
            return row;
        }

        /// <summary>
        /// 복제한 줄의 라벨을 줄 높이만큼 위아래로 늘리고 회색 보조 글(두 줄까지, 넘치면 말줄임)로 — 템플릿 라벨은 가운데 앵커에 높이 34px 고정이라 두 줄(16pt 약 40px)이
        /// 들어가지 못하고 첫 줄 끝에서 말줄임이 됐다(2026-10-17 실빌드 캡처). 가로 자리·버튼 몫은 그대로.
        /// </summary>
        public static void StretchLabel(TMP_Text label)
        {
            var lrt = label.rectTransform;
            lrt.anchorMin = new Vector2(lrt.anchorMin.x, 0f);
            lrt.anchorMax = new Vector2(lrt.anchorMax.x, 1f);
            lrt.sizeDelta = new Vector2(lrt.sizeDelta.x, 0f);
            lrt.anchoredPosition = new Vector2(lrt.anchoredPosition.x, 0f);
            label.color = UiTheme.TextSecondary;
            label.fontSize = UiTheme.FontMedium;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
        }

        /// <summary>버튼 글(번역은 부르는 쪽 — ServerCauseModel 등).</summary>
        public static void SetButtonLabel(Button button, string text)
        {
            var t = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
            if (t == null) return;
            t.text = text;
            t.color = UiTheme.TextPrimary;
        }

        /// <summary>
        /// [관리 패널 열기] — 창 제목 → 포트 → 브라우저(다른 창을 띄우기 직전 메인 창의 최상위를 내린다), 창도 포트도 없으면 done(NotRunning). 열기를 페이지 밖의 오래 사는
        /// 오브젝트(GameManager)에서 돌린다: 누른 뒤 탭이나 설정 창을 닫아도 누른 일이 끝까지 가고 열기 표시(ControlPanelFinder.Opening)를 끝나는 길에서 놓는다(C4a 검토
        /// 후속 — 페이지 오브젝트에서 돌면 페이지가 꺼질 때 멈춰 클릭이 사라지고 표시가 7초까지 남았다). 막는 것은 열기 중일 때뿐이다(C3 검토 후속 I1 — 배경 찾기 중에도
        /// 받는다; 열기가 그 찾기를 기다린다). 시작했으면 true.
        /// </summary>
        public static bool OpenPanel(Action<PanelOpenOutcome> done)
        {
            if (ControlPanelFinder.Opening) return false;
            var host = GameManager.Instance;
            if (host == null) return false;
            host.StartCoroutine(ControlPanelFinder.Open(ExternalLinks.BeforeExternalWindow, done));
            return true;
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/RuntimeRows.cs.meta`

```text
fileFormatVersion: 2
guid: 7dad2e7c11514651b15fbb9a9b3a61f3
```

서버 연결 탭 상태 카드 — 복제·버튼 글은 도우미로(옮긴 `CloneRow`·`SetButtonLabel`·`RowHeight`를 지운다), [관리 패널 열기]는 `RuntimeRows.OpenPanel`로:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs` — «// 순서 검사·기동 자가 점검·표지 없는 줄 찾기 밖, 카드의 기본 단»:

바꾸기 전:
```csharp
// 순서 검사·기동 자가 점검·표지 없는 줄 찾기 밖, 카드의 기본 단계를 따른다). 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
```
바꾼 뒤:
```csharp
// 순서 검사·기동 자가 점검·표지 없는 줄 찾기 밖, 카드의 기본 단계를 따른다). 견본 찾기·복제·버튼 글과 [관리 패널 열기]는 공용 도우미 RuntimeRows(C4a 검토 후속 —
// 열기는 페이지 밖의 GameManager에서 돌아 탭을 닫아도 끝까지 간다). 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs` — `StatusRowName` 근처:

바꾸기 전:
```csharp
        const string StatusRowName = "Status";   // 상태 카드의 상태 줄(서버 상태 · 값)
        const float RefreshInterval = 0.5f;      // 줄을 맞추는 간격(초)
        const float RowHeight = 44f;             // 덧붙임 줄 높이(px) — 글이 두 줄까지

        ServerClient _server;
```
바꾼 뒤:
```csharp
        const string StatusRowName = "Status";   // 상태 카드의 상태 줄(서버 상태 · 값)
        const float RefreshInterval = 0.5f;      // 줄을 맞추는 간격(초)

        ServerClient _server;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs` — «var template = settingRt != null»:

바꾸기 전:
```csharp
            var template = settingRt != null
                ? settingRt.Find("ContentArea/Jarvis/Viewport/Content/Card/" + JarvisTabNames.RowTemplate) as RectTransform
                : null;
```
바꾼 뒤:
```csharp
            var template = RuntimeRows.RowTemplate(settingRt);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs` — «var panelRow = CloneRow(card, template, »:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
            var panelRow = RuntimeRows.CloneRow(card, template, PanelRowName, at, out _panelText, out _openButton);
            _noteRow = RuntimeRows.CloneRow(card, template, NoteRowName, at + 1, out var noteText, out var guideButton);
            if (_panelText == null || _openButton == null || noteText == null || guideButton == null)
            {
                Debug.LogWarning("[SettingsView] 서버 연결 탭 상태 카드 덧붙임 결손(자비스 RowTemplate의 Label·버튼)");
                return false;
            }
            RuntimeRows.SetButtonLabel(_openButton, ServerCauseModel.ActionLabel(CauseAction.OpenPanel));
            _openButton.onClick.AddListener(OnOpenPanel);
            noteText.text = ServerCauseModel.PanelNotRunning;
            RuntimeRows.SetButtonLabel(guideButton, ServerCauseModel.LinkLabel(CauseLink.InstallServer));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs` — `OnOpenPanel` 근처:

바꾸기 전:
```csharp
        /// <summary>[관리 패널 열기] — 창 제목 → 포트 → 브라우저(다른 창을 띄우기 직전 메인 창의 최상위를 내린다). 창도 포트도 없으면 꺼져 있음 줄을 보인다.</summary>
        void OnOpenPanel()
        {
            // 배경 찾기(5초 간격) 중에 눌러도 받는다 — 열기가 그 찾기를 기다린다(C3 검토 후속 I1). 막는 것은 열기 중일 때뿐
            if (ControlPanelFinder.Opening || !isActiveAndEnabled) return;
            StartCoroutine(ControlPanelFinder.Open(ExternalLinks.BeforeExternalWindow, outcome =>
            {
                if (_noteRow != null) _noteRow.gameObject.SetActive(outcome == PanelOpenOutcome.NotRunning);
            }));
        }

        /// <summary>
        /// RowTemplate을 복제한 줄(이미 있으면 그 줄) — 높이 RowHeight, 라벨은 회색 보조 글·두 줄까지, 템플릿에 남은 영속 호출은 버린다. 캐릭터 탭 안내 줄·그래픽 탭 '직접 설정'
        /// 안내 줄(CharacterServerHint·GraphicsCustomNotes — 캐릭터 앱 C4a)도 같은 모양으로 쓴다.
        /// </summary>
        internal static RectTransform CloneRow(Transform card, RectTransform template, string name, int index, out TMP_Text label, out Button button)
        {
            var existing = card.Find(name) as RectTransform;
            var row = existing != null ? existing : (RectTransform)Instantiate(template.gameObject, card, false).transform;   // 템플릿이 비활성이라 복제본도 비활성
            row.name = name;
            row.SetSiblingIndex(Mathf.Min(index, card.childCount - 1));
            if (!row.TryGetComponent(out LayoutElement le)) le = row.gameObject.AddComponent<LayoutElement>();
            le.minHeight = RowHeight;
            le.preferredHeight = RowHeight;
            row.sizeDelta = new Vector2(row.sizeDelta.x, RowHeight);
            label = row.Find(JarvisTabNames.Label)?.GetComponent<TMP_Text>();
            if (label != null)
            {
                // 템플릿 라벨은 가운데 앵커에 높이 34px 고정이라 두 줄(16pt 약 40px)이 들어가지 못하고 첫 줄 끝에서 말줄임이 됐다(2026-10-17 실빌드 캡처 — 캐릭터 탭
                // 안내 줄의 다른 PC 두 문장·그래픽 탭 '직접 설정' 안내) — 라벨을 줄 높이(RowHeight)만큼 위아래로 늘린다(가로 자리·버튼 몫은 그대로)
                var lrt = label.rectTransform;
                lrt.anchorMin = new Vector2(lrt.anchorMin.x, 0f);
                lrt.anchorMax = new Vector2(lrt.anchorMax.x, 1f);
                lrt.sizeDelta = new Vector2(lrt.sizeDelta.x, 0f);
                lrt.anchoredPosition = new Vector2(lrt.anchoredPosition.x, 0f);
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

        /// <summary>버튼 글(번역은 부르는 쪽 — ServerCauseModel 등).</summary>
        internal static void SetButtonLabel(Button button, string text)
        {
            var t = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
            if (t == null) return;
            t.text = text;
            t.color = UiTheme.TextPrimary;
```
바꾼 뒤:
```csharp
        /// <summary>
        /// [관리 패널 열기] — 창 제목 → 포트 → 브라우저(RuntimeRows.OpenPanel — 열기는 GameManager에서 돌아 탭을 닫아도 끝까지 간다, C4a 검토 후속). 창도 포트도 없으면
        /// 꺼져 있음 줄을 보인다(그사이 탭을 닫았으면 다시 열 때 OnEnable이 접는다).
        /// </summary>
        void OnOpenPanel()
        {
            // 배경 찾기(5초 간격) 중에 눌러도 받는다 — 열기가 그 찾기를 기다린다(C3 검토 후속 I1). 막는 것은 열기 중일 때뿐(RuntimeRows.OpenPanel이 본다)
            if (!isActiveAndEnabled) return;
            RuntimeRows.OpenPanel(outcome =>
            {
                if (_noteRow != null) _noteRow.gameObject.SetActive(outcome == PanelOpenOutcome.NotRunning);
            });
```

캐릭터 탭 안내 줄·그래픽 탭 '직접 설정' 안내·숨긴 값 알림(같은 복제 — 라벨 늘리기)·'고급 설정 보기' 스위치(견본 찾기):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/CharacterServerHint.cs` — «// 줄은 자비스 탭의 비활성 RowTemplate(라벨 + 버튼)을 복»:

바꾸기 전:
```csharp
// 줄은 자비스 탭의 비활성 RowTemplate(라벨 + 버튼)을 복제해(ServerStatusExtras.CloneRow) 캐릭터 페이지 Content 맨 위에 둔다 — 카드가 아니다(이름 앞붙이
// SettingLevels.RuntimeRowPrefix — 베이커 순서 검사·기동 자가 점검·표지 없는 줄 찾기 밖, 어느 보기에서나 보이는 기본 줄). 관리 패널 찾기는 버튼을 눌렀을 때만
// 한다(스펙 §8-4 '늘 돌지 않는다'). 글은 캐릭터 페이지가 보이는 동안 0.5초마다 서버 주소(이 컴퓨터·다른 PC)를 따라간다. 보이고 숨기는 것은 SetActive만.
```
바꾼 뒤:
```csharp
// 줄은 자비스 탭의 비활성 RowTemplate(라벨 + 버튼)을 복제해(공용 도우미 RuntimeRows — C4a 검토 후속) 캐릭터 페이지 Content 맨 위에 둔다 — 카드가 아니다(이름 앞붙이
// SettingLevels.RuntimeRowPrefix — 베이커 순서 검사·기동 자가 점검·표지 없는 줄 찾기 밖, 어느 보기에서나 보이는 기본 줄). 관리 패널 찾기는 버튼을 눌렀을 때만
// 한다(스펙 §8-4 '늘 돌지 않는다' — 열기는 RuntimeRows.OpenPanel이 GameManager에서 돌려 탭을 닫아도 끝까지 간다, C4a 검토 후속). 글은 캐릭터 페이지가 보이는
// 동안 0.5초마다 서버 주소(이 컴퓨터·다른 PC)를 따라간다. 보이고 숨기는 것은 SetActive만.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/CharacterServerHint.cs` — «var template = settingRt != null»:

바꾸기 전:
```csharp
            var template = settingRt != null
                ? settingRt.Find("ContentArea/Jarvis/Viewport/Content/Card/" + JarvisTabNames.RowTemplate) as RectTransform
                : null;
```
바꾼 뒤:
```csharp
            var template = RuntimeRows.RowTemplate(settingRt);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/CharacterServerHint.cs` — «ServerStatusExtras.CloneRow(content, tem»:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
            RuntimeRows.CloneRow(content, template, RowName, 0, out _text, out _open);
            _noteRow = RuntimeRows.CloneRow(content, template, NoteRowName, 1, out var noteText, out var guideButton);
            if (_text == null || _open == null || noteText == null || guideButton == null)
            {
                Debug.LogWarning("[SettingsView] 캐릭터 탭 안내 줄 결손(자비스 RowTemplate의 Label·버튼)");
                return false;
            }
            RuntimeRows.SetButtonLabel(_open, ServerCauseModel.ActionLabel(CauseAction.OpenPanel));
            _open.onClick.AddListener(OnOpenPanel);
            noteText.text = ServerCauseModel.PanelNotRunning;
            RuntimeRows.SetButtonLabel(guideButton, ServerCauseModel.LinkLabel(CauseLink.InstallServer));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/CharacterServerHint.cs` — `OnOpenPanel` 근처:

바꾸기 전:
```csharp
        /// <summary>[관리 패널 열기] — 창 제목 → 포트 → 브라우저(다른 창을 띄우기 직전 메인 창의 최상위를 내린다). 창도 포트도 없으면 꺼져 있음 줄을 보인다.</summary>
        void OnOpenPanel()
        {
            if (ControlPanelFinder.Opening || !isActiveAndEnabled) return;   // 배경 찾기 중에도 받는다 — 열기가 그 찾기를 기다린다
            StartCoroutine(ControlPanelFinder.Open(ExternalLinks.BeforeExternalWindow, outcome =>
            {
                if (_noteRow != null) _noteRow.gameObject.SetActive(outcome == PanelOpenOutcome.NotRunning);
            }));
```
바꾼 뒤:
```csharp
        /// <summary>
        /// [관리 패널 열기] — 창 제목 → 포트 → 브라우저(RuntimeRows.OpenPanel — 열기는 GameManager에서 돌아 탭을 닫아도 끝까지 간다, C4a 검토 후속). 창도 포트도 없으면
        /// 꺼져 있음 줄을 보인다(그사이 탭을 닫았으면 다시 열 때 OnEnable이 접는다).
        /// </summary>
        void OnOpenPanel()
        {
            if (!isActiveAndEnabled) return;   // 막는 것은 열기 중일 때뿐(RuntimeRows.OpenPanel이 본다) — 배경 찾기 중에도 받는다
            RuntimeRows.OpenPanel(outcome =>
            {
                if (_noteRow != null) _noteRow.gameObject.SetActive(outcome == PanelOpenOutcome.NotRunning);
            });
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GraphicsCustomNotes.cs` — «// 줄은 자비스 탭의 비활성 RowTemplate 복제(ServerSt»:

바꾸기 전:
```csharp
// 줄은 자비스 탭의 비활성 RowTemplate 복제(ServerStatusExtras.CloneRow) — 카드 안 런타임 줄(이름 앞붙이 SettingLevels.RuntimeRowPrefix — 기동 자가 점검·표지 없는 줄
```
바꾼 뒤:
```csharp
// 줄은 자비스 탭의 비활성 RowTemplate 복제(공용 도우미 RuntimeRows — C4a 검토 후속) — 카드 안 런타임 줄(이름 앞붙이 SettingLevels.RuntimeRowPrefix — 기동 자가 점검·표지 없는 줄
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GraphicsCustomNotes.cs` — «var template = settingRt != null»:

바꾸기 전:
```csharp
            var template = settingRt != null
                ? settingRt.Find("ContentArea/Jarvis/Viewport/Content/Card/" + JarvisTabNames.RowTemplate) as RectTransform
                : null;
```
바꾼 뒤:
```csharp
            var template = RuntimeRows.RowTemplate(settingRt);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GraphicsCustomNotes.cs` — «_hint = ServerStatusExtras.CloneRow(card»:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
            _hint = RuntimeRows.CloneRow(card, template, HintRowName, at, out var hintText, out var showButton);
            _note = RuntimeRows.CloneRow(card, template, NoteRowName, at + 1, out var noteText, out var switchButton);
            if (hintText == null || showButton == null || noteText == null || switchButton == null)
            {
                Debug.LogWarning("[SettingsView] 그래픽 탭 '직접 설정' 안내 결손(자비스 RowTemplate의 Label·버튼)");
                return false;
            }
            hintText.text = Loc.T(HintText);
            RuntimeRows.SetButtonLabel(showButton, Loc.T(HiddenValuesNotice.ShowLabel));
            showButton.onClick.AddListener(OnShowDetails);
            noteText.text = Loc.T(NoteText);
            RuntimeRows.SetButtonLabel(switchButton, Loc.T(SwitchLabel));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs` — «// 아니다(이름 앞붙이 SettingLevels.RuntimeRowPr»:

바꾸기 전:
```csharp
// 아니다(이름 앞붙이 SettingLevels.RuntimeRowPrefix — 베이커 순서 검사·기동 자가 점검 밖). 컴포넌트는 페이지(ContentArea/<페이지>)에 붙어 그 페이지가 보이는
```
바꾼 뒤:
```csharp
// 아니다(이름 앞붙이 SettingLevels.RuntimeRowPrefix — 베이커 순서 검사·기동 자가 점검 밖, 견본 찾기·복제·버튼 글은 공용 도우미 RuntimeRows — 두 줄 글이 잘리지 않게
// 라벨을 줄 높이로 늘린다, C4a 검토 후속). 컴포넌트는 페이지(ContentArea/<페이지>)에 붙어 그 페이지가 보이는
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs` — `RefreshInterval` 근처:

바꾸기 전:
```csharp
        const float RefreshInterval = 0.5f;   // 페이지가 보이는 동안 다시 세는 간격(초)
        const float FlashSeconds = 1.5f;      // [보기] 뒤 첫 칸을 강조하는 시간(초)
        const float RowHeight = 44f;          // 알림 줄 높이(px) — 글이 두 줄까지

        string _page;
```
바꾼 뒤:
```csharp
        const float RefreshInterval = 0.5f;   // 페이지가 보이는 동안 다시 세는 간격(초)
        const float FlashSeconds = 1.5f;      // [보기] 뒤 첫 칸을 강조하는 시간(초)

        string _page;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs` — `InstallAll` 근처:

바꾸기 전:
```csharp
        /// RowTemplate(라벨 + 버튼)을 복제한다. 만든 페이지 수를 돌려준다(템플릿이 없으면 0과 경고 한 줄).
        /// </summary>
        public static int InstallAll(RectTransform settingRt)
        {
            var template = settingRt != null
                ? settingRt.Find("ContentArea/Jarvis/Viewport/Content/Card/" + JarvisTabNames.RowTemplate) as RectTransform
                : null;
```
바꾼 뒤:
```csharp
        /// RowTemplate(라벨 + 버튼)을 복제한다(RuntimeRows). 만든 페이지 수를 돌려준다(템플릿이 없으면 0과 경고 한 줄).
        /// </summary>
        public static int InstallAll(RectTransform settingRt)
        {
            var template = RuntimeRows.RowTemplate(settingRt);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs` — «var existing = content.Find(RowName) as »:

바꾸기 전:
```csharp
            var existing = content.Find(RowName) as RectTransform;
            _row = existing != null ? existing : (RectTransform)Instantiate(template.gameObject, content, false).transform;   // 템플릿이 비활성이라 복제본도 비활성
            _row.name = RowName;
            _row.SetSiblingIndex(SiblingIndexFor(content, _row));
            if (!_row.TryGetComponent(out LayoutElement le)) le = _row.gameObject.AddComponent<LayoutElement>();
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
```
바꾼 뒤:
```csharp
            // 다른 런타임 줄과 같은 복제(라벨을 줄 높이로 늘린 두 줄 글 — 전에는 이 줄만 늘리지 않아 두 줄 글이 첫 줄 끝에서 말줄임이 됐다, C4a 검토 후속).
            // 맨 뒤에 만든 뒤 페이지 맨 아래 자리로 옮긴다(자리는 줄 자신을 빼고 센다)
            _row = RuntimeRows.CloneRow(content, template, RowName, content.childCount, out _text, out var button);
            _row.SetSiblingIndex(SiblingIndexFor(content, _row));
            if (button == null || _text == null) { Debug.LogWarning("[SettingsView] 숨긴 값 알림 줄 결손 — " + page); return false; }
            RuntimeRows.SetButtonLabel(button, Loc.T(ShowLabel));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AdvancedViewSwitch.cs` — «// 자비스 탭의 비활성 ToggleTemplate(라벨 + 스위치 — »:

바꾸기 전:
```csharp
// 자비스 탭의 비활성 ToggleTemplate(라벨 + 스위치 — 자비스 행과 같은 모양)을 복제해 NavRail 아래쪽에 붙인다. 자리·높이는 Layout/NavRailMetrics
```
바꾼 뒤:
```csharp
// 자비스 탭의 비활성 ToggleTemplate(라벨 + 스위치 — 자비스 행과 같은 모양, 찾기는 공용 도우미 RuntimeRows — C4a 검토 후속)을 복제해 NavRail 아래쪽에 붙인다. 자리·높이는 Layout/NavRailMetrics
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AdvancedViewSwitch.cs` — «var template = settingRt != null»:

바꾸기 전:
```csharp
            var template = settingRt != null
                ? settingRt.Find("ContentArea/Jarvis/Viewport/Content/Card/" + JarvisTabNames.ToggleTemplate) as RectTransform
                : null;
```
바꾼 뒤:
```csharp
            var template = RuntimeRows.ToggleTemplate(settingRt);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AdvancedViewSwitch.cs` — «var label = rt.Find(JarvisTabNames.Label»:

바꾸기 전:
```csharp
            var label = rt.Find(JarvisTabNames.Label)?.GetComponent<TMP_Text>();
```
바꾼 뒤:
```csharp
            var label = rt.Find(OpenMascotAI.Settings.RowTemplateSource.Label)?.GetComponent<TMP_Text>();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AdvancedViewSwitch.cs` — «var track = rt.Find("SwitchTrack") as Re»:

바꾸기 전:
```csharp
            var track = rt.Find("SwitchTrack") as RectTransform;
```
바꾼 뒤:
```csharp
            var track = rt.Find(OpenMascotAI.Settings.RowTemplateSource.SwitchTrack) as RectTransform;
```

- [ ] **Step 15: 테스트 통과 확인, 남은 하드코딩 경로 찾기**

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.RowTemplateSceneTests|OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Settings.Tests.SettingLevelsTests", "-testResults", "$Proj\Logs\c4b_t0b.xml", "-logFile", "$Proj\Logs\c4b_t0b.log")
Read-TestRun "$Proj\Logs\c4b_t0b.xml"
Show-CompileErrors "$Proj\Logs\c4b_t0b.log"
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
Get-ChildItem OpenMascotAI_Client/Assets/Scripts/OpenMascotAI -Recurse -Filter *.cs | Where-Object { $_.FullName -notmatch '\\Editor\\' } | Select-String -Pattern 'Jarvis/Viewport/Content/Card|ServerStatusExtras\.(CloneRow|SetButtonLabel)' | ForEach-Object { "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
```

Expected: `total=57 passed=57 failed=0`(RowTemplateScene 2 + SettingsLayoutSpec 25 + SettingLevels 30), `error CS` 없음(다섯 기능이 도우미로 컴파일된다); pytest `P+3 passed, S skipped`(새 원문 읽기 셋); 찾기는 한 줄만 — `…\Settings\RowTemplateSource.cs`의 `CardPath` 선언(런타임 코드에서 견본 경로는 이제 그 한 곳에만 있다; 에디터 폴더의 옛 행·탭 베이커 — 재실행 금지 — 는 씬을 처음 구울 때의 경로라 보지 않는다).

- [ ] **Step 16: 번역 표·게이트, 커밋(0b)**

```powershell
& $PY scripts/i18n/i18n_scan.py sync
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: +0 −0 → 993개`(이 커밋은 화면 글을 바꾸지 않는다), `[]`, `OK`, `위반 174건 · 기준치 171건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`.

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/RowTemplateSource.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/RowTemplateSource.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/RuntimeRows.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/RuntimeRows.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/ServerStatusExtras.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/HiddenValuesNotice.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/CharacterServerHint.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/GraphicsCustomNotes.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/AdvancedViewSwitch.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/RowTemplateSceneTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/RowTemplateSceneTests.cs.meta scripts/ui/test_client_panel_open_gate.py
git status --short
git commit -m "refactor(client): 설정 창 런타임 줄 견본을 한 곳에서 — 자리는 Settings/RowTemplateSource(자비스 탭 카드의 RowTemplate·ToggleTemplate), 찾기·복제(라벨 늘리기)·버튼 글은 GUI/SettingsUi/RuntimeRows, 다섯 기능(서버 연결 탭 상태 카드·숨긴 값 알림·캐릭터 탭 안내 줄·그래픽 탭 '직접 설정' 안내·'고급 설정 보기' 스위치)이 그것만 부른다 — 숨긴 값 알림도 두 줄 글, EditMode 견본 장면 테스트(RowTemplateSceneTests), [관리 패널 열기]는 GameManager에서 돌려 탭을 닫아도 끝까지 간다(RuntimeRows.OpenPanel), C3 I1 지킴 원문 읽기 테스트(scripts/ui/test_client_panel_open_gate.py) — C4a 검토 후속 중요 2·작은 1·작은 5·작은 6, 캐릭터 앱 C4b Task 0

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다.

#### 0c — 시작 화면이 원인 화면을 떠날 때 일련번호, 영어 캐릭터 탭 안내(한 키·다른 PC면 줄 너비), 넘겨받기 기다림(C4a 검토 작은 2·작은 7·잔손질)

시작 화면은 원인 화면을 보일 때만 일련번호를 늘려, [관리 패널 열기]를 누른 뒤 자동 진행·[다시 시도]로 화면을 떠나 원인 화면이 아닌 단계로 가면 늦게 온 결과가 그 화면에서 최상위를 내릴 수 있었다 — 떠날 때도 늘린다(`LeaveCauseScreen` — 두 자리). 캐릭터 탭 안내 줄의 다른 PC 글은 두 문장을 서버 연결 탭의 둘째 문장과 같은 키로 이어 붙여 영어가 "…You can change it…"이었다 — 두 문장을 한 키로(한국어는 그대로, 영어 "…You can change them…"). 그 영어 두 문장은 견본 라벨 폭(오른쪽에 [관리 패널 열기] 자리를 둔 폭)에서 세 줄이라 둘째 줄 끝에서 말줄임이 되어 서버 PC 주소가 가렸다(이 계획의 무거운 확인 캡처) — 다른 PC일 때는 버튼이 숨으니 라벨이 줄 너비를 다 쓰게 한다(`CharacterServerHint.FitLabel` — 이 컴퓨터면 견본 폭 그대로; 줄 높이는 두 줄 그대로). 잠긴 채 넘겨받기를 기다리는 동안 기다림 하나를 되풀이해 쓴다.

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs`, `…/Intro/Model/ServerCause.cs`, `…/GUI/SettingsUi/CharacterServerHint.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.Handoff.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구)

- [ ] **Step 17: 일련번호·안내 키·안내 줄 폭·기다림**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «/// <summary>원인 화면 일련번호 — 늦게 깬 검사용 코루틴이 »:

바꾸기 전:
```csharp
        /// <summary>원인 화면 일련번호 — 늦게 깬 검사용 코루틴이 바뀐 화면을 건드리지 않게.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 원인 화면 일련번호 — 원인 화면을 보일 때(ShowCauseScreen)와 떠날 때(LeaveCauseScreen) 늘린다. 늦게 깬 검사용 코루틴·[관리 패널 열기]의 늦은 결과(최상위
        /// 내리기·꺼져 있음 줄)가 바뀐 화면이나 떠난 화면을 건드리지 않게(C4a 검토 후속 — 전에는 떠날 때 늘리지 않아 다음 단계 화면에서 최상위를 내릴 수 있었다).
        /// </summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «_screen = null;»:

바꾸기 전:
```csharp
                        _screen = null;
```
바꾼 뒤:
```csharp
                        LeaveCauseScreen();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — `LeaveCauseScreen` 근처:

바꾸기 전:
```csharp
            view.SetContinueLabel(continueLabel);
        }
```
바꾼 뒤:
```csharp
            view.SetContinueLabel(continueLabel);
        }

        /// <summary>
        /// 원인 화면(서버 실패·켜는 중)을 떠난다 — 원인을 비우고 일련번호를 늘려, 그 화면에 걸린 늦은 결과(검사용 코루틴·[관리 패널 열기]의 최상위 내리기와 꺼져 있음 줄)가
        /// 다음 화면에 앉지 않게 한다(C4a 검토 후속).
        /// </summary>
        private void LeaveCauseScreen()
        {
            _screen = null;
            _screenSerial++;
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «/// 누른 화면의 일련번호를 잡아 두고, 찾는 사이 화면이 바뀌었으면(»:

바꾸기 전:
```csharp
        /// 누른 화면의 일련번호를 잡아 두고, 찾는 사이 화면이 바뀌었으면(다시 시도·자동 진행·켜는 중 끝) 최상위 내리기와 안내 줄을 건너뛴다(C3 검토 후속 M4 — 늦은 결과가
        /// 다음 화면에 앉았다). 창·브라우저는 그대로 연다(누른 일이다).
```
바꾼 뒤:
```csharp
        /// 누른 화면의 일련번호를 잡아 두고, 찾는 사이 화면이 바뀌거나 떠났으면(다시 시도·자동 진행·켜는 중 끝 — 떠날 때도 번호가 늘어난다, LeaveCauseScreen) 최상위
        /// 내리기와 안내 줄을 건너뛴다(C3 검토 후속 M4 — 늦은 결과가 다음 화면에 앉았다, C4a 검토 후속 — 떠난 화면도). 창·브라우저는 그대로 연다(누른 일이다).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs` — «_screen = null;   // 켜는 중 화면을 떠났다 — 원인별 »:

바꾸기 전:
```csharp
                _screen = null;   // 켜는 중 화면을 떠났다 — 원인별 버튼은 다음 원인 화면이 다시 정한다
```
바꾼 뒤:
```csharp
                LeaveCauseScreen();   // 켜는 중 화면을 떠났다 — 원인별 버튼은 다음 원인 화면이 다시 정한다
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs` — `CharacterTabRemoteHint` 근처:

바꾸기 전:
```csharp
        /// <summary>캐릭터 탭 안내 줄 — 서버가 다른 PC일 때(버튼 없이 두 문장: 안내 + 그 PC의 관리 패널).</summary>
        public static string CharacterTabRemoteHint(string address) => CharacterTabHint + " " + RemotePanelHint(address);
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 캐릭터 탭 안내 줄 — 서버가 다른 PC일 때(버튼 없이 두 문장: 안내 + 그 PC의 관리 패널). 두 문장을 한 번역 키로 둔다 — 서버 연결 탭의 같은 둘째 문장
        /// (RemotePanelHint)과 따로 번역해 영어가 앞 문장의 셋(이름·성격·목소리)을 "them"으로 받게(C4a 검토 후속 — 전에는 "…You can change it…"였다).
        /// </summary>
        public static string CharacterTabRemoteHint(string address)
            => Loc.F("이름·성격·목소리는 서버에서 정해요. 서버 PC({0})의 관리 패널에서 바꿀 수 있어요.", (address ?? "").Trim());
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/CharacterServerHint.cs` — «// 동안 0.5초마다 서버 주소(이 컴퓨터·다른 PC)를 따라간다. 보»:

바꾸기 전:
```csharp
// 동안 0.5초마다 서버 주소(이 컴퓨터·다른 PC)를 따라간다. 보이고 숨기는 것은 SetActive만.
```
바꾼 뒤:
```csharp
// 동안 0.5초마다 서버 주소(이 컴퓨터·다른 PC)를 따라간다 — 다른 PC면 버튼이 숨으니 라벨이 줄 너비를 다 쓴다(영어 두 문장이 두 줄 안에 들고 주소가
// 말줄임에 가리지 않게, C4b 확인 2026-10-22). 보이고 숨기는 것은 SetActive만.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/CharacterServerHint.cs` — «RectTransform _noteRow;»:

바꾸기 전:
```csharp
        RectTransform _noteRow;
        float _next;
```
바꾼 뒤:
```csharp
        RectTransform _noteRow;
        float _labelWidthWithButton;   // 견본 라벨의 가로 크기 차(오른쪽 버튼 자리를 뺀 폭) — 이 컴퓨터일 때 그대로 쓴다
        float _next;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/CharacterServerHint.cs` — «}»:

바꾸기 전:
```csharp
            }
            RuntimeRows.SetButtonLabel(_open, ServerCauseModel.ActionLabel(CauseAction.OpenPanel));
```
바꾼 뒤:
```csharp
            }
            var templateLabel = template.Find(RowTemplateSource.Label) as RectTransform;   // 복제한 줄의 라벨은 다른 PC일 때 폭이 바뀌므로 견본에서 읽는다
            _labelWidthWithButton = templateLabel != null ? templateLabel.sizeDelta.x : _text.rectTransform.sizeDelta.x;
            RuntimeRows.SetButtonLabel(_open, ServerCauseModel.ActionLabel(CauseAction.OpenPanel));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/CharacterServerHint.cs` — `FitLabel` 근처:

바꾸기 전:
```csharp
            if ((!local || _server.IsConnected) && _noteRow != null && _noteRow.gameObject.activeSelf) _noteRow.gameObject.SetActive(false);   // 다른 PC거나 붙었다
```
바꾼 뒤:
```csharp
            FitLabel(local);
            if ((!local || _server.IsConnected) && _noteRow != null && _noteRow.gameObject.activeSelf) _noteRow.gameObject.SetActive(false);   // 다른 PC거나 붙었다
        }

        /// <summary>
        /// 라벨 폭 — 버튼이 보이면(이 컴퓨터) 견본 그대로(오른쪽은 [관리 패널 열기] 자리), 숨으면(다른 PC) 줄 너비를 다 쓴다(오른쪽 여백 = 왼쪽 여백). 영어 두 문장
        /// "…You can change them in the control panel on the server PC (주소)."가 견본 폭에서는 세 줄이라 둘째 줄 끝에서 말줄임이 되어 주소가 가렸다
        /// (2026-10-22 실빌드 캡처) — 줄 높이는 그대로 두 줄.
        /// </summary>
        void FitLabel(bool buttonShown)
        {
            if (_text == null) return;
            var rt = _text.rectTransform;
            float width = buttonShown ? _labelWidthWithButton : -2f * rt.anchoredPosition.x;
            if (!Mathf.Approximately(rt.sizeDelta.x, width)) rt.sizeDelta = new Vector2(width, rt.sizeDelta.y);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Handoff.cs` — «while (IsLocked())»:

바꾸기 전:
```csharp
                while (IsLocked())
                {
                    yield return new WaitForSecondsRealtime(LockPollSec);
```
바꾼 뒤:
```csharp
                var poll = new WaitForSecondsRealtime(LockPollSec);   // 기다림 하나를 되풀이해 쓴다(0.5초마다 새로 만들지 않게 — C4a 검토 후속; 끝나면 스스로 다시 맞춰진다)
                while (IsLocked())
                {
                    yield return poll;
```

- [ ] **Step 18: 컴파일 확인**

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Intro.Tests.ServerCauseTests|OpenMascotAI.Intro.Tests.IntroFlowModelTests", "-testResults", "$Proj\Logs\c4b_t0c.xml", "-logFile", "$Proj\Logs\c4b_t0c.log")
Read-TestRun "$Proj\Logs\c4b_t0c.xml"
Show-CompileErrors "$Proj\Logs\c4b_t0c.log"
```

Expected: `total=128 passed=128 failed=0`(ServerCause 48 + IntroFlowModel 80 — 캐릭터 탭 안내 줄의 한국어는 그대로라 C4a 테스트가 그대로 통과한다), `error CS` 없음(시작 화면·캐릭터 탭 안내 줄·넘겨받기가 컴파일된다).

- [ ] **Step 19: 번역 표 — `sync` 한 번, 채움 하나, 게이트**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +1 −0 → 994개`, `web: +0 −0 → 1702개` — 더한 것은 두 문장을 이은 키 하나(두 문장 각각의 키는 캐릭터 탭 첫 줄·서버 연결 탭이 계속 써서 남는다).

채움 `fill_c4b_t0c_client.json`

```json
{
 "이름·성격·목소리는 서버에서 정해요. 서버 PC({0})의 관리 패널에서 바꿀 수 있어요.": "The name, personality and voice are set on the server. You can change them in the control panel on the server PC ({0})."
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c4b_t0c_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 1개 채움`, `[]`, `OK`, `위반 174건 · 기준치 171건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`.

- [ ] **Step 20: 커밋(0c)**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ServerCause.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/CharacterServerHint.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Handoff.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json
git status --short
git commit -m "fix(client): 시작 화면은 원인 화면을 떠날 때도 일련번호를 늘린다(LeaveCauseScreen — 늦게 온 [관리 패널 열기] 결과가 다음 화면에서 최상위를 내리지 않게), 캐릭터 탭 다른 PC 안내는 두 문장을 한 번역 키로(영어 '…You can change them…')·버튼이 숨으니 라벨이 줄 너비를 다 쓴다(영어 두 문장이 두 줄 안에 — 서버 PC 주소가 말줄임에 가리지 않게), 잠긴 채 넘겨받기를 기다리는 동안 기다림 하나를 되풀이해 쓴다, 번역 표 sync — C4a 검토 후속 작은 2·작은 7, 캐릭터 앱 C4b Task 0

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

#### Task 0 끝 확인 — 여기서 멈춰 검토를 받아도 된다

- [ ] **Step 21: EditMode 전체·게이트**

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c4b_t0_full.xml", "-logFile", "$Proj\Logs\c4b_t0_full.log")
Read-TestRun "$Proj\Logs\c4b_t0_full.xml"
Show-CompileErrors "$Proj\Logs\c4b_t0_full.log"
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
& $PY scripts/ui/check_client_copy.py
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider; Pop-Location
```

Expected: `total=B+7`(C4a 끝이 3517이면 3524), `failed=1`(Step 4와 같은 `OrtUnityEnvTest.GetOrtLibPathExists`만), `error CS` 없음; `P+3 passed, S skipped`; `위반 174건 · 기준치 171건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`; 관리 패널 정적 테스트 Step 5와 같은 수.

- [ ] **Step 22: Win64 빌드(스크래치 사본 → 스크래치 빌드 폴더)**

빌드 출력도 짧은 정션으로(IL2CPP 산출물 경로 260자). 확인용 빌드의 제품 이름은 `Sync-Scratch`가 사본에서만 `OpenMascotAI C4b Check`로 바꿔 둔다(exe 이름은 그대로 `OpenMascotAI.exe`).

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
Sync-Scratch
Select-String -Path "$Proj\ProjectSettings\ProjectSettings.asset" -Pattern "^  productName:"
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$Tmp\omac5b", "-logFile", "$Proj\Logs\c4b_t0_build.log") -TimeoutMin 60
Select-String -Path "$Proj\Logs\c4b_t0_build.log" -Pattern "\[PlayerBuild\]"
Show-CompileErrors "$Proj\Logs\c4b_t0_build.log"
Test-Path "<스크래치>\c4bbuild\OpenMascotAI_Data\StreamingAssets\Vad\silero_vad.onnx"
Select-String -Path "<스크래치>\c4bbuild\OpenMascotAI_Data\boot.config" -Pattern "^force-d3d11-bitblt-model" | ForEach-Object { $_.Line }
```

Expected: `productName: OpenMascotAI C4b Check`, `[PlayerBuild] Succeeded errors=0 …`, `error CS` 없음, `True`(빌드에 말 시작·끝 감지 파일이 들어 있다); 그 뒤 줄 `force-d3d11-bitblt-model=`(투명 창 전제 — 플립 모델이 아닌 비트블트 스왑체인. 없으면 확인용 빌드가 화면 전체를 검게 덮는다: 빌드 중 PC가 멈추면 `boot.config`가 크기만 남고 내용이 0이 될 수 있고, 증분 다시 빌드는 크기·시각이 같은 그 파일을 다시 쓰지 않는다 — 그때는 실빌드를 띄우지 말고 머리글의 'PC가 멈췄으면' 순서대로 사본을 지우고 빌드 폴더를 비운 뒤 이 Step을 처음부터 다시 한다). 빌드 폴더 `<스크래치>\c4bbuild`에 `OpenMascotAI.exe`가 있다.

- [ ] **Step 23: 실빌드 준비 — 확인, 변수**

먼저 확인한다: ① 사용자의 캐릭터 앱이 켜져 있지 않아야 한다 — `Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Select-Object Id, Path`에 `c4bbuild`가 아닌 경로가 보이면 멈추고 사용자에게 잠시 꺼 달라고 보고한다(사용자 앱을 대신 끄지 않는다). 다른 Unity(`Get-Process Unity`)가 돌고 있으면 끝날 때까지 기다린다. ② 스크래치 포트 47545·47990~47993을 다른 프로그램이 쓰지 않는다: `Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue`가 비어 있어야 한다(무엇이 있으면 멈추고 보고한다 — 그 프로그램을 끄지 않는다). 확인용 빌드는 서버 포트 47545(`c4brun.py`의 기본)·관리 패널 포트 47990~47993(`-panelports`)만 본다 — 사용자의 서버·관리 패널은 켜져 있어도 건드리지 않는다. 무인 확인은 아무것도 누르지 않는다(작업 환경 — [관리 패널 열기]·[처음 상태로 되돌리기]는 사용자 실측 점검표). 앱은 바탕화면 위에 1~2분씩 뜬다(누르지 않는다). `c4brun.py`는 매 실행 **투명 창**도 본다 — 띄우기 전과 메인 화면이 뜬 뒤(첫 `[DebugArgs] -settingstab … shown` 줄) 주 모니터 전체의 거의 검은 픽셀 비율(1/8로 줄여 채널 최댓값 < 12)을 재어 `투명 창 검사: 거의 검은 비율 띄우기 전 a → 메인 화면 b(+d, 기준 +0.25) — 통과` 줄을 찍고, 0.25 이상 오르면 그 실행을 실패로 한다(투명 창이 깨지면 앱이 주 모니터를 검게 덮는데 창 사각형 캡처로는 보이지 않는다 — 2026-10-22 이 계획의 확인 중 실제로 났다; 화면 그림은 저장하지 않고 비율만 쓴다). 실패하면 그 빌드로 더 띄우지 말고 `boot.config`(위 빌드 Step)부터 본다. 매 실행의 첫 `shown`은 시작 화면 원인 화면(`[IntroDump] intro/…` — 서버 꺼짐)이고, 30초 뒤 메인 화면이 뜬 다음 검사 인자가 돈다.

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $B = "<스크래치>\c4bbuild"; $O = "<스크래치>\c4bout"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$PP = @("-panelports", "47990-47993")
$FIVE = @("[SettingsView] 서버 연결 탭 상태 카드 — 관리 패널 줄·'▸ 자세히' 설치", "[SettingsView] 숨긴 값 알림 줄", "[SettingsView] 캐릭터 탭 안내 줄 설치(ViewRow_ServerHint)", "[SettingsView] 그래픽 탭 '직접 설정' 안내 두 줄 설치", "[SettingsView] '고급 설정 보기' 스위치 설치")
$FIVEBAD = @("자비스 RowTemplate 없음", "자비스 RowTemplate의 Label·버튼", "덧붙임 생략", "안내 줄 생략", "'직접 설정' 안내 생략", "숨긴 값 알림 줄 결손", "스위치를 만들 수 없음", "템플릿에 Toggle 없음")
```

`$FIVE`는 견본을 복제하는 다섯 기능의 설치 줄, `$FIVEBAD`는 견본을 못 찾거나 결손일 때의 경고 조각이다(0b — 이 다섯이 C4b의 자비스 탭 고침 뒤에도 있는지 Task 5가 같은 목록으로 본다).

- [ ] **Step 24: 실빌드 — C4a 검토 후속**

```powershell
$TT = "$O\t0"
& $PY "<스크래치>\c4brun.py" $B $TT five_ko --shots --expect 5 --seconds 150 --log-has @FIVE --log-lacks @FIVEBAD -- -uitextdump "$TT\five_ko.json" @PP -settingstab "Live2D,Graphic,Server,Jarvis" -settingstabdelay 10 -settingstabstep 2.5
& $PY "<스크래치>\c4bcheck.py" $R "$TT\five_ko.json" --where-has "settings/Menu=이름·성격·목소리는 서버에서 정해요." "settings/Menu=관리 패널 열기" "settings/Monitoring=서버 켜기·끄기와 서버 설정은 관리 패널에서 해요." "settings/Jarvis=고급 설정에서 바꾼 값이"
& $PY "<스크래치>\c4brun.py" $B $TT hv_ko --shots --set jarvis.allowWeb=false --set jarvis.showInLog=false --set jarvis.maxCalls=6 --set jarvis.fileIndexAllDrives=true --expect 2 --seconds 150 --log-has @FIVE -- -uitextdump "$TT\hv_ko.json" @PP -settingstab "Jarvisb" -settingstabdelay 10
& $PY "<스크래치>\c4bcheck.py" $R "$TT\hv_ko.json" --where-has "settings/Jarvis=고급 설정에서 바꾼 값이 5개 있어요 (도구 허용, 실행 기록 남기기, 한도, 파일 색인)"
& $PY "<스크래치>\c4brun.py" $B $TT hv_en --shots --set jarvis.allowWeb=false --set jarvis.showInLog=false --set jarvis.maxCalls=6 --set jarvis.fileIndexAllDrives=true --expect 2 --seconds 150 -- -uilang en -uitextdump "$TT\hv_en.json" @PP -settingstab "Jarvisb" -settingstabdelay 10
& $PY "<스크래치>\c4brun.py" $B $TT remote_en --shots --set server.ip=s:192.0.2.1 --expect 2 --seconds 150 -- -uilang en -uitextdump "$TT\remote_en.json" @PP -settingstab "Live2D" -settingstabdelay 10
& $PY "<스크래치>\c4bcheck.py" $R "$TT\remote_en.json" --where-has "settings/Menu=The name, personality and voice are set on the server. You can change them in the control panel on the server PC (192.0.2.1)."
```

Expected: 모든 실행의 `투명 창 검사` 줄이 `통과`(오름 +0.25 미만)이고, 네 실행 모두 `Exception 줄 0개`·종료 코드 0, c4bcheck 셋 모두 종료 코드 0. `five_ko` — `shown 5개`(시작 화면 + 캐릭터·그래픽·서버 연결·자비스 탭), 로그에 다섯 기능의 설치 줄이 모두 있고 견본 경고가 없다(공용 도우미가 견본을 찾았다), 캐릭터 탭 안내 줄·서버 연결 탭 관리 패널 줄·자비스 탭 숨긴 값 알림(확인용 설정이 파일 색인을 꺼 둔다)이 있다. `hv_ko`·`hv_en` — `shown 2개`(시작 화면 + 자비스 탭 맨 아래), 숨긴 값 알림이 다섯 값·이름 넷을 말한다(확인용 설정이 끈 파일 색인 + 바꾼 넷 — 캐릭터 말투(LoRA) 끔은 옛 기본값이라 세지 않는다, HiddenValues.IsLegacyDefault): 그림(`hv_ko_02_settingstab_Jarvisb.png`·`hv_en_…`)에서 그 줄이 두 줄로 감겨 끝까지 보이고 [보기]와 겹치지 않는다(전에는 이 줄만 라벨을 늘리지 않아 첫 줄 끝에서 "…"였다 — 작은 1; 영어는 더 길다). `remote_en` — `shown 2개`, 다른 PC 안내의 영어가 "…You can change them…"(작은 7)이고, 그림(`remote_en_02_settingstab_Live2D.png`)에서 두 문장이 두 줄 안에 주소 "(192.0.2.1)."까지 끝까지 보인다(버튼이 숨은 줄의 라벨이 줄 너비를 쓴다 — 전에는 둘째 줄이 "…on the serve…"에서 말줄임).

캐릭터를 하나도 불러오지 못한 화면(중요 1) — 확인용 빌드 폴더의 기본 캐릭터 사본(`<스크래치>\c4bbuild\Characters\Lucia` — 앞 실행이 앱에 든 원본에서 만들었다; 사용자 앱의 캐릭터가 아니다)의 moc3 이름을 잠시 바꿔 부팅 로드가 실패하게 한 뒤 캐릭터 탭을 본다. 끝나면 그 사본 폴더를 지운다(다음 실행이 원본에서 다시 만든다):

```powershell
$moc = Get-ChildItem "$B\Characters\Lucia" -Filter *.moc3 | Select-Object -First 1
Rename-Item $moc.FullName ($moc.Name + ".off")
& $PY "<스크래치>\c4brun.py" $B $TT nochar_ko --shots --expect 2 --seconds 150 --log-has "캐릭터 없이 기동" -- -uitextdump "$TT\nochar_ko.json" @PP -settingstab "Live2D" -settingstabdelay 10
& $PY "<스크래치>\c4bcheck.py" $R "$TT\nochar_ko.json" --where-has "settings/Menu=처음 상태로 되돌리기" --absent "삭제"
Remove-Item "$B\Characters\Lucia" -Recurse
Test-Path "$B\Characters\Lucia"
```

Expected: `nochar_ko` — `투명 창 검사` `통과`, `shown 2개`, 로그에 "[CharacterHost] 기본 캐릭터 로드 실패 — 캐릭터 없이 기동" 줄(부팅 알림 "캐릭터를 불러오지 못했어요. 설정 창 '캐릭터' 탭에서 [처음 상태로 되돌리기]를 눌러 주세요."가 뜬다 — 누르지 않는다), c4bcheck 종료 코드 0 — 캐릭터 카드의 [삭제] 자리가 "처음 상태로 되돌리기"이고 "삭제" 버튼 글이 없다(전에는 빨간 [삭제]); 마지막 줄 `False`(사본 폴더를 지웠다). 실제로 눌러 되살아나는지는 사용자 실측 점검표 1.

- [ ] **Step 25: 실빌드 '전' 세트 — 소리·마이크·자비스 탭 글 쏟기·캡처(C4b 바꾸기 전)**

같은 빌드로 C4b가 바꿀 두 탭의 지금 모습을 남긴다(Task 0은 두 탭의 글을 바꾸지 않았다). 확인용 설정은 서버 포트 47545(아무도 듣지 않는다)라 시작 화면이 원인 화면 '서버가 꺼져 있어요'(C3 — L1)를 보이다 30초 뒤 스스로 넘어가고, 그 뒤 설정 창이 소리·마이크 탭(위·가운데·아래)·자비스 탭(위·가운데·아래)을 차례로 연다. `-settingstab`의 항목은 탭 이름(소리·마이크 = `Voice`, 자비스 = `Jarvis`) 뒤에 `m`(가운데로 스크롤)·`b`(맨 아래로)를 붙인 것이다.

```powershell
$TABS = @("-settingstab", "Voice,Voicem,Voiceb,Jarvis,Jarvism,Jarvisb", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$W = "$O\before"
& $PY "<스크래치>\c4brun.py" $B $W simple_ko --shots --expect 7 --seconds 150 -- -uitextdump "$W\simple_ko.json" @PP @TABS
& $PY "<스크래치>\c4brun.py" $B $W simple_en --shots --expect 7 --seconds 150 -- -uilang en -uitextdump "$W\simple_en.json" @PP @TABS
& $PY "<스크래치>\c4brun.py" $B $W adv_ko --shots --expect 7 --seconds 150 -- -uiview advanced -uitextdump "$W\adv_ko.json" @PP @TABS
foreach ($n in "simple_ko", "simple_en", "adv_ko") { & $PY "<스크래치>\c4bcheck.py" $R "$W\$n.json" --where settings/Voice settings/Jarvis }
```

Expected: 모든 실행의 `투명 창 검사` 줄이 `통과`(오름 +0.25 미만)이고, 세 실행 모두 `shown 7개`(시작 화면 1 + 설정 창 6)·`Exception 줄 0개`, c4bcheck 셋 모두 종료 코드 0(표지 없는 줄 0). 금지어 위반은 기준이라 실패로 세지 않는다 — 자리별 수를 보고에 적는다(이 두 탭의 실빌드 '전' 수 — 계획을 확인할 때 같은 빌드로 잰 것: 기본 보기 한국어 `settings/Voice` 1(파일이 있어도 보이는 빈 카드의 머리 'VAD 안내' — 규칙 `acronym`)·`settings/Jarvis` 3(켜기 안내 두 문장의 'LLM' 하나·'컨텍스트' 둘 — `acronym`·`context-ko`), 영어 `settings/Voice` 1·`settings/Jarvis` 4(같은 안내 — `acronym`·`context-en` 둘·`g-server-names-en` 'admin panel'); 고급 한국어 `settings/Voice` 1·`settings/Jarvis` 6(여기에 '캐릭터 말투' 구역의 'LoRA' 셋 — 고급은 검사 대상 아님)). 파일이 없는 화면의 '전'은 찍지 않는다 — 그 화면을 보려면 빌드의 파일을 지워야 하는데 그러면 시작 화면이 파일을 인터넷에서 내려받는다(`-vadmissing`은 이 계획이 더하는 인자라 이 빌드에는 없다). `<스크래치>\c4bout\before\`의 그림(`simple_ko_02_settingstab_Voice.png` 꼴 — 창 사각형만)은 Task 6에서 '후'와 나란히 본다.

- [ ] **Step 26: 정리**

스크래치 빌드만 끈다(경로로 골라 사용자 앱을 끄지 않게):

```powershell
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c4bbuild*" } | Stop-Process
Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue
```

Expected: 마지막 줄이 비어 있다. 빌드 폴더의 확인용 `settings.json`은 Task 6 끝에 지운다. 손으로 눌러 봐야 하는 C4a 검토 후속(캐릭터가 없을 때 [처음 상태로 되돌리기]로 되살아나는지, [관리 패널 열기]를 누르고 곧바로 탭을 닫아도 열리는지, 시작 화면에서 [관리 패널 열기] 뒤 곧바로 [다시 시도])은 Task 6 Step 4의 사용자 실측 점검표 1~3(가져오기 실패 글은 4)에 있다. **여기까지가 Task 0이다** — C4a 검토 후속만 따로 내보내려면 이 상태에서 멈춘다.

---

### Task 1: 순수 쪽 문구·값 글·보임 규칙 — 소리·마이크 탭 문구 표, 엄격도 보기, 말 시작·끝 감지 파일 카드 보임, `-vadmissing`, 상태등 두 줄

화면에 붙이기 전에 엔진 없이 시험할 수 있는 것을 먼저 만든다(스펙 §10-4). ① 새 `Settings/SoundMicText`(스펙 §3-4·§5-2): 스피커·마이크 안내(관리 패널 화면 이름 '목소리·듣기'를 인자로 — C3의 `PanelScreens.VoiceListening`), '내 목소리만 듣기' 상태 줄(서버 답의 판정 `SpeakerCardButtons.Status` — 연결 없음·모델 없음·바뀜·등록됨·등록 안 됨; 모델이 없으면 등록 흔적이 있어도 받을 곳부터 말한다, 관리 패널 화면 이름 '내 목소리 인식 모델'·'다운로드'), 등록·보정 진행·결과(엄격도는 낱말 — 숫자는 고급 보기에서만 괄호로 덧붙인다)·실패(무슨 일인지 + 할 일 — 서버가 준 코드는 `SpeakerFlowNotice.Detail` "code: …"로 '▸ 자세히'에만), 등록 지우기 줄·버튼([지우기] — 문맥 '내 목소리 등록'), 마지막 판정 줄(고급), 안내, 말 시작·끝 감지 파일 '있음' 줄. `OpenMascotAI.Settings` 어셈블리는 `OpenMascotAI.Intro`를 참조하지 않으므로 관리 패널 화면 이름은 부르는 쪽(런타임)이 넘긴다. ② 엄격도 값 글 `SpeakerThresholdModel.Display(t, showNumber)` — 기본 보기 "보통", 고급 보기 "0.45 · 보통"(지금은 늘 숫자). ③ 말 시작·끝 감지 파일 카드의 보임 `SettingsViewRules.VoiceDetectionCardVisible(fileExists, advanced)` — 파일이 없으면 늘(받기 줄), 있으면 고급 보기에서만('있음' 줄). ④ 검사 인자 `-vadmissing`(`UiDebugArgs.VadMissing` — 값 없는 스위치, 대소문자 무시): 파일이 있어도 그 카드를 없는 화면으로 보인다(무인 글 쏟기·캡처용 — 파일·저장값은 그대로). ⑤ 상태등 풍선의 두 줄(`StatusLightLabels`) — '음성 감지 모델 없음' → '말 감지 파일 없음', '화자 확인 오류' → '내 목소리 확인 오류'. 순수 모델 글 내보내기(스펙 §10-1 가)에 소리·마이크 탭 문구를 더한다. 화면에 붙이는 것은 Task 3.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs` (+ `.meta`)
- Modify: `…/Settings/SpeakerThresholdModel.cs`, `…/Settings/SettingsViewRules.cs`, `…/Settings/UiDebugArgs.cs`, `…/Layout/StatusLightLabels.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs` (+ `.meta`), `…/Settings/SpeakerThresholdModelTests.cs`, `…/Settings/SettingsViewRulesTests.cs`, `…/Settings/UiDebugArgsTests.cs`, `…/Layout/StatusLightLabelsTests.cs`, `…/UiText/PureUiTextDumpTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/SoundMicTextTests.cs
// '소리·마이크' 탭 문구(Settings/SoundMicText — 캐릭터 앱 C4b, 스펙 2026-10-16 character-app-ui §3-4·§5-2): 상태 줄이 서버 응답을 따르고, 실패는 할 일 + 코드('▸ 자세히'),
// 엄격도는 기본 보기에서 낱말만·고급 보기에서 숫자도, 안내 줄이 관리 패널 화면 이름을 넣고, 옛 이름·기술 낱말·합니다체가 없는지 본다(한국어 — 번역은 문구 게이트).
// EN: Copy for the 'Sound & mic' tab — status follows the server reply, failures say what to do and keep the code for Details,
//     strictness is a word in the simple view and gets numbers in the advanced view, hints name the control-panel screen.
// ──────────────────────────────────────────────────────────────────────────────
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    public class SoundMicTextTests
    {
        const string Model = "내 목소리 인식 모델", Downloads = "다운로드", VoiceTab = "목소리·듣기";

        [Test]
        public void Status_FollowsTheServerReply()
        {
            Assert.That(SoundMicText.Status(null, Model, Downloads), Is.EqualTo("서버 연결 필요"));
            Assert.That(SoundMicText.Status(new SpeakerCardButtons.Status(ready: false, enrolled: true, stale: false), Model, Downloads),
                Is.EqualTo("서버에 '내 목소리 인식 모델'이 없어요. 관리 패널 '다운로드' 탭에서 받아 주세요."), "모델이 없으면 등록 흔적이 있어도 받을 곳부터");
            Assert.That(SoundMicText.Status(new SpeakerCardButtons.Status(ready: true, enrolled: true, stale: true), Model, Downloads),
                Is.EqualTo("다시 등록해 주세요 — 서버의 '내 목소리 인식 모델'이 바뀌었어요."));
            Assert.That(SoundMicText.Status(new SpeakerCardButtons.Status(ready: true, enrolled: true, stale: false), Model, Downloads),
                Is.EqualTo("등록됨 — 등록한 목소리에만 반응해요"));
            Assert.That(SoundMicText.Status(new SpeakerCardButtons.Status(ready: true, enrolled: false, stale: false), Model, Downloads),
                Is.EqualTo("등록 안 됨 — 모든 목소리에 반응해요"));
        }

        [Test]
        public void EnrollFailed_SaysWhatToDo_AndKeepsTheCodeForDetails()
        {
            var badFormat = SoundMicText.EnrollFailed("bad_format", Model, Downloads);
            Assert.That(badFormat.Text, Is.EqualTo("녹음이 제대로 되지 않았어요. 위 '마이크' 카드에서 장치를 확인해 주세요."), "옛 '사운드 탭'이 아니라 같은 탭의 '마이크' 카드");
            Assert.That(badFormat.Detail, Is.EqualTo("code: bad_format"));
            var noModel = SoundMicText.EnrollFailed("speaker_error", Model, Downloads);
            Assert.That(noModel.Text, Is.EqualTo(SoundMicText.ModelMissing(Model, Downloads)), "상태 줄과 같은 말");
            Assert.That(noModel.Detail, Is.EqualTo("code: speaker_error"));
            var other = SoundMicText.EnrollFailed("timeout", Model, Downloads);
            Assert.That(other.Text, Is.EqualTo("등록하지 못했어요. 잠시 뒤 다시 해 주세요."));
            Assert.That(other.Detail, Is.EqualTo("code: timeout"));
            Assert.That(SoundMicText.CalibrateFailed("busy").Detail, Is.EqualTo("code: busy"));
            Assert.That(SoundMicText.EnrollFailed(null, Model, Downloads).Detail, Is.Empty, "코드가 없으면 '▸ 자세히'를 보이지 않는다");
            Assert.That(SoundMicText.DetailOf("  "), Is.Empty);
        }

        [Test]
        public void Done_SaysTheStrictnessWord_AndNumbersOnlyInTheAdvancedView()
        {
            Assert.That(SoundMicText.EnrollDone(0.45f, showNumbers: false), Is.EqualTo("등록했어요 — 엄격도를 '보통'에 맞췄어요"));
            Assert.That(SoundMicText.EnrollDone(0.45f, showNumbers: true), Is.EqualTo("등록했어요 — 엄격도를 '보통'에 맞췄어요 (엄격도 0.45)"));
            Assert.That(SoundMicText.CalibrateDone(0.712f, 0.66f, showNumbers: false), Is.EqualTo("보정했어요 — 엄격도를 '높음'에 맞췄어요"));
            Assert.That(SoundMicText.CalibrateDone(0.712f, 0.66f, showNumbers: true), Is.EqualTo("보정했어요 — 엄격도를 '높음'에 맞췄어요 (유사도 0.71 · 엄격도 0.66)"));
            Assert.That(SoundMicText.EnrollDone(2f, showNumbers: true), Does.EndWith("(엄격도 0.80)"), "범위 밖 값은 잘라서 보인다");
        }

        [Test]
        public void Verdict_IsTheAdvancedNumberLine()
        {
            Assert.That(SoundMicText.VerdictNone, Is.EqualTo("마지막 판정 —"));
            Assert.That(SoundMicText.Verdict(0.7149f, accepted: true), Is.EqualTo("마지막 판정 0.71 · 통과"));
            Assert.That(SoundMicText.Verdict(0.2f, accepted: false), Is.EqualTo("마지막 판정 0.20 · 무시됨"));
        }

        [Test]
        public void Hints_NameTheControlPanelScreen()
        {
            Assert.That(SoundMicText.OutputHint(VoiceTab), Is.EqualTo("캐릭터 목소리는 서버에서 켜요(관리 패널 '목소리·듣기')."));
            Assert.That(SoundMicText.MicHint(VoiceTab), Is.EqualTo("말로 대화하려면 서버에서 음성 인식을 켜고(관리 패널 '목소리·듣기') 트레이 메뉴 '마이크'를 켜세요."));
            Assert.That(SoundMicText.RetryLimit(3), Is.EqualTo("3번 문장이 계속 잘 들리지 않았어요 — 조용한 곳에서 다시 등록해 주세요"));
        }

        [Test]
        public void Texts_HaveNoOldNamesTechWordsOrFormalEndings()
        {
            var texts = new[]
            {
                SoundMicText.OutputHint(VoiceTab), SoundMicText.MicHint(VoiceTab), SoundMicText.NotConnected, SoundMicText.Enrolled, SoundMicText.NotEnrolled,
                SoundMicText.ModelMissing(Model, Downloads), SoundMicText.Stale(Model), SoundMicText.DeleteRowLabel, SoundMicText.DeleteButton, SoundMicText.Hint,
                SoundMicText.Enrolling, SoundMicText.Calibrating, SoundMicText.EnrollDone(0.5f, false), SoundMicText.CalibrateDone(0.5f, 0.5f, false),
                SoundMicText.EnrollFailed("bad_format", Model, Downloads).Text, SoundMicText.EnrollFailed("x", Model, Downloads).Text,
                SoundMicText.CalibrateFailed("x").Text, SoundMicText.EnrollNoResponse, SoundMicText.CalibrateNoResponse, SoundMicText.RetryLimit(1),
                SoundMicText.DeleteFailed, SoundMicText.RecorderUnavailable, SoundMicText.SaveFailedSuffix, SoundMicText.VerdictNone,
                SoundMicText.Verdict(0.5f, true), SoundMicText.VoiceDetectionFilePresent,
            };
            foreach (var t in texts)
            {
                Assert.That(t, Is.Not.Empty);
                foreach (var old in new[] { "VAD", "화자", "라이브러리", "사운드 탭", "서버 관리", "니다", "실패 (" })
                    Assert.That(t, Does.Not.Contain(old), t);
            }
            Assert.That(texts.Distinct().Count(), Is.EqualTo(texts.Length), "같은 글이 두 자리에 쓰이지 않는다");
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs.meta`

```text
fileFormatVersion: 2
guid: e7e4414fd8c74ab2aca9ee5a65fe575f
```

엄격도 보기·카드 보임·검사 인자·상태등 줄:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SpeakerThresholdModelTests.cs` — `Display_SimpleViewShowsTheWordOnly_AdvancedAddsTheNumber` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        [Test]
        public void Display_SimpleViewShowsTheWordOnly_AdvancedAddsTheNumber()
        {
            // 소리·마이크 탭 엄격도 칸(스펙 2026-10-16 character-app-ui §3-4, 캐릭터 앱 C4b) — 숫자는 고급 보기에서만
            Assert.That(SpeakerThresholdModel.Display(0.45f, showNumber: false), Is.EqualTo("보통"));
            Assert.That(SpeakerThresholdModel.Display(0.45f, showNumber: true), Is.EqualTo("0.45 · 보통"));
            Assert.That(SpeakerThresholdModel.Display(0.45f, showNumber: true), Is.EqualTo(SpeakerThresholdModel.Display(0.45f)));
            Assert.That(SpeakerThresholdModel.Display(float.NaN, showNumber: false), Is.EqualTo("보통"), "손상된 값은 기본값(0.45)의 낱말");
        }
    }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsViewRulesTests.cs` — `VoiceDetectionCardVisible_AlwaysWhenMissing_OnlyAdvancedWhenPresent` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        // 소리·마이크 탭 '말 시작·끝 감지 파일' 카드(캐릭터 앱 C4b, 스펙 §3-4) — 파일이 없으면 늘(받기 줄), 있으면 고급 보기에서만('있음' 줄)
        [TestCase(false, false, true)]
        [TestCase(false, true, true)]
        [TestCase(true, false, false)]
        [TestCase(true, true, true)]
        public void VoiceDetectionCardVisible_AlwaysWhenMissing_OnlyAdvancedWhenPresent(bool fileExists, bool advanced, bool shown)
        {
            Assert.That(SettingsViewRules.VoiceDetectionCardVisible(fileExists, advanced), Is.EqualTo(shown));
        }
    }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs` — `VadMissing_IsAValuelessSwitch` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        [Test]
        public void VadMissing_IsAValuelessSwitch()
        {
            // 소리·마이크 탭 '말 시작·끝 감지 파일' 카드를 파일이 없는 화면으로(캐릭터 앱 C4b — 받기 줄의 글 쏟기·캡처용)
            Assert.That(UiDebugArgs.VadMissing(Args("x", "-vadmissing")), Is.True);
            Assert.That(UiDebugArgs.VadMissing(Args("x", "-VadMissing", "-uiview", "simple")), Is.True, "대소문자 무시, 뒤 인자와 상관없다");
            Assert.That(UiDebugArgs.VadMissing(Args("x", "-uiview", "simple")), Is.False);
            Assert.That(UiDebugArgs.VadMissing(Args("x", "-uitextdump", "-vadmissing.json")), Is.False, "다른 인자의 값 글자는 켜기가 아니다");
            Assert.That(UiDebugArgs.VadMissing(null), Is.False);
        }
    }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/StatusLightLabelsTests.cs` — «Assert.AreEqual("음성 입력: 음성 감지 모델 없음", St»:

바꾸기 전:
```csharp
            Assert.AreEqual("음성 입력: 음성 감지 모델 없음", StatusLightLabels.Vad(VadLightReason.NoModel));
            Assert.AreEqual("음성 입력: 마이크 연결 문제", StatusLightLabels.Vad(VadLightReason.MicFault));
            Assert.AreEqual("음성 입력: 화자 확인 오류", StatusLightLabels.Vad(VadLightReason.SpeakerError));
```
바꾼 뒤:
```csharp
            Assert.AreEqual("음성 입력: 말 감지 파일 없음", StatusLightLabels.Vad(VadLightReason.NoModel));
            Assert.AreEqual("음성 입력: 마이크 연결 문제", StatusLightLabels.Vad(VadLightReason.MicFault));
            Assert.AreEqual("음성 입력: 내 목소리 확인 오류", StatusLightLabels.Vad(VadLightReason.SpeakerError));
```

순수 모델 글 내보내기에 소리·마이크 탭 문구(안내 줄 둘·상태 줄 다섯·결과·실패·엄격도 값, 고급 보기 글)를 더한다:

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «// 접속 코드 안내, 대화 실패·새 대화·대화 기록 창 이름 폴백·캡처»:

바꾸기 전:
```csharp
// 접속 코드 안내, 대화 실패·새 대화·대화 기록 창 이름 폴백·캡처·단축키 안내, 설정 창 폴백 안내·숨긴 값 알림 이름·캐릭터 탭 안내 줄. 이 테스트는 모으기만 한다(검사는 파이썬 검사기 —
```
바꾼 뒤:
```csharp
// 접속 코드 안내, 대화 실패·새 대화·대화 기록 창 이름 폴백·캡처·단축키 안내, 설정 창 폴백 안내·숨긴 값 알림 이름·캐릭터 탭 안내 줄·소리·마이크 탭 문구(C4b). 이 테스트는 모으기만 한다(검사는 파이썬 검사기 —
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «Add("settings", ServerCauseModel.Charact»:

바꾸기 전:
```csharp
            Add("settings", ServerCauseModel.CharacterTabHint);
            Add("settings", ServerCauseModel.CharacterTabRemoteHint("192.0.2.10"));

            // ── 업데이트 창(시작 화면)·업데이트 탭 ──
```
바꾼 뒤:
```csharp
            Add("settings", ServerCauseModel.CharacterTabHint);
            Add("settings", ServerCauseModel.CharacterTabRemoteHint("192.0.2.10"));
            // ── 소리·마이크 탭(스펙 §3-4, 캐릭터 앱 C4b) — 안내 줄 둘·내 목소리 카드(상태·줄 이름·결과·실패)·엄격도 값·고급 판정 줄·말 감지 파일 '있음' 줄 ──
            Add("settings", SoundMicText.OutputHint(PanelScreens.VoiceListening));
            Add("settings", SoundMicText.MicHint(PanelScreens.VoiceListening));
            Add("settings", SoundMicText.Status(null, PanelScreens.SpeakerModel, PanelScreens.Downloads));
            foreach (var (ready, enrolled, stale) in new[] { (false, false, false), (true, true, true), (true, true, false), (true, false, false) })
                Add("settings", SoundMicText.Status(new SpeakerCardButtons.Status(ready, enrolled, stale), PanelScreens.SpeakerModel, PanelScreens.Downloads));
            Add("settings", SoundMicText.DeleteRowLabel);
            Add("settings", SoundMicText.DeleteButton);
            Add("settings", SoundMicText.Hint);
            Add("settings", SoundMicText.Enrolling);
            Add("settings", SoundMicText.Calibrating);
            Add("settings", SoundMicText.EnrollDone(0.45f, false));
            Add("settings", SoundMicText.CalibrateDone(0.71f, 0.45f, false));
            foreach (var code in new[] { SoundMicText.CodeBadFormat, SoundMicText.CodeSpeakerError, "timeout" })
                Add("settings", SoundMicText.EnrollFailed(code, PanelScreens.SpeakerModel, PanelScreens.Downloads).Text);
            Add("settings", SoundMicText.CalibrateFailed("timeout").Text);
            Add("settings", SoundMicText.EnrollNoResponse);
            Add("settings", SoundMicText.CalibrateNoResponse);
            Add("settings", SoundMicText.RetryLimit(2));
            Add("settings", SoundMicText.DeleteFailed);
            Add("settings", SoundMicText.RecorderUnavailable);
            Add("settings", SoundMicText.EnrollDone(0.45f, false) + SoundMicText.SaveFailedSuffix);
            Add("settings", SpeakerThresholdModel.Display(0.45f, false));
            // 고급 보기 글(숫자) — 기본 화면 금지어 검사의 대상은 아니지만 함께 모아 둔다
            Add("settings", SoundMicText.EnrollDone(0.45f, true));
            Add("settings", SoundMicText.CalibrateDone(0.71f, 0.45f, true));
            Add("settings", SpeakerThresholdModel.Display(0.45f, true));
            Add("settings", SoundMicText.VerdictNone);
            Add("settings", SoundMicText.Verdict(0.71f, true));
            Add("settings", SoundMicText.Verdict(0.2f, false));
            Add("settings", SoundMicText.VoiceDetectionFilePresent);

            // ── 업데이트 창(시작 화면)·업데이트 탭 ──
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SoundMicTextTests|OpenMascotAI.Settings.Tests.SpeakerThresholdModelTests|OpenMascotAI.Settings.Tests.SettingsViewRulesTests|OpenMascotAI.Settings.Tests.UiDebugArgsTests|OpenMascotAI.Layout.Tests.StatusLightLabelsTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c4b_t1_red.xml", "-logFile", "$Proj\Logs\c4b_t1_red.log")
Show-CompileErrors "$Proj\Logs\c4b_t1_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0103`(`'SoundMicText' 이름이 현재 컨텍스트에 없습니다.` 꼴), `CS1501`(`인수 2개를 사용하는 'Display' 메서드에 대한 오버로드가 없습니다.`)·`CS1739`(`'Display'에 가장 적합한 오버로드에는 'showNumber' 매개 변수가 없습니다.` — 이름 붙은 인수로 부르는 테스트), `CS0117`(`'SettingsViewRules'에는 'VoiceDetectionCardVisible'에 대한 정의가 포함되어 있지 않습니다.` 꼴 — `'UiDebugArgs'`의 `'VadMissing'`). 컴파일러가 첫 오류 묶음(어셈블리 하나)에서 멈추면 다른 이름은 나오지 않을 수 있다 — 위 이름 가운데 하나 이상이 나오고 다른 까닭의 오류가 없으면 된다. (로그에는 같은 오류가 두 벌 — 앞 벌은 글자가 깨진다. 상태등 두 줄의 테스트는 컴파일이 되면 값이 달라 실패하는 쪽이다 — 여기서는 컴파일 실패에 가려진다.)

- [ ] **Step 3: 구현**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Settings/SoundMicText.cs
// 설정 창 '소리·마이크' 탭 문구(순수 — 스펙 2026-10-16 character-app-ui §3-4·§5-2, 캐릭터 앱 C4b): 스피커·마이크 카드 안내 줄, '내 목소리만 듣기' 카드의
// 상태 줄·등록·보정·지우기 결과(무슨 일인지 + 할 일 — 서버가 준 실패 코드는 '▸ 자세히'로)·고급 보기의 마지막 판정 줄, 말 시작·끝 감지 파일 카드의 '있음' 줄.
// 기본 보기는 엄격도를 낱말로만 말하고 숫자는 고급 보기에서 붙인다(공통 설계 §5-4). 관리 패널 화면 이름은 부르는 쪽이 넘긴다(Intro/Model/PanelScreens — 이
// 어셈블리는 Intro를 참조하지 않는다). 쓰는 곳: GUI/SettingsUi/SoundTabController·VoiceTabController(.Flow·.Status)·VadCardView, GUI/Bootstrap/
// UiRuntimeBootstrap.Voice(마이크 안내 줄), AudioBridge/UtteranceSampler(녹음기를 쓸 수 없을 때). EditMode SoundMicTextTests·PureUiTextDumpTests(글 모으기)가 본다.
// EN: Pure copy for the 'Sound & mic' settings tab — speaker/mic hints, the my-voice card status and flow results (what happened + what
//     to do; server failure codes go to Details), the advanced verdict line and the voice-detection-file 'present' line. Panel screen
//     names are passed in by the caller; strictness is a word in the simple view and gets its numbers in the advanced view.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Settings
{
    /// <summary>등록·보정이 끝난 뒤 상태 줄에 쓸 것 — 글과 '▸ 자세히'에 펼칠 원문(서버가 준 코드 — 없으면 "").</summary>
    public readonly struct SpeakerFlowNotice
    {
        /// <summary>상태 줄 글(무슨 일인지 + 할 일).</summary>
        public readonly string Text;
        /// <summary>'▸ 자세히'에 펼칠 원문 — 비면 자세히를 보이지 않는다.</summary>
        public readonly string Detail;

        /// <summary>값 묶음 생성(null은 "").</summary>
        public SpeakerFlowNotice(string text, string detail) { Text = text ?? ""; Detail = detail ?? ""; }
    }

    /// <summary>'소리·마이크' 탭 문구(번역됨 — 부를 때마다 지금 언어로).</summary>
    public static class SoundMicText
    {
        /// <summary>서버가 녹음 형식을 받지 못했다는 코드(다시 읽어도 같다 — 마이크 장치를 본다).</summary>
        public const string CodeBadFormat = "bad_format";
        /// <summary>서버에 내 목소리 인식 모델이 없다는 코드.</summary>
        public const string CodeSpeakerError = "speaker_error";

        // ── 스피커·마이크 카드 안내 줄 ──
        /// <summary>스피커 카드 맨 아래 안내 — 캐릭터 목소리는 서버에서 켠다(voiceListeningTab = 관리 패널 '목소리·듣기' 탭 이름).</summary>
        public static string OutputHint(string voiceListeningTab) => Loc.F("캐릭터 목소리는 서버에서 켜요(관리 패널 '{0}').", voiceListeningTab);

        /// <summary>마이크 카드 안내 — 말로 대화하려면 켤 곳 둘(서버의 음성 인식, 트레이 메뉴 '마이크').</summary>
        public static string MicHint(string voiceListeningTab)
            => Loc.F("말로 대화하려면 서버에서 음성 인식을 켜고(관리 패널 '{0}') 트레이 메뉴 '마이크'를 켜세요.", voiceListeningTab);

        // ── 내 목소리만 듣기 — 상태 줄 ──
        /// <summary>서버에 붙지 않았다(/asr/status 응답 없음).</summary>
        public static string NotConnected => Loc.T("서버 연결 필요");
        /// <summary>등록됨.</summary>
        public static string Enrolled => Loc.T("등록됨 — 등록한 목소리에만 반응해요");
        /// <summary>등록 안 됨.</summary>
        public static string NotEnrolled => Loc.T("등록 안 됨 — 모든 목소리에 반응해요");

        /// <summary>서버에 내 목소리 인식 모델이 없다 — 받을 곳(speakerModel = 관리 패널 다운로드 탭의 줄 이름, downloadsTab = 그 탭 이름).</summary>
        public static string ModelMissing(string speakerModel, string downloadsTab)
            => Loc.F("서버에 '{0}'이 없어요. 관리 패널 '{1}' 탭에서 받아 주세요.", speakerModel, downloadsTab);

        /// <summary>서버의 내 목소리 인식 모델이 바뀌어 다시 등록해야 한다.</summary>
        public static string Stale(string speakerModel) => Loc.F("다시 등록해 주세요 — 서버의 '{0}'이 바뀌었어요.", speakerModel);

        /// <summary>
        /// /asr/status 한 응답의 상태 줄(스펙 §3-4) — 응답 없음 → 연결 필요, 모델 없음 → 받을 곳, 모델이 바뀜 → 다시 등록, 그 밖 → 등록됨·등록 안 됨.
        /// 판정 차례는 SpeakerCardButtons.Derive와 같다(모델 → 바뀜 → 등록).
        /// </summary>
        public static string Status(SpeakerCardButtons.Status? status, string speakerModel, string downloadsTab)
        {
            if (status == null) return NotConnected;
            var s = status.Value;
            if (!s.Ready) return ModelMissing(speakerModel, downloadsTab);
            if (s.Stale) return Stale(speakerModel);
            return s.Enrolled ? Enrolled : NotEnrolled;
        }

        // ── 내 목소리만 듣기 — 줄 이름·안내 ──
        /// <summary>등록 지우기 줄 이름.</summary>
        public static string DeleteRowLabel => Loc.T("등록 지우기 — 모든 목소리에 반응");
        /// <summary>등록 지우기 버튼(위험색 — 영어는 문맥으로 "Delete", 자비스 기록의 [지우기] "Clear"와 다르다).</summary>
        public static string DeleteButton => Loc.T("지우기", ctx: "내 목소리 등록");
        /// <summary>카드 맨 아래 안내.</summary>
        public static string Hint => Loc.T("등록하면 등록한 목소리에만 반응하고, 다른 목소리는 상태등만 잠깐 주황색으로 켜지고 넘어가요. 엄격도가 높을수록 다른 사람 목소리를 잘 거르지만 내 목소리도 가끔 놓칠 수 있어요. 마이크나 방이 바뀌면 [보정]을 눌러 주세요.");

        // ── 내 목소리만 듣기 — 등록·보정·지우기 ──
        /// <summary>등록 녹음을 서버에 보내는 동안.</summary>
        public static string Enrolling => Loc.T("등록하는 중이에요… 서버에 녹음을 보내고 있어요");
        /// <summary>보정 녹음을 서버가 재는 동안.</summary>
        public static string Calibrating => Loc.T("보정하는 중이에요… 서버가 목소리를 견주고 있어요");

        /// <summary>등록했다 — 서버가 추천한 엄격도를 낱말로(기본 보기), 고급 보기면 숫자도(스펙 §5-2 — 숫자는 고급에서).</summary>
        public static string EnrollDone(float threshold, bool showNumbers)
            => Loc.F("등록했어요 — 엄격도를 '{0}'에 맞췄어요", SpeakerThresholdModel.Label(threshold))
               + (showNumbers ? Loc.F(" (엄격도 {0:0.00})", SpeakerThresholdModel.Clamp(threshold)) : "");

        /// <summary>보정했다 — 엄격도 낱말, 고급 보기면 잰 유사도와 엄격도 숫자도.</summary>
        public static string CalibrateDone(float similarity, float threshold, bool showNumbers)
            => Loc.F("보정했어요 — 엄격도를 '{0}'에 맞췄어요", SpeakerThresholdModel.Label(threshold))
               + (showNumbers ? Loc.F(" (유사도 {0:0.00} · 엄격도 {1:0.00})", similarity, SpeakerThresholdModel.Clamp(threshold)) : "");

        /// <summary>
        /// 등록 실패(서버가 코드를 줬다) — 녹음 형식(bad_format)이면 마이크 장치를 보라, 모델 없음(speaker_error)이면 받을 곳, 그 밖이면 잠시 뒤 다시.
        /// 코드는 '▸ 자세히'로(스펙 §5-2).
        /// </summary>
        public static SpeakerFlowNotice EnrollFailed(string code, string speakerModel, string downloadsTab)
        {
            string text = code == CodeBadFormat ? Loc.T("녹음이 제대로 되지 않았어요. 위 '마이크' 카드에서 장치를 확인해 주세요.")
                : code == CodeSpeakerError ? ModelMissing(speakerModel, downloadsTab)
                : Loc.T("등록하지 못했어요. 잠시 뒤 다시 해 주세요.");
            return new SpeakerFlowNotice(text, DetailOf(code));
        }

        /// <summary>보정 실패(서버가 코드를 줬다) — 잠시 뒤 다시, 코드는 '▸ 자세히'로.</summary>
        public static SpeakerFlowNotice CalibrateFailed(string code)
            => new SpeakerFlowNotice(Loc.T("보정하지 못했어요. 잠시 뒤 다시 해 주세요."), DetailOf(code));

        /// <summary>등록 요청에 서버가 답하지 않았다.</summary>
        public static string EnrollNoResponse => Loc.T("등록하지 못했어요 — 서버가 답하지 않았어요. 서버 연결을 확인해 주세요.");
        /// <summary>보정 요청에 서버가 답하지 않았다.</summary>
        public static string CalibrateNoResponse => Loc.T("보정하지 못했어요 — 서버가 답하지 않았어요. 서버 연결을 확인해 주세요.");

        /// <summary>같은 문장을 다시 읽어도 서버가 받지 못했다(문장 번호는 1부터).</summary>
        public static string RetryLimit(int sentenceNumber) => Loc.F("{0}번 문장이 계속 잘 들리지 않았어요 — 조용한 곳에서 다시 등록해 주세요", sentenceNumber);

        /// <summary>등록을 지우지 못했다.</summary>
        public static string DeleteFailed => Loc.T("등록을 지우지 못했어요 — 서버 연결을 확인해 주세요");
        /// <summary>녹음기를 쓸 수 없다(없거나 이미 파괴됨).</summary>
        public static string RecorderUnavailable => Loc.T("녹음을 시작하지 못했어요 — 앱을 다시 시작해 주세요");
        /// <summary>추천 엄격도를 설정 파일에 저장하지 못했을 때 결과 글 뒤에 붙는 꼬리.</summary>
        public static string SaveFailedSuffix => Loc.T(" (설정 파일에 저장하지 못했어요)");

        /// <summary>'▸ 자세히' 원문 — 서버가 준 실패 코드 그대로(번역하지 않는다). 코드가 없으면 "".</summary>
        public static string DetailOf(string code) => string.IsNullOrWhiteSpace(code) ? "" : "code: " + code.Trim();

        // ── 고급 보기 — 마지막 판정·말 시작·끝 감지 파일 ──
        /// <summary>아직 판정이 없다.</summary>
        public static string VerdictNone => Loc.T("마지막 판정 —");

        /// <summary>마지막 판정 — 유사도와 통과 여부(고급 보기 줄).</summary>
        public static string Verdict(float similarity, bool accepted)
            => Loc.F("마지막 판정 {0:0.00} · {1}", similarity, accepted ? Loc.T("통과") : Loc.T("무시됨"));

        /// <summary>말 시작·끝 감지 파일 카드의 '있음' 줄(고급 보기 — 파일이 있으면 기본 보기에서는 카드째 숨는다).</summary>
        public static string VoiceDetectionFilePresent => Loc.T("말 시작·끝 감지 파일: 있음");
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs.meta`

```text
fileFormatVersion: 2
guid: f80d23559378406c8e79535a6ecd128b
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SpeakerThresholdModel.cs` — «// 화자 검증 임계값(0.30~0.80)의 정화·슬라이더 환산·구간 라»:

바꾸기 전:
```csharp
// 화자 검증 임계값(0.30~0.80)의 정화·슬라이더 환산·구간 라벨 — 순수. 서버 speaker.py 상수와 짝.
// VoiceTabController(슬라이더·표시)·AudioBridge/StreamingSampleMic.Pipeline(/asr 요청)·VoiceSettings(정화)가 쓴다.
```
바꾼 뒤:
```csharp
// 화자 검증 임계값(0.30~0.80)의 정화·슬라이더 환산·구간 라벨 — 순수. 서버 speaker.py 상수와 짝. 값 글은 기본 보기에서 낱말만(Display(t, false)).
// VoiceTabController(슬라이더·표시)·Settings/SoundMicText(결과 글)·AudioBridge/StreamingSampleMic.Pipeline(/asr 요청)·VoiceSettings(정화)가 쓴다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SpeakerThresholdModel.cs` — `Display` 근처:

바꾸기 전:
```csharp
        public static string Display(float threshold) => $"{Clamp(threshold):0.00} · {Label(threshold)}";
    }
```
바꾼 뒤:
```csharp
        public static string Display(float threshold) => $"{Clamp(threshold):0.00} · {Label(threshold)}";

        /// <summary>
        /// 엄격도 칸의 값 글 — 고급 보기면 "0.45 · 보통", 기본 보기면 낱말만 "보통"(스펙 2026-10-16 character-app-ui §3-4 — 숫자는 고급에서, 공통 설계 §5-4,
        /// 캐릭터 앱 C4b). 소리·마이크 탭이 '고급 설정 보기'가 바뀔 때 다시 칠한다.
        /// </summary>
        public static string Display(float threshold, bool showNumber) => showNumber ? Display(threshold) : Label(threshold);
    }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsViewRules.cs` — «// 상황으로 모두 숨으면 소제목도 숨는다 — 대기 모션을 끄면 반응 카»:

바꾸기 전:
```csharp
// 상황으로 모두 숨으면 소제목도 숨는다 — 대기 모션을 끄면 반응 카드의 무작위·고정 칸이 다 숨는다), 그래픽 탭 '직접 설정' 안내 두 줄이 보일지(캐릭터 앱 C4a).
// 씬에서 찾고 SetActive 하는 쪽은 GUI/SettingsUi/SettingsViewFilter·GraphicsCustomNotes. EditMode SettingsViewRulesTests가 순서와 경우를 고정한다.
```
바꾼 뒤:
```csharp
// 상황으로 모두 숨으면 소제목도 숨는다 — 대기 모션을 끄면 반응 카드의 무작위·고정 칸이 다 숨는다), 그래픽 탭 '직접 설정' 안내 두 줄이 보일지(캐릭터 앱 C4a),
// 소리·마이크 탭 '말 시작·끝 감지 파일' 카드가 보일지(캐릭터 앱 C4b).
// 씬에서 찾고 SetActive 하는 쪽은 GUI/SettingsUi/SettingsViewFilter·GraphicsCustomNotes·VadCardView. EditMode SettingsViewRulesTests가 순서와 경우를 고정한다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsViewRules.cs` — `CustomOnlyNoteVisible` 근처:

바꾸기 전:
```csharp
        public static bool CustomOnlyNoteVisible(bool advanced, bool custom) => advanced && !custom;
    }
```
바꾼 뒤:
```csharp
        public static bool CustomOnlyNoteVisible(bool advanced, bool custom) => advanced && !custom;

        /// <summary>
        /// 소리·마이크 탭 '말 시작·끝 감지 파일' 카드가 보일지(스펙 §3-4 — 캐릭터 앱 C4b): 파일이 없으면 어느 보기에서나(받기 줄 — 음성 인식에 필요하다), 있으면
        /// 고급 보기에서만('있음' 줄). 기본 보기에서 파일이 있을 때 머리만 남은 빈 카드를 보이지 않는다.
        /// </summary>
        public static bool VoiceDetectionCardVisible(bool fileExists, bool advanced) => !fileExists || advanced;
    }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — «// 실제 관리 패널 대신 가짜 패널을 보게, 캐릭터 앱 C3), -in»:

바꾸기 전:
```csharp
// 실제 관리 패널 대신 가짜 패널을 보게, 캐릭터 앱 C3), -introaction address|code|details(시작 화면 원인별 버튼을 그 실행에서 대신 누른다 — 넘겨주기 확인).
// 모두 저장하지 않는다(관리 패널 주소창 ?view=·?lang=과 같은 역할).
// 읽는 곳: GUI/SettingsUi/SettingsViewFilter(-uiview)·GUI/Localize/LocBootstrap(-uilang)·GUI/Localize/UiTextDump(-uitextdump)·Server/ControlPanelFinder(-panelports)·
// Intro/IntroFlowController(-introaction).
// EN: Pure readers for the test/screenshot flags -uiview, -uilang, -uitextdump, -panelports and -introaction (never persisted).
```
바꾼 뒤:
```csharp
// 실제 관리 패널 대신 가짜 패널을 보게, 캐릭터 앱 C3), -introaction address|code|details(시작 화면 원인별 버튼을 그 실행에서 대신 누른다 — 넘겨주기 확인),
// -vadmissing(소리·마이크 탭 '말 시작·끝 감지 파일' 카드만 파일이 없는 화면으로 보인다 — 받기 줄의 글 쏟기·캡처용, 파일·마이크는 건드리지 않는다, 캐릭터 앱 C4b).
// 모두 저장하지 않는다(관리 패널 주소창 ?view=·?lang=과 같은 역할).
// 읽는 곳: GUI/SettingsUi/SettingsViewFilter(-uiview)·GUI/Localize/LocBootstrap(-uilang)·GUI/Localize/UiTextDump(-uitextdump)·Server/ControlPanelFinder(-panelports)·
// Intro/IntroFlowController(-introaction)·GUI/SettingsUi/VadCardView(-vadmissing).
// EN: Pure readers for the test/screenshot flags -uiview, -uilang, -uitextdump, -panelports, -introaction and -vadmissing (never persisted).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — «/// <summary>검사·촬영용 인자(-uiview·-uilang·-»:

바꾸기 전:
```csharp
    /// <summary>검사·촬영용 인자(-uiview·-uilang·-uitextdump·-panelports·-introaction) 읽기 — 값이 틀리거나 없으면 '지정 없음'.</summary>
```
바꾼 뒤:
```csharp
    /// <summary>검사·촬영용 인자(-uiview·-uilang·-uitextdump·-panelports·-introaction·-vadmissing) 읽기 — 값이 틀리거나 없으면 '지정 없음'.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — `IntroActionFlag` 근처:

바꾸기 전:
```csharp
        public const string IntroActionFlag = "-introaction";
        /// <summary>-panelports가 받는 포트 수의 상한(찾기가 오래 걸리지 않게).</summary>
```
바꾼 뒤:
```csharp
        public const string IntroActionFlag = "-introaction";
        /// <summary>그 실행에서 '말 시작·끝 감지 파일' 카드를 파일이 없는 화면으로 보인다(값 없음 — 있으면 켜짐).</summary>
        public const string VadMissingFlag = "-vadmissing";
        /// <summary>-panelports가 받는 포트 수의 상한(찾기가 오래 걸리지 않게).</summary>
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

        /// <summary>-vadmissing이 있는가(대소문자 무시) — 값을 받지 않는 켜기 인자. 카드의 보임만 바꾸고 파일·마이크·저장값은 그대로다.</summary>
        public static bool VadMissing(string[] args)
        {
            if (args == null) return false;
            foreach (var a in args)
                if (string.Equals(a, VadMissingFlag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>"-이름 값" 꼴의 값 — 이름 바로 뒤 인자가 없거나 다른 인자("-"로 시작)면 null. 이름은 대소문자 무시.</summary>
        static string ValueOf(string[] args, string flag)
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/StatusLightLabels.cs` — `Vad` 근처:

바꾸기 전:
```csharp
        /// <summary>음성 감지 등 — 색이 같은 오류라도 이유를 나눠 보인다.</summary>
        public static string Vad(VadLightReason reason) => reason switch
        {
            VadLightReason.Listening => Loc.T("음성 입력: 듣는 중"),
            VadLightReason.Off => Loc.T("음성 입력: 꺼짐"),
            VadLightReason.NoModel => Loc.T("음성 입력: 음성 감지 모델 없음"),
            VadLightReason.MicFault => Loc.T("음성 입력: 마이크 연결 문제"),
            VadLightReason.SpeakerError => Loc.T("음성 입력: 화자 확인 오류"),
```
바꾼 뒤:
```csharp
        /// <summary>음성 감지 등 — 색이 같은 오류라도 이유를 나눠 보인다(이름은 소리·마이크 탭과 같은 말 — '말 감지 파일'·'내 목소리', 캐릭터 앱 C4b).</summary>
        public static string Vad(VadLightReason reason) => reason switch
        {
            VadLightReason.Listening => Loc.T("음성 입력: 듣는 중"),
            VadLightReason.Off => Loc.T("음성 입력: 꺼짐"),
            VadLightReason.NoModel => Loc.T("음성 입력: 말 감지 파일 없음"),
            VadLightReason.MicFault => Loc.T("음성 입력: 마이크 연결 문제"),
            VadLightReason.SpeakerError => Loc.T("음성 입력: 내 목소리 확인 오류"),
```

- [ ] **Step 4: 테스트 통과 확인**

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SoundMicTextTests|OpenMascotAI.Settings.Tests.SpeakerThresholdModelTests|OpenMascotAI.Settings.Tests.SettingsViewRulesTests|OpenMascotAI.Settings.Tests.UiDebugArgsTests|OpenMascotAI.Layout.Tests.StatusLightLabelsTests|OpenMascotAI.UiText.Tests.PureUiTextDumpTests", "-testResults", "$Proj\Logs\c4b_t1.xml", "-logFile", "$Proj\Logs\c4b_t1.log")
Read-TestRun "$Proj\Logs\c4b_t1.xml"
Show-CompileErrors "$Proj\Logs\c4b_t1.log"
```

Expected: `total=66 passed=66 failed=0`(SoundMicText 6 + SpeakerThresholdModel 14 + SettingsViewRules 17 + UiDebugArgs 14 + StatusLightLabels 14 + PureUiTextDump 1), `error CS` 없음.

- [ ] **Step 5: 번역 표 — `sync` 한 번, 채움 하나**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +29 −2 → 1021개`, `web: +0 −0 → 1702개`(전체 수는 시작 때 표 크기에 따라 다르다 — 더하고 지운 수가 맞으면 된다). 지운 것은 상태등 옛 줄 둘("음성 입력: 음성 감지 모델 없음"·"음성 입력: 화자 확인 오류"), 더한 것은 아래 채움의 항목이다(`SoundMicText`의 새 글 — 런타임은 Task 3에서 부르지만 키는 `Loc.T`/`Loc.F`가 있는 지금 들어간다). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c4b_t1_client.json`([지우기]는 문맥 '내 목소리 등록'이 있어 목록 모양이다 — 같은 글 '지우기'의 다른 자리(예약·메모 목록 등)와 따로 번역한다)

```json
[
 {"ko": " (설정 파일에 저장하지 못했어요)", "ctx": "", "en": " (couldn't save to the settings file)"},
 {"ko": " (엄격도 {0:0.00})", "ctx": "", "en": " (strictness {0:0.00})"},
 {"ko": " (유사도 {0:0.00} · 엄격도 {1:0.00})", "ctx": "", "en": " (similarity {0:0.00} · strictness {1:0.00})"},
 {"ko": "{0}번 문장이 계속 잘 들리지 않았어요 — 조용한 곳에서 다시 등록해 주세요", "ctx": "", "en": "Sentence {0} still wasn't clear - try enrolling again somewhere quiet"},
 {"ko": "녹음을 시작하지 못했어요 — 앱을 다시 시작해 주세요", "ctx": "", "en": "Couldn't start recording - restart the app"},
 {"ko": "녹음이 제대로 되지 않았어요. 위 '마이크' 카드에서 장치를 확인해 주세요.", "ctx": "", "en": "The recording didn't come through properly. Check the device on the 'Microphone' card above."},
 {"ko": "다시 등록해 주세요 — 서버의 '{0}'이 바뀌었어요.", "ctx": "", "en": "Please enroll again - the server's '{0}' has changed."},
 {"ko": "등록 안 됨 — 모든 목소리에 반응해요", "ctx": "", "en": "Not enrolled - responds to all voices"},
 {"ko": "등록 지우기 — 모든 목소리에 반응", "ctx": "", "en": "Delete enrollment - respond to all voices"},
 {"ko": "등록됨 — 등록한 목소리에만 반응해요", "ctx": "", "en": "Enrolled - responds only to the enrolled voice"},
 {"ko": "등록을 지우지 못했어요 — 서버 연결을 확인해 주세요", "ctx": "", "en": "Couldn't delete the enrollment - check the server connection"},
 {"ko": "등록하는 중이에요… 서버에 녹음을 보내고 있어요", "ctx": "", "en": "Enrolling... sending the recordings to the server"},
 {"ko": "등록하면 등록한 목소리에만 반응하고, 다른 목소리는 상태등만 잠깐 주황색으로 켜지고 넘어가요. 엄격도가 높을수록 다른 사람 목소리를 잘 거르지만 내 목소리도 가끔 놓칠 수 있어요. 마이크나 방이 바뀌면 [보정]을 눌러 주세요.", "ctx": "", "en": "Once enrolled, it responds only to the enrolled voice; other voices just turn the status light orange briefly and are skipped. Higher strictness filters out other people better but may occasionally miss your own voice. If your microphone or room changes, press [Calibrate]. Enrollment and calibration ask you to read Korean sentences aloud."},
 {"ko": "등록하지 못했어요 — 서버가 답하지 않았어요. 서버 연결을 확인해 주세요.", "ctx": "", "en": "Couldn't enroll - the server didn't respond. Check the server connection."},
 {"ko": "등록하지 못했어요. 잠시 뒤 다시 해 주세요.", "ctx": "", "en": "Couldn't enroll. Please try again in a moment."},
 {"ko": "등록했어요 — 엄격도를 '{0}'에 맞췄어요", "ctx": "", "en": "Enrolled - strictness set to '{0}'"},
 {"ko": "마지막 판정 {0:0.00} · {1}", "ctx": "", "en": "Last result {0:0.00} · {1}"},
 {"ko": "마지막 판정 —", "ctx": "", "en": "Last result -"},
 {"ko": "말 시작·끝 감지 파일: 있음", "ctx": "", "en": "Voice detection file: present"},
 {"ko": "말로 대화하려면 서버에서 음성 인식을 켜고(관리 패널 '{0}') 트레이 메뉴 '마이크'를 켜세요.", "ctx": "", "en": "To talk by voice, turn on speech recognition on the server (control panel '{0}') and turn on 'Microphone' in the tray menu."},
 {"ko": "보정하는 중이에요… 서버가 목소리를 견주고 있어요", "ctx": "", "en": "Calibrating... the server is comparing your voice"},
 {"ko": "보정하지 못했어요 — 서버가 답하지 않았어요. 서버 연결을 확인해 주세요.", "ctx": "", "en": "Couldn't calibrate - the server didn't respond. Check the server connection."},
 {"ko": "보정하지 못했어요. 잠시 뒤 다시 해 주세요.", "ctx": "", "en": "Couldn't calibrate. Please try again in a moment."},
 {"ko": "보정했어요 — 엄격도를 '{0}'에 맞췄어요", "ctx": "", "en": "Calibrated - strictness set to '{0}'"},
 {"ko": "서버에 '{0}'이 없어요. 관리 패널 '{1}' 탭에서 받아 주세요.", "ctx": "", "en": "The server doesn't have the '{0}'. Download it from the '{1}' tab in the control panel."},
 {"ko": "음성 입력: 내 목소리 확인 오류", "ctx": "", "en": "Voice input: my-voice check error"},
 {"ko": "음성 입력: 말 감지 파일 없음", "ctx": "", "en": "Voice input: no voice detection file"},
 {"ko": "지우기", "ctx": "내 목소리 등록", "en": "Delete"},
 {"ko": "캐릭터 목소리는 서버에서 켜요(관리 패널 '{0}').", "ctx": "", "en": "Turn on the character's voice on the server (control panel '{0}')."}
]
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c4b_t1_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 29개 채움`, `[]`, `OK`, `위반 174건 · 기준치 171건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`(Task 0과 같다 — 옛 글은 아직 코드·씬에 남아 있고, 새 글이 금지어·합니다체에 걸리지 않는다; 지운 상태등 옛 줄 둘은 기준치에 없던 글이다).

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SpeakerThresholdModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsViewRules.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/StatusLightLabels.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SpeakerThresholdModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsViewRulesTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/StatusLightLabelsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json
git status --short
git commit -m "feat(client): 소리·마이크 탭 순수 쪽 — 문구 표(Settings/SoundMicText — 스피커·마이크 안내, 내 목소리 상태 줄·결과·실패(할 일 + '▸ 자세히' 코드)·판정 줄·안내, 관리 패널 화면 이름은 인자로), 엄격도 값은 기본 보기 낱말·고급 보기 숫자(SpeakerThresholdModel.Display), 말 시작·끝 감지 파일 카드 보임(SettingsViewRules.VoiceDetectionCardVisible), 검사 인자 -vadmissing, 상태등 말 감지·내 목소리 줄, 순수 글 내보내기 — 스펙 2026-10-16 character-app-ui §3-4·§5-2, 캐릭터 앱 C4b

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Expected: `git status --short`에 위 파일 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

---

### Task 2: 글자 표·분류 — 소리·마이크 탭 칸 이름·카드 머리·말 시작·끝 감지 파일 카드 글·받기 프리팹, 씬·프리팹 베이크 한 번

스펙 §3-4·§5. 씬과 프리팹은 손으로 고치지 않는다 — 표 둘을 고치고 베이커를 한 번 돈다(베이커 코드는 그대로 — C3·C4a가 만든 씬 글자·카드 머리·프리팹 글자 단계가 이 표의 새 줄을 그대로 굽는다).
① `Settings/SettingsLayoutSpec`: 카드 머리 둘('호출 명령어 설정' → `CallHeader` '이름 부르면 대답', 'VAD 안내' → `VadHeader` '말 시작·끝 감지 파일' — 스피커·마이크·내 목소리만 듣기는 그대로), 씬 글자 8곳 — 스피커 카드 드롭다운 템플릿의 칸 이름('출력 장치' → '소리 나올 장치' — `SoundTabController`가 그 템플릿을 복제한다), '호출 활성화' → '이름을 부를 때만 대답하기'(어떤 이름인지는 바로 아래 안내 줄이 보인다 — 스펙 §14-13), 받기 줄 셋(꺼진 제목 자리 'VAD 안내' → 머리와 같은 말, 안내 "VAD 모델이 존재하지 않습니다.\n다운로드를 진행 할 수 있습니다." → "말 시작·끝 감지 파일이 없어요 — 음성 인식에 필요해요.", 사용 조건 동의 링크의 보이는 글 '모델의 사용 조항에 동의합니다.' → '사용 조건에 동의해요' — 링크 주소는 그대로), 행 템플릿 라벨의 자리 글 셋(옛 초기화 탭 줄을 복제한 흔적 "설정을 처음 상태로 되돌립니다" — 스피커·내 목소리 카드와 자비스 탭, 런타임이 늘 덮어써 화면에 나오지 않는다 — 비운다), 받기 프리팹(`Assets/Prefabs/DownLoad.prefab`) 글자 둘(동의 줄 기본 글 → '사용 조건에 동의해요', 버튼 '다운로드' → '받기' — 관리 패널 다운로드 탭의 [받기]와 같은 말; 씬의 인스턴스가 버튼 글은 덮어쓰지 않아 그대로 화면에 나온다). ② `Settings/SettingLevels`: 마이크 카드의 런타임 안내 줄 `MicCard/MicHint` 기본(Task 3이 만든다 — 이름 부르면 대답 카드의 안내 줄과 같은 꼴), 말 시작·끝 감지 파일 카드의 '있음' 줄 코드 Id `voice.vadPresent` 고급(Task 3의 `VadCardView`가 만든다). 자비스 탭은 구역 Id 그대로(순서·문구는 Task 4의 코드).

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs`, `…/Settings/SettingLevels.cs`, `OpenMascotAI_Client/Assets/Scenes/MainScene.unity`(베이커), `OpenMascotAI_Client/Assets/Prefabs/DownLoad.prefab`(베이커), `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(예외 두 줄 + 도구)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs`, `…/Settings/SettingLevelsTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

표 테스트(소리·마이크·자비스 탭 글자 8곳이 그 탭 안에서만·한 자리에 한 번·링크 주소 그대로·템플릿 자리 글 셋, 머리 둘과 받기 프리팹 글자, 분류)와 씬 테스트(베이크 뒤 씬에 새 글·새 머리가 있고 옛 글이 없다 — 받기 줄은 프리팹 인스턴스라 글이 덮어쓰기 값에 있어 그것까지 읽는다; C4a의 캐릭터·그래픽 글자 테스트는 두 탭의 경로만 세게 고친다):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — `SceneTexts_CharacterAndGraphicsTabs_ChangeOnlyTheirOwnPages` 근처:

바꾸기 전:
```csharp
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
```
바꾼 뒤:
```csharp
        const string MenuContent = "SettingPanel/ContentArea/Menu/Viewport/Content/", GraphicContent = "SettingPanel/ContentArea/Graphic/Viewport/Content/";
        const string VoiceContent = "SettingPanel/ContentArea/Voice/Viewport/Content/", JarvisContent = "SettingPanel/ContentArea/Jarvis/Viewport/Content/";
        static bool IsBadge((string Path, string From, string To) t) => t.Path.EndsWith("/CardHeader/ImmediateBadge/Label");

        [Test]
        public void SceneTexts_CharacterAndGraphicsTabs_ChangeOnlyTheirOwnPages()
        {
            var c4a = SettingsLayoutSpec.SceneTexts.Where(t => !IsBadge(t) && (t.Path.StartsWith(MenuContent) || t.Path.StartsWith(GraphicContent))).ToList();
            Assert.That(c4a.Count, Is.EqualTo(30), "캐릭터 탭 22곳(버튼 3·확인 줄 자리 글 1·그림 품질 1·3D 보기 6·크기 1·말풍선·입력 3·반응 5·감정 이미지 2) + 그래픽 탭 8곳");
            foreach (var (path, oldText, newText) in c4a)
                Assert.That(newText, Is.Not.EqualTo(oldText), path);
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — `SceneTexts_SoundMicAndJarvisTabs_ChangeOnlyTheirOwnPages` 근처:

바꾸기 전:
```csharp
            Assert.That(c4a.Single(t => t.From == "VSync").To, Is.EqualTo("수직 동기화(VSync)"), "고급 화면 — 쉬운 말(기술 이름)");
        }
```
바꾼 뒤:
```csharp
            Assert.That(c4a.Single(t => t.From == "VSync").To, Is.EqualTo("수직 동기화(VSync)"), "고급 화면 — 쉬운 말(기술 이름)");
        }

        // ── 소리·마이크·자비스 탭 글자(캐릭터 앱 C4b — 스펙 2026-10-16 §3-3·§3-4·§5) ──────────────────
        [Test]
        public void SceneTexts_SoundMicAndJarvisTabs_ChangeOnlyTheirOwnPages()
        {
            var c4b = SettingsLayoutSpec.SceneTexts.Where(t => t.Path.StartsWith(VoiceContent) || t.Path.StartsWith(JarvisContent)).ToList();
            Assert.That(c4b.Count, Is.EqualTo(8), "소리·마이크 탭 7곳(칸 이름 2·말 시작·끝 감지 파일 3·템플릿 자리 글 2) + 자비스 탭 템플릿 자리 글 1");
            Assert.That(SettingsLayoutSpec.SceneTexts.Count, Is.EqualTo(5 + 30 + 8), "배지 5 + 캐릭터·그래픽 30 + 소리·마이크·자비스 8 — 다른 탭의 글은 그 탭의 단계에서");
            Assert.That(c4b.Select(t => t.Path).Distinct().Count(), Is.EqualTo(c4b.Count), "한 자리를 두 번 바꾸지 않는다");
            foreach (var (path, oldText, newText) in c4b)
                Assert.That(newText, Is.Not.EqualTo(oldText), path);
            Assert.That(c4b.Single(t => t.From == "출력 장치").To, Is.EqualTo("소리 나올 장치"));
            Assert.That(c4b.Single(t => t.From == "호출 활성화").To, Is.EqualTo("이름을 부를 때만 대답하기"), "이름은 바로 아래 안내 줄이 보인다(스펙 §14-13)");
            Assert.That(c4b.Single(t => t.Path.EndsWith("DownLoadAnnounce")).To, Is.EqualTo("말 시작·끝 감지 파일이 없어요 — 음성 인식에 필요해요."));
            Assert.That(c4b.Single(t => t.Path.EndsWith("DownLoadSubjectText")).To, Is.EqualTo(SettingsLayoutSpec.VadHeader), "꺼진 제목 자리도 머리와 같은 말");
            // 동의 줄은 링크 태그와 주소를 그대로 두고 보이는 글만 바꾼다(TMPLinkManager가 그 주소를 연다)
            var agree = c4b.Single(t => t.Path.EndsWith("DownLoadAgreeText"));
            Assert.That(agree.To, Does.StartWith("<link=\"https://huggingface.co/deepghs/silero-vad-onnx\">").And.Contains("사용 조건에 동의해요").And.EndsWith("</link>"));
            Assert.That(agree.From, Does.StartWith("<link=\"https://huggingface.co/deepghs/silero-vad-onnx\">"), "옛 글과 같은 주소");
            // 행 템플릿의 자리 글(옛 초기화 탭 줄을 복제한 흔적)은 런타임이 늘 덮어써 비운다 — 소리·마이크 둘·자비스 하나
            var templates = c4b.Where(t => t.Path.EndsWith("/RowTemplate/Label")).ToList();
            Assert.That(templates.Count, Is.EqualTo(3));
            Assert.That(templates.All(t => t.From == "설정을 처음 상태로 되돌립니다" && t.To.Length == 0), Is.True);
        }

        [Test]
        public void SoundMicHeaders_FollowTheSpec_AndTheDownloadPrefabSaysGet()
        {
            Assert.That(SettingsLayoutSpec.HeaderOf("CallCard"), Is.EqualTo("이름 부르면 대답"));
            Assert.That(SettingsLayoutSpec.HeaderOf("VadCard"), Is.EqualTo("말 시작·끝 감지 파일"));
            Assert.That(SettingsLayoutSpec.HeaderOf("OutputCard"), Is.Null, "'스피커'는 그대로");
            Assert.That(SettingsLayoutSpec.HeaderOf("MicCard"), Is.Null, "'마이크'는 그대로");
            Assert.That(SettingsLayoutSpec.HeaderOf("SpeakerCard"), Is.Null, "'내 목소리만 듣기'는 그대로");
            // 받기 프리팹(말 시작·끝 감지 파일 카드) — [받기](관리 패널 다운로드 탭과 같은 말)·동의 줄 기본 글
            var download = SettingsLayoutSpec.PrefabTexts.Where(p => p.Prefab == "Assets/Prefabs/DownLoad.prefab").ToList();
            Assert.That(download.Select(p => (p.Path, p.To)), Is.EqualTo(new[]
            {
                ("DownLoadAgree/DownLoadAgreeText", "사용 조건에 동의해요"),
                ("DownLoadButton/DownLoadButtonText", "받기"),
            }));
        }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — «SettingsLayoutSpec.FrameHeader, Settings»:

바꾸기 전:
```csharp
                                SettingsLayoutSpec.FrameHeader, SettingsLayoutSpec.AntiAliasingHeader, SettingsLayoutSpec.GraphicsDetailHeader })
```
바꾼 뒤:
```csharp
                                SettingsLayoutSpec.FrameHeader, SettingsLayoutSpec.AntiAliasingHeader, SettingsLayoutSpec.GraphicsDetailHeader,
                                SettingsLayoutSpec.CallHeader, SettingsLayoutSpec.VadHeader })   // 소리·마이크 탭 머리 둘(캐릭터 앱 C4b)
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs` — `MainScene_HasNoOldSoundMicTexts` 근처:

바꾸기 전:
```csharp
            Assert.That(left, Is.Empty, "옛 글이 씬에 남아 있다(베이커 미실행 또는 옛 행 베이커 재실행): " + string.Join(", ", left));
        }
```
바꾼 뒤:
```csharp
            Assert.That(left, Is.Empty, "옛 글이 씬에 남아 있다(베이커 미실행 또는 옛 행 베이커 재실행): " + string.Join(", ", left));
        }

        [Test]
        public void MainScene_HasNoOldSoundMicTexts()
        {
            // 소리·마이크 탭(캐릭터 앱 C4b) — 베이크 뒤 씬 어디에도 남지 않는 옛 글. 옛 머리 '호출 명령어 설정'은 지운 옛 제목 오브젝트(CallTitle)의 덮어쓰기 값에도 남아 있어,
            // '설정을 처음 상태로 되돌립니다'는 일반 탭 '설정 초기화' 줄(C4c 몫)에 남아 있어 보지 않는다. 동의 줄의 옛 글은 링크 태그·끝 줄바꿈과 함께 있어 낱말로 찾는다.
            var texts = AllSceneStrings();
            var old = new[] { "출력 장치", "호출 활성화", "VAD 안내", "VAD 모델이 존재하지 않습니다.\n다운로드를 진행 할 수 있습니다." };
            var left = old.Where(t => texts.Contains(t)).Concat(texts.Where(t => t.Contains("모델의 사용 조항에 동의합니다."))).ToArray();
            Assert.That(left, Is.Empty, "옛 글이 씬에 남아 있다(베이커 미실행 또는 옛 탭 베이커 재실행): " + string.Join(", ", left));
            Assert.That(texts.Count(t => t == "설정을 처음 상태로 되돌립니다"), Is.EqualTo(1), "행 템플릿 자리 글 셋을 비우면 '설정 초기화' 줄 하나만 남는다");
        }
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs` — «Assert.That(consts.Count, Is.EqualTo(12)»:

바꾸기 전:
```csharp
            Assert.That(consts.Count, Is.EqualTo(12));
```
바꾼 뒤:
```csharp
            Assert.That(consts.Count, Is.EqualTo(13), "자비스 11 + 내 목소리 마지막 판정 1 + 말 시작·끝 감지 파일 '있음' 1(캐릭터 앱 C4b)");
```

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs` — `SoundMicTab_BasicRowsAndAdvancedNumbers` 근처:

바꾸기 전:
```csharp
            Assert.That(SettingLevels.LevelOfPath("nope.nothing"), Is.Null);
        }
```
바꾼 뒤:
```csharp
            Assert.That(SettingLevels.LevelOfPath("nope.nothing"), Is.Null);
        }

        [Test]
        public void SoundMicTab_BasicRowsAndAdvancedNumbers()
        {
            // 캐릭터 앱 C4b(스펙 §3-4): 스피커·마이크(+ 안내 줄)·이름 부르면 대답·내 목소리만 듣기는 기본, 판정 숫자와 말 시작·끝 감지 파일 '있음' 줄은 고급,
            // 받기 줄은 기본(파일이 없을 때만 — 상황). 자비스는 구역 Id 그대로(순서만 런타임이 바꾼다).
            foreach (var id in new[] { "Voice/OutputCard", "Voice/MicCard/Mic", "Voice/MicCard/MicHint", "Voice/CallCard/CallNow", "Voice/CallCard/CallNameHint",
                                       "Voice/SpeakerCard", "Voice/VadCard/VadDownLoad" })
                Assert.That(SettingLevels.Find(id)?.Level, Is.EqualTo(SettingLevel.Basic), id);
            Assert.That(SettingLevels.Find(SettingLevels.Ids.VoiceVerdict).Level, Is.EqualTo(SettingLevel.Advanced));
            var present = SettingLevels.Find(SettingLevels.Ids.VoiceVadPresent);
            Assert.That(present.Level, Is.EqualTo(SettingLevel.Advanced));
            Assert.That(present.IsCode && present.Page == "Voice", Is.True, "VadCardView가 만들어 Id로 표지를 단다");
            Assert.That(present.NoticeName, Is.Null, "설정 값이 아니라 숨긴 값 알림에 들지 않는다");
            Assert.That(SettingLevels.CardLevel("Voice", "MicCard", _ => true, out var mic) && mic == SettingLevel.Basic, Is.True);
        }
```

- [ ] **Step 2: 테스트가 실패하는지 확인(컴파일 실패)**

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Settings.Tests.SettingLevelsTests|OpenMascotAI.Layout.Tests.SceneFontScaleTests", "-testResults", "$Proj\Logs\c4b_t2_red.xml", "-logFile", "$Proj\Logs\c4b_t2_red.log")
Show-CompileErrors "$Proj\Logs\c4b_t2_red.log"
```

Expected: 컴파일 실패, 결과 XML 없음 — `CS0117`(`'SettingsLayoutSpec'에는 'CallHeader'에 대한 정의가 포함되어 있지 않습니다.` 꼴 — `'VadHeader'`, `'SettingLevels.Ids'`의 `'VoiceVadPresent'`). 첫 오류 묶음에서 멈추면 일부 이름만 나온다.

- [ ] **Step 3: 글자 표·분류**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «// 떼어 낸다)·행 안 버튼 옮기기(ButtonMoves)·캐릭터·그래»:

바꾸기 전:
```csharp
// 떼어 낸다)·행 안 버튼 옮기기(ButtonMoves)·캐릭터·그래픽 탭 글자(캐릭터 앱 C4a)를 갖는다. 자비스는 코드가 행을 만들어 그 코드 순서가 진실이다
// (JarvisTabController.BuildRows). 기본 카드 안의 고급 줄(Settings/SettingLevels)은 행 순서(Rows)에서 카드 맨 아래에 모은다 — 런타임이 그 앞에
```
바꾼 뒤:
```csharp
// 떼어 낸다)·행 안 버튼 옮기기(ButtonMoves)·캐릭터·그래픽 탭 글자(캐릭터 앱 C4a)·소리·마이크 탭 글자와 받기 프리팹 글자(캐릭터 앱 C4b)를 갖는다. 자비스는 코드가 행을
// 만들어 그 코드 순서가 진실이다(JarvisTabController.BuildRows — 이 표는 그 탭 템플릿의 자리 글만 비운다). 기본 카드 안의 고급 줄(Settings/SettingLevels)은 행 순서(Rows)에서 카드 맨 아래에 모은다 — 런타임이 그 앞에
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `RenderingPathLabel` 근처:

바꾸기 전:
```csharp
        public const string RenderingPathLabel = "렌더링 방식(개발용)";   // loc-key

        // 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-2)으로 옛 탭이 합친 탭의 카드가 된 이름 — 베이커가 옮기며 붙이고, 트레이·자비스가 그 카드로 스크롤한다.
        /// <summary>'비밀번호 바꾸기' 카드 — 옛 비밀번호 탭의 카드를 잠금 탭으로 옮긴 이름.</summary>
```
바꾼 뒤:
```csharp
        public const string RenderingPathLabel = "렌더링 방식(개발용)";   // loc-key

        // 소리·마이크 탭 글자(캐릭터 앱 C4b — 스펙 2026-10-16 character-app-ui §3-4·§5). 씬 TMP 본문·프리팹 글이 되므로 번역 키다.
        /// <summary>'이름 부르면 대답' 카드 머리글(옛 '호출 명령어 설정').</summary>
        public const string CallHeader = "이름 부르면 대답";   // loc-key
        /// <summary>'말 시작·끝 감지 파일' 카드 머리글(옛 'VAD 안내' — 용어 사전 '말 시작·끝 감지'). 받기 줄의 꺼진 제목 자리에도 같은 말.</summary>
        public const string VadHeader = "말 시작·끝 감지 파일";   // loc-key
        /// <summary>스피커 카드의 출력 장치 줄 이름(옛 '출력 장치' — 드롭다운 템플릿의 글, SoundTabController가 그 템플릿을 복제한다).</summary>
        public const string OutputDeviceLabel = "소리 나올 장치";   // loc-key
        /// <summary>'이름 부르면 대답' 카드의 켜기 줄(옛 '호출 활성화' — 어떤 이름인지는 바로 아래 안내 줄이 보인다, 스펙 §14-13).</summary>
        public const string CallNowLabel = "이름을 부를 때만 대답하기";   // loc-key
        /// <summary>말 시작·끝 감지 파일이 없을 때 카드 안내(옛 'VAD 모델이 존재하지 않습니다…'). 받기를 멈추거나 실패한 뒤 AudioModelDownloader가 이 글로 되돌린다.</summary>
        public const string VadMissingText = "말 시작·끝 감지 파일이 없어요 — 음성 인식에 필요해요.";   // loc-key
        /// <summary>사용 조건 동의 줄 — 링크(TMP link 태그, 주소는 그대로)의 보이는 글만 해요체로.</summary>
        public const string VadAgreeLinkText = "<link=\"https://huggingface.co/deepghs/silero-vad-onnx\"><color=#0000EE><u>사용 조건에 동의해요</u></color></link>";   // loc-key
        /// <summary>받기 프리팹(DownLoad)의 동의 줄 기본 글 — 씬의 인스턴스는 링크 글(VadAgreeLinkText)로 덮어쓴다.</summary>
        public const string VadAgreeLabel = "사용 조건에 동의해요";   // loc-key
        /// <summary>받기 버튼(옛 '다운로드' — 관리 패널 다운로드 탭과 같은 말 [받기]·[받기 취소]·[다시 받기]). 받기 프리팹의 기본 글이고 AudioModelDownloader가 되돌려 쓴다.</summary>
        public const string VadDownloadButton = "받기";   // loc-key

        // 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-2)으로 옛 탭이 합친 탭의 카드가 된 이름 — 베이커가 옮기며 붙이고, 트레이·자비스가 그 카드로 스크롤한다.
        /// <summary>'비밀번호 바꾸기' 카드 — 옛 비밀번호 탭의 카드를 잠금 탭으로 옮긴 이름.</summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «/// 카드 만들기·행·버튼 옮기기를 먼저 한다). 카드 머리는 아래 P»:

바꾸기 전:
```csharp
        /// 카드 만들기·행·버튼 옮기기를 먼저 한다). 카드 머리는 아래 Pages의 Card 머리글, 드롭다운 선택지는 DropdownOptions가 바꾼다.
        /// 캐릭터 카드 확인 줄의 본문(CharacterConfirm/ConfirmText)은 런타임이 누를 때마다 덮어쓰는 자리 글이라 비운다(옛 합니다체 글이 번역 표·문구 게이트에 남지 않게).
```
바꾼 뒤:
```csharp
        /// 카드 만들기·행·버튼 옮기기를 먼저 한다), C4b는 소리·마이크 탭의 칸 이름·말 시작·끝 감지 파일 카드 글과 소리·마이크·자비스 탭 템플릿의 자리 글.
        /// 카드 머리는 아래 Pages의 Card 머리글, 드롭다운 선택지는 DropdownOptions가 바꾼다.
        /// 캐릭터 카드 확인 줄의 본문(CharacterConfirm/ConfirmText)과 행 템플릿 라벨(RowTemplate/Label — 옛 초기화 탭 줄을 복제한 흔적)은 런타임이 늘 덮어쓰는
        /// 자리 글이라 비운다(옛 합니다체 글이 번역 표·문구 게이트에 남지 않게).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — `OldEmotionImageHint` 근처:

바꾸기 전:
```csharp
        };

        /// <summary>옛 감정 이미지 안내 글(비교용 원문 — 합니다체).</summary>
        const string OldEmotionImageHint = "말풍선과 채팅 로그 프로필에 함께 쓰입니다. PNG/JPG, 투명 배경 권장. 비어 있으면 기본 이미지.";   // loc-ignore — 옛 글자는 비교용 원문
```
바꾼 뒤:
```csharp
            // ── 소리·마이크 탭(캐릭터 앱 C4b — 스펙 §3-4) ──
            (PagePath("Voice", "OutputCard/DropdownTemplate/Label"), "출력 장치", OutputDeviceLabel),   // loc-ignore — 옛 글자는 비교용 원문
            (PagePath("Voice", "CallCard/CallNow/CallNowText"), "호출 활성화", CallNowLabel),   // loc-ignore
            (PagePath("Voice", "VadCard/VadDownLoad/DownLoadSubject/DownLoadSubjectText"), "VAD 안내", VadHeader),   // loc-ignore — 꺼진 제목 자리(머리와 같은 말)
            (PagePath("Voice", "VadCard/VadDownLoad/DownLoadAnnounce"), OldVadAnnounce, VadMissingText),
            (PagePath("Voice", "VadCard/VadDownLoad/DownLoadAgree/DownLoadAgreeText"), OldVadAgreeLinkText, VadAgreeLinkText),
            (PagePath("Voice", "OutputCard/RowTemplate/Label"), OldRowTemplateLabel, ""),
            (PagePath("Voice", "SpeakerCard/RowTemplate/Label"), OldRowTemplateLabel, ""),
            (PagePath("Jarvis", "Card/RowTemplate/Label"), OldRowTemplateLabel, ""),
        };

        /// <summary>옛 감정 이미지 안내 글(비교용 원문 — 합니다체).</summary>
        const string OldEmotionImageHint = "말풍선과 채팅 로그 프로필에 함께 쓰입니다. PNG/JPG, 투명 배경 권장. 비어 있으면 기본 이미지.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 말 시작·끝 감지 파일 안내(비교용 원문 — 합니다체·금지어).</summary>
        const string OldVadAnnounce = "VAD 모델이 존재하지 않습니다.\n다운로드를 진행 할 수 있습니다.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 사용 조건 동의 줄(비교용 원문 — 합니다체, 씬 글 끝의 줄바꿈은 베이커가 비교 때 떼어 낸다).</summary>
        const string OldVadAgreeLinkText = "<link=\"https://huggingface.co/deepghs/silero-vad-onnx\"><color=#0000EE><u>모델의 사용 조항에 동의합니다.</u></color></link>";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>행 템플릿 라벨의 옛 자리 글(옛 초기화 탭 줄을 복제한 흔적 — 비교용 원문).</summary>
        const string OldRowTemplateLabel = "설정을 처음 상태로 되돌립니다";   // loc-ignore — 옛 글자는 비교용 원문
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «/// 나오지 않지만 번역 표 키라 문구 게이트(scripts/ui/ch»:

바꾸기 전:
```csharp
        /// 나오지 않지만 번역 표 키라 문구 게이트(scripts/ui/check_client_copy.py ③ 해요체)를 받는다.
        /// </summary>
        public static readonly IReadOnlyList<(string Prefab, string Path, string From, string To)> PrefabTexts = new[]
        {
            ("Assets/Prefabs/AlartDimmer Variant.prefab", "Alert/Main/Text (TMP)", "종료 하시겠습니까?", AlertDefaultBody),   // loc-ignore — 옛 글자는 비교용 원문
```
바꾼 뒤:
```csharp
        /// 나오지 않지만 번역 표 키라 문구 게이트(scripts/ui/check_client_copy.py ③ 해요체)를 받는다. 받기 프리팹(DownLoad — 소리·마이크 탭 말 시작·끝 감지 파일 카드,
        /// 캐릭터 앱 C4b)의 동의 줄은 씬이 링크 글로 덮어쓰고, 버튼 글은 씬이 덮어쓰지 않아 그대로 화면에 나온다([받기]).
        /// </summary>
        public static readonly IReadOnlyList<(string Prefab, string Path, string From, string To)> PrefabTexts = new[]
        {
            ("Assets/Prefabs/AlartDimmer Variant.prefab", "Alert/Main/Text (TMP)", "종료 하시겠습니까?", AlertDefaultBody),   // loc-ignore — 옛 글자는 비교용 원문
            ("Assets/Prefabs/DownLoad.prefab", "DownLoadAgree/DownLoadAgreeText", "모델의 사용 조항에 동의합니다.", VadAgreeLabel),   // loc-ignore — 옛 글자는 비교용 원문
            ("Assets/Prefabs/DownLoad.prefab", "DownLoadButton/DownLoadButtonText", "다운로드", VadDownloadButton),   // loc-ignore — 옛 글자는 비교용 원문
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs` — «["Voice"] = new[]»:

바꾸기 전:
```csharp
            ["Voice"] = new[]
            {
                new Card("OutputCard"),
                new Card("MicCard"),
                new Card("CallCard"),
                new Card("SpeakerCard"),
                new Card("VadCard"),
```
바꾼 뒤:
```csharp
            // 머리글 둘은 캐릭터 앱 C4b(스펙 §3-4) — 스피커·마이크·내 목소리만 듣기는 그대로.
            ["Voice"] = new[]
            {
                new Card("OutputCard"),
                new Card("MicCard"),
                new Card("CallCard", CallHeader),
                new Card("SpeakerCard"),
                new Card("VadCard", VadHeader),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs` — `VoiceVerdict` 근처:

바꾸기 전:
```csharp
            public const string VoiceVerdict = "voice.speakerVerdict";
        }
```
바꾼 뒤:
```csharp
            public const string VoiceVerdict = "voice.speakerVerdict";
            /// <summary>소리·마이크 — 말 시작·끝 감지 파일 카드의 '있음' 줄(캐릭터 앱 C4b — GUI/SettingsUi/VadCardView가 만든다, 파일이 있을 때만).</summary>
            public const string VoiceVadPresent = "voice.vadPresent";
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs` — «Row("Voice", "CallCard/CallNow", Setting»:

바꾸기 전:
```csharp
            Row("Voice", "CallCard/CallNow", SettingLevel.Basic, "voice.callNow"),
            Row("Voice", "CallCard/CallNameHint", SettingLevel.Basic),                          // 런타임 안내 줄(CallNameHintLine)
            Row("Voice", "SpeakerCard", SettingLevel.Basic, "voice.speakerThreshold"),          // 줄은 코드가 만든다(VoiceTabController)
            CodeRow(Ids.VoiceVerdict, "Voice", SettingLevel.Advanced),                          // 최근 판정(숫자)
            Row("Voice", "VadCard/VadDownLoad", SettingLevel.Basic),                            // 말 시작·끝 감지 파일(없을 때만 — 상황)
```
바꾼 뒤:
```csharp
            Row("Voice", "MicCard/MicHint", SettingLevel.Basic),                                // 런타임 안내 줄(UiRuntimeBootstrap.AddMicHint — 서버의 음성 인식·트레이 '마이크', C4b)
            Row("Voice", "CallCard/CallNow", SettingLevel.Basic, "voice.callNow"),
            Row("Voice", "CallCard/CallNameHint", SettingLevel.Basic),                          // 런타임 안내 줄(CallNameHintLine)
            Row("Voice", "SpeakerCard", SettingLevel.Basic, "voice.speakerThreshold"),          // 줄은 코드가 만든다(VoiceTabController)
            CodeRow(Ids.VoiceVerdict, "Voice", SettingLevel.Advanced),                          // 마지막 판정(숫자)
            Row("Voice", "VadCard/VadDownLoad", SettingLevel.Basic),                            // 말 시작·끝 감지 파일 받기 줄(없을 때만 — 상황, VadCardView)
            CodeRow(Ids.VoiceVadPresent, "Voice", SettingLevel.Advanced),                       // 그 카드의 '있음' 줄(있을 때만 — 상황, VadCardView)
```

- [ ] **Step 4: 베이크 전 — 컴파일과 표 테스트**

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Settings.Tests.SettingLevelsTests|OpenMascotAI.Layout.Tests.SceneFontScaleTests", "-testResults", "$Proj\Logs\c4b_t2_pre.xml", "-logFile", "$Proj\Logs\c4b_t2_pre.log")
Read-TestRun "$Proj\Logs\c4b_t2_pre.xml"
Show-CompileErrors "$Proj\Logs\c4b_t2_pre.log"
```

Expected: `total=61 passed=58 failed=3`(SettingsLayoutSpec 28 + SettingLevels 31 + SceneFontScale 2), 실패는 굽기 전이라 실패하는 셋 `MainScene_CarriesCharacterAndGraphicsTexts`(새 글·새 머리가 씬에 없다)·`MainScene_HasNoOldSoundMicTexts`(옛 글이 씬에 있다)·`Prefabs_CarryTheNewTexts`(받기 프리팹이 옛 글), `error CS` 없음(에디터 베이커·런타임 모두 컴파일된다). 다른 테스트가 실패하면 표(Step 3)를 고친다 — 굽기 전에 표가 맞아야 SelfCheck가 통과한다.

- [ ] **Step 5: 베이크(스크래치 사본) — `SettingsLayoutBaker` → `SettingTabOrderBaker`**

Step 4의 `Sync-Scratch` 뒤 사본은 실제 저장소와 같다. 베이커를 순서대로 한 번씩 돌린다(각각 Unity 한 번 — 베이커가 씬을 열고 저장한다, 프리팹 글자는 프리팹 에셋을 사본으로 열어 고친 뒤 저장한다):

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
$code = Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake", "-logFile", "$Proj\Logs\c4b_bake_layout.log")
"exit=$code"; Show-CompileErrors "$Proj\Logs\c4b_bake_layout.log"
Show-BakeLog "$Proj\Logs\c4b_bake_layout.log" "SettingsLayoutBaker"
```

Expected: `exit=0`, `error CS` 없음, `Exception` 줄 없음, 그리고 이 줄들(`전 …` 줄은 굽기 전 카드 목록이라 넘어간다):
- `[SettingsLayoutBaker] 프리팹 글자: Assets/Prefabs/DownLoad.prefab DownLoadAgree/DownLoadAgreeText «모델의 사용 조항에 동의합니다.» → «사용 조건에 동의해요»`
- `[SettingsLayoutBaker] 프리팹 글자: Assets/Prefabs/DownLoad.prefab DownLoadButton/DownLoadButtonText «다운로드» → «받기»`
- `[SettingsLayoutBaker] SelfCheck 통과 — 탭 합치기·씬 글자 43곳·창 제목 2곳·설정 초기화 카드·3D 보기 카드·버튼 옮기기 1곳·프리팹 글자 3곳`
- `[SettingsLayoutBaker] OK — Menu: … | Graphic: … | Voice: OutputCard → MicCard → CallCard → SpeakerCard → VadCard | …`(카드 순서는 모든 페이지가 C4a 끝과 같다 — 이 Task는 카드를 옮기지 않는다)

`SelfCheck 실패: …`나 `…(드리프트)` 예외가 나오면 씬은 저장되지 않았다(프리팹은 그 앞에서 저장됐을 수 있다) — 메시지가 가리키는 표(Step 3)를 고치고, `Sync-Scratch`(사본의 씬·프리팹을 실제 것으로 되돌린다)부터 다시 한다. 예외 `…: 글이 «…» — 옛 «…»도 새 «…»도 아니다(드리프트)`는 C4a 뒤 다른 일이 그 글을 바꾼 것이니 멈추고 보고한다. 이어서:

```powershell
$code = Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingTabOrderBaker.Bake", "-logFile", "$Proj\Logs\c4b_bake_tabs.log")
"exit=$code"; Show-BakeLog "$Proj\Logs\c4b_bake_tabs.log" "SettingTabOrderBaker"
Show-BakeChanges
```

Expected: `exit=0`, `[SettingTabOrderBaker] 세로 예산 — …`·`[SettingTabOrderBaker] OK — Nav_Live2D=캐릭터 / Nav_그래픽=그래픽 / …`(11탭 그대로 — 나브 버튼 삭제 줄은 없다), `Show-BakeChanges`: `바뀜: Assets\Prefabs\DownLoad.prefab`·`바뀜: Assets\Scenes\MainScene.unity` 두 줄(차례는 상관없다). 다른 파일이 보이면 옮기지 말고 무엇인지 본다(베이커가 이 둘 말고 다른 애셋을 고칠 일은 없다).

- [ ] **Step 6: 구운 씬·프리팹을 실제 저장소로, 멱등 확인**

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
Copy-BakedFile $Scene
Copy-BakedFile $Prefab
git diff --stat -- OpenMascotAI_Client/Assets/Scenes/MainScene.unity OpenMascotAI_Client/Assets/Prefabs/DownLoad.prefab
Sync-Scratch
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake", "-logFile", "$Proj\Logs\c4b_bake_layout2.log") | Out-Null
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.SettingTabOrderBaker.Bake", "-logFile", "$Proj\Logs\c4b_bake_tabs2.log") | Out-Null
Show-BakeLog "$Proj\Logs\c4b_bake_layout2.log" "SettingsLayoutBaker" | Select-String "프리팹 글자:|SelfCheck"
Test-FileSame $Scene
Test-FileSame $Prefab
```

Expected: `Copy-BakedFile` 둘 다 `True`; `git diff --stat`에 두 파일 — 씬 `12 insertions(+), 12 deletions(-)`(계획을 확인할 때 잰 수 — 씬 글자 8곳·카드 머리 2곳의 글 줄과 덮어쓰기 값만, 여러 줄로 접힌 글 포함; 카드·행 구조는 바뀌지 않는다), 프리팹 `2 insertions(+), 2 deletions(-)`(본문 `m_text` 두 줄이 새 글의 유니코드 이스케이프로); 두 번째 굽기에는 `프리팹 글자: …` 줄이 없고 `SelfCheck 통과` 줄만 있다; `Test-FileSame` 둘 다 `True`(다시 구워도 같다 — 멱등). 프리팹에 다른 줄까지 바뀌었으면 `git diff`로 본다 — Unity가 프리팹을 다시 쓰며 직렬화 꼴만 맞춘 줄(값이 같은 필드의 순서·기본값 줄)이면 보고서에 적고 진행하고, 다른 오브젝트·값이 바뀌었으면 멈춘다(커밋하지 않는다). `Test-FileSame`이 `False`면 두 파일을 `git diff --no-index`로 견줘 무엇이 매번 바뀌는지 보고 멈춘다.

- [ ] **Step 7: 베이크 뒤 테스트**

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests|OpenMascotAI.Settings.Tests.SettingLevelsTests|OpenMascotAI.Layout.Tests.SceneFontScaleTests", "-testResults", "$Proj\Logs\c4b_t2.xml", "-logFile", "$Proj\Logs\c4b_t2.log")
Read-TestRun "$Proj\Logs\c4b_t2.xml"
```

Expected: `total=61 passed=61 failed=0`.

- [ ] **Step 8: 번역 표 — `sync` 한 번, 채움 하나**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +8 −6 → 1023개`, `web: +0 −0 → 1702개`. 지운 것은 씬·프리팹에서 사라진 옛 글 여섯("출력 장치"·"호출 활성화"·"VAD 안내"·옛 안내 "VAD 모델이 존재하지 않습니다.\n다운로드를 진행 할 수 있습니다."·옛 동의 링크 글(끝에 줄바꿈이 붙은 꼴)·프리팹의 옛 동의 글 "모델의 사용 조항에 동의합니다."), 더한 것은 아래 채움의 항목이다("설정을 처음 상태로 되돌립니다"는 일반 탭 '설정 초기화' 줄에 남아 지워지지 않고, 옛 머리 "호출 명령어 설정"은 씬의 옛 제목 잔재(CallTitle)에 남아 지워지지 않는다, "다운로드"는 받기 코드가 아직 부른다 — Task 3에서 빠진다). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c4b_t2_client.json`

```json
{
 "<link=\"https://huggingface.co/deepghs/silero-vad-onnx\"><color=#0000EE><u>사용 조건에 동의해요</u></color></link>": "<link=\"https://huggingface.co/deepghs/silero-vad-onnx\"><color=#0000EE><u>I agree to the terms of use</u></color></link>",
 "말 시작·끝 감지 파일": "Voice detection file",
 "말 시작·끝 감지 파일이 없어요 — 음성 인식에 필요해요.": "The voice detection file is missing - speech recognition needs it.",
 "받기": "Download",
 "사용 조건에 동의해요": "I agree to the terms of use",
 "소리 나올 장치": "Output device",
 "이름 부르면 대답": "Answer when called by name",
 "이름을 부를 때만 대답하기": "Answer only when called by name"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c4b_t2_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `client: 8개 채움`, `[]`, `OK`. 동의 링크 글의 영어는 링크 태그·주소를 그대로 두고 보이는 글만 "I agree to the terms of use"로(한국어 키와 같은 꼴 — 영어 화면에서도 같은 주소가 열린다; 번역 표 `report`는 `{0}` 자리표시자만 견주고 태그는 보지 않으니 채움 글을 눈으로 한 번 더 본다).

- [ ] **Step 9: 정적 게이트 — 동의 줄 예외 둘, 기준치 줄이기, 스크립트 테스트**

```powershell
& $PY scripts/ui/check_client_copy.py
```

Expected: 종료 코드 1 — 새 위반 둘 `banned|ko|engine-names||<link="https://huggingface.co/deepghs/silero-vad-onnx"><color=#0000EE><u>사용 조건에 동의해요</u></color></link>`·`banned|en|engine-names||…`(같은 글 — 영어 쪽), 고쳐짐 9(아래), `위반 167건 · 기준치 171건 · 예외 3건 · 새 위반 2 · 고쳐짐 9`. 새 위반은 링크 주소 안의 'onnx'다 — 화면에 보이는 글은 "사용 조건에 동의해요"뿐이고(TMP link 태그는 보이지 않는다, 실빌드 글 쏟기는 태그를 걷은 글을 본다 — Task 5) 주소는 받기 출처라 바꾸지 않는다. 그래서 근거와 함께 예외로 둔다(정적 게이트의 머리 주석 — "고급 전용·사용자 데이터 틀은 exceptions에 근거와 함께"와 같은 자리). 다른 새 위반이 있으면 멈추고 그 문구(또는 채움의 영어)를 고친다.

예외 두 줄을 도구가 쓰는 꼴(id 순, 한 칸 들여쓰기)로 더한다:

편집 `scripts/ui/client_copy_gate.json` — «"id": "banned|en|vsync||수직 동기화(VSync)",»:

바꾸기 전:
```json
   "id": "banned|en|vsync||수직 동기화(VSync)",
   "reason": "그래픽 탭 '프레임' 카드(고급 전용) 칸 이름 — 고급 화면은 기술 이름을 쉬운 말과 함께 쓴다(스펙 2026-10-16 character-app-ui §3-2·§5-1, 캐릭터 앱 C4a)"
```
바꾼 뒤:
```json
   "id": "banned|en|engine-names||<link=\"https://huggingface.co/deepghs/silero-vad-onnx\"><color=#0000EE><u>사용 조건에 동의해요</u></color></link>",
   "reason": "소리·마이크 탭 '말 시작·끝 감지 파일' 카드의 사용 조건 동의 줄 — 'onnx'는 화면에 보이지 않는 링크 주소(TMP link 태그) 안에만 있고 보이는 글은 '사용 조건에 동의해요'다(글 쏟기는 태그를 걷은 글을 본다 — 스펙 2026-10-16 character-app-ui §3-4·§10-1, 캐릭터 앱 C4b)"
  },
  {
   "id": "banned|en|vsync||수직 동기화(VSync)",
   "reason": "그래픽 탭 '프레임' 카드(고급 전용) 칸 이름 — 고급 화면은 기술 이름을 쉬운 말과 함께 쓴다(스펙 2026-10-16 character-app-ui §3-2·§5-1, 캐릭터 앱 C4a)"
  },
  {
   "id": "banned|ko|engine-names||<link=\"https://huggingface.co/deepghs/silero-vad-onnx\"><color=#0000EE><u>사용 조건에 동의해요</u></color></link>",
   "reason": "소리·마이크 탭 '말 시작·끝 감지 파일' 카드의 사용 조건 동의 줄 — 'onnx'는 화면에 보이지 않는 링크 주소(TMP link 태그) 안에만 있고 보이는 글은 '사용 조건에 동의해요'다(글 쏟기는 태그를 걷은 글을 본다 — 스펙 2026-10-16 character-app-ui §3-4·§10-1, 캐릭터 앱 C4b)"
```

옛 씬 글이 사라져 기준치 9건이 고쳐졌다(옛 안내 — 금지어 'VAD' 한국어·영어·합니다체 셋, 옛 머리 'VAD 안내' 한국어·영어 둘, 옛 동의 링크 글 — 금지어 'onnx' 한국어·영어·합니다체 셋, 프리팹의 옛 동의 글 — 합니다체 하나):

```powershell
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: 첫 실행 종료 코드 1 — `고쳐짐(기준치에서 지운다 — --prune): …` 9줄(옛 안내·옛 동의 링크 글은 줄바꿈이 든 글이라 출력이 여러 줄로 보인다), `위반 167건 · 기준치 171건 · 예외 5건 · 새 위반 0 · 고쳐짐 9`; `--prune` → `기준치 −9 · 예외 −0 → 기준치 162건`; 다시 → `위반 167건 · 기준치 162건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`(위반 167 = 기준치 162 + 예외 5); `P+3 passed, S skipped`(Task 0 끝과 같은 수).

- [ ] **Step 10: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingsLayoutSpec.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SettingLevels.cs OpenMascotAI_Client/Assets/Scenes/MainScene.unity OpenMascotAI_Client/Assets/Prefabs/DownLoad.prefab OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingsLayoutSpecTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SettingLevelsTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 소리·마이크 탭 글자 표와 베이크 — 카드 머리 '이름 부르면 대답'·'말 시작·끝 감지 파일', 칸 '소리 나올 장치'·'이름을 부를 때만 대답하기', 받기 줄 안내·사용 조건 동의 해요체(링크 주소 그대로), 받기 프리팹 [받기]·동의 기본 글, 행 템플릿 자리 글 셋 비움, 마이크 안내 줄 기본·'있음' 줄 고급 분류, SettingsLayoutBaker → SettingTabOrderBaker로 MainScene·DownLoad.prefab 베이크(멱등 확인), 번역 표 sync, 정적 게이트 기준치 171 → 162·동의 줄 링크 주소 예외 — 스펙 2026-10-16 character-app-ui §3-4·§5, 캐릭터 앱 C4b

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 3: 소리·마이크 탭 런타임 — 스피커·마이크 안내, 말 시작·끝 감지 파일 카드 보임, 내 목소리 카드 문구·'▸ 자세히'·위험색·엄격도 보기·"고급" 소제목, 녹음·받기 글 해요체

화면에 붙인다(스펙 §3-4·§4-3·§4-5·§5-1·§5-2). ① 스피커 카드 안내(`SoundTabController`) — 옛 합니다체 장치 설명("캐릭터 목소리가 나올 장치와 크기입니다. …") 대신 `SoundMicText.OutputHint`(관리 패널 '목소리·듣기' — C3의 `PanelScreens.VoiceListening`; 장치는 고르면 바로 들리고 [확인]으로 저장되는 설정 창 규칙 그대로라 따로 적지 않는다). ② 마이크 카드의 새 안내 줄(`UiRuntimeBootstrap.Voice.AddMicHint`) — 스피커 카드의 행 템플릿을 복제한 안내 줄(`TemplateRowFactory.Note`)을 마이크 카드 맨 아래에 두고 이름을 단계 표의 `MicHint`로(Task 2 — 기본), 이름 부르면 대답 카드의 안내 줄과 같은 꼴·같은 설치 자리(기동 자가 점검보다 먼저). ③ 새 `GUI/SettingsUi/VadCardView`(소리·마이크 페이지에 붙는다): 파일이 없으면 어느 보기에서나 받기 줄(받기 프리팹), 있으면 기본 보기에서 카드째 숨기고(머리만 남은 빈 카드를 보이지 않는다) 고급 보기에서 '있음' 줄 하나(코드 Id `voice.vadPresent` — 고급 표지) — 판정은 Task 1의 순수 규칙, 여기는 '있음' 줄을 만들고 `SettingLevelTag.SetContext`만 한다. 다시 맞추는 때는 페이지가 보일 때(옛 `SettingController.OnTabVoice`의 두 줄을 옮겼다)·'고급 설정 보기'가 바뀔 때(`SettingsViewFilter.ViewChanged`)·받기가 성공해 끝날 때(`AudioModelDownloader.DownloadBusyChanged`); 받는 중·실패 글이 있는 동안 진행 칸은 건드리지 않는다. 검사 인자 `-vadmissing`이면 파일이 있어도 없는 화면. ④ 내 목소리 카드(`VoiceTabController*`): 문구를 Task 1의 `SoundMicText`로(상태 줄은 서버 답 판정으로, 관리 패널 화면 이름 '내 목소리 인식 모델'·'다운로드'), 서버가 준 실패 코드는 상태 줄 바로 아래 C2의 `DetailToggle`('▸ 자세히' — 글이 없으면 줄째 숨는다), 등록 지우기 줄([지우기] 위험색 — 캐릭터 카드 [삭제]와 같은 색), 엄격도 값은 보기를 따른다(바뀌면 바로 다시 그린다), 마지막 판정 줄은 카드 맨 아래로 내리고 그 앞에 "고급" 소제목(새 `SettingsViewFilter.InsertCodeAdvancedHeader` — 씬 카드의 소제목과 같은 이름·모양, 판정 줄과 같은 코드 Id 표지라 함께 숨는다; C2 계획이 C4로 미룬 '소리·마이크 코드 줄의 "고급" 소제목'), `TryGetComponent`. ⑤ 녹음 실패 글(`UtteranceSampler`·`MicrophoneRecord` — 상태 줄에 그대로 뜬다)과 받기 진행·실패 글(`AudioModelDownloader` — [받기]·[받기 취소]·[다시 받기], 실패는 무슨 일인지 + 할 일, C3이 넘긴 기본 갈래 '오류 발생' 포함; 원문은 지금처럼 로그에)을 해요체로.

이 Task는 런타임 배선이라 새 EditMode 테스트가 없다 — 판정·문구는 Task 1이 시험했고, 화면은 Task 5의 실빌드 글 쏟기와 Task 6 캡처가 본다.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VadCardView.cs` (+ `.meta`)
- Modify: `…/GUI/SettingsUi/SoundTabController.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.Voice.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.cs`, `…/GUI/SettingsUi/SettingController.Tabs.cs`, `…/GUI/SettingsUi/SettingsViewFilter.cs`, `…/GUI/SettingsUi/VoiceTabController.cs`, `…/GUI/SettingsUi/VoiceTabController.Status.cs`, `…/GUI/SettingsUi/VoiceTabController.Flow.cs`, `…/AudioBridge/UtteranceSampler.cs`, `…/AudioBridge/MicrophoneRecord.cs`, `…/Server/Downloads/AudioModelDownloader.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구)

- [ ] **Step 1: 스피커 안내와 마이크 안내 줄**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SoundTabController.cs` — «// 설정창 '사운드' 탭 컨트롤러 — 출력 장치 드롭다운·볼륨 슬라이더»:

바꾸기 전:
```csharp
// 설정창 '사운드' 탭 컨트롤러 — 출력 장치 드롭다운·볼륨 슬라이더·소리 테스트·오류 안내 행을 템플릿에서 조립하고 BindingSet에 등록한다.
// UiRuntimeBootstrap.Tabs가 페이지에 AddComponent 후 Bind(page, installer)를 부른다(false면 걷어 간다). 적용은 SoundOutputApplier.
// EN: Settings 'Sound' tab: builds output-device/volume/test rows from baked templates, registers them in the
//     BindingSet and previews changes through SoundOutputApplier. Attached and bound by UiRuntimeBootstrap.Tabs.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using System.Linq;
using OpenMascotAI.Audio;
using OpenMascotAI.AudioBridge;
```
바꾼 뒤:
```csharp
// 설정창 '소리·마이크' 탭 스피커 카드(옛 사운드 탭) 컨트롤러 — 소리 나올 장치 드롭다운·볼륨 슬라이더·소리 테스트·오류 안내·카드 안내 행을 템플릿에서 조립하고
// BindingSet에 등록한다. 장치 줄 이름은 드롭다운 템플릿의 글(SettingsLayoutSpec 글자 표가 굽는다), 안내 줄은 Settings/SoundMicText(캐릭터 앱 C4b).
// UiRuntimeBootstrap.Tabs가 페이지에 AddComponent 후 Bind(page, installer)를 부른다(false면 걷어 간다). 적용은 SoundOutputApplier.
// EN: Speaker card of the 'Sound & mic' settings tab: builds output-device/volume/test/hint rows from baked templates, registers them
//     in the BindingSet and previews changes through SoundOutputApplier. Attached and bound by UiRuntimeBootstrap.Tabs.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using System.Linq;
using OpenMascotAI.Audio;
using OpenMascotAI.AudioBridge;
using OpenMascotAI.Intro;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SoundTabController.cs` — «_relay = page.GetComponent<PageVisibilit»:

바꾸기 전:
```csharp
            _relay = page.GetComponent<PageVisibilityRelay>() ?? page.gameObject.AddComponent<PageVisibilityRelay>();
```
바꾼 뒤:
```csharp
            // 이미 있으면 그것을 — 'GetComponent() ?? AddComponent()'는 Unity의 파괴된 오브젝트 판정을 건너뛴다(C3 검토 후속 M11과 같은 규칙)
            if (!page.TryGetComponent(out _relay)) _relay = page.gameObject.AddComponent<PageVisibilityRelay>();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SoundTabController.cs` — «TemplateRowFactory.Note(_rowTemplate, _c»:

바꾸기 전:
```csharp
            TemplateRowFactory.Note(_rowTemplate, _card,
                Loc.T("캐릭터 목소리가 나올 장치와 크기입니다. 장치는 고르는 즉시 바뀌고, 확인을 눌러야 저장됩니다. 연결되지 않은 장치는 '(연결 안 됨)'으로 표시되며 그동안 시스템 기본 장치로 재생합니다."));
```
바꾼 뒤:
```csharp
            // 카드 안내 — 캐릭터 목소리를 켜는 곳(서버의 관리 패널 '목소리·듣기', 스펙 2026-10-16 character-app-ui §3-4). 장치는 고르면 바로 들리고 [확인]으로 저장되는
            // 설정 창 규칙 그대로라 따로 적지 않는다(연결되지 않은 장치는 드롭다운이 '(연결 안 됨)'으로 보인다).
            TemplateRowFactory.Note(_rowTemplate, _card, SoundMicText.OutputHint(PanelScreens.VoiceListening));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Voice.cs` — «// "호출 활성화" 토글 아래 안내 줄(CallNameHintLine,»:

바꾸기 전:
```csharp
// "호출 활성화" 토글 아래 안내 줄(CallNameHintLine, C11)도 여기서 붙인다(Install이 부른다).
// EN: Voice-tab slice — binds VoiceTabController to the SpeakerCard and creates the one-shot UtteranceSampler recorder
//     (called from InstallSettingsBindings right after WireJarvis), and adds the call-activation hint line (C11).
```
바꾼 뒤:
```csharp
// '이름을 부를 때만 대답하기' 토글 아래 안내 줄(CallNameHintLine, C11)과 마이크 카드 안내 줄(AddMicHint — 캐릭터 앱 C4b)도 여기서 붙인다(Install이 부른다).
// EN: Voice-tab slice — binds VoiceTabController to the SpeakerCard and creates the one-shot UtteranceSampler recorder
//     (called from InstallSettingsBindings right after WireJarvis), and adds the call-name hint line (C11) and the mic hint line (C4b).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Voice.cs` — `MicHintName` 근처:

바꾸기 전:
```csharp
        }
    }
```
바꾼 뒤:
```csharp
        }

        /// <summary>마이크 카드 안내 줄 이름 — Settings/SettingLevels의 "Voice/MicCard/MicHint"(기본)와 같은 이름.</summary>
        const string MicHintName = "MicHint";

        /// <summary>
        /// 소리·마이크 탭 마이크 카드의 '마이크 장치' 줄 아래 안내 줄(스펙 2026-10-16 character-app-ui §3-4, 캐릭터 앱 C4b) — "말로 대화하려면 서버에서 음성 인식을 켜고
        /// (관리 패널 '목소리·듣기') 트레이 메뉴 '마이크'를 켜세요." 마이크 카드에는 행 템플릿이 없어 스피커 카드의 템플릿을 안내 줄로 복제한다(TemplateRowFactory.Note —
        /// 글 길이만큼 늘어난다). 단계 표·기동 자가 점검보다 먼저(Install 11-6) 만들어 표의 줄 이름으로 찾게 한다(멱등 — 이미 있으면 그대로).
        /// </summary>
        static void AddMicHint(RectTransform settingRt)
        {
            var content = settingRt != null ? settingRt.Find("ContentArea/Voice/Viewport/Content") : null;
            var card = content != null ? content.Find("MicCard") : null;
            var template = content != null ? content.Find("OutputCard/" + SoundCardNames.RowTemplate) as RectTransform : null;
            if (card == null || template == null)
            {
                Debug.LogWarning("[UiBootstrap] 마이크 카드 안내 줄 생략 — 마이크 카드 " + (card != null) + ", 스피커 카드 RowTemplate " + (template != null));
                return;
            }
            if (card.Find(MicHintName) != null) return;
            var text = TemplateRowFactory.Note(template, card, OpenMascotAI.Settings.SoundMicText.MicHint(OpenMascotAI.Intro.PanelScreens.VoiceListening));
            if (text == null) { Debug.LogWarning("[UiBootstrap] 마이크 카드 안내 줄을 만들지 못함(템플릿 라벨 없음)"); return; }
            text.transform.parent.name = MicHintName;   // Note 줄의 이름("Note")을 단계 표의 이름으로
        }
    }
```

- [ ] **Step 2: 말 시작·끝 감지 파일 카드**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VadCardView.cs`

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/VadCardView.cs
// 소리·마이크 탭 '말 시작·끝 감지 파일' 카드의 보임(스펙 2026-10-16 character-app-ui §3-4·§4-5, 캐릭터 앱 C4b) — 파일이 없으면 어느 보기에서나 받기 줄(받기 프리팹
// DownLoad — AudioModelDownloader가 받는다), 있으면 기본 보기에서 카드째 숨기고(머리만 남은 빈 카드를 보이지 않는다) 고급 보기에서 '있음' 줄 하나.
// 판정은 순수 Settings/SettingsViewRules.VoiceDetectionCardVisible, 여기는 '있음' 줄을 만들고 SetContext만 한다(보이고 숨기는 것은 SetActive만 — 투명 창 알파 0 금지).
// 다시 맞추는 때: 페이지가 보일 때(OnEnable — 이 컴포넌트는 소리·마이크 페이지에 붙는다, 옛 SettingController.OnTabVoice의 두 줄을 옮겼다), '고급 설정 보기'가
// 바뀔 때(SettingsViewFilter.ViewChanged), 받기가 성공해 끝날 때(AudioModelDownloader.DownloadBusyChanged). 받는 중·실패 글이 있는 동안 진행 칸은 건드리지 않는다.
// 검사 인자 -vadmissing이면 파일이 있어도 없는 화면으로 보인다(받기 줄의 글 쏟기·캡처용 — 파일·마이크·저장값은 그대로, Settings/UiDebugArgs).
// '있음' 줄은 스피커 카드의 행 템플릿을 복제한 안내 줄(TemplateRowFactory.Note) — 코드 줄 Id SettingLevels.Ids.VoiceVadPresent(고급)로 표지를 단다.
// UiRuntimeBootstrap.Install이 설정 창 보기 거르기(SettingsViewFilter.Install) 뒤에 Install을 부른다. 메인스레드 전용.
// EN: Visibility of the 'voice detection file' card on the Sound & mic tab — download row whenever the file is missing, otherwise the
//     card hides in the simple view and shows one 'present' line in the advanced view. Re-applied on page enable, view change and a
//     successful download; -vadmissing forces the missing view for unattended checks.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Server.Downloads;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>'말 시작·끝 감지 파일' 카드 보임 — 받기 줄·'있음' 줄·카드(스펙 §3-4, 캐릭터 앱 C4b).</summary>
    public sealed class VadCardView : MonoBehaviour
    {
        /// <summary>'있음' 줄 이름(카드 직계 자식).</summary>
        public const string PresentRowName = "VadPresent";

        Transform _card;
        GameObject _download, _status, _present;
        AudioModelDownloader _downloader;
        bool _forceMissing;   // -vadmissing — 그 실행에서만 파일이 없는 화면으로

        /// <summary>
        /// 소리·마이크 페이지에 붙여 '있음' 줄을 만들고(멱등 — 이미 있으면 그 줄) 지금 상태로 맞춘다. 카드·스피커 카드 행 템플릿·받기 구성 가운데 하나라도 없으면
        /// 경고 한 줄과 null(그때는 받기 줄이 씬의 처음 상태로 남는다).
        /// </summary>
        public static VadCardView Install(RectTransform settingRt, AudioModelDownloader downloader)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/Voice") : null;
            var card = page != null ? page.Find("Viewport/Content/VadCard") : null;
            var template = page != null ? page.Find("Viewport/Content/OutputCard/" + SoundCardNames.RowTemplate) as RectTransform : null;
            if (card == null || template == null || downloader == null || downloader.VadDownloadScreen == null)
            {
                Debug.LogWarning("[SettingsView] 말 시작·끝 감지 파일 카드 보임 생략 — 카드 " + (card != null) + ", 스피커 카드 RowTemplate " + (template != null)
                                 + ", 받기 " + (downloader != null && downloader.VadDownloadScreen != null));
                return null;
            }
            // 이미 있으면 그것을 — 'GetComponent() ?? AddComponent()'는 Unity의 파괴된 오브젝트 판정을 건너뛴다(C3 검토 후속 M11과 같은 규칙)
            if (!page.TryGetComponent(out VadCardView view)) view = page.gameObject.AddComponent<VadCardView>();
            view.Build(card, template, downloader);
            return view;
        }

        /// <summary>'있음' 줄을 만들고 표지를 달고, 보기·받기 알림을 구독한 뒤 한 번 맞춘다.</summary>
        void Build(Transform card, RectTransform template, AudioModelDownloader downloader)
        {
            _card = card;
            _downloader = downloader;
            _download = downloader.VadDownloadScreen;
            _status = downloader.VadDownloadStatus;
            _forceMissing = UiDebugArgs.VadMissing(Environment.GetCommandLineArgs());
            var row = card.Find(PresentRowName);
            if (row == null)
            {
                var text = TemplateRowFactory.Note(template, card, SoundMicText.VoiceDetectionFilePresent);
                if (text != null) { row = text.transform.parent; row.name = PresentRowName; }   // Note 줄의 이름("Note")을 찾기·표지용 이름으로
            }
            _present = row != null ? row.gameObject : null;
            if (_present != null) SettingsViewFilter.TagCodeRow(_present, SettingLevels.Ids.VoiceVadPresent);
            SettingsViewFilter.ViewChanged -= OnViewChanged;
            SettingsViewFilter.ViewChanged += OnViewChanged;
            _downloader.DownloadBusyChanged -= OnDownloadBusyChanged;
            _downloader.DownloadBusyChanged += OnDownloadBusyChanged;
            Refresh(true);
            Debug.Log("[SettingsView] 말 시작·끝 감지 파일 카드 설치 — 파일 " + (FileExists ? "있음" : "없음") + (_forceMissing ? "(-vadmissing — 없는 화면)" : ""));   // loc-ignore 로그 전용
        }

        /// <summary>구독 해제(ViewChanged는 새 씬을 읽을 때도 비워진다 — SettingsViewFilter.ResetForScene).</summary>
        void OnDestroy()
        {
            SettingsViewFilter.ViewChanged -= OnViewChanged;
            if (_downloader != null) _downloader.DownloadBusyChanged -= OnDownloadBusyChanged;
        }

        /// <summary>페이지가 보일 때(탭을 열 때) — 그 사이 파일이 생겼거나(받기·시작 화면) 지워졌을 수 있다. Install 전(AddComponent 순간)이면 아무것도 안 한다.</summary>
        void OnEnable()
        {
            if (_card != null) Refresh(true);
        }

        /// <summary>'고급 설정 보기'가 바뀌었다 — 카드 보임만 다시(진행 칸의 실패 글은 그대로).</summary>
        void OnViewChanged(bool advanced) => Refresh(false);

        /// <summary>받기가 끝났다 — 성공해 파일이 생겼을 때만 다시 맞춘다(실패·취소면 받기 줄과 그 글을 그대로 둔다).</summary>
        void OnDownloadBusyChanged(bool busy)
        {
            if (!busy && RuntimeState.IsExistedVad) Refresh(false);
        }

        /// <summary>파일이 있다고 보는가 — -vadmissing 실행이면 늘 없다.</summary>
        bool FileExists => RuntimeState.IsExistedVad && !_forceMissing;

        /// <summary>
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
        }
    }
}
```

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VadCardView.cs.meta`

```text
fileFormatVersion: 2
guid: a9a402826c51451a9da8bafde9ea9f24
```

탭을 열 때 받기 줄을 고르던 두 줄을 지운다(이제 `VadCardView`가 페이지가 보일 때 맞춘다):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Tabs.cs` — `OnTabVoice` 근처:

바꾸기 전:
```csharp
        /// <summary>음성 탭 — 서버 폴링을 멈추고 VAD 모델 유무에 따라 다운로드 화면/상태를 고른 뒤 페이지 전환.</summary>
        public void OnTabVoice()
        {
            OnStopServerStatus();

            // 구 GPU 매칭 게이트(로컬 전사 모델의 VRAM 검사 전제)는 서버 ASR 전환으로 삭제 —
            // 음성 탭은 항상 열리고 VAD 모델 유무만 분기한다.
            _audioModelDownloader.VoiceList.SetActive(true);
            // 말 시작·끝 감지 파일 카드는 단계 표지가 붙을 수 있는 줄(스펙 §4-5) — 단계가 숨긴 동안 덮어 켜지 않게 SetContext로(C1 검토 후속 M6)
            SettingLevelTag.SetContext(_audioModelDownloader.VadDownloadScreen, !RuntimeState.IsExistedVad);
            SettingLevelTag.SetContext(_audioModelDownloader.VadDownloadStatus, RuntimeState.IsExistedVad);
```
바꾼 뒤:
```csharp
        /// <summary>소리·마이크 탭 — 서버 폴링을 멈추고 페이지 전환. 말 시작·끝 감지 파일 카드(받기 줄·'있음' 줄)는 페이지가 보일 때 VadCardView가 맞춘다(캐릭터 앱 C4b).</summary>
        public void OnTabVoice()
        {
            OnStopServerStatus();

            // 구 GPU 매칭 게이트(로컬 전사 모델의 VRAM 검사 전제)는 서버 ASR 전환으로 삭제 — 소리·마이크 탭은 항상 열린다.
            _audioModelDownloader.VoiceList.SetActive(true);
```

설치 — 마이크 안내 줄(이름 부르면 대답 안내 줄 바로 뒤, 기동 자가 점검보다 먼저)과 카드 보임(설정 창 보기 거르기·그래픽 탭 '직접 설정' 안내 뒤):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — «AddCallNameHint(gm.ToggleManager != null»:

바꾸기 전:
```csharp
            AddCallNameHint(gm.ToggleManager != null
                ? gm.ToggleManager : Object.FindFirstObjectByType<ToggleManager>());

            // ── 12) 입력창 표시 정책 저장값 정규화 ──────────────────────────────
```
바꾼 뒤:
```csharp
            AddCallNameHint(gm.ToggleManager != null
                ? gm.ToggleManager : Object.FindFirstObjectByType<ToggleManager>());
            // ── 11-7) 소리·마이크 탭 마이크 카드 안내 줄 — 말로 대화하려면 켤 곳 둘(캐릭터 앱 C4b) ──
            AddMicHint(ctx.SettingRt);

            // ── 12) 입력창 표시 정책 저장값 정규화 ──────────────────────────────
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — «SettingsUi.GraphicsCustomNotes.Install(c»:

바꾸기 전:
```csharp
            SettingsUi.GraphicsCustomNotes.Install(ctx.SettingRt);
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
```
바꾼 뒤:
```csharp
            SettingsUi.GraphicsCustomNotes.Install(ctx.SettingRt);
            // 소리·마이크 탭 '말 시작·끝 감지 파일' 카드(스펙 §3-4, 캐릭터 앱 C4b) — 파일이 없으면 받기 줄, 있으면 기본 보기에서 카드째 숨기고 고급 보기에서 '있음' 줄
            SettingsUi.VadCardView.Install(ctx.SettingRt, gm.AudioModelDownloader);
            InstallDebugSettingsTab(gm, ctx);   // -settingstab N — 설명서 스크린샷 무인 촬영용(인자 없으면 무동작)
```

- [ ] **Step 3: 내 목소리만 듣기 카드**

코드로 만든 카드의 "고급" 소제목(씬 카드의 소제목을 만드는 함수를 그대로 쓴다):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs` — «// 상황으로 모두 숨으면 소제목도 숨긴다(C2 검토 후속 M2 — 대기»:

바꾸기 전:
```csharp
// 상황으로 모두 숨으면 소제목도 숨긴다(C2 검토 후속 M2 — 대기 모션을 끈 반응 카드). 판정(숨은 탭·메뉴 칸·옮겨 갈 탭·소제목)은 순수 Settings/SettingsViewRules.
// 정적 상태(루트·구독·소제목 목록)는 새 씬을 읽기 시작할 때 UiRuntimeBootstrap.Install 첫머리가 ResetForScene으로 비운다(C1 검토 후속 M4·C2 검토 후속 M5).
```
바꾼 뒤:
```csharp
// 상황으로 모두 숨으면 소제목도 숨긴다(C2 검토 후속 M2 — 대기 모션을 끈 반응 카드). 판정(숨은 탭·메뉴 칸·옮겨 갈 탭·소제목)은 순수 Settings/SettingsViewRules.
// 코드로 만든 카드의 맨 아래 고급 줄 앞 소제목은 그 코드가 InsertCodeAdvancedHeader로 끼운다(소리·마이크 탭 마지막 판정 줄 — 캐릭터 앱 C4b).
// 정적 상태(루트·구독·소제목 목록)는 새 씬을 읽기 시작할 때 UiRuntimeBootstrap.Install 첫머리가 ResetForScene으로 비운다(C1 검토 후속 M4·C2 검토 후속 M5).
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs` — `InsertCodeAdvancedHeader` 근처:

바꾸기 전:
```csharp
            if (s_installed && s_root != null) tag.ApplyView(SettingLevels.IsShown(entry.Level, Advanced));
        }
```
바꾼 뒤:
```csharp
            if (s_installed && s_root != null) tag.ApplyView(SettingLevels.IsShown(entry.Level, Advanced));
        }

        /// <summary>
        /// 코드로 만든 카드의 맨 아래 고급 줄 앞에 "고급" 소제목 줄을 끼운다(스펙 §4-3 — 씬 카드의 소제목과 같은 이름·모양; 캐릭터 앱 C4b — 소리·마이크 탭
        /// '내 목소리만 듣기'의 마지막 판정 줄). 소제목에는 그 줄과 같은 코드 Id 표지를 달아 고급이 꺼지면 함께 숨는다. 이미 있으면 그 줄 바로 앞으로 옮기기만
        /// 한다(멱등). 줄이 그 카드의 직계 자식이 아니거나 글꼴을 빌릴 카드 머리가 없으면 null.
        /// </summary>
        public static GameObject InsertCodeAdvancedHeader(Transform card, GameObject firstAdvancedRow, string id)
        {
            if (card == null || firstAdvancedRow == null || firstAdvancedRow.transform.parent != card) return null;
            var header = card.Find(AdvancedHeaderName);
            if (header == null) header = CreateAdvancedHeader(card);
            if (header == null) return null;
            int at = firstAdvancedRow.transform.GetSiblingIndex();   // 그 줄 바로 앞 — 앞에서 빼면 그 줄 자리가 하나 당겨진다
            header.SetSiblingIndex(header.GetSiblingIndex() < at ? at - 1 : at);
            TagCodeRow(header.gameObject, id);
            return header.gameObject;
        }
```

본체 — 상태 줄 '▸ 자세히', 등록 지우기 위험색, 엄격도 보기, 마지막 판정 줄을 카드 맨 아래 소제목 밑으로, 옛 상수 `SaveFailedSuffix`는 `SoundMicText`로 옮겼다:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs` — «// 음성 탭 "내 목소리만 듣기" 카드: 등록·삭제·엄격도·자동 보정·»:

바꾸기 전:
```csharp
// 음성 탭 "내 목소리만 듣기" 카드: 등록·삭제·엄격도·자동 보정·최근 판정. 흐름은 .Flow.cs, 상태·버튼은 .Status.cs, 파형은 .Waveform.cs.
// UiRuntimeBootstrap.Voice가 페이지에 AddComponent 후 Bind를 부르고 SettingController.SettingsClosing에 CancelFlow를 잇는다.
// EN: Main part of the speaker-verification card on the Voice tab (fields, constants, Bind, Update, row layout);
//     the enroll/calibrate flow, status painting and waveform live in the sibling partial files.
```
바꾼 뒤:
```csharp
// 소리·마이크 탭 "내 목소리만 듣기" 카드: 등록·등록 지우기(위험색)·엄격도(기본 보기는 낱말, 고급 보기는 숫자도)·자동 보정·마지막 판정(고급)·실패 코드 '▸ 자세히'.
// 문구는 Settings/SoundMicText(캐릭터 앱 C4b — 스펙 2026-10-16 character-app-ui §3-4·§5-2). 흐름은 .Flow.cs, 상태·버튼은 .Status.cs, 파형은 .Waveform.cs.
// UiRuntimeBootstrap.Voice가 페이지에 AddComponent 후 Bind를 부르고 SettingController.SettingsClosing에 CancelFlow를 잇는다.
// EN: Main part of the my-voice card on the Sound & mic tab (fields, constants, Bind, Update, row layout); copy comes from
//     Settings/SoundMicText, the enroll/calibrate flow, status painting and waveform live in the sibling partial files.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs` — `SaveFailedSuffix` 근처:

바꾸기 전:
```csharp
        const string SaveFailedSuffix = "(저장 실패 — 설정 파일 쓰기 확인)";   // loc-key
```
바꾼 뒤:
```csharp
        /// <summary>상태 줄 아래 '▸ 자세히'(실패 코드) 줄 이름 — 런타임 예약 앞붙이(기동 자가 점검·표지 없는 줄 찾기 밖).</summary>
        const string StatusDetailName = SettingLevels.RuntimeRowPrefix + "SpeakerDetail";
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs` — «// 상태 문구·최근 판정·엄격도 값 라벨»:

바꾸기 전:
```csharp
        // 상태 문구·최근 판정·엄격도 값 라벨
        TMP_Text _status, _verdict, _sliderValue;
        // 등록/삭제/보정 버튼 — 활성 상태는 SetButtonsFrom이 서버 상태로 정한다
```
바꾼 뒤:
```csharp
        // 상태 문구·마지막 판정·엄격도 값 라벨
        TMP_Text _status, _verdict, _sliderValue;
        // 상태 줄 아래 '▸ 자세히' — 서버가 준 실패 코드(스펙 §5-1, 캐릭터 앱 C4b). 글이 없으면 줄째 숨는다
        OpenMascotAI.GUI.Widgets.DetailToggle _statusDetail;
        // 엄격도 칸에 마지막으로 그린 값 — '고급 설정 보기'가 바뀌면 같은 값을 그 보기의 꼴로 다시 그린다
        float _shownThreshold = SpeakerThresholdModel.Default;
        // 등록/지우기/보정 버튼 — 활성 상태는 SetButtonsFrom이 서버 상태로 정한다
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs` — «_relay = page.GetComponent<PageVisibilit»:

바꾸기 전:
```csharp
            _relay = page.GetComponent<PageVisibilityRelay>() ?? page.gameObject.AddComponent<PageVisibilityRelay>();
            _relay.VisibilityChanged += OnVisibility;
```
바꾼 뒤:
```csharp
            // 이미 있으면 그것을 — 'GetComponent() ?? AddComponent()'는 Unity의 파괴된 오브젝트 판정을 건너뛴다(C3 검토 후속 M11과 같은 규칙)
            if (!page.TryGetComponent(out _relay)) _relay = page.gameObject.AddComponent<PageVisibilityRelay>();
            _relay.VisibilityChanged += OnVisibility;
            SettingsViewFilter.ViewChanged += OnViewChanged;   // 엄격도 값 글의 꼴(낱말 / 숫자 · 낱말)이 보기를 따른다
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs` — «if (_relay != null) _relay.VisibilityCha»:

바꾸기 전:
```csharp
            if (_relay != null) _relay.VisibilityChanged -= OnVisibility;
            if (_settings != null) _settings.SettingsClosing -= CancelFlow;
```
바꾼 뒤:
```csharp
            if (_relay != null) _relay.VisibilityChanged -= OnVisibility;
            SettingsViewFilter.ViewChanged -= OnViewChanged;
            if (_settings != null) _settings.SettingsClosing -= CancelFlow;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs` — `BuildRows` 근처:

바꾸기 전:
```csharp
        /// <summary>상태 → 파형 → 등록 → 삭제 → 엄격도 슬라이더(BindingSet 등록) → 보정 → 최근 판정 → 안내 순으로 행을 만든다.</summary>
        void BuildRows()
        {
            // 카드 제목은 CardHeader("내 목소리만 듣기")가 이미 달고 있다 — Header 행은 두지 않는다.
            _status = TemplateRowFactory.Note(_rowTemplate, _card, Loc.T("서버 연결 필요"));
            BuildWaveRow();   // 상태 문구 바로 아래
            _enrollBtn = TemplateRowFactory.Row(_rowTemplate, _card, Loc.T("내 목소리 등록 — 문장 5개 읽기"), SpeakerCardButtons.LabelEnroll, OnEnrollClicked);
            _deleteBtn = TemplateRowFactory.Row(_rowTemplate, _card, Loc.T("등록 삭제 — 모든 목소리에 반응"), Loc.T("삭제"), OnDeleteClicked);
            var (bar, value) = TemplateRowFactory.Slider(_sliderTemplate, _card, Loc.T("엄격도"));
            _sliderValue = value;
            if (bar != null)
                _sliderBinding = _bindings.Add(new ScrollbarWidget(bar),
                    () => SpeakerThresholdModel.ToSlider(A.voice.speakerThreshold),
                    v => A.voice.speakerThreshold = SpeakerThresholdModel.FromSlider(v),
                    v => { if (_sliderValue != null) _sliderValue.text = SpeakerThresholdModel.Display(SpeakerThresholdModel.FromSlider(v)); });
            _calibrateBtn = TemplateRowFactory.Row(_rowTemplate, _card, Loc.T("자동 보정 — 지금 환경에서 한 문장 읽기"), Loc.T("보정"), OnCalibrateClicked);
            _verdict = TemplateRowFactory.Note(_rowTemplate, _card, Loc.T("최근 판정: —"));
            // 판정 숫자 줄은 고급(스펙 2026-10-16 character-app-ui §3-4) — 카드의 다른 줄은 카드 통째 줄(기본)을 따른다(SettingLevels "Voice/SpeakerCard")
            if (_verdict != null) SettingsViewFilter.TagCodeRow(_verdict.transform.parent.gameObject, SettingLevels.Ids.VoiceVerdict);
            TemplateRowFactory.Note(_rowTemplate, _card,
                Loc.T("등록하면 등록한 목소리만 인식하고 다른 목소리는 상태등만 잠깐 주황색으로 켜진 뒤 무시됩니다. 엄격도가 높을수록 타인을 잘 거르지만 내 목소리도 가끔 놓칠 수 있어요. 마이크·방이 바뀌면 자동 보정을 눌러 주세요."));
        }
```
바꾼 뒤:
```csharp
        /// <summary>상태 → '▸ 자세히' → 파형 → 등록 → 등록 지우기 → 엄격도 슬라이더(BindingSet 등록) → 보정 → 안내 → "고급" 소제목 → 마지막 판정(고급) 순으로 행을 만든다.</summary>
        void BuildRows()
        {
            // 카드 제목은 CardHeader("내 목소리만 듣기")가 이미 달고 있다 — Header 행은 두지 않는다.
            _status = TemplateRowFactory.Note(_rowTemplate, _card, SoundMicText.NotConnected);
            // 실패 코드는 상태 줄 바로 아래 '▸ 자세히'에만(스펙 §5-1 — 원문은 여기에만, [복사]). 글꼴은 상태 줄에서 빌린다
            if (_status != null)
            {
                _statusDetail = OpenMascotAI.GUI.Widgets.DetailToggle.Create(_card, _status, StatusDetailName);
                if (_statusDetail != null) _statusDetail.transform.SetSiblingIndex(_status.transform.parent.GetSiblingIndex() + 1);
            }
            BuildWaveRow();   // 상태 문구 바로 아래
            _enrollBtn = TemplateRowFactory.Row(_rowTemplate, _card, Loc.T("내 목소리 등록 — 문장 5개 읽기"), SpeakerCardButtons.LabelEnroll, OnEnrollClicked);
            _deleteBtn = TemplateRowFactory.Row(_rowTemplate, _card, SoundMicText.DeleteRowLabel, SoundMicText.DeleteButton, OnDeleteClicked);
            // 등록 지우기는 위험색(스펙 §3-4 — 캐릭터 카드 [삭제]와 같은 색). 지우기 전 확인 카드는 확인 창 단계(C6)
            var deleteLabel = _deleteBtn != null ? _deleteBtn.GetComponentInChildren<TMP_Text>(true) : null;
            if (deleteLabel != null) deleteLabel.color = UiTheme.Danger;
            var (bar, value) = TemplateRowFactory.Slider(_sliderTemplate, _card, Loc.T("엄격도"));
            _sliderValue = value;
            if (bar != null)
                _sliderBinding = _bindings.Add(new ScrollbarWidget(bar),
                    () => SpeakerThresholdModel.ToSlider(A.voice.speakerThreshold),
                    v => A.voice.speakerThreshold = SpeakerThresholdModel.FromSlider(v),
                    v => PaintThreshold(SpeakerThresholdModel.FromSlider(v)));
            _calibrateBtn = TemplateRowFactory.Row(_rowTemplate, _card, Loc.T("자동 보정 — 지금 환경에서 한 문장 읽기"), Loc.T("보정"), OnCalibrateClicked);
            TemplateRowFactory.Note(_rowTemplate, _card, SoundMicText.Hint);
            // 판정 숫자 줄은 고급(스펙 2026-10-16 character-app-ui §3-4) — 카드 맨 아래 "고급" 소제목 밑(§4-3). 카드의 다른 줄은 카드 통째 줄(기본)을 따른다
            // (SettingLevels "Voice/SpeakerCard"); 소제목도 같은 Id 표지라 고급이 꺼지면 함께 숨는다
            _verdict = TemplateRowFactory.Note(_rowTemplate, _card, SoundMicText.VerdictNone);
            if (_verdict != null)
            {
                var verdictRow = _verdict.transform.parent.gameObject;
                SettingsViewFilter.TagCodeRow(verdictRow, SettingLevels.Ids.VoiceVerdict);
                SettingsViewFilter.InsertCodeAdvancedHeader(_card, verdictRow, SettingLevels.Ids.VoiceVerdict);
            }
        }

        /// <summary>엄격도 값 글 — 기본 보기면 낱말("보통"), 고급 보기면 숫자도("0.45 · 보통")(스펙 §3-4 — 숫자는 고급에서).</summary>
        void PaintThreshold(float threshold)
        {
            _shownThreshold = threshold;
            if (_sliderValue != null) _sliderValue.text = SpeakerThresholdModel.Display(threshold, SettingsViewFilter.Advanced);
        }

        /// <summary>'고급 설정 보기'가 바뀌었다 — 엄격도 값 글을 그 보기의 꼴로 다시 그린다.</summary>
        void OnViewChanged(bool advanced) => PaintThreshold(_shownThreshold);
```

상태 줄·판정 줄:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Status.cs` — «// GUI/SettingsUi/VoiceTabController.Sta»:

바꾸기 전:
```csharp
// GUI/SettingsUi/VoiceTabController.Status.cs — VoiceTabController의 상태 문구·버튼·최근 판정 조각(partial)
// /asr/status 응답을 SpeakerStatusCache에 반영하고 상태 문구·세 버튼 활성/문구(SpeakerCardButtons 규칙)·최근 판정 표시를 칠한다.
// EN: VoiceTabController partial that paints the status line, the three buttons (via SpeakerCardButtons) and the
//     latest verdict from /asr/status and RuntimeState.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Linq;
using OpenMascotAI.Audio;
using OpenMascotAI.AudioBridge;
```
바꾼 뒤:
```csharp
// GUI/SettingsUi/VoiceTabController.Status.cs — VoiceTabController의 상태 문구·버튼·마지막 판정 조각(partial)
// /asr/status 응답을 SpeakerStatusCache에 반영하고 상태 문구(Settings/SoundMicText — 관리 패널 화면 이름은 Intro/Model/PanelScreens)·세 버튼 활성/문구
// (SpeakerCardButtons 규칙)·마지막 판정 표시(고급)를 칠한다.
// EN: VoiceTabController partial that paints the status line (SoundMicText), the three buttons (via SpeakerCardButtons) and the
//     latest verdict from /asr/status and RuntimeState.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Linq;
using OpenMascotAI.Audio;
using OpenMascotAI.AudioBridge;
using OpenMascotAI.Intro;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Status.cs` — `PaintStatus` 근처:

바꾸기 전:
```csharp
        /// <summary>응답 → 상태 문구(연결 필요/모델 미설치/재등록 필요/등록됨/미등록)와 버튼 상태. 흐름 진행 중이면 건드리지 않는다.</summary>
        void PaintStatus(AsrStatusResponse s)
        {
            if (_busy) return;   // 진행 중 문구는 흐름이 관리한다
            string text;
            if (s == null) text = Loc.T("서버 연결 필요");
            else if (!s.speaker_ready) text = Loc.T("화자 모델 미설치 — 서버 관리 화면의 라이브러리 탭에서 '화자 인식 모델'을 받아 주세요");
            else if (s.speaker_stale) text = Loc.T("재등록 필요 — 서버 화자 모델이 바뀌었습니다");
            else if (s.speaker_enrolled) text = Loc.T("등록됨 — 등록한 목소리만 인식합니다");
            else text = Loc.T("미등록 — 모든 목소리에 반응합니다");
            SetStatus(text);
            SetButtonsFrom(s);
        }

        /// <summary>
        /// 서버 상태 하나로 세 버튼의 조작 가능 여부와 등록 버튼 문구를 정한다 — 상태 갱신과 흐름 종료가 같은 규칙(SpeakerCardButtons)을 쓴다.
        /// 등록됨이면 등록 버튼은 "등록 완료"로 잠긴다(스펙 §4-2) — 다시 등록하려면 삭제부터.
        /// </summary>
        void SetButtonsFrom(AsrStatusResponse s)
        {
            var b = SpeakerCardButtons.Derive(s == null ? (SpeakerCardButtons.Status?)null
                : new SpeakerCardButtons.Status(s.speaker_ready, s.speaker_enrolled, s.speaker_stale));
```
바꾼 뒤:
```csharp
        /// <summary>응답 → 상태 문구(연결 필요/모델 없음 — 받을 곳/다시 등록/등록됨/등록 안 됨, SoundMicText.Status)와 버튼 상태. 흐름 진행 중이면 건드리지 않는다.</summary>
        void PaintStatus(AsrStatusResponse s)
        {
            if (_busy) return;   // 진행 중 문구는 흐름이 관리한다
            SetStatus(SoundMicText.Status(StatusOf(s), PanelScreens.SpeakerModel, PanelScreens.Downloads));
            SetButtonsFrom(s);
        }

        /// <summary>/asr/status 응답 중 이 카드가 보는 세 필드(응답 없음이면 null) — 상태 문구와 버튼 규칙이 같은 값을 본다.</summary>
        static SpeakerCardButtons.Status? StatusOf(AsrStatusResponse s)
            => s == null ? (SpeakerCardButtons.Status?)null : new SpeakerCardButtons.Status(s.speaker_ready, s.speaker_enrolled, s.speaker_stale);

        /// <summary>
        /// 서버 상태 하나로 세 버튼의 조작 가능 여부와 등록 버튼 문구를 정한다 — 상태 갱신과 흐름 종료가 같은 규칙(SpeakerCardButtons)을 쓴다.
        /// 등록됨이면 등록 버튼은 "등록 완료"로 잠긴다(스펙 §4-2) — 다시 등록하려면 등록 지우기부터.
        /// </summary>
        void SetButtonsFrom(AsrStatusResponse s)
        {
            var b = SpeakerCardButtons.Derive(StatusOf(s));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Status.cs` — `SetStatus` 근처:

바꾸기 전:
```csharp
        /// <summary>상태 문구 갱신(라벨 결손 허용).</summary>
        void SetStatus(string text) { if (_status != null) _status.text = text; }
```
바꾼 뒤:
```csharp
        /// <summary>상태 문구와 그 아래 '▸ 자세히'(실패 코드 — 없으면 "", 줄째 숨는다)를 함께 바꾼다(결손 허용).</summary>
        void SetStatus(string text, string detail = "")
        {
            if (_status != null) _status.text = text;
            if (_statusDetail != null) _statusDetail.SetDetail(detail ?? "");
        }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Status.cs` — `PaintVerdict` 근처:

바꾸기 전:
```csharp
        /// <summary>RuntimeState의 마지막 화자 판정(유사도·통과 여부)을 표시하고 그린 버전을 기억한다.</summary>
        void PaintVerdict()
        {
            _paintedVerdictVersion = RS.SpeakerVerdictVersion;
            if (_verdict == null) return;
            float sim = RS.LastSpeakerSimilarity;
            _verdict.text = !SpeakerVerdict.IsJudged(sim) ? Loc.T("최근 판정: —")
                : Loc.F("최근 판정: 유사도 {0:0.00} · {1}", sim, RS.LastSpeakerAccepted ? Loc.T("통과") : Loc.T("무시됨"));
```
바꾼 뒤:
```csharp
        /// <summary>RuntimeState의 마지막 화자 판정(유사도·통과 여부)을 고급 보기 줄에 표시하고 그린 버전을 기억한다.</summary>
        void PaintVerdict()
        {
            _paintedVerdictVersion = RS.SpeakerVerdictVersion;
            if (_verdict == null) return;
            float sim = RS.LastSpeakerSimilarity;
            _verdict.text = !SpeakerVerdict.IsJudged(sim) ? SoundMicText.VerdictNone : SoundMicText.Verdict(sim, RS.LastSpeakerAccepted);
```

등록·보정·지우기 흐름의 결과 — 실패는 본문 + 코드('▸ 자세히'):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs` — «// EN: VoiceTabController partial for th»:

바꾸기 전:
```csharp
// EN: VoiceTabController partial for the enroll/calibrate/delete flows — records via UtteranceSampler, round-trips
//     the server, and discards stale callbacks using the _flow generation token.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Linq;
using OpenMascotAI.Audio;
using OpenMascotAI.AudioBridge;
```
바꾼 뒤:
```csharp
// 결과 문구는 Settings/SoundMicText — 무슨 일인지 + 할 일, 서버가 준 실패 코드는 상태 줄 아래 '▸ 자세히'로, 엄격도 숫자는 고급 보기에서만(캐릭터 앱 C4b).
// EN: VoiceTabController partial for the enroll/calibrate/delete flows — records via UtteranceSampler, round-trips
//     the server, and discards stale callbacks using the _flow generation token. Result copy comes from SoundMicText.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Linq;
using OpenMascotAI.Audio;
using OpenMascotAI.AudioBridge;
using OpenMascotAI.Intro;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs` — «SetStatus(Loc.T("등록 중… 서버에 샘플을 보내고 있습니다"»:

바꾸기 전:
```csharp
                    SetStatus(Loc.T("등록 중… 서버에 샘플을 보내고 있습니다"));
```
바꾼 뒤:
```csharp
                    SetStatus(SoundMicText.Enrolling);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs` — `OnEnrollResponse` 근처:

바꾸기 전:
```csharp
        /// <summary>등록 응답 — 성공이면 추천 엄격도 적용, inconsistent/too_short는 해당 문장만 재녹음(문장당 MaxRetriesPerSentence까지), 그 외는 실패 문구로 종료.</summary>
        void OnEnrollResponse(SpeakerEnrollResponse r)
        {
            if (_session == null || !_busy) return;
            if (r == null) { EndBusy(Loc.T("등록 실패 — 서버 응답 없음")); return; }
            if (r.ok)
            {
                bool saved = ApplySuggested(r.suggested_threshold);
                ClearVerdict();   // 새 등록 기준 — 지난 판정 표시를 지운다
                EndBusy(Loc.F("등록 완료 — 추천 엄격도 {0:0.00} 적용", r.suggested_threshold) + (saved ? "" : Loc.T(SaveFailedSuffix)));
                return;
            }
            // bad_format은 다시 읽어도 같은 결과다(포맷·샘플레이트 문제) — 재녹음시키지 않는다.
            if (r.code == "bad_format") { EndBusy(Loc.T("등록 실패 (bad_format) — 사운드 탭의 마이크 확인")); return; }
            if ((r.code == "inconsistent" || r.code == "too_short") && r.index >= 0 && r.index < _session.Count)
            {
                if (_retries != null && _retries[r.index] >= MaxRetriesPerSentence)
                {
                    EndBusy(Loc.F("{0}번 문장을 두 번 다시 받았지만 실패 — 조용한 곳에서 다시 등록해 주세요", r.index + 1));
```
바꾼 뒤:
```csharp
        /// <summary>등록 응답 — 성공이면 추천 엄격도 적용, inconsistent/too_short는 해당 문장만 재녹음(문장당 MaxRetriesPerSentence까지), 그 외는 실패 문구(+ 코드 '▸ 자세히')로 종료.</summary>
        void OnEnrollResponse(SpeakerEnrollResponse r)
        {
            if (_session == null || !_busy) return;
            if (r == null) { EndBusy(SoundMicText.EnrollNoResponse); return; }
            if (r.ok)
            {
                bool saved = ApplySuggested(r.suggested_threshold);
                ClearVerdict();   // 새 등록 기준 — 지난 판정 표시를 지운다
                EndBusy(SoundMicText.EnrollDone(r.suggested_threshold, SettingsViewFilter.Advanced) + (saved ? "" : SoundMicText.SaveFailedSuffix));
                return;
            }
            // bad_format은 다시 읽어도 같은 결과다(포맷·샘플레이트 문제) — 재녹음시키지 않는다.
            if (r.code == SoundMicText.CodeBadFormat) { EndBusy(SoundMicText.EnrollFailed(r.code, PanelScreens.SpeakerModel, PanelScreens.Downloads)); return; }
            if ((r.code == "inconsistent" || r.code == "too_short") && r.index >= 0 && r.index < _session.Count)
            {
                if (_retries != null && _retries[r.index] >= MaxRetriesPerSentence)
                {
                    EndBusy(SoundMicText.RetryLimit(r.index + 1));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs` — «EndBusy(r.code == "speaker_error"»:

바꾸기 전:
```csharp
            EndBusy(r.code == "speaker_error"
                ? Loc.T("등록 실패 — 서버 화자 모델 미설치(라이브러리 탭에서 다운로드)")
                : Loc.F("등록 실패 ({0})", r.code));
```
바꾼 뒤:
```csharp
            EndBusy(SoundMicText.EnrollFailed(r.code, PanelScreens.SpeakerModel, PanelScreens.Downloads));   // speaker_error = 서버에 모델 없음 — 받을 곳
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs` — `OnDeleteClicked` 근처:

바꾸기 전:
```csharp
            SetStatus(Loc.T("보정 중… 서버에서 유사도를 재고 있습니다"));
            int flow = _flow;
            _server.RequestSpeakerCalibrate(WavEncoder.Encode(audio, SampleRate), r =>
            {
                if (flow != _flow || !_busy || !_calibrating) return;
                if (r == null) { EndBusy(Loc.T("보정 실패 — 서버 응답 없음")); return; }
                if (!r.ok) { EndBusy(Loc.F("보정 실패 ({0})", r.code)); return; }
                bool saved = ApplySuggested(r.suggested_threshold);
                EndBusy(Loc.F("보정 완료 — 유사도 {0:0.00} · 엄격도 {1:0.00} 적용", r.similarity, r.suggested_threshold)
                        + (saved ? "" : Loc.T(SaveFailedSuffix)));
            });
        }

        // ── 삭제 ─────────────────────────────────────────────────────────────
        /// <summary>[삭제] — 서버 등록을 지우고 RuntimeState·판정 표시·상태 문구를 즉시 갱신한다.</summary>
        void OnDeleteClicked()
        {
            if (_busy) return;
            SetButtons(false, false, false);
            _server.RequestSpeakerDelete(ok =>
            {
                if (!ok) SetStatus(Loc.T("삭제 실패 — 서버 연결을 확인해 주세요"));
```
바꾼 뒤:
```csharp
            SetStatus(SoundMicText.Calibrating);
            int flow = _flow;
            _server.RequestSpeakerCalibrate(WavEncoder.Encode(audio, SampleRate), r =>
            {
                if (flow != _flow || !_busy || !_calibrating) return;
                if (r == null) { EndBusy(SoundMicText.CalibrateNoResponse); return; }
                if (!r.ok) { EndBusy(SoundMicText.CalibrateFailed(r.code)); return; }
                bool saved = ApplySuggested(r.suggested_threshold);
                EndBusy(SoundMicText.CalibrateDone(r.similarity, r.suggested_threshold, SettingsViewFilter.Advanced)
                        + (saved ? "" : SoundMicText.SaveFailedSuffix));
            });
        }

        // ── 등록 지우기 ──────────────────────────────────────────────────────
        /// <summary>[지우기] — 서버 등록을 지우고 RuntimeState·판정 표시·상태 문구를 즉시 갱신한다(지우기 전 확인 카드는 확인 창 단계 C6).</summary>
        void OnDeleteClicked()
        {
            if (_busy) return;
            SetButtons(false, false, false);
            _server.RequestSpeakerDelete(ok =>
            {
                if (!ok) SetStatus(SoundMicText.DeleteFailed);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs` — «if (_sampler == null) { EndBusy(Loc.T("녹»:

바꾸기 전:
```csharp
            if (_sampler == null) { EndBusy(Loc.T("녹음 시작 실패 — 녹음기 없음")); return; }
```
바꾼 뒤:
```csharp
            if (_sampler == null) { EndBusy(SoundMicText.RecorderUnavailable); return; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs` — `EndBusy` 근처:

바꾸기 전:
```csharp
        /// <summary>흐름 종료 공통 — 세대 증가·상태 초기화·녹음 취소·문구 표시 후 /asr/status를 다시 읽어 버튼을 정한다. 취소·실패·완료 모두 이 경로.</summary>
        void EndBusy(string statusText)
```
바꾼 뒤:
```csharp
        /// <summary>실패로 끝낸다 — 글과 '▸ 자세히'(서버가 준 코드)를 함께.</summary>
        void EndBusy(SpeakerFlowNotice notice) => EndBusy(notice.Text, notice.Detail);

        /// <summary>흐름 종료 공통 — 세대 증가·상태 초기화·녹음 취소·문구(와 '▸ 자세히') 표시 후 /asr/status를 다시 읽어 버튼을 정한다. 취소·실패·완료 모두 이 경로.</summary>
        void EndBusy(string statusText, string detail = "")
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs` — «SetStatus(statusText);»:

바꾸기 전:
```csharp
            SetStatus(statusText);
```
바꾼 뒤:
```csharp
            SetStatus(statusText, detail);
```

- [ ] **Step 4: 녹음·받기 글**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/AudioBridge/UtteranceSampler.cs` — `MicBusyMessage` 근처:

바꾸기 전:
```csharp
        const string MicBusyMessage = "마이크가 아직 사용 중입니다 — 잠시 후 다시 시도";   // loc-key
        const string BusyMessage = "준비 중입니다 — 잠시 후 다시 시도";   // loc-key
        const string NoSpeechMessage = "30초 동안 발화가 감지되지 않았습니다 — 다시 시도";   // loc-key
        // 녹음 중 마이크가 멈췄을 때(D30) — 들어오다 끊김 / 한 번도 소리가 들어오지 않음
        const string MicLostMessage = "마이크 연결이 끊겼습니다 — 장치를 다시 연결한 뒤 다시 시도";   // loc-key
        const string MicSilentMessage = "마이크에서 소리가 들어오지 않습니다 — 장치 연결과 Windows 마이크 권한을 확인";   // loc-key
```
바꾼 뒤:
```csharp
        // 해요체 — 무슨 일인지 + 할 일(소리·마이크 탭 내 목소리 카드의 상태 줄, 캐릭터 앱 C4b — 스펙 2026-10-16 character-app-ui §5-1).
        const string MicBusyMessage = "마이크를 아직 다른 곳에서 쓰고 있어요 — 잠시 뒤 다시 해 주세요";   // loc-key
        const string BusyMessage = "준비하는 중이에요 — 잠시 뒤 다시 해 주세요";   // loc-key
        const string NoSpeechMessage = "30초 동안 말소리가 들리지 않았어요 — 다시 해 주세요";   // loc-key
        // 녹음 중 마이크가 멈췄을 때(D30) — 들어오다 끊김 / 한 번도 소리가 들어오지 않음
        const string MicLostMessage = "마이크 연결이 끊겼어요 — 다시 연결한 뒤 다시 해 주세요";   // loc-key
        const string MicSilentMessage = "마이크에서 소리가 들어오지 않아요 — 장치 연결과 Windows 마이크 권한을 확인해 주세요";   // loc-key
        // 말 시작·끝 감지 파일이 없어 등록 녹음을 시작할 수 없을 때 — 같은 탭 맨 아래 카드에서 받는다
        const string NoVadMessage = "말 시작·끝 감지 파일이 없어요 — 아래 카드에서 받아 주세요";   // loc-key
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/AudioBridge/UtteranceSampler.cs` — «if (_destroyed) { onError?.Invoke(Loc.T(»:

바꾸기 전:
```csharp
            if (_destroyed) { onError?.Invoke(Loc.T("녹음기가 이미 파괴됨")); return; }
```
바꾼 뒤:
```csharp
            if (_destroyed) { onError?.Invoke(SoundMicText.RecorderUnavailable); return; }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/AudioBridge/UtteranceSampler.cs` — «if (!RuntimeState.IsExistedVad) throw ne»:

바꾸기 전:
```csharp
                if (!RuntimeState.IsExistedVad) throw new InvalidOperationException(Loc.T("VAD 모델이 없습니다"));
```
바꾼 뒤:
```csharp
                if (!RuntimeState.IsExistedVad) throw new InvalidOperationException(Loc.T(NoVadMessage));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/AudioBridge/MicrophoneRecord.cs` — «throw new MicStartException(Loc.T("마이크를 »:

바꾸기 전:
```csharp
                throw new MicStartException(Loc.T("마이크를 시작할 수 없습니다."));   // 등록 녹음기(UtteranceSampler)가 e.Message를 음성 탭에 그대로 띄운다
```
바꾼 뒤:
```csharp
                throw new MicStartException(Loc.T("마이크를 열지 못했어요 — 장치 연결과 Windows 마이크 권한을 확인해 주세요"));   // 등록 녹음기(UtteranceSampler)가 e.Message를 소리·마이크 탭에 그대로 띄운다
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs` — «// GameManager가 참조를 들고 있다. 서버와는 무관한 외부(H»:

바꾸기 전:
```csharp
// GameManager가 참조를 들고 있다. 서버와는 무관한 외부(Hugging Face) 다운로드. 메인 스레드 코루틴.
// EN: Manual VAD-model downloader for the main scene: scene button starts/cancels, runs FileDownloadService with
```
바꾼 뒤:
```csharp
// GameManager가 참조를 들고 있다. 서버와는 무관한 외부(Hugging Face) 다운로드. 메인 스레드 코루틴.
// 화면 글(소리·마이크 탭 '말 시작·끝 감지 파일' 카드, 캐릭터 앱 C4b — 스펙 2026-10-16 character-app-ui §3-4·§5): 버튼 [받기]·[받기 취소]·[다시 받기](관리 패널
// 다운로드 탭과 같은 말), 진행·실패 글은 해요체로 할 일까지. 카드의 보임(파일이 있으면 기본 보기에서 숨김)은 GUI/SettingsUi/VadCardView.
// EN: Manual VAD-model downloader for the main scene: scene button starts/cancels, runs FileDownloadService with
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs` — «SafeSetUIError(_vadUI, Loc.T("실패"), Loc.»:

바꾸기 전:
```csharp
                    SafeSetUIError(_vadUI, Loc.T("실패"), Loc.T("모델 정보 없음"));
```
바꾼 뒤:
```csharp
                    SafeSetUIError(_vadUI, Loc.T("실패"), Loc.T("받을 파일 정보가 없어요"));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs` — «SafeSetUIButton(_vadUI, Loc.T("중지"));»:

바꾸기 전:
```csharp
                SafeSetUIButton(_vadUI, Loc.T("중지"));
                SafeSetProgress(_vadUI, 0f, $"0.0% {stepInfo}", Loc.T("준비 중..."));
```
바꾼 뒤:
```csharp
                SafeSetUIButton(_vadUI, Loc.T("받기 취소"));
                SafeSetProgress(_vadUI, 0f, $"0.0% {stepInfo}", Loc.T("준비하는 중…"));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs` — «SafeSetTime(_vadUI, Loc.T("무결성 검사 중...")»:

바꾸기 전:
```csharp
                            SafeSetTime(_vadUI, Loc.T("무결성 검사 중..."));
```
바꾼 뒤:
```csharp
                            SafeSetTime(_vadUI, Loc.T("받은 파일을 확인하는 중…"));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs` — «SafeSetUIButton(_vadUI, Loc.T("다운로드"));»:

바꾸기 전:
```csharp
                SafeSetUIButton(_vadUI, Loc.T("다운로드"));
```
바꾼 뒤:
```csharp
                // 실패면 [다시 받기], 성공이면 [받기](곧 카드가 숨는다) — 관리 패널 다운로드 탭과 같은 말
                SafeSetUIButton(_vadUI, handle.Success ? Loc.T(OpenMascotAI.Settings.SettingsLayoutSpec.VadDownloadButton) : Loc.T("다시 받기"));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs` — «SafeSetProgress(_vadUI, 1f, $"100% {step»:

바꾸기 전:
```csharp
                SafeSetProgress(_vadUI, 1f, $"100% {stepInfo}", Loc.T("완료 (검증됨)"));
```
바꾼 뒤:
```csharp
                SafeSetProgress(_vadUI, 1f, $"100% {stepInfo}", Loc.T("다 받았어요"));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs` — `FailureLabel` 근처:

바꾸기 전:
```csharp
        /// <summary>실패 표시 문구 — 사유별(A8 #17). 전에는 SHA1 불일치만 따로, 나머지는 전부 "오류 발생"이었다.</summary>
        private static string FailureLabel(FileDownloadService.Handle handle)
        {
            switch (handle.Kind)
            {
                case Intro.DownloadFailureKind.Integrity: return Loc.T("무결성 오류");
                case Intro.DownloadFailureKind.WriteDenied: return Loc.T("저장할 수 없음(쓰기 권한)");
                case Intro.DownloadFailureKind.DiskFull: return Loc.T("디스크 공간 부족");
                case Intro.DownloadFailureKind.Stalled: return Loc.T("전송이 멈춤");
                case Intro.DownloadFailureKind.Network: return Loc.T("네트워크 오류");
                default: return handle.Error != null && handle.Error.Contains("SHA1") ? Loc.T("무결성 오류") : Loc.T("오류 발생");
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 실패 표시 문구 — 사유별(A8 #17) 해요체 한 줄, 무슨 일인지 + 할 일(캐릭터 앱 C4b — 진행 칸 한 줄 폭 안). 전에는 그 밖의 실패가 "오류 발생"뿐이었다(C3이 넘긴 것) —
        /// 원문(handle.Error)은 DebugLog에 남는다.
        /// </summary>
        private static string FailureLabel(FileDownloadService.Handle handle)
        {
            switch (handle.Kind)
            {
                case Intro.DownloadFailureKind.Integrity: return Loc.T("받은 파일이 손상됐어요 — 다시 받아 주세요");
                case Intro.DownloadFailureKind.WriteDenied: return Loc.T("쓰기 권한이 없어 저장하지 못했어요");
                case Intro.DownloadFailureKind.DiskFull: return Loc.T("디스크 공간이 모자라요");
                case Intro.DownloadFailureKind.Stalled: return Loc.T("받기가 멈췄어요 — 인터넷 연결을 확인해 주세요");
                case Intro.DownloadFailureKind.Network: return Loc.T("인터넷 연결을 확인해 주세요");
                default:
                    return handle.Error != null && handle.Error.Contains("SHA1") ? Loc.T("받은 파일이 손상됐어요 — 다시 받아 주세요")
                        : Loc.T("받지 못했어요 — 다시 받아 주세요");
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs` — «SafeSetUIButton(ui, Loc.T("다운로드"));»:

바꾸기 전:
```csharp
            SafeSetUIButton(ui, Loc.T("다운로드"));
```
바꾼 뒤:
```csharp
            SafeSetUIButton(ui, Loc.T(OpenMascotAI.Settings.SettingsLayoutSpec.VadDownloadButton));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs` — «/// <summary>버튼 라벨("다운로드"/"중지") 갱신.</sum»:

바꾸기 전:
```csharp
        /// <summary>버튼 라벨("다운로드"/"중지") 갱신.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>버튼 라벨("받기"/"받기 취소"/"다시 받기") 갱신.</summary>
```

- [ ] **Step 5: 컴파일 확인, 남은 옛 글 찾기**

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SoundMicTextTests|OpenMascotAI.Settings.Tests.SpeakerThresholdModelTests|OpenMascotAI.Settings.Tests.SettingsViewRulesTests|OpenMascotAI.Settings.Tests.SpeakerCardButtonsTests|OpenMascotAI.Settings.Tests.SettingLevelsTests", "-testResults", "$Proj\Logs\c4b_t3.xml", "-logFile", "$Proj\Logs\c4b_t3.log")
Read-TestRun "$Proj\Logs\c4b_t3.xml"
Show-CompileErrors "$Proj\Logs\c4b_t3.log"
$T3 = @("GUI/SettingsUi/SoundTabController.cs", "GUI/SettingsUi/VoiceTabController.cs", "GUI/SettingsUi/VoiceTabController.Flow.cs", "GUI/SettingsUi/VoiceTabController.Status.cs", "GUI/SettingsUi/VadCardView.cs", "GUI/Bootstrap/UiRuntimeBootstrap.Voice.cs", "AudioBridge/UtteranceSampler.cs", "AudioBridge/MicrophoneRecord.cs", "Server/Downloads/AudioModelDownloader.cs") | ForEach-Object { "OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/$_" }
Select-String -Path $T3 -Pattern 'Loc\.[TF]\("[^"]*(니다|VAD|사운드 탭|라이브러리|화자 모델|최근 판정|오류 발생|중지|무결성)|GetComponent<\w+>\(\) \?\? [\w.]*AddComponent' | ForEach-Object { "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
```

Expected: `total=73 passed=73 failed=0`(SoundMicText 6 + SpeakerThresholdModel 14 + SettingsViewRules 17 + SpeakerCardButtons 5 + SettingLevels 31), `error CS` 없음(소리·마이크 탭·카드 보임·부트스트랩·녹음기·받기가 컴파일된다), 찾기는 아무 줄도 없다(이 Task가 고친 파일에 합니다체·옛 이름('VAD'·'사운드 탭'·'라이브러리'·'화자 모델'·'최근 판정')·옛 받기 글('오류 발생'·'중지'·'무결성')이 든 `Loc` 글과 `GetComponent<…>() ?? AddComponent` 꼴이 남지 않았다). 줄이 나오면 그 자리의 옛 글을 위 편집처럼 바꾼다.

- [ ] **Step 6: 번역 표 — `sync` 한 번, 채움 하나**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +19 −43 → 999개`, `web: +0 −0 → 1702개`. 지운 것은 옛 글 43개 — 내 목소리 카드 22(옛 상태 줄 넷 "등록됨 — 등록한 목소리만 인식합니다"·"미등록 — 모든 목소리에 반응합니다"·"재등록 필요 — 서버 화자 모델이 바뀌었습니다"·"화자 모델 미설치 — 서버 관리 화면의 라이브러리 탭에서 …", "최근 판정: —"·"최근 판정: 유사도 {0:0.00} · {1}", "등록 삭제 — 모든 목소리에 반응", 옛 안내, 등록·보정 진행·완료·실패 글 열둘("등록 중… …"·"보정 중… …"·"등록 완료 — 추천 엄격도 {0:0.00} 적용"·"보정 완료 — …"·"등록 실패 (bad_format) — 사운드 탭의 마이크 확인"·"등록 실패 ({0})"·"등록 실패 — 서버 응답 없음"·"등록 실패 — 서버 화자 모델 미설치(라이브러리 탭에서 다운로드)"·"보정 실패 ({0})"·"보정 실패 — 서버 응답 없음"·"{0}번 문장을 두 번 다시 받았지만 실패 — …"·"삭제 실패 — 서버 연결을 확인해 주세요"), "녹음 시작 실패 — 녹음기 없음", 옛 상수 "(저장 실패 — 설정 파일 쓰기 확인)"), 녹음기 8("마이크가 아직 사용 중입니다 — …"·"준비 중입니다 — …"·"30초 동안 발화가 감지되지 않았습니다 — …"·"마이크 연결이 끊겼습니다 — …"·"마이크에서 소리가 들어오지 않습니다 — …"·"마이크를 시작할 수 없습니다."·"녹음기가 이미 파괴됨"·"VAD 모델이 없습니다"), 받기 12("다운로드"·"중지"·"준비 중..."·"무결성 검사 중..."·"완료 (검증됨)"·"모델 정보 없음"·"무결성 오류"·"저장할 수 없음(쓰기 권한)"·"디스크 공간 부족"·"전송이 멈춤"·"네트워크 오류"·"오류 발생"), 스피커 카드 옛 설명 1. 더한 것은 아래 채움의 항목이다(내 목소리 카드의 새 글은 Task 1에서 넣었다). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c4b_t3_client.json`

```json
{
 "30초 동안 말소리가 들리지 않았어요 — 다시 해 주세요": "No speech for 30 seconds - try again",
 "다 받았어요": "Downloaded",
 "다시 받기": "Download again",
 "디스크 공간이 모자라요": "Not enough disk space",
 "마이크 연결이 끊겼어요 — 다시 연결한 뒤 다시 해 주세요": "The microphone was disconnected - reconnect it and try again",
 "마이크를 아직 다른 곳에서 쓰고 있어요 — 잠시 뒤 다시 해 주세요": "The microphone is still in use elsewhere - try again in a moment",
 "마이크를 열지 못했어요 — 장치 연결과 Windows 마이크 권한을 확인해 주세요": "Couldn't open the microphone - check the device and Windows microphone access",
 "마이크에서 소리가 들어오지 않아요 — 장치 연결과 Windows 마이크 권한을 확인해 주세요": "No sound is coming from the microphone - check the device and Windows microphone access",
 "말 시작·끝 감지 파일이 없어요 — 아래 카드에서 받아 주세요": "The voice detection file is missing - download it from the card below",
 "받기 취소": "Cancel download",
 "받기가 멈췄어요 — 인터넷 연결을 확인해 주세요": "The download stalled - check your internet connection",
 "받은 파일을 확인하는 중…": "Checking the downloaded file...",
 "받은 파일이 손상됐어요 — 다시 받아 주세요": "The downloaded file is damaged - download it again",
 "받을 파일 정보가 없어요": "No download information",
 "받지 못했어요 — 다시 받아 주세요": "Couldn't download - try downloading again",
 "쓰기 권한이 없어 저장하지 못했어요": "Couldn't save - no write permission",
 "인터넷 연결을 확인해 주세요": "Check your internet connection",
 "준비하는 중…": "Getting ready...",
 "준비하는 중이에요 — 잠시 뒤 다시 해 주세요": "Getting ready - try again in a moment"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c4b_t3_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `client: 19개 채움`, `[]`, `OK`.

- [ ] **Step 7: 정적 게이트 기준치 줄이기, 스크립트 테스트**

옛 글이 사라져 기준치 20건이 고쳐졌다(합니다체 14 — 옛 상태 줄 넷 가운데 셋·옛 안내·진행 글 둘·녹음기 글 여섯·스피커 카드 옛 설명·'VAD 모델이 없습니다'; 금지어 'VAD' 한국어·영어 2; 옛 이름 4 — '라이브러리 탭' 둘·'서버 관리 화면'·'사운드 탭'):

```powershell
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: 첫 실행 종료 코드 1 — `고쳐짐(기준치에서 지운다 — --prune): …` 20줄, `위반 147건 · 기준치 162건 · 예외 5건 · 새 위반 0 · 고쳐짐 20`; `--prune` → `기준치 −20 · 예외 −0 → 기준치 142건`; 다시 → `위반 147건 · 기준치 142건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`; `P+3 passed, S skipped`(Task 0 끝과 같다). 새 위반이 나오면 멈추고 그 문구(또는 채움의 영어)를 고친다.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VadCardView.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VadCardView.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SoundTabController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Voice.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingController.Tabs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsViewFilter.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Status.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/AudioBridge/UtteranceSampler.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/AudioBridge/MicrophoneRecord.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Downloads/AudioModelDownloader.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 소리·마이크 탭 런타임 — 스피커 안내(관리 패널 '목소리·듣기')·마이크 카드 안내 줄(AddMicHint), 말 시작·끝 감지 파일 카드 보임(VadCardView — 없으면 받기 줄, 있으면 기본 보기에서 카드째 숨기고 고급 보기 '있음' 줄, 검사 인자 -vadmissing), 내 목소리 카드 문구를 SoundMicText로(상태 줄·결과·실패는 할 일 + '▸ 자세히' 코드, [지우기] 위험색, 엄격도 기본 보기 낱말·고급 보기 숫자, 마지막 판정 줄은 카드 맨 아래 '고급' 소제목 밑 — SettingsViewFilter.InsertCodeAdvancedHeader), 녹음·받기 글 해요체([받기]·[받기 취소]·[다시 받기]), TryGetComponent, 번역 표 sync, 정적 게이트 기준치 162 → 142 — 스펙 2026-10-16 character-app-ui §3-4·§4-3·§5, 캐릭터 앱 C4b

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 4: 자비스 탭 런타임 — 구역 순서(기본 위·고급 아래), 첫 설명·켜기 안내, 묻기 세부 "고급" 소제목과 들여쓰기, 기록·한도·파일 색인·캐릭터 말투 이름과 안내 해요체

스펙 §3-3. 자비스 탭은 행을 코드가 만든다(`JarvisTabController.BuildRows` — 구역마다 단계 표지 Id, 구역 머리·안내 글도 같은 단계). ① 구역 순서: 기본 구역(자비스 모드·예시 → 한 번 더 묻기 → 예약·메모 목록)을 위로, 고급 구역(도구 허용 → 기록 → 사용자 별칭 → 한도 → 파일 색인 → 캐릭터 말투)을 아래로 — 고급을 끄면 아래가 통째로 숨어 기본 화면이 한 덩어리가 된다(전에는 도구 허용(고급)이 한 번 더 묻기와 예약·메모 목록 사이에 있었다). 고급 구역은 구역 머리가 곧 카드 머리 구실이라 "고급" 소제목을 따로 두지 않는다. ② 첫 설명(공통 §5-2): 머리 '모드' → '자비스 모드' + "말로 컴퓨터 일을 시켜요.", 켜기 줄 '자비스 모드 켜기'(옛 '(대화 + Windows 작업 제어)' 꼬리는 첫 설명이 대신한다) + "켜고 끄면 바로 저장돼요. 트레이·우클릭 메뉴에서도 켜고 끌 수 있어요."(줄 옆 '바로 저장' 표시는 저장 방식 단계 C5 — 이 단계는 글로 알린다). 옛 안내의 서버 컨텍스트 문장은 고급 '한도' 구역의 대화 길이 안내로 옮긴다(관리 패널 화면 이름은 C3의 `PanelScreens.ChatModel`·`PerformanceMemory` — 문구 게이트 ④가 관리 패널 번역과 대조한다). ③ 한 번 더 묻기의 묻기 세부(고급 — 구역 안의 고급 줄)는 마스터 줄 바로 아래 "고급" 소제목(이 탭의 소구역 제목 `SubHeader` — 런타임이 씬 카드에 끼우는 소제목과 같은 모양) 밑에 두고, 하위 칸의 '├/└' 기호를 지우고 라벨을 들여 쓴다(`ToggleRow`의 새 인자 `indent` — 라벨 왼쪽 여백 +24px; 파일 색인의 범위·감시 두 칸도). ④ 기록: '실행 로그를 로그창에 표시' → '실행 기록을 개발자 도구에 남기기'(실제로 개발자 도구 탭의 기록에 쓴다), '기억한 허용 (다시 묻지 않기)' → "'다시 묻지 않기'로 허용한 것", 빈 목록 "아직 없어요". ⑤ 한도: '한 턴 최대 도구 호출 수' → '한 번에 할 수 있는 일 수', '도구 실행 타임아웃' → '일 하나의 시간 한도'. ⑥ 캐릭터 말투: 머리 '고급' → '캐릭터 말투'(런타임의 "고급" 소제목과 이름이 겹치지 않게), '도구 턴에 페르소나 LoRA 사용' → '컴퓨터 일 할 때도 캐릭터 말투(LoRA) 쓰기', 안내 "보통은 켜 두세요. 컴퓨터 일을 배우지 않은 옛 말투 파일을 쓸 때만 끄세요."(옛 안내의 실측 숫자는 뺐다) — **값 `jarvis.useLora`·기본값(켬)·도구 호출 동작은 그대로**(LoRA·도구 호출 설정은 사용자 결정 — 분류·이름·안내만 바꾼다). ⑦ 안내 글 해요체(묻기 세부 둘·파일 색인 — 폴더 목록 줄이기·사용자 별칭·원격 동의 실패), `TryGetComponent`(탭 페이지 릴레이·예약·메모 목록 줄의 `LayoutElement`).

이 Task도 런타임 배선이라 새 EditMode 테스트가 없다(구역 Id·단계는 C1·C2의 `SettingLevelsTests`가 본다 — 이 Task는 Id를 바꾸지 않는다).

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs`, `…/GUI/SettingsUi/JarvisTabController.Lists.cs`, `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(도구), `scripts/ui/client_copy_gate.json`(도구)

- [ ] **Step 1: 구역 순서·문구·들여쓰기**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «// 설정창 '자비스' 탭 컨트롤러 — 템플릿 행을 복제해 예시·마스터·»:

바꾸기 전:
```csharp
// 설정창 '자비스' 탭 컨트롤러 — 템플릿 행을 복제해 예시·마스터·도구 허용·한 번 더 묻기·한도·기록·예약·메모 목록(F15, .Lists 조각)·파일 색인·별칭·고급 행을 쌓고
// BindingSet에 등록한다.
```
바꾼 뒤:
```csharp
// 설정창 '자비스' 탭 컨트롤러 — 템플릿 행을 복제해 기본 구역(자비스 모드·예시·한 번 더 묻기·예약·메모 목록 — F15, .Lists 조각)을 위에, 고급 구역(도구 허용·기록·
// 사용자 별칭·한도·파일 색인·캐릭터 말투)을 아래에 쌓고 BindingSet에 등록한다(스펙 2026-10-16 character-app-ui §3-3, 캐릭터 앱 C4b — 구역 안의 고급 줄인 묻기 세부는
// 그 구역 맨 아래 "고급" 소제목 밑, 하위 칸은 '├/└' 기호 대신 들여쓰기). 자비스 동작·저장값(캐릭터 말투 쓰기 포함)은 그대로 — 자리·이름·안내 글만 바꿨다.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — `MaxCallOptions` 근처:

바꾸기 전:
```csharp
        static readonly int[] MaxCallOptions = { 1, 2, 4, 6, 8 };
        static readonly int[] TimeoutOptions = { 15, 30, 60, 120, 300 };

        Transform _card;
```
바꾼 뒤:
```csharp
        static readonly int[] MaxCallOptions = { 1, 2, 4, 6, 8 };
        static readonly int[] TimeoutOptions = { 15, 30, 60, 120, 300 };
        /// <summary>하위 칸(마스터에 딸린 묻기 세부·파일 색인 범위) 라벨의 왼쪽 들여쓰기(px) — 옛 '├/└' 기호를 대신한다(스펙 §3-3).</summary>
        const float ChildIndent = 24f;

        Transform _card;
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «_relay = page.GetComponent<PageVisibilit»:

바꾸기 전:
```csharp
            _relay = page.GetComponent<PageVisibilityRelay>() ?? page.gameObject.AddComponent<PageVisibilityRelay>();
```
바꾼 뒤:
```csharp
            // 이미 있으면 그것을 — 'GetComponent() ?? AddComponent()'는 Unity의 파괴된 오브젝트 판정을 건너뛴다(C3 검토 후속 M11과 같은 규칙)
            if (!page.TryGetComponent(out _relay)) _relay = page.gameObject.AddComponent<PageVisibilityRelay>();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «/// 위에서 아래로 "켤까 → 예시 → 언제 물어볼까 → 무엇을 시킬까»:

바꾸기 전:
```csharp
        /// 위에서 아래로 "켤까 → 예시 → 언제 물어볼까 → 무엇을 시킬까 → 무엇이 남았나(예약·메모·기록·별칭) → 얼마나 → 파일 색인 → 고급" 순
        /// (스펙 2026-10-07 settings-tab-reorder: 처음에 꼭 만지는 것 → 자주 보는 것 → 한 번 맞추면 안 보는 것).
```
바꾼 뒤:
```csharp
        /// 기본 구역을 위로, 고급 구역을 그 아래로(스펙 2026-10-16 character-app-ui §3-3 — 고급을 끄면 아래 구역이 통째로 숨는다): 켤까 → 예시 → 언제 물어볼까 →
        /// 무엇이 남았나(예약·메모) | 무엇을 시킬까(도구 허용) → 기록 → 별칭 → 얼마나(한도) → 파일 색인 → 캐릭터 말투.
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «BeginSection(SettingLevels.Ids.JarvisToo»:

바꾸기 전:
```csharp
            BeginSection(SettingLevels.Ids.JarvisTools); BuildToolPermissionRows();
            BeginSection(SettingLevels.Ids.JarvisLists); BuildListRows();   // 예약·메모 목록(F15, JarvisTabController.Lists) — 내용은 BindLists 뒤에 채운다
            BeginSection(SettingLevels.Ids.JarvisHistory); BuildHistoryRows();
            BeginSection(SettingLevels.Ids.JarvisAlias); BuildAliasRows();
            BeginSection(SettingLevels.Ids.JarvisLimits); BuildLimitRows();
            BeginSection(SettingLevels.Ids.JarvisFileIndex); BuildFileIndexRows();
            BeginSection(SettingLevels.Ids.JarvisStyle); BuildAdvancedRows();
```
바꾼 뒤:
```csharp
            BeginSection(SettingLevels.Ids.JarvisLists); BuildListRows();   // 예약·메모 목록(F15, JarvisTabController.Lists) — 내용은 BindLists 뒤에 채운다
            // ── 여기부터 고급 구역(머리째 숨는다 — 구역 머리가 곧 카드 머리 구실이라 "고급" 소제목은 두지 않는다) ──
            BeginSection(SettingLevels.Ids.JarvisTools); BuildToolPermissionRows();
            BeginSection(SettingLevels.Ids.JarvisHistory); BuildHistoryRows();
            BeginSection(SettingLevels.Ids.JarvisAlias); BuildAliasRows();
            BeginSection(SettingLevels.Ids.JarvisLimits); BuildLimitRows();
            BeginSection(SettingLevels.Ids.JarvisFileIndex); BuildFileIndexRows();
            BeginSection(SettingLevels.Ids.JarvisStyle); BuildStyleRows();
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — `BuildModeAndExamples` 근처:

바꾸기 전:
```csharp
        /// <summary>1) 모드 마스터 한 줄 + 2) 예시 문구.</summary>
        void BuildModeAndExamples()
        {
            // 1) 모드 — 마스터 한 줄
            Header(Loc.T("모드"));
            _masterToggle = ToggleRow(Loc.T("자비스 모드 켜기 (대화 + Windows 작업 제어)"),
```
바꾼 뒤:
```csharp
        /// <summary>1) 자비스 모드 — 첫 설명 + 마스터 한 줄 + 2) 예시 문구.</summary>
        void BuildModeAndExamples()
        {
            // 1) 자비스 모드 — 고유 기능 이름이라 머리 아래 한 줄 설명을 단다(공통 설계 §5-2, 스펙 §3-3·§14-12 — 머리는 짧게, 설명은 줄로)
            Header(Loc.T("자비스 모드"));
            NoteText(Loc.T("말로 컴퓨터 일을 시켜요."));
            _masterToggle = ToggleRow(Loc.T("자비스 모드 켜기"),
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «// 컨텍스트 안내(D1 확인) — 서버 기본 컨텍스트(13,312)면 »:

바꾸기 전:
```csharp
            // 컨텍스트 안내(D1 확인) — 서버 기본 컨텍스트(13,312)면 도구 목록 + 대화 기록 3,000이 들어가고, 모자라면 관리 패널 LLM 탭이 컨텍스트 칸 아래에 경고한다.
            NoteText(Loc.T("설정 저장 없이 즉시 적용됩니다. 트레이/우클릭 메뉴에서도 켜고 끌 수 있어요. 서버 컨텍스트는 기본값(13,312)이면 충분하고, 모자라면 관리 패널 LLM 탭의 컨텍스트 칸 아래에 경고가 떠요."));
```
바꾼 뒤:
```csharp
            // 이 줄은 [확인] 없이 바로 저장한다(SetMaster) — 줄 옆 '바로 저장' 표시는 저장 방식 단계(C5)가 단다. 서버 대화 길이 안내는 고급 '한도' 구역으로 옮겼다.
            NoteText(Loc.T("켜고 끄면 바로 저장돼요. 트레이·우클릭 메뉴에서도 켜고 끌 수 있어요."));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «ShowRemoteNotice(Loc.T("확인할 수 없어 켜지 않았습니»:

바꾸기 전:
```csharp
                    ShowRemoteNotice(Loc.T("확인할 수 없어 켜지 않았습니다"));
```
바꾼 뒤:
```csharp
                    ShowRemoteNotice(Loc.T("확인할 수 없어 켜지 않았어요"));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «/// <summary>3) 한 번 더 묻기(모드 바로 다음 — 안전 설»:

바꾸기 전:
```csharp
        /// <summary>3) 한 번 더 묻기(모드 바로 다음 — 안전 설정을 도구 허용보다 먼저 본다) — 마스터+하위 / 마스터 무관 / 확인 방식 세 묶음.</summary>
```
바꾼 뒤:
```csharp
        /// <summary>
        /// 3) 한 번 더 묻기(모드 바로 다음 — 안전 설정을 도구 허용보다 먼저 본다) — 마스터(기본) 아래 "고급" 소제목 밑에 묻기 세부: 마스터에 딸린 여섯(들여쓰기) /
        /// 마스터와 따로 / 확인 방식 세 묶음(스펙 §3-3·§14-24 — 런타임이 끼우는 "고급" 소제목과 같은 모양의 소구역 제목).
        /// </summary>
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «AddConfirmChild(Loc.T("  ├ 전원·네트워크 토글 (잠»:

바꾸기 전:
```csharp
            AddConfirmChild(Loc.T("  ├ 전원·네트워크 토글 (잠금·절전·Wi-Fi 끄기 등)"),
                () => A.jarvis.confirmPower, v => A.jarvis.confirmPower = v);
            AddConfirmChild(Loc.T("  ├ 휴지통 이동·비우기·메모 삭제"),
                () => A.jarvis.confirmRecycle, v => A.jarvis.confirmRecycle = v);
            AddConfirmChild(Loc.T("  ├ 앱·프로세스 강제 종료"),
                () => A.jarvis.confirmForceKill, v => A.jarvis.confirmForceKill = v);
            AddConfirmChild(Loc.T("  ├ 파일 덮어쓰기"),
                () => A.jarvis.confirmFileOverwrite, v => A.jarvis.confirmFileOverwrite = v);
            AddConfirmChild(Loc.T("  ├ 키보드 입력 보조 (대신 타이핑·단축키)"),
                () => A.jarvis.confirmInput, v => A.jarvis.confirmInput = v);
            AddConfirmChild(Loc.T("  └ 캐릭터·생각 모드·리얼톡 변경 확인"),   // '리얼톡' 표기 통일(C16)
```
바꾼 뒤:
```csharp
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
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «NoteText(Loc.T("끄면 PowerShell·명령뿐 아니라 인자»:

바꾸기 전:
```csharp
            NoteText(Loc.T("끄면 PowerShell·명령뿐 아니라 인자를 붙인 앱 실행, 문서·미디어가 아닌 파일 열기, 실행·스크립트 파일 만들기·이름 바꾸기, 시작프로그램·앱 데이터 폴더에 쓰기도 묻지 않고 실행합니다."));
            ToggleRow(Loc.T("앱 종료·재시작"),
                () => A.jarvis.confirmAppExit, v => A.jarvis.confirmAppExit = v);
            NoteText(Loc.T("되돌릴 수 없어서 '한 번 더 묻기'를 꺼도 물어봅니다"));
```
바꾼 뒤:
```csharp
            NoteText(Loc.T("끄면 PowerShell·명령뿐 아니라 인자를 붙인 앱 실행, 문서·미디어가 아닌 파일 열기, 실행·스크립트 파일 만들기·이름 바꾸기, 시작프로그램·앱 데이터 폴더에 쓰기도 묻지 않고 실행해요."));
            ToggleRow(Loc.T("앱 종료·재시작"),
                () => A.jarvis.confirmAppExit, v => A.jarvis.confirmAppExit = v);
            NoteText(Loc.T("되돌릴 수 없어서 '한 번 더 묻기'를 꺼도 물어봐요"));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — `BuildHistoryRows` 근처:

바꾸기 전:
```csharp
        /// <summary>6) 실행 기록 — 자주 들여다보는 구역이라 예약·메모 목록 바로 아래.</summary>
        void BuildHistoryRows()
        {
            Header(Loc.T("기록"));
            ToggleRow(Loc.T("실행 로그를 로그창에 표시"),
                () => A.jarvis.showInLog, v => A.jarvis.showInLog = v);
            Row(Loc.T("최근 실행 기록 (20건)"), Loc.T("지우기"), () => { _log?.Clear(); PaintHistory(); });
            _history = NoteText("—");
            Row(Loc.T("기억한 허용 (다시 묻지 않기)"), Loc.T("모두 지우기"), () => { _allow?.Clear(); PaintAllow(); });
            _allowNote = NoteText("—");
        }

        /// <summary>8) 한도 — 한 번 맞추면 안 보는 값.</summary>
        void BuildLimitRows()
        {
            Header(Loc.T("한도"));
            Cycle(Loc.T("한 턴 최대 도구 호출 수"), MaxCallOptions, Loc.T("회", ctx: "도구 호출"),
                () => A.jarvis.maxCalls, v => A.jarvis.maxCalls = v);
            Cycle(Loc.T("도구 실행 타임아웃"), TimeoutOptions, Loc.T("초"),
                () => A.jarvis.toolTimeoutSec, v => A.jarvis.toolTimeoutSec = v);
```
바꾼 뒤:
```csharp
        /// <summary>6) 실행 기록(고급) — 개발자 도구 탭의 기록에 남기기·최근 실행 기록·'다시 묻지 않기'로 허용한 것.</summary>
        void BuildHistoryRows()
        {
            Header(Loc.T("기록"));
            // 켜면 실행 기록 줄을 개발자 도구 탭의 기록(DebugLog)에도 남긴다 — 옛 이름 '로그창'은 그 기록 화면이었다(스펙 §3-3)
            ToggleRow(Loc.T("실행 기록을 개발자 도구에 남기기"),
                () => A.jarvis.showInLog, v => A.jarvis.showInLog = v);
            Row(Loc.T("최근 실행 기록 (20건)"), Loc.T("지우기"), () => { _log?.Clear(); PaintHistory(); });
            _history = NoteText("—");
            // [모두 지우기] 앞의 확인 카드는 확인 창 단계(C6)
            Row(Loc.T("'다시 묻지 않기'로 허용한 것"), Loc.T("모두 지우기"), () => { _allow?.Clear(); PaintAllow(); });
            _allowNote = NoteText("—");
        }

        /// <summary>8) 한도(고급) — 한 번 맞추면 안 보는 값과 서버의 대화 길이 안내.</summary>
        void BuildLimitRows()
        {
            Header(Loc.T("한도"));
            Cycle(Loc.T("한 번에 할 수 있는 일 수"), MaxCallOptions, Loc.T("회", ctx: "도구 호출"),
                () => A.jarvis.maxCalls, v => A.jarvis.maxCalls = v);
            Cycle(Loc.T("일 하나의 시간 한도"), TimeoutOptions, Loc.T("초"),
                () => A.jarvis.toolTimeoutSec, v => A.jarvis.toolTimeoutSec = v);
            // 대화 길이 안내(D1 확인 — 옛 켜기 줄 안내에서 옮겼다): 서버 기본 컨텍스트(13,312)면 도구 목록 + 대화 기록 3,000이 들어가고, 모자라면 관리 패널
            // '대화 모델' 탭 고급 설정 '성능·메모리'가 알린다(스펙 §3-3). 화면 이름은 Intro/Model/PanelScreens(문구 게이트 ④가 관리 패널 번역과 대조).
            NoteText(Loc.F("서버의 대화 길이 한도는 기본값이면 충분해요. 모자라면 관리 패널 '{0}' 탭의 고급 설정 '{1}'가 알려 줘요.",
                OpenMascotAI.Intro.PanelScreens.ChatModel, OpenMascotAI.Intro.PanelScreens.PerformanceMemory));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «ToggleRow(Loc.T("  ├ 범위를 모든 드라이브로 넓히기 — »:

바꾸기 전:
```csharp
            ToggleRow(Loc.T("  ├ 범위를 모든 드라이브로 넓히기 — 고정 드라이브 전체 (첫 색인 오래 걸림)"),
                () => A.jarvis.fileIndexAllDrives, v => A.jarvis.fileIndexAllDrives = v);
            ToggleRow(Loc.T("  └ 상주 감시 — 파일 생성·삭제를 실시간 반영"),
                () => A.jarvis.fileIndexWatch, v => A.jarvis.fileIndexWatch = v);
            NoteText(Loc.T("색인이 꺼져 있거나 범위 밖 폴더는 예전처럼 실시간으로 훑습니다. 개발 폴더 노이즈(.git·node_modules·Library·venv·Temp·Logs·Build 등)와 숨김 폴더는 색인에서 제외됩니다 — 같은 이름의 일반 폴더도 함께 빠지니 참고하세요."));
```
바꾼 뒤:
```csharp
            ToggleRow(Loc.T("범위를 모든 드라이브로 넓히기 — 고정 드라이브 전체 (첫 색인 오래 걸림)"),
                () => A.jarvis.fileIndexAllDrives, v => A.jarvis.fileIndexAllDrives = v, indent: true);
            ToggleRow(Loc.T("상주 감시 — 파일 생성·삭제를 실시간 반영"),
                () => A.jarvis.fileIndexWatch, v => A.jarvis.fileIndexWatch = v, indent: true);
            NoteText(Loc.T("색인이 꺼져 있거나 범위 밖인 폴더는 그때그때 훑어요. 개발용 폴더(.git·node_modules 등)와 숨김 폴더는 색인에서 빠져요 — 이름이 같은 일반 폴더도 함께 빠져요."));
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — `BuildAdvancedRows` 근처:

바꾸기 전:
```csharp
            NoteText(Loc.T("메모장이 열리면 \"이름 = 대상\" 형식으로 한 줄씩 적고 저장하세요. 대상이 https:// 주소면 사이트, 실행 파일 경로면 앱으로 동작하고, 저장하면 바로 반영됩니다. 예: 치지직생방 = https://chzzk.naver.com/lives. 캐릭터에게 \"이 주소를 ○○로 등록해 둬\"라고 말해도 됩니다(항상 확인창을 거칩니다)."));
        }

        /// <summary>10) 고급.</summary>
        void BuildAdvancedRows()
        {
            Header(Loc.T("고급"));
            ToggleRow(Loc.T("도구 턴에 페르소나 LoRA 사용"),
                () => A.jarvis.useLora, v => A.jarvis.useLora = v);
            NoteText(Loc.T("재학습(도구 샘플 포함) LoRA면 켠 채로 두세요 — 도구 데이터 없이 학습한 구 LoRA일 때만 끕니다(그쪽은 도구 호출을 억누름: 실측 Gemma4 0/20 · Qwen3.8 2/20)"));
        }

        /// <summary>마스터 종속 토글 행 — 토글과 라벨을 목록에 넣어 SetConfirmChildrenEnabled가 함께 잠근다.</summary>
        void AddConfirmChild(string label, Func<bool> get, Action<bool> set)
        {
            var t = ToggleRow(label, get, set);
```
바꾼 뒤:
```csharp
            NoteText(Loc.T("메모장이 열리면 \"이름 = 대상\" 꼴로 한 줄씩 적고 저장하세요. 대상이 https:// 주소면 사이트, 실행 파일 경로면 앱으로 열리고, 저장하면 바로 반영돼요. 예: 치지직생방 = https://chzzk.naver.com/lives. 캐릭터에게 \"이 주소를 ○○로 등록해 둬\"라고 말해도 돼요(늘 확인 창을 거쳐요)."));
        }

        /// <summary>
        /// 10) 캐릭터 말투(고급, 옛 머리 '고급' — 런타임이 끼우는 "고급" 소제목과 이름이 겹치지 않게, 스펙 §3-3·§14-24). 켜고 끄는 값(jarvis.useLora — 컴퓨터 일 하는 턴에도
        /// 캐릭터 말투 파일을 쓸지)과 그 기본값은 사용자 결정이라 그대로 두고 이름·안내만 쉬운 말로(LoRA는 늘 "캐릭터 말투(LoRA)" — 공통 설계 결정 6).
        /// </summary>
        void BuildStyleRows()
        {
            Header(Loc.T("캐릭터 말투"));
            ToggleRow(Loc.T("컴퓨터 일 할 때도 캐릭터 말투(LoRA) 쓰기"),
                () => A.jarvis.useLora, v => A.jarvis.useLora = v);
            NoteText(Loc.T("보통은 켜 두세요. 컴퓨터 일을 배우지 않은 옛 말투 파일을 쓸 때만 끄세요."));
        }

        /// <summary>마스터 종속 토글 행(들여쓰기) — 토글과 라벨을 목록에 넣어 SetConfirmChildrenEnabled가 함께 잠근다.</summary>
        void AddConfirmChild(string label, Func<bool> get, Action<bool> set)
        {
            var t = ToggleRow(label, get, set, indent: true);
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «Toggle ToggleRow(string label, Func<bool»:

바꾸기 전:
```csharp
        Toggle ToggleRow(string label, Func<bool> get, Action<bool> set, Action<bool> onChanged = null,
                         Action<Binding<bool>> onBound = null)
        {
            var row = CloneRow(_toggleTemplate, "Toggle_" + label);
            var tmp = LabelOf(row);
            if (tmp != null) tmp.text = label;
```
바꾼 뒤:
```csharp
        /// <param name="indent">하위 칸이면 라벨을 ChildIndent만큼 들여 쓴다(옛 '├/└' 기호 대신, 스펙 §3-3).</param>
        Toggle ToggleRow(string label, Func<bool> get, Action<bool> set, Action<bool> onChanged = null,
                         Action<Binding<bool>> onBound = null, bool indent = false)
        {
            var row = CloneRow(_toggleTemplate, "Toggle_" + label);
            var tmp = LabelOf(row);
            if (tmp != null)
            {
                tmp.text = label;
                if (indent) tmp.margin = new Vector4(tmp.margin.x + ChildIndent, tmp.margin.y, tmp.margin.z, tmp.margin.w);
            }
```

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs` — «if (all == null || all.Count == 0) { _al»:

바꾸기 전:
```csharp
            if (all == null || all.Count == 0) { _allowNote.text = Loc.T("기억한 허용 없음"); return; }
```
바꾼 뒤:
```csharp
            if (all == null || all.Count == 0) { _allowNote.text = Loc.T("아직 없어요"); return; }
```

- [ ] **Step 2: 예약·메모 목록 줄의 `TryGetComponent`**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.Lists.cs` — «var le = go.GetComponent<LayoutElement>(»:

바꾸기 전:
```csharp
            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
```
바꾼 뒤:
```csharp
            // 이미 있으면 그것을 — 'GetComponent() ?? AddComponent()'는 Unity의 파괴된 오브젝트 판정을 건너뛴다(C3 검토 후속 M11과 같은 규칙)
            if (!go.TryGetComponent(out LayoutElement le)) le = go.AddComponent<LayoutElement>();
```

- [ ] **Step 3: 컴파일 확인, 남은 옛 글 찾기**

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Settings.Tests.SettingLevelsTests|OpenMascotAI.Settings.Tests.SettingsLayoutSpecTests", "-testResults", "$Proj\Logs\c4b_t4.xml", "-logFile", "$Proj\Logs\c4b_t4.log")
Read-TestRun "$Proj\Logs\c4b_t4.xml"
Show-CompileErrors "$Proj\Logs\c4b_t4.log"
$T4 = @("GUI/SettingsUi/JarvisTabController.cs", "GUI/SettingsUi/JarvisTabController.Lists.cs") | ForEach-Object { "OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/$_" }
Select-String -Path $T4 -Pattern 'Loc\.[TF]\("[^"]*(니다|├|└|LoRA 사용|로그창|컨텍스트|즉시 적용|타임아웃|도구 호출 수)|GetComponent<\w+>\(\) \?\? [\w.]*AddComponent' | ForEach-Object { "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
```

Expected: `total=59 passed=59 failed=0`(SettingLevels 31 + SettingsLayoutSpec 28), `error CS` 없음(자비스 탭이 컴파일된다), 찾기는 아무 줄도 없다(합니다체·옛 기호 '├/└'·옛 이름('LoRA 사용'·'로그창'·'컨텍스트'·'즉시 적용'·'타임아웃'·'도구 호출 수')이 든 `Loc` 글과 `GetComponent<…>() ?? AddComponent` 꼴이 남지 않았다). 줄이 나오면 그 자리의 옛 글을 위 편집처럼 바꾼다.

- [ ] **Step 4: 번역 표 — `sync` 한 번, 채움 하나**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $env:PYTHONIOENCODING = "utf-8"
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +25 −23 → 1001개`, `web: +0 −0 → 1702개`. 지운 것은 옛 글 23개 — '├/└'가 붙은 칸 여덟(묻기 세부 여섯·파일 색인 둘), 옛 머리 "모드", "자비스 모드 켜기 (대화 + Windows 작업 제어)", 옛 켜기 안내("설정 저장 없이 즉시 적용됩니다. …"), "확인할 수 없어 켜지 않았습니다", 합니다체 안내 넷(묻기 세부 둘·파일 색인·사용자 별칭), "실행 로그를 로그창에 표시"·"기억한 허용 (다시 묻지 않기)"·"기억한 허용 없음", "한 턴 최대 도구 호출 수"·"도구 실행 타임아웃", "도구 턴에 페르소나 LoRA 사용"과 그 안내; 더한 것은 아래 채움의 항목이다("자비스 모드"·"고급"은 이미 있는 키). 다른 항목이 지워지거나 더해지면 멈추고 보고한다.

채움 `fill_c4b_t4_client.json`

```json
{
 "'다시 묻지 않기'로 허용한 것": "Allowed with 'Don't ask again'",
 "끄면 PowerShell·명령뿐 아니라 인자를 붙인 앱 실행, 문서·미디어가 아닌 파일 열기, 실행·스크립트 파일 만들기·이름 바꾸기, 시작프로그램·앱 데이터 폴더에 쓰기도 묻지 않고 실행해요.": "Turning this off also skips asking for launching apps with arguments, opening files that are not documents or media, creating or renaming executable/script files, and writing to the Startup or app data folders - not just PowerShell and commands.",
 "되돌릴 수 없어서 '한 번 더 묻기'를 꺼도 물어봐요": "These can't be undone, so they still ask even when 'Ask again' is off",
 "말로 컴퓨터 일을 시켜요.": "Tell it to do things on your computer.",
 "메모장이 열리면 \"이름 = 대상\" 꼴로 한 줄씩 적고 저장하세요. 대상이 https:// 주소면 사이트, 실행 파일 경로면 앱으로 열리고, 저장하면 바로 반영돼요. 예: 치지직생방 = https://chzzk.naver.com/lives. 캐릭터에게 \"이 주소를 ○○로 등록해 둬\"라고 말해도 돼요(늘 확인 창을 거쳐요).": "When Notepad opens, write one entry per line as \"name = target\" and save. An https:// target opens as a site and an executable path opens as an app; changes apply as soon as you save. Example: chzzklive = https://chzzk.naver.com/lives. You can also tell the character \"Register this address as ...\" (it always asks for confirmation).",
 "범위를 모든 드라이브로 넓히기 — 고정 드라이브 전체 (첫 색인 오래 걸림)": "All fixed drives (first indexing is slow)",
 "보통은 켜 두세요. 컴퓨터 일을 배우지 않은 옛 말투 파일을 쓸 때만 끄세요.": "Keep this on normally. Turn it off only for an old style file that wasn't trained on computer tasks.",
 "상주 감시 — 파일 생성·삭제를 실시간 반영": "Live watch - track file changes in real time",
 "색인이 꺼져 있거나 범위 밖인 폴더는 그때그때 훑어요. 개발용 폴더(.git·node_modules 등)와 숨김 폴더는 색인에서 빠져요 — 이름이 같은 일반 폴더도 함께 빠져요.": "Folders outside the index (or with indexing off) are scanned on the spot. Developer folders (.git, node_modules, etc.) and hidden folders are left out of the index - regular folders with the same names are left out too.",
 "서버의 대화 길이 한도는 기본값이면 충분해요. 모자라면 관리 패널 '{0}' 탭의 고급 설정 '{1}'가 알려 줘요.": "The server's default conversation length limit is enough. If it runs short, the control panel's '{0}' tab shows it under advanced settings '{1}'.",
 "실행 기록을 개발자 도구에 남기기": "Keep execution records in Developer tools",
 "아직 없어요": "None yet",
 "앱·프로세스 강제 종료": "Force-closing apps/processes",
 "일 하나의 시간 한도": "Time limit per task",
 "자비스 모드 켜기": "Turn on Jarvis Mode",
 "전원·네트워크 토글 (잠금·절전·Wi-Fi 끄기 등)": "Power/network toggles (lock, sleep, Wi-Fi off, etc.)",
 "캐릭터 말투": "Character style",
 "캐릭터·생각 모드·리얼톡 변경 확인": "Changing character, Thinking mode, or RealTalk",
 "컴퓨터 일 할 때도 캐릭터 말투(LoRA) 쓰기": "Use the character style (LoRA) for computer tasks too",
 "켜고 끄면 바로 저장돼요. 트레이·우클릭 메뉴에서도 켜고 끌 수 있어요.": "Saves instantly when you switch it. You can also turn it on or off from the tray or right-click menu.",
 "키보드 입력 보조 (대신 타이핑·단축키)": "Keyboard input assist (typing, shortcuts)",
 "파일 덮어쓰기": "Overwriting files",
 "한 번에 할 수 있는 일 수": "Tasks per request",
 "확인할 수 없어 켜지 않았어요": "Couldn't ask for confirmation, so it wasn't turned on",
 "휴지통 이동·비우기·메모 삭제": "Recycle Bin (move/empty), deleting memos"
}
```

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c4b_t4_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
```

Expected: `client: 25개 채움`, `[]`, `OK`. 캐릭터 말투 칸의 영어는 "Use the character style (LoRA) for computer tasks too"(용어 사전의 '캐릭터 말투(LoRA)' — 기술 이름은 괄호로 함께).

- [ ] **Step 5: 정적 게이트 기준치 줄이기, 스크립트 테스트**

옛 글이 사라져 기준치 18건이 고쳐졌다(옛 켜기 안내 하나가 여덟 — 금지어 'LLM'·'컨텍스트' 한국어·영어 넷과 영어 서버 화면 이름 하나, 합니다체, 옛 이름 '즉시 적용'·'LLM 탭'; LoRA 금지어 넷 — 옛 칸·옛 안내 × 한국어·영어; 합니다체 다섯 — 묻기 세부 둘·파일 색인·사용자 별칭·원격 동의 실패; 옛 이름 '로그창' 하나):

```powershell
& $PY scripts/ui/check_client_copy.py
& $PY scripts/ui/check_client_copy.py --prune
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider
```

Expected: 첫 실행 종료 코드 1 — `고쳐짐(기준치에서 지운다 — --prune): …` 18줄, `위반 129건 · 기준치 142건 · 예외 5건 · 새 위반 0 · 고쳐짐 18`; `--prune` → `기준치 −18 · 예외 −0 → 기준치 124건`; 다시 → `위반 129건 · 기준치 124건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`; `P+3 passed, S skipped`(Task 0 끝과 같다). 새 캐릭터 말투 칸 '…캐릭터 말투(LoRA) 쓰기'는 용어 사전이 허용한 꼴이라 금지어에 걸리지 않는다 — 새 위반이 나오면 멈추고 그 문구(또는 채움의 영어)를 고친다.

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.Lists.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json scripts/ui/client_copy_gate.json
git status --short
git commit -m "feat(client): 자비스 탭 런타임 — 기본 구역(자비스 모드·예시·한 번 더 묻기·예약·메모 목록)을 위로 고급 구역(도구 허용·기록·사용자 별칭·한도·파일 색인·캐릭터 말투)을 아래로, 첫 설명 '말로 컴퓨터 일을 시켜요.'·켜기 안내 '켜고 끄면 바로 저장돼요', 묻기 세부는 '고급' 소제목 밑 들여쓰기(├/└ 지움), 기록·한도 쉬운 이름, 대화 길이 안내는 한도 구역으로(관리 패널 '대화 모델'·'성능·메모리'), 캐릭터 말투 구역 이름·안내(값·기본값·동작 그대로), 안내 해요체, TryGetComponent, 번역 표 sync, 정적 게이트 기준치 142 → 124 — 스펙 2026-10-16 character-app-ui §3-3, 캐릭터 앱 C4b

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 5: 전체 확인 — EditMode 전체·게이트·Win64 빌드·실빌드(두 탭 기본·고급 × 한국어·영어 글 쏟기와 '후' 캡처, 말 시작·끝 감지 파일이 없는 화면)

**Files:** (코드 변경 없음 — 실패가 나오면 고친 커밋을 그 Task의 꼴로 더하고 이 Task를 다시 돈다. 결과 파일·캡처는 스크래치에만)

> **이 Task의 기대값 중 무엇을 쟀나(계획 검증 기록 참고)**: 계획을 확인할 때 이 Task는 Step 1(EditMode 전체)·Step 2를 돈 뒤 Step 3의 빌드 15초째에 PC가 멈췄고(2026-10-22 10:52), 조정자 지시로 다시 돌리지 않았다 — Step 3부터의 무거운 결과는 구현자가 처음 잰다. **잰 값**: Step 1의 `total=3540 passed=3537 failed=1 skipped=2`(실패는 `OrtUnityEnvTest.GetOrtLibPathExists` 하나, `error CS` 없음 — 멈추기 전에 써진 결과 파일이 그대로 남았다), Step 2의 파이썬·번역 표·게이트 수(`277 passed, 3 skipped · 관리 패널 209 passed`·`[]`·`OK`·`위반 129건 · 기준치 124건 · 예외 5건` — 계획을 끝까지 적용한 재생 트리에서, 실제로 구운 씬·프리팹 포함), 같은 빌드·실빌드 명령의 꼴(Task 0 끝에서 — 빌드 `Succeeded`·`boot.config`의 `force-d3d11-bitblt-model=`·실빌드 여덟 번 모두 투명 창 검사 통과), Task별 필터 실행(Task 1 66/66 · Task 2 베이크 전 58/61 → 베이크 뒤 61/61 · Task 3 73/73 · Task 4 59/59). **계산만 한 값([계산 — 계획 확인 때 재지 못함] 표시)**: Step 3의 끝 상태 빌드, Step 5~7의 여섯 실행(shown 수·투명 창 검사·로그 줄·`--where-has`/`--absent`/`--zero`의 글 — 코드·씬 표·채움에서 옮겨 적었다), Task 6의 '후' 캡처 모습. 이 자리에서 기대와 다르면 구현의 잘못이라고 단정하지 말고(계획의 물음일 수 있다) 무엇이 다른지 그대로 적어 보고한다 — 글이 다르면 코드·번역 표의 실제 글과 계획 글을, 수가 다르면 어느 테스트가 더 돌거나 덜 돌았는지를.

- [ ] **Step 1: EditMode 전체(스크래치 사본)**

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj\Logs\c4b_full.xml", "-logFile", "$Proj\Logs\c4b_full.log")
Read-TestRun "$Proj\Logs\c4b_full.xml"
Show-CompileErrors "$Proj\Logs\c4b_full.log"
```

Expected: (잰 값 — 계획 확인 때 `total=3540 passed=3537 failed=1 skipped=2`) `total=B+23`(C4a 끝이 3517이면 3540), `failed=1`(Task 0과 같은 `OrtUnityEnvTest.GetOrtLibPathExists`만), `error CS` 없음.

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

Expected: (잰 값 — 재생 끝 상태) `P+3 passed, S skipped`(Task 0 끝과 같은 수 — Task 0b의 셋); `[]`; `[]`; `OK`; `위반 129건 · 기준치 124건 · 예외 5건 · 새 위반 0 · 고쳐짐 0`; 관리 패널 정적 테스트 Task 0과 같은 수 모두 통과.

- [ ] **Step 3: Win64 빌드(스크래치 사본 → 스크래치 빌드 폴더)**

```powershell
. "<스크래치>\c4bunity\c4bunity.ps1"
Sync-Scratch
Select-String -Path "$Proj\ProjectSettings\ProjectSettings.asset" -Pattern "^  productName:"
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$Tmp\omac5b", "-logFile", "$Proj\Logs\c4b_build.log") -TimeoutMin 60
Select-String -Path "$Proj\Logs\c4b_build.log" -Pattern "\[PlayerBuild\]"
Show-CompileErrors "$Proj\Logs\c4b_build.log"
Test-Path "<스크래치>\c4bbuild\OpenMascotAI_Data\StreamingAssets\Vad\silero_vad.onnx"
Select-String -Path "<스크래치>\c4bbuild\OpenMascotAI_Data\boot.config" -Pattern "^force-d3d11-bitblt-model" | ForEach-Object { $_.Line }
```

Expected: **[계산 — 계획 확인 때 재지 못함]** `productName: OpenMascotAI C4b Check`, `[PlayerBuild] Succeeded errors=0 …`, `error CS` 없음, `True`; 그 뒤 줄 `force-d3d11-bitblt-model=`(투명 창 전제 — 플립 모델이 아닌 비트블트 스왑체인. 없으면 확인용 빌드가 화면 전체를 검게 덮는다: 빌드 중 PC가 멈추면 `boot.config`가 크기만 남고 내용이 0이 될 수 있고, 증분 다시 빌드는 크기·시각이 같은 그 파일을 다시 쓰지 않는다 — 그때는 실빌드를 띄우지 말고 머리글의 'PC가 멈췄으면' 순서대로 사본을 지우고 빌드 폴더를 비운 뒤 이 Step을 처음부터 다시 한다).

- [ ] **Step 4: 실빌드 준비 — 확인, 변수**

먼저 확인한다(Task 0 Step 23과 같다): ① 사용자의 캐릭터 앱이 켜져 있지 않아야 한다(켜져 있으면 멈추고 보고, 대신 끄지 않는다). ② 스크래치 포트 47545·47990~47993을 다른 프로그램이 쓰지 않는다. 무인 확인은 아무것도 누르지 않는다(작업 환경 — [등록]·[보정]·[지우기]·[받기]·자비스 켜기는 사용자 실측 점검표). 앱은 바탕화면 위에 1~2분씩 뜬다(누르지 않는다). 매 실행 투명 창 검사가 돈다(Task 0 Step 23 — 주 모니터의 거의 검은 비율이 +0.25 이상 오르면 실패). 매 실행의 첫 `shown`은 시작 화면 원인 화면(`[IntroDump] intro/…`)이고, 30초 뒤 메인 화면이 뜬 다음 검사 인자가 돈다. 이 Task의 실행은 `--shots`로 '후' 캡처를 함께 남긴다(Task 6이 본다).

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $B = "<스크래치>\c4bbuild"; $O = "<스크래치>\c4bout"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$PP = @("-panelports", "47990-47993")
$TABS = @("-settingstab", "Voice,Voicem,Voiceb,Jarvis,Jarvism,Jarvisb", "-settingstabdelay", "10", "-settingstabstep", "2.5")
$A = "$O\after"
$FIVE = @("[SettingsView] 서버 연결 탭 상태 카드 — 관리 패널 줄·'▸ 자세히' 설치", "[SettingsView] 숨긴 값 알림 줄", "[SettingsView] 캐릭터 탭 안내 줄 설치(ViewRow_ServerHint)", "[SettingsView] 그래픽 탭 '직접 설정' 안내 두 줄 설치", "[SettingsView] '고급 설정 보기' 스위치 설치")
$FIVEBAD = @("자비스 RowTemplate 없음", "자비스 RowTemplate의 Label·버튼", "덧붙임 생략", "안내 줄 생략", "'직접 설정' 안내 생략", "숨긴 값 알림 줄 결손", "스위치를 만들 수 없음", "템플릿에 Toggle 없음")
$OK = @("[SettingsView] 말 시작·끝 감지 파일 카드 설치 — 파일 있음", "[UiBootstrap] 화자 카드 배선 완료", "[SettingsLayout] 설정 카드 순서 — 스펙과 일치", "[SettingsLayout] 단계 표 대상 — 씬과 일치") + $FIVE
$BAD = @("단계 표지가 없는 설정 줄", "단계 표에 없는 코드 줄 Id", "[UiBootstrap] 마이크 카드 안내 줄", "말 시작·끝 감지 파일 카드 보임 생략", "[UiBootstrap] 호출 활성화", "카드 구성 결손", "페이지 구성 결손") + $FIVEBAD
```

- [ ] **Step 5: 실빌드 — 두 탭 기본 보기(한국어·영어) 금지어 0건**

```powershell
& $PY "<스크래치>\c4brun.py" $B $A s_ko --shots --expect 7 --seconds 150 --log-has @OK --log-lacks @BAD -- -uitextdump "$A\s_ko.json" @PP @TABS
& $PY "<스크래치>\c4bcheck.py" $R "$A\s_ko.json" --zero settings/Voice settings/Jarvis --where-has "settings/Voice=소리 나올 장치" "settings/Voice=캐릭터 목소리는 서버에서 켜요(관리 패널 '목소리·듣기')." "settings/Voice=말로 대화하려면 서버에서 음성 인식을 켜고(관리 패널 '목소리·듣기') 트레이 메뉴 '마이크'를 켜세요." "settings/Voice=이름 부르면 대답" "settings/Voice=이름을 부를 때만 대답하기" "settings/Voice=서버 연결 필요" "settings/Voice=등록 지우기 — 모든 목소리에 반응" "settings/Voice=보통" "settings/Jarvis=자비스 모드" "settings/Jarvis=말로 컴퓨터 일을 시켜요." "settings/Jarvis=자비스 모드 켜기" "settings/Jarvis=켜고 끄면 바로 저장돼요. 트레이·우클릭 메뉴에서도 켜고 끌 수 있어요." "settings/Jarvis=되돌리기 어려운 일은 한 번 더 묻기" "settings/Jarvis=예약·메모 목록" --absent "말 시작·끝 감지 파일" "말 시작·끝 감지 파일: 있음" "마지막 판정 —" "0.45 · 보통" "고급" "캐릭터 말투" "한 번에 할 수 있는 일 수" "출력 장치" "호출 활성화" "VAD 안내" "모드"
& $PY "<스크래치>\c4brun.py" $B $A s_en --shots --expect 7 --seconds 150 --log-has @OK --log-lacks @BAD -- -uilang en -uitextdump "$A\s_en.json" @PP @TABS
& $PY "<스크래치>\c4bcheck.py" $R "$A\s_en.json" --zero settings/Voice settings/Jarvis --where-has "settings/Voice=Output device" "settings/Voice=Turn on the character's voice on the server (control panel 'Voice & listening')." "settings/Voice=To talk by voice, turn on speech recognition on the server (control panel 'Voice & listening') and turn on 'Microphone' in the tray menu." "settings/Voice=Answer only when called by name" "settings/Voice=Delete enrollment - respond to all voices" "settings/Voice=Normal" "settings/Jarvis=Jarvis Mode" "settings/Jarvis=Tell it to do things on your computer." "settings/Jarvis=Turn on Jarvis Mode" --absent "Voice detection file" "Voice detection file: present" "Last result -" "0.45 · Normal" "Advanced"
```

Expected: **[계산 — 계획 확인 때 재지 못함]** 모든 실행의 `투명 창 검사` 줄이 `통과`(오름 +0.25 미만)이고, 두 실행 모두 `shown 7개`·`Exception 줄 0개`·종료 코드 0(로그에 말 시작·끝 감지 파일 카드 설치 '파일 있음'·화자 카드 배선·기동 자가 점검 "일치" 두 줄과 자비스 탭 견본을 복제하는 다섯 기능의 설치 줄(`$FIVE` — Task 4가 자비스 탭을 고친 뒤에도 견본이 그 자리에 있다, Task 0b)이 있고, 표지 없는 줄·표에 없는 코드 줄·안내 줄 생략·카드 결손·견본 경고가 없다), c4bcheck 둘 모두 종료 코드 0 — **`settings/Voice`·`settings/Jarvis`의 금지어 0건**(스펙 §11의 4 — 이 단계의 끝 기준; '전'은 Task 0 Step 25의 수 — 한국어 소리·마이크 1·자비스 3, 영어 1·4), 새 이름·안내 두 줄·해요체 상태 줄·[지우기] 줄·엄격도 낱말 "보통"·자비스 첫 설명과 켜기 안내가 있고, 숨는 것(파일이 있으니 말 시작·끝 감지 파일 카드 통째, 마지막 판정 줄과 "고급" 소제목, 엄격도 숫자, 자비스 고급 구역 — 캐릭터 말투·한도 등)과 옛 이름은 없다. 금지어가 남으면 그 글(c4bcheck가 자리·규칙·글을 보인다)을 고친 커밋을 그 Task 꼴로 더한다.

- [ ] **Step 6: 실빌드 — 두 탭 고급 보기(한국어·영어)**

```powershell
& $PY "<스크래치>\c4brun.py" $B $A a_ko --shots --expect 7 --seconds 150 --log-has @OK --log-lacks @BAD -- -uiview advanced -uitextdump "$A\a_ko.json" @PP @TABS
& $PY "<스크래치>\c4bcheck.py" $R "$A\a_ko.json" --where-has "settings/Voice=고급" "settings/Voice=마지막 판정 —" "settings/Voice=0.45 · 보통" "settings/Voice=말 시작·끝 감지 파일" "settings/Voice=말 시작·끝 감지 파일: 있음" "settings/Jarvis=고급" "settings/Jarvis=전원·네트워크 토글 (잠금·절전·Wi-Fi 끄기 등)" "settings/Jarvis=실행 기록을 개발자 도구에 남기기" "settings/Jarvis='다시 묻지 않기'로 허용한 것" "settings/Jarvis=아직 없어요" "settings/Jarvis=한 번에 할 수 있는 일 수" "settings/Jarvis=일 하나의 시간 한도" "settings/Jarvis=서버의 대화 길이 한도는 기본값이면 충분해요. 모자라면 관리 패널 '대화 모델' 탭의 고급 설정 '성능·메모리'가 알려 줘요." "settings/Jarvis=캐릭터 말투" "settings/Jarvis=컴퓨터 일 할 때도 캐릭터 말투(LoRA) 쓰기" "settings/Jarvis=보통은 켜 두세요. 컴퓨터 일을 배우지 않은 옛 말투 파일을 쓸 때만 끄세요."
& $PY "<스크래치>\c4brun.py" $B $A a_en --shots --expect 7 --seconds 150 --log-has @OK --log-lacks @BAD -- -uiview advanced -uilang en -uitextdump "$A\a_en.json" @PP @TABS
& $PY "<스크래치>\c4bcheck.py" $R "$A\a_en.json" --where-has "settings/Voice=Advanced" "settings/Voice=Last result -" "settings/Voice=0.45 · Normal" "settings/Voice=Voice detection file: present" "settings/Jarvis=Keep execution records in Developer tools" "settings/Jarvis=Tasks per request" "settings/Jarvis=Time limit per task" "settings/Jarvis=Use the character style (LoRA) for computer tasks too"
```

Expected: **[계산 — 계획 확인 때 재지 못함]** 모든 실행의 `투명 창 검사` 줄이 `통과`(오름 +0.25 미만)이고, 두 실행 모두 `shown 7개`·`Exception 줄 0개`·종료 코드 0, c4bcheck 둘 모두 종료 코드 0 — 내 목소리 카드 맨 아래 "고급" 소제목과 마지막 판정 줄, 엄격도 숫자, 말 시작·끝 감지 파일 카드(머리 + '있음' 한 줄 — 받기 줄은 없다), 자비스 묻기 세부의 "고급" 소제목과 들여 쓴 칸, 고급 구역의 새 이름·대화 길이 안내·캐릭터 말투 구역이 있다. 고급 보기의 금지어(기술 이름 — '캐릭터 말투(LoRA)'는 용어 사전이 허용한 꼴이라 걸리지 않는다, 도구 허용 칸의 'PowerShell' 등)는 검사 대상이 아니다(스펙 §5-1) — 수만 보고에 적는다.

- [ ] **Step 7: 실빌드 — 말 시작·끝 감지 파일이 없는 화면(`-vadmissing`, 기본 보기 한국어·영어)**

파일을 지우지 않고 검사 인자로 없는 화면을 본다(작업 환경 — 지우면 시작 화면이 인터넷에서 내려받는다). 받기 줄의 [받기]는 누르지 않는다.

```powershell
$VT = @("-settingstab", "Voice,Voiceb", "-settingstabdelay", "10", "-settingstabstep", "2.5")
& $PY "<스크래치>\c4brun.py" $B $A v_ko --shots --expect 3 --seconds 150 --log-has "[SettingsView] 말 시작·끝 감지 파일 카드 설치 — 파일 없음(-vadmissing — 없는 화면)" --log-lacks @BAD -- -vadmissing -uitextdump "$A\v_ko.json" @PP @VT
& $PY "<스크래치>\c4bcheck.py" $R "$A\v_ko.json" --zero settings/Voice --where-has "settings/Voice=말 시작·끝 감지 파일" "settings/Voice=말 시작·끝 감지 파일이 없어요 — 음성 인식에 필요해요." "settings/Voice=사용 조건에 동의해요" "settings/Voice=받기" --absent "말 시작·끝 감지 파일: 있음" "VAD 안내" "다운로드" "모델의 사용 조항에 동의합니다."
& $PY "<스크래치>\c4brun.py" $B $A v_en --shots --expect 3 --seconds 150 --log-has "[SettingsView] 말 시작·끝 감지 파일 카드 설치 — 파일 없음(-vadmissing — 없는 화면)" --log-lacks @BAD -- -vadmissing -uilang en -uitextdump "$A\v_en.json" @PP @VT
& $PY "<스크래치>\c4bcheck.py" $R "$A\v_en.json" --zero settings/Voice --where-has "settings/Voice=Voice detection file" "settings/Voice=The voice detection file is missing - speech recognition needs it." "settings/Voice=I agree to the terms of use" "settings/Voice=Download" --absent "Voice detection file: present"
```

Expected: **[계산 — 계획 확인 때 재지 못함]** 모든 실행의 `투명 창 검사` 줄이 `통과`(오름 +0.25 미만)이고, 두 실행 모두 `shown 3개`(시작 화면 + 소리·마이크 탭 위·아래)·`Exception 줄 0개`·종료 코드 0, c4bcheck 둘 모두 종료 코드 0 — 기본 보기인데도 카드가 보이고(머리 '말 시작·끝 감지 파일') 받기 줄의 안내·사용 조건 동의(링크 태그는 걷힌 글 — 주소 안의 'onnx'가 보이는 글에 없어 금지어 0)·[받기]가 있으며 '있음' 줄은 없다. **`settings/Voice` 금지어 0건** — 받기 줄이 보이는 화면까지 끝 기준을 지킨다.

- [ ] **Step 8: 정리**

스크래치 빌드만 끈다(경로로 골라 사용자 앱을 끄지 않게):

```powershell
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c4bbuild*" } | Stop-Process
Get-NetTCPConnection -LocalPort 47545, 47990, 47991, 47992, 47993 -State Listen -ErrorAction SilentlyContinue
```

Expected: 마지막 줄이 비어 있다. 빌드 폴더의 `settings.json`·로그는 Task 6 끝에 지운다.

---

### Task 6: '전'·'후' 캡처 보기, 금지어 수(보고용), 정리, 사용자 실측 점검표

> 계획 확인 때 이 Task는 '전' 세트(Task 0 Step 25 — 잰 값)만 있고 '후' 세트(Task 5)는 없다 — 아래 '후' 모습은 계산한 기대다(Task 5 머리의 안내와 같다).

스펙 §10-5·§11: 화면이 바뀌는 단계마다 '후' 세트를 찍는다 — 이 단계는 설정 창 소리·마이크 탭(위·가운데·아래)·자비스 탭(위·가운데·아래) × 기본·고급 × 한국어·영어, 말 시작·끝 감지 파일이 없는 화면. 캡처는 창 사각형만(Task 5의 `--shots`) — 화면에 사용자의 다른 창이 비칠 수 있고 스피커·마이크 드롭다운에 이 PC의 장치 이름이 찍히므로 캡처·글 쏟기 파일은 스크래치에만 두고 커밋하지 않으며 보고에도 옮기지 않는다. 확인용 `settings.json`은 표시 모니터를 바꾸지 않는다(주 모니터 — 사각형이 화면 좌표와 맞는다).

**Files:** (코드 변경 없음 — 결과는 보고만)

- [ ] **Step 1: '전'·'후' 나란히 보기**

`<스크래치>\c4bout\before\`(Task 0)와 `<스크래치>\c4bout\after\`(Task 5)의 같은 자리 그림(`simple_ko_02_settingstab_Voice.png` ↔ `s_ko_02_settingstab_Voice.png` 꼴 — 번호는 `shown` 차례)을 열어 본다:
- 소리·마이크 탭 위(`…_02_settingstab_Voice`): 스피커 카드 — '소리 나올 장치'·볼륨·소리 테스트·회색 안내 "캐릭터 목소리는 서버에서 켜요(관리 패널 '목소리·듣기')."(전에는 세 줄짜리 합니다체 설명); 마이크 카드 — 마이크 장치 아래 회색 안내 줄(두 줄로 감겨도 잘리지 않는다 — 영어 "To talk by voice, …"는 세 줄일 수 있다); 이름 부르면 대답 카드 — 머리·'이름을 부를 때만 대답하기'·그 아래 안내 줄.
- 가운데·아래(`…_03_…Voicem`·`…_04_…Voiceb`): 내 목소리만 듣기 — 상태 줄 "서버 연결 필요"(서버가 꺼져 있다 — '▸ 자세히' 줄은 없다), 등록 줄, [지우기]가 빨강인 '등록 지우기 — 모든 목소리에 반응' 줄, 엄격도 "보통"(고급 `a_…`은 "0.45 · 보통"), 보정 줄, 안내; 고급에서는 카드 맨 아래 "고급" 소제목과 "마지막 판정 —". 기본 보기에는 그 아래 카드가 없다(전에는 머리만 남은 빈 카드 'VAD 안내'가 있었다); 고급은 '말 시작·끝 감지 파일' 머리와 "말 시작·끝 감지 파일: 있음" 한 줄.
- 파일 없는 화면(`v_ko_02_…Voice`·`v_ko_03_…Voiceb`, 영어 `v_en_…`): 기본 보기인데도 '말 시작·끝 감지 파일' 카드에 안내 "말 시작·끝 감지 파일이 없어요 — 음성 인식에 필요해요."·동의 칸 '사용 조건에 동의해요'(파란 밑줄 — 링크)·[받기]가 겹치지 않고 들어간다(옛 프리팹의 줄 높이 — 안내가 한 줄이 되어 아래가 비어 보이면 보고만 한다; 받기 프리팹 배치는 이 단계가 바꾸지 않는다).
- 자비스 탭(`…_05_settingstab_Jarvis`·`…_06_…Jarvism`·`…_07_…Jarvisb`): 기본은 '자비스 모드' 머리 아래 회색 첫 설명 "말로 컴퓨터 일을 시켜요."·'자비스 모드 켜기'·"켜고 끄면 바로 저장돼요. …", '이런 말을 할 수 있어요', '한 번 더 묻기 (안전 등급)' 마스터 한 줄, '예약·메모 목록' — 그 아래는 없다(전에는 마스터 아래 '├' 여섯 칸·도구 허용 열여섯이 중간에 있었다). 고급은 마스터 아래 "고급" 소제목 밑 여섯 칸이 들여 쓰였고('├/└' 기호 없음), 아래로 도구 허용 → 기록 → 사용자 별칭 → 한도(새 이름 둘 + 대화 길이 안내) → 파일 색인(두 칸 들여쓰기) → '캐릭터 말투' 순. 영어 고급의 긴 칸("Use the character style (LoRA) for computer tasks too", "Keep execution records in Developer tools")이 토글과 겹치지 않는다.

이상하면(겹침·잘림·빈 네모 글자·빈 줄 자리) 무엇이 어디서 그런지 보고에 적는다 — 고칠 것이면 그 Task 꼴의 커밋으로 고치고 Task 5를 다시 돈다.

- [ ] **Step 2: 금지어 수 — '전'과 견주기(보고용)**

Task 0·5의 글 쏟기 파일로(새 셸이어도 돌게 변수를 다시 정한다):

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"; $R = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
foreach ($n in "simple_ko", "simple_en", "adv_ko") { & $PY "<스크래치>\c4bcheck.py" $R "<스크래치>\c4bout\before\$n.json" }
foreach ($n in "s_ko", "s_en", "a_ko", "a_en", "v_ko", "v_en") { & $PY "<스크래치>\c4bcheck.py" $R "<스크래치>\c4bout\after\$n.json" }
```

Expected: 모두 종료 코드 0(표지 없는 줄 0). 보고에 아래 꼴의 표를 적는다(자리별 수는 c4bcheck의 `자리별:` 줄):

| 모음 | 전(C4a 끝) | 후(C4b) | 비고 |
|---|---|---|---|
| 소리·마이크 탭 기본(`settings/Voice`) 한국어·영어 | 1 · 1(Task 0 Step 25) | 0 · 0 | 빈 카드 머리 'VAD 안내' |
| 자비스 탭 기본(`settings/Jarvis`) 한국어·영어 | 3 · 4(Task 0 Step 25) | 0 · 0 | 켜기 안내의 'LLM'·'컨텍스트'(둘)·영어 'admin panel' |
| 파일 없는 화면(`settings/Voice`, `-vadmissing`) 한국어·영어 | — | 0 · 0 | 새로 볼 수 있게 된 화면 |
| 두 탭 고급 한국어 | … | … | 기술 이름 — 검사 대상 아님 |
| 정적 게이트 | 171 + 예외 3 | 124 + 예외 5 | 기준치 −47, 예외 +2(동의 줄의 링크 주소) |

- [ ] **Step 3: 정리**

스크래치 빌드가 남았으면 끄고(Task 5 Step 8과 같다), 빌드 폴더의 확인용 설정·사본 제품의 레지스트리·LocalLow를 지운다:

```powershell
Get-Process OpenMascotAI -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*c4bbuild*" } | Stop-Process
Remove-Item "<스크래치>\c4bbuild\settings.json" -ErrorAction SilentlyContinue
Remove-Item "HKCU:\Software\MelissaIndustry\OpenMascotAI C4b Check" -Recurse -ErrorAction SilentlyContinue
Remove-Item "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI C4b Check" -Recurse -ErrorAction SilentlyContinue
Test-Path "<스크래치>\c4bbuild\settings.json", "HKCU:\Software\MelissaIndustry\OpenMascotAI C4b Check", "$env:USERPROFILE\AppData\LocalLow\MelissaIndustry\OpenMascotAI C4b Check"
```

Expected: `False`·`False`·`False`(경로 끝이 `OpenMascotAI C4b Check`인 것만 지운다 — 사용자 앱의 `…\OpenMascotAI`는 건드리지 않는다). 정션 `%TEMP%\omac5`·`%TEMP%\omac5b`는 다음 단계가 쓸 수 있으니 그대로 둔다(지울 때는 `cmd /c rmdir "%TEMP%\omac5"` — 정션만 지워지고 스크래치 사본은 남는다). 캡처·글 쏟기 파일은 커밋하지 않는다. `git status --short`에 이 계획의 커밋 말고 바뀐 것이 없다(`?? result.json`(있다면)·이 계획 문서 말고).

- [ ] **Step 4: 사용자 실측 점검표(보고에 그대로 싣는다)**

이 단계는 C4a 검토 후속(Task 0 — 캐릭터 카드·[관리 패널 열기]·시작 화면)과 설정 창 소리·마이크·자비스 탭, 상태등 풍선의 두 줄이 바뀐다. 무인 확인(Task 0 끝·Task 5)이 보지 못하는 손 조작·서버가 켜진 상태를 사용자가 실제 앱(빌드)에서 본다:

1. 캐릭터를 하나도 불러오지 못했을 때(Task 0a — 예: 기본 캐릭터 폴더 `Characters\Lucia`의 `.moc3` 파일 이름을 잠시 바꾸고 앱을 켠다): 부팅 알림 "캐릭터를 불러오지 못했어요. 설정 창 '캐릭터' 탭에서 [처음 상태로 되돌리기]를 눌러 주세요." → 캐릭터 탭 카드에 빨간 [삭제] 대신 [처음 상태로 되돌리기]가 보인다 → 누르면 확인 줄 "기본 캐릭터를 처음 받은 상태로 되돌릴까요? 바꾼 표정·모션 설정과 감정 이미지가 사라져요." → [확인]이면 기본 캐릭터가 되살아나 화면에 나온다(바꿔 둔 파일 이름은 되돌리기가 새 폴더로 바꾸므로 따로 되돌리지 않아도 된다).
2. [관리 패널 열기](Task 0b — 서버 연결 탭 상태 카드·캐릭터 탭 맨 위 안내 줄, 서버 PC에서): 누르고 곧바로 설정 창을 닫거나 다른 탭으로 옮겨도 관리 패널이 브라우저에 열린다(전에는 탭을 닫으면 그 찾기가 멈췄다). 열리는 동안 다시 눌러도 두 번 열리지 않고, 다 열린 뒤에는 다시 누를 수 있다. 관리 패널이 꺼져 있으면 버튼 아래 꺼져 있음 줄.
3. 시작 화면(Task 0c — 서버가 꺼져 있을 때의 원인 화면): [관리 패널 열기]를 누르고 곧바로 [다시 시도] → 시작 화면이 연결 시도로 넘어가고, 뒤늦게 끝난 열기가 원인 화면을 다시 띄우거나 글을 바꾸지 않는다.
4. 캐릭터 가져오기 실패 글(Task 0a): 이미 가져온 캐릭터를 다시 가져오면 알림 본문이 "이미 가져온 캐릭터예요. 캐릭터 고르기 목록에서 골라 주세요."이고 '▸ 자세히'가 없다; 캐릭터 폴더(`Characters`)를 품은 폴더를 고르면 "캐릭터 폴더를 품은 폴더에서는 가져올 수 없어요. …"; 캐릭터를 불러오는 중에 가져오면 "다른 캐릭터를 불러오는 중이에요. 끝난 뒤 다시 해 주세요."
5. 소리·마이크 탭 스피커 카드: '소리 나올 장치'에서 다른 장치를 고르면 바로 그 장치로 들리고([소리 테스트]의 [재생]), [확인]으로 저장된다(전과 같다). 회색 안내가 "캐릭터 목소리는 서버에서 켜요(관리 패널 '목소리·듣기')."
6. 마이크 카드 아래 안내 "말로 대화하려면 서버에서 음성 인식을 켜고(관리 패널 '목소리·듣기') 트레이 메뉴 '마이크'를 켜세요." — 관리 패널 '목소리·듣기' 탭에 그 이름이 있다.
7. 내 목소리만 듣기(서버가 켜진 채): 서버에 내 목소리 인식 모델이 없으면 상태 줄 "서버에 '내 목소리 인식 모델'이 없어요. 관리 패널 '다운로드' 탭에서 받아 주세요."(관리 패널 다운로드 탭에 같은 이름의 항목이 있다), 있고 등록하지 않았으면 "등록 안 됨 — 모든 목소리에 반응해요". [등록] → "등록하는 중이에요… 서버에 녹음을 보내고 있어요" → "등록했어요 — 엄격도를 '보통'에 맞췄어요"(고급 보기면 끝에 "(엄격도 0.45)" — 이 글은 남고 등록 버튼이 "등록 완료"로 잠긴다) → 탭을 다시 열면 "등록됨 — 등록한 목소리에만 반응해요". [보정]도 같은 꼴("보정하는 중이에요…" → "보정했어요 — …"). 녹음 중 마이크를 뽑으면 "마이크 연결이 끊겼어요 — 다시 연결한 뒤 다시 해 주세요". 서버가 실패 코드를 주면 상태 줄 바로 아래 "▶ 자세히"가 생기고 펼치면 "code: …" + [복사](코드가 없는 실패에는 없다).
8. [지우기](빨강 글자 — 등록돼 있을 때만 누를 수 있다) → 등록이 지워지고 상태 줄이 "등록 안 됨 — 모든 목소리에 반응해요"(지우기 전 확인은 확인 창 단계 C6).
9. 엄격도 슬라이더: 기본 보기 값 칸이 "보통"(낮음·보통·높음), '고급 설정 보기'를 켜면 창을 닫지 않아도 바로 "0.45 · 보통"으로 바뀌고 카드 맨 아래 "고급" 소제목과 "마지막 판정 —"이 나타난다. 등록한 뒤 말을 걸면 "마지막 판정 0.71 · 통과"(다른 사람 목소리면 "· 무시됨"). 고급을 끄면 소제목·판정 줄이 함께 숨는다.
10. 말 시작·끝 감지 파일 카드: 파일이 있는 PC에서는 기본 보기에 카드가 없고, 고급 보기에 머리와 "말 시작·끝 감지 파일: 있음" 한 줄만. (파일이 없는 PC에서만 — 기본 보기에도 카드가 보이고 안내·'사용 조건에 동의해요'(누르면 브라우저로 사용 조건 페이지)·[받기]; 동의 뒤 [받기] → [받기 취소]와 진행 → "다 받았어요" → 곧 카드가 기본 보기에서 사라진다. 받는 중 인터넷을 끊으면 "받기가 멈췄어요 — 인터넷 연결을 확인해 주세요"(또는 "인터넷 연결을 확인해 주세요") + [다시 받기].)
11. 상태등 풍선: 마이크를 켰는데 말 감지 파일이 없으면 "음성 입력: 말 감지 파일 없음", 내 목소리 확인이 서버에서 실패하면 "음성 입력: 내 목소리 확인 오류".
12. 자비스 탭 기본 보기: 위에서부터 '자비스 모드'(첫 설명 "말로 컴퓨터 일을 시켜요."·'자비스 모드 켜기'·"켜고 끄면 바로 저장돼요. …"), '이런 말을 할 수 있어요', '한 번 더 묻기 (안전 등급)' 마스터 한 줄, '예약·메모 목록'까지만 보인다. 켜기 줄을 켜고 끄면 [취소]로 창을 닫아도 그대로이고 트레이 메뉴 '자비스 모드' 체크와 같이 움직인다(전과 같다). 서버가 다른 PC면 켤 때 동의를 묻는다(전과 같다 — 동의를 확인할 수 없으면 "확인할 수 없어 켜지 않았어요").
13. 자비스 탭 고급 보기: 마스터 아래 "고급" 소제목 밑 여섯 칸이 들여 쓰였고 마스터를 끄면 회색이 된다, '위 설정과 따로 켜고 끄기'·'확인 방식'은 그대로. 그 아래 도구 허용 → 기록('실행 기록을 개발자 도구에 남기기'를 켜고 자비스에게 일을 시키면 그 줄이 개발자 도구 탭의 기록에 남는다; "'다시 묻지 않기'로 허용한 것"이 없으면 "아직 없어요") → 사용자 별칭([파일 편집] → 메모장) → 한도('한 번에 할 수 있는 일 수'·'일 하나의 시간 한도' + 대화 길이 안내 — 관리 패널 '대화 모델' 탭 고급 설정에 '성능·메모리'가 있다) → 파일 색인(범위·감시 두 칸 들여쓰기) → '캐릭터 말투'('컴퓨터 일 할 때도 캐릭터 말투(LoRA) 쓰기' — 켜짐이 기본, 끄고 [확인]하면 저장되고 자비스 동작은 전과 같다).
14. 영어(설정 → 언어 English): 두 탭의 칸 이름·안내가 잘리지 않는다(특히 마이크 안내 줄, 내 목소리 안내 — "… read Korean sentences aloud."가 끝까지, 자비스의 긴 칸과 대화 길이 안내).
15. 알고 있는 과도기(다음 단계): [지우기]·'다시 묻지 않기'로 허용한 것 [모두 지우기] 앞의 확인(C6), 자비스 켜기 줄 옆 '바로 저장' 표시(C5 — 지금은 안내 글), 자비스 확인 패널의 "이 동작만 기억합니다"(확인 창 단계 C6), 자비스 도구 결과의 옛 이름(C7), 상태등 풍선의 조용한 모드·단축키 줄(C7·C4c), 시작 화면의 'VAD 모델 내려받는 중'(C9), 받기 진행 칸의 '취소됨'·'중단됨'과 받기 프리팹 배치(설명서·마무리 단계), 서버 연결·일반·잠금 탭(C4c), 업데이트·도움말·정보·개발자 도구 탭(C4d).

---

## 이 계획에서 정한 것(스펙이 정하지 않은 부분)

- **Task 나눔(0 + 6개)**: 준비·C4a 검토 후속(커밋 셋 — 0a·0b·0c)·'전' 세트(0) → 순수 문구·값 글·보임 규칙(1) → 글자 표·분류와 씬·프리팹 베이크 한 번(2) → 소리·마이크 탭 런타임(3) → 자비스 탭 런타임(4) → 전체 확인과 실빌드 '후' 세트(5) → 캡처 보기·금지어 표·정리·점검표(6). 문구를 순수 표에 먼저 두고(Task 1) 런타임이 나중에 부르게 해(Task 3) 문구는 EditMode가 보고, 씬·프리팹은 한 번만 굽는다(Task 2). C4a와 같은 꼴 — 스펙 §10-5의 '지금 → 바뀐 뒤'를 나란히 보려고 Task 0 끝에 시작 상태를 빌드해 '전' 세트를 남긴다(금지어 수의 출발점도 실측이 된다).
- **C4a 검토 후속을 Task 0에(조정자 지시)**: C4b Task 4가 자비스 탭을 고치므로, 다섯 기능이 따로 적은 자비스 탭 견본 경로(중요 2)를 C4b보다 먼저 한 곳으로 모으고 씬 테스트로 지킨다. 나머지 검토 항목(중요 1·작은 것·잔손질)도 같은 Task에 넣어 C4a 후속만 따로 커밋·확인할 수 있게 했다 — 0a(캐릭터 카드·실패 글)·0b(견본·공용 도우미·[관리 패널 열기]·C3 I1 지킴)·0c(시작 화면·안내 키·기다림)가 각자 커밋이고, Task 0 끝(Step 21~26)이 EditMode 전체·빌드·실빌드로 그 셋을 함께 본 다음 C4b '전' 세트를 같은 빌드로 찍는다.
- **캐릭터가 없으면 되돌리기(중요 1)**: 규칙 하나 `CharacterUiModel.IsRestoreCase(hasCurrent, currentIsDefault) => !hasCurrent || currentIsDefault` — 부팅 알림이 누르라는 버튼과 카드의 버튼이 같은 규칙에서 나온다. 되돌리기는 앱에 든 원본으로 기본 캐릭터 폴더를 다시 만든 뒤(`RestoreDefault`) 기본 캐릭터를 불러온다(`Switch(DefaultId)` — 캐릭터가 없을 때도 기본 캐릭터일 때도 같은 길). C4a 테스트 `…BootAlertNamesTheNewButton`은 알림 글이 `DeleteButtonLabel(IsRestoreCase(false, false))`를 품는지 본다 — 알림과 카드가 어긋나면 실패한다(전에는 알림 글만 보아 갇힌 상태를 고정했다).
- **되돌리기 확인 글(조정자가 대신 정한 글 — 스펙 §5-2 표의 글을 바꾼다)**: "기본 캐릭터를 처음 받은 상태로 되돌릴까요? 바꾼 표정·모션 설정과 감정 이미지가 사라져요." — 되돌리기가 기본 캐릭터 폴더를 통째로 다시 만들어 그 안의 감정 이미지까지 사라진다(전 글은 표정·모션만 말했다). 스펙 문서의 표 글은 이 계획이 고치지 않는다 — 스펙 개정은 조정자가 한다(보고에 적는다).
- **가져오기 실패 본문을 이유별로(작은 4)**: 견줄 이유 글에 이름을 붙이고(`CharacterLibrary.AlreadyInLibraryMessage`·`LibraryParentMessage`·`CopyFailedMessage(detail)`·`IsCopyFailedMessage`, `CharacterHost.BusyMessage`) 모델이 같은 속성과 견준다 — 글을 두 곳에 적지 않고, 둘 다 번역을 지난 글이라 영어 화면에서도 맞는다. 할 일이 본문에 있는 이유(이미 가져옴·캐릭터 폴더를 품은 폴더·불러오는 중 — C4a의 파일 종류 이유와 같은 규칙)는 '▸ 자세히'에 다시 쓰지 않고, 옮기기 실패는 본문이 디스크 공간·쓰기 권한을 말하고 예외 원문을 '▸ 자세히'에 둔다. 나머지(파일 내용)는 전처럼 "캐릭터 파일을 읽지 못했어요." + 원문. 그림 품질·되돌리기·지우기 전 바꾸기 실패 본문에도 할 일을 붙였다.
- **'▸ 자세히' 이유 글 해요체**: 앱이 만든 말(`CharacterHost`의 거절 이유·`CharacterLibrary`의 되돌리기·지우기 이유)은 해요체, 끝의 원문(예외 글·경로)은 그대로(스펙 §5-1 — C4a가 가져오기 이유를 해요체로 고친 것과 같은 규칙; 원문만 '▸ 자세히'에 두는 길도 있었지만 이유 글 없이 예외 글만 남으면 무엇을 하다 실패했는지가 사라진다).
- **지난 실패 줄 비우기(잔손질)**: 설정 창을 열 때(`BeginSettingsSession`) 카드의 지난 실패(`_lastError`)를 비운다 — 실패는 그때 알림으로 보였고, 다음에 창을 열 때 옛 실패 줄이 남지 않게.
- **견본 자리 한 곳(중요 2)**: 자리 상수는 순수 `Settings/RowTemplateSource`(EditMode 테스트 어셈블리는 Assembly-CSharp를 참조하지 않으므로 순수 쪽 — 장면 테스트가 같은 상수로 씬을 읽는다), 찾기·복제·라벨 늘리기·버튼 글은 Assembly-CSharp의 `GUI/SettingsUi/RuntimeRows`(다섯 기능이 그것만 부르고 옛 `ServerStatusExtras.CloneRow`·`SetButtonLabel`은 지운다). 장면 테스트 `RowTemplateSceneTests`는 씬 YAML을 읽어(Unity 씬을 열지 않는다 — 빠르고 베이커와 무관) 두 견본이 그 경로에 정확히 하나씩, 자식(Label·ResetButton / Label·SwitchTrack)과 함께 있는지 본다. C4b Task 4 뒤에도 Task 5가 실빌드 로그에서 다섯 기능의 설치 줄(`$FIVE`)과 견본 경고가 없음(`$FIVEBAD`)을 본다.
- **숨긴 값 알림 줄 늘리기(작은 1)**: 다른 넷처럼 `RuntimeRows.CloneRow`가 라벨을 줄 높이로 늘린다(두 줄로 감긴다 — 전에는 이 줄만 빠져 첫 줄 끝에서 "…"). 끼우는 자리는 복제한 뒤 `SetSiblingIndex`로(전과 같은 자리).
- **[관리 패널 열기]를 GameManager에서(작은 5)**: 찾기·열기 코루틴을 페이지 오브젝트가 아니라 늘 살아 있는 `GameManager`에서 돌린다(`RuntimeRows.OpenPanel`) — 누른 뒤 탭이나 설정 창을 닫아도 열기가 끝까지 가고 `ControlPanelFinder.Opening`을 끝나는 길에서 놓는다(전에는 페이지가 꺼지면 코루틴이 멈춰 클릭이 사라지고 표시가 시간 임대 7초까지 남았다). 결과 줄(꺼져 있음)은 버튼 줄이 아직 살아 있을 때만 쓴다. 시작 화면의 열기는 원래 화면 내내 사는 시작 화면 컨트롤러에서 돈다(그대로).
- **C3 I1 지킴 테스트(작은 6)**: `ControlPanelFinder`는 Assembly-CSharp(코루틴·HTTP)라 EditMode가 부를 수 없다 — 다른 관리 패널 계약처럼 원문 읽기 pytest(`scripts/ui/test_client_panel_open_gate.py`): 열기를 시작하는 곳은 `RuntimeRows`·`IntroFlowController` 둘이고 둘 다 `Opening`만 보고 막는다(`Busy`는 배경 찾기 곁에만), `Open`의 모든 끝(다섯)에서 `Opening`을 놓는다, 배경 찾기는 `done` 앞에서 `Busy`를 놓는다. 돌연변이 셋(막기를 `Busy`로·끝 하나에서 놓기 빼기·`Busy` 놓기를 뒤로)을 하나씩 넣어 각각 실패하는 것을 보았다.
- **시작 화면 일련번호(작은 2)**: 원인 화면을 떠나는 두 곳이 `LeaveCauseScreen()`(`_screen = null` + `_screenSerial++`)을 부른다 — 떠난 뒤 늦게 끝난 [관리 패널 열기]의 결과가 다음 원인 화면(같은 원인이면 같은 객체)을 바꾸지 않는다. 주석도 그 규칙대로 고쳤다.
- **영어 'them'(작은 7)**: 캐릭터 탭 다른 PC 안내를 한 번역 키로("이름·성격·목소리는 서버에서 정해요. 서버 PC({0})의 관리 패널에서 바꿀 수 있어요.") — 서버 연결 탭의 같은 둘째 문장(`RemotePanelHint` — "…change it…")과 따로 번역해 영어가 앞 문장의 셋을 "them"으로 받는다. 그 영어 두 문장은 견본 라벨 폭에서 세 줄이라 둘째 줄 끝에서 말줄임이 되어 서버 PC 주소가 가렸다(이 계획의 무거운 확인 캡처 — C4a부터 있던 것) — 다른 PC일 때는 [관리 패널 열기]가 숨으니 라벨이 줄 너비를 다 쓴다(`CharacterServerHint.FitLabel` — 폭은 견본 라벨에서 읽고, 이 컴퓨터면 그 폭 그대로; 줄 높이를 세 줄로 늘리는 길보다 줄 모양이 그대로다). 공용 도우미로 올리지 않았다 — 버튼을 숨기는 줄은 이것 하나다.
- **잔손질**: 넘겨받기 기다림(`UiRuntimeBootstrap.Handoff`)이 돌 때마다 새 `WaitForSecondsRealtime`을 만들지 않고 하나를 다시 쓴다(Unity의 이 대기는 끝날 때 스스로 처음으로 돌아간다).
- **소리·마이크 문구 표 `Settings/SoundMicText`(새 순수 파일)**: 내 목소리 카드 문구가 `VoiceTabController` 세 조각에 흩어져 있었다 — 순수 표 하나로 모아 EditMode가 본다(C4a `CharacterUiModel`과 같은 길). 관리 패널 화면 이름은 인자로 받는다 — `OpenMascotAI.Settings` 어셈블리는 `OpenMascotAI.Intro`(C3의 `PanelScreens`)를 참조하지 않고(참조를 더하면 어셈블리 경계가 바뀐다), 부르는 쪽(Assembly-CSharp)이 `PanelScreens.VoiceListening`·`SpeakerModel`·`Downloads`를 넘긴다. 결과·실패는 본문과 '▸ 자세히' 원문을 함께 돌려주는 구조체 `SpeakerFlowNotice`.
- **상태 줄**: 옛 갈래 순서 그대로(연결 없음 → 모델 없음 → 바뀜 → 등록됨 → 등록 안 됨 — 모델이 없으면 등록 흔적이 있어도 받을 곳부터 말한다). 모델 없음은 할 일까지 "서버에 '내 목소리 인식 모델'이 없어요. 관리 패널 '다운로드' 탭에서 받아 주세요."(옛 '라이브러리 탭'·'서버 관리 화면'·'화자 모델'), 바뀜은 "다시 등록해 주세요 — 서버의 '내 목소리 인식 모델'이 바뀌었어요."(할 일을 앞에).
- **흐름 결과·실패(스펙 §5-1)**: 무슨 일인지 + 할 일. 서버 실패 코드 `bad_format`은 "녹음이 제대로 되지 않았어요. 위 '마이크' 카드에서 장치를 확인해 주세요."(옛 '사운드 탭' — 같은 탭 위 카드), `speaker_error`는 상태 줄의 모델 없음과 같은 말, 그 밖은 "등록하지 못했어요. 잠시 뒤 다시 해 주세요."; 코드는 "code: …"로 상태 줄 바로 아래 C2의 `DetailToggle`('▸ 자세히' — 화면 글 검사 밖, 코드가 없으면 줄째 숨는다). 응답 없음은 "서버가 답하지 않았어요. 서버 연결을 확인해 주세요.". 같은 문장을 다시 받는 한도를 넘으면 "{n}번 문장이 계속 잘 들리지 않았어요 — 조용한 곳에서 다시 등록해 주세요".
- **엄격도 숫자 = 고급(스펙 §3-4)**: 슬라이더 값 칸은 기본 보기 낱말("보통"), 고급 보기 "0.45 · 보통" — '고급 설정 보기'가 바뀌면 바로 다시 그린다(`SettingsViewFilter.ViewChanged`). 등록·보정 결과 글의 숫자 꼬리도 그때의 보기를 따른다(이미 띄운 결과 글은 보기를 바꿔도 다시 쓰지 않는다 — 다음 결과부터).
- **마지막 판정 줄과 "고급" 소제목**: 스펙 §4-3(기본 카드 안 고급 줄은 맨 아래 "고급" 소제목 밑)을 코드로 만든 카드에도 — C2 계획이 C4로 미룬 '소리·마이크 코드 줄의 "고급" 소제목'. 판정 줄을 안내 아래(카드 맨 아래)로 내리고, 씬 카드의 소제목을 만드는 함수를 그대로 쓰는 `SettingsViewFilter.InsertCodeAdvancedHeader`로 그 앞에 끼운다(같은 이름 `ViewRow_Advanced`·같은 모양). 소제목에는 판정 줄과 같은 코드 Id 표지를 달아 함께 숨는다 — 판정 줄은 상황으로 숨지 않으므로 씬 소제목의 '뒤 줄이 모두 숨으면 숨기기' 목록에는 넣지 않는다. 판정 글은 "마지막 판정 0.71 · 통과"/"· 무시됨"(옛 '최근 판정: 유사도 …' — '유사도'는 고급 결과 글에만).
- **[등록 지우기]**: 줄 이름 '등록 지우기 — 모든 목소리에 반응', 버튼 [지우기](옛 [삭제]) 글자를 위험색(캐릭터 카드 [삭제]와 같은 `UiTheme.Danger`). [지우기]는 번역 문맥 '내 목소리 등록'으로 따로 키를 둔다(같은 글 '지우기'가 다른 화면에서 다른 대상을 지운다 — 영어는 둘 다 "Delete"여도 나중에 갈라질 수 있게). 지우기 전 확인은 C6.
- **말 시작·끝 감지 파일 카드(스펙 §3-4·§4-5)**: 파일이 있으면 기본 보기에서 카드째 숨긴다(스펙 '파일이 없을 때만' — 지금은 머리만 남은 빈 카드 'VAD 안내'가 늘 보였다), 고급 보기는 '있음' 한 줄(새 코드 줄 `voice.vadPresent` — 스피커 카드 행 템플릿 복제, 설정 값이 아니라 숨긴 값 알림에 들지 않는다). 보임은 모두 `SettingLevelTag.SetContext`(상황 — 카드는 단계 표지가 없어 곧바로 `SetActive`, '있음' 줄은 고급 표지와 합친다). 페이지가 보일 때마다 다시 맞춘다(옛 `SettingController.OnTabVoice`의 두 줄을 옮겼다 — 받기·시작 화면이 파일을 만든 뒤에도 맞다), '고급 설정 보기'가 바뀔 때, 받기가 성공해 끝날 때도. 실패·취소면 받기 줄과 그 글을 그대로 둔다.
- **검사 인자 `-vadmissing`(새)**: 파일이 없는 화면을 무인으로 보려고 — 빌드의 파일을 지우면 시작 화면이 인터넷에서 받으러 나가므로 지우지 않고 보이는 것만 바꾼다(파일·마이크·저장값·시작 화면은 그대로). 값 없는 스위치, 대소문자 무시, 다른 인자의 값 글자(`-uitextdump …-vadmissing.json`)는 켜기가 아니다.
- **받기 줄 글(씬·프리팹)**: 안내 "말 시작·끝 감지 파일이 없어요 — 음성 인식에 필요해요."(무엇이 없고 왜 필요한지 — 할 일은 바로 아래 동의와 [받기]), 동의 "사용 조건에 동의해요"(링크 태그·주소 그대로 — 받기 출처 페이지), 버튼 [받기]·[받기 취소]·[다시 받기](관리 패널 다운로드 탭과 같은 말 — 성공 뒤에는 [받기], 곧 카드가 숨는다). 버튼 기본 글은 씬의 인스턴스가 덮어쓰지 않아 프리팹 글자 표로 바꾸고(C3 `PrefabTexts`와 같은 길 — 베이커 코드 변경 없음), 동의 줄은 씬이 링크 글로 덮어써 씬 글자 표로 바꾸며 프리팹 기본 글도 함께 맞춘다(번역 표·게이트에 옛 합니다체가 남지 않게).
- **동의 줄의 정적 게이트 예외(사용자 대신 정한 것)**: 링크 주소 안의 'onnx'가 금지어 'engine-names'에 걸린다 — 보이는 글이 아니고 출처 주소라 바꾸지 않고 근거와 함께 예외 둘(한국어·영어). 실빌드 글 쏟기는 태그를 걷은 글을 보아 금지어 0이다(Task 5 Step 7이 본다).
- **행 템플릿 자리 글 셋 비우기**: 소리·마이크(스피커·내 목소리)·자비스 탭의 행 템플릿 라벨에 옛 초기화 탭 줄의 글 "설정을 처음 상태로 되돌립니다"(합니다체)가 복제 흔적으로 남아 있었다 — 런타임이 늘 덮어써 화면에 나오지 않지만 번역 표·게이트에 남는다. C4a의 확인 줄 자리 글처럼 비운다. 일반 탭 '설정 초기화' 줄의 같은 글은 그 탭의 단계(C4c).
- **녹음·받기 글 해요체**: 상태 줄·진행 칸에 그대로 뜨는 글이라 할 일까지("… 잠시 뒤 다시 해 주세요", "… 장치 연결과 Windows 마이크 권한을 확인해 주세요", 말 감지 파일이 없으면 "… 아래 카드에서 받아 주세요"). 받기 실패는 진행 칸 한 줄 폭 안에서(원문은 지금처럼 로그). 받기 진행 칸의 '취소됨'·'중단됨'은 해요체·금지어 위반이 아니라 그대로 둔다.
- **상태등 풍선 두 줄**: '음성 감지 모델 없음' → '말 감지 파일 없음'(용어 사전 '말 시작·끝 감지' — 풍선 줄은 짧게), '화자 확인 오류' → '내 목소리 확인 오류'.
- **자비스 구역 순서(스펙 §3-3)**: 기본 구역 위·고급 구역 아래 — 도구 허용(고급)을 예약·메모 목록 뒤로 옮겼다. 고급 구역에는 "고급" 소제목을 두지 않는다 — 구역 머리가 곧 카드 머리 구실이라 고급 카드가 그 자리에 나타나는 것과 같다(스펙 §4-3·§14-2). 구역 Id는 그대로라 단계 표는 바꾸지 않는다.
- **묻기 세부(스펙 §3-3·§14-24)**: 마스터 줄 바로 아래 "고급" 소제목(이 탭의 소구역 제목 `SubHeader` — 씬 카드에 끼우는 소제목과 같은 모양) 밑에 둔다. '├/└' 기호 대신 라벨 왼쪽 여백 +24px(`ToggleRow`의 새 인자 `indent` — 새 오브젝트 없이, 파일 색인의 두 칸도). 마스터에 딸린 여섯 칸의 잠금(회색)은 그대로.
- **자비스 켜기 안내**: 줄 옆 '바로 저장' 표시는 C5 몫이라 지금은 글로 "켜고 끄면 바로 저장돼요."(설정 창의 [확인] 규칙과 다르다는 것을 알린다). 옛 '(대화 + Windows 작업 제어)' 꼬리는 첫 설명 "말로 컴퓨터 일을 시켜요."가 대신한다.
- **대화 길이 안내**: 고급 '한도' 구역 맨 아래(스펙 표 — 고급). 관리 패널 화면 이름 '대화 모델'·'성능·메모리'는 C3 `PanelScreens`(번역 문맥 '관리 패널 화면' — 게이트 ④가 관리 패널 번역과 대조).
- **캐릭터 말투(사용자 결정 존중)**: LoRA·도구 호출 설정은 사용자가 정한 것이라 값 `jarvis.useLora`·기본값(켬)·동작을 바꾸지 않고 머리·칸 이름·안내만(스펙 표 그대로). 옛 안내의 실측 숫자(Gemma4·Qwen3.8)는 뺐다 — 스펙의 새 안내가 할 일만 말한다.
- **기록·한도 이름**: '실행 기록을 개발자 도구에 남기기'(실제로 개발자 도구 탭의 기록에 쓴다 — 옛 '로그창'), "'다시 묻지 않기'로 허용한 것"·빈 목록 "아직 없어요", '한 번에 할 수 있는 일 수'·'일 하나의 시간 한도'(값 단위 '회'·'초'는 그대로).
- **영어(채움)**: 용어 사전·관리 패널의 말에 맞춘다 — Output device·Answer only when called by name·Voice detection file·Download·I agree to the terms of use·Delete enrollment·Strictness·Last result·Jarvis Mode·Tell it to do things on your computer.·Keep execution records in Developer tools·Tasks per request·Time limit per task·Character style·Use the character style (LoRA) for computer tasks too. 영어 글의 줄표는 " - "(앱 글꼴에 긴 줄표가 없는 자리가 있어 C3부터 같은 규칙).
- **`TryGetComponent`(C4a가 넘긴 것)**: 소리·마이크·자비스 탭 컨트롤러의 `PageVisibilityRelay`와 예약·메모 목록 줄의 `LayoutElement`, 새 `VadCardView` 설치. 개발자 도구 탭·`SaveController`의 같은 꼴은 그 탭의 단계(C4d·C5).
- **새 `.meta` GUID 6개**(Task 0b 셋·Task 1 둘·Task 3 하나)는 시작 상태와 실제 작업 트리의 `.meta`(라이브러리 폴더 빼고) GUID 1870개와 겹치지 않는 것을 골랐다(스크래치 `tools/guid_check.py`).

## 이 단계가 하지 않는 것(다음 단계·후속)

- **C4c**: 서버 연결·일반·잠금 탭 — 행 이름·빈칸 안내('서버 IP'·'접속 토큰' 등), [MyIP], 상태 줄 첫 글, 서버 재부팅 카드('서버 재부팅'·"…진행 중인 대화가 끊깁니다."), 일반 탭 '설정 초기화' 줄의 합니다체("설정을 처음 상태로 되돌립니다" 등), 상태등 풍선의 단축키 안내(기타 탭).
- **C4d**: 업데이트·도움말·정보·개발자 도구 탭(개발자 도구 탭의 `?? AddComponent` 포함).
- **C5(저장 방식)**: 자비스 켜기 줄 옆 '바로 저장' 표시(지금은 안내 글), [서버 설정 적용]과 하단 줄.
- **C6(확인 창)**: [지우기]·"'다시 묻지 않기'로 허용한 것" [모두 지우기] 앞의 확인, 자비스 확인 패널 문구("이 동작만 기억합니다" — 합니다체, 기준치에 남는다).
- **C7**: 자비스 도구 결과의 옛 이름(`JarvisHost.Tools` — "꺼짐(조용한 모드)"·"로그 창을 열었어요"), 상태등 풍선의 조용한 모드 줄, 도움말 요약본.
- **C9**: 시작 화면의 'VAD 모델 내려받는 중'(IntroScene — 금지어, 기준치에 남는다), 금지어 0건 전체 게이트·번역 정리, '후' 캡처 검토. 받기 진행 칸('취소됨'·'중단됨'·'남은시간 : ' 자리 글)과 받기 프리팹 배치 다듬기.
- 내 목소리 등록·보정·지우기와 받기의 실제 동작은 바꾸지 않는다(문구·자리만) — 서버가 켜진 상태의 화면은 사용자 실측 점검표(Task 6 Step 4)로 본다.
- 말풍선 대사(공통 §10)와 관리 패널(덩어리 1)은 고치지 않는다. 금지된 재제안(PC 음성 웨이크워드, 유휴 30fps, 감정 카드 그림자, 트레이·위성 배치 되돌리기, 네이버·카카오·공식 검색 API, 이미지 정체 파악의 비전·유료 검색)은 이 단계와 상관이 없다.

## 계획 검증 기록(2026-10-22 — 가벼운 검증, 무거운 확인은 Task 5 Step 2까지; Task 5 Step 3~ ·Task 6은 구현 때 처음)

- **시작 상태**: C4a 구현 커밋 HEAD `0da7d8a5`의 `git archive`(스크래치 `c4bplan/start/` — 파일 3545개). 번역 표 `report` `OK`·`missing client` `[]`(988개), 정적 게이트 `위반 174건 · 기준치 171건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`, 파이썬 `274 passed, 3 skipped`, 관리 패널 정적 테스트 `209 passed`. 계획을 마칠 때도 실제 저장소의 HEAD는 `0da7d8a5`(작업 트리 깨끗)였다 — 아래 재생이 그 커밋 위의 재생이다.
- **재생**(`replay.py`, 위 시작 상태에 Task 0부터 차례로): 편집 147곳·새 파일 13개(`.meta` 6 포함)·채움 6번·씬 베이크 흉내 1번 — 모든 '바꾸기 전'이 그 시점에 줄 단위로도 글 조각으로도 정확히 한 번 나왔고(앞뒤 빈 줄로 시작·끝나는 블록 없음) 역슬래시-u가 든 블록은 없다. 베이크 흉내(`tools/bake_sim_c4b.py`)는 표의 옛 글 → 새 글만 바꾸고 표의 글이 C# 상수와 글자까지 같은지(`--check-spec`)도 본다 — 실제 베이크(아래)와 번역 표·게이트 수가 같았다. Task 끝마다 `report` `OK`·정적 게이트 통과, 번역 표 Task 0a +21 −16 → 993개 → 0b `+0 −0` → 0c +1 −0 → 994개 → Task 1 +29 −2 → 1021개 → +8 −6 → 1023개 → +19 −43 → 999개 → +25 −23 → 1001개(관리 패널 표는 늘 `+0 −0 → 1702개`), 채움 21·1·29·8·19·25개, 정적 게이트 기준치 171 + 예외 3 → 171(Task 0·1) → 162(+ 예외 5) → 142 → 124(고쳐진 47건이 각 Task의 Expected 목록과 같다 — Task 2의 첫 실행은 `위반 167건 · 기준치 171건 · 예외 3건 · 새 위반 2 · 고쳐짐 9`). Task 0 끝: 런타임 코드에서 견본 경로가 `RowTemplateSource.cs`의 한 줄뿐(시작 상태에서는 같은 찾기가 다섯 파일 16줄), 고친 파일에 `?? AddComponent` 없음. Task 3·4 끝: 고친 파일에 옛 글·`?? AddComponent` 없음(시작 상태에서는 같은 정규식이 Task 3 파일에서 옛 글 19줄, Task 4 파일에서 18줄과 `?? AddComponent` 넷을 찾는다 — 찾기가 헛돌지 않는다). 파이썬까지 돈 재생: Task 0b의 빨강 `1 failed, 2 passed`(실패 글이 Expected 그대로), 그 뒤 끝까지 `277 passed, 3 skipped · 관리 패널 209 passed`.
- **C3 I1 지킴 테스트의 돌연변이**(`tools/mutate_open_gate.py` — 스크래치 트리에서만, 끝에 되돌림): 열기 버튼을 `Busy`로도 막기·`Open`의 끝 하나에서 놓기 빼기·찾기의 `Busy` 놓기를 `done` 뒤로 — 셋을 하나씩 넣으면 각각 그 테스트 하나만 실패하고, 되돌리면 3 passed.
- **끝 상태 대조**(컴파일 대신이 아니다): 재생 끝 상태가 무대 원본(새 파일·고친 파일 54개)과 파일 단위로 같다(`tools/final_cmp.py` — 다른 것은 `scripts/ui/client_copy_gate.json`의 기준치뿐: 무대에는 예외 둘만 넣고 기준치는 계획의 `--prune`이 줄인다). 이 계획이 만들거나 고치거나 부르는 형식 49개의 '형식.멤버' 참조가 모두 선언을 찾는다(`tools/xref.py`). 계획의 C# 블록·새 파일의 괄호 짝이 맞다(`tools/cs_balance.py`).
- **테스트 수**(파일에서 센 것 — `tools/nunit_count.py`, 아래 무거운 확인의 실행 수와 같다): Task 0 — `CharacterUiModelTests` 31 → 36, `RowTemplateSceneTests` 2(새)(합계 +7; `CharacterLibraryTests` 17·`CharacterHostTests` 9 그대로); Task 1 — `SoundMicTextTests` 6(새), `SpeakerThresholdModelTests` 13 → 14, `SettingsViewRulesTests` 13 → 17, `UiDebugArgsTests` 13 → 14(합계 +12); Task 2 — `SettingsLayoutSpecTests` 25 → 28, `SettingLevelsTests` 30 → 31(합계 +4); 모두 +23. EditMode 전체에는 서드파티 `OrtUnityEnvTest.GetOrtLibPathExists` 실패 하나가 늘 있다 — 시작 커밋 그대로의 사본(기준선)에서도 실패하므로 이 계획의 회귀가 아니고, Expected는 `total`을 기준선 `B`에 더한 수로, `failed=1`을 그 하나로 적는다.
- **씬·프리팹 글 대조**(`tools/scene_texts.py`): 시작 씬의 소리·마이크 페이지에서 표의 옛 글 8곳·머리 2가 그 자리에 있고, 베이크 뒤 새 글로 바뀐다(옛 머리 '호출 명령어 설정'은 씬의 옛 제목 잔재 `CallTitle`의 덮어쓰기 값에 남는다 — 화면에 나오지 않는다). 받기 프리팹은 씬에서만 쓰이고 씬의 인스턴스가 버튼 글을 덮어쓰지 않는다.
- **금지어 '전' 수(실빌드로 잰 것 — Task 0 Step 25)**: 기본 보기 한국어 `settings/Voice` 1('VAD 안내')·`settings/Jarvis` 3(켜기 안내 두 문장의 'LLM' 하나·'컨텍스트' 둘), 영어 1·4('LLM'·'context' 둘·'admin panel'); 고급 한국어 1·6('LoRA' 셋 더). 끝 상태의 남은 기준치 124건 가운데 두 탭의 기본 보기에 보이는 글은 없다(정적 게이트로 본 것 — 실빌드로는 Task 5가 처음 본다).
- **무거운 확인(2026-10-22 — 스크래치 사본; 실제 저장소는 Step 3의 첫 복사와 추적 밖 파일 목록 때 읽기만 했다)**: 계획을 그 Step 바로 앞까지 적용한 트리(스크래치 `vreplay.py --stop-line` — 시작은 `git archive 0da7d8a5`에 실제 클라이언트의 추적 밖 `Assets`·`Packages`·`ProjectSettings` 파일 1048개를 얹은 것; 계획의 파이썬 명령도 그 트리에서 돈다; Task 2 뒤는 실제로 구운 씬·프리팹)를 '실제 저장소' 자리에 두고 계획의 `c4bunity.ps1` 명령을 그대로 돌렸다(Unity 6000.3.5f2 배치, 한 번에 하나, `0xFF`·낮은 우선순위 — 아래 사고 뒤 계획은 `0xF`).
  - Task 0: 기준선 `B` = 3517(passed 3514 · failed 1 `OrtUnityEnvTest` · skipped 2; `Saving results to` 사본 경로 `…\OpenMascotAI C4b Check\TestResults.xml`); 0a 빨강 `CS0117`(Expected의 이름 그대로) → 초록 62/62; 0b 빨강 `CS0103 'RowTemplateSource'`·pytest `1 failed, 2 passed` → 초록 57/57·`277 passed, 3 skipped`·찾기 한 줄; 0c 128/128(안내 줄 폭 고침을 넣은 뒤 다시); Task 0 끝 EditMode 3524(`B+7`) · failed 1(같은 하나) · `error CS` 없음, 파이썬 277/3 · 게이트 174/171/3 · 관리 패널 209; 빈 빌드 폴더에 Win64 빌드 `Succeeded` · `boot.config`에 `force-d3d11-bitblt-model=`; 실빌드 여덟 번 모두 기대한 shown 수 · Exception 0 · 종료 코드 0 · **투명 창 검사 통과**(거의 검은 비율 띄우기 전 → 메인 화면: `five_ko`·`hv_ko`·`hv_en`·`remote_en`·`simple_ko`·`simple_en`·`adv_ko` 0.000 → 0.000, `nochar_ko` 0.000 → 0.001) — `five_ko` 다섯 기능의 설치 줄·견본 경고 없음, `hv_ko`·`hv_en` 숨긴 값 알림 "고급 설정에서 바꾼 값이 5개 있어요 (도구 허용, 실행 기록 남기기, 한도, 파일 색인)"이 두 줄로 끝까지, `remote_en` "…You can change them in the control panel on the server PC (192.0.2.1)."이 두 줄 안에 주소까지, `nochar_ko` 로그 "캐릭터 없이 기동" · 카드 "처음 상태로 되돌리기" · "삭제" 없음; '전' 세트 셋 shown 7 · 표지 없는 줄 0(위 '전' 수).
  - Task 1: 빨강 컴파일 실패 — `CS0103 'SoundMicText'`·`CS1501`·`CS1739`(이름 붙은 인수 `showNumber`)·`CS0117`(`VoiceDetectionCardVisible`·`VadMissing`) — Expected 글에 `CS1739`와 `CS1501`의 실제 글을 더했다; 초록 66/66, +29 −2 → 1021개·채움 29.
  - Task 2: 빨강 `CS0117`(`CallHeader`·`VadHeader`·`VoiceVadPresent`); 베이크 전 58/61(씬·프리팹 검사 셋만 실패 — Expected 그대로); **실제 베이크**: 로그 네 줄이 계획 글과 글자까지 같다(`프리팹 글자:` 둘·`SelfCheck 통과 — … 씬 글자 43곳 … 프리팹 글자 3곳`·`OK — … Voice: OutputCard → MicCard → CallCard → SpeakerCard → VadCard …`, 탭 베이커 `OK` 11탭), `Show-BakeChanges` 두 파일(씬·받기 프리팹), 차이 씬 `12 insertions(+), 12 deletions(-)`(글 줄만)·프리팹 `2 insertions(+), 2 deletions(-)`, 다시 구우면 `SelfCheck 통과` 줄만 나오고 `Test-FileSame` 둘 다 `True`·바뀐 파일 없음(멱등); 베이크 뒤 61/61; 실제로 구운 씬으로 번역 표 +8 −6 → 1023개·채움 8, 게이트 `위반 167건 · 기준치 171건 · 예외 3건 · 새 위반 2 · 고쳐짐 9` → 예외 둘 → `위반 167건 · 기준치 171건 · 예외 5건 · 새 위반 0 · 고쳐짐 9` → `--prune` 162 — 베이크 흉내와 같다.
  - Task 3: 컴파일 확인 73/73, +19 −43 → 999개·채움 19, 게이트 147/142/5, 옛 글·`?? AddComponent` 없음. Task 4: 59/59, +25 −23 → 1001개·채움 25, 게이트 129/124/5, 옛 글 없음.
  - Task 5: Step 1 EditMode 전체 `total=3540 passed=3537 failed=1 skipped=2`(실패는 `OrtUnityEnvTest` 하나, `error CS` 없음 — 두 번째 사고 직전에 써진 결과 파일이 그대로 남았다); Step 2의 수는 재생 끝 상태에서 잰 것과 같은 명령(`277 passed, 3 skipped · 관리 패널 209 passed`·`[]`·`OK`·129/124/5). **Step 3(끝 상태 빌드)부터 — 빌드·실빌드 여섯 번(두 탭 기본 보기 금지어 0, 다섯 기능, 투명 창 검사)·Task 6 캡처 검토 — 는 재지 못했다**(빌드 15초째에 PC가 멈춤, 조정자 지시로 다시 돌리지 않음 — Task 5 머리의 안내와 `[계산 — 계획 확인 때 재지 못함]` 표시).
- **무거운 확인이 찾아 계획을 고친 것**: ① `remote_en` 그림에서 영어 다른 PC 안내가 견본 라벨 폭으로 세 줄이라 둘째 줄 끝 "…on the serve…"에서 말줄임 — 서버 PC 주소가 가렸다(C4a부터) → Task 0c `CharacterServerHint.FitLabel`(버튼이 숨으면 라벨이 줄 너비) — 다시 돌려 두 줄 안에 주소까지 보이는 것을 보았다. ② Task 1 빨강의 Expected 글(`CS1501` 실제 글·`CS1739`). ③ Task 2 Step 6의 씬 차이 수(12/12 — 잰 값). ④ 금지어 '전' 어림 → 실측 수. ⑤ 아래 두 사고 → CPU 제한 `0xF`(논리 프로세서 4개 — 모든 Unity 실행·자식 프로세스까지), PID로 기다리기, Unity와 pytest·브라우저를 겹치지 않기, PC가 멈춘 뒤 규칙(사본 통째 지우기·빌드 폴더 비우기 → Task 0 Step 1~3 → 멈춘 Step을 처음부터), 빌드 Step의 `boot.config` 확인, `c4brun.py`의 투명 창 검사(띄우기 전·메인 화면 뒤 주 모니터의 거의 검은 비율, +0.25 이상이면 실패 — 가짜 그림으로 '검게 덮임'이 +0.783으로 실패하는 것도 보았다; 화면 그림은 저장하지 않는다).
- **사고(2026-10-22)**: ① 09:23 — Task 0 Step 22 빌드를 `0xFFF`(12개)로 돌리다 약 1분 만에(Burst 컴파일 중) PC가 버그체크 0x1E·WHEA 치명 오류로 꺼졌다. 다시 빌드는 성공했지만 빌드 폴더의 `boot.config`(멈추기 26초 전에 쓴 파일)가 크기 182바이트만 남고 내용이 0이었고 증분 빌드가 다시 쓰지 않아, 확인용 빌드가 플립 모델 스왑체인으로 떠 주 모니터 전체를 검게 덮었다(사용자가 실행 중에 보았다; 창 사각형 캡처·앱의 자가 점검으로는 보이지 않았다 — 조정자가 단계별 빌드로 가려 원인을 확인). 빌드 폴더를 비우고 다시 빌드한 뒤 Task 0 실빌드를 투명 창 검사와 함께 다시 돌렸다. ② 10:52 — Task 5 Step 3 빌드를 `0xFF`(8개)로 돌리다 약 15초 만에 다시 꺼졌다(사본의 `Library\Bee` 상태 파일·`Temp`·로그가 0으로 남았다). 이 PC는 그 밖에 부팅 직후 유휴 때도 한 번 멈췄다.
- **정리**: 스크래치 사본(`c4bunity`)은 통째로 지우고 빌드 폴더(`c4bbuild`)는 비웠다(둘 다 두 번째 사고로 망가졌거나 낡았다), 사본 제품의 LocalLow 폴더(`…\LocalLow\MelissaIndustry\OpenMascotAI C4b Check`)와 레지스트리 키(`HKCU\Software\MelissaIndustry\OpenMascotAI C4b Check`)를 지웠고 정션 `omac5`·`omac5b`는 링크만 지웠다(구현자는 Task 0 Step 1~3이 다시 만든다). 사용자 앱의 키·폴더와 다른 단계의 빌드 폴더는 그대로다.
- **다시 돌려 보는 도구**(검토용, 저장소 밖): 스크래치 `c4bplan/` — `start/`(`git archive` 0da7d8a5)·`stage/tN/`(Task별 고친 파일 원본 — Task 0은 `t0a`~`t0c`)·`new/`·`fills/`·`rules/`·`tmpl/`(계획 조각)·`tasks.json`·`guids.txt`·`numbers.json`·`build.py`(→ `plan.md`)·`replay.py`(→ `trial/`·`snap/tN/`)·`vreplay.py`·`vbase/`·`realbake/`(실제로 구운 씬·프리팹)·`vhelp.ps1`·`heavy_build.ps1`·`tools/mk_heavy_runs.py`(계획의 실빌드 Step 코드 블록을 그대로 모아 돌리는 스크립트)·`tools/quick.py`·`tools/bake_sim_c4b.py`·`tools/scene_texts.py`·`tools/final_cmp.py`·`tools/xref.py`·`tools/guid_check.py`·`tools/cs_balance.py`·`tools/nunit_count.py`·`tools/mutate_open_gate.py`·`tools/zero_pages.py`·`tools/cs_errors.py`·`tools/synth_black_ratio.py`·`tools/plan/`(계획 글의 도우미 `c4bunity.ps1`·`c4brun.py`·`c4bcheck.py`).
