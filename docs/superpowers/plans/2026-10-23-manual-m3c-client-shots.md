# 덩어리 3 M3C 그림 계획 — 캐릭터 앱 C10(C9 검토 후속·촬영용 검사 인자 셋·촬영 도구)과 캐릭터 앱 그림(한·영)·README 히어로 PNG

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 부모 스펙 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §8의 3 가운데 **캐릭터 앱 그림**(M3C). 글은 'M3C 글 계획'(따로)이 고치고, 이 계획은 그림과 그 그림을 찍는 데 드는 코드를 맡는다 — ① **캐릭터 앱 C10**(코드, 가벼운 일): C9 코드 검토의 후속 여섯(조정자 결정 2026-10-23 — Task 0), 설명서 그림을 아무것도 누르지 않고 찍는 검사 인자 셋 `-logsample <파일>`(대화 기록 창을 예시 대화로)·`-lockpreview`(잠그지 않고 잠금 화면만)·`-jarvisconfirmpreview`(자비스 확인 창 하나를 도구 없이 — Task 1), 촬영 도구 `scripts/docs/shoot_client.py`(Task 2). ② **무거운 확인 한 번**(Task 3 — Unity EditMode·Win64 빌드·실빌드 시험; C9 후속과 검사 인자를 한 번에). ③ **촬영과 그림 넣기**(Task 4~6): 무인 촬영 19장×한·영(다시 찍기 17 + 새 그림 `settings-advanced.png`·`mapping-advanced.png`), 사용자가 직접 찍는 `tray-menu.png`·`chat.png`(한·영), README 히어로 PNG, 옛 그림 둘(`guide-window.png`·`log-context-menu.png`) 지우기, 새 그림 줄 둘, 촬영 목록 상태. `desktop.png`·`capture-gallery.png`는 그대로 둔다.

**차례(조정자 2026-10-23):** 이 계획 **Task 0~2**(코드 — 가볍다) → **Task 3**(무거운 확인 — 조정자 승인 뒤, M3P 촬영 뒤) → **'M3C 글 계획' Task 1~8**(글 — 이 계획의 C10 글과 촬영 도구에 기댄다) → 이 계획 **Task 4**(촬영 — 무겁다, 조정자 승인 뒤) → **Task 5**(그림 넣기) → **Task 6**(마무리). Task 3·4 말고는 가벼운 일이다.

**Architecture:** C9 검토 후속은 문구와 주석이다 — 영어만 바꾸는 것은 번역 표(`en.json`, 번역 도구의 `fill`), 한국어 원문이 바뀌는 것은 코드 상수와 순수 문구 함수(`Settings/SoundMicText.Canceled(버튼 이름)`·`Settings/SpeakerCardButtons.FlowLabel`·`Layout/LogDeletePrompt.OneMessage`·`Jarvis/JarvisDispatcher`의 확인 글)이고 EditMode 테스트가 지킨다. 검사 인자 셋은 C5~C9의 `-confirmpreview`·`-contextmenu`와 같은 꼴이다 — 인자 읽기는 순수(`Settings/UiDebugArgs`), 예시 대화 파일의 앞뒤 맞추기(`Server/Protocol/LogSampleRules`)와 자비스 확인 요청(`Jarvis/JarvisConfirmPreview`)도 순수(EditMode), 화면은 런타임 조각(`GUI/Log/LogController.Sample` — 서버에 묻지 않고 그리는 예시 모드와 그동안 서버로 가는 길 막기, `GUI/Lock/LockController.Preview`, `JarvisHost.ShowConfirmPreview`), 설치는 `GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs`(지연 뒤 열고 "[DebugArgs] -<인자> shown rect=x0,y0,x1,y1" 한 줄). 셋 다 저장하지 않고, 서버에 보내지 않고, 아무것도 누르지 않는다. 촬영 도구는 C9의 스크래치 도우미(`c9run.py`)를 저장소 도구로 옮긴 것이다 — 확인용 빌드만 띄우고(제품 이름 `OpenMascotAI … Check`), 로그의 사각형만 잘라 저장하고, 글 쏟기로 개인정보 모양을 찾으면 그 실행의 그림을 지운다. 순수 부분은 pytest가 캐릭터 앱 코드·설명서 그림 폴더와 대조한다.

**Tech Stack:** Unity 6(6000.3.5f2)·C#·NUnit EditMode(스크래치 사본 — Task 3), Python 3.13(conda `ProjectLucia` — pytest, Pillow `ImageGrab`), Windows PowerShell 5.1, 크롬 헤드리스(히어로 PNG — `docs/brand/generate.py hero`).

**작업 환경:**
- 저장소 루트(`OpenMascotAI`)에서 명령을 친다. 브랜치 `feature/user-centered-ui`. 계획을 쓴 HEAD는 **`44d96407`**(C9 여덟 커밋 `caadcc33`..`320af7ff`와 관리 패널 이름 고침 뒤)이고 **모든 '바꾸기 전'은 `44d96407`의 글이다**(Task 5의 블록만 'M3C 글 계획'을 적용한 글 — 그 Task에 적었다). 그 뒤 M3P(관리 패널 그림 — 다른 계획)의 커밋이 들어와 있을 수 있다 — M3P는 이 계획의 코드 파일을 고치지 않는다(`scripts/docs`에서는 `shoot_server.py`·그 테스트를 고치고, 이 계획은 새 파일 둘만 더한다; `docs/manual/SHOTLIST.md`는 Task 5 — 'M3P와 같은 파일'). 실행 전에 각 블록의 '바꾸기 전'을 실제 글에서 한 번 더 확인하고, 맞지 않으면 짐작해 고치지 말고 멈추고 보고한다.
- 표기: "편집 `경로` — «…»:" = Edit 도구로 '바꾸기 전'을 '바꾼 뒤'로(블록은 그 시점에 파일 안에서 줄 단위로도 글 조각으로도 정확히 한 번 나온다 — 같은 파일의 편집은 적힌 차례대로, 뒤 편집의 '바꾸기 전'은 앞 편집이 끝난 글 기준). "새 파일 `경로`:" = Write 도구로 그 내용 그대로 만들고 **끝에 줄바꿈 하나를 붙인다**(`.meta`는 붙이지 않는다 — 저장소의 `.meta` 꼴, 두 줄). 블록은 ```` 네 개 펜스로 감쌌다(펜스 줄은 블록에 들지 않는다). "커밋 메시지 `이름`" = 저장소 밖 `<스크래치>`(이 세션의 스크래치패드 폴더)에 그 이름으로 Write한 뒤 `git commit -F`로 넘긴다.
- 파일은 Edit·Write 도구로 고친다. **셸 heredoc으로 글을 쓰지 않는다.** 이 환경의 Write/Edit는 역슬래시-u 이스케이프(역슬래시 뒤 `u`와 16진 넷)를 풀어 저장한 사고가 있었다 — 이 계획에는 역슬래시 뒤에 `u`·`U`가 오는 꼴이 하나도 없다(그래서 명령의 저장소 경로는 `/`로 쓴다).
- 줄끝: 저장소는 LF(`.gitattributes` `* text=auto eol=lf` — `.ps1`·`.bat`·`.cmd`만 CRLF), 이 계획의 블록도 LF다. 번역 표 `en.json`은 손으로 고치지 않는다 — 번역 도구(`scripts/i18n/i18n_scan.py`의 `sync`·`fill`)만 쓴다(도구가 LF로 쓴다). 문구 게이트의 기준치 `scripts/ui/client_copy_gate.json`은 이 계획에서 바뀌지 않는다(`--prune`할 것이 없다 — 기준치가 이미 비었다).
- 파이썬은 `$PY` = conda 환경 `ProjectLucia`의 `python.exe`(앞 계획들과 같다 — 셸의 `python`은 시스템 파이썬이라 pytest가 없다). PowerShell에서 `$env:PYTHONIOENCODING = "utf-8"`를 한 번 해 둔다(이 PC의 cp949 콘솔에서 번역 도구·게이트가 '−'를 찍다 멈추지 않게). pytest에는 늘 `-p no:cacheprovider`. 관리 패널·서버 테스트는 `OpenMascotAI_Server` 폴더에서 돈다.
- **가벼운 일과 무거운 일**: Task 0·1·2·5·6과 준비는 가볍다(코드·글 편집, 짧은 파이썬·pytest). **Task 3(Unity·빌드·실빌드)과 Task 4(실빌드 촬영·크롬 헤드리스)는 무겁다 — 조정자가 승인한 뒤에만, 한 번에 하나씩** 한다. Unity는 실제 프로젝트가 아니라 스크래치 사본에서 돌리고 CPU를 묶는다(논리 프로세서 넷·낮은 우선순위 — 이 PC는 무거운 부하에서 멈춘 이력이 있다). PC가 멈췄으면 그 Step을 처음부터 다시 하고, 확인용 빌드의 `boot.config`부터 본다(Task 3 Step 5).
- **사용자의 것은 건드리지 않는다**: 실제 관리 패널(포트 3990~4009)과 사용자 서버(3545)에 붙지 않는다(확인용 실행은 서버 47546·관리 패널 찾기 47994~47997 — 아무도 듣지 않는 스크래치 포트, M3P 문서 촬영 포트 3973과도 다르다). `OpenMascotAI_Server/data/`, 사용자 앱 설정(LocalLow·레지스트리 `HKCU\Software\MelissaIndustry\OpenMascotAI`·`Builds`)을 읽거나 쓰지 않는다 — 확인용 빌드는 제품 이름이 달라 LocalLow 폴더와 PlayerPrefs 레지스트리 키가 따로다. 사용자의 캐릭터 앱이 켜져 있으면 끄지 말고 멈춰서 꺼 달라고 보고한다(촬영 도구도 그때 찍지 않는다).
- **개인정보**: 이 계획·커밋·그림에 실제 주소·이 PC의 사설 주소·장치·어댑터 이름·계정 이름·컴퓨터 이름·사용자 폴더 경로·스크래치 경로를 넣지 않는다(예시 주소는 `192.168.0.10`부터). 번외 프로젝트와 개인 서버 주소를 말하지 않는다. 바탕화면이 찍히는 그림은 무인으로 찍지 않는다(창 사각형만 — 시작 화면도 저장하지 않는다). 대화 기록 그림에는 실제 대화를 넣지 않는다(예시 대화 — 이름은 관리 패널 그림의 예시와 같은 루시아·하루·지수 / Lucia·Haru·Jamie, 사용자가 그림을 확인한다).
- `git add`는 각 Task에 적은 파일만. 추적하지 않는 `result.json`(있다면)과 다른 일의 파일은 건드리지 않는다. 푸시하지 않는다. 커밋 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.
- 말풍선 대사('멜리사님'·'루시아' — R7), 영어 캐릭터 이름 "Lucia", 트레이 7묶음, '새 대화 시작'에 확인을 붙이지 않는 결정은 손대지 않는다. 금지된 재제안(venv·설치 스크립트, 유휴 30fps, 도움말 원본을 깃북으로, 방화벽 자동 등록, PC 음성 웨이크워드, 네이버·카카오·공식 검색 API, 이미지 정체 파악의 비전·유료 검색, 감정 카드 그림자, 여러 기기 동시 출력 대책, 캐릭터 앱이 서버를 켜는 일)은 하지 않는다.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `Settings/SoundMicText.cs`·`Settings/SpeakerCardButtons.cs`·`GUI/SettingsUi/VoiceTabController.cs`·`.Status.cs`·`.Flow.cs` | 등록·보정을 멈춘 뒤의 상태 줄이 그 흐름을 시작한 버튼 이름 하나를 부른다(`Canceled(버튼 이름)`·`FlowLabel`·`LabelCalibrate`) — Task 0 |
| `Layout/LogDeletePrompt.cs` | 한 건 삭제 확인 글에서 '(내 말과 그 답)'을 뺀다(캐릭터가 먼저 건 말 행에 맞지 않았다) — Task 0 |
| `Jarvis/JarvisDispatcher.cs` | 자비스 종료·재시작 확인 글의 '마스코트' → '캐릭터 앱' — Task 0 |
| `Characters/Ui/MappingNames.cs` | 기본 제공 움직임 이름표 주석(영어는 동명사 한 꼴 — 영어 자체는 번역 표) — Task 0 |
| `Intro/UpdateChecker.cs`·`OpenMascotAI_Server/Core/hardware/gpu_roles.py` | 낡은 주석 둘 — Task 0 |
| `Settings/UiDebugArgs.cs` | 검사 인자 셋의 순수 읽기(`LogSamplePath`·`LockPreview`·`JarvisConfirmPreview`) — Task 1 |
| `Server/Protocol/LogSampleRules.cs`(새) | 예시 대화 파일의 앞뒤 맞추기·지금 대화의 행 차례(순수) — Task 1 |
| `Jarvis/JarvisConfirmPreview.cs`(새) | 미리보기 확인 요청 — 실제 전원 동작 `sleep` 확인과 같은 글·그룹·버튼 수(순수) — Task 1 |
| `GUI/Log/LogController.Sample.cs`(새)·`LogController.cs`·`.Live.cs`·`.Sessions.cs`·`.Deletion.cs` | 대화 기록 창 예시 모드(`ShowSample`)와 그동안 서버로 가는 길(재조회·푸시·세션 요청·새 대화·삭제) 막기, 창을 닫으면 끝 — Task 1 |
| `GUI/Lock/LockController.Preview.cs`(새) | 잠그지 않고 잠금 카드만 보였다 숨기기 — Task 1 |
| `JarvisHost/JarvisConfirmPanel.cs`·`JarvisHost/JarvisHost.Confirm.cs` | 확인 카드 접근자·미리보기 띄우기/닫기(도구 없음, 답 버림) — Task 1 |
| `GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs`·`UiRuntimeBootstrap.cs` | 검사 인자 셋 설치 — 지연 뒤 열고 사각형·글 쏟기 — Task 1 |
| `Assets/Tests/EditMode/…` | 새 `Server/LogSampleRulesTests`·`Jarvis/JarvisConfirmPreviewTests`(+`.meta`), 고친 `Settings/SoundMicTextTests`·`Settings/SpeakerCardButtonsTests`·`UiText/PureUiTextDumpTests`·`Layout/LogDeletePromptTests`·`Jarvis/ConfirmMessageTests`·`Characters/MappingNamesTests`(Task 0)·`Settings/UiDebugArgsTests`(Task 1) |
| `Assets/Resources/Localization/en.json` | 번역 도구가 고친다(Task 0 — `sync` +4 −4, `fill` 47) |
| `scripts/docs/shoot_client.py`(새)·`scripts/docs/test_shoot_client.py`(새) | 캐릭터 앱 무인 촬영 도구와 순수 부분 테스트 — Task 2(새 그림을 넣은 뒤 Task 5가 `NEW_IMAGES`를 비운다) |
| `docs/manual/{ko,en}/images/client/*.png` | 다시 찍은 17장·새 2장(Task 5), 사용자가 찍은 2장(Task 5 Step 5), 지우는 2장 |
| `docs/manual/{ko,en}/client/guide.md`·`docs/manual/SHOTLIST.md` | 새 그림 줄 둘, 촬영 목록 캐릭터 앱 절의 상태 — Task 5('M3C 글 계획'을 적용한 글 위에) |
| `docs/brand/hero.svg`·`docs/brand/hero.png` | README 히어로 — `generate.py hero`가 다시 쓴다(Task 4·5) |

