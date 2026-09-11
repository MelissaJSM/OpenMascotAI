# 자비스 4차 보강 설계 — 브라우저 탭 닫기 · 앱 이름 유사 매칭(한↔영 발음) · 별칭 이름 주입

작성 2026-09-11. 사용자 실측 제보 2건에서 출발했다.
1. "치지직 사이트 닫아줘" → 탭이 아니라 브라우저 창 전체가 닫혔다. 탭 단위 도구가 없고 `close_app`이 창 제목 폴백으로 브라우저를 잡은 결과.
2. "워드 열어줘"는 되지만 "위드"(ASR 오인식)나 영어 이름을 한글로 발음한 것("디스코드", "노션"), 한글 이름이 영어로 인식된 것("hangul" → 한글)은 잡지 못한다. 별칭 표·사용자 별칭·시작 메뉴 검색이 전부 **정확 일치(부분 포함)**뿐이고 ASR 핫워드도 없다.

## 1. 목표와 비목표

### 목표
- `close_browser_tab(title)` — 브라우저 창 안에서 제목이 맞는 **탭만** 닫는다. `close_app`/`close_window`가 창 제목 폴백으로 브라우저를 잡으면 통째로 닫지 않고 탭 도구를 안내한다.
- 앱 이름 유사 매칭 — 별칭·사용자 별칭·시작 메뉴·실행 중 프로세스에 대해 **한글 발음 ↔ 영어 철자**를 오가며 후보를 찾는다. 유일하고 강한 후보면 자동 채택하고 그 사실을 결과에 남기며, 여럿이면 후보를 돌려줘 모델이 되묻게 한다.
- 사용자 별칭 이름을 채팅 요청에 실어 `launch_app`·`open_site` 설명 끝에 붙인다(루틴 이름 주입과 같은 방식) — 모델이 등록된 이름을 미리 안다.

### 비목표
- ASR 자체의 핫워드·사용자 사전(Qwen3-ASR/llama-server에 인자가 없다). 보정은 도구 매칭 단계에서만.
- 브라우저 탭 전환·새 탭 열기·탭 목록 UI. 탭 목록은 `close_browser_tab`이 못 찾았을 때 결과 문자열로만 준다.
- 셸 호스트·스크립트로의 자동 유사 채택(항상 정확 일치만 — 우회 방지).

## 2. 브라우저 탭 닫기

### 2.1 `close_browser_tab(title)` (window, safe)
- 설명: `"Close one browser tab whose title contains the text (not the whole browser); empty title lists open tabs"`.
- 창 선택은 `BrowserTools.PickBrowserWindow`(포그라운드 브라우저 → 첫 브라우저 창).
- PowerShell UIAutomation(`BrowserTools.TabScript(hwnd, title)`): 창의 `TabItem` 요소를 `FindAll`(탭 스트립만이라 문서 트리보다 훨씬 작다)로 모아 이름에 `title`이 든 첫 탭을 `SelectionItemPattern.Select()`로 활성화한 뒤, 그 탭의 자식 중 `Button`(닫기)을 `InvokePattern.Invoke()`. 닫기 버튼을 못 찾으면 활성화된 상태에서 `Ctrl+W`(같은 스크립트 안에서 `SendKeys`). 출력 첫 줄 = `closed: <탭 이름>`. 탭이 없으면 종료 코드 3 + 탭 이름 목록(줄마다 하나).
- `title`이 비면 탭 이름 목록만 출력(`"열린 탭 3개:\n- …"`).
- 못 찾으면 `Failure("tab_not_found", "'치지직' 탭이 없어요 — 열린 탭: …")`. 브라우저 창이 없으면 `not_found`.
- 되돌리기 없음(닫힌 탭 복구는 브라우저 기능 Ctrl+Shift+T — 결과 문구에 힌트로 한 줄).

