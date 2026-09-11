# 자비스 1차 보강 설계 — 반복 알림·포모도로 + 되돌리기(undo)

작성 2026-09-11. 자비스 기능 재검토(6개 후보) 중 1차분. 2차 = 사용자 정의 루틴, 3차 = 브라우저 URL·출력 장치 전환·확인 기억하기.
LoRA 재학습은 하지 않는다 — 6개가 다 끝난 뒤 배터리에 신규 도구 그룹을 넣어 한 번에 실측하고 결정한다(§8).

## 1. 목표와 비목표

### 목표
- "평일 아침 9시마다 물 마시라고 해줘"처럼 **반복되는 알림·알람**을 캐릭터가 직접 말해 준다.
- "25분 집중 5분 휴식 4번"의 **포모도로**를 한 문장으로 시작·중단한다.
- "방금 한 거 취소해"로 자비스가 **이번 세션에 한 되돌릴 수 있는 작업**을 되돌린다. 사전 확인만 있던 안전 장치에 사후 복구를 더한다.

### 비목표
- 앱 재시작 뒤에도 남는 undo 저널(세션 전용으로 시작한다 — 재시작 뒤엔 파일 상태를 다시 검증해야 해 오탐이 늘고, 실사용 요구도 아직 없다).
- 창 정렬·앱 실행·전원·입력 보조의 되돌리기("메모장 켠 거 취소"는 `close_app`이 이미 한다).
- 서버 측 설정 저장, 자비스 탭 새 설정 항목, LoRA 재학습.

## 2. 반복 알림·포모도로

### 2.1 도구(서버 카탈로그 `Core/ai/jarvis_tools.py`)
| 도구 | 변경 | 인자 |
|---|---|---|
| `set_alarm` | `repeat` 선택 인자 추가 | `repeat: none\|daily\|weekdays\|weekly` (enum, 기본 none) |
| `add_reminder` | `repeat` 선택 인자 추가, 설명에 "repeat=daily/weekdays/weekly for recurring" | 위와 같음 |
| `start_pomodoro` (신규, timer) | "Start a pomodoro (focus/break cycles, each switch announced); cancel via cancel_timer('포모도로')" | `work_min` 1~180 기본 25, `break_min` 1~60 기본 5, `cycles` 1~12 기본 4 |

셋 다 risk 없음(safe). 카테고리 `timer`.

### 2.2 저장소(`Jarvis/Tools/TimerStore.cs`)
- `TimerEntry`에 추가: `Repeat`(문자열, 기본 `"none"`), 포모도로용 `WorkMin`·`BreakMin`·`CyclesLeft`·`InBreak`. 종류 상수 `KindPomodoro = "pomodoro"`.
- 저장 JSON에 `repeat`·`work_min`·`break_min`·`cycles_left`·`in_break` 키 추가. **구 파일 호환**: 키가 없으면 `none`/0/false로 읽는다.
- `AddAlarm(time, label, repeat, now)`·`AddReminder(when, text, repeat, now)`: `repeat`는 대소문자 무시, 빈 값은 `none`, 그 밖의 값은 `ArgumentException`(도구가 `bad_arg`로 바꾼다). `weekdays`인데 첫 시각이 토·일이면 다음 월요일로 민다.
- `AddPomodoro(workMin, breakMin, cycles, now)`: 기존 포모도로가 있으면 지우고(한 번에 하나) 라벨 `"포모도로"`, `InBreak=false`, `CyclesLeft=cycles`, `Due=now+workMin`.
- `PopDue(now)` 규칙:
  - `Repeat == none`이고 포모도로가 아니면 지금처럼 목록에서 뺀다.
  - 반복 항목은 목록에 **남기고** `Due`를 `NextOccurrence(due, repeat, now)`로 옮긴다. 컴퓨터가 꺼져 있어 여러 번 지나갔으면 **한 번만** 통보하고 `now`보다 뒤인 첫 시각으로 건너뛴다. 돌려주는 목록에는 통보용 **복사본**(그 회차의 `Due`)을 넣는다.
  - `NextOccurrence`: daily = +1일, weekly = +7일, weekdays = +1일씩 밀되 토·일은 건너뜀. `due > now`가 될 때까지 반복.
  - 포모도로: `InBreak=false`였으면 → `InBreak=true`, `Due=now+BreakMin`. `InBreak=true`였으면 → `CyclesLeft--`; 0이면 목록에서 빼고, 아니면 `InBreak=false`, `Due=now+WorkMin`. 돌려주는 복사본에 단계 정보를 실어 통보 문구가 단계를 안다.