(경로의 `Settings/…`·`Server/…`·`Layout/…`·`GUI/…`·`Jarvis/…`·`JarvisHost/…`·`Characters/…`·`Intro/…`는 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/…` 아래. 새 `.cs`마다 `.meta`가 함께 있다 — GUID는 계획을 쓸 때 `44d96407`의 모든 `.meta`와 겹치지 않는 것을 골랐다.)

---

### 준비: 시작 상태·기준 검사

**Files:** 저장소 변경 없음.

- [ ] **Step 1: 시작 상태**

```powershell
git status --short
git log --oneline -1
git merge-base --is-ancestor 44d96407 HEAD; $?
Test-Path OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Sample.cs, scripts/docs/shoot_client.py
git diff --stat 44d96407 HEAD -- OpenMascotAI_Client OpenMascotAI_Server/Core scripts/i18n scripts/ui
```

Expected: `git status --short`에 이 문서(아직 커밋하지 않았다면 `?? docs/superpowers/plans/<이 문서>.md`)와 `?? result.json`(있다면) 말고는 없다. `True`(기준 커밋이 HEAD에 들어 있다 — `False`면 멈추고 보고한다). `False` 둘(이 계획의 새 파일이 아직 없다 — `True`면 누가 이미 한 것이니 멈추고 보고한다). 마지막 명령은 아무것도 찍지 않는다(`44d96407` 뒤에 캐릭터 앱 코드·서버 코어·번역 도구·문구 게이트를 고친 커밋이 없다 — 찍히면 그 파일을 고치는 블록의 '바꾸기 전'을 먼저 대조한다).

- [ ] **Step 2: 기준 검사**

```powershell
$env:PYTHONIOENCODING = "utf-8"   # $PY는 작업 환경대로(conda ProjectLucia의 python.exe)
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
& $PY -m pytest scripts/docs scripts/i18n scripts/ui -p no:cacheprovider -q
```

Expected: `pending 0개 · keep 71개`·`OK`, `위반 3건 · 기준치 0건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`, `321 passed, 3 skipped`(계획을 쓸 때 `44d96407`. M3P가 먼저 들어왔으면 `scripts/docs`가 늘어난다 — M3P 끝 `28ac91cb`(Task 1의 16과 그 고침 `d7db2220`의 1)에서 `338 passed, 3 skipped`(조정자가 확인). 지금 수를 적어 두고 Task 2·5·6에서 견준다).

---

### Task 0: C9 검토 후속(캐릭터 앱 C10 — 조정자 결정 2026-10-23)

C9 코드 검토가 남긴 후속 여섯을 조정자가 정한 대로 고친다. 무거운 확인(Unity EditMode·빌드)은 Task 1의 검사 인자와 함께 Task 3에서 한 번에 한다 — 이 Task의 확인은 번역 표·문구 게이트·주석 게이트·스크립트 테스트(가벼움)다.

1. **(중요) 잠금 탭 영어 비밀번호 불일치 줄이 30px 줄을 넘친다** — `Settings/LockText.cs`의 `Mismatch`(한국어 그대로), 영어는 번역 표 한 항목만: `New passwords don't match. Type the same one in both.`(그리는 곳 `GUI/Lock/LockController.Panels.cs`의 `ShowPasswordCheckMsg`). 계획을 쓰며 검토자의 측정 도구(fontTools의 글자 폭 — TMP가 쓰는 폭, Galmuri11-Bold 18px)로 다시 쟀다: **새 영어 568.5px** — 줄 폭 약 681px(검토자 측정) 안이라 한 줄; 옛 영어 `The two new passwords don't match. Enter the same password in both.` 718.5px(두 줄로 넘쳤다), 한국어 532.5px. 실빌드에서 그 줄을 띄우려면 비밀번호 칸에 글을 넣고 눌러야 해 무인 확인은 없다(사용자 점검표).
2. **'멈췄어요'가 화면에 없는 버튼을 부른다** — `Settings/SoundMicText.cs`의 `Canceled`(부르는 곳 `GUI/SettingsUi/VoiceTabController.Flow.cs`의 `CancelFlow`): 옛 `멈췄어요. 다시 하려면 [등록]이나 [보정]을 눌러 주세요.`는 등록 중이면 잠긴 [보정]을, 보정 중이면 '등록 완료'로 잠긴 등록 버튼을 불렀다. 그 흐름을 시작한 버튼의 지금 이름 하나를 넣는다 — 한국어 `멈췄어요. 다시 하려면 [{0}] 버튼을 눌러 주세요.`, 영어 `Stopped. To try again, press [{0}].`, `{0}`은 '등록'·'재등록'·'보정'(서버 상태가 정한 등록 버튼 문구 — `SpeakerCardButtons.Derive`) — '버튼을'이라 이름 뒤 조사 문제가 없다. 이름 고르기는 순수(`SpeakerCardButtons.FlowLabel`)이고 흐름을 시작할 때(`BeginBusy` — 버튼이 '취소'로 바뀌기 전) 기억한다.
3. **한 건 삭제 확인 글이 캐릭터가 먼저 건 말 행에 맞지 않다** — `Layout/LogDeletePrompt.cs`의 `OneMessage`에서 '(내 말과 그 답)'과 영어의 같은 괄호를 뺀다(그 행에는 '내 말'이 없다). 세션 삭제와는 카드 머리('대화 한 건 삭제'·'이 대화 삭제')가 가른다.
4. **자비스 종료·재시작 확인의 '마스코트'** — `Jarvis/JarvisDispatcher.cs`의 `mascot` 확인 둘: `지금 캐릭터 앱을 종료할까요? 다시 부르려면 바탕화면에서 직접 실행해야 해요.`·`캐릭터 앱을 다시 시작할까요?`, 영어는 있던 꼴대로 `Quit the character app now? To bring it back, you'll need to launch it from the desktop.`·`Restart the character app?`.
5. **3D 기본 제공 움직임 52개의 영어 이름표가 꼴이 섞였다**("Turn away"·"Look around" 옆에 "Tapping toes") — 자동 생성 이름표가 쓰는 동명사 꼴("Breathing")로 맞춘다(바뀌는 것 42개 — 이미 그 꼴인 10개는 그대로). 한국어는 그대로다. 영어는 번역 표(Step 7의 채움)이고 `Characters/Ui/MappingNames.cs`는 주석만, EditMode가 52개 영어가 모두 -ing 낱말로 시작하고 겹치지 않는지 본다. 자동 생성 이름표와 같은 영어는 피했다('Looking around'·'Sighing'·'Nodding'·'Startled' — 2D·3D 목록은 함께 보이지 않지만 헷갈리지 않게 'Glancing around'·'Heaving a sigh'·'Giving a nod'·'Getting startled'). 2D 자동 생성 '발 구르며 화내기 (아래 3단계)'는 3D와 같은 번역 키라 함께 `Stomping angrily (lower, stage 3)`이 된다. **설명서는 이 이름들을 옮겨 쓰지 않는다** — 파일 이름에서 짐작한 이름이라 사용자 실측(점검표 26) 뒤에 바뀔 수 있다('M3C 글 계획'의 'C10에 기대는 이름').
6. **낡은 주석 둘** — `OpenMascotAI_Server/Core/hardware/gpu_roles.py`의 `ROLE_EMOTION`(캐릭터 앱은 이제 `Loc.T`로 번역하지 않고 `Layout/GpuCardFormat`이 그 값과 견줘 쉬운 이름으로 바꿔 보인다 — 관리 패널 `t()`도 그 값을 보이지 않는다), `Intro/UpdateChecker.cs`(옛 버튼 '그래도 시작' → 실패 화면의 [업데이트 없이 시작]).

그대로 두는 것(조정자): 영어 도구 허용 줄 `This app - show/hide, modes, position, character, quit`('restart' 없이), 옛 영어 탭 이름의 " tab" 떼기·가드 테스트 다지기(2단계).

**글을 붙잡는 곳**(계획을 쓰며 `44d96407`의 코드·테스트·씬·번역 표·문구 게이트·설명서를 찾아 봤다):

| 바꾸는 글 | 테스트 | 표·씬·설명서 |
|---|---|---|
| 1. 잠금 영어 | `Settings/LockTextTests`는 한국어만 본다(그대로) | `en.json` 한 항목(채움). 씬·문구 게이트 기준치에 없다. 설명서는 오류 글을 옮겨 쓰지 않는다 |
| 2. 멈춘 뒤 상태 줄 | `Settings/SoundMicTextTests.Canceled_IsASentenceWithWhatToDo`(옛 글 그대로를 본다 → 새 테스트 `Canceled_NamesTheButtonThatStartedTheFlow`)와 `Texts_HaveNoOldNamesTechWordsOrFormalEndings`의 목록, `UiText/PureUiTextDumpTests`(글 모으기 — 버튼 이름 셋으로), 새 `Settings/SpeakerCardButtonsTests.FlowLabel_IsTheButtonThatStartedTheFlow` | `en.json` 옛 키 하나 지우고 새 키 하나(`sync`·채움). 씬·기준치에 없다. 설명서는 인용하지 않는다 |
| 3. 한 건 삭제 글 | `Layout/LogDeletePromptTests.OneAndSession_SayWhatIsDeleted`(옛 글의 앞부분을 본다 → 새 앞부분과 '내 말' 없음) | `en.json`(`sync`·채움). 씬의 확인 카드는 전체 삭제 글만 굽는다(`SettingsLayoutSpec.ChatHistoryDeleteAllText`) — 한 건 글은 런타임. 설명서: 글 계획의 '대화 한 건 삭제' 행이 이 글에 맞춘다 |
| 4. 자비스 종료·재시작 | `Jarvis/ConfirmMessageTests.AppExit_QuitAndRestart_HaveDistinctWording`(낱말만 본다 — 그대로 통과, 새 글 그대로를 더 본다) | `en.json`(`sync`·채움). 설명서: 글 계획의 자비스 명령 사전 세 줄이 '캐릭터 앱'으로 맞춘다 |
| 5. 움직임 영어 | `Characters/MappingNamesTests`(한국어 이름표·폴더 1:1 — 그대로, 새 `BuiltinNames_EnglishUsesOneForm_TheIngWord`), `Characters/Live2DMotionCatalogTests`('움찔' 한국어 — 그대로) | `en.json` 42항목(채움). 설명서는 이름을 옮겨 쓰지 않는다 |
| 6. 주석 둘 | 없음(주석 게이트 `scripts/comments/verify_comment_only.py`로 코드가 그대로인지 본다) | — |

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs`, `…/Settings/SpeakerCardButtons.cs`, `…/GUI/SettingsUi/VoiceTabController.cs`, `…/GUI/SettingsUi/VoiceTabController.Status.cs`, `…/GUI/SettingsUi/VoiceTabController.Flow.cs`, `…/Layout/LogDeletePrompt.cs`, `…/Jarvis/JarvisDispatcher.cs`, `…/Characters/Ui/MappingNames.cs`, `…/Intro/UpdateChecker.cs`, `OpenMascotAI_Server/Core/hardware/gpu_roles.py`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs`, `…/Settings/SpeakerCardButtonsTests.cs`, `…/UiText/PureUiTextDumpTests.cs`, `…/Layout/LogDeletePromptTests.cs`, `…/Jarvis/ConfirmMessageTests.cs`, `…/Characters/MappingNamesTests.cs`
- Tool: `OpenMascotAI_Client/Assets/Resources/Localization/en.json`(번역 도구)

- [ ] **Step 1: 잠금 탭 영어 — 코드 변경 없음**

위 1번은 영어 한 항목뿐이라 코드·테스트를 고치지 않는다 — Step 7의 채움 파일 첫 줄이 그 항목이다.

- [ ] **Step 2: 멈춘 뒤 상태 줄 — 그 흐름을 시작한 버튼 하나**

순수 문구와 버튼 이름 규칙:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs` — «/// <summary>진행 중인 등록·보정을 멈췄다([취소]·탭 옮기기·창 닫…»:

바꾸기 전:
````csharp
        /// <summary>진행 중인 등록·보정을 멈췄다([취소]·탭 옮기기·창 닫기) — 문장으로(옛 "취소됨", C4b 검토 후속 — 캐릭터 앱 C9).</summary>
        public static string Canceled => Loc.T("멈췄어요. 다시 하려면 [등록]이나 [보정]을 눌러 주세요.");
````
바꾼 뒤:
````csharp
        /// <summary>
        /// 진행 중인 등록·보정을 멈췄다([취소]·탭 옮기기·창 닫기) — 문장으로(옛 "취소됨", C4b 검토 후속 — 캐릭터 앱 C9). 다시 누를 버튼은 그 흐름을 시작한 버튼의
        /// 지금 이름(buttonLabel — '등록'·'재등록'·'보정', SpeakerCardButtons.FlowLabel)이다 — 옛 '[등록]이나 [보정]'은 그때 화면에 없는 버튼까지 불렀다(캐릭터 앱 C10 —
        /// C9 검토 후속). '버튼을'로 이름 뒤 조사(을·를)를 피한다.
        /// </summary>
        public static string Canceled(string buttonLabel) => Loc.F("멈췄어요. 다시 하려면 [{0}] 버튼을 눌러 주세요.", buttonLabel ?? "");
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SpeakerCardButtons.cs` — «// GUI/SettingsUi/VoiceTabController(.Status…»:

바꾸기 전:
````csharp
// GUI/SettingsUi/VoiceTabController(.Status/.Flow)가 응답을 받을 때마다 Derive를 부른다.
````
바꾼 뒤:
````csharp
// GUI/SettingsUi/VoiceTabController(.Status/.Flow)가 응답을 받을 때마다 Derive를 부르고, 흐름을 시작할 때 그 버튼 이름(FlowLabel — 멈춘 뒤 상태 줄이 부른다)을 기억한다.
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SpeakerCardButtons.cs` — «public static string LabelReEnroll => Loc.T(…»:

바꾸기 전:
````csharp
        public static string LabelReEnroll => Loc.T("재등록");
````
바꾼 뒤:
````csharp
        public static string LabelReEnroll => Loc.T("재등록");
        /// <summary>보정 버튼 문구.</summary>
        public static string LabelCalibrate => Loc.T("보정");

        /// <summary>
        /// 흐름(등록·보정)을 시작한 버튼의 이름 — 멈춘 뒤 상태 줄이 다시 누를 버튼으로 부른다(SoundMicText.Canceled, 캐릭터 앱 C10 — C9 검토 후속). 보정이면 '보정',
        /// 등록이면 그때 등록 버튼에 보이던 문구(enrollLabel — Derive가 정한 '등록'·'재등록'). 문구를 아직 모르면(서버 응답 전) '등록'.
        /// </summary>
        public static string FlowLabel(bool calibrating, string enrollLabel)
            => calibrating ? LabelCalibrate : string.IsNullOrEmpty(enrollLabel) ? LabelEnroll : enrollLabel;
````

흐름을 시작할 때 이름을 기억하고(버튼이 '취소'로 바뀌기 전), 멈추면 그 이름을 넣는다. 보정 버튼의 문구도 같은 상수를 쓴다(같은 번역 키 '보정'):

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs` — «bool _calibrating;»:

바꾸기 전:
````csharp
        bool _calibrating;
````
바꾼 뒤:
````csharp
        bool _calibrating;
        // 등록 버튼에 지금 보이는 문구(SetButtonsFrom — '등록'·'재등록'·'등록 완료'), 진행 중인 흐름을 시작한 버튼의 이름(BeginBusy — 멈추면 상태 줄이 부른다, 캐릭터 앱 C10)
        string _enrollLabel, _flowLabel;
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs` — «_calibrateBtn = TemplateRowFactory.Row(_rowT…»:

바꾸기 전:
````csharp
            _calibrateBtn = TemplateRowFactory.Row(_rowTemplate, _card, Loc.T("자동 보정 — 지금 환경에서 한 문장 읽기"), Loc.T("보정"), OnCalibrateClicked);
````
바꾼 뒤:
````csharp
            _calibrateBtn = TemplateRowFactory.Row(_rowTemplate, _card, Loc.T("자동 보정 — 지금 환경에서 한 문장 읽기"), SpeakerCardButtons.LabelCalibrate, OnCalibrateClicked);
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Status.cs` — «SetButtonLabel(_enrollBtn, b.EnrollLabel);»:

바꾸기 전:
````csharp
            SetButtonLabel(_enrollBtn, b.EnrollLabel);
````
바꾼 뒤:
````csharp
            SetButtonLabel(_enrollBtn, b.EnrollLabel);
            _enrollLabel = b.EnrollLabel;   // 흐름을 시작하면 이 이름을 기억한다(BeginBusy — 멈춘 뒤 상태 줄이 부른다, 캐릭터 앱 C10)
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs` — «/// <summary>흐름 시작 공통 — 세대 증가·파형 표시·버튼 잠금, 시…»:

바꾸기 전:
````csharp
        /// <summary>흐름 시작 공통 — 세대 증가·파형 표시·버튼 잠금, 시작한 버튼만 "취소"로 남긴다.</summary>
````
바꾼 뒤:
````csharp
        /// <summary>
        /// 흐름 시작 공통 — 세대 증가·파형 표시·버튼 잠금, 시작한 버튼만 "취소"로 남긴다. 그 버튼의 지금 이름('등록'·'재등록'·'보정')을 먼저 기억한다 — 멈추면
        /// 상태 줄이 그 이름을 부른다(SoundMicText.Canceled, 캐릭터 앱 C10 — C9 검토 후속).
        /// </summary>
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs` — «_busy = true;»:

바꾸기 전:
````csharp
            _busy = true;
````
바꾼 뒤:
````csharp
            _busy = true;
            _flowLabel = SpeakerCardButtons.FlowLabel(_calibrating, _enrollLabel);
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs` — «SetButtonLabel(_enrollBtn, SpeakerCardButton…»:

바꾸기 전:
````csharp
            SetButtonLabel(_enrollBtn, SpeakerCardButtons.LabelEnroll); SetButtonLabel(_calibrateBtn, Loc.T("보정"));
````
바꾼 뒤:
````csharp
            SetButtonLabel(_enrollBtn, SpeakerCardButtons.LabelEnroll); SetButtonLabel(_calibrateBtn, SpeakerCardButtons.LabelCalibrate);
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs` — «/// <summary>진행 중인 등록·보정을 즉시 접는다(멱등). 설정창 닫기…»:

바꾸기 전:
````csharp
        /// <summary>진행 중인 등록·보정을 즉시 접는다(멱등). 설정창 닫기 직전·탭 전환에서 불린다. 상태 줄은 문장으로(SoundMicText.Canceled — 옛 "취소됨", 캐릭터 앱 C9).</summary>
````
바꾼 뒤:
````csharp
        /// <summary>
        /// 진행 중인 등록·보정을 즉시 접는다(멱등). 설정창 닫기 직전·탭 전환에서 불린다. 상태 줄은 문장으로(SoundMicText.Canceled — 옛 "취소됨", 캐릭터 앱 C9) —
        /// 다시 누를 버튼은 그 흐름을 시작한 버튼의 이름(BeginBusy가 기억한 _flowLabel — 캐릭터 앱 C10).
        /// </summary>
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs` — «EndBusy(SoundMicText.Canceled);»:

바꾸기 전:
````csharp
            EndBusy(SoundMicText.Canceled);
````
바꾼 뒤:
````csharp
            EndBusy(SoundMicText.Canceled(_flowLabel));
````

테스트(옛 글 그대로를 보던 테스트를 버튼 이름 셋으로, 이름 규칙 새 테스트, 글 모으기는 버튼 이름 셋):

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs` — «public void Canceled_IsASentenceWithWhatToDo…»:

바꾸기 전:
````csharp
        public void Canceled_IsASentenceWithWhatToDo()
        {
            // 진행 중인 등록·보정을 멈춘 뒤의 상태 줄(옛 "취소됨" — 낱말이었다, C4b 검토 후속 — 캐릭터 앱 C9)
            Assert.That(SoundMicText.Canceled, Is.EqualTo("멈췄어요. 다시 하려면 [등록]이나 [보정]을 눌러 주세요."));
            StringAssert.Contains("[" + SpeakerCardButtons.LabelEnroll + "]", SoundMicText.Canceled, "버튼 이름은 화면의 [등록] 그대로");
````
바꾼 뒤:
````csharp
        public void Canceled_NamesTheButtonThatStartedTheFlow()
        {
            // 진행 중인 등록·보정을 멈춘 뒤의 상태 줄(옛 "취소됨" — 낱말이었다, C4b 검토 후속 — 캐릭터 앱 C9). 다시 누를 버튼은 그 흐름을 시작한 버튼 하나다 —
            // 옛 '[등록]이나 [보정]'은 그때 화면에 없는 버튼까지 불렀다(캐릭터 앱 C10 — C9 검토 후속). '버튼을'이라 이름 뒤 조사가 늘 맞는다.
            Assert.That(SoundMicText.Canceled(SpeakerCardButtons.LabelEnroll), Is.EqualTo("멈췄어요. 다시 하려면 [등록] 버튼을 눌러 주세요."));
            Assert.That(SoundMicText.Canceled(SpeakerCardButtons.LabelReEnroll), Is.EqualTo("멈췄어요. 다시 하려면 [재등록] 버튼을 눌러 주세요."));
            Assert.That(SoundMicText.Canceled(SpeakerCardButtons.LabelCalibrate), Is.EqualTo("멈췄어요. 다시 하려면 [보정] 버튼을 눌러 주세요."));
            Assert.That(SoundMicText.Canceled(SpeakerCardButtons.FlowLabel(calibrating: true, SpeakerCardButtons.LabelEnroll)), Does.Contain("[보정]").And.Not.Contain("[등록]"));
````

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs` — «SoundMicText.Enrolling, SoundMicText.Cancele…»:

바꾸기 전:
````csharp
                SoundMicText.Enrolling, SoundMicText.Canceled, SoundMicText.Calibrating, SoundMicText.EnrollDone(0.5f, false), SoundMicText.CalibrateDone(0.5f, 0.5f, false),
````
바꾼 뒤:
````csharp
                SoundMicText.Enrolling, SoundMicText.Canceled(SpeakerCardButtons.LabelEnroll), SoundMicText.Calibrating, SoundMicText.EnrollDone(0.5f, false), SoundMicText.CalibrateDone(0.5f, 0.5f, false),
````

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SpeakerCardButtonsTests.cs` — «Assert.That(b.EnrollLabel, Is.EqualTo(Speake…»:

바꾸기 전:
````csharp
            Assert.That(b.EnrollLabel, Is.EqualTo(SpeakerCardButtons.LabelReEnroll));
            Assert.That(b.Delete, Is.True);
            Assert.That(b.Calibrate, Is.False);
        }
````
바꾼 뒤:
````csharp
            Assert.That(b.EnrollLabel, Is.EqualTo(SpeakerCardButtons.LabelReEnroll));
            Assert.That(b.Delete, Is.True);
            Assert.That(b.Calibrate, Is.False);
        }

        [Test]
        public void FlowLabel_IsTheButtonThatStartedTheFlow()
        {
            // 멈춘 뒤 상태 줄이 부르는 버튼(SoundMicText.Canceled, 캐릭터 앱 C10 — C9 검토 후속): 보정이면 '보정', 등록이면 그때 등록 버튼 문구
            Assert.That(SpeakerCardButtons.FlowLabel(calibrating: true, SpeakerCardButtons.LabelEnroll), Is.EqualTo("보정"));
            Assert.That(SpeakerCardButtons.FlowLabel(calibrating: false, SpeakerCardButtons.LabelEnroll), Is.EqualTo("등록"));
            Assert.That(SpeakerCardButtons.FlowLabel(calibrating: false, SpeakerCardButtons.LabelReEnroll), Is.EqualTo("재등록"), "모델이 바뀌어 다시 등록하는 중");
            Assert.That(SpeakerCardButtons.FlowLabel(calibrating: false, null), Is.EqualTo("등록"), "서버 응답 전 — 처음 문구");
            Assert.That(SpeakerCardButtons.FlowLabel(calibrating: false, ""), Is.EqualTo("등록"));
        }
````

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs` — «Add("settings", SoundMicText.Canceled);   //…»:

바꾸기 전:
````csharp
            Add("settings", SoundMicText.Canceled);   // 등록·보정을 멈춘 뒤(옛 "취소됨" — 캐릭터 앱 C9)
````
바꾼 뒤:
````csharp
            foreach (var label in new[] { SpeakerCardButtons.LabelEnroll, SpeakerCardButtons.LabelReEnroll, SpeakerCardButtons.LabelCalibrate })
                Add("settings", SoundMicText.Canceled(label));   // 등록·보정을 멈춘 뒤 — 그 흐름을 시작한 버튼 이름(옛 "취소됨" — 캐릭터 앱 C9·C10)
````

- [ ] **Step 3: 한 건 삭제 확인 글**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/LogDeletePrompt.cs` — «// 서버는 로그를 지울 때 그 대화에서 추출한 기억도 지운다(직접 적은 기억은…»:

바꾸기 전:
````csharp
// 서버는 로그를 지울 때 그 대화에서 추출한 기억도 지운다(직접 적은 기억은 남는다) — 세 문구 모두 그 사실을 알린다. 한 건(로그 한 줄 = 내 말과 그 답 —
// LogController.Rows가 한 항목에 두 말풍선을 쌓는다)과 세션(그 대화의 모든 말)은 글로 가른다(캐릭터 앱 C9 — C7·C8 검토 후속 I-4: 둘 다 '이 대화를 지울까요?'로
// 읽혔고, 세션 쪽 '목록에서 지울까요'는 영구 삭제를 가볍게 들리게 했다).
````
바꾼 뒤:
````csharp
// 서버는 로그를 지울 때 그 대화에서 추출한 기억도 지운다(직접 적은 기억은 남는다) — 세 문구 모두 그 사실을 알린다. 한 건(로그 한 줄 — 내 말과 그 답, 캐릭터가
// 먼저 건 말이면 그 말 하나 — LogController.Rows가 한 항목에 쌓는다)과 세션(그 대화의 모든 말)은 카드 머리('대화 한 건 삭제'·'이 대화 삭제')와 글로 가른다(캐릭터 앱
// C9 — C7·C8 검토 후속 I-4: 둘 다 '이 대화를 지울까요?'로 읽혔고, 세션 쪽 '목록에서 지울까요'는 영구 삭제를 가볍게 들리게 했다). 한 건 글의 옛 괄호 '(내 말과 그 답)'은
// 캐릭터가 먼저 건 말 행에 맞지 않아 뺐다(캐릭터 앱 C10 — C9 검토 후속).
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/LogDeletePrompt.cs` — «/// <summary>한 건 삭제 문구(번역 키) — 지우는 것은 로그 한 줄…»:

바꾸기 전:
````csharp
        /// <summary>한 건 삭제 문구(번역 키) — 지우는 것은 로그 한 줄(내 말과 그 답)이다.</summary>
        public const string OneMessage = "이 대화 한 건(내 말과 그 답)을 지울까요?\n여기서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요.";   // loc-key
````
바꾼 뒤:
````csharp
        /// <summary>한 건 삭제 문구(번역 키) — 지우는 것은 로그 한 줄(내 말과 그 답, 캐릭터가 먼저 건 말이면 그 말 하나 — 그래서 괄호로 풀지 않는다, 캐릭터 앱 C10)이다.</summary>
        public const string OneMessage = "이 대화 한 건을 지울까요?\n여기서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요.";   // loc-key
````

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/LogDeletePromptTests.cs` — «// 한 건 = 로그 한 줄(내 말과 그 답), 세션 = 그 대화의 모든 말 —…»:

바꾸기 전:
````csharp
            // 한 건 = 로그 한 줄(내 말과 그 답), 세션 = 그 대화의 모든 말 — 글로 가른다(캐릭터 앱 C9 — C7·C8 검토 후속 I-4)
            StringAssert.StartsWith("이 대화 한 건(내 말과 그 답)을 지울까요?", LogDeletePrompt.OneMessage);
````
바꾼 뒤:
````csharp
            // 한 건 = 로그 한 줄, 세션 = 그 대화의 모든 말 — 카드 머리와 글로 가른다(캐릭터 앱 C9 — C7·C8 검토 후속 I-4). 한 건 글에 '내 말'을 넣지 않는다 —
            // 캐릭터가 먼저 건 말 행에는 내 말이 없다(캐릭터 앱 C10 — C9 검토 후속: 옛 글 '이 대화 한 건(내 말과 그 답)을 지울까요?')
            StringAssert.StartsWith("이 대화 한 건을 지울까요?", LogDeletePrompt.OneMessage);
            StringAssert.DoesNotContain("내 말", LogDeletePrompt.OneMessage);
````

- [ ] **Step 4: 자비스 종료·재시작 확인 글**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/JarvisDispatcher.cs` — «// app_exit — 앱이 죽으면 되돌릴 방법이 없다. 종료와 재시작은 되돌…»:

바꾸기 전:
````csharp
                // app_exit — 앱이 죽으면 되돌릴 방법이 없다. 종료와 재시작은 되돌림 비용이 달라 문장을 나눈다.
````
바꾼 뒤:
````csharp
                // app_exit — 앱이 죽으면 되돌릴 방법이 없다. 종료와 재시작은 되돌림 비용이 달라 문장을 나눈다. 화면 이름은 용어 사전의 '캐릭터 앱'(옛 '마스코트' —
                // 캐릭터 앱 C10, C9 검토 후속). 도구 이름(mascot)은 서버 계약이라 그대로.
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/JarvisDispatcher.cs` — «if (kind == JarvisShutdownKind.Quit) return …»:

바꾸기 전:
````csharp
                    if (kind == JarvisShutdownKind.Quit) return Loc.T("지금 마스코트를 종료할까요? 다시 부르려면 바탕화면에서 직접 실행해야 해요.");
                    if (kind == JarvisShutdownKind.Restart) return Loc.T("마스코트를 다시 시작할까요?");
````
바꾼 뒤:
````csharp
                    if (kind == JarvisShutdownKind.Quit) return Loc.T("지금 캐릭터 앱을 종료할까요? 다시 부르려면 바탕화면에서 직접 실행해야 해요.");
                    if (kind == JarvisShutdownKind.Restart) return Loc.T("캐릭터 앱을 다시 시작할까요?");
````

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/ConfirmMessageTests.cs` — «Assert.AreNotEqual(quit, restart);»:

바꾸기 전:
````csharp
            Assert.AreNotEqual(quit, restart);
````
바꾼 뒤:
````csharp
            Assert.AreNotEqual(quit, restart);
            // 화면 이름은 용어 사전의 '캐릭터 앱'(옛 '마스코트' — 캐릭터 앱 C10, C9 검토 후속)
            Assert.That(quit, Is.EqualTo("지금 캐릭터 앱을 종료할까요? 다시 부르려면 바탕화면에서 직접 실행해야 해요."));
            Assert.That(restart, Is.EqualTo("캐릭터 앱을 다시 시작할까요?"));
````

- [ ] **Step 5: 기본 제공 움직임 영어 — 주석과 테스트(영어는 Step 7)**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingNames.cs` — «/// '발 구르며 화내기' — 는 2D·3D 목록이 갈려 함께 보이지 않는다)…»:

바꾸기 전:
````csharp
        /// '발 구르며 화내기' — 는 2D·3D 목록이 갈려 함께 보이지 않는다). 표에 없는 키(사용자가 폴더에 넣은 파일)는 폴더·확장자를 뺀 이름. EditMode가 실제 폴더와 1:1인지 본다.
````
바꾼 뒤:
````csharp
        /// '발 구르며 화내기' — 는 2D·3D 목록이 갈려 함께 보이지 않는다). 표에 없는 키(사용자가 폴더에 넣은 파일)는 폴더·확장자를 뺀 이름. EditMode가 실제 폴더와 1:1인지 본다.
        /// 영어 이름표(번역표)는 한 꼴 — 자동 생성 이름표("Breathing")처럼 -ing 낱말로 시작한다(캐릭터 앱 C10 — C9 검토 후속, EditMode가 본다). 설명서는 이 이름들을
        /// 따옴표로 옮겨 쓰지 않는다(실측 전 짐작이라 바뀔 수 있다 — 점검표 26).
````

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingNamesTests.cs` — «// '목록 밖' 풍선이 폴더에 있는지로 갈린다(M-7), 알려진 확장자만 떼고…»:

바꾸기 전:
````csharp
// '목록 밖' 풍선이 폴더에 있는지로 갈린다(M-7), 알려진 확장자만 떼고 같은 폴더 겹침은 파일 이름 통째로(M-8).
````
바꾼 뒤:
````csharp
// '목록 밖' 풍선이 폴더에 있는지로 갈린다(M-7), 알려진 확장자만 떼고 같은 폴더 겹침은 파일 이름 통째로(M-8). 캐릭터 앱 C10(C9 검토 후속): 기본 제공 이름표의
// 영어가 한 꼴(-ing 낱말로 시작)이고 겹치지 않는다(영어 번역표를 읽는다 — 그 테스트 안에서만 Loc를 영어로 두고 끝나면 되돌린다).
````

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingNamesTests.cs` — «Assert.That(MappingNames.TryBuiltinName("idl…»:

바꾸기 전:
````csharp
            Assert.That(MappingNames.TryBuiltinName("idle/happy/my_own.vrma", out _), Is.False, "사용자가 넣은 파일은 이름표 밖");
        }

        [Test]
````
바꾼 뒤:
````csharp
            Assert.That(MappingNames.TryBuiltinName("idle/happy/my_own.vrma", out _), Is.False, "사용자가 넣은 파일은 이름표 밖");
        }

        [Test]
        public void BuiltinNames_EnglishUsesOneForm_TheIngWord()
        {
            // 3D 기본 제공 움직임 52개의 영어 이름표는 한 꼴 — 자동 생성 이름표("Breathing")처럼 -ing 낱말로 시작한다(캐릭터 앱 C10 — C9 검토 후속: "Turn away"·
            // "Look around"가 "Tapping toes" 옆에 섞여 있었다). 영어끼리도 겹치지 않는다. 한국어 이름은 그대로다(실측 전 짐작 — 스펙 §15).
            var table = File.ReadAllText(Path.Combine(Application.dataPath, "Resources", "Localization", "en.json"));
            try
            {
                Assert.That(Loc.Init(Loc.English, table), Is.True, "영어 번역표를 읽지 못했다");
                var english = MappingNames.BuiltinNames.Values.Select(ko => Loc.T(ko)).ToList();
                foreach (var pair in MappingNames.BuiltinNames.Values.Zip(english, (ko, en) => (ko, en)))
                {
                    Assert.That(Loc.HasHangul(pair.en), Is.False, pair.ko + " — 영어가 없다");
                    Assert.That(pair.en.Split(' ', ',')[0], Does.EndWith("ing"), pair.ko + " → " + pair.en);
                }
                Assert.That(english.Distinct().Count(), Is.EqualTo(english.Count), "영어 이름이 겹친다");
            }
            finally
            {
                Loc.ResetForTests();   // 다음 테스트(다른 묶음 포함)는 한국어 원문으로 본다
            }
        }

        [Test]
````

- [ ] **Step 6: 낡은 주석 둘과 주석 게이트**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/UpdateChecker.cs` — «FileDownloadService.SafeDeleteFile(zipPath);…»:

바꾸기 전:
````csharp
                    FileDownloadService.SafeDeleteFile(zipPath);   // 수백 MB zip이 "그래도 시작" 뒤에 남지 않게
````
바꾼 뒤:
````csharp
                    FileDownloadService.SafeDeleteFile(zipPath);   // 수백 MB zip이 실패 화면의 [업데이트 없이 시작] 뒤에 남지 않게
````

편집 `OpenMascotAI_Server/Core/hardware/gpu_roles.py` — «ROLE_EMOTION = ui_str("감정분석")     # 값은 한국어 그…»:

바꾸기 전:
````python
ROLE_EMOTION = ui_str("감정분석")     # 값은 한국어 그대로 — 클라 GPU 카드 Loc.T·웹 t()가 표시할 때 번역
````
바꾼 뒤:
````python
ROLE_EMOTION = ui_str("감정분석")     # 값은 한국어 그대로(식별자) — 캐릭터 앱 GPU 카드는 이 값과 견줘 쉬운 이름으로 바꿔 보이고(Layout/GpuCardFormat), 메모 문구는 vram_estimate._ROLE_NAMES
````

```powershell
& $PY scripts/comments/verify_comment_only.py --base HEAD --paths OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/UpdateChecker.cs OpenMascotAI_Server/Core/hardware/gpu_roles.py OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingNames.cs
```

Expected: `검사한 파일: 3`, `OK — 주석 외 변경 없음`(세 파일은 주석만 바뀌었다 — 계획을 쓰며 같은 비교 함수로 확인했다).

- [ ] **Step 7: 번역 표 — `sync` 한 번, 채움 하나, 게이트**

```powershell
& $PY scripts/i18n/i18n_scan.py sync
```

Expected: `client: +4 −4 → 1097개`, `web: +0 −0 → 1702개`. 더한 넷은 새 글(멈춘 뒤 상태 줄 틀·한 건 삭제 글·자비스 종료·재시작 둘), 지운 넷은 그 옛 글. 다른 항목이 더해지거나 지워지면 멈추고 보고한다.

채움 `<스크래치>\fill_c10_t0_client.json`(Write 도구 — 47항목: 1번 잠금 영어, 새 글 넷의 영어, 움직임 영어 42 — 이미 동명사 꼴인 '팔짱 끼고 서 있기'·'발끝 톡톡'·'머리 매만지기'·'몸 감싸 안기'·'어깨 처지기'·'턱 만지며 생각'·'흔들흔들 기다리기'·'갸웃하며 생각'·'어깨 축 늘어뜨리기'·'쓰다듬 받기'는 그대로라 빠졌다):

````json
{
  "새 비밀번호 두 칸이 서로 달라요. 같은 비밀번호를 넣어 주세요.": "New passwords don't match. Type the same one in both.",
  "멈췄어요. 다시 하려면 [{0}] 버튼을 눌러 주세요.": "Stopped. To try again, press [{0}].",
  "이 대화 한 건을 지울까요?\n여기서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요.": "Delete this entry?\nMemories drawn from it are deleted too, and this can't be undone.",
  "지금 캐릭터 앱을 종료할까요? 다시 부르려면 바탕화면에서 직접 실행해야 해요.": "Quit the character app now? To bring it back, you'll need to launch it from the desktop.",
  "캐릭터 앱을 다시 시작할까요?": "Restart the character app?",
  "콧방귀": "Huffing",
  "홱 돌아서기": "Turning away",
  "몸 흔들흔들": "Swaying side to side",
  "뒷짐 지기": "Clasping hands behind back",
  "흥얼거리며 끄덕": "Humming and nodding",
  "가벼운 발걸음": "Stepping lightly",
  "두리번거리기": "Glancing around",
  "목 돌리기": "Rolling the neck",
  "기지개": "Stretching",
  "살랑이기": "Swaying gently",
  "하품": "Yawning",
  "고개 숙이기": "Lowering the head",
  "한숨 쉬기": "Heaving a sigh",
  "팔짱 끼기": "Crossing arms",
  "발 쿵쿵": "Stomping",
  "신나서 통통": "Bouncing for joy",
  "두 손 모으기": "Putting hands together",
  "고개 떨구기": "Dropping the head",
  "팔 흔들기": "Swinging an arm",
  "손잡기": "Holding hands",
  "팔 빼기": "Pulling the arm away",
  "팔 내보이기": "Holding out an arm",
  "깜짝 놀라기": "Getting startled",
  "뒤로 물러서기": "Stepping back",
  "간지러워 몸 비틀기": "Squirming from tickles",
  "손사래": "Waving it off",
  "움찔하며 가리기 (가슴 1단계)": "Flinching and covering (chest, stage 1)",
  "움츠리며 물러서기 (가슴 2단계)": "Shrinking and stepping back (chest, stage 2)",
  "쳐 내며 화내기 (가슴 3단계)": "Swatting away angrily (chest, stage 3)",
  "꾸벅 인사": "Bowing",
  "고개 갸웃": "Tilting the head",
  "끄덕이기": "Giving a nod",
  "손 흔들기": "Waving",
  "움찔": "Flinching",
  "손에 기대기": "Leaning into the hand",
  "부끄러워 고개 돌리기": "Turning away shyly",
  "무릎 굽히기": "Bending the knees",
  "내려다보기": "Looking down",
  "다리 힘 빼기": "Relaxing the legs",
  "손으로 가리기 (아래 1단계)": "Covering with hands (lower, stage 1)",
  "부끄러워 웅크리기 (아래 2단계)": "Crouching shyly (lower, stage 2)",
  "발 구르며 화내기 (아래 3단계)": "Stomping angrily (lower, stage 3)"
}
````

```powershell
& $PY scripts/i18n/i18n_scan.py fill client <스크래치>\fill_c10_t0_client.json
& $PY scripts/i18n/i18n_scan.py missing client
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
```

Expected: `client: 47개 채움`, `[]`, `pending 0개 · keep 71개`·`OK`(번역 표 1097개), `위반 3건 · 기준치 0건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`(그대로 — 새 글에 금지어가 없다, `--prune`할 것이 없다).

- [ ] **Step 8: 스크립트·서버 테스트**

```powershell
& $PY -m pytest scripts/i18n scripts/ui -p no:cacheprovider -q
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/hardware/test_gpu_roles.py -p no:cacheprovider -q; Pop-Location
git status --short
```

Expected: `278 passed, 3 skipped`(번역 표 게이트 테스트가 남은 항목·빈 번역을 본다), `11 passed`, `git status --short`는 위 Files의 17개(코드 10·테스트 6·`en.json`)만.

- [ ] **Step 9: 커밋**

커밋 메시지 `c10_t0_msg.txt`:

```text
fix(client): C9 검토 후속 — 잠금 탭 영어 비밀번호 불일치 줄을 한 줄로(New passwords don't match. Type the same one in both. — 568.5px, 옛 영어는 30px 줄을 넘쳤다), 등록·보정을 멈춘 뒤 상태 줄이 그 흐름을 시작한 버튼 하나를 부른다(SoundMicText.Canceled(버튼 이름) — 멈췄어요. 다시 하려면 [등록]·[재등록]·[보정] 버튼을 눌러 주세요., SpeakerCardButtons.FlowLabel·LabelCalibrate, VoiceTabController가 흐름을 시작할 때 이름을 기억), 한 건 삭제 확인 글에서 '(내 말과 그 답)'을 뺀다(캐릭터가 먼저 건 말 행에 맞지 않았다 — 카드 머리가 세션 삭제와 가른다), 자비스 종료·재시작 확인의 '마스코트' → '캐릭터 앱'(영어 the character app), 3D 기본 제공 움직임 52개의 영어 이름표를 동명사 한 꼴로(자동 생성 이름표 'Breathing'처럼 — 한국어 그대로, 같은 번역 키인 2D '발 구르며 화내기 (아래 3단계)'도 함께), 낡은 주석 둘(gpu_roles.py ROLE_EMOTION — 캐릭터 앱은 GpuCardFormat이 바꿔 보인다, UpdateChecker — 옛 '그래도 시작' → [업데이트 없이 시작]), EditMode(버튼 이름 규칙·멈춘 뒤 글 셋·한 건 글에 '내 말' 없음·종료·재시작 글·영어 이름표 한 꼴), 번역 표 sync·fill — 캐릭터 앱 C10

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

```powershell
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SoundMicText.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SpeakerCardButtons.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Status.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/VoiceTabController.Flow.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/LogDeletePrompt.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/JarvisDispatcher.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/MappingNames.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/UpdateChecker.cs OpenMascotAI_Server/Core/hardware/gpu_roles.py OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SoundMicTextTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SpeakerCardButtonsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/UiText/PureUiTextDumpTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/LogDeletePromptTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/ConfirmMessageTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MappingNamesTests.cs OpenMascotAI_Client/Assets/Resources/Localization/en.json
git status --short
git commit -F <스크래치>\c10_t0_msg.txt
```

Expected: `git status --short`가 비었다(`?? result.json`(있다면)·이 문서 말고).

---

### Task 1: 촬영용 검사 인자 셋(캐릭터 앱 C10 — `-logsample`·`-lockpreview`·`-jarvisconfirmpreview`)

설명서 그림 셋(`log.png`·`lock-screen.png`·`jarvis-confirm.png`)을 아무것도 누르지 않고 찍기 위한 검사 인자다(조정자 결정 2026-10-23). 셋 다 **저장하지 않고, 서버에 보내지 않고, 아무것도 누르지 않는다**. 꼴은 C5~C9의 `-confirmpreview`·`-contextmenu`와 같다 — 인자 읽기는 `Settings/UiDebugArgs`(순수, 값 없는 켜기 인자는 `HasSwitch`, 값 인자는 `ValueOf`), 설치는 `GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs`(지연 뒤 열고, 그 창·카드의 화면 사각형을 `[DebugArgs] -<인자> shown rect=x0,y0,x1,y1`로 남기고, `-uitextdump`가 있으면 글도 모은다).

- **`-logsample <파일>`** `[-logsampledelay <초>]`(기본 8) `[-logsamplesettle <초>]`(기본 3): 대화 기록 창을 예시 대화 파일(JSON — 서버 `session_list_result`·`log_query_result`와 같은 칸 이름: `current_session_id`, `sessions[{id,title,created_at,updated_at,count}]`, `logs[{id,user,assistant,emotion,userTime,assistantTime,session_id}]`, `window_start_log_id`)로 연다 — 왼쪽 대화 목록과 지금 대화의 말풍선. 파일을 못 읽거나 앞뒤가 맞지 않으면(`Server/Protocol/LogSampleRules.Problem` — 대화 1~12개·id 양수·겹치지 않음·지금 대화가 목록에 있음·행 1~60개·행의 대화가 목록에 있음·지금 대화의 행이 하나 이상) 그리지 않고 경고 한 줄. 예시로 그리는 동안(`_sampleMode`)에는 서버로 가는 길이 맨 앞에서 멈춘다 — 재조회(`LoadFromServer`)·대화 목록(`LoadSessions`)·푸시(`AppendLog`)·전환·이름 바꾸기·세션 삭제(공통 관문 `RefuseIfServerBusy`)·새 대화(`BeginNewConversationFromPane`)·한 건 삭제(`DeleteOneNow`)·전체 삭제(`DeleteAllLogs`의 전체 길). 창을 닫으면(`OnLogs`) 예시 모드도 끝나고, 다시 열면 서버에서 받는다. 창은 열어 둔다(촬영 도구가 사각형을 찍는다). 예시 파일은 촬영 도구가 쓴다(Task 2 — 실제 대화를 넣지 않는다).
- **`-lockpreview`** `[-lockpreviewdelay <초>]`(기본 8) `[-lockpreviewhold <초>]`(기본 3): 잠금 상태(`Lock.lockingOn`)·`settings.json`·녹음·다른 창은 그대로 두고 잠금 화면만 보인다(`LockController.ShowPreview` — 일반 잠금 글 `LockText.Locked`, 잠금 본문 보기, 비밀번호 칸에 포커스를 주지 않는다), 나타나기가 끝난 뒤 잠금 카드(`LockPanel/LockCard`)의 사각형을 남기고 hold초 뒤 숨긴다. 이미 잠겨 있으면 아무것도 하지 않는다.
- **`-jarvisconfirmpreview`** `[-jarvisconfirmpreviewdelay <초>]`(기본 8) `[-jarvisconfirmpreviewhold <초>]`(기본 3): 자비스 확인 창 하나를 실제 디스패처가 전원 동작 `sleep`을 물을 때와 같은 요청으로 띄운다(`Jarvis/JarvisConfirmPreview.PowerSleep` — 제목 '정말 할까요?', 문장 `컴퓨터를 절전 모드로 바꿀까요?`(`JarvisDispatcher.BuildConfirmMessage`), 그룹 전원, 대기 시간은 설정값, [네, 다시 묻지 않기]는 없다 — 전원 동작은 기억하지 않는다). 도구를 부르지 않고 답은 버린다(`JarvisHost.ShowConfirmPreview` — 일시 상태 글·마이크도 건드리지 않는다), 1초 뒤 카드(`Alert`)의 사각형을 남기고 hold초 뒤 닫는다. 다른 확인이 떠 있으면 띄우지 않고, 닫을 때 그사이 다른 확인으로 바뀌었으면 건드리지 않는다. 자비스 모드가 꺼져 있어도 된다(확인 패널은 늘 만들어진다).

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/LogSampleRules.cs`(+`.meta`), `…/Jarvis/JarvisConfirmPreview.cs`(+`.meta`), `…/GUI/Log/LogController.Sample.cs`(+`.meta`), `…/GUI/Lock/LockController.Preview.cs`(+`.meta`), `OpenMascotAI_Client/Assets/Tests/EditMode/Server/LogSampleRulesTests.cs`(+`.meta`), `…/Tests/EditMode/Jarvis/JarvisConfirmPreviewTests.cs`(+`.meta`)
- Modify: `…/Settings/UiDebugArgs.cs`, `…/GUI/Log/LogController.cs`, `…/GUI/Log/LogController.Live.cs`, `…/GUI/Log/LogController.Sessions.cs`, `…/GUI/Log/LogController.Deletion.cs`, `…/JarvisHost/JarvisConfirmPanel.cs`, `…/JarvisHost/JarvisHost.Confirm.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs`, `…/GUI/Bootstrap/UiRuntimeBootstrap.cs`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs`

- [ ] **Step 1: 인자 읽기(순수)와 테스트**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — «// -contextmenu(캐릭터 우클릭 메뉴를 띄워 보인다 — 트레이와 같은…»:

바꾸기 전:
````csharp
// -contextmenu(캐릭터 우클릭 메뉴를 띄워 보인다 — 트레이와 같은 표의 새 이름 캡처·글 쏟기용, 아무것도 누르지 않는다, 캐릭터 앱 C7·C8).
````
바꾼 뒤:
````csharp
// -contextmenu(캐릭터 우클릭 메뉴를 띄워 보인다 — 트레이와 같은 표의 새 이름 캡처·글 쏟기용, 아무것도 누르지 않는다, 캐릭터 앱 C7·C8),
// -logsample <파일>(대화 기록 창을 예시 대화 JSON으로 연다 — 서버에 묻지 않는다)·-lockpreview(잠그지 않고 잠금 화면만 보였다 숨긴다)·
// -jarvisconfirmpreview(자비스 확인 창 하나를 도구 없이 보였다 닫는다) — 설명서 그림 무인 촬영용, 아무것도 누르지 않는다(캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획).
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — «// (-confirmpreview·-hangulbreak·-contextmen…»:

바꾸기 전:
````csharp
// (-confirmpreview·-hangulbreak·-contextmenu).
// EN: Pure readers for the test/screenshot flags -uiview, -uilang, -uitextdump, -panelports, -introaction, -vadmissing, -guidebuiltin and
//     -confirmpreview, -hangulbreak and -contextmenu (never persisted).
````
바꾼 뒤:
````csharp
// (-confirmpreview·-hangulbreak·-contextmenu·-logsample·-lockpreview·-jarvisconfirmpreview).
// EN: Pure readers for the test/screenshot flags -uiview, -uilang, -uitextdump, -panelports, -introaction, -vadmissing, -guidebuiltin,
//     -confirmpreview, -hangulbreak, -contextmenu, -logsample, -lockpreview and -jarvisconfirmpreview (never persisted).
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — «/// <summary>검사·촬영용 인자(-uiview·-uilang·-uite…»:

바꾸기 전:
````csharp
    /// <summary>검사·촬영용 인자(-uiview·-uilang·-uitextdump·-panelports·-introaction·-vadmissing·-guidebuiltin·-confirmpreview·-hangulbreak·-contextmenu) 읽기 — 값이 틀리거나 없으면 '지정 없음'.</summary>
````
바꾼 뒤:
````csharp
    /// <summary>검사·촬영용 인자(-uiview·-uilang·-uitextdump·-panelports·-introaction·-vadmissing·-guidebuiltin·-confirmpreview·-hangulbreak·-contextmenu·-logsample·-lockpreview·-jarvisconfirmpreview) 읽기 — 값이 틀리거나 없으면 '지정 없음'.</summary>
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — «public const string ContextMenuFlag = "-cont…»:

바꾸기 전:
````csharp
        public const string ContextMenuFlag = "-contextmenu";
````
바꾼 뒤:
````csharp
        public const string ContextMenuFlag = "-contextmenu";
        /// <summary>그 실행에서 대화 기록 창을 예시 대화 파일(JSON)로 연다 — 서버에 묻지 않고 저장하지 않는다(덩어리 3 M3C 그림 — log.png).</summary>
        public const string LogSampleFlag = "-logsample";
        /// <summary>그 실행에서 잠금 화면을 잠그지 않고 보였다 숨긴다(값 없음 — 있으면 켜짐, 덩어리 3 M3C 그림 — lock-screen.png).</summary>
        public const string LockPreviewFlag = "-lockpreview";
        /// <summary>그 실행에서 자비스 확인 창 하나(전원 동작 sleep)를 도구 없이 보였다 닫는다(값 없음 — 있으면 켜짐, 덩어리 3 M3C 그림 — jarvis-confirm.png).</summary>
        public const string JarvisConfirmPreviewFlag = "-jarvisconfirmpreview";
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs` — «public static bool ContextMenu(string[] args…»:

바꾸기 전:
````csharp
        public static bool ContextMenu(string[] args) => HasSwitch(args, ContextMenuFlag);

        /// <summary>-vadmissing이 있는가(대소문자 무시) — 값을 받지 않는 켜기 인자. 카드의 보임만 바꾸고 파일·마이크·저장값은 그대로다.</summary>
````
바꾼 뒤:
````csharp
        public static bool ContextMenu(string[] args) => HasSwitch(args, ContextMenuFlag);

        /// <summary>-logsample 파일 경로 — 없거나 비었으면 null(-uitextdump와 같은 꼴). 파일 읽기와 앞뒤 맞추기는 그리는 쪽(GUI/Log/LogController.Sample).</summary>
        public static string LogSamplePath(string[] args)
        {
            var v = ValueOf(args, LogSampleFlag);
            return string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        }

        /// <summary>-lockpreview가 있는가(대소문자 무시) — 값을 받지 않는 켜기 인자. 잠금 상태·저장값은 그대로다.</summary>
        public static bool LockPreview(string[] args) => HasSwitch(args, LockPreviewFlag);

        /// <summary>-jarvisconfirmpreview가 있는가(대소문자 무시) — 값을 받지 않는 켜기 인자. 도구를 부르지 않고 아무것도 누르지 않는다.</summary>
        public static bool JarvisConfirmPreview(string[] args) => HasSwitch(args, JarvisConfirmPreviewFlag);

        /// <summary>-vadmissing이 있는가(대소문자 무시) — 값을 받지 않는 켜기 인자. 카드의 보임만 바꾸고 파일·마이크·저장값은 그대로다.</summary>
````

편집 `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs` — «Assert.That(UiDebugArgs.ConfirmPreview(Args(…»:

바꾸기 전:
````csharp
            Assert.That(UiDebugArgs.ConfirmPreview(Args("x", "-confirmpreview", "close,LOGDELETE,language")), Is.EqualTo(new[] { "close", "logdelete", "language" }));
        }
````
바꾼 뒤:
````csharp
            Assert.That(UiDebugArgs.ConfirmPreview(Args("x", "-confirmpreview", "close,LOGDELETE,language")), Is.EqualTo(new[] { "close", "logdelete", "language" }));
        }

        [Test]
        public void LogSamplePath_TakesTheNextArgument()
        {
            // 대화 기록 창을 예시 대화로(덩어리 3 M3C 그림 — log.png 무인 촬영, 서버에 묻지 않는다)
            Assert.That(UiDebugArgs.LogSamplePath(Args("x", "-logsample", @"C:\shots\log_sample_ko.json")), Is.EqualTo(@"C:\shots\log_sample_ko.json"));
            Assert.That(UiDebugArgs.LogSamplePath(Args("x", "-LogSample", "  a.json ")), Is.EqualTo("a.json"), "대소문자 무시, 앞뒤 빈칸 무시");
            Assert.That(UiDebugArgs.LogSamplePath(Args("x", "-logsample", "-uilang", "en")), Is.Null, "바로 뒤가 다른 인자");
            Assert.That(UiDebugArgs.LogSamplePath(Args("x", "-logsample")), Is.Null, "값이 없다");
            Assert.That(UiDebugArgs.LogSamplePath(null), Is.Null);
        }

        [Test]
        public void LockAndJarvisConfirmPreview_AreValuelessSwitches()
        {
            // 잠금 화면·자비스 확인 창을 누르지 않고 보였다 닫는다(덩어리 3 M3C 그림 — lock-screen.png·jarvis-confirm.png)
            Assert.That(UiDebugArgs.LockPreview(Args("x", "-lockpreview")), Is.True);
            Assert.That(UiDebugArgs.LockPreview(Args("x", "-LockPreview", "-uilang", "en")), Is.True, "대소문자 무시");
            Assert.That(UiDebugArgs.LockPreview(Args("x", "-jarvisconfirmpreview")), Is.False, "다른 켜기 인자와 따로");
            Assert.That(UiDebugArgs.JarvisConfirmPreview(Args("x", "-jarvisconfirmpreview")), Is.True);
            Assert.That(UiDebugArgs.JarvisConfirmPreview(Args("x", "-uitextdump", "-jarvisconfirmpreview.json")), Is.False, "다른 인자의 값 글자는 켜기가 아니다");
            Assert.That(UiDebugArgs.LockPreview(null), Is.False);
            Assert.That(UiDebugArgs.JarvisConfirmPreview(null), Is.False);
        }
````

- [ ] **Step 2: 순수 규칙 둘과 테스트**

예시 대화 파일의 앞뒤 맞추기(`Server.Protocol` 어셈블리 — 엔진 없음):

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/LogSampleRules.cs`:

````csharp
// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/LogSampleRules.cs
// 예시 대화 파일(-logsample — 설명서 그림 log.png 무인 촬영, 캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획)의 순수 규칙 — 대화 목록·지금 대화·말풍선 행의 앞뒤가 맞는지
// (Problem — 맞지 않으면 그 까닭 한 줄, 로그용)와 지금 대화의 행 차례(CurrentRowIds — 오래된 것부터). 파일 읽기(JsonUtility)와 그리기는
// GUI/Log/LogController.Sample이 한다. 서버에 아무것도 보내지 않는 길이고, 파일은 촬영 도구(scripts/docs/shoot_client.py — 같은 상한을 테스트가 읽는다)가 쓰는
// 예시 대화다 — 실제 대화를 넣지 않는다.
// EN: Pure checks for the -logsample example-conversation file (sessions, current session, rows) and the current session's row order.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>예시 대화 파일의 말풍선 행 하나 — id와 세션만(글은 그리는 쪽이 들고 있다).</summary>
    public readonly struct LogSampleRow
    {
        /// <summary>행 id(서버 로그 id와 같은 뜻 — 오름차순이 오래된 것부터).</summary>
        public readonly int Id;
        /// <summary>그 행이 속한 대화 세션 id.</summary>
        public readonly int SessionId;

        /// <summary>행 하나.</summary>
        public LogSampleRow(int id, int sessionId) { Id = id; SessionId = sessionId; }
    }

    /// <summary>예시 대화 파일의 앞뒤 맞추기와 지금 대화의 행 차례.</summary>
    public static class LogSampleRules
    {
        /// <summary>대화 목록 상한 — 창 왼쪽에 다 보이는 정도(그림용 예시라 많을 까닭이 없다).</summary>
        public const int MaxSessions = 12;
        /// <summary>행 상한 — 서버 표시 상한(최근 2000건)보다 훨씬 작게(예시 파일이 실제 기록을 통째로 옮긴 것이 아니게).</summary>
        public const int MaxRows = 60;

        /// <summary>
        /// 앞뒤가 맞으면 null, 아니면 까닭 한 줄(로그용 — 화면에 보이지 않는다). 대화가 1~MaxSessions개이고 id가 양수·겹치지 않으며, 지금 대화가 목록에 있고,
        /// 행이 1~MaxRows개이고 id가 양수·겹치지 않으며 모두 목록에 있는 대화에 속하고, 지금 대화의 행이 하나 이상이어야 한다.
        /// </summary>
        public static string Problem(IList<SessionEntry> sessions, int currentSessionId, IList<LogSampleRow> rows)
        {
            if (sessions == null || sessions.Count == 0) return "sessions 없음";   // loc-ignore — 로그용
            if (sessions.Count > MaxSessions) return "sessions가 " + MaxSessions + "개를 넘는다";   // loc-ignore — 로그용
            var ids = new HashSet<int>();
            foreach (var s in sessions)
            {
                if (s == null || s.Id <= 0) return "session id가 양수가 아니다";   // loc-ignore — 로그용
                if (!ids.Add(s.Id)) return "session id가 겹친다: " + s.Id;   // loc-ignore — 로그용
            }
            if (!ids.Contains(currentSessionId)) return "current_session_id가 목록에 없다: " + currentSessionId;   // loc-ignore — 로그용
            if (rows == null || rows.Count == 0) return "logs 없음";   // loc-ignore — 로그용
            if (rows.Count > MaxRows) return "logs가 " + MaxRows + "개를 넘는다";   // loc-ignore — 로그용
            var rowIds = new HashSet<int>();
            bool current = false;
            foreach (var r in rows)
            {
                if (r.Id <= 0) return "log id가 양수가 아니다";   // loc-ignore — 로그용
                if (!rowIds.Add(r.Id)) return "log id가 겹친다: " + r.Id;   // loc-ignore — 로그용
                if (!ids.Contains(r.SessionId)) return "log " + r.Id + "의 session_id가 목록에 없다: " + r.SessionId;   // loc-ignore — 로그용
                if (r.SessionId == currentSessionId) current = true;
            }
            return current ? null : "지금 대화의 행이 없다";   // loc-ignore — 로그용
        }

        /// <summary>지금 대화의 행 id — 오래된 것부터(id 오름차순 — 로그 창이 그리는 차례). 입력이 null이면 빈 목록.</summary>
        public static List<int> CurrentRowIds(IList<LogSampleRow> rows, int currentSessionId)
        {
            var list = new List<int>();
            if (rows == null) return list;
            foreach (var r in rows)
                if (r.SessionId == currentSessionId) list.Add(r.Id);
            list.Sort();
            return list;
        }
    }
}
````

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/LogSampleRules.cs.meta`:

````text
fileFormatVersion: 2
guid: afd44a130fd743dfbe7c1380906da2fb
````

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Server/LogSampleRulesTests.cs`:

````csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Server/LogSampleRulesTests.cs
// 예시 대화 파일(-logsample — 설명서 그림 log.png 무인 촬영, 캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획)의 앞뒤 맞추기와 지금 대화의 행 차례.
// EN: Checks and row order for the -logsample example-conversation file.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using NUnit.Framework;

namespace OpenMascotAI.Server.Protocol.Tests
{
    public class LogSampleRulesTests
    {
        static List<SessionEntry> Sessions(params int[] ids)
        {
            var list = new List<SessionEntry>();
            foreach (var id in ids) list.Add(new SessionEntry { Id = id, Title = "t" + id, UpdatedAt = "2026-10-24 21:00:00" });
            return list;
        }

        static List<LogSampleRow> Rows(params (int id, int session)[] rows)
        {
            var list = new List<LogSampleRow>();
            foreach (var r in rows) list.Add(new LogSampleRow(r.id, r.session));
            return list;
        }

        [Test]
        public void Problem_IsNullForAConsistentSample()
        {
            Assert.That(LogSampleRules.Problem(Sessions(3, 2, 1), 3, Rows((31, 3), (32, 3), (21, 2))), Is.Null);
        }

        [Test]
        public void Problem_NamesWhatIsWrong()
        {
            Assert.That(LogSampleRules.Problem(Sessions(), 1, Rows((1, 1))), Is.Not.Null, "대화 목록이 비었다");
            Assert.That(LogSampleRules.Problem(Sessions(1, 1), 1, Rows((1, 1))), Is.Not.Null, "대화 id가 겹친다");
            Assert.That(LogSampleRules.Problem(Sessions(0), 0, Rows((1, 0))), Is.Not.Null, "대화 id가 양수가 아니다");
            Assert.That(LogSampleRules.Problem(Sessions(1, 2), 5, Rows((1, 1))), Is.Not.Null, "지금 대화가 목록에 없다");
            Assert.That(LogSampleRules.Problem(Sessions(1), 1, Rows()), Is.Not.Null, "행이 없다");
            Assert.That(LogSampleRules.Problem(Sessions(1), 1, Rows((7, 1), (7, 1))), Is.Not.Null, "행 id가 겹친다");
            Assert.That(LogSampleRules.Problem(Sessions(1), 1, Rows((7, 1), (8, 9))), Is.Not.Null, "목록에 없는 대화의 행");
            Assert.That(LogSampleRules.Problem(Sessions(1, 2), 1, Rows((7, 2))), Is.Not.Null, "지금 대화의 행이 없다");
            Assert.That(LogSampleRules.Problem(null, 1, null), Is.Not.Null);
        }

        [Test]
        public void Problem_CapsTheSampleSize()
        {
            var many = new List<LogSampleRow>();
            for (int i = 1; i <= LogSampleRules.MaxRows + 1; i++) many.Add(new LogSampleRow(i, 1));
            Assert.That(LogSampleRules.Problem(Sessions(1), 1, many), Is.Not.Null, "행이 상한을 넘는다");
            var ids = new int[LogSampleRules.MaxSessions + 1];
            for (int i = 0; i < ids.Length; i++) ids[i] = i + 1;
            Assert.That(LogSampleRules.Problem(Sessions(ids), 1, Rows((1, 1))), Is.Not.Null, "대화가 상한을 넘는다");
        }

        [Test]
        public void CurrentRowIds_KeepsTheCurrentSessionOldestFirst()
        {
            Assert.That(LogSampleRules.CurrentRowIds(Rows((33, 3), (21, 2), (31, 3), (32, 3)), 3), Is.EqualTo(new[] { 31, 32, 33 }));
            Assert.That(LogSampleRules.CurrentRowIds(Rows((21, 2)), 3), Is.Empty);
            Assert.That(LogSampleRules.CurrentRowIds(null, 3), Is.Empty);
        }
    }
}
````

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Server/LogSampleRulesTests.cs.meta`:

````text
fileFormatVersion: 2
guid: 5cfd701c1ae1417dab6fdc9a4e56195f
````

자비스 확인 미리보기의 요청(`Jarvis` 어셈블리 — `Settings`·`Localization`을 참조한다; 테스트 어셈블리 `Jarvis.Tests`는 `Jarvis`·`Settings`를 참조한다):

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/JarvisConfirmPreview.cs`:

````csharp
// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/JarvisConfirmPreview.cs
// 자비스 확인 창 미리보기의 요청(-jarvisconfirmpreview — 설명서 그림 jarvis-confirm.png 무인 촬영, 캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획) — 실제 디스패처가 전원 동작 sleep을
// 물을 때와 같은 제목·문장·위험 그룹·[네, 다시 묻지 않기] 여부(JarvisDispatcher.BuildConfirmMessage·JarvisConfirmAllow.CanRememberGroup)로 만든다.
// 도구를 부르지 않는다 — 띄우고 닫는 것은 JarvisHost.ShowConfirmPreview·HideConfirmPreview(부르는 곳: GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs).
// EN: Builds the confirm request shown by the -jarvisconfirmpreview screenshot flag — the same request the dispatcher builds for power "sleep".
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis
{
    /// <summary>자비스 확인 창 미리보기의 요청 — 전원 동작 sleep(실제 확인과 같은 글).</summary>
    public static class JarvisConfirmPreview
    {
        /// <summary>미리보기가 묻는 도구와 동작 — 전원 동작 '절전'(미리보기는 실행하지 않는다).</summary>
        public const string PowerTool = "power", SleepAction = "sleep";

        /// <summary>
        /// 실제 디스패처와 같은 꼴의 확인 요청 — 제목 '정말 할까요?', 문장 BuildConfirmMessage("power", action=sleep), 위험 그룹 Power, 대기 시간은 받은 값(설정값),
        /// [네, 다시 묻지 않기]는 설정이 켜져 있고 그 그룹을 기억할 수 있을 때만(전원 동작은 기억하지 않는다 — 늘 두 버튼).
        /// </summary>
        public static ConfirmRequest PowerSleep(int waitSec, bool confirmRemember)
        {
            var args = new ToolArgs(new Dictionary<string, object> { ["action"] = SleepAction });
            string group = JarvisRiskGroups.Power;
            return new ConfirmRequest
            {
                ToolName = PowerTool,
                Title = Loc.T("정말 할까요?"),
                Message = JarvisDispatcher.BuildConfirmMessage(PowerTool, args, group),
                Group = group,
                WaitSec = waitSec,
                CanRemember = confirmRemember && JarvisConfirmAllow.CanRememberGroup(group),
            };
        }
    }
}
````

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/JarvisConfirmPreview.cs.meta`:

````text
fileFormatVersion: 2
guid: 24724eaafaba40c7b845dfd0e1b3dbb7
````

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/JarvisConfirmPreviewTests.cs`:

````csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Jarvis/JarvisConfirmPreviewTests.cs
// 자비스 확인 창 미리보기(-jarvisconfirmpreview — 설명서 그림 jarvis-confirm.png 무인 촬영, 캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획)의 요청 — 실제 전원 동작 확인과 같은 글·그룹·버튼 수.
// EN: The -jarvisconfirmpreview request matches the dispatcher's power "sleep" confirm (text, group, no "don't ask again").
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tests
{
    public class JarvisConfirmPreviewTests
    {
        [Test]
        public void PowerSleep_IsTheSameRequestTheDispatcherBuilds()
        {
            var req = JarvisConfirmPreview.PowerSleep(30, confirmRemember: true);
            Assert.That(req.ToolName, Is.EqualTo("power"));
            Assert.That(req.Title, Is.EqualTo("정말 할까요?"));
            Assert.That(req.Message, Is.EqualTo("컴퓨터를 절전 모드로 바꿀까요?"), "C8 결정 G5 — 원시 값('sleep')이 아니라 사람 말");
            Assert.That(req.Message, Is.EqualTo(JarvisDispatcher.BuildConfirmMessage("power", new ToolArgs(new System.Collections.Generic.Dictionary<string, object> { ["action"] = "sleep" }), JarvisRiskGroups.Power)));
            Assert.That(req.Group, Is.EqualTo(JarvisRiskGroups.Power));
            Assert.That(req.WaitSec, Is.EqualTo(30));
            Assert.That(req.Detail, Is.Null);
        }

        [Test]
        public void PowerSleep_NeverOffersDontAskAgain()
        {
            // 전원 동작은 기억하지 않는다(JarvisConfirmAllow.CanRememberGroup) — 설정이 켜져 있어도 [아니오]·[네] 두 버튼
            Assert.That(JarvisConfirmPreview.PowerSleep(30, confirmRemember: true).CanRemember, Is.False);
            Assert.That(JarvisConfirmPreview.PowerSleep(45, confirmRemember: false).CanRemember, Is.False);
        }
    }
}
````

새 파일 `OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/JarvisConfirmPreviewTests.cs.meta`:

````text
fileFormatVersion: 2
guid: 7f602770889740e0aae17ce8aade488c
````

- [ ] **Step 3: 대화 기록 창 — 예시 모드와 서버로 가는 길 막기**

새 조각(파일 클래스 `LogSampleFile`은 `JsonUtility`가 읽도록 `[Serializable]`·공개 필드 — 칸 이름은 서버 응답 그대로):

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Sample.cs`:

````csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/Log/LogController.Sample.cs
// LogController의 예시 대화 조각(-logsample — 설명서 그림 log.png 무인 촬영, 캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획) — 예시 대화 파일(JSON — 서버 session_list_result·
// log_query_result와 같은 칸 이름)을 읽어 왼쪽 대화 목록과 말풍선을 서버에 묻지 않고 그린다. 예시로 그리는 동안(_sampleMode)에는 재조회·푸시·세션 요청·
// 삭제가 서버로 가지 않는다(LoadFromServer·LoadSessions·AppendLog·SwitchSession·새 대화·이름 바꾸기·삭제가 맨 앞에서 SampleBlocks를 본다). 창을 닫으면
// 끝난다(OnLogs). 아무것도 저장하지 않는다. 앞뒤 맞추기는 Server.Protocol.LogSampleRules(EditMode 테스트), 부르는 곳은 GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.
// EN: Example-conversation partial of LogController — renders the session list and bubbles from a JSON file without asking the server
//     (screenshot flag -logsample); while it is on, reloads, pushes, session requests and deletions do not reach the server.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using OpenMascotAI.Server;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.GUI.Log
{
    /// <summary>예시 대화 파일 — 서버 응답과 같은 칸 이름(JsonUtility). window_start_log_id가 0이면 대화 경계선을 그리지 않는다.</summary>
    [Serializable]
    public sealed class LogSampleFile
    {
        public int current_session_id;
        public List<SessionData> sessions;
        public List<LogData> logs;
        public int window_start_log_id;
    }

    /// <summary>LogController의 예시 대화 부분(partial).</summary>
    public partial class LogController
    {
        /// <summary>예시 대화로 그리는 중 — 서버 재조회·푸시·세션 요청·삭제를 하지 않는다(창을 닫으면 false).</summary>
        private bool _sampleMode;

        /// <summary>
        /// 예시 대화 파일로 창을 연다(이미 열려 있으면 그 자리에서 다시 그린다) — 서버에 아무것도 보내지 않고 저장하지 않는다. 파일을 못 읽거나 앞뒤가 맞지 않으면
        /// 그리지 않고 false(까닭은 로그 한 줄). 대화 목록은 서버와 같은 차례(SessionListView.Sort), 말풍선은 지금 대화의 행만 오래된 것부터.
        /// </summary>
        public bool ShowSample(string path)
        {
            LogSampleFile file;
            try { file = JsonUtility.FromJson<LogSampleFile>(File.ReadAllText(path)); }
            catch (Exception e) { Debug.LogWarning("[LogController] -logsample — 예시 파일을 읽지 못함: " + e.Message); return false; }
            if (file == null || file.sessions == null || file.logs == null)
            { Debug.LogWarning("[LogController] -logsample — 예시 파일에 sessions·logs가 없음"); return false; }

            var sessions = new List<SessionEntry>();
            foreach (var s in file.sessions)
                if (s != null) sessions.Add(new SessionEntry { Id = s.id, Title = s.title, CreatedAt = s.created_at, UpdatedAt = s.updated_at, Count = s.count });
            var rows = new List<LogSampleRow>();
            var byId = new Dictionary<int, LogData>();
            foreach (var l in file.logs)
            {
                if (l == null) continue;
                rows.Add(new LogSampleRow(l.id, l.session_id));
                byId[l.id] = l;
            }
            var problem = LogSampleRules.Problem(sessions, file.current_session_id, rows);
            if (problem != null) { Debug.LogWarning("[LogController] -logsample — 예시 파일이 맞지 않음: " + problem); return false; }

            _sampleMode = true;
            ++_loadSeq;   // 그 전에 보낸 log_query의 늦은 응답이 예시를 덮지 않게(LoadFromServer와 같은 버리기)
            if (!_logsOpen)
            {
                // OnLogs의 여는 길에서 서버에 묻는 것(LoadFromServer·LoadSessions)과 캐릭터 동작만 뺐다
                _logsOpen = true;
                _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LOGPanel].SetActive(true);
                _settingController.PauseVoiceForWindow();
                _settingController.CheckDimmer();
            }
            ResetSessionPane();   // 이름 바꾸기·판정 상태와 행을 비운다(늦은 session_list 응답도 버린다)
            _sessions.AddRange(SessionListView.Sort(sessions));
            _currentSessionId = file.current_session_id;
            RenderSessionRows();

            DeleteAllprefabs();
            _pendingAppends.Clear();
            _truncated = false;
            _windowStart = file.window_start_log_id > 0 ? file.window_start_log_id : (int?)null;
            _lastLogData = new List<LogData>();
            foreach (var id in LogSampleRules.CurrentRowIds(rows, file.current_session_id)) _lastLogData.Add(byId[id]);
            ShowEmptyHint(null);
            _createPrefabsCoroutine = StartCoroutine(CreatePrefabsRoutine(_lastLogData));
            GameManager.Instance?.ClickThrough?.RequestReevaluate();
            Debug.Log($"[LogController] -logsample — 예시 대화 {sessions.Count}개·말풍선 행 {_lastLogData.Count}개(서버에 묻지 않는다)");
            return true;
        }

        /// <summary>예시 대화로 그리는 중이면 true와 로그 한 줄 — 서버로 가는 길(재조회·푸시·세션 요청·삭제)이 맨 앞에서 부른다.</summary>
        private bool SampleBlocks(string what)
        {
            if (!_sampleMode) return false;
            Debug.Log("[LogController] -logsample — 예시 대화라 서버에 보내지 않음: " + what);
            return true;
        }
    }
}
````

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Sample.cs.meta`:

````text
fileFormatVersion: 2
guid: a89f96fe1c5b4c7d8e0de86e3444a036
````

서버로 가는 길마다 맨 앞에서 `SampleBlocks`를 본다(예시 모드가 아니면 아무것도 하지 않는다 — 평소 동작 그대로), 창을 닫으면 예시 모드가 끝난다:

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.cs` — «_pendingAppends.Clear();»:

바꾸기 전:
````csharp
                _pendingAppends.Clear();
````
바꾼 뒤:
````csharp
                _pendingAppends.Clear();
                _sampleMode = false;   // 예시 대화(-logsample)는 창을 닫으면 끝난다 — 다시 열면 서버에서 받는다(캐릭터 앱 C10)
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Live.cs` — «private void LoadFromServer()»:

바꾸기 전:
````csharp
        private void LoadFromServer()
        {
````
바꾼 뒤:
````csharp
        private void LoadFromServer()
        {
            if (SampleBlocks("log_query")) return;   // 예시 대화로 그리는 중(-logsample — LogController.Sample)
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Live.cs` — «if (!_logsOpen || log == null) return;»:

바꾸기 전:
````csharp
            if (!_logsOpen || log == null) return;
````
바꾼 뒤:
````csharp
            if (!_logsOpen || log == null) return;
            if (SampleBlocks("log_added")) return;   // 예시 대화 위에 실제 대화를 붙이지 않는다
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Sessions.cs` — «private void LoadSessions()»:

바꾸기 전:
````csharp
        private void LoadSessions()
        {
````
바꾼 뒤:
````csharp
        private void LoadSessions()
        {
            if (SampleBlocks("session_list")) return;   // 예시 대화로 그리는 중(-logsample — LogController.Sample)
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Sessions.cs` — «private bool RefuseIfServerBusy()»:

바꾸기 전:
````csharp
        private bool RefuseIfServerBusy()
        {
````
바꾼 뒤:
````csharp
        private bool RefuseIfServerBusy()
        {
            if (SampleBlocks("session_switch·rename·delete")) return true;   // 예시 대화의 세션은 서버에 없다(-logsample)
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Sessions.cs` — «private void BeginNewConversationFromPane()»:

바꾸기 전:
````csharp
        private void BeginNewConversationFromPane()
        {
````
바꾼 뒤:
````csharp
        private void BeginNewConversationFromPane()
        {
            if (SampleBlocks("new_conversation")) return;   // 예시 대화로 그리는 중(-logsample)
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Deletion.cs` — «if (logID <= 0) return;»:

바꾸기 전:
````csharp
            if (logID <= 0) return;
````
바꾼 뒤:
````csharp
            if (logID <= 0) return;
            if (SampleBlocks("delete_log")) return;   // 예시 대화의 행은 서버에 없다(-logsample)
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Deletion.cs` — «if (action != LogDeleteAction.DeleteAll) ret…»:

바꾸기 전:
````csharp
            if (action != LogDeleteAction.DeleteAll) return;   // 앞에서 처리하지 않은 모드가 전체 삭제로 흘러들지 않게
````
바꾼 뒤:
````csharp
            if (action != LogDeleteAction.DeleteAll) return;   // 앞에서 처리하지 않은 모드가 전체 삭제로 흘러들지 않게
            if (SampleBlocks("delete_all")) return;   // 예시 대화로 그리는 중에는 실제 기록을 지우지 않는다(-logsample)
````

- [ ] **Step 4: 잠금 화면 미리보기**

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/LockController.Preview.cs`:

````csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/Lock/LockController.Preview.cs
// LockController의 미리보기 조각(-lockpreview — 설명서 그림 lock-screen.png 무인 촬영, 캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획) — 잠금 상태(Lock.lockingOn)·settings.json·
// 녹음·다른 창은 그대로 두고 잠금 화면(잠금 카드 — 안내·비밀번호 칸·[확인]·[비밀번호를 잊었나요?])만 보였다가 숨긴다. 이미 잠겨 있으면 아무것도 하지 않는다.
// 부르는 곳: GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs(-lockpreview).
// EN: Lock-screen preview partial — shows the lock card without locking (no state, saving, mic or window changes) and hides it again.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using OpenMascotAI.GUI.Window;

namespace OpenMascotAI.GUI.Lock
{
    /// <summary>LockController의 잠금 화면 미리보기 부분(partial).</summary>
    public partial class LockController
    {
        /// <summary>미리보기로 보이는 중(잠금이 아니다) — HidePreview가 이것만 숨긴다.</summary>
        bool _previewing;

        /// <summary>
        /// 잠금 화면만 보인다(잠그지 않는다 — Lock.lockingOn·settings.json·녹음·설정 창은 그대로). 일반 잠금 글(LockText.Locked)과 잠금 본문 보기로 맞추고,
        /// 비밀번호 칸에 포커스를 주지 않는다(입력기를 잡지 않게). 잠금 카드(LockPanel/LockCard)를 돌려준다 — 이미 잠겨 있거나 카드가 없으면 null.
        /// </summary>
        public RectTransform ShowPreview()
        {
            if (Lock.lockingOn) return null;
            var lockPanel = _panelManager != null ? _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LockPanel] : null;
            var card = lockPanel != null ? lockPanel.transform.Find("LockCard") as RectTransform : null;
            if (card == null) return null;
            _previewing = true;
            ShowLockView();                      // 복구 확인 보기가 남아 있지 않게(Recovery 조각)
            UpdateLockToggleMessage(false);      // 일반 잠금 글
            SetActiveSafe(unlockAnnouncementObject, false);
            lockPanel.SetActive(true);
            if (lockPanel.TryGetComponent(out WindowAnimator anim)) anim.Show();
            return card;
        }

        /// <summary>미리보기를 숨긴다 — 미리보기로 보인 것이고 그사이 실제로 잠기지 않았을 때만(잠금 해제와 같은 사라지기).</summary>
        public void HidePreview()
        {
            if (!_previewing) return;
            _previewing = false;
            if (Lock.lockingOn) return;
            var lockPanel = _panelManager != null ? _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LockPanel] : null;
            if (lockPanel == null) return;
            if (lockPanel.TryGetComponent(out WindowAnimator anim)) anim.Hide();
            else lockPanel.SetActive(false);
        }
    }
}
````

새 파일 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/LockController.Preview.cs.meta`:

````text
fileFormatVersion: 2
guid: 1c52ab621aab4758aae41c434e2ed532
````

- [ ] **Step 5: 자비스 확인 창 미리보기**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisConfirmPanel.cs` — «public string PendingGroup => _req?.Group;»:

바꾸기 전:
````csharp
        public string PendingGroup => _req?.Group;
````
바꾼 뒤:
````csharp
        public string PendingGroup => _req?.Group;

        /// <summary>확인 카드(복제본의 Alert — 디머를 뺀 카드) — 미리보기가 그 사각형을 로그로 남긴다(-jarvisconfirmpreview, 캐릭터 앱 C10). 패널이 없으면 null.</summary>
        public RectTransform Card => _popup != null ? _popup.Find("Alert") as RectTransform : null;

        /// <summary>지금 떠 있는 확인이 req인가 — 미리보기를 닫을 때 그사이 들어온 다른 확인을 닫지 않게 본다.</summary>
        public bool IsShowing(ConfirmRequest req) => _open && req != null && ReferenceEquals(_req, req);
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Confirm.cs` — «_ = ConfirmWatchdog(tcs, req, Mathf.Max(1, r…»:

바꾸기 전:
````csharp
            _ = ConfirmWatchdog(tcs, req, Mathf.Max(1, req.WaitSec), ct);
            return tcs.Task;
        }

        /// <summary>
````
바꾼 뒤:
````csharp
            _ = ConfirmWatchdog(tcs, req, Mathf.Max(1, req.WaitSec), ct);
            return tcs.Task;
        }

        /// <summary>
        /// 확인 창 미리보기(-jarvisconfirmpreview — 설명서 그림 jarvis-confirm.png 무인 촬영, 캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획) — req를 도구 없이 띄우고 그 카드를
        /// 돌려준다(메인스레드). 답은 버린다 — 기다리는 도구가 없고, 일시 상태 글·마이크도 건드리지 않는다. 패널이 없거나 다른 확인이 떠 있으면(진짜 확인을 닫지 않게) null.
        /// </summary>
        public RectTransform ShowConfirmPreview(ConfirmRequest req)
        {
            if (!_confirmAvailable || _shutdown || _confirm == null || _confirm.IsOpen || req == null) return null;
            _confirm.Show(req, _ => { });
            return _confirm.Card;
        }

        /// <summary>미리보기로 띄운 확인 창을 닫는다(아니오 — 콜백은 비어 있다). 그사이 다른 확인으로 바뀌었으면 건드리지 않는다.</summary>
        public void HideConfirmPreview(ConfirmRequest req)
        {
            if (_confirm != null && _confirm.IsShowing(req)) _confirm.Answer(false);
        }

        /// <summary>
````

- [ ] **Step 6: 설치(지연·사각형·글 쏟기)**

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — «// "[DebugArgs] -contextmenu shown rect=…"를 …»:

바꾸기 전:
````csharp
// "[DebugArgs] -contextmenu shown rect=…"를 남기고 hold초(기본 3) 뒤 닫는다 — 아무것도 누르지 않는다(-uitextdump면 "contextmenu"로 글도).
````
바꾼 뒤:
````csharp
// "[DebugArgs] -contextmenu shown rect=…"를 남기고 hold초(기본 3) 뒤 닫는다 — 아무것도 누르지 않는다(-uitextdump면 "contextmenu"로 글도).
// -logsample <파일> [-logsampledelay <초>] [-logsamplesettle <초>]·-lockpreview [-lockpreviewdelay <초>] [-lockpreviewhold <초>]·-jarvisconfirmpreview
// [-jarvisconfirmpreviewdelay <초>] [-jarvisconfirmpreviewhold <초>](캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획 — 설명서 그림 log.png·lock-screen.png·jarvis-confirm.png): 대화 기록 창을
// 예시 대화 파일로 열고(서버에 묻지 않는다), 잠금 화면을 잠그지 않고 보이고, 자비스 확인 창 하나를 도구 없이 띄워 각각 "[DebugArgs] -<이름> shown rect=…"를 남긴다 —
// 아무것도 누르지 않고 저장하지 않는다(-uitextdump면 "log"·"lock"·"jarvisconfirm"으로 글도).
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — «/// <summary>UiRuntimeBootstrap의 진단 인자 부분(pa…»:

바꾸기 전:
````csharp
    /// <summary>UiRuntimeBootstrap의 진단 인자 부분(partial) — -settingstab·-logwindow·-mappingwindow·-characteralert·-confirmpreview·-contextmenu·-hangulbreak·-uitextdump.</summary>
````
바꾼 뒤:
````csharp
    /// <summary>UiRuntimeBootstrap의 진단 인자 부분(partial) — -settingstab·-logwindow·-mappingwindow·-characteralert·-confirmpreview·-contextmenu·-hangulbreak·-uitextdump·-logsample·-lockpreview·-jarvisconfirmpreview.</summary>
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs` — «OpenMascotAI.GUI.Widgets.ContextMenu.Close()…»:

바꾸기 전:
````csharp
            OpenMascotAI.GUI.Widgets.ContextMenu.Close();
````
바꾼 뒤:
````csharp
            OpenMascotAI.GUI.Widgets.ContextMenu.Close();
        }

        /// <summary>
        /// 명령행에 -logsample &lt;파일&gt;이 있으면 지연(-logsampledelay, 기본 8초) 뒤 대화 기록 창을 예시 대화 파일로 열고(LogController.ShowSample — 서버에 묻지 않는다)
        /// settle초(-logsamplesettle, 기본 3초 — 말풍선이 그려질 시간) 뒤 "[DebugArgs] -logsample shown rect=…"를 남긴다(-uitextdump면 "log"로 글도 — 대화 내용·목록은
        /// 사용자 데이터 표지로 빠진다). 창은 열어 둔다(바깥 촬영이 사각형을 찍는다). 설명서 그림 log.png 무인 촬영용(캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획). 없으면 아무것도 하지 않는다.
        /// </summary>
        static void InstallDebugLogSample(GameManager gm, InstallContext ctx)
        {
            var args = Environment.GetCommandLineArgs();
            var path = UiDebugArgs.LogSamplePath(args);
            if (path == null) return;
            if (gm == null || gm.LogController == null || ctx.LogRt == null)
            { Debug.LogWarning("[DebugArgs] -logsample — 대화 기록 창 없음"); return; }
            gm.StartCoroutine(ShowLogSample(gm.LogController, ctx.LogRt, path, ArgFloat(args, "-logsampledelay", 8f), ArgFloat(args, "-logsamplesettle", 3f)));
        }

        /// <summary>delay초 뒤 예시 대화로 창을 열고 settle초 뒤 사각형·글을 남긴다.</summary>
        static IEnumerator ShowLogSample(OpenMascotAI.GUI.Log.LogController log, RectTransform logRt, string path, float delay, float settle)
        {
            yield return new WaitForSecondsRealtime(delay);
            if (log == null || !log.ShowSample(path)) { Debug.LogWarning("[DebugArgs] -logsample — 예시 대화를 그리지 못함(위 줄)"); yield break; }
            yield return new WaitForSecondsRealtime(settle);
            Debug.Log($"[DebugArgs] -logsample shown rect={ScreenRectOf(logRt)}");
            Localize.UiTextDump.Collect("log", logRt);   // -uitextdump가 있을 때만
        }

        /// <summary>
        /// 명령행에 -lockpreview가 있으면 지연(-lockpreviewdelay, 기본 8초) 뒤 잠금 화면을 잠그지 않고 보이고(LockController.ShowPreview — 잠금 상태·저장값·녹음 그대로),
        /// 나타나기가 끝난 뒤 잠금 카드의 사각형 "[DebugArgs] -lockpreview shown rect=…"를 남긴 다음(-uitextdump면 "lock"으로 글도) hold초(-lockpreviewhold, 기본 3초) 뒤 숨긴다 —
        /// 아무것도 누르지 않는다. 설명서 그림 lock-screen.png 무인 촬영용(캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획). 없으면 아무것도 하지 않는다.
        /// </summary>
        static void InstallDebugLockPreview(GameManager gm, InstallContext ctx)
        {
            var args = Environment.GetCommandLineArgs();
            if (!UiDebugArgs.LockPreview(args)) return;
            var lockCtrl = ctx.LockCtrl != null ? ctx.LockCtrl : (gm != null ? gm.LockController : null);
            if (gm == null || lockCtrl == null) { Debug.LogWarning("[DebugArgs] -lockpreview — 잠금 컨트롤러 없음"); return; }
            gm.StartCoroutine(ShowLockPreview(lockCtrl, ArgFloat(args, "-lockpreviewdelay", 8f), ArgFloat(args, "-lockpreviewhold", 3f)));
        }

        /// <summary>delay초 뒤 잠금 화면을 보이고 나타나기가 끝난 뒤 사각형·글을 남긴 다음 hold초 뒤 숨긴다.</summary>
        static IEnumerator ShowLockPreview(OpenMascotAI.GUI.Lock.LockController lockCtrl, float delay, float hold)
        {
            yield return new WaitForSecondsRealtime(delay);
            var card = lockCtrl != null ? lockCtrl.ShowPreview() : null;
            if (card == null) { Debug.LogWarning("[DebugArgs] -lockpreview — 잠금 카드 없음(이미 잠겨 있거나 카드가 없다)"); yield break; }
            yield return new WaitForSecondsRealtime(Layout.UiTheme.WindowShowDuration + 0.75f);   // 반쯤 투명한 판이 찍히지 않게
            Debug.Log($"[DebugArgs] -lockpreview shown rect={ScreenRectOf(card)}");
            Localize.UiTextDump.Collect("lock", card);   // -uitextdump가 있을 때만
            yield return new WaitForSecondsRealtime(hold);
            lockCtrl.HidePreview();
        }

        /// <summary>
        /// 명령행에 -jarvisconfirmpreview가 있으면 지연(-jarvisconfirmpreviewdelay, 기본 8초) 뒤 자비스 확인 창을 전원 동작 sleep 요청(Jarvis/JarvisConfirmPreview — 실제 확인과
        /// 같은 글)으로 띄우고(JarvisHost.ShowConfirmPreview — 도구를 부르지 않는다) 1초 뒤 카드 사각형 "[DebugArgs] -jarvisconfirmpreview shown rect=…"를 남긴 다음
        /// (-uitextdump면 "jarvisconfirm"으로 글도) hold초(-jarvisconfirmpreviewhold, 기본 3초) 뒤 닫는다 — 아무것도 누르지 않는다. 설명서 그림 jarvis-confirm.png 무인 촬영용
        /// (캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획). 없으면 아무것도 하지 않는다.
        /// </summary>
        static void InstallDebugJarvisConfirmPreview(GameManager gm)
        {
            var args = Environment.GetCommandLineArgs();
            if (!UiDebugArgs.JarvisConfirmPreview(args)) return;
            if (gm == null || gm.JarvisHost == null) { Debug.LogWarning("[DebugArgs] -jarvisconfirmpreview — 자비스 호스트 없음"); return; }
            gm.StartCoroutine(ShowJarvisConfirmPreview(gm.JarvisHost, ArgFloat(args, "-jarvisconfirmpreviewdelay", 8f), ArgFloat(args, "-jarvisconfirmpreviewhold", 3f)));
        }

        /// <summary>delay초 뒤 확인 창을 띄우고 1초 뒤 사각형·글을 남긴 다음 hold초 뒤 닫는다(답은 버린다).</summary>
        static IEnumerator ShowJarvisConfirmPreview(OpenMascotAI.JarvisHost.JarvisHost host, float delay, float hold)
        {
            yield return new WaitForSecondsRealtime(delay);
            var settings = host != null ? host.Settings : null;
            var req = OpenMascotAI.Jarvis.JarvisConfirmPreview.PowerSleep(settings != null ? settings.confirmWaitSec : 30, settings != null && settings.confirmRemember);
            var card = host != null ? host.ShowConfirmPreview(req) : null;
            if (card == null) { Debug.LogWarning("[DebugArgs] -jarvisconfirmpreview — 확인 창 없음(패널이 없거나 다른 확인이 떠 있다)"); yield break; }
            yield return new WaitForSecondsRealtime(1f);
            Debug.Log($"[DebugArgs] -jarvisconfirmpreview shown rect={ScreenRectOf(card)}");
            Localize.UiTextDump.Collect("jarvisconfirm", card);   // -uitextdump가 있을 때만
            yield return new WaitForSecondsRealtime(hold);
            host.HideConfirmPreview(req);   // 그사이 다른 확인으로 바뀌었으면 그대로 둔다
````

편집 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs` — «InstallDebugContextMenu(gm, ctx);   // -cont…»:

바꾸기 전:
````csharp
            InstallDebugContextMenu(gm, ctx);   // -contextmenu — 캐릭터 우클릭 메뉴를 띄워 무인 촬영·글 쏟기(누르지 않는다, 인자 없으면 무동작, 캐릭터 앱 C7·C8)
````
바꾼 뒤:
````csharp
            InstallDebugContextMenu(gm, ctx);   // -contextmenu — 캐릭터 우클릭 메뉴를 띄워 무인 촬영·글 쏟기(누르지 않는다, 인자 없으면 무동작, 캐릭터 앱 C7·C8)
            // 설명서 그림 무인 촬영용 검사 인자 셋(캐릭터 앱 C10) — 서버에 보내지도 저장하지도 누르지도 않는다, 인자 없으면 무동작
            InstallDebugLogSample(gm, ctx);   // -logsample <파일> — 대화 기록 창을 예시 대화로
            InstallDebugLockPreview(gm, ctx);   // -lockpreview — 잠그지 않고 잠금 화면만 보였다 숨긴다
            InstallDebugJarvisConfirmPreview(gm);   // -jarvisconfirmpreview — 자비스 확인 창 하나를 도구 없이 보였다 닫는다
````

- [ ] **Step 7: 번역 표·게이트·런타임 코드 규칙**

새 한국어는 `Debug.Log*` 줄(번역하지 않는 로그)과 `// loc-ignore` 줄(예시 파일이 맞지 않을 때의 까닭 — 로그용)뿐이고, 확인 창 제목은 있던 키 '정말 할까요?'다 — 번역 표가 바뀌지 않는다. C9의 런타임 코드 가드(`Layout/RuntimeCodeGuardTests` — 'GetComponent…() ??' 금지)는 새 코드에서도 지킨다(`TryGetComponent`).

```powershell
& $PY scripts/i18n/i18n_scan.py sync
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
Select-String -Path OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Sample.cs,OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/LockController.Preview.cs,OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Confirm.cs -Pattern 'GetComponent(InChildren|InParent)?\s*<[^>]+>\s*\([^()]*\)\s*\?\?'
git status --short
```

Expected: `client: +0 −0 → 1097개`, `web: +0 −0 → 1702개`, `pending 0개 · keep 71개`·`OK`, `위반 3건 · 기준치 0건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`, `Select-String`은 아무것도 찍지 않는다. `git status --short`는 위 Files의 22개(새 파일 12 — `.meta` 여섯 포함, `??` — 와 고친 파일 10 — 테스트 하나 포함)만 — `en.json`은 없다.

- [ ] **Step 8: 커밋**

커밋 메시지 `c10_t1_msg.txt`:

```text
feat(client): 설명서 그림 무인 촬영용 검사 인자 셋 — -logsample <파일>(대화 기록 창을 예시 대화 파일로 — 서버에 묻지 않고 그리는 예시 모드 LogController.Sample, 그동안 재조회·대화 목록·푸시·전환·이름 바꾸기·세션 삭제·새 대화·한 건·전체 삭제가 서버로 가지 않는다, 창을 닫으면 끝, 앞뒤 맞추기 Server/Protocol/LogSampleRules), -lockpreview(잠그지 않고 잠금 카드만 보였다 숨긴다 — LockController.Preview, 잠금 상태·저장·녹음 그대로), -jarvisconfirmpreview(자비스 확인 창 하나를 실제 전원 동작 sleep 확인과 같은 요청으로 — Jarvis/JarvisConfirmPreview, JarvisHost.ShowConfirmPreview·HideConfirmPreview, 도구 없음·답 버림), 셋 다 저장하지 않고 아무것도 누르지 않으며 "[DebugArgs] -<인자> shown rect=…"와 글 쏟기를 남긴다(UiRuntimeBootstrap.DebugArgs), 인자 읽기 UiDebugArgs, EditMode(인자 읽기·예시 파일 규칙·미리보기 요청) — 캐릭터 앱 C10, 덩어리 3 M3C 그림 계획

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

```powershell
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/UiDebugArgs.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/UiDebugArgsTests.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/LogSampleRules.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/LogSampleRules.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Server/LogSampleRulesTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Server/LogSampleRulesTests.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/JarvisConfirmPreview.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/JarvisConfirmPreview.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/JarvisConfirmPreviewTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/JarvisConfirmPreviewTests.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Sample.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Sample.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Live.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Sessions.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Deletion.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/LockController.Preview.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Lock/LockController.Preview.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisConfirmPanel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.Confirm.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs
git status --short
git commit -F <스크래치>\c10_t1_msg.txt
```

Expected: `git status --short`가 비었다.

---

### Task 2: 촬영 도구 `scripts/docs/shoot_client.py`(캐릭터 앱 C10)

C9의 스크래치 도우미(`c9run.py` — 확인용 `settings.json`을 exe 옆에 쓰고, 띄우고, 로그의 `shown rect=` 줄마다 그 사각형만 잡고, 투명 창 검사)를 관리 패널 촬영 도구(`scripts/docs/shoot_server.py`)처럼 저장소 도구로 옮긴다(조정자 결정). 크기: 도구 369줄(순수 부분 — 촬영 묶음 표·제품 이름·거부 까닭·포트·확인용 설정·앱 인자·로그 줄·예시 대화·개인정보 모양 — 과 띄우고 찍는 부분), 테스트 172줄 12개(0.1초 — 앱을 띄우지 않는다). 한 번 다 찍는 데는 언어마다 앱 실행 여섯(묶음 — 실행마다 시작 화면 30초 + 검사 인자 지연)이라 한·영 열두 번, 15~20분쯤이다(Task 4). 스크래치 도우미로 두지 않은 까닭: 그림은 앞으로도 다시 찍고(관리 패널 쪽과 같다), 거부 규칙·예시 대화·그림 이름이 저장소 코드·그림 폴더와 어긋나지 않게 테스트로 묶어 두는 편이 싸다.

- **막는 것**(하나라도 걸리면 아무것도 띄우지 않는다): 빌드의 제품 이름(`<빌드>/OpenMascotAI_Data/app.info` 둘째 줄)이 확인용(`OpenMascotAI … Check` — 사용자 앱은 `OpenMascotAI`)이 아니다, 빌드 폴더 밖의 `OpenMascotAI.exe`가 켜져 있다(사용자의 캐릭터 앱 — 대신 끄지 않는다), 촬영 포트(47546·47994~47997)를 누가 듣고 있다.
- **찍는 법**: 확인용 `settings.json`을 빌드 폴더의 exe 옆에만 쓰고(서버 주소 비움·포트 47546·자비스·파일 색인·업데이트 확인 끔, 언어는 그 실행의 언어), 앱 인자로 언어(`-uilang`)·보기(`-uiview`)·글 쏟기(`-uitextdump` — 개인정보 검사용)·관리 패널 찾기 범위(`-panelports 47994-47997`)·내장 도움말(`-guidebuiltin` — 밖으로 나가지 않게)과 묶음의 검사 인자를 준다. 로그의 `[DebugArgs] … shown rect=` 줄 가운데 그 묶음의 표지만 그 사각형으로 잘라 `<출력>/<언어>/<그림 이름>.png`로 저장한다 — 시작 화면(`[IntroDump]`)은 저장하지 않는다(바탕화면이 함께 찍힌다). 아무것도 누르지 않는다.
- **촬영 묶음**(`RUNS` — 한 실행에 찍는 그림): `tabs`(기본 보기 — 캐릭터 위·아래, 자비스 위·아래(새 `settings-advanced` — 숨긴 값 알림 줄), 소리·마이크 위·아래, 서버 연결, 잠금, 업데이트 — 9장), `tabs-advanced`(고급 — 그래픽, 자비스 가운데, 일반 가운데 — 3장), `reset`(설정 초기화 확인 카드 — 1장), `menu-mapping`(우클릭 메뉴와 표정·모션 창 — 2장), `mapping-advanced`(고급 표정·모션 창 — 새 그림 1장), `previews`(검사 인자 셋 — 대화 기록 창·잠금 카드·자비스 확인 카드 3장, `--trial`이 이 묶음만 찍는다). 그림 이름은 설명서 그림 파일 이름 그대로 — 테스트가 그림 폴더(새 그림 둘 말고는 이미 있는 그림)와 대조한다.
- **예시 대화**(`-logsample` 파일): 실행마다 출력 폴더에 쓴다 — 대화 셋(제목은 관리 패널 그림의 대화 목록과 같은 `shoot_server.SESSION_SAMPLES`), 지금 대화는 '주말 계획'/'Weekend plans'(말풍선 두 쌍과 캐릭터가 먼저 건 말 한 줄 — 사람 말풍선 자리에 `화면이나 알림을 보고 먼저 말함`), 대화 내용은 관리 패널 예시와 같은 결(지수님·Jamie를 부르는 캐릭터), 시각은 찍는 때 기준 몇 분·하루·사흘 전. 실제 대화를 넣지 않는다.
- **개인정보 검사**: 실행이 끝나면 그 실행의 글 쏟기에서 계정 이름(밑줄을 '-'로 바꾼 꼴 포함 — 스크래치 폴더 이름의 꼴)·컴퓨터 이름·사용자 폴더 경로·IPv4 주소(127.0.0.1·0.0.0.0 빼고)를 찾아, 보이면 그 실행의 그림을 지우고 실패한다(값은 찍지 않는다 — 종류만). 글 쏟기가 비었어도 실패한다(검사를 못 했다). 장치 이름처럼 글 쏟기가 사용자 데이터로 빼는 글은 그림을 사람이 본다(Task 4 점검표).
- **투명 창 검사**: 띄우기 전과 첫 `[DebugArgs] … shown` 뒤 주 모니터의 거의 검은 비율(1/8로 줄여 센다 — 화면 그림은 저장하지 않는다)이 +0.25 이상 오르면 그 실행의 그림을 지우고 실패한다(투명 창이 깨지면 앱이 주 모니터를 검게 덮는다 — C9가 겪은 `boot.config`).

**Files:**
- Create: `scripts/docs/shoot_client.py`, `scripts/docs/test_shoot_client.py`

- [ ] **Step 1: 도구**

새 파일 `scripts/docs/shoot_client.py`:

````python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/docs/shoot_client.py
# 캐릭터 앱 스크린샷 무인 촬영 — 사용설명서(docs/manual)용(캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획).
#
# 확인용 빌드(Unity 제품 이름 'OpenMascotAI … Check' — 사용자 앱과 설정·데이터·레지스트리 자리가 갈린다)를 검사 인자로 띄우고, 앱이 로그에
# 남긴 "[DebugArgs] <인자> shown rect=x0,y0,x1,y1"(그 창의 화면 픽셀 사각형) 하나마다 그 사각형만 잘라 저장한다 — 창 밖 바탕화면은 찍지 않고,
# 바탕화면 위에 뜨는 시작 화면([IntroDump] 줄)은 저장하지 않는다. 아무것도 누르지 않는다(검사 인자가 창을 열고 닫는다).
# 촬영 묶음(RUNS)은 앱 실행 하나마다 찍는 그림들이다 — 그림 이름은 설명서의 캐릭터 앱 그림 파일 이름(docs/manual/<언어>/images/client/<이름>.png).
#
# 막는 것(refuse_reason — 하나라도 걸리면 아무것도 띄우지 않는다):
#   · 빌드의 제품 이름(<빌드>/OpenMascotAI_Data/app.info 둘째 줄)이 확인용('OpenMascotAI … Check')이 아니다 — 사용자 앱 이름이면 사용자 설정을 쓴다.
#   · 사용자의 캐릭터 앱이 켜져 있다(빌드 폴더 밖의 OpenMascotAI.exe) — 대신 끄지 않는다.
#   · 촬영 포트(서버 47546·관리 패널 47994~47997)를 누가 듣고 있다 — 사용자의 서버·관리 패널 포트(3545·3990~4009 등)와 M3P 문서 촬영 포트(3973)는
#     쓰지 않는다(test_shoot_client가 대조한다).
# 확인용 settings.json은 빌드 폴더의 exe 옆에만 쓴다 — 서버 주소 비움·포트 47546(아무도 듣지 않는다)·자비스·파일 색인·업데이트 확인 끔. 언어(-uilang)·
# 보기(-uiview)는 실행마다 인자로 준다(저장하지 않는다). 관리 패널 찾기는 -panelports 47994-47997, 도움말 글은 앱에 든 것(-guidebuiltin)이라 밖으로 나가지 않는다.
# 대화 기록 그림은 예시 대화(LOG_SAMPLES — 이름은 관리 패널 그림의 예시와 같은 루시아·하루·지수 / Lucia·Haru·Jamie, 대화 제목은 shoot_server.SESSION_SAMPLES)를
# 출력 폴더의 JSON으로 써서 -logsample로만 보인다 — 실제 대화를 넣지 않고, 서버에 보내지도 저장하지도 않는다.
# 개인정보: 실행마다 -uitextdump로 받은 창의 글에서 계정 이름(밑줄을 '-'로 바꾼 꼴 포함 — 스크래치 폴더 이름의 꼴)·컴퓨터 이름·사용자 폴더 경로·IPv4 주소
# (127.0.0.1 빼고)가 보이면 그 실행의 그림을 지우고 실패한다(find_leaks). 투명 창 검사: 띄우기 전과 첫 [DebugArgs] shown 뒤 주 모니터의 거의 검은 비율을
# 견준다(+0.25 이상이면 투명 창이 깨진 것 — 그 실행의 그림을 지운다. 화면 그림은 저장하지 않는다).
# 사용: python scripts/docs/shoot_client.py <빌드 폴더> <출력 폴더> [--lang ko|en|both] [--runs 이름,…] [--trial]
#   --trial  코드 확인용 — 검사 인자 셋(-logsample·-lockpreview·-jarvisconfirmpreview)의 묶음만
#   그림은 <출력 폴더>/<언어>/<그림 이름>.png — 설명서 폴더에 바로 쓰지 않는다(한 장씩 본 뒤 옮긴다)
# EN: Unattended screenshots of the character app for the manual. Launches a check build (product name 'OpenMascotAI … Check') with
#     debug flags, crops each logged window rect only, never presses anything. Refuses a non-check build, a running user app, or busy
#     scratch ports; writes the check settings.json next to the exe; shows only example conversations (-logsample); deletes a run's
#     shots if its text dump shows the account/computer name, a user folder path or an IPv4 address, or if the transparent window broke.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import json
import os
import re
import socket
import subprocess
import sys
import time
from datetime import datetime, timedelta
from pathlib import Path

from shoot_server import SESSION_SAMPLES, _utf8_stdout

REPO_ROOT = Path(__file__).resolve().parents[2]
CLIENT_IMAGES = {lang: REPO_ROOT / "docs" / "manual" / lang / "images" / "client" for lang in ("ko", "en")}
EXE_NAME = "OpenMascotAI.exe"
CHECK_PRODUCT = re.compile(r"OpenMascotAI(?: \S+)* Check")   # 확인용 빌드의 제품 이름(사용자 앱은 'OpenMascotAI')
SERVER_PORT = 47546                                        # 확인용 settings.json의 서버 포트 — 아무도 듣지 않는다
PANEL_PORTS = (47994, 47997)                               # -panelports — 관리 패널 찾기 범위
NEW_IMAGES = ("settings-advanced", "mapping-advanced")      # 설명서에 아직 없는 새 그림(그 밖의 이름은 이미 있는 그림을 다시 찍는다)
TIME_FORMAT = "%Y-%m-%d %H:%M:%S"                          # 서버가 쓰는 시각 꼴(로그·대화 목록 — 앱이 이 꼴로 읽는다)
BACKGROUND_EVENT_USER = "System:BackgroundEvent"           # 캐릭터가 먼저 건 말 행(Server/Protocol/ChatLogFilter.BackgroundEventUser)
SHOWN = re.compile(r"\[(DebugArgs|IntroDump|Handoff)\] (\S+)(?: (\S+))? shown rect=(-?\d+),(-?\d+),(-?\d+),(-?\d+)")
BLACK_MAX = 12      # 채널 최댓값이 이보다 작으면 '거의 검정'
BLACK_RISE = 0.25   # 띄우기 전보다 거의 검은 비율이 이만큼 이상 오르면 투명 창이 깨진 것으로 본다
COMMON_ARGS = ["-panelports", "%d-%d" % PANEL_PORTS, "-guidebuiltin"]

# 촬영 묶음 — 앱 실행 하나에 찍는 그림. view: -uiview, args: 검사 인자("<sample>"은 예시 대화 파일 경로로 바뀐다), shots: shown 표지 → 그림 이름.
# 표지 = 로그 줄의 인자 이름(앞 '-' 뺌) + 값이 있으면 '_' + 값("-settingstab Live2Db" → "settingstab_Live2Db"). 탭 이름 뒤 b는 맨 아래, m은 가운데로 굴린다.
RUNS = [
    {"name": "tabs", "view": "simple",
     "args": ["-settingstab", "Live2D,Live2Db,Jarvis,Jarvisb,Voice,Voiceb,Server,Lock,Update", "-settingstabdelay", "10", "-settingstabstep", "2.5"],
     "shots": {"settingstab_Live2D": "settings-character", "settingstab_Live2Db": "settings-character-2",
               "settingstab_Jarvis": "settings-jarvis", "settingstab_Jarvisb": "settings-advanced",
               "settingstab_Voice": "settings-sound", "settingstab_Voiceb": "settings-voice",
               "settingstab_Server": "settings-server", "settingstab_Lock": "settings-lock", "settingstab_Update": "settings-update"}},
    {"name": "tabs-advanced", "view": "advanced",
     "args": ["-settingstab", "Graphic,Jarvism,Etcm", "-settingstabdelay", "10", "-settingstabstep", "2.5"],
     "shots": {"settingstab_Graphic": "settings-graphics", "settingstab_Jarvism": "settings-jarvis-2", "settingstab_Etcm": "settings-etc"}},
    {"name": "reset", "view": "simple",
     "args": ["-confirmpreview", "reset", "-confirmpreviewdelay", "10", "-confirmpreviewstep", "3"],
     "shots": {"confirmpreview_reset": "settings-reset"}},
    {"name": "menu-mapping", "view": "simple",
     "args": ["-contextmenu", "-contextmenudelay", "10", "-mappingwindow", "-mappingwindowdelay", "16"],
     "shots": {"contextmenu": "context-menu", "mappingwindow": "mapping"}},
    {"name": "mapping-advanced", "view": "advanced",
     "args": ["-mappingwindow", "-mappingwindowdelay", "10"],
     "shots": {"mappingwindow": "mapping-advanced"}},
    {"name": "previews", "view": "simple", "trial": True,
     "args": ["-logsample", "<sample>", "-logsampledelay", "10", "-lockpreview", "-lockpreviewdelay", "18",
              "-jarvisconfirmpreview", "-jarvisconfirmpreviewdelay", "26"],
     "shots": {"logsample": "log", "lockpreview": "lock-screen", "jarvisconfirmpreview": "jarvis-confirm"}},
]

# 예시 대화(-logsample) — 언어별. 첫째가 지금 대화(오른쪽에 말풍선이 보인다), 나머지는 왼쪽 목록에만. 대화마다 (몇 분 전, 행 목록),
# 행 = (내 말, 캐릭터 말, 감정) — 내 말이 BACKGROUND_EVENT_USER면 캐릭터가 먼저 건 말(사람 말풍선 자리에 작은 안내). 대화 제목은 SESSION_SAMPLES 차례.
LOG_SAMPLES = {
    "ko": (
        (5, (("이번 주말에 뭐 하면 좋을까?", "날씨가 맑다면 공원 산책은 어때요? 돌아오는 길에 카페에 들러도 좋고요.", "happy"),
             ("좋다, 토요일 오후에 가 볼게.", "좋아요! 토요일 오후로 기억해 둘게요.", "happy"),
             (BACKGROUND_EVENT_USER, "지수님, 토요일 오후에는 구름이 조금 낀대요. 얇은 겉옷을 챙기면 좋겠어요.", "neutral"))),
        (24 * 60, (("저녁 뭐 먹지?", "어제는 면을 드셨으니 오늘은 따뜻한 국밥 어때요?", "neutral"),
                   ("국밥 좋다. 고마워!", "맛있게 드세요!", "happy"))),
        (3 * 24 * 60, (("다음 달에 바다 보러 가려고.", "멋져요! 바다가 보이는 숙소로 알아볼까요?", "happy"),
                       ("응, 준비물도 같이 정리해 줘.", "선크림, 모자, 여벌 옷부터 챙기세요.", "neutral"))),
    ),
    "en": (
        (5, (("What should I do this weekend?", "If it's sunny, how about a walk in the park? You could stop by a café on the way back.", "happy"),
             ("Sounds good, I'll go on Saturday afternoon.", "Great! I'll remember Saturday afternoon.", "happy"),
             (BACKGROUND_EVENT_USER, "Jamie, it looks a little cloudy on Saturday afternoon. A light jacket might be a good idea.", "neutral"))),
        (24 * 60, (("What should I have for dinner?", "You had noodles yesterday, so how about a warm soup tonight?", "neutral"),
                   ("Soup sounds great. Thanks!", "Enjoy your meal!", "happy"))),
        (3 * 24 * 60, (("I want to go and see the sea next month.", "Lovely! Shall I look for a place with a sea view?", "happy"),
                       ("Yes, and help me with a packing list.", "Start with sunscreen, a hat and a change of clothes.", "neutral"))),
    ),
}


def read_product(build: Path) -> str | None:
    """빌드의 제품 이름 — Unity가 쓰는 <빌드>/OpenMascotAI_Data/app.info의 둘째 줄(첫째 줄은 회사 이름). 없으면 None."""
    info = Path(build) / "OpenMascotAI_Data" / "app.info"
    try:
        lines = info.read_text(encoding="utf-8").splitlines()
    except OSError:
        return None
    return lines[1].strip() if len(lines) > 1 else None


def product_problem(product: str | None) -> str | None:
    """확인용 빌드가 아니면 까닭 한 줄(찍지 않는다), 맞으면 None."""
    if not product:
        return "빌드의 제품 이름을 읽지 못했다(OpenMascotAI_Data/app.info)"
    if not CHECK_PRODUCT.fullmatch(product):
        return "확인용 빌드가 아니다(제품 이름 %r — 'OpenMascotAI … Check'여야 한다)" % product
    return None


def refuse_reason(build: Path, product: str | None, running_exes: list[str], busy_ports: set[int]) -> str | None:
    """찍지 않을 까닭(없으면 None) — 확인용 빌드가 아님, 빌드 폴더 밖의 캐릭터 앱이 켜져 있음, 촬영 포트를 누가 씀."""
    problem = product_problem(product)
    if problem:
        return problem
    root = os.path.normcase(os.path.abspath(build))
    others = [p for p in running_exes if p and not os.path.normcase(os.path.abspath(p)).startswith(root + os.sep)]
    if others:
        return "사용자의 캐릭터 앱이 켜져 있다(빌드 폴더 밖의 %s %d개) — 잠시 꺼 달라고 한다(대신 끄지 않는다)" % (EXE_NAME, len(others))
    if busy_ports:
        return "촬영 포트를 다른 프로그램이 쓰고 있다: %s" % ", ".join(str(p) for p in sorted(busy_ports))
    return None


def scratch_ports() -> list[int]:
    """확인용 실행이 쓰는 포트 — 서버 하나와 관리 패널 찾기 범위."""
    return [SERVER_PORT] + list(range(PANEL_PORTS[0], PANEL_PORTS[1] + 1))


def settings_json(lang: str) -> dict:
    """확인용 settings.json(빌드 폴더의 exe 옆) — 서버 주소 비움(이 컴퓨터)·포트 47546, 자비스·파일 색인·업데이트 확인 끔, 언어는 그 실행의 언어.
    보기는 -uiview 인자로 준다('고급 설정 보기' 저장값은 끔)."""
    return {
        "version": 6,
        "server": {"ip": "", "port": str(SERVER_PORT), "accessToken": ""},
        "misc": {"uiLanguage": lang, "firstRunHintShown": True, "showAdvanced": False},
        "update": {"checkOnStartup": False},
        "jarvis": {"enabled": False, "fileIndexOn": False},
    }


def selected_runs(names: list[str] | None, trial: bool) -> list[dict]:
    """찍을 묶음 — --trial이면 검사 인자 셋의 묶음만, --runs면 그 이름들(모르는 이름은 ValueError), 아니면 전부."""
    if trial:
        return [r for r in RUNS if r.get("trial")]
    if not names:
        return list(RUNS)
    known = {r["name"]: r for r in RUNS}
    unknown = [n for n in names if n not in known]
    if unknown:
        raise ValueError("모르는 묶음: " + ", ".join(unknown))
    return [known[n] for n in names]


def app_args(run: dict, lang: str, dump: Path, sample: Path | None) -> list[str]:
    """그 실행의 앱 인자 — 언어·보기·글 쏟기(개인정보 검사용)·관리 패널 포트·내장 도움말 + 묶음의 검사 인자("<sample>" → 예시 대화 파일)."""
    args = ["-uilang", lang, "-uiview", run["view"], "-uitextdump", str(dump)] + COMMON_ARGS
    for a in run["args"]:
        if a == "<sample>":
            if sample is None:
                raise ValueError(run["name"] + " — 예시 대화 파일이 필요하다")
            a = str(sample)
        args.append(a)
    return args


def shown_lines(text: str) -> list[tuple[str, str, tuple[int, int, int, int]]]:
    """로그 글의 shown 줄 — (출처, 표지, 사각형 x0,y0,x1,y1). 표지 = 인자 이름(앞 '-' 뺌) + 값이 있으면 '_' + 값('/'·'+'는 '_')."""
    out = []
    for m in SHOWN.finditer(text):
        tag = m.group(2).lstrip("-") + ("_" + m.group(3) if m.group(3) else "")
        out.append((m.group(1), tag.replace("/", "_").replace("+", "_"), tuple(int(m.group(i)) for i in range(4, 8))))
    return out


def log_sample(lang: str, now: datetime) -> dict:
    """예시 대화 파일(-logsample)의 내용 — 칸 이름은 서버 응답과 같다(GUI/Log/LogController.Sample의 LogSampleFile·SessionData·LogData).
    대화 id는 오래된 것부터 1, 2, 3 — 지금 대화는 마지막 id. 행 id도 오래된 것부터. 시각은 now 기준(몇 분 전)."""
    sessions, logs = [], []
    convs = LOG_SAMPLES[lang]
    titles = SESSION_SAMPLES[lang]
    log_id = 0
    for sid, (title, (minutes_ago, rows)) in enumerate(reversed(list(zip(titles, convs))), start=1):
        last = now - timedelta(minutes=minutes_ago)
        first = last - timedelta(minutes=2 * (len(rows) - 1))
        for k, (user, assistant, emotion) in enumerate(rows):
            log_id += 1
            t = (first + timedelta(minutes=2 * k)).strftime(TIME_FORMAT)
            logs.append({"id": log_id, "user": user, "assistant": assistant, "emotion": emotion,
                         "userTime": t, "assistantTime": t, "session_id": sid})
        sessions.append({"id": sid, "title": title, "created_at": first.strftime(TIME_FORMAT),
                         "updated_at": last.strftime(TIME_FORMAT), "count": len(rows)})
    current = len(sessions)   # 마지막으로 만든 것 = 가장 최근 = 첫째 제목
    sessions.reverse()        # 서버처럼 최근 것부터
    return {"current_session_id": current, "sessions": sessions, "logs": logs, "window_start_log_id": 0}


def find_leaks(text: str, account: str, computer: str) -> list[str]:
    """글에 보이면 안 되는 것의 종류(값은 돌려주지 않는다) — 계정 이름(밑줄 → '-' 꼴 포함)·컴퓨터 이름·사용자 폴더 경로·IPv4 주소(127.0.0.1·0.0.0.0 빼고)."""
    found = []
    low = (text or "").lower()
    for kind, value in (("계정 이름", account), ("계정 이름('-' 꼴)", (account or "").replace("_", "-")), ("컴퓨터 이름", computer)):
        if value and len(value) >= 3 and value.lower() in low and kind not in found:
            if kind == "계정 이름('-' 꼴)" and value == account:
                continue
            found.append(kind)
    if re.search(r"[A-Za-z]:[\\/]+users[\\/]", low) or re.search(r"(?<![a-z])/users/", low):
        found.append("사용자 폴더 경로")
    for ip in re.findall(r"(?<![\d.])(?:\d{1,3}\.){3}\d{1,3}(?![\d.])", text or ""):
        if ip not in ("127.0.0.1", "0.0.0.0") and all(int(p) <= 255 for p in ip.split(".")):
            found.append("IPv4 주소")
            break
    return found


def dump_texts(dump: Path) -> list[str]:
    """글 쏟기 파일(-uitextdump — [{lang, where, text}, …])의 글. 없거나 못 읽으면 빈 목록."""
    try:
        data = json.loads(Path(dump).read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return []
    return [str(e.get("text", "")) for e in data if isinstance(e, dict)]


# ── 여기부터는 실제로 띄우고 찍는다(테스트하지 않는다 — 무거운 일) ──────────────────────────
def running_exe_paths() -> list[str]:
    """켜져 있는 OpenMascotAI.exe의 경로들(PowerShell Get-Process). 못 읽으면 빈 목록."""
    r = subprocess.run(["powershell", "-NoProfile", "-Command",
                        "Get-Process OpenMascotAI -ErrorAction SilentlyContinue | ForEach-Object { $_.Path }"],
                       capture_output=True, text=True, encoding="utf-8", errors="replace")
    return [line.strip() for line in r.stdout.splitlines() if line.strip()]


def busy(ports: list[int]) -> set[int]:
    """127.0.0.1에서 누가 듣고 있는 포트(접속이 되면 듣는 것)."""
    out = set()
    for port in ports:
        with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as s:
            s.settimeout(0.3)
            if s.connect_ex(("127.0.0.1", port)) == 0:
                out.add(port)
    return out


def black_ratio(grab) -> float:
    """주 모니터의 거의 검은 픽셀 비율 — 1/8로 줄여 센다. 그림은 메모리에서만 쓰고 저장하지 않는다."""
    small = grab.grab().convert("RGB").reduce(8)
    px = list(small.get_flattened_data() if hasattr(small, "get_flattened_data") else small.getdata())
    return sum(1 for r, g, b in px if max(r, g, b) < BLACK_MAX) / max(1, len(px))


def shoot_run(build: Path, out: Path, lang: str, run: dict, seconds: float, account: str, computer: str) -> bool:
    """묶음 하나 — settings.json을 쓰고 띄워 shown 줄마다 그 사각형만 찍고, 끝나면 끈다. 개인정보·투명 창 검사에 걸리면 그 묶음의 그림을 지운다."""
    from PIL import ImageGrab
    folder = out / lang
    folder.mkdir(parents=True, exist_ok=True)
    log, dump = folder / (run["name"] + ".log"), folder / (run["name"] + ".json")
    for p in (log, dump):
        if p.exists():
            p.unlink()
    sample = None
    if "<sample>" in run["args"]:
        sample = folder / ("log_sample_" + lang + ".json")
        sample.write_text(json.dumps(log_sample(lang, datetime.now()), ensure_ascii=False, indent=1), encoding="utf-8")
    (Path(build) / "settings.json").write_text(json.dumps(settings_json(lang), ensure_ascii=False, indent=1), encoding="utf-8")
    before = black_ratio(ImageGrab)
    main_screen = None
    saved, seen = [], set()
    proc = subprocess.Popen([str(Path(build) / EXE_NAME), "-logFile", str(log)] + app_args(run, lang, dump, sample), cwd=str(build))
    start, pos = time.time(), 0
    try:
        while time.time() - start < seconds and proc.poll() is None:
            time.sleep(0.25)
            if not log.exists():
                continue
            with open(log, encoding="utf-8", errors="replace") as f:
                f.seek(pos)
                chunk = f.read()
                pos = f.tell()
            for source, tag, (x0, y0, x1, y1) in shown_lines(chunk):
                name = run["shots"].get(tag)
                if source == "DebugArgs" and main_screen is None:
                    main_screen = black_ratio(ImageGrab)
                if name is None or tag in seen or x1 <= x0 or y1 <= y0:
                    continue
                path = folder / (name + ".png")
                ImageGrab.grab(bbox=(x0, y0, x1, y1)).save(path)
                saved.append(path)
                seen.add(tag)
            if seen >= set(run["shots"]):
                time.sleep(1.0)   # 마지막 글 쏟기가 파일에 쓰일 시간
                break
    finally:
        if proc.poll() is None:
            proc.terminate()
            try:
                proc.wait(10)
            except subprocess.TimeoutExpired:
                proc.kill()
    ok = seen >= set(run["shots"])
    notes = []
    if not ok:
        notes.append("못 본 표지: " + ", ".join(sorted(set(run["shots"]) - seen)))
    rise = None if main_screen is None else main_screen - before
    if rise is not None and rise >= BLACK_RISE:
        ok = False
        notes.append("투명 창 검사 실패(+%.3f) — boot.config의 force-d3d11-bitblt-model부터 본다" % rise)
    leaks = sorted({k for t in dump_texts(dump) for k in find_leaks(t, account, computer)})
    if leaks:
        ok = False
        notes.append("개인정보 모양: " + ", ".join(leaks))
    if not dump_texts(dump):
        ok = False
        notes.append("글 쏟기 파일이 비었다 — 개인정보 검사를 못 했다")
    if not ok:
        for p in saved:
            if p.exists():
                p.unlink()
        saved = []
    print("%s/%s: %d장 저장 · %.0f초 · 투명 창 %s · 개인정보 %s%s" % (
        lang, run["name"], len(saved), time.time() - start,
        "그림 없음" if rise is None else "+%.3f" % rise, "0" if not leaks else str(len(leaks)),
        "" if not notes else " — " + " / ".join(notes)))
    return ok


def main(argv: list[str] | None = None) -> int:
    _utf8_stdout()
    p = argparse.ArgumentParser(description="캐릭터 앱 스크린샷 무인 촬영 — 확인용 빌드만 찍는다(창 사각형만)")
    p.add_argument("build", type=Path, help="확인용 빌드 폴더(OpenMascotAI.exe가 있는 곳)")
    p.add_argument("out", type=Path, help="출력 폴더(<출력>/<언어>/<그림 이름>.png)")
    p.add_argument("--lang", choices=("ko", "en", "both"), default="both")
    p.add_argument("--runs", help="찍을 묶음 이름(쉼표) — 없으면 전부")
    p.add_argument("--trial", action="store_true", help="검사 인자 셋의 묶음만(코드 확인용)")
    p.add_argument("--seconds", type=float, default=180, help="묶음 하나의 시간 한도(초)")
    a = p.parse_args(argv)
    runs = selected_runs(a.runs.split(",") if a.runs else None, a.trial)
    reason = refuse_reason(a.build, read_product(a.build), running_exe_paths(), busy(scratch_ports()))
    if reason:
        print("찍지 않음 — " + reason)
        return 2
    account = os.environ.get("USERNAME") or os.environ.get("USER") or ""
    computer = os.environ.get("COMPUTERNAME") or ""
    langs = ("ko", "en") if a.lang == "both" else (a.lang,)
    failed = [l + "/" + r["name"] for l in langs for r in runs if not shoot_run(a.build, a.out, l, r, a.seconds, account, computer)]
    print("실패 %d묶음%s" % (len(failed), "" if not failed else ": " + ", ".join(failed)))
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
````

- [ ] **Step 2: 순수 부분 테스트**

캐릭터 앱 코드(검사 인자 이름·탭 이름·확인 카드 이름·설정 파일 버전·예시 파일 칸 이름·먼저 건 말 표지·예시 상한)와 설명서 그림 폴더에 대조한다. 실제 계정 이름·주소는 쓰지 않는다(지어낸 값).

새 파일 `scripts/docs/test_shoot_client.py`:

````python
# 캐릭터 앱 촬영 도구(shoot_client.py)의 순수 부분 테스트 — 앱을 띄우지 않는다(띄우고 찍는 부분은 무거운 일이라 실빌드 확인에서 본다).
# 묶음의 검사 인자·탭 이름·확인 카드 이름은 캐릭터 앱 코드와, 그림 이름은 설명서 그림 폴더와, 예시 대화의 칸 이름은 앱의 클래스와 대조한다
# (캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획). 실제 계정 이름·주소는 쓰지 않는다(지어낸 값 — 윈도우 경로는 역슬래시 BS를 글자로 이어 붙인다).
import json
import re
from datetime import datetime
from pathlib import Path

import pytest

import shoot_client as c
import shoot_server

ROOT = Path(__file__).resolve().parents[2]
CLIENT = ROOT / "OpenMascotAI_Client" / "Assets" / "Scripts" / "OpenMascotAI"
BS = "\\"                  # 윈도우 경로 구분자(역슬래시) — 글자로 이어 붙인다


def _src(rel: str) -> str:
    return (CLIENT / rel).read_text(encoding="utf-8")


def test_only_a_check_build_is_shot(tmp_path):
    assert c.product_problem("OpenMascotAI C10 Check") is None
    assert c.product_problem("OpenMascotAI Check") is None
    assert c.product_problem("OpenMascotAI") is not None          # 사용자 앱의 제품 이름
    assert c.product_problem("OpenMascotAI Checker") is not None
    assert c.product_problem(None) is not None
    data = tmp_path / "OpenMascotAI_Data"
    data.mkdir()
    (data / "app.info").write_text("MelissaIndustry\nOpenMascotAI C10 Check", encoding="utf-8")
    assert c.read_product(tmp_path) == "OpenMascotAI C10 Check"
    assert c.read_product(tmp_path / "없음") is None


def test_refuses_a_running_user_app_and_busy_ports(tmp_path):
    build = tmp_path / "build"
    ok = "OpenMascotAI C10 Check"
    assert c.refuse_reason(build, ok, [str(build / c.EXE_NAME)], set()) is None     # 빌드 폴더 안의 확인용 앱
    assert c.refuse_reason(build, ok, [str(tmp_path / "Program" / c.EXE_NAME)], set()) is not None
    assert c.refuse_reason(build, ok, [], {c.SERVER_PORT}) is not None
    assert c.refuse_reason(build, "OpenMascotAI", [], set()) is not None


def test_scratch_ports_avoid_the_real_ones():
    # 사용자의 서버(3545·3546·3982·3983·4595)·관리 패널(3990~4009)과 M3P 문서 촬영 포트(3973)는 쓰지 않는다
    real = {3545, 3546, 3973, 3982, 3983, 4595} | set(range(3990, 4010))
    assert not set(c.scratch_ports()) & real
    assert c.scratch_ports() == [47546, 47994, 47995, 47996, 47997]


def test_settings_json_points_nowhere_and_matches_the_schema():
    s = c.settings_json("en")
    assert s["server"] == {"ip": "", "port": "47546", "accessToken": ""}
    assert s["jarvis"] == {"enabled": False, "fileIndexOn": False}
    assert s["update"]["checkOnStartup"] is False
    assert s["misc"]["uiLanguage"] == "en" and s["misc"]["showAdvanced"] is False
    version = int(re.search(r"public const int CurrentVersion = (\d+);", _src("Settings/AppSettings.cs")).group(1))
    assert s["version"] == version


def test_shown_lines_make_tags():
    log = ("[IntroDump] intro/LocalOff shown rect=0,0,1920,1080\n"
           "[DebugArgs] -settingstab Live2Db shown rect=500,140,1420,900\n"
           "[DebugArgs] -confirmpreview reset shown rect=1,2,3,4\n"
           "[DebugArgs] -logsample shown rect=10,20,830,700\n"
           "[DebugArgs] -settingstab Voice 하단 줄 — 숨김\n")
    assert c.shown_lines(log) == [("IntroDump", "intro_LocalOff", (0, 0, 1920, 1080)),
                                  ("DebugArgs", "settingstab_Live2Db", (500, 140, 1420, 900)),
                                  ("DebugArgs", "confirmpreview_reset", (1, 2, 3, 4)),
                                  ("DebugArgs", "logsample", (10, 20, 830, 700))]


def test_every_image_once_and_only_manual_names():
    names = [n for r in c.RUNS for n in r["shots"].values()]
    assert len(names) == len(set(names)) == 19        # 다시 찍기 17 + 새 그림 2
    for lang, folder in c.CLIENT_IMAGES.items():
        have = {p.stem for p in folder.glob("*.png")}
        for n in names:
            assert n in have or n in c.NEW_IMAGES, (lang, n)
        assert not set(c.NEW_IMAGES) & have, lang
    for not_ours in ("tray-menu", "chat", "desktop", "capture-gallery"):   # 직접 찍는 그림·그대로 두는 그림
        assert not_ours not in names


def test_runs_use_flags_tabs_and_cards_the_app_knows():
    code = _src("Settings/UiDebugArgs.cs") + _src("GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs")
    enum = _src("GUI/UISettingEnums.cs").split("enum TabsEnum")[1].split("}")[0]
    tabs = set(re.findall(r"^\s*(\w+) = \d+,", enum, re.M))
    cards = set(re.findall(r'"(\w+)"', _src("Settings/UiDebugArgs.cs").split("ConfirmPreviewNames =")[1].split(";")[0]))
    for r in c.RUNS:
        args = r["args"]
        for flag in [a for a in args if a.startswith("-")]:
            assert '"' + flag + '"' in code, (r["name"], flag)
        if "-settingstab" in args:
            for entry in args[args.index("-settingstab") + 1].split(","):
                assert re.sub(r"[bm]$", "", entry) in tabs, entry
        if "-confirmpreview" in args:
            for name in args[args.index("-confirmpreview") + 1].split(","):
                assert name in cards, name
        assert r["view"] in ("simple", "advanced")
    trial = [a for r in c.selected_runs(None, trial=True) for a in r["args"]]
    for flag in ("-logsample", "-lockpreview", "-jarvisconfirmpreview"):   # 검사 인자 셋은 확인용 묶음(--trial)에 든다
        assert flag in trial


def test_app_args_set_language_view_dump_and_the_sample(tmp_path):
    run = c.selected_runs(["previews"], trial=False)[0]
    args = c.app_args(run, "en", tmp_path / "d.json", tmp_path / "s.json")
    assert args[:6] == ["-uilang", "en", "-uiview", "simple", "-uitextdump", str(tmp_path / "d.json")]
    assert args[args.index("-panelports") + 1] == "47994-47997" and "-guidebuiltin" in args
    assert args[args.index("-logsample") + 1] == str(tmp_path / "s.json") and "<sample>" not in args
    with pytest.raises(ValueError):
        c.app_args(run, "en", tmp_path / "d.json", None)
    with pytest.raises(ValueError):
        c.selected_runs(["없는 묶음"], trial=False)


def test_log_sample_is_example_data_the_app_accepts():
    rules = _src("Server/Protocol/LogSampleRules.cs")
    max_sessions = int(re.search(r"MaxSessions = (\d+);", rules).group(1))
    max_rows = int(re.search(r"MaxRows = (\d+);", rules).group(1))
    assert '"' + c.BACKGROUND_EVENT_USER + '"' in _src("Server/Protocol/ChatLogFilter.cs")
    now = datetime(2026, 10, 24, 15, 0, 0)
    for lang, who in (("ko", "지수님"), ("en", "Jamie")):
        d = c.log_sample(lang, now)
        sessions, logs = d["sessions"], d["logs"]
        assert [s["title"] for s in sessions] == shoot_server.SESSION_SAMPLES[lang]   # 관리 패널 그림의 대화 목록과 같은 셋
        assert sessions[0]["id"] == d["current_session_id"]                          # 최근 것부터 — 첫째가 지금 대화
        assert [s["updated_at"] for s in sessions] == sorted((s["updated_at"] for s in sessions), reverse=True)
        ids = [l["id"] for l in logs]
        assert len(ids) == len(set(ids)) and min(ids) > 0 and len(logs) <= max_rows and len(sessions) <= max_sessions
        assert {l["session_id"] for l in logs} <= {s["id"] for s in sessions}
        current = [l for l in logs if l["session_id"] == d["current_session_id"]]
        assert len(current) >= 2 and any(l["user"] == c.BACKGROUND_EVENT_USER for l in current)   # 캐릭터가 먼저 건 말 한 줄
        assert any(who in l["assistant"] for l in current)
        for s in sessions:
            assert s["count"] == sum(1 for l in logs if l["session_id"] == s["id"])
            datetime.strptime(s["updated_at"], c.TIME_FORMAT)
        assert d["window_start_log_id"] == 0
        json.dumps(d, ensure_ascii=False)


def test_log_sample_fields_are_the_client_field_names():
    def fields(src: str, cls: str) -> set:
        body = src.split("class " + cls)[1].split("\n    }")[0]
        return set(re.findall(r"public (?:int|string|List<\w+>) (\w+);", body))
    d = c.log_sample("ko", datetime(2026, 10, 24, 15, 0, 0))
    assert set(d) == fields(_src("GUI/Log/LogController.Sample.cs"), "LogSampleFile")
    wire = _src("Server/WirePayloads.cs").split("class SessionData ")[1].split("}")[0]
    assert set(d["sessions"][0]) == set(re.findall(r"public (?:int|string) (\w+);", wire))
    assert set(d["logs"][0]) == fields(_src("Server/LogData.cs"), "LogData")


def test_find_leaks_names_the_kind_not_the_value():
    acct, pc = "tester_acct", "TEST-PC07"
    assert c.find_leaks("설정 저장 위치: C:" + BS + "Users" + BS + "someone" + BS + "AppData", acct, pc) == ["사용자 폴더 경로"]
    assert c.find_leaks("C:/Users/someone/x", acct, pc) == ["사용자 폴더 경로"]
    assert c.find_leaks("Tester_Acct 님", acct, pc) == ["계정 이름"]
    assert c.find_leaks("C--Users-tester-acct-Documents", acct, pc) == ["계정 이름('-' 꼴)"]
    assert c.find_leaks("이 컴퓨터 test-pc07", acct, pc) == ["컴퓨터 이름"]
    assert c.find_leaks("서버 192.168.0.10:3545", acct, pc) == ["IPv4 주소"]
    for clean in ("ws://127.0.0.1:47546/ws", "OpenMascotAI v1.0.0", "비워 두면 이 컴퓨터", "0.0.0.0", "999.1.1.1"):
        assert c.find_leaks(clean, acct, pc) == [], clean
    assert c.find_leaks("tester_acct", "", "") == []      # 계정 이름을 못 읽은 환경에서 모두 실패하지 않게


def test_dump_texts_reads_the_text_dump(tmp_path):
    p = tmp_path / "d.json"
    p.write_text(json.dumps([{"lang": "ko", "where": "log", "text": "대화 기록"}, {"text": "x"}], ensure_ascii=False), encoding="utf-8")
    assert c.dump_texts(p) == ["대화 기록", "x"]
    assert c.dump_texts(tmp_path / "없음.json") == []
````

- [ ] **Step 3: 테스트**

```powershell
& $PY -m pytest scripts/docs/test_shoot_client.py -p no:cacheprovider -q
& $PY -m pytest scripts/docs scripts/i18n scripts/ui -p no:cacheprovider -q
```

Expected: `12 passed`, 그다음 준비 Step 2에서 적어 둔 수보다 12 많다(계획을 쓸 때 `44d96407` + Task 0·1에서 `333 passed, 3 skipped` — M3P 끝 `28ac91cb` 위에서는 `350 passed, 3 skipped`(조정자가 재생 사본에서 확인); 이 도구의 테스트는 관리 패널 촬영 도구의 `SESSION_SAMPLES`·`_utf8_stdout`을 쓴다 — M3P Task 1의 판에서도 계획을 쓰며 12개 모두 통과했다).

- [ ] **Step 4: 커밋**

커밋 메시지 `c10_t2_msg.txt`:

```text
feat(docs): 캐릭터 앱 무인 촬영 도구 scripts/docs/shoot_client.py — 확인용 빌드(제품 이름 'OpenMascotAI … Check')만 띄우고, 사용자의 캐릭터 앱이 켜져 있거나 촬영 포트(47546·47994~47997)를 누가 쓰면 찍지 않는다, 확인용 settings.json은 exe 옆에만(서버 주소 비움·자비스·파일 색인·업데이트 확인 끔), 로그의 shown rect 사각형만 잘라 <출력>/<언어>/<그림 이름>.png로(시작 화면은 저장하지 않는다), 묶음 여섯(설정 창 탭 기본·고급, 설정 초기화 카드, 우클릭 메뉴·표정·모션 창, 고급 표정·모션 창, 검사 인자 셋 — --trial), -logsample 예시 대화(관리 패널 그림의 대화 목록과 같은 제목, 루시아·지수 / Lucia·Jamie — 실제 대화 없음), 글 쏟기의 개인정보 모양(계정·컴퓨터 이름·사용자 폴더 경로·IPv4)과 투명 창 검사에 걸리면 그 실행의 그림을 지운다, 순수 부분 테스트 12(캐릭터 앱 코드·설명서 그림 폴더와 대조) — 캐릭터 앱 C10, 덩어리 3 M3C 그림 계획

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

```powershell
git add scripts/docs/shoot_client.py scripts/docs/test_shoot_client.py
git status --short
git commit -F <스크래치>\c10_t2_msg.txt
```

Expected: `git status --short`가 비었다.

---

### Task 3: 무거운 확인 — EditMode·Win64 빌드·실빌드 시험(조정자 승인 뒤 — M3P 촬영 뒤)

**무거운 일이다 — 조정자가 승인한 뒤에만 시작한다.** Task 0~2를 한 번에 확인한다(조정자: Unity 확인 한 번·빌드 한 번이 C9 후속과 검사 인자를 함께 덮는다). Unity는 실제 프로젝트가 아니라 스크래치 사본에서 돌린다(C9와 같은 방식 — 사본 정션 `%TEMP%\omac10`·빌드 정션 `%TEMP%\omac10b`, CPU 제한). 확인용 빌드의 제품 이름은 `OpenMascotAI C10 Check`다(사본에서만 바꾼다 — 사용자 앱의 LocalLow·레지스트리와 갈린다; exe 이름은 그대로 `OpenMascotAI.exe`). 이 빌드는 Task 4의 촬영에도 쓴다('M3C 글 계획'은 캐릭터 앱 코드를 고치지 않는다).

무엇을 돌리나(조정자에게 승인받을 범위):
1. Unity EditMode 전체 한 번(약 4분 — C9 끝 3684개 + 이 계획 10개). 새·고친 테스트: `Settings/SpeakerCardButtonsTests.FlowLabel_IsTheButtonThatStartedTheFlow`·`Settings/SoundMicTextTests.Canceled_NamesTheButtonThatStartedTheFlow`·`Characters/MappingNamesTests.BuiltinNames_EnglishUsesOneForm_TheIngWord`·`Settings/UiDebugArgsTests.LogSamplePath_TakesTheNextArgument`·`…LockAndJarvisConfirmPreview_AreValuelessSwitches`·`Server/LogSampleRulesTests` 넷·`Jarvis/JarvisConfirmPreviewTests` 둘, 그리고 글이 바뀐 `Layout/LogDeletePromptTests`·`Jarvis/ConfirmMessageTests`·`UiText/PureUiTextDumpTests`(순수 글 내보내기 — 금지어 검사기로 본다).
2. Win64 빌드 한 번(IL2CPP — 20~40분, CPU 제한).
3. 실빌드 시험 두 번(검사 인자 셋 — 한국어·영어, 촬영 도구 `--trial`, 각 1분 남짓). 앱은 바탕화면 위에 1~2분씩 뜬다(누르지 않는다).

**Files:** 저장소 변경 없음(스크래치만 — `<스크래치>\c10unity`·`<스크래치>\c10build`·`<스크래치>\c10shots`·`<스크래치>\c10out`).

- [ ] **Step 1: 시작 전에 — 승인·사용자 앱·포트**

```powershell
Get-Process OpenMascotAI, Unity -ErrorAction SilentlyContinue | Select-Object Name, Id, Path
Get-NetTCPConnection -LocalPort 47546, 47994, 47995, 47996, 47997 -State Listen -ErrorAction SilentlyContinue
git log --oneline -3
```

Expected: 첫 명령이 아무것도 찍지 않는다 — `OpenMascotAI`가 있으면(사용자의 캐릭터 앱) 끄지 말고 멈춰서 잠시 꺼 달라고 보고한다, 다른 `Unity`가 돌고 있으면 끝날 때까지 기다린다. 둘째 명령도 비었다(무엇이 있으면 멈추고 보고한다 — 그 프로그램을 끄지 않는다). 맨 위 세 줄이 Task 2·1·0 커밋이다.

- [ ] **Step 2: 스크래치 폴더와 정션**

```powershell
$S = "<스크래치>\c10unity"; $SB = "<스크래치>\c10build"
New-Item -ItemType Directory -Force $S, $SB | Out-Null
if (-not (Test-Path "$env:TEMP\omac10")) { cmd /c mklink /J "$env:TEMP\omac10" "$S" }
if (-not (Test-Path "$env:TEMP\omac10b")) { cmd /c mklink /J "$env:TEMP\omac10b" "$SB" }
Get-Item "$env:TEMP\omac10", "$env:TEMP\omac10b" | Select-Object FullName, LinkType, Target
```

Expected: 둘 다 `LinkType`이 `Junction`이고 `Target`이 `<스크래치>\c10unity`·`<스크래치>\c10build`. (이미 다른 곳을 가리키면 `cmd /c rmdir "%TEMP%\omac10"`로 정션만 지우고 다시 만든다.)

- [ ] **Step 3: 도우미 스크립트**

`<스크래치>\c10unity\c10unity.ps1`을 아래 내용으로 만든다(Write 도구 — 저장소 밖이라 커밋하지 않는다). C9의 `c9unity.ps1`과 같은 꼴(사본 맞추기·Unity 한 번 — CPU 제한, 자식 프로세스까지·결과 XML·컴파일 오류)이고 정션 `omac10`·제품 이름 `OpenMascotAI C10 Check`·저장소 루트(불러온 폴더)만 다르다. 베이크 함수는 뺐다(이 계획은 씬을 굽지 않는다). 경로의 `/`는 역슬래시-u 꼴을 피하려는 것이다(PowerShell은 둘 다 받는다).

```powershell
# c10unity.ps1 — 캐릭터 앱 C10(M3C 그림 계획 Task 3)의 Unity 검사 도우미(스크래치 전용 — C9의 c9unity.ps1과 같고 정션·제품 이름·저장소 루트만 다르다, 베이크 함수는 뺐다).
# 쓰는 법: 저장소 루트에서  . "<스크래치>\c10unity\c10unity.ps1"
# 실제 저장소의 클라이언트를 스크래치 사본에 맞추고(Sync-Scratch), Unity를 배치로 한 번 돌리며(Invoke-ScratchUnity — CPU 제한: 논리 프로세서 4개·낮은 우선순위,
# 자식 프로세스까지), 결과 XML을 읽는다(Read-TestRun).
$Repo   = (Get-Location).Path
if (-not (Test-Path "$Repo/OpenMascotAI_Client/ProjectSettings/ProjectSettings.asset")) { throw "저장소 루트에서 불러온다(지금 폴더: $Repo)" }
$Live   = "$Repo/OpenMascotAI_Client"
# %TEMP%는 8.3 짧은 이름일 수 있다 — Unity에 짧은 이름 경로를 주면 에디터의 Resources.Load가 null을 돌려 GraphicsPresetDesignTests 등 9개가 실패한다(2026-10-16).
# 그래서 긴 이름으로 바꾼 정션 경로를 Unity에 준다.
$Tmp    = (Get-Item $env:TEMP).FullName
$Proj   = "$Tmp/omac10/OpenMascotAI_Client"     # 정션 경로(긴 이름) — Unity에는 늘 이 경로를 준다
$Unity  = "C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe"

function Sync-Scratch {
  foreach ($d in "Assets", "Packages", "ProjectSettings") {
    robocopy "$Live/$d" "$Proj/$d" /MIR /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy 실패($d): 종료 코드 $LASTEXITCODE" }
  }
  # ReleaseLayoutTests가 <프로젝트>/../scripts/package-release.ps1을 읽는다 — 저장소와 같은 자리(사본 옆)에 둔다
  robocopy "$Repo/scripts" "$Tmp/omac10/scripts" package-release.ps1 /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
  if ($LASTEXITCODE -ge 8) { throw "robocopy 실패(scripts): 종료 코드 $LASTEXITCODE" }
  # 사본은 제품 이름을 따로 쓴다 — 같으면 사본의 Unity와 확인용 빌드가 사용자 앱의 LocalLow 폴더(persistentDataPath)와 PlayerPrefs 레지스트리 키를 함께 쓴다.
  $ps = "$Proj/ProjectSettings/ProjectSettings.asset"
  $t = [IO.File]::ReadAllText($ps)
  $u = $t -replace '(?m)^  productName: OpenMascotAI$', '  productName: OpenMascotAI C10 Check'
  if ($u -eq $t -and $t -notmatch '(?m)^  productName: OpenMascotAI C10 Check$') { throw "ProjectSettings.asset의 productName 줄을 찾지 못함" }
  [IO.File]::WriteAllText($ps, $u, (New-Object Text.UTF8Encoding $false))
}

function Invoke-ScratchUnity([string[]]$UnityArgs, [int]$TimeoutMin = 40) {
  $lock = "$Proj/Temp/UnityLockfile"
  if (Test-Path $lock) {
    # 컴파일 실패로 끝난 배치 실행은 잠금 파일을 남긴다 — 아무도 쥐고 있지 않으면(배타적으로 열리면) 지우고 간다
    try { [IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Close(); Remove-Item $lock -Force }
    catch { throw "스크래치 사본을 다른 Unity가 열고 있다 — 끝날 때까지 기다린다" }
  }
  # CPU 제한 — 논리 프로세서 4개(0xF)·낮은 우선순위(이 PC는 무거운 부하에서 멈춘다). 이 셸의 제한을 잠깐 같게 두고 띄운다 — Unity와 그 자식
  # 프로세스(컴파일러·IL2CPP·셰이더)가 만들어질 때 제한을 물려받는다. 셸의 원래 값은 바로 되돌린다.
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
  # 같은 오류가 한국어가 깨진 꼴('??' 섞임)과 바른 꼴로 두 번 적힐 수 있다 — 자리·번호가 같으면 바른 꼴 하나만
  $all = @(Select-String -Path $Log -Encoding UTF8 -Pattern "error CS" | ForEach-Object { $_.Line })
  $seen = @{}
  @(foreach ($l in @($all | Where-Object { $_ -notmatch '\?\?' }) + $all) {
    $key = $l.Split(':')[0] + '|' + [regex]::Match($l, 'error CS\d+').Value
    if (-not $seen.ContainsKey($key)) { $seen[$key] = $true; $l }
  }) | Select-Object -First 20
}
```

저장한 뒤 BOM을 붙인다(Windows PowerShell 5.1은 BOM 없는 UTF-8 `.ps1`을 cp949로 읽어 한글 메시지가 깨진다):

```powershell
$f = "<스크래치>\c10unity\c10unity.ps1"
Set-Content -Path $f -Value (Get-Content -Raw -Encoding UTF8 $f) -Encoding UTF8 -NoNewline
. $f; Read-TestRun "$Proj/Logs/없음.xml"
```

Expected: `결과 XML 없음 — 컴파일 실패일 수 있다(로그의 error CS를 본다)`(글자가 깨지지 않는다).

- [ ] **Step 4: 첫 복사(한 번만)**

실제 클라이언트 폴더를 통째로(빌드 산출물·임시 폴더 빼고, `Library` 포함 — 처음 가져오기를 줄인다) 사본으로 복사한다(읽기만 — 실제 프로젝트는 고치지 않는다). 수 GB라 몇십 초 걸린다. 저장소 밖 폴더 셋(`Assets/Fonts`·`Assets/StreamingAssets/Vad`·`CharacterPacks`)도 이 복사로 온다 — 빌드와 기본 제공 움직임 테스트가 쓴다.

```powershell
. "<스크래치>\c10unity\c10unity.ps1"
robocopy $Live $Proj /E /XD Temp Logs Builds Build obj .vs UserSettings /XF *.csproj *.sln *.log /NFL /NDL /NJH /NJS /NP /R:1 /W:1
Sync-Scratch
Test-Path "$Proj/Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Sample.cs", "$Proj/Assets/StreamingAssets/Vad/silero_vad.onnx", "$Proj/CharacterPacks/DefaultVrma/idle"
Select-String -Path "$Proj/ProjectSettings/ProjectSettings.asset" -Pattern "^  productName:" | ForEach-Object { $_.Line }
```

Expected: `True` 셋(C10이 사본에 있다·말 시작·끝 감지 파일이 있다 — 확인용 빌드가 시작할 때 인터넷에서 받지 않는다·기본 제공 움직임 폴더가 있다 — 이름표 1:1 테스트가 건너뛰지 않는다; `False`면 멈추고 보고한다), `  productName: OpenMascotAI C10 Check`. robocopy의 종료 코드는 0~7이 성공이다(실제 프로젝트를 에디터가 열고 있으면 `Library`의 잠긴 파일 몇 개가 실패로 남을 수 있다 — Unity가 다시 만든다).

- [ ] **Step 5: EditMode 전체와 순수 글 검사**

```powershell
. "<스크래치>\c10unity\c10unity.ps1"
Sync-Scratch
$env:OMA_UITEXT_DIR = "<스크래치>\c10out\pure"; New-Item -ItemType Directory -Force $env:OMA_UITEXT_DIR | Out-Null
Invoke-ScratchUnity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$Proj/Logs/c10_editmode.xml", "-logFile", "$Proj/Logs/c10_editmode.log")
Read-TestRun "$Proj/Logs/c10_editmode.xml"
Show-CompileErrors "$Proj/Logs/c10_editmode.log"
(Select-String -Path "$Proj/Logs/c10_editmode.xml" -Pattern 'name="(FlowLabel_IsTheButtonThatStartedTheFlow|Canceled_NamesTheButtonThatStartedTheFlow|BuiltinNames_EnglishUsesOneForm_TheIngWord|LogSamplePath_TakesTheNextArgument|LockAndJarvisConfirmPreview_AreValuelessSwitches|Problem_IsNullForAConsistentSample|Problem_NamesWhatIsWrong|Problem_CapsTheSampleSize|CurrentRowIds_KeepsTheCurrentSessionOldestFirst|PowerSleep_IsTheSameRequestTheDispatcherBuilds|PowerSleep_NeverOffersDontAskAgain)"[^>]*result="Passed"').Count
& $PY scripts/ui/check_simple_view.py "<스크래치>\c10out\pure\pure.json"
Select-String -Path "<스크래치>\c10out\pure\pure.json" -Encoding UTF8 -Pattern '다시 하려면 \[재등록\] 버튼을|To try again, press \[Calibrate\]' | Measure-Object | Select-Object -ExpandProperty Count
```

Expected: `total=3694 passed=3691 failed=1 skipped=2`(C9 끝 3684 + 이 계획 10 — 새 테스트 열, 이름을 바꾼 하나는 그대로 하나), `FAILED …OrtUnityEnvTest.GetOrtLibPathExists` 한 줄만(C9 끝과 같은 이 PC의 onnxruntime 경로 테스트), `error CS` 없음, `11`(새·이름 바꾼 테스트 열하나가 모두 통과), `검사 N개 · 위반 0건`(순수 글 내보내기 — C9 끝 577개에서 멈춘 뒤 상태 줄의 버튼 이름 셋만큼 조금 늘어난다), `2`(새 글이 모였다 — 한국어 '재등록'과 영어 'Calibrate'). total이 다르면 위 열한 이름이 다 있는지 보고 적는다. 다른 실패가 있으면 멈추고 보고한다.

- [ ] **Step 6: Win64 빌드(스크래치 사본 → 스크래치 빌드 폴더)**

빌드 출력도 짧은 정션으로 준다(IL2CPP 산출물 경로 260자).

```powershell
. "<스크래치>\c10unity\c10unity.ps1"
Sync-Scratch
Invoke-ScratchUnity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$Tmp/omac10b", "-logFile", "$Proj/Logs/c10_build.log") -TimeoutMin 60
Select-String -Path "$Proj/Logs/c10_build.log" -Encoding UTF8 -Pattern "\[PlayerBuild\]" | ForEach-Object { $_.Line }
Show-CompileErrors "$Proj/Logs/c10_build.log"
Get-Content "<스크래치>\c10build\OpenMascotAI_Data\app.info"
Test-Path "<스크래치>\c10build\OpenMascotAI.exe", "<스크래치>\c10build\OpenMascotAI_Data\StreamingAssets\Vad\silero_vad.onnx"
Select-String -Path "<스크래치>\c10build\OpenMascotAI_Data\boot.config" -Pattern "^force-d3d11-bitblt-model" | ForEach-Object { $_.Line }
git rev-parse --short HEAD
```

Expected: `[PlayerBuild] Succeeded errors=0 …`, `error CS` 없음, 두 줄 `MelissaIndustry`·`OpenMascotAI C10 Check`(확인용 제품 이름 — 촬영 도구가 이 줄을 본다), `True` 둘, `force-d3d11-bitblt-model=`(투명 창 전제 — 비트블트 스왑체인. 없거나 `boot.config`가 비었으면 실빌드를 띄우지 않는다: 빌드 중 PC가 멈추면 이 파일이 크기만 남고 비어 확인용 빌드가 화면 전체를 검게 덮는다 — 사본을 지우고 빌드 폴더를 비운 뒤 Step 4부터 다시 한다). 마지막 줄(지금 커밋)을 `<빌드 커밋>`으로 적어 둔다(Task 4 Step 2).

- [ ] **Step 7: 실빌드 시험 — 검사 인자 셋(한국어·영어)**

촬영 도구의 `--trial`(검사 인자 셋 묶음만)로 찍는다 — 앱이 시작 화면 '서버가 꺼져 있어요'를 30초 보인 뒤 메인 화면으로 넘어가고, 10초 뒤 대화 기록 창(예시 대화), 18초 뒤 잠금 카드, 26초 뒤 자비스 확인 카드가 차례로 뜬다. 아무것도 누르지 않는다.

```powershell
& $PY scripts/docs/shoot_client.py "<스크래치>\c10build" "<스크래치>\c10shots\trial" --trial
foreach ($l in "ko", "en") { Select-String -Path "<스크래치>\c10shots\trial\$l\previews.log" -Encoding UTF8 -Pattern '\[LogController\] -logsample|\[DebugArgs\] -(logsample|lockpreview|jarvisconfirmpreview) |예시 대화라 서버에 보내지 않음|Exception' | ForEach-Object { $_.Line } }
foreach ($l in "ko", "en") { & $PY -c "import json,sys; print(sorted({e['where'] for e in json.load(open(sys.argv[1], encoding='utf-8'))}))" "<스크래치>\c10shots\trial\$l\previews.json" }
foreach ($l in "ko", "en") { & $PY scripts/ui/check_simple_view.py "<스크래치>\c10shots\trial\$l\previews.json" }
```

Expected: 도구 출력 `ko/previews: 3장 저장 · …초 · 투명 창 +0.0… · 개인정보 0`, `en/previews: 3장 저장 · …`, `실패 0묶음`(투명 창 오름은 +0.25 미만). 로그는 언어마다 넷 — `[LogController] -logsample — 예시 대화 3개·말풍선 행 3개(서버에 묻지 않는다)`와 `[DebugArgs] -logsample shown rect=…`·`-lockpreview shown rect=…`·`-jarvisconfirmpreview shown rect=…`; `예시 대화라 서버에 보내지 않음` 줄은 없다(확인용 설정의 서버가 꺼져 있어 재연결 재조회·푸시가 없다 — 있으면 그 줄이 무엇을 막았는지 적는다), `Exception` 줄은 없다. 글 쏟기 자리 `['intro/LocalOff', 'jarvisconfirm', 'lock', 'log']`(둘 다). 금지어 검사기 `검사 N개 · 위반 0건` 둘. `<스크래치>\c10shots\trial\{ko,en}\`의 그림 여섯(`log.png`·`lock-screen.png`·`jarvis-confirm.png`)을 Read 도구로 열어 Task 4 Step 5의 점검표(개인정보 먼저)대로 본다 — 이 시험의 그림은 설명서에 쓰지 않는다(Task 4가 다시 찍는다).

- [ ] **Step 8: 보고**

저장소 변경은 없다(커밋 없음). 조정자에게 보고한다: EditMode 수(total·failed 이름), 빌드 결과와 `<빌드 커밋>`, 실빌드 시험 두 번의 도구 출력·로그 줄·그림 여섯의 점검 결과. 하나라도 Expected와 다르면 Task 4로 가지 않는다.

---

> **여기서 'M3C 글 계획' Task 1~8을 한다**(차례 — 조정자). 글 계획의 준비 Step 1이 C10(이 계획의 Task 0~2)이 들어왔는지 보고, 촬영 목록·설명서 원본 안내에 촬영 도구와 검사 인자 셋을 적는다. 아래 Task 4~6은 글 계획이 끝난 뒤에 한다.

### Task 4: 촬영 — 무인 19장×한·영, README 히어로 PNG, 사용자에게 직접 찍는 그림 둘 부탁(조정자 승인 뒤)

**무거운 일이다 — 조정자가 승인한 뒤에만 시작한다**(실빌드 열두 번 15~20분, 크롬 헤드리스 한 번). Task 3의 확인용 빌드로 찍는다. 그림은 먼저 `<스크래치>\c10shots\final\{ko,en}\`에 쌓고, 한 장씩 본 뒤 Task 5에서 설명서 폴더로 옮긴다.

**Files:** 저장소에서는 `docs/brand/hero.svg`·`docs/brand/hero.png`만 바뀐다(`generate.py hero` — Task 5에서 커밋). 그림은 스크래치에.

- [ ] **Step 1: 시작 전에 — 승인·사용자 앱·포트**

Task 3 Step 1과 같은 세 명령. Expected도 같다(사용자의 캐릭터 앱이 켜져 있으면 멈추고 보고한다 — 촬영 도구도 찍지 않는다).

- [ ] **Step 2: 빌드가 지금 코드와 같은가**

```powershell
git diff --stat <빌드 커밋> HEAD -- OpenMascotAI_Client
Get-Content "<스크래치>\c10build\OpenMascotAI_Data\app.info"
```

Expected: 첫 명령은 아무것도 찍지 않는다('M3C 글 계획'은 캐릭터 앱 코드를 고치지 않는다 — 찍히면 Task 3 Step 5·6을 다시 해 사본을 맞추고 다시 빌드한다), `MelissaIndustry`·`OpenMascotAI C10 Check`.

- [ ] **Step 3: 무인 촬영(한·영 — 묶음 여섯씩)**

```powershell
& $PY scripts/docs/shoot_client.py "<스크래치>\c10build" "<스크래치>\c10shots\final"
```

Expected: 열두 줄과 끝 줄 —

```text
ko/tabs: 9장 저장 · …초 · 투명 창 +0.0… · 개인정보 0
ko/tabs-advanced: 3장 저장 · …
ko/reset: 1장 저장 · …
ko/menu-mapping: 2장 저장 · …
ko/mapping-advanced: 1장 저장 · …
ko/previews: 3장 저장 · …
en/tabs: 9장 저장 · …
en/tabs-advanced: 3장 저장 · …
en/reset: 1장 저장 · …
en/menu-mapping: 2장 저장 · …
en/mapping-advanced: 1장 저장 · …
en/previews: 3장 저장 · …
실패 0묶음
```

한 묶음이 실패하면(못 본 표지·투명 창·개인정보 모양·글 쏟기 없음 — 줄 끝에 까닭) 그 묶음의 그림은 지워져 있다. 까닭을 적고, 개인정보 모양이면 그 실행의 글 쏟기(`<출력>\<언어>\<묶음>.json`)에서 어느 자리인지 보고 멈추고 보고한다(값을 옮겨 적지 않는다). 못 본 표지면 `--runs <묶음>`으로 그 묶음만 다시 찍는다(`--seconds 240`).

- [ ] **Step 4: 기본 보기 그림의 금지어**

기본 보기 묶음(넷)의 글 쏟기를 금지어 검사기로 본다(고급 보기 묶음 둘은 기술 이름이 화면 그대로 나와 이 검사 대상이 아니다 — 문구 게이트의 예외와 같다).

```powershell
foreach ($l in "ko", "en") { foreach ($r in "tabs", "reset", "menu-mapping", "previews") { & $PY scripts/ui/check_simple_view.py "<스크래치>\c10shots\final\$l\$r.json" } }
```

Expected: 여덟 번 모두 `검사 N개 · 위반 0건`.

- [ ] **Step 5: 한 장씩 보기 — 개인정보 먼저**

`<스크래치>\c10shots\final\ko\`·`en\`의 그림 열아홉씩을 Read 도구로 하나씩 연다. **먼저 개인정보**(하나라도 걸리면 그 그림을 지우고 멈추고 보고한다 — 가리지 않고 다시 찍는다):

1. 계정 이름·컴퓨터 이름·사용자 폴더 경로·IP 주소(숫자 넷)·장치 이름(스피커·마이크·모니터·그래픽카드)이 보이지 않는다 — 도구는 글 쏟기로 한 번 봤지만, 글 쏟기가 사용자 데이터로 빼는 글(장치 칸·대화 내용)은 그림으로만 볼 수 있다. 소리·마이크 탭의 장치 칸은 `시스템 기본 장치`·`시스템 기본 마이크`, 그래픽 탭은 `기본 (주 모니터)`여야 한다.
2. 그림 가장자리·모서리에 바탕화면·작업표시줄·다른 창·알림이 비치지 않는다(창 사각형 그대로).
3. 대화가 보이는 그림(`log.png`)은 예시 대화뿐이다 — 루시아(영어 Lucia)가 지수님(Jamie)을 부르는 말, 대화 목록 셋(주말 계획·저녁 메뉴 고르기·여행 준비 / Weekend plans·Picking dinner·Getting ready for a trip). 실제 대화·실제 대화 제목이 없다.
4. 경로가 든 풍선 도움말(표정·모션 창의 원래 경로 등)이 떠 있지 않다.

그다음 내용(영어 그림은 같은 장면의 영어 — 화면 글에 한글이 없다; 접힘 표시는 작은 '▸', 글이 칸을 넘치거나 잘리지 않는다):

| 그림 | 보기 | 볼 것 |
|---|---|---|
| `settings-character.png` | 기본 | 설정 창 캐릭터 탭 위쪽 — 탭 맨 위 안내 줄과 [관리 패널 열기], 캐릭터 카드와 버튼 새 이름, 왼쪽 메뉴에 '개발자 도구'가 없다 |
| `settings-character-2.png` | 기본 | 캐릭터 탭 아래쪽 — '크기'·'말풍선·입력'·'반응' 카드 |
| `settings-graphics.png` | 고급 | '표시 모니터' `기본 (주 모니터)`, '화면 품질', 고급 카드(프레임 등), 왼쪽 아래 '고급 설정 보기' 켜짐 |
| `settings-jarvis.png` | 기본 | 자비스 탭 위쪽 — '자비스 모드 켜기'(꺼짐, `바로 저장` 표시), 말 예시, '한 번 더 묻기' |
| `settings-advanced.png` | 기본 | 자비스 탭 아래쪽 — 맨 아래 `고급 설정에서 바꾼 값이 1개 있어요 (파일 색인)`과 [보기], 왼쪽 아래 '고급 설정 보기' 스위치(꺼짐)가 한 그림에 보인다 |
| `settings-jarvis-2.png` | 고급 | 자비스 탭 가운데 — 묻기 세부와 '도구 허용'(첫 줄 '캐릭터 앱 — …') |
| `settings-sound.png` | 기본 | '스피커'·'마이크' 카드 — 장치 칸이 시스템 기본 |
| `settings-voice.png` | 기본 | '이름 부르면 대답'·'내 목소리만 듣기' — 상태 `서버에 연결되면 등록 상태가 보여요.` |
| `settings-server.png` | 기본 | `비워 두면 이 컴퓨터`·`없음 (이 컴퓨터의 서버)`, `연결 끊김 — 서버가 꺼져 있어요`, '▸ 자세히', 맨 아래 `(포트 번호)` 알림 줄(확인용 포트 탓 — 그대로 둔다, 포트 숫자는 보이지 않는다) |
| `settings-etc.png` | 고급 | 일반 탭 가운데 — '리얼톡' 카드와 고급 줄('고급' 소제목) |
| `settings-lock.png` | 기본 | '잠금'·'비밀번호 바꾸기' 카드, 기본 비밀번호 안내, 하단 [확인]·[취소]가 없다 |
| `settings-update.png` | 기본 | 현재 버전 `v1.0.0` — '시작할 때 확인'은 확인용 설정이라 꺼져 있다(그대로 둔다) |
| `settings-reset.png` | 기본 | 일반 탭 맨 아래 '설정 초기화' 카드와 펼친 확인 카드, 하단 줄이 숨었다 |
| `context-menu.png` | 기본 | 캐릭터 우클릭 메뉴 — 일곱 묶음 새 이름(트레이 메뉴와 같은 표) |
| `mapping.png` | 기본 | 표정·모션 설정 창 — '감정별 표정', 목록 셋, 줄 끝 흐린 출처 표시 |
| `mapping-advanced.png` | 고급 | 같은 창의 고급 카드 둘('부위별 터치 반응'·'진단') |
| `log.png` | 기본 | 대화 목록 셋(지금 대화 '주말 계획' 강조), 말풍선 두 쌍과 `화면이나 알림을 보고 먼저 말함` 한 줄, 시각은 찍은 날 |
| `lock-screen.png` | 기본 | 잠금 카드만 — `잠겨 있어요.`·`비밀번호를 넣어 주세요.`, 비밀번호 칸, [확인], [비밀번호를 잊었나요?] |
| `jarvis-confirm.png` | 기본 | 확인 카드만 — 제목 '정말 할까요?'(남은 초), `컴퓨터를 절전 모드로 바꿀까요?`, [아니오]·[네] 둘([네, 다시 묻지 않기] 없음) |

어긋난 그림은 지우고 그 묶음만 다시 찍는다(`--runs`). 보고에 그림마다 한 줄(통과/다시 찍음과 까닭)을 싣는다.

- [ ] **Step 6: 대화 기록 그림 — 점검·검토를 거쳐 함께 넣는다(사용자 확인은 나중에 — 조정자 결정 2026-10-23)**

`<스크래치>\c10shots\final\ko\log.png`·`en\log.png`도 Step 5의 점검(개인정보 먼저 — 예시 대화뿐인지)과 조정자의 검토를 거쳐 Task 5에서 다른 그림과 함께 넣는다 — 사용자의 답을 기다리지 않는다. 예시 대화는 촬영 도구 코드에 고정된 글(`LOG_SAMPLES` — 루시아·지수 / Lucia·Jamie)이고, 이 브랜치는 푸시하지 않아 공개 전에 사용자가 본다. 촬영 목록의 `log.png` 줄은 '사용자 확인 대기'로 적고(Task 5 Step 2), 조정자가 아침 보고에서 두 장을 보여 묻는다 — 사용자가 확인하면 그 줄만 '사용자가 확인했다'로 바꾸는 작은 커밋을, 바꿔 달라고 하면 예시 대화를 고쳐 `previews` 묶음만 다시 찍는다.

- [ ] **Step 7: README 히어로 PNG(크롬 헤드리스)**

```powershell
& $PY docs/brand/generate.py hero
git status --short docs/brand
```

Expected: 첫 명령은 아무것도 찍지 않는다(그림 크기가 1280×400이 아니면 멈춘다), ` M docs/brand/hero.png`·` M docs/brand/hero.svg` 두 줄(글 계획 Task 6이 고친 히어로 글로 다시 그렸다 — 아이콘·정보 탭 배너는 그대로). `docs/brand/hero.png`를 Read 도구로 열어 본다: 슬로건 `바탕화면 위의 Live2D / VRM 캐릭터 · 캐릭터 앱과 서버`, 칩 둘 `캐릭터 앱 · Windows`·`서버 · 관리 패널`, 옛 글('모든 AI 추론은 로컬 GPU에서'·'Client · Unity 6')이 없다, 글자가 잘리지 않는다.

- [ ] **Step 8: 사용자에게 직접 찍는 그림 둘을 부탁한다**

`tray-menu.png`·`chat.png`(한국어·영어)는 Windows 메뉴와 바탕화면 위 장면이라 무인으로 찍지 않는다. 조정자를 거쳐 사용자에게 촬영 목록의 '캐릭터 앱 — 직접 찍는 그림' 절(글 계획 Task 5가 적었다)을 그대로 전한다 — 핵심: 무해한 질문 하나(`안녕! 오늘 기분 어때?`·`Hi! How are you today?`)로, 실제 대화가 아닌 것, 검은 단색 배경, 캐릭터·감정 카드·말풍선·입력창만 잘라 찍기, 트레이 메뉴는 Win+Shift+S 사각형으로 메뉴만(작업표시줄·다른 아이콘 없이), 다 찍으면 언어와 트레이 체크를 되돌리기. 받은 파일 넷은 `<스크래치>\c10shots\byhand\{ko,en}\`에 둔다. 기다리지 않는다 — 받으면 Task 5 Step 5로 넣는다.

---

### Task 5: 그림 넣기 — 다시 찍은 17장·새 그림 2장, 옛 그림 둘 지우기, 새 그림 줄 둘, 촬영 목록 상태, 히어로

Task 4에서 본 그림을 설명서 폴더로 옮기고, 새 그림 둘의 줄을 사용설명서(한·영)에 넣고, 쓰는 곳이 없는 옛 그림 둘을 지우고, 촬영 목록 캐릭터 앱 절의 상태와 진행 표시를 바꾼다. **이 Task의 '바꾸기 전'은 `44d96407`에 'M3C 글 계획'을 적용한 글이다**(그 계획이 쓴 촬영 목록 캐릭터 앱 절과 사용설명서). M3P(관리 패널 그림 — 다른 계획)가 같은 촬영 목록의 관리 패널 절·진행 표시를 고친다 — 이 Task의 블록은 캐릭터 앱 줄만 잡는다(계획을 쓰며 M3P를 먼저 적용한 끝 상태에서도, 이 Task를 먼저 적용한 뒤 M3P를 적용해도 모든 '바꾸기 전'이 한 번씩 맞고 결과가 같았다 — 계획 검증 기록). 블록이 맞지 않으면 짐작해 고치지 말고 멈추고 보고한다.

**Files:**
- Modify(그림): `docs/manual/{ko,en}/images/client/` — 다시 찍은 17장(`settings-character`·`settings-character-2`·`settings-graphics`·`settings-jarvis`·`settings-jarvis-2`·`settings-sound`·`settings-voice`·`settings-server`·`settings-etc`·`settings-lock`·`settings-update`·`settings-reset`·`context-menu`·`mapping`·`log`·`lock-screen`·`jarvis-confirm`), 새 2장(`settings-advanced`·`mapping-advanced`), 지우는 2장(`guide-window`·`log-context-menu`); Step 5에서 사용자의 2장(`tray-menu`·`chat`)
- Modify: `docs/manual/ko/client/guide.md`, `docs/manual/en/client/guide.md`, `docs/manual/SHOTLIST.md`, `docs/brand/hero.svg`·`docs/brand/hero.png`(Task 4 Step 7이 다시 쓴 것), `scripts/docs/shoot_client.py`(`NEW_IMAGES` 비우기 — Step 2)

- [ ] **Step 1: 그림 옮기기와 지우기**

```powershell
$F = "<스크래치>\c10shots\final"
$N = "settings-character", "settings-character-2", "settings-graphics", "settings-jarvis", "settings-jarvis-2", "settings-sound", "settings-voice", "settings-server", "settings-etc", "settings-lock", "settings-update", "settings-reset", "context-menu", "mapping", "log", "lock-screen", "jarvis-confirm", "settings-advanced", "mapping-advanced"
foreach ($l in "ko", "en") { foreach ($n in $N) { Copy-Item "$F\$l\$n.png" "docs/manual/$l/images/client/$n.png" -Force } }
git rm -q docs/manual/ko/images/client/guide-window.png docs/manual/en/images/client/guide-window.png docs/manual/ko/images/client/log-context-menu.png docs/manual/en/images/client/log-context-menu.png
git status --short docs/manual
```

Expected: ` M docs/manual/{ko,en}/images/client/<그림>.png` 34줄(17×2), `?? docs/manual/{ko,en}/images/client/settings-advanced.png`·`mapping-advanced.png` 4줄, `D  …guide-window.png`·`…log-context-menu.png` 4줄. (`log.png`도 함께 옮긴다 — 사용자 확인을 기다리지 않는다, Task 4 Step 6.)

- [ ] **Step 2: 새 그림 줄 둘과 촬영 목록 상태**

사용설명서(한·영): '설정 창' 절의 '고급 설정 보기' 문단 아래에 `settings-advanced.png`, '표정·모션 설정 창' 절의 고급 카드 문단 아래에 `mapping-advanced.png`. 촬영 목록: 절 제목·머리 문장을 '다시 찍음'으로, 다시 찍은 17줄의 상태를 `새 화면 — 완료. 찍는 법: …`(찍는 법은 남긴다 — 다시 찍을 때 쓴다), 새 그림 둘을 `새 그림 — 완료(그림 줄 넣음)`, 지운 둘을 `지움`, `log.png` 줄의 '확인한 뒤 바꾼다' → '확인했다', 진행 표시의 캐릭터 앱 무인 촬영 두 줄과 그림 줄 넣기 한 줄을 `[x]`로. 직접 찍는 그림 둘의 줄은 Step 5에서.

편집 `docs/manual/ko/client/guide.md` — «처음에는 자주 쓰는 항목만 보입니다. 왼쪽 메뉴 맨 아래 **고급 설정 보기**…»:

바꾸기 전:
````markdown
처음에는 자주 쓰는 항목만 보입니다. 왼쪽 메뉴 맨 아래 **고급 설정 보기** 를 켜면 탭마다 세부 항목과 고급 카드, 그리고 '개발자 도구' 탭이 더 나타납니다. 기본 카드 안에 섞인 고급 항목은 카드 맨 아래 작은 '고급' 소제목 밑에 모입니다. 이 스위치는 누르는 즉시 저장되고, 표정·모션 설정 창에도 함께 적용됩니다. 고급 항목 값을 바꿔 둔 채 스위치를 끄면 그 탭 맨 아래에 `고급 설정에서 바꾼 값이 1개 있어요 (파일 색인)` 처럼 알림 줄이 나오고, 옆의 [보기]를 누르면 스위치를 켜고 그 칸으로 갑니다.

**바꾼 내용은 아래쪽 [확인]을 눌러야 저장됩니다.** 저장하지 않은 변경이 있으면 [확인]이 강조되고 그 옆에 `저장하지 않은 변경이 있어요` 가 나옵니다. [취소]는 바꾼 것을 버리고 닫습니다. 오른쪽 위 `X` 나 Esc로 닫을 때 저장하지 않은 변경이 있으면 확인 카드가 [계속 편집] / [버리기] / [저장하고 닫기]를 한 번 묻습니다. 트레이 메뉴의 '설정'은 창이 열려 있으면 앞으로 가져오기만 하고 닫지 않습니다.
````
바꾼 뒤:
````markdown
처음에는 자주 쓰는 항목만 보입니다. 왼쪽 메뉴 맨 아래 **고급 설정 보기** 를 켜면 탭마다 세부 항목과 고급 카드, 그리고 '개발자 도구' 탭이 더 나타납니다. 기본 카드 안에 섞인 고급 항목은 카드 맨 아래 작은 '고급' 소제목 밑에 모입니다. 이 스위치는 누르는 즉시 저장되고, 표정·모션 설정 창에도 함께 적용됩니다. 고급 항목 값을 바꿔 둔 채 스위치를 끄면 그 탭 맨 아래에 `고급 설정에서 바꾼 값이 1개 있어요 (파일 색인)` 처럼 알림 줄이 나오고, 옆의 [보기]를 누르면 스위치를 켜고 그 칸으로 갑니다.

![고급 설정 보기 스위치와 숨긴 값 알림 줄](../images/client/settings-advanced.png)

**바꾼 내용은 아래쪽 [확인]을 눌러야 저장됩니다.** 저장하지 않은 변경이 있으면 [확인]이 강조되고 그 옆에 `저장하지 않은 변경이 있어요` 가 나옵니다. [취소]는 바꾼 것을 버리고 닫습니다. 오른쪽 위 `X` 나 Esc로 닫을 때 저장하지 않은 변경이 있으면 확인 카드가 [계속 편집] / [버리기] / [저장하고 닫기]를 한 번 묻습니다. 트레이 메뉴의 '설정'은 창이 열려 있으면 앞으로 가져오기만 하고 닫지 않습니다.
````

편집 `docs/manual/ko/client/guide.md` — «'고급 설정 보기'를 켜면 카드 둘이 더 나옵니다. '부위별 터치 반응' 은 머…»:

바꾸기 전:
````markdown
'고급 설정 보기'를 켜면 카드 둘이 더 나옵니다. '부위별 터치 반응' 은 머리·몸 같은 부위마다 클릭했을 때의 반응을 따로 정하는 곳입니다. [부위 추가]로 부위를 더하고, 줄마다 [캐릭터에서 고르기]로 캐릭터 위의 부위를 고르고, [모션…]으로 그 부위의 반응을 고르고, [삭제]로 지웁니다(확인 카드를 거칩니다). '진단' 카드는 캐릭터를 불러올 때 남긴 기술 기록이 설정 창 '개발자 도구' 탭의 '캐릭터' 카드에 있다고 알려 줍니다.
````
바꾼 뒤:
````markdown
'고급 설정 보기'를 켜면 카드 둘이 더 나옵니다. '부위별 터치 반응' 은 머리·몸 같은 부위마다 클릭했을 때의 반응을 따로 정하는 곳입니다. [부위 추가]로 부위를 더하고, 줄마다 [캐릭터에서 고르기]로 캐릭터 위의 부위를 고르고, [모션…]으로 그 부위의 반응을 고르고, [삭제]로 지웁니다(확인 카드를 거칩니다). '진단' 카드는 캐릭터를 불러올 때 남긴 기술 기록이 설정 창 '개발자 도구' 탭의 '캐릭터' 카드에 있다고 알려 줍니다.

![표정·모션 설정 창의 고급 카드](../images/client/mapping-advanced.png)
````

편집 `docs/manual/en/client/guide.md` — «At first only the items you use often are sh…»:

바꾸기 전:
````markdown
At first only the items you use often are shown. Turn on **Show advanced** at the bottom of the left menu and each tab shows its detailed items and advanced cards, plus the 'Developer tools' tab. Advanced items inside a basic card gather at the bottom of that card under a small 'Advanced' heading. This switch saves the moment you click it, and it also applies to the expressions & motions window. If you change an advanced value and then turn the switch off, a line such as `Changed in advanced settings: 1 (File index)` appears at the bottom of that tab; its [Show] button turns the switch back on and takes you to the field.

**Changes are only saved when you press [Confirm] at the bottom.** While there are unsaved changes, [Confirm] is highlighted and `Unsaved changes` appears next to it. [Cancel] throws the changes away and closes. If you close with the `X` at the top right or with Esc while there are unsaved changes, a confirmation card asks once: [Keep editing] / [Discard] / [Save & close]. 'Settings' in the tray menu only brings an open window to the front; it does not close it.
````
바꾼 뒤:
````markdown
At first only the items you use often are shown. Turn on **Show advanced** at the bottom of the left menu and each tab shows its detailed items and advanced cards, plus the 'Developer tools' tab. Advanced items inside a basic card gather at the bottom of that card under a small 'Advanced' heading. This switch saves the moment you click it, and it also applies to the expressions & motions window. If you change an advanced value and then turn the switch off, a line such as `Changed in advanced settings: 1 (File index)` appears at the bottom of that tab; its [Show] button turns the switch back on and takes you to the field.

![The Show advanced switch and the hidden-value line](../images/client/settings-advanced.png)

**Changes are only saved when you press [Confirm] at the bottom.** While there are unsaved changes, [Confirm] is highlighted and `Unsaved changes` appears next to it. [Cancel] throws the changes away and closes. If you close with the `X` at the top right or with Esc while there are unsaved changes, a confirmation card asks once: [Keep editing] / [Discard] / [Save & close]. 'Settings' in the tray menu only brings an open window to the front; it does not close it.
````

편집 `docs/manual/en/client/guide.md` — «With 'Show advanced' on, two more cards appe…»:

바꾸기 전:
````markdown
With 'Show advanced' on, two more cards appear. 'Touch reactions by part' is where you set separate click reactions for parts such as the head or body. Add a part with [Add part], then on each row pick the part on the character with [Pick on character], choose its reactions with [Motions...] and remove it with [Delete] (after a confirmation card). The 'Diagnostics' card points you to the 'Character' card on the 'Developer tools' tab of the settings window, where the technical records from loading the character are kept.
````
바꾼 뒤:
````markdown
With 'Show advanced' on, two more cards appear. 'Touch reactions by part' is where you set separate click reactions for parts such as the head or body. Add a part with [Add part], then on each row pick the part on the character with [Pick on character], choose its reactions with [Motions...] and remove it with [Delete] (after a confirmation card). The 'Diagnostics' card points you to the 'Character' card on the 'Developer tools' tab of the settings window, where the technical records from loading the character are kept.

![Advanced cards of the expressions & motions window](../images/client/mapping-advanced.png)
````

편집 `docs/manual/SHOTLIST.md` — «## 캐릭터 앱 (무인 촬영 — 2026-10 캐릭터 앱 개편으로 대부분 다시 …»:

바꾸기 전:
````markdown
## 캐릭터 앱 (무인 촬영 — 2026-10 캐릭터 앱 개편으로 대부분 다시 찍기)

캐릭터 앱이 사용자 중심 화면으로 바뀌어(설정 창 11탭과 '고급 설정 보기', 트레이·우클릭 메뉴 새 이름, 대화 기록 창, 표정·모션 설정 창, 확인 카드) 지금 있는 캐릭터 앱 그림은 대부분 **옛 화면**입니다(2026-09 촬영). 설명서 글은 새 화면에 맞춰 고쳤으니 그림만 다시 찍으면 됩니다. 한국어·영어 두 벌, 저장 위치는 `docs/manual/ko/images/client/` · `docs/manual/en/images/client/` 이고 파일 이름은 아래 `파일` 칸 그대로입니다.
````
바꾼 뒤:
````markdown
## 캐릭터 앱 (무인 촬영 — 2026-10 캐릭터 앱 개편 뒤 다시 찍음)

캐릭터 앱이 사용자 중심 화면으로 바뀌어(설정 창 11탭과 '고급 설정 보기', 트레이·우클릭 메뉴 새 이름, 대화 기록 창, 표정·모션 설정 창, 확인 카드) 그림을 새 화면·예시 데이터로 다시 찍었습니다(2026-09에 찍은 옛 화면 그림을 바꿨다). 한국어·영어 두 벌, 저장 위치는 `docs/manual/ko/images/client/` · `docs/manual/en/images/client/` 이고 파일 이름은 아래 `파일` 칸 그대로입니다.
````

편집 `docs/manual/SHOTLIST.md` — «| jarvis-confirm.png | 자비스 확인 창(컴퓨터를 절전 모드로 …»:

바꾸기 전:
````markdown
| `jarvis-confirm.png` | 자비스 확인 창(`컴퓨터를 절전 모드로 바꿀까요?`) | client/guide.md 자비스, client/jarvis.md | 다시 찍기 — `-jarvisconfirmpreview`(도구를 실행하지 않고 확인 창만 띄웠다 닫는다). 확인 문장이 사람 말로 바뀌었다(옛 그림의 `전원 동작 'sleep'을(를) 실행할까요?`) |
| `tray-menu.png` | 트레이 아이콘 메뉴(일곱 묶음 22항목) | client/guide.md 시스템 트레이 메뉴, getting-started/first-run.md | **직접 찍기**(아래 '직접 찍는 그림') — Windows 메뉴라 앱 창 사각형으로 찍을 수 없다 |
| `context-menu.png` | 캐릭터 우클릭 메뉴 | client/guide.md 캐릭터 조작 | 다시 찍기 — `-contextmenu` |
| `settings-character.png` | 캐릭터 탭 위쪽(기본 보기) | client/guide.md 캐릭터 바꾸기, 저장소 README | 다시 찍기 — `-settingstab Live2D` |
| `settings-character-2.png` | 캐릭터 탭 아래쪽(말풍선·입력·반응, 기본 보기) | client/guide.md 반응 | 다시 찍기 — `-settingstab Live2Db` |
| `settings-graphics.png` | 그래픽 탭(고급 보기 — 프레임·세부 카드까지) | client/guide.md 그래픽 설정 | 다시 찍기 — `-uiview advanced -settingstab Graphic` |
| `settings-jarvis.png` | 자비스 탭 위쪽(기본 보기) | client/guide.md 자비스, 저장소 README | 다시 찍기 — `-settingstab Jarvis` |
| `settings-jarvis-2.png` | 자비스 탭 고급 카드(묻기 세부~도구 허용) | client/guide.md 자비스 | 다시 찍기 — `-uiview advanced -settingstab Jarvism` |
| `settings-sound.png` | 소리·마이크 탭 위쪽(스피커·마이크) | client/guide.md 소리 설정 | 다시 찍기 — `-settingstab Voice` |
| `settings-voice.png` | 소리·마이크 탭 아래쪽(이름 부르면 대답·내 목소리만 듣기) | client/guide.md 목소리로 말 걸기 | 다시 찍기 — `-settingstab Voiceb` |
| `settings-server.png` | 서버 연결 탭(서버 주소 칸 비움 — 서버가 꺼진 화면) | client/guide.md 서버 연결, getting-started/install-client.md | 다시 찍기 — `-settingstab Server`(맨 아래 `고급 설정에서 바꾼 값이 1개 있어요 (포트 번호)` 는 확인용 설정의 포트 탓 — 그대로 둔다) |
| `settings-etc.png` | 일반 탭 가운데(리얼톡 카드, 고급 보기) | client/guide.md 리얼톡, tuning/realtalk.md | 다시 찍기 — `-uiview advanced -settingstab Etcm` |
| `settings-lock.png` | 잠금 탭(잠금·비밀번호 바꾸기) | client/guide.md 잠금과 비밀번호 | 다시 찍기 — `-settingstab Lock` |
| `settings-update.png` | 업데이트 탭 | client/guide.md 업데이트 | 다시 찍기 — `-settingstab Update` |
| `settings-reset.png` | 일반 탭 맨 아래 '설정 초기화' 확인 카드를 펼친 화면 | client/guide.md 설정 초기화 | 다시 찍기 — `-confirmpreview reset` |
| `mapping.png` | 표정·모션 설정 창(기본 보기) | client/guide.md 표정·모션 설정 창 | 다시 찍기 — `-mappingwindow` |
| `log.png` | 대화 기록 창(왼쪽 대화 목록과 말풍선 몇 줄) | client/guide.md 대화 기록 창 | 다시 찍기 — `-logsample <예시 파일>`(**예시 대화만** — 촬영 도구가 쓰는 예시 파일, 실제 대화 금지, 서버에 보내지도 저장하지도 않는다). 사용자가 그림을 확인한 뒤 바꾼다 |
| `lock-screen.png` | 잠금 화면(비밀번호 입력 대기) | client/guide.md 잠금과 비밀번호 | 다시 찍기 — `-lockpreview`(잠그지 않고 잠금 화면만 보였다 숨긴다) |
| `guide-window.png` | 옛 가이드 창 | 쓰는 곳 없음(도움말은 설정 창 '도움말' 탭) | 지우기 |
| `log-context-menu.png` | 옛 로그 창 우클릭 메뉴 | 쓰는 곳 없음(메뉴는 글 표로 설명) | 지우기 |
| `settings-advanced.png` | **새 그림** — 왼쪽 메뉴 맨 아래 '고급 설정 보기'와 숨긴 값 알림 줄이 보이는 설정 창 | client/guide.md 설정 창 | 찍은 뒤 그림 줄을 넣는다 — 자비스 탭 아래쪽 `-settingstab Jarvisb`(기본 보기 — 확인용 설정은 파일 색인을 꺼 두어 `(파일 색인)` 알림 줄이 보인다) |
| `mapping-advanced.png` | **새 그림** — 표정·모션 설정 창 고급 카드(부위별 터치 반응·진단) | client/guide.md 표정·모션 설정 창 | 찍은 뒤 그림 줄을 넣는다 — `-uiview advanced -mappingwindow` |
````
바꾼 뒤:
````markdown
| `jarvis-confirm.png` | 자비스 확인 창(`컴퓨터를 절전 모드로 바꿀까요?`) | client/guide.md 자비스, client/jarvis.md | 새 화면 — 완료. 찍는 법: `-jarvisconfirmpreview`(도구를 실행하지 않고 확인 창만 띄웠다 닫는다). 확인 문장이 사람 말로 바뀌었다(옛 그림의 `전원 동작 'sleep'을(를) 실행할까요?`) |
| `tray-menu.png` | 트레이 아이콘 메뉴(일곱 묶음 22항목) | client/guide.md 시스템 트레이 메뉴, getting-started/first-run.md | **직접 찍기**(아래 '직접 찍는 그림') — Windows 메뉴라 앱 창 사각형으로 찍을 수 없다 |
| `context-menu.png` | 캐릭터 우클릭 메뉴 | client/guide.md 캐릭터 조작 | 새 화면 — 완료. 찍는 법: `-contextmenu` |
| `settings-character.png` | 캐릭터 탭 위쪽(기본 보기) | client/guide.md 캐릭터 바꾸기, 저장소 README | 새 화면 — 완료. 찍는 법: `-settingstab Live2D` |
| `settings-character-2.png` | 캐릭터 탭 아래쪽(말풍선·입력·반응, 기본 보기) | client/guide.md 반응 | 새 화면 — 완료. 찍는 법: `-settingstab Live2Db` |
| `settings-graphics.png` | 그래픽 탭(고급 보기 — 프레임·세부 카드까지) | client/guide.md 그래픽 설정 | 새 화면 — 완료. 찍는 법: `-uiview advanced -settingstab Graphic` |
| `settings-jarvis.png` | 자비스 탭 위쪽(기본 보기) | client/guide.md 자비스, 저장소 README | 새 화면 — 완료. 찍는 법: `-settingstab Jarvis` |
| `settings-jarvis-2.png` | 자비스 탭 고급 카드(묻기 세부~도구 허용) | client/guide.md 자비스 | 새 화면 — 완료. 찍는 법: `-uiview advanced -settingstab Jarvism` |
| `settings-sound.png` | 소리·마이크 탭 위쪽(스피커·마이크) | client/guide.md 소리 설정 | 새 화면 — 완료. 찍는 법: `-settingstab Voice` |
| `settings-voice.png` | 소리·마이크 탭 아래쪽(이름 부르면 대답·내 목소리만 듣기) | client/guide.md 목소리로 말 걸기 | 새 화면 — 완료. 찍는 법: `-settingstab Voiceb` |
| `settings-server.png` | 서버 연결 탭(서버 주소 칸 비움 — 서버가 꺼진 화면) | client/guide.md 서버 연결, getting-started/install-client.md | 새 화면 — 완료. 찍는 법: `-settingstab Server`(맨 아래 `고급 설정에서 바꾼 값이 1개 있어요 (포트 번호)` 는 확인용 설정의 포트 탓 — 그대로 둔다) |
| `settings-etc.png` | 일반 탭 가운데(리얼톡 카드, 고급 보기) | client/guide.md 리얼톡, tuning/realtalk.md | 새 화면 — 완료. 찍는 법: `-uiview advanced -settingstab Etcm` |
| `settings-lock.png` | 잠금 탭(잠금·비밀번호 바꾸기) | client/guide.md 잠금과 비밀번호 | 새 화면 — 완료. 찍는 법: `-settingstab Lock` |
| `settings-update.png` | 업데이트 탭 | client/guide.md 업데이트 | 새 화면 — 완료. 찍는 법: `-settingstab Update` |
| `settings-reset.png` | 일반 탭 맨 아래 '설정 초기화' 확인 카드를 펼친 화면 | client/guide.md 설정 초기화 | 새 화면 — 완료. 찍는 법: `-confirmpreview reset` |
| `mapping.png` | 표정·모션 설정 창(기본 보기) | client/guide.md 표정·모션 설정 창 | 새 화면 — 완료. 찍는 법: `-mappingwindow` |
| `log.png` | 대화 기록 창(왼쪽 대화 목록과 말풍선 몇 줄) | client/guide.md 대화 기록 창 | 새 화면 — 완료. 찍는 법: `-logsample <예시 파일>`(**예시 대화만** — 촬영 도구가 쓰는 예시 파일, 실제 대화 금지, 서버에 보내지도 저장하지도 않는다). 사용자 확인 대기(넣기 전에 예시 대화뿐인지 한 장씩 검토했다 — Task 4 Step 6) |
| `lock-screen.png` | 잠금 화면(비밀번호 입력 대기) | client/guide.md 잠금과 비밀번호 | 새 화면 — 완료. 찍는 법: `-lockpreview`(잠그지 않고 잠금 화면만 보였다 숨긴다) |
| `guide-window.png` | 옛 가이드 창 | 쓰는 곳 없음(도움말은 설정 창 '도움말' 탭) | 지움 |
| `log-context-menu.png` | 옛 로그 창 우클릭 메뉴 | 쓰는 곳 없음(메뉴는 글 표로 설명) | 지움 |
| `settings-advanced.png` | **새 그림** — 왼쪽 메뉴 맨 아래 '고급 설정 보기'와 숨긴 값 알림 줄이 보이는 설정 창 | client/guide.md 설정 창 | 새 그림 — 완료(그림 줄 넣음). 찍는 법: 자비스 탭 아래쪽 `-settingstab Jarvisb`(기본 보기 — 확인용 설정은 파일 색인을 꺼 두어 `(파일 색인)` 알림 줄이 보인다) |
| `mapping-advanced.png` | **새 그림** — 표정·모션 설정 창 고급 카드(부위별 터치 반응·진단) | client/guide.md 표정·모션 설정 창 | 새 그림 — 완료(그림 줄 넣음). 찍는 법: `-uiview advanced -mappingwindow` |
````

편집 `docs/manual/SHOTLIST.md` — «- [ ] 캐릭터 앱 무인 촬영 — 한국어('캐릭터 앱' 표의 '다시 찍기'와 …»:

바꾸기 전:
````markdown
- [ ] 캐릭터 앱 무인 촬영 — 한국어('캐릭터 앱' 표의 '다시 찍기'와 새 그림, '캐릭터 앱 — 찍기 전에' 먼저)
- [ ] 캐릭터 앱 무인 촬영 — 영어
````
바꾼 뒤:
````markdown
- [x] 캐릭터 앱 무인 촬영 — 한국어('캐릭터 앱' 표의 '다시 찍기'와 새 그림, '캐릭터 앱 — 찍기 전에' 먼저)
- [x] 캐릭터 앱 무인 촬영 — 영어
````

편집 `docs/manual/SHOTLIST.md` — «- [ ] 캐릭터 앱 그림 줄 넣기(새 그림 둘), guide-window.pn…»:

바꾸기 전:
````markdown
- [ ] 캐릭터 앱 그림 줄 넣기(새 그림 둘), `guide-window.png`·`log-context-menu.png` 지우기(한국어·영어)
````
바꾼 뒤:
````markdown
- [x] 캐릭터 앱 그림 줄 넣기(새 그림 둘), `guide-window.png`·`log-context-menu.png` 지우기(한국어·영어)
````

촬영 도구의 '아직 없는 새 그림' 목록을 비운다 — 새 그림 둘이 이제 설명서 폴더에 있다(그대로 두면 `scripts/docs/test_shoot_client.py`의 `test_every_image_once_and_only_manual_names`가 새 그림이 이미 있다고 실패한다 — 조정자가 HEAD 재생에서 찾음):

편집 `scripts/docs/shoot_client.py` — «NEW_IMAGES = ("settings-advanced", "mapping-advanced")…»:

바꾸기 전:
````python
NEW_IMAGES = ("settings-advanced", "mapping-advanced")      # 설명서에 아직 없는 새 그림(그 밖의 이름은 이미 있는 그림을 다시 찍는다)
````
바꾼 뒤:
````python
NEW_IMAGES = ()                                             # 설명서에 아직 없는 새 그림(그 밖의 이름은 이미 있는 그림을 다시 찍는다) — settings-advanced·mapping-advanced는 M3C 그림 계획 Task 5에서 넣었다
````

- [ ] **Step 3: 확인**

```powershell
& $PY scripts/docs/check_manual.py docs/manual/ko docs/manual/en
Select-String -Path docs/manual/ko/client/guide.md,docs/manual/en/client/guide.md -Encoding UTF8 -Pattern 'settings-advanced\.png|mapping-advanced\.png' | Measure-Object | Select-Object -ExpandProperty Count
Select-String -Path docs/manual/ko/*.md,docs/manual/en/*.md,docs/manual/ko/*/*.md,docs/manual/en/*/*.md,README.md -Encoding UTF8 -Pattern 'guide-window\.png|log-context-menu\.png'
(Select-String -Path docs/manual/SHOTLIST.md -Encoding UTF8 -Pattern '^\| `[a-z0-9-]+\.png` .*\| 다시 찍기 —').Count
& $PY -m pytest scripts/docs -p no:cacheprovider -q
```

Expected: `[docs\manual\ko] 통과`·`[docs\manual\en] 통과`(그림 줄이 가리키는 파일이 모두 있다 — 새 그림 둘 포함), `4`, 그다음은 아무것도 찍지 않는다(지운 그림을 가리키는 줄이 없다 — 촬영 목록의 '지움' 줄은 이 경로 밖), `0`(다시 찍기로 남은 캐릭터 앱 줄이 없다), 마지막은 `passed`만(M3P 끝 `28ac91cb` 위에서 `72 passed` — M3P 60 + 촬영 도구 12; 새 그림을 넣고 `NEW_IMAGES`를 비운 뒤에도 촬영 도구 테스트가 통과한다).

- [ ] **Step 4: 커밋**

커밋 메시지 `c10_t5_msg.txt`:

```text
docs(manual): 캐릭터 앱 그림을 새 화면으로(한·영 19장씩 — 설정 창 탭 12장·설정 초기화 카드·우클릭 메뉴·표정·모션 설정 창·대화 기록 창(예시 대화 — 사용자 확인 대기)·잠금 화면·자비스 확인 창, 새 그림 settings-advanced(자비스 탭 아래쪽의 숨긴 값 알림 줄과 '고급 설정 보기')·mapping-advanced(표정·모션 창 고급 카드) — 확인용 빌드를 scripts/docs/shoot_client.py로 무인 촬영하고 한 장씩 검토), 새 그림 줄 둘(사용설명서 '설정 창'·'표정·모션 설정 창'), 쓰는 곳 없는 옛 그림 둘(guide-window·log-context-menu) 지움, 촬영 목록 캐릭터 앱 절 상태·진행 표시, README 히어로 PNG 다시 뽑음(generate.py hero — 두 프로그램 슬로건·칩), 촬영 도구의 '아직 없는 새 그림' 목록을 비움(shoot_client.NEW_IMAGES — 새 그림 둘이 이제 설명서에 있다) — 덩어리 3 M3C 그림 계획

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

```powershell
git add docs/manual/ko/images/client docs/manual/en/images/client docs/manual/ko/client/guide.md docs/manual/en/client/guide.md docs/manual/SHOTLIST.md docs/brand/hero.svg docs/brand/hero.png scripts/docs/shoot_client.py
git status --short
git commit -F <스크래치>\c10_t5_msg.txt
```

Expected: `git status --short`가 비었다(`?? result.json`(있다면) 말고). 그림 폴더째 `git add`하므로 지운 둘도 함께 들어간다.

- [ ] **Step 5: 사용자가 직접 찍은 그림 둘(받았을 때)**

Task 4 Step 8의 파일 넷을 받았을 때 한다(아직이면 이 Step을 남겨 두고 Task 6으로 간다 — 보고에 적는다). 먼저 Task 4 Step 5의 개인정보 넷을 이 그림에도 똑같이 본다 — 특히 작업표시줄·다른 프로그램 아이콘·시계·바탕화면·계정 이름이 없는지, `chat.png`의 대화가 무해한 질문 하나인지(일정·이름·파일 이름 없음). 걸리면 넣지 않고 사용자에게 다시 부탁한다.

```powershell
foreach ($l in "ko", "en") { foreach ($n in "tray-menu", "chat") { Copy-Item "<스크래치>\c10shots\byhand\$l\$n.png" "docs/manual/$l/images/client/$n.png" -Force } }
git status --short docs/manual
```

Expected: ` M` 넷(`tray-menu.png`·`chat.png` 한·영).

편집 `docs/manual/SHOTLIST.md` — «| chat.png | 말풍선에 답이 떠 있고 감정 카드가 보이는 대화 | cl…»:

바꾸기 전:
````markdown
| `chat.png` | 말풍선에 답이 떠 있고 감정 카드가 보이는 대화 | client/guide.md 대화하기, getting-started/first-run.md, 저장소 README | **직접 찍기**(아래 '직접 찍는 그림') — 옛 그림의 답에 옛 이름 '관찰 모드'(지금은 리얼톡)가 보이고, 빈 입력창의 흐린 안내 글이 없다 |
````
바꾼 뒤:
````markdown
| `chat.png` | 말풍선에 답이 떠 있고 감정 카드가 보이는 대화 | client/guide.md 대화하기, getting-started/first-run.md, 저장소 README | 새 화면 — 완료(사용자가 직접 찍음 — 아래 '직접 찍는 그림') |
````

편집 `docs/manual/SHOTLIST.md` — «| tray-menu.png | 트레이 아이콘 메뉴(일곱 묶음 22항목) | c…»:

바꾸기 전:
````markdown
| `tray-menu.png` | 트레이 아이콘 메뉴(일곱 묶음 22항목) | client/guide.md 시스템 트레이 메뉴, getting-started/first-run.md | **직접 찍기**(아래 '직접 찍는 그림') — Windows 메뉴라 앱 창 사각형으로 찍을 수 없다 |
````
바꾼 뒤:
````markdown
| `tray-menu.png` | 트레이 아이콘 메뉴(일곱 묶음 22항목) | client/guide.md 시스템 트레이 메뉴, getting-started/first-run.md | 새 화면 — 완료(사용자가 직접 찍음 — 아래 '직접 찍는 그림') |
````

편집 `docs/manual/SHOTLIST.md` — «- [ ] 캐릭터 앱 직접 촬영 — tray-menu.png·chat.png(한…»:

바꾸기 전:
````markdown
- [ ] 캐릭터 앱 직접 촬영 — `tray-menu.png`·`chat.png`(한국어·영어)
````
바꾼 뒤:
````markdown
- [x] 캐릭터 앱 직접 촬영 — `tray-menu.png`·`chat.png`(한국어·영어)
````

커밋 메시지 `c10_t5b_msg.txt`:

```text
docs(manual): 캐릭터 앱 그림 — 사용자가 직접 찍은 트레이 메뉴·대화 장면(한·영 — 무해한 질문 하나, 검은 단색 배경, 메뉴·장면만), 촬영 목록 상태·진행 표시 — 덩어리 3 M3C 그림 계획

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

```powershell
& $PY scripts/docs/check_manual.py docs/manual/ko docs/manual/en
git add docs/manual/ko/images/client/tray-menu.png docs/manual/en/images/client/tray-menu.png docs/manual/ko/images/client/chat.png docs/manual/en/images/client/chat.png docs/manual/SHOTLIST.md
git status --short
git commit -F <스크래치>\c10_t5b_msg.txt
```

Expected: `통과` 둘, `git status --short`가 비었다.

---

### Task 6: 마무리 — 전체 확인과 보고

**Files:** 저장소 변경 없음.

- [ ] **Step 1: 검사기·테스트·커밋**

```powershell
& $PY scripts/docs/check_manual.py docs/manual/ko docs/manual/en
& $PY -m pytest scripts/docs scripts/i18n scripts/ui -p no:cacheprovider -q
& $PY scripts/i18n/i18n_scan.py report
& $PY scripts/ui/check_client_copy.py
Push-Location OpenMascotAI_Server; & $PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py tests/hardware/test_gpu_roles.py -p no:cacheprovider -q; Pop-Location
git log --oneline -12
git status --short
```

Expected: `통과` 둘, Task 2 Step 3의 수 그대로(계획을 쓸 때 `44d96407` + 이 계획 + 'M3C 글 계획'에서 `333 passed, 3 skipped` — 글 계획은 테스트를 더하지 않는다; M3P 끝 `28ac91cb` 위에서는 `350 passed, 3 skipped` — 조정자가 재생 사본에서 확인), `pending 0개 · keep 71개`·`OK`, `위반 3건 · 기준치 0건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`, `240 passed`(관리 패널 정적 테스트 둘 229 — 글 계획 Task 6이 고친 `docs/brand/generate.py`를 읽는다 — 와 그래픽카드 용도 11), 커밋에 이 계획의 넷(Task 0·1·2·5 — 사용자 그림을 넣었으면 다섯)과 글 계획의 일곱이 보인다, `git status --short`는 비었다.

- [ ] **Step 2: 보고**

보고에 싣는다: 커밋 목록, Task 3의 EditMode 수·빌드 결과·실빌드 시험, Task 4의 묶음 열두 줄과 그림마다 한 줄(통과/다시 찍음), `log.png`(사용자 확인 대기 — 조정자가 아침 보고에서 묻는다), 히어로 PNG, 사용자가 직접 찍는 그림 둘의 상태(받아 넣었는지, 아직인지), 확인용 설정 탓으로 그림에 남긴 것 셋(서버 연결 탭 `(포트 번호)` 알림 줄·업데이트 탭 '시작할 때 확인' 꺼짐·자비스 탭 `(파일 색인)` 알림 줄 — 마지막은 새 그림의 주제), 이 계획에서 정한 것과 다른 것(있다면).

---

## C10이 바꾸는 글과 'M3C 글 계획'

글 계획은 이 계획의 Task 0~2(캐릭터 앱 C10) 뒤에 돈다. 글 계획이 기대는 C10의 글은 둘이다(글 계획의 'C10에 기대는 이름' 표 — 준비 Step 2가 번역 표로 확인한다): 한 건 삭제 확인 글(괄호 없이 — 설명서의 '대화 한 건 삭제' 행이 한 건을 풀어 쓴다)과 자비스 종료·재시작 확인 글('캐릭터 앱' — 설명서의 자비스 명령 사전 세 줄). 잠금 영어 줄·멈춘 뒤 상태 줄·움직임 영어 이름표·주석 둘은 설명서가 인용하지 않는다 — 3D 기본 제공 움직임 이름은 한국어·영어 모두 옮겨 쓰지 않는다(실측 전 짐작 — 점검표 26). 글 계획은 촬영 목록과 설명서 원본 안내에 촬영 도구(`scripts/docs/shoot_client.py`)와 검사 인자 셋을 그대로 적는다(이 계획 Task 1·2가 먼저 들어온다).

## M3P와 같은 파일

| 파일 | 이 계획 | M3P |
|---|---|---|
| `docs/manual/SHOTLIST.md` | Task 5 — 캐릭터 앱 절(글 계획이 쓴 절)의 제목·머리 문장·표 상태와 진행 표시의 캐릭터 앱 줄 넷(무인 둘·그림 줄 넣기 하나 — Step 2, 직접 촬영 하나 — Step 5) | 관리 패널 절·'촬영 전 확인'·3차 목록·진행 표시의 관리 패널 줄(Task 3·4) |
| `scripts/docs/` | Task 2 — 새 파일 둘(`shoot_client.py`·`test_shoot_client.py`)만(Task 5가 `shoot_client.py`의 `NEW_IMAGES` 한 줄을 비운다). 관리 패널 촬영 도구의 `SESSION_SAMPLES`(대화 목록 예시 제목)·`_utf8_stdout`을 읽는다 | `shoot_server.py`·`run_manager.py`·새 `seed_shots.py`와 테스트(Task 1) — 위 둘의 이름은 그대로 둔다(계획을 쓰며 M3P 끝 상태의 `shoot_server.py`로도 이 계획의 테스트 12개가 통과했다) |

## 이 계획에서 정한 것(조정자 메모가 정하지 않은 부분)

- **Task 나눔**: 코드 셋(C9 후속 — Task 0, 검사 인자 — Task 1, 촬영 도구 — Task 2)을 따로 커밋하고, 무거운 확인을 그 뒤 한 번(Task 3), 촬영(Task 4)·그림 넣기(Task 5 — 사용자 그림은 따로 커밋)·마무리(Task 6). 조정자 차례대로 글 계획이 Task 3과 4 사이에 든다.
- **멈춘 뒤 상태 줄의 버튼 이름**: 흐름을 시작할 때(버튼 글이 '취소'로 바뀌기 전) 그 버튼의 지금 이름을 기억한다 — 등록이면 서버 상태가 정한 등록 버튼 문구('등록'·'재등록', `Derive`가 정해 `SetButtonsFrom`이 단 것), 보정이면 '보정'. 이름 고르기는 순수 함수(`SpeakerCardButtons.FlowLabel`)로 떼어 테스트하고, 보정 버튼 문구는 상수 하나(`LabelCalibrate`)로 모았다(만들 때·흐름이 끝날 때 같은 글).
- **영어 움직임 이름표**: 동명사 낱말로 시작하는 한 꼴 — 이미 그런 10개는 두고 42개를 바꿨다. 자동 생성 이름표의 영어와 같은 글은 피했고(두리번거리기 → 'Glancing around' 등), 3D와 같은 번역 키인 2D 자동 생성 '발 구르며 화내기 (아래 3단계)'의 영어도 함께 바뀐다(2D 이름표의 영어는 실측 때 함께 맞춘다 — 스펙 §15). EditMode는 첫 낱말이 -ing로 끝나고 영어끼리 겹치지 않는지만 본다(이름 자체는 실측 전 짐작).
- **`-logsample` 파일 꼴과 예시 대화**: 칸 이름은 서버 응답 그대로(`JsonUtility` — 새 칸 이름을 만들지 않는다). 예시 파일은 저장소에 두지 않고 촬영 도구가 실행마다 쓴다 — 시각이 찍는 날 기준이라 대화 목록의 시각 꼴(오늘이면 'HH:mm')이 자연스럽다. 지금 대화에 캐릭터가 먼저 건 말 한 줄을 넣었다(설명서가 그 줄의 모습을 말한다). 대화 경계선(`window_start_log_id`)은 그리지 않는다 — 세 줄짜리 대화에서 경계선은 실제와 다르다. 대화 제목은 관리 패널 그림의 대화 목록과 같은 셋(`shoot_server.SESSION_SAMPLES`)을 가져다 써 두 그림이 같은 예시를 말한다.
- **예시 모드에서 막는 길**: 서버로 가는 길 여덟(재조회·대화 목록·푸시·전환·이름 바꾸기·세션 삭제·새 대화·한 건/전체 삭제)을 맨 앞에서 막고 로그 한 줄을 남긴다 — 예시 대화 위에 실제 대화가 섞이거나, 예시 id로 실제 기록을 지우는 일이 없게. 검색·'대화만 보기'는 받아 둔 예시 안에서 돈다(서버에 묻는 검색은 재조회라 막힌다).
- **잠금 미리보기**: 잠금 상태를 바꾸지 않는다 — 잠금 플래그·저장·녹음 멈춤·다른 창 닫기·포커스를 하지 않고 잠금 패널과 카드만 보였다 숨긴다. 그래서 미리보기 중에 앱이 잠긴 것으로 보이지 않고(트레이·단축키 그대로), 끝나도 되돌릴 것이 없다.
- **자비스 확인 미리보기**: 실제 확인 패널(`JarvisConfirmPanel`)을 그대로 쓰고 요청은 실제 디스패처와 같은 함수로 만든다(문장 `BuildConfirmMessage`, [네, 다시 묻지 않기] 여부 `CanRememberGroup`) — 그림이 실제 확인과 같다. 자비스 모드가 꺼진 확인용 설정에서도 패널은 늘 있다. 진짜 확인이 떠 있으면 띄우지 않고 닫지 않는다.
- **촬영 도구를 저장소에**: 그림은 다시 찍게 되고(관리 패널과 같다), 거부 규칙·예시 대화·그림 이름이 저장소 코드·그림 폴더와 어긋나지 않게 테스트로 묶는다. 무거운 부분(띄우고 찍기)은 테스트하지 않는다 — Task 3의 실빌드 시험이 본다.
- **창 크기**: 확인용 설정에 창 크기를 넣지 않는다 — 사용자가 처음 보는 크기 그대로 찍고, 긴 탭은 위·아래 두 장(촬영 목록 표 그대로). C9의 확인 캡처는 창을 화면 높이까지 키웠지만 그것은 글 쏟기·넘침 확인용이었다.
- **새 그림 `settings-advanced.png`는 자비스 탭 아래쪽**: 사용설명서의 숨긴 값 알림 예시(`(파일 색인)`)와 같은 줄이 확인용 설정(파일 색인 끔)에서 바로 나오고, 왼쪽 아래 '고급 설정 보기' 스위치가 함께 보인다. 글 계획의 촬영 목록 줄도 그렇게 적었다.
- **확인용 설정이 남기는 흔적은 그대로 둔다**: 서버 연결 탭 기본 보기의 `(포트 번호)` 알림 줄(포트 47546 — 고급 보기로 찍으면 확인용 포트 숫자가 보인다), 업데이트 탭의 '시작할 때 확인' 꺼짐(시작할 때 인터넷에 묻지 않게), 자비스 탭의 `(파일 색인)` 알림 줄(사용자 폴더를 색인하지 않게 — 새 그림의 주제). 사용자의 서버 포트(3545)를 쓰거나 인터넷·사용자 폴더를 건드리는 쪽보다 이쪽이 안전하다.
- **개인정보 검사는 글 쏟기로**: 그림 속 글자를 읽지 않고(문자 인식 없음) 앱이 쏟은 그 창의 글로 본다 — 그래서 사용자 데이터로 빠지는 칸(장치 이름·대화 내용)은 사람이 그림으로 본다(Task 4 점검표). 개인정보 모양이 보이면 그 실행의 그림을 지우고 실패한다(가리지 않는다 — 관리 패널 도구는 가리고 찍지만, 캐릭터 앱 화면은 확인용 설정이라 가릴 것이 없어야 맞다).
- **히어로 PNG는 촬영 Task에서**: 크롬 헤드리스라 무겁고, 글 계획 Task 6이 고친 히어로 글이 있어야 한다.
- **사용자 그림은 기다리지 않는다**: 무인 그림을 먼저 넣고, 사용자 그림 둘은 받은 뒤 따로 커밋한다(촬영 목록의 진행 표시도 그때).
- **C9 검토가 짚지 않은 낡은 주석**: 조정자가 짚은 `Intro/UpdateChecker.cs` 한 줄만 고쳤다. `Intro/IntroView.cs`·`Editor/IntroSceneBaker.cs` 주석에도 '[그래도 시작]'(씬의 계속 버튼 옛 글)이 남아 있다 — 계획을 쓰며 찾았지만 손대지 않고 보고한다. **조정자 결정(2026-10-23): 그대로 둔다** — 씬은 지금도 계속 버튼에 '그래도 시작'을 굽고(`Editor/IntroSceneBaker`) 런타임이 실패 화면에 맞는 이름으로 바꿔 단다(`Settings/SettingsLayoutSpec`의 씬 옛 글 표) — 두 주석은 씬 물체의 구운 글을 말한다.
- **대화 기록 그림은 기다리지 않는다(조정자 결정 2026-10-23)**: 처음 계획은 `log.png`를 사용자가 확인한 뒤에 넣었지만, 확인을 기다리는 동안의 촬영 목록 글·커밋이 없었다. 예시 대화는 촬영 도구 코드의 고정 글이고 이 브랜치는 푸시하지 않으므로, 다른 그림처럼 점검·검토를 거쳐 함께 넣고 촬영 목록에 '사용자 확인 대기'로 적는다(Task 4 Step 6 — 사용자 확인은 아침 보고에서).
- **새 그림을 넣으면 `NEW_IMAGES`를 비운다(조정자 — HEAD 재생에서 찾음)**: 촬영 도구 테스트 `test_every_image_once_and_only_manual_names`는 새 그림 둘이 아직 설명서에 없어야 통과한다 — Task 5 Step 1이 그림을 넣으면 실패하므로 Step 2에서 `NEW_IMAGES = ()`로 비운다(Task 5 커밋에 함께).

## 이 계획이 하지 않는 것

- 조정자가 '지금 아님'으로 정한 것: 영어 도구 허용 줄 `This app - show/hide, modes, position, character, quit`에 'restart'를 더하기, 내부·옛 영어 탭 이름의 " tab" 떼기, 가드 테스트 다지기(2단계).
- 그림으로 남기지 않는 화면: 시작 화면(바탕화면이 함께 찍힌다), 도움말·정보·개발자 도구 탭(글이 전부이거나 경로가 든 기록), 대화 기록 창 우클릭 메뉴(지움). `desktop.png`·`capture-gallery.png`는 그대로.
- 관리 패널 그림과 관리 패널 글(M3P), 캐릭터 앱 설명서 글(M3C 글 계획).
- 3D 기본 제공 움직임 이름의 실측(점검표 26 — 사용자), 잠금 탭 영어 오류 줄의 실빌드 확인(비밀번호 칸에 넣고 눌러야 한다 — 사용자 점검표).
- 검사 인자의 PlayMode 테스트(런타임 조각은 실빌드 시험으로 본다 — 순수 부분만 EditMode).

## 계획 검증 기록

계획을 쓰며(2026-10-23, `44d96407`) 한 가벼운 확인이다. `git archive 44d96407`로 저장소 전체를 스크래치에 풀고(기준 사본), 고친 결과를 따로 만든 뒤(목표 사본), 기준 사본을 복사해 이 문서의 블록을 재생했다(재생 사본). Unity·빌드·실빌드·브라우저는 쓰지 않았다(무거운 일 — Task 3·4). 저장소 작업 트리에는 아무것도 쓰지 않았다.

- **블록 재생(Task 0~2)**: '편집' 46개(파일 26개)와 '새 파일' 14개(코드 넷·테스트 둘과 `.meta` 여섯, 파이썬 둘)를 적힌 차례대로 재생 사본에 적용했다 — 모든 '바꾸기 전'이 그 시점의 파일에서 글 조각으로도 줄 단위로도 정확히 한 번 나왔고, 빈 줄로 시작하거나 끝나는 블록은 없고, 새 파일은 미리 없었다. 이어 Task 0 Step 7대로 번역 도구를 돌려 `client: +4 −4 → 1097개`·`web: +0 −0 → 1702개`, `client: 47개 채움`, `[]`, `pending 0개 · keep 71개`·`OK`, 문구 게이트 `위반 3건 · 기준치 0건 · 예외 3건 · 새 위반 0 · 고쳐짐 0`이 나왔고(Task 1 뒤 `sync`는 `+0 −0` — 목표 사본에서), 결과가 목표 사본과 파일 41개(`en.json` 포함) 모두 바이트 단위로 같았다. 새 `.meta`의 GUID 여섯은 `44d96407`의 `.meta` 1345개와 겹치지 않는다.
- **블록 재생(Task 5)**: '편집' 11개(Step 2 — 사용설명서 한·영 둘씩과 촬영 목록 넷, Step 5 — 촬영 목록 셋)를 'M3C 글 계획'을 재생한 결과에 적용해 목표 글과 같았다. 새 그림 자리에 아무 그림이나 둔 사본에서 `check_manual.py` 통과 둘, 새 그림 줄 넷, 지운 그림을 가리키는 줄 0, 다시 찍기로 남은 캐릭터 앱 줄 0(Step 3의 Expected).
- **M3P와 같은 파일**: 촬영 목록 — M3P 블록 12개를 'M3C 글 계획' 결과에 적용한 것이 M3P 끝 상태(조정자가 만든 Task 4까지)에 글 계획을 적용한 것과 같았고, 그 위에 이 계획의 블록 7개(Task 5)를 적용해도, 이 계획을 먼저 적용한 뒤 M3P를 적용해도 모든 '바꾸기 전'이 한 번씩 맞고 결과가 같았다. 서로의 '바꾸기 전'에 같은 줄이 없다. `scripts/docs`의 새 테스트 12개는 M3P 끝 상태의 `shoot_server.py`로도 통과했다.
- **테스트(재생 사본)**: `pytest scripts/docs scripts/i18n scripts/ui` `333 passed, 3 skipped`(기준 사본 `321 passed, 3 skipped` + 촬영 도구 12), `scripts/i18n scripts/ui`만 `278 passed, 3 skipped`(그대로), `OpenMascotAI_Server`에서 관리 패널 정적 테스트 둘·`tests/hardware/test_gpu_roles.py` `240 passed`. 주석 게이트와 같은 비교 함수(`verify_comment_only.signature`)로 주석 둘·이름표 주석의 세 파일이 코드는 그대로임을 봤다.
- **C# 확인(읽기로)**: Unity로 컴파일하지 않았다(Task 3). 새 코드가 쓰는 멤버·형식이 `44d96407`에 있는지(`LogController`의 `_loadSeq`·`_logsOpen`·`_sessions`·`ResetSessionPane`·`RenderSessionRows`·`ShowEmptyHint`·`CreatePrefabsRoutine`·`DeleteAllprefabs`, `LockController`의 `Lock`·`_panelManager`·`ShowLockView`·`UpdateLockToggleMessage`·`SetActiveSafe`, `JarvisConfirmPanel`의 `_popup`·`_open`·`_req`, `JarvisHost`의 `_confirm`·`_confirmAvailable`·`_shutdown`·`Settings`, `UiRuntimeBootstrap`의 `ArgFloat`·`ScreenRectOf`·`InstallContext.LockCtrl`·`LogRt`, `PanelManager.Panels`의 형식 `List<GameObject>`), 어셈블리 참조(`Server.Protocol.Tests` → `Server.Protocol`, `Jarvis.Tests` → `Jarvis`·`Settings`, `Jarvis` → `Settings`·`Localization`), 런타임 코드 가드('GetComponent…() ??' 없음)를 대조했다. 영어 움직임 이름표 규칙은 새 EditMode 테스트와 같은 판정을 파이썬으로 번역 표에 돌려 52개 모두 통과(첫 낱말 -ing·한글 없음·겹침 0)했다.
- **측정**: 잠금 탭 영어 줄 — 검토자의 측정 도구(fontTools hmtx, Galmuri11-Bold 18px)로 새 영어 568.5px, 옛 영어 718.5px, 한국어 532.5px(줄 폭 약 681px — 검토자 측정).
- **화면 글 인용**: 이 문서의 서술에서 화면 글처럼 보이는 인용 84개를 캐릭터 앱 글(C10 사본의 코드 문자열·번역 표)과 글 계획 결과의 설명서에 대조했다 — 맞지 않은 54개는 도구 출력·경로·자리표시·명령 인자, 일부러 인용한 옛 글(바뀌기 전), 촬영 목록의 새 상태, 히어로 글(생성기 안)이다.
- **개인정보·표기**: 이 문서 전체와 코드 변경에서 실제 주소·사설 주소·어댑터 이름·계정 이름·사용자 폴더 경로·스크래치 경로·번외 프로젝트·개인 서버 주소 0건(검사 스크립트와 눈으로 — 걸린 하나는 촬영 도구 테스트의 `999.1.1.1`, 255를 넘는 값이라 주소가 아니다는 것을 보는 값). 테스트의 예시 주소는 `192.168.0.10`. 역슬래시 뒤 `u`·`U` 0(그래서 명령의 저장소 경로는 `/`, 사용자 그림 폴더 이름은 `byhand`), heredoc 0.
- **하지 않은 것(무거운 일 — Task 3·4)**: Unity 컴파일과 EditMode, Win64 빌드, 실빌드 시험(검사 인자 셋)과 촬영, 크롬 헤드리스 히어로 PNG, 사용자 그림.
- **조정자 HEAD 재생(2026-10-23, `28ac91cb` — M3P 네 커밋 뒤)**: `git archive 28ac91cb` 사본 둘에 이 계획의 코드 Task 0~2(글 계획 전 사본)와 'M3C 글 계획'(다른 사본)을 재생한 뒤 이 계획의 Task 5 문서 블록을 글 계획 사본에 재생했다 — 모든 '바꾸기 전'이 한 번씩 맞았고, 번역 도구·게이트 출력은 위와 같고, 코드 파일 41개는 목표 사본과 바이트가 같았다. M3P와 같은 파일 열여섯은 두 쪽의 더한 줄·뺀 줄이 모두 반영됐는지(줄 다중집합)로 봤다 — 문제 0(`README.md`·`SHOTLIST.md`는 두 계획이 이웃 줄을 고쳐 3방향 병합 도구는 충돌로 보지만, 차례대로 적용한 결과는 두 쪽 변경을 모두 지닌다). 새 그림 자리에 아무 그림이나 두고 지울 그림 둘을 지운 최종 사본에서 `check_manual.py` 통과 둘, 링크 514개 문제 0, `m3c_names.py` `missing 0`(HEAD는 `missing 6` — C10 전), 관리 패널 정적 테스트 둘·`test_gpu_roles.py` `240 passed`, '▶' 0. 처음 재생에서 `pytest scripts/docs scripts/i18n scripts/ui`가 `1 failed, 349 passed`였다 — 새 그림이 들어온 뒤 `test_every_image_once_and_only_manual_names`가 실패했다 → Task 5 Step 2에 `NEW_IMAGES`를 비우는 블록을 더했고(Files·Step 3·`git add`·커밋 메시지도), 그 뒤 `350 passed, 3 skipped`(HEAD `338` + 촬영 도구 12). 같은 재생에서 `log.png` 사용자 확인을 기다리는 동안의 글·커밋이 없는 것을 보고 기다리지 않게 바꿨다(Task 4 Step 6 — 정한 것).