### 2.2 통째 닫기 방지
- `AppTools.FindProcesses`가 **창 제목 폴백**으로만 찾았고 그 프로세스가 브라우저(`BrowserTools.IsBrowserProcess`)이며 입력 이름 자체는 브라우저 이름이 아닐 때(`AppAliases.ProcessNameFor(name)`가 브라우저가 아님): `close_app`은 실행하지 않고 `Failure("browser_tab", "'치지직'은 브라우저 탭이에요 — 탭만 닫으려면 close_browser_tab('치지직'), 브라우저 전체는 close_app('chrome')")`. `restart_app`·`is_running`은 기존대로(닫지 않으니 무해).
- `close_window(title)`도 같은 규칙: 매칭된 창이 브라우저이고 `title`이 브라우저 이름(별칭 포함)에 해당하지 않으면 같은 `browser_tab` 실패.
- 모델은 이 실패를 읽고 `close_browser_tab`을 부른다(설명에 힌트가 있다).

## 3. 앱 이름 유사 매칭 `AppNameMatch`(`Jarvis/Tools/AppNameMatch.cs`, 순수)

### 3.1 발음 뼈대(Skeleton)
- 한글 음절은 유니코드 분해(초성·중성·종성)로 로마자화(개정 로마자 표기 기준, 종성은 대표음).
- 소문자·영숫자만 남기고 발음 정규화 → **자음 뼈대**로 줄인다:
  - 영어 `ch`+`r` → `k`, `ph`→`f`, `tion`/`sion`→`s`, `x`→`ks`, `th`→`s`, `qu`→`k`, 묵음 `e` 끝 무시.
  - 영어에서 모음 뒤·자음 앞/끝의 `r`은 떨어뜨린다(한글 표기가 떨어뜨림: 워드/word, 디스코드/discord, 포트/port).
  - 동치 묶음: `{f,v,p,b}`→p, `{c,k,q,g}`→k, `{z,j}`→j, `{d,t}`→t, `{r,l}`→l, `{s,sh}`→s, `ng`→n.
  - 모음(a e i o u y w) 제거, 연속 중복 자음 접기.
- 예: `워드`·`word`·`위드` → `wt`; `디스코드`·`discord` → `tskt`; `노션`·`notion` → `ns` ; `슬랙`·`slack` → `slk`; `발로란트`·`valorant` → `plnt`; `한글`·`hangul` → `hnkl`; `카카오톡`·`kakao talk` → `kkt(l)k`→`kktk`.

### 3.2 채점·판정
- `Score(query, candidate)`: 정확 일치(대소문자 무시) = 0; 뼈대 같음 = 1; 뼈대 편집 거리 1이고 첫 자음 같음 = 2; 그 밖 = 없음. 후보 이름에 공백·숫자·버전("Word 2021", "한글 2022")이 붙어도 **첫 단어/앞부분**에 대해서도 채점한다(질의가 짧을 때).
- `Best(query, candidates) → (winner|null, suggestions)`: 점수 최소가 유일하면 winner; 최소 점수 후보가 둘 이상이면 winner 없이 suggestions(최대 5개); 아무것도 없으면 둘 다 비움.
- **자동 채택 조건**: 점수 ≤ 1(뼈대 일치)이고 유일. 점수 2는 제안만(되묻기). 셸 호스트·스크립트·`.lnk` 대상은 점수와 무관하게 자동 채택 금지(정확 일치만).