- `Cancel(idOrLabel)`은 시리즈 전체(항목 하나)를 지운다 — 변경 없음.
- `Format(now)`: 항목 뒤에 반복 표식 ` (매일)`·` (평일)`·` (매주 X요일)`, 포모도로는 `포모도로 — 집중 2/4 (12:30에 휴식)`처럼 단계를 보여 준다.
- `DueAnnouncement(e)`: 반복이면 상세 괄호에 `, 매일`/`, 평일`/`, 매주 X요일`을 덧붙인다(모델이 반복 여부를 지어내지 않게). 포모도로는 별도 문구:
  - 집중 끝 → `'포모도로' 집중 끝났어요, 5분 쉬세요 (2/4 사이클)`
  - 휴식 끝 → `'포모도로' 휴식 끝, 25분 집중 시작이에요 (3/4 사이클)`
  - 마지막 → `'포모도로' 4사이클 모두 끝났어요`

### 2.3 도구 구현(`Jarvis/Tools/TimerTools.cs`)
- `set_alarm`·`add_reminder`는 `a.GetString("repeat")`를 저장소에 넘기고, 성공 문구에 반복 표식을 포함한다(`[3] 물 마시기 — 09-12 09:00에 알려드릴게요 (매일)`).
- `start_pomodoro`: 인자 범위를 잘라(1~180/1~60/1~12) `AddPomodoro` 호출, 성공 문구 `[4] 포모도로 시작 — 25분 집중 / 5분 휴식 × 4`.
- `Service.Tick`은 변경 없음 — `PopDue`가 돌려주는 복사본으로 토스트·`AnnounceTimer`를 띄운다.

## 3. 되돌리기(undo)

### 3.1 구조
- `ToolOutcome`(IJarvisTool.cs)에 선택 필드 추가:
  - `string UndoDescription` — 사람이 읽을 한 줄("이름 변경: a.txt → b.txt").
  - `Func<Task<ToolOutcome>> Undo` — 역연산. null이면 되돌릴 수 없는 작업.
  - 헬퍼 `ToolOutcome WithUndo(string description, Func<Task<ToolOutcome>> undo)`.
- 신규 `Jarvis/JarvisUndoJournal.cs`(순수 어셈블리): `Push(UndoEntry)`, `Take(int n)`(최신부터 n개 빼서 돌려줌), `Entries`(최신이 앞), 상한 20, `Clear()`. 락으로 스레드 안전. `UndoEntry { DateTime At; string Tool; string Description; Func<Task<ToolOutcome>> Revert; }`.
- `JarvisDispatcher` 생성자에 `JarvisUndoJournal journal`(선택, null 허용) 추가. `HandleCore`에서 도구가 **성공**하고 `outcome.Undo != null`이면 저널에 넣는다. 실패·타임아웃·취소는 넣지 않는다.
- `JarvisHost`가 저널 하나를 들고(`UndoJournal`, 상한 20) 디스패처와 도구 조립에 넘긴다. `JarvisToolSet.CreateAll(paths, timers, notes, undo)` 시그니처에 게터 추가, 신규 `UndoTools.Create(Func<JarvisUndoJournal>)`.

### 3.2 도구(서버 카탈로그, 카테고리 `self`, risk 없음)
| 도구 | 설명 | 인자 |
|---|---|---|
| `undo_last` | "Undo the last reversible action(s) this session (file ops, wallpaper, theme, volume, brightness)" — 120자 상한·토큰 예산 때문에 축약 | `steps` 1~5 기본 1 |
| `list_undo` | "List actions undo_last can revert" | 없음 |

- `undo_last`: 저널에서 **한 건씩** 꺼내(`Take(1)`) `Revert`를 실행하며 최대 `steps`개. 하나가 실패하면 거기서 멈추고 성공한 것·실패한 것을 한 줄씩 보고한다(아직 꺼내지 않은 더 오래된 항목은 저널에 남는다 — 디스패처 타임아웃·취소에도 유실되지 않는다). 자기 자신은 저널에 넣지 않는다(`Undo == null`). 저널이 비어 있으면 `Failure("nothing_to_undo", "되돌릴 작업이 없어요")`.
- `list_undo`: `[1] 14:02 이름 변경: a.txt → b.txt` 형식, 최신이 위. 비어 있으면 `(되돌릴 작업이 없어요)`.
- 카테고리를 `self`에 두는 이유: 마스코트 자신의 작업 이력이며, 별도 토글을 늘리지 않는다.