### 3.3 적용 지점
- 후보 소스: 내장 별칭 키, 사용자 별칭 이름, 시작 메뉴 바로가기 이름(색인이 준비된 경우), 실행 중 프로세스 이름(닫기·상태용).
- `AppAliases.ResolveTarget`: 정확 경로가 없을 때 시작 메뉴 **부분 포함** 다음 단계로 유사 채택. 위험 판정(`scanStartMenu=false`) 경로에서도 같은 함수를 써 실행과 판정이 같은 결론을 본다(색인 미준비면 둘 다 후보 없음).
- `launch_app` 결과 문구: 자동 채택했으면 `"launched: Word (‘위드’를 Word로 알아들었어요)"`. 후보가 여럿이면 `Failure("ambiguous_app", "'위드'는 없어요. 혹시: Word, WhatsApp?")`. 없으면 기존 `launch_failed` + 가까운 후보가 있으면 "혹시: …".
- `close_app`·`is_running`·`restart_app`: `FindProcesses`가 정확 매칭 실패 시 실행 중 프로세스 이름·창 제목에 유사 채택(점수 ≤ 1 유일).

### 3.4 내장 별칭 표 보강(양방향 동의어)
표에 한글 발음이 없는 흔한 앱을 추가한다(유사 매칭의 안전망): 노션/notion, 슬랙/slack, 줌/zoom, 옵시디언/obsidian, 피그마/figma, 포토샵/photoshop, 프리미어/premiere, 블렌더/blender, 유니티/unity, 파이어폭스/firefox, 웨일/whale, 브레이브/brave, 텔레그램/telegram, 라인/line, 아웃룩/outlook, 팀즈/teams, 원노트/onenote, 노트패드/notepad++, 반디집/bandizip, 한글/hwp/한컴, 배틀넷/battle.net, 에픽/epic games, 롤/리그오브레전드/league of legends, 오버워치/overwatch, 발로란트/valorant, 마인크래프트/minecraft, 오비에스/obs, 파이참/pycharm, 인텔리제이/intellij, 안드로이드 스튜디오/android studio, 커서/cursor, 포스트맨/postman, 도커/docker desktop. 값은 exe 이름 또는 시작 메뉴 이름(설치 여부는 기존 폴백이 처리).

## 4. 별칭 이름 주입
- 클라 `JarvisChatPayload`에 `app_aliases: string[]`(사용자 별칭 중 앱 경로 대상), `site_aliases: string[]`(URL 대상). 상한은 서버에서 10개·200자(루틴과 동일 헬퍼 일반화 `_names_from(settings, key)`).
- 서버 `build_tools`: `launch_app` 설명 끝 `". Known: …"`, `open_site` 설명 끝 `". Known: …"`.

## 5. 서버 변경
- 카탈로그 `close_browser_tab`(window, safe, `title` 선택) → 96(클라 94). 토큰 상한 재측정(8,900 안이면 유지).
- `build_tools` 설명 주입 3종(routine·launch_app·open_site).

## 6. 클라 변경 요약
| 파일 | 변경 |
|---|---|
| `Jarvis/Tools/AppNameMatch.cs`(신규) | 로마자화·뼈대·채점·Best |
| `Jarvis/Tools/AppAliases.cs` | 표 보강, `ResolveTarget`에 유사 채택, `Resolve`가 채택 사유를 돌려주는 오버로드 |
| `Jarvis/Tools/AppTools.cs` | 시작 메뉴 후보 목록 API, `FindProcesses` 유사 채택·브라우저 폴백 표시, `Close` 가드, 결과 문구 |
| `Jarvis/Tools/WindowTools.cs` | `close_window` 브라우저 가드 |
| `Jarvis/Tools/BrowserTools.cs` | `close_browser_tab`, `TabScript`, 출력 파싱 |
| `Jarvis/JarvisProtocol.cs`·`JarvisHost.cs`·`Server/ServerClient.cs` | 별칭 이름 페이로드 |
| `Jarvis/Tools/UserAliases.cs` | 이름 목록 API(앱/사이트 구분) |
| 테스트 | `AppNameMatchTests`(쌍 30개+), `AppAliasesTests` 보강, `AppToolsTests`(가드), `BrowserToolsTests`(TabScript·파싱), `JarvisToolSetTests`(94) |

## 7. 테스트
- `AppNameMatchTests`: 뼈대 예시 §3.1 전부, ASR 오인식(위드→Word, 디스코드→Discord, 노숀→Notion), 반대 방향(hangul→한글 2022, kakao talk→카카오톡, aljib→알집), 모호(“코드”: Code·Xcode?) → suggestions, 점수 2는 자동 채택 안 됨, 셸 호스트 자동 채택 금지("파워셀"→powershell은 제안만).
- `close_app` 가드: 창 제목 폴백 + 브라우저 → `browser_tab` 실패, 프로세스 이름 일치(chrome)면 정상 닫기.
- `close_browser_tab` 스크립트 문자열·출력 파싱(closed/목록/종료 코드 3).
- 서버: 카탈로그 96/94, 설명 주입 3종.

### 수동 실측
| # | 항목 | 기대 |
|---|---|---|
| 1 | 크롬에 치지직·유튜브 탭 → "치지직 사이트 닫아줘" | 치지직 탭만 닫힘, 브라우저 유지 |
| 2 | "치지직 탭 뭐 열려 있어?"(빈 title) | 탭 목록 |
| 3 | "위드 열어줘" / "디스코드 켜줘" / "노션 열어줘" | 각각 Word·Discord·Notion 실행, 결과에 "…로 알아들었어요" |
| 4 | "hangul 열어줘"(한글 설치 시) | 한글 실행 |
| 5 | "파워셀 열어줘" | 자동 실행 없이 되묻기(셸 호스트) |
| 6 | 사용자 별칭 등록 뒤 "그거 열어줘" 류 | 설명에 이름이 실려 모델이 별칭을 씀 |

## 8. 위험·결정 기록
- **자동 채택은 뼈대 일치·유일·비셸일 때만**: "위드→Word"는 자동, "코드→Code/Xcode"는 되묻기. 잘못 채택해도 실행은 되돌릴 수 있는 앱 실행뿐이고 결과 문구에 채택 사실을 남긴다.
- **탭 닫기는 UIA 경유**: get_browser_url과 같은 PowerShell 경로. 탭 스트립만 훑어 문서 트리 비용을 피한다.
- **통째 닫기 방지는 실패로 안내**: 도구가 몰래 다른 일을 하는 대신 모델에게 올바른 도구를 말해 준다.

## 9. 구현 결과·리뷰 반영 (2026-09-11)
- 브랜치 `feature/jarvis-batch4`(계획 `docs/superpowers/plans/2026-09-11-jarvis-batch4.md`). 카탈로그 96(클라 94). 서버 pytest 2,390 통과(1 skipped) / 클라 EditMode 1,852/1,853(기존 서드파티 `OrtUnityEnvTest` 1건 제외, 3차 뒤 1,795 → 신규 57건) / PlayerBuild.Win64 OK.
- **리뷰 반영(Important 4·Minor 다수)**: 같은 exe를 가리키는 한글/영문 별칭은 한 후보로 세어 동점이 되지 않음(`BestGrouped`); 첫 단어 일치는 제안까지만(정확 일치 여럿도 되묻기) — "디스크"가 작업 관리자를 켜지 않음; 자음 2개짜리 뼈대는 로마자 모음열(어말 삽입 모음 `eu` 제거)까지 편집 거리 1일 때만 강한 일치 — "노트"→유니티 차단, "위드"→워드 유지; 브라우저가 하나라도 섞인 창 제목 폴백은 통째 닫기 금지; "Google Chrome"·"Microsoft Edge" 같은 정식 이름은 브라우저 자체로 인정; `close_app`·`is_running`도 별칭 유사("위드"→WINWORD) 적용; 셸 호스트는 제안으로만; 원문 이름을 게이트에 유지; `Path.HasExtension` 예외 방어; 탭 이름 null 방어.
- 미반영(후속): 시스템 프로세스 유사 채택 제외 목록(자바/익스플로러 등 — close는 창이 없어 무해, kill은 확인 패널이 원문을 보여 줌), 시작 메뉴 색인 미준비 시 위험 판정과 실행의 유사 2단계 차이(기동 직후 몇 초), 두 번째 브라우저 창의 탭 검색, 사용자 별칭의 맨 exe 값 분류.