### 3.3 되돌릴 수 있는 도구와 역연산
역연산은 실행 전에 전제 조건을 검사하고, 어긋나면 `Failure("undo_stale", "그 뒤에 바뀌어서 되돌릴 수 없어요: …")`. 되돌리기 중 무언가를 지울 때는 **항상 휴지통**(`Win32.MoveToRecycleBin`)으로 보낸다. 시스템 폴더 가드(`Guard`)는 역연산에도 적용한다.

| 도구 | 등록 조건 | 전제 조건 | 역연산 |
|---|---|---|---|
| `rename` | 항상 | 새 경로가 존재하고 원래 경로가 비어 있음 | 원래 이름으로 되돌림 |
| `move` | 항상. dst를 덮어썼으면 설명에 "(덮어쓴 파일은 복구 불가)" | dst 존재·src 비어 있음 | src로 되돌림 |
| `copy` | dst가 **새로** 생겼을 때만 | dst 존재 | dst를 휴지통으로 |
| `zip` | 아카이브가 새로 생겼을 때만 | 존재 | 아카이브를 휴지통으로 |
| `unzip` | 대상 폴더가 새로 생겼을 때만 | 존재 | 폴더를 휴지통으로 |
| `create_folder` | 새로 만들었을 때만 | 폴더가 아직 비어 있음 | 폴더 삭제 |
| `write_text_file` | 새 파일 / 덮어쓰기(이전 내용 ≤ 1MB) / append | 존재 + **지금 내용이 자비스가 쓴 그대로**(덮어쓰기 = 전체 바이트 일치, append = 꼬리 바이트 일치) — 사용자가 그 뒤에 고쳤으면 `undo_stale` | 새 파일 → 휴지통, 덮어쓰기 → 이전 내용 복원, append → 원래 길이로 자름 |
| `move_to_recycle_bin` | 항상 | 원래 경로가 비어 있고 휴지통에 항목이 있음 | §3.4로 복원 |
| `set_wallpaper` | 이전 경로를 읽을 수 있을 때 | 이전 파일 존재 | `SPI_SETDESKWALLPAPER` 이전 경로 |
| `toggle_dark_mode` | 이전 값(두 키)을 읽을 수 있고 하나라도 바뀔 때 | 없음 | 이전 `AppsUseLightTheme`/`SystemUsesLightTheme`를 **각각** 복원("사용자 지정" 모드 보존) |
| `set_volume` / `set_mute` | 값이 실제로 바뀔 때(같은 값이면 미등록 — 배경·테마·밝기와 같은 규칙) | 없음 | `CoreAudio` 이전 값 |
| `set_brightness` | 이전 값을 읽을 수 있을 때 | 없음 | WMI 이전 값 |

이전 값 읽기: 배경은 `SystemParametersInfo(SPI_GETDESKWALLPAPER=0x0073, MAX_PATH, StringBuilder)` P/Invoke 오버로드 추가, 테마는 `Get-ItemProperty`(PsRunner), 밝기는 `WmiMonitorBrightness.CurrentBrightness`(PsRunner). 읽기에 실패하면 undo를 등록하지 않는다(있는 척하지 않는다).

### 3.4 휴지통 복원
Explorer의 `$I`/`$R` 쌍을 직접 다룬다 — COM 동사 이름은 로캘마다 다르고 PowerShell 왕복이 필요하기 때문.
- 휴지통 폴더: `<드라이브>:\$Recycle.Bin\<SID>` — 읽을 수 있는 SID 폴더를 전부 훑는다(남의 폴더는 접근 거부라 자연히 건너뜀; `WindowsIdentity` 의존을 피함). `%TEMP%`처럼 8.3 짧은 경로는 `Win32.LongPath`로 긴 이름으로 맞춰 비교한다.
- `$I*` 파일 형식: 8바이트 버전(1 또는 2), 8바이트 크기, 8바이트 FILETIME, 그 다음 원래 경로(UTF‑16). 버전 2는 4바이트 글자 수 + 경로, 버전 1은 고정 520자(널 종료).
- 복원 = 원래 경로가 일치하는 `$I` 중 **삭제 시각(FILETIME)이 가장 늦은 것**을 골라 짝 `$R`(같은 접미사)을 원래 경로로 `File.Move`/`Directory.Move`, 성공 시 `$I` 삭제(같은 경로를 여러 번 지웠을 때 최신 버전이 돌아온다). 파싱은 `RecycleBinIndex.TryParse(byte[], out path)`로 분리해 단위 테스트한다.
- 못 찾으면 `undo_stale`. 드라이브가 휴지통을 지원하지 않는 경우(네트워크·이동식)도 같은 실패.

### 3.5 표시
- 실행 로그·로그창에는 기존 규칙대로 `[JARVIS] undo_last(steps=1) → ok` 한 줄.
- 확인 패널 문구 추가 없음(둘 다 safe).