## 10. 후속: "꺼줄래" 오보 수정 (2026-09-11, main 42b9700 → 514df47)
- **증상(사용자 제보)**: "켜줄래"는 되는데 "꺼줄래"가 카카오톡은 "이미 꺼져 있다", 엑셀 등은 "껐다"고 하는데 안 꺼짐.
- **원인(EditMode 프로브로 확인)**: Unity 런타임에서 `Process.MainWindowHandle`이 항상 0, `CloseMainWindow()`는 못 닫아도 true, IL2CPP에서는 `Process.GetProcessesByName`이 32비트 앱(카카오톡) 이름을 놓칠 수 있음 → 결과를 확인하지 않고 성공/부재를 보고했다.
- **수정**: `Jarvis/Tools/Native/Win32Process.cs`(Toolhelp 스냅샷·OpenProcess/TerminateProcess·QueryFullProcessImageName·pid별 EnumWindows). `AppTools.FindProcs` = 정확 이름 → 별칭 유사 → 창 제목 → 실행 중 이름 발음 유사(자기 pid 제외, 창 목록은 필요할 때만). `ClosePids`는 보이는 앱 창(소유자 없는 본창 우선)에 WM_CLOSE 뒤 **프로세스 소멸 기준으로 최대 3초 확인**: `closed` / `closed window`(창만 닫히고 트레이 잔류, force 안내) / `already_background`(원래 창이 없던 트레이 앱 — 아무것도 안 한 걸 성공이라 하지 않음) / `close_failed`(저장 확인 창 등) / `no_window` / `not_running`. 강제 종료는 찾을 때의 이름을 다시 확인해 pid 재사용에 안전. `close_window`도 창 소멸 확인. `list_processes`·`set_app_volume`·`WindowQuery.Live`의 프로세스 이름도 스냅샷 표에서.
- **리뷰 반영**: 대기를 "창 사라짐"에서 끊지 않음(오피스/크롬을 트레이 잔류로 오판 방지), 항목별 try/catch(부분 목록 = 거짓 "안 켜짐"), 폴링당 스냅샷·창 열거 1회, 보이는 창도 ListWindows와 같은 필터, 저장 확인 대화상자에 WM_CLOSE 보내 취소시키지 않음, 취소 토큰.
- **테스트 규칙**: 실제 닫기/강제 종료는 테스트가 직접 띄운 `winver.exe`의 pid로만. 이름으로 닫지 않는다 — 초기 프로브가 메모장 이름으로 정리하다 사용자의 미저장 메모장을 종료한 사고(Win11 세션 복원으로 탭 3개 복구 확인). 죽은 pid로 Kill을 다시 부르지도 않는다(재사용 위험).
- **후속 완료(fafb5ff)**: `Windows/ForegroundProbe`(리얼톡 관찰)의 프로세스 이름도 `Windows/Win32Process.NameOf`(QueryFullProcessImageName → Toolhelp)로 — 자비스 asmdef 의존 없이 같은 파일 안에서 해결. **미반영(후속 후보)**: 창 제목 폴백이 짧은 질의로 여러 창을 잡는 경우 되묻기.
- 실측: 엑셀 열고 "엑셀 꺼줄래" → 닫힘 확인(사용자, 2026-09-11).
- 실측 남음: 엑셀 열고 "엑셀 꺼줄래"(closed) / 문서 수정 뒤 "꺼줄래"(close_failed + 저장 창 유지) / 카카오톡 창 띄운 채 "카카오톡 꺼줄래"(closed window) / 트레이 상태에서 "꺼줄래"(already_background) / "카카오톡 켜져 있어?"(running, IL2CPP 빌드).