## 4. 서버 변경 요약
- `jarvis_tools.py`: §2.1·§3.2의 ToolSpec 3개 추가·인자 2곳 추가. `CATALOG` 92개, 클라 구현 90개.
- `tests/ai/test_web_tools.py`의 개수 단언 89→92, 87→90. 신규 도구가 `server_side=False`·risk 없음·enum 값이 맞는지 테스트 추가.
- 자비스 시스템 지시문·LoRA·데이터셋은 손대지 않는다.

## 5. 클라이언트 변경 요약
| 파일 | 변경 |
|---|---|
| `Jarvis/Tools/TimerStore.cs` | Repeat·포모도로 필드, Add*·PopDue·Format·DueAnnouncement 확장, 저장/로드 키 |
| `Jarvis/Tools/TimerTools.cs` | repeat 전달, `start_pomodoro` |
| `Jarvis/IJarvisTool.cs` | `ToolOutcome.Undo`·`UndoDescription`·`WithUndo` |
| `Jarvis/JarvisUndoJournal.cs` (신규) | 저널 |
| `Jarvis/JarvisDispatcher.cs` | 성공 시 저널 push |
| `Jarvis/Tools/UndoTools.cs` (신규) | `undo_last`·`list_undo` |
| `Jarvis/Tools/RecycleBinIndex.cs` (신규) | `$I` 파싱·복원 |
| `Jarvis/Tools/FileTools.cs` | 9개 도구에 undo 등록 |
| `Jarvis/Tools/SystemTools.cs` | 배경·테마·볼륨·음소거 undo |
| `Jarvis/Tools/DisplayTools.cs` | 밝기 undo |
| `Jarvis/Tools/Native/Win32.cs` | `SPI_GETDESKWALLPAPER` 오버로드 |
| `Jarvis/Tools/JarvisToolSet.cs` | undo 게터·UndoTools 조립 |
| `JarvisHost/JarvisHost.cs` | 저널 보유·디스패처/조립에 전달 |
| `GUI/SettingsUi/JarvisTabController.cs` | 예문 리터럴 끝에 “매일 아침 9시에 물 마시라고 알려줘” · “방금 한 거 취소해” 추가 |
| `Tests/EditMode/Jarvis/JarvisToolSetTests.cs` | `ExpectedToolCount` 87→90 |

## 6. 테스트

### 서버(pytest)
- 카탈로그 개수·이름 유일성(기존 테스트 갱신).
- `set_alarm`/`add_reminder`의 `repeat` enum, `start_pomodoro` 범위, `undo_last`/`list_undo`가 `self`·risk 없음·`server_side=False`.

### 클라이언트(EditMode, `Tests/EditMode/Jarvis/`)
- `TimerStoreRepeatTests`: daily 재예약, weekdays가 금→월·토 시작→월, weekly +7일, 여러 회차 지난 뒤 한 번만 통보하고 미래로 건너뜀, `none`은 기존과 동일, 잘못된 repeat는 `ArgumentException`, 저장/로드 왕복(구 파일 키 없음 호환), Format·DueAnnouncement 표식.
- `PomodoroTests`: 집중→휴식→집중 순서·사이클 감소·마지막에 제거, 두 번 시작하면 하나만, 통보 문구 3종.
- `JarvisUndoJournalTests`: push/take 순서(최신 먼저), 상한 20, 스레드 안전(간단 병렬).
- `JarvisDispatcherTests`: 성공+Undo 있음 → push, 실패/Undo 없음 → 안 함, `undo_last`는 push 안 됨.
- `FileToolsUndoTests`(임시 폴더): rename·move·copy(새 파일)·create_folder(빈 폴더)·write(새/덮어쓰기/append)·zip·unzip 각각 실행 → undo → 원상태. copy가 덮어쓴 경우 undo 미등록. 전제 조건 어긋남 → `undo_stale`.
- `RecycleBinIndexTests`: 버전 1·2 `$I` 바이트 합성 → 경로 파싱, 깨진 바이트 → 실패.
- `UndoToolsTests`: 빈 저널 `nothing_to_undo`, steps=2 순서, 중간 실패 시 멈추고 보고, `list_undo` 형식.

### 수동 실측(스펙 §7)
| # | 항목 | 기대 |
|---|---|---|
| 1 | "1분 뒤부터 매일 알려줘"(add_reminder repeat=daily) | 1분 뒤 통보, `list_timers`에 내일 같은 시각 + (매일) |
| 2 | 금요일에 weekdays 알람 | 다음 회차가 월요일 |
| 3 | `start_pomodoro 1/1/2` | 집중 끝·휴식 끝·완료 통보 3회, 마지막에 목록에서 사라짐 |
| 4 | 포모도로 중 "포모도로 취소" | 즉시 중단 |
| 5 | 파일 이름 변경 → "방금 거 취소" | 원래 이름으로 |
| 6 | 파일 휴지통 → 취소 | 원래 경로로 복원 |
| 7 | 배경·다크 모드·볼륨·밝기 각각 → 취소 | 이전 값 |
| 8 | 이름 변경 뒤 파일을 손으로 옮기고 "취소" | "그 뒤에 바뀌어서 되돌릴 수 없어요" |
| 9 | `list_undo` | 최신이 위, 시각·설명 |
| 10 | LoRA ON 로컬 모델에 "방금 한 거 취소해" / "평일 아침 9시마다 물 마시라고 해줘" | 올바른 도구·인자 호출(배터리 신규 그룹으로 정식 측정은 §8) |

## 7. 위험·결정 기록
- **세션 전용 저널**: 재시작하면 비운다. 영속화는 실사용에서 요구가 나오면 §3.3 전제 조건 검사가 이미 있으니 저장만 얹으면 된다.
- **undo가 지우는 파일은 휴지통으로**: 되돌리기가 새로운 돌이킬 수 없는 작업이 되면 안 된다.
- **이전 값을 못 읽으면 undo 미등록**: "되돌렸어요"라고 말하고 아무것도 안 하는 것보다 "되돌릴 작업이 없어요"가 낫다.
- **포모도로는 하나만**: 두 개가 겹치면 통보가 뒤섞인다.
- **반복 알림 여러 회차 누락은 한 번만 통보**: 밤새 꺼 둔 뒤 켜자마자 같은 알림이 세 번 나오면 안 된다.

## 8. LoRA·데이터셋
- 재학습 없음. 학습 행의 도구 목록은 행마다 다른 부분집합(사용한 도구 + 무작위 k개)이라 LoRA는 "목록을 읽고 고르는" 습관을 배웠고, 글자 단위 일치가 강제되는 건 서버 실행 도구(`web_search`·`read_webpage`)뿐이다.
- 6개 후보가 다 끝난 뒤 `devtools/eval/web_autosearch_battery.py`에 신규 도구 그룹(도구당 5문장 안팎)을 추가해 LoRA ON/OFF를 측정한다. 특정 도구만 빠지면 그 도구용 시드를 step E 방식으로 20~40행 보강해 재학습한다.

## 9. 구현 결과 (2026-09-11)
- 브랜치 `feature/jarvis-recurring-undo`(계획 `docs/superpowers/plans/2026-09-11-jarvis-recurring-undo.md`).
- 서버 pytest 전체 2,382 통과(1 skipped) / 클라 EditMode 1,753/1,754(리뷰 반영 뒤 재실행; 기존 서드파티 `OrtUnityEnvTest` 1건 제외, 기준선 1,699 → 신규 54건) / PlayerBuild.Win64 OK.
- 카탈로그 92(클라 90). 도구 토큰 휴리스틱 전체 ON 8,366(상한 8,600으로 상향), 기본 설정 8,175.
- **트레이드오프**: 자비스 턴 히스토리 예산(휴리스틱) 3,071 → 2,879 토큰. 가드 임계값을 3,000 → 2,850으로 내리고 사유를 테스트에 기록(`tests/runtime/test_server_config.py`). 실제 토큰은 휴리스틱의 1/1.16~1/1.53이라 체감 감소는 ~100토큰.
- 휴지통 복원은 EditMode 테스트가 실제 `$Recycle.Bin`을 써서 왕복 검증했다(`FileToolsUndoTests.MoveToRecycleBin_HasUndo_WithRestoreDescription`).
- 남은 것 = §6 수동 실측 10항목, LoRA 배터리 신규 그룹(§8)은 2·3차 뒤 일괄.
- **최종 리뷰 반영(리뷰 에이전트, Important 4건 전부 수정)**: write 되돌리기 바이트 일치 전제, 테마 두 키 개별 복원, `undo_last` 한 건씩 꺼내기, 휴지통 최신 항목 선택 + Minor(로드 시 repeat 검증·시각 포맷 불변 문화권·볼륨/음소거 no-op 생략 통일·테스트가 흘린 휴지통 항목 정리·포모도로 영속 테스트). 미반영 Minor = `create_folder`가 만든 상위 폴더까지 되돌리기, 휴지통 없는 드라이브 caveat(주석으로만), 레지스트리 직접 읽기(PsRunner 유지).
