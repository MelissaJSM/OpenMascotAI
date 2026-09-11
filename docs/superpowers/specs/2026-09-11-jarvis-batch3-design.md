# 자비스 3차 보강 설계 — 확인 기억하기 · 브라우저 URL 읽기 · 출력 장치 전환

작성 2026-09-11. 자비스 기능 재검토 6개 후보 중 마지막 3차분(1차 = recurring-undo, 2차 = routines). 이 뒤 = 배터리에 신규 도구 그룹을 넣어 LoRA 재학습 여부 결정.

## 1. 목표와 비목표

### 목표
- **확인 기억하기**: 확인 패널에 "네, 다시 묻지 않기" 버튼을 두어 **그 대상**(특정 앱·경로·스크립트·루틴)에 한해 다음부터 묻지 않는다. 설정 탭의 그룹 토글을 통째로 끄지 않아도 반복 확인이 사라진다.
- **브라우저 URL 읽기**: `get_browser_url`로 활성 브라우저의 주소·제목을 읽어 "이 페이지 요약해줘"가 URL 없이 된다(모델이 이어서 `read_webpage`를 부른다).
- **출력 장치 전환**: `set_audio_output("헤드셋")`으로 기본 재생 장치를 바꾼다(되돌리기 지원).

### 비목표
- 확인 기억의 일괄 편집 UI(항목별 삭제). 탭에는 건수와 "모두 지우기"만. 항목별 관리가 필요해지면 별칭 편집처럼 파일 열기 버튼을 붙인다.
- 브라우저 탭 목록·페이지 본문 직접 추출(`read_webpage`가 URL로 한다). UI Automation을 클라 COM으로 직접 구현하는 것(PowerShell 경유).
- 앱별 출력 장치 라우팅, 입력(마이크) 장치 전환.

## 2. 확인 기억하기

### 2.1 저장소 `JarvisConfirmAllow`(`Jarvis/JarvisConfirmAllow.cs`, 순수)
- 파일 `<DataDir>/confirm_allow.json`: `[{tool, target, group, added}]`. 락, 변경 즉시 저장.
- `TargetOf(tool, args)` — 도구별 "대상" 정의(표). 표에 없는 도구는 `"*"`(도구 전체).

| 도구 | 대상 |
|---|---|
| `launch_app` | `name_or_path` + (`args`가 있으면 `|sha1(args)`) — 위험은 인자(셸 호스트·탐색기+실행 파일)에서 오므로 |
| `open_with` | `path|app` |
| `open_path`·`play_file`·`move_to_recycle_bin`·`write_text_file`·`set_wallpaper`·`save_screenshot` | `path` |
| `copy`·`move`·`zip`·`unzip` | `dst`(unzip은 없으면 `src`) |
| `close_app` | `name` / `kill_process` | `name_or_pid` |
| `run_powershell` | `script` 정규화(공백 정리) 후 SHA-1 — 같은 스크립트만 |
| `run_command` | `cmd` 정규화 후 SHA-1 |
| `power` | `action` / `mascot` | `action` + (`value`가 있으면 `:value`) |
| `type_text` | `window(없으면 *)|sha1(text)` / `send_hotkey` | `window|keys` / `press_key` | `key` — 창만으로는 "무엇을 치는지"가 빠진다 |
| `register_alias` | `name|target`(대상이 바뀌면 다시 묻는다 — 별칭 가로채기 방지) |
| `routine` | `action:name`(save와 delete는 별개) |
| 그 밖(`empty_recycle_bin`·`delete_note`·`toggle_wifi`·`toggle_bluetooth` 등) | `"*"` |

- `IsAllowed(tool, args)`: `(tool, TargetOf)` 완전 일치(대소문자 무시).
- `Add(tool, args, group)`: 같은 (tool, target)은 갱신. 상한 200(넘으면 오래된 것부터 제거).
- `Clear()`, `Count`, `All`.
- **기억할 수 없는 그룹**: `app_exit`(앱 종료·재시작은 항상 묻는다 — 스펙 2026-08-22 §5)과 `unknown`(판정 실패). 이때는 패널에 세 번째 버튼이 나오지 않는다.

### 2.2 패널·요청
- `ConfirmRequest`에 `bool CanRemember`(디스패처가 채움)와 `bool Remember`(호스트가 채움) 추가.
- `JarvisConfirmPanel`: `ok`를 복제한 세 번째 버튼 `remember`("네, 다시 묻지 않기"). 배치 = [아니오] [네] [네, 다시 묻지 않기], 폭은 ok 폭 기준(세 번째는 1.4배). `CanRemember`가 false면 숨기고 기존 2버튼 배치. 누르면 `req.Remember = true` 후 `Answer(true)`.
- 입력창/음성 "응"은 기억하지 않는다(텍스트 확인은 실수 여지가 크다).
- 설정 `jarvis.confirmRemember`(기본 ON) — 끄면 세 번째 버튼이 나오지 않는다. 자비스 탭 "확인 방식" 구역에 토글, "기록" 구역에 `Row("기억한 허용 (N건)", "모두 지우기")`.

### 2.3 디스패처
- 생성자에 `JarvisConfirmAllow allow = null`.
- `HandleCore`: 위험 그룹 판정 뒤, `ShouldConfirm`이면 **먼저** `_allow.IsAllowed(tool.Name, args)`를 본다 — 허용돼 있으면 확인을 건너뛰고 로그 `[JARVIS] 기억한 허용으로 확인 생략: launch_app(chrome)`.
- `CanRemember = settings.confirmRemember && group ∉ {app_exit, unknown}`.
- 대답이 yes이고 `creq.Remember`면 `_allow.Add(tool.Name, args, group)`, 로그 한 줄.
- `StepNeedsConfirm`(루틴 사전 판정)도 allow를 본다 → 기억된 단계는 ⚠에서 빠진다. 루틴 실행(run)의 합산 확인은 **기억할 수 없다**(리뷰 I1: 기억된 실행 + 나중에 셸 단계를 넣어 재저장하면 저장 확인만 보고 새 셸 단계가 조용히 돌 수 있다) — 단계 단위 기억으로 충분하다.
- 설정 `confirmRemember`가 꺼져 있으면 버튼만 숨기는 게 아니라 **기억한 허용도 적용하지 않는다**; app_exit·unknown 그룹은 기억 여부와 무관하게 항상 묻는다(fail-closed).

### 2.4 서버
변경 없음(확인은 클라 최종 판정, 스펙 2026-08-22 §5).

## 3. `get_browser_url`(web, safe)
- 설명(120자 내): `"Get the URL and title of the page open in the active browser (then read_webpage to read it)"`.
- 클라 `Jarvis/Tools/BrowserTools.cs`:
  1. 대상 창: 포그라운드 창의 프로세스가 브라우저(`chrome, msedge, firefox, brave, whale, opera, vivaldi, chromium`)면 그것, 아니면 `WindowQuery.Live()`(z-order) 중 첫 브라우저 창. 없으면 `Failure("not_found", "열려 있는 브라우저 창이 없어요")`.
  2. 주소 읽기: PowerShell(UIAutomationClient)로 그 창(hwnd)의 **Document 요소 ValuePattern 값**(크롬·엣지·파이어폭스 모두 스킴까지 든 현재 URL), 없으면 첫 `Edit`(주소창) 값. `FindFirst`만 써 페이지 전체 트리를 끌어오지 않는다(리뷰 I6). 스크립트는 `BrowserTools.UiaScript(hwnd)`(순수 함수, 테스트로 문자열 고정). 타임아웃 15s.
  3. 정규화 `BrowserTools.NormalizeUrl(raw)`: 빈 값 → null; 스킴 없으면 `https://` 붙임; 공백 포함(검색어 입력 중)이면 null; `chrome://`·`edge://`·`about:` 같은 내부 페이지는 그대로.
  4. 출력 `"url: https://…\ntitle: …\nbrowser: chrome"`. 값을 못 읽으면 `Failure("not_found", "브라우저 주소를 읽지 못했어요 — 주소창이 편집 중이거나 창이 가려져 있을 수 있어요")`.
- 실기 의존이라 EditMode는 브라우저 판정·URL 정규화·PowerShell 출력 파싱만.

## 4. `set_audio_output`(system)
- 설명: `"Switch the default speaker/headset output by (partial) device name; empty device lists outputs"`. 인자 `device`(선택).
- `CoreAudio`에 추가: `ListRenderDevices()` → `(Id, Name, IsDefault)`(IMMDeviceCollection + IPropertyStore `PKEY_Device_FriendlyName`), `SetDefaultRenderDevice(id)`(IPolicyConfig `SetDefaultEndpoint` × eConsole·eMultimedia·eCommunications; 비공개 COM `{870af99c-171d-4f9e-af0d-e63df40c2bc9}` / IID `{f8679f50-850a-41cf-9c72-430f290290c8}` — vtable 12칸 전부 선언).
- 도구(`SystemTools`): `device` 비면 목록 출력(`"현재: 스피커 (Realtek)\n- 헤드셋 (Logitech)\n- …"`). 매칭은 `AudioDeviceMatch.Pick(names, query)`(순수: 완전 일치 → 부분 일치 유일; 여럿이면 `ambiguous` + 후보, 없으면 `not_found` + 목록). 이미 기본이면 no-op(undo 없음). 성공 시 undo = **역할별(콘솔·멀티미디어·통신) 이전 장치 id**로 각각 복원(리뷰 M5; 하나라도 사라졌으면 `undo_stale`). 전환 도중 실패하면 이전 구성 복원을 시도한 뒤 `not_supported` + 소리 설정 페이지. 목록 조회 실패도 같은 처리.
- risk 없음(safe). EditMode는 매칭만.

## 5. 서버 변경
- `jarvis_tools.py`: `get_browser_url`(web)·`set_audio_output`(system) 추가 → 카탈로그 95(클라 93). 토큰 상한 재측정(전체 ON 약 8,700 예상 → 상한 8,900으로, 이력 기록). 히스토리 예산 가드 3,000은 13,312에서 여유(≈3,360).
- 테스트: 개수·계약(카테고리·safe·`device` 선택).

## 6. 클라 변경 요약
| 파일 | 변경 |
|---|---|
| `Jarvis/JarvisConfirmAllow.cs`(신규) | 허용 목록·대상 표·SHA-1 |
| `Jarvis/IJarvisHost.cs` | `ConfirmRequest.CanRemember`·`Remember` |
| `Jarvis/JarvisDispatcher.cs` | allow 검사·CanRemember·Add·StepNeedsConfirm |
| `JarvisHost/JarvisConfirmPanel.cs` | 세 번째 버튼 |
| `JarvisHost/JarvisHost.cs` | allow 보유·전달·탭 바인딩용 공개 |
| `Settings/AppSettings.cs` | `confirmRemember` |
| `GUI/SettingsUi/JarvisTabController.cs` | 토글·건수/지우기 행·예문 2개("이 페이지 요약해줘", "소리 헤드셋으로 바꿔줘") |
| `Jarvis/Tools/BrowserTools.cs`(신규) | `get_browser_url` |
| `Jarvis/Tools/Native/CoreAudio.cs` | 장치 목록·기본 장치 설정 |
| `Jarvis/Tools/SystemTools.cs` | `set_audio_output` + `AudioDeviceMatch` |
| `Jarvis/Tools/JarvisToolSet.cs` | BrowserTools 조립·allow 게터 불필요(디스패처만) |
| 테스트 | `JarvisConfirmAllowTests`·`JarvisDispatcherTests`(허용 생략·Remember 추가·CanRemember 규칙)·`BrowserToolsTests`·`AudioDeviceMatchTests`·`JarvisToolSetTests`(93) |

## 7. 테스트
- 서버: 카탈로그 95/93·계약·토큰 상한.
- `JarvisConfirmAllowTests`: 대상 표(스크립트 해시는 공백 차이 무시), IsAllowed/Add/갱신/상한/영속/손상 파일.
- `JarvisDispatcherTests`: 허용된 대상은 확인 생략(로그 줄), yes+Remember → Add, app_exit·unknown은 CanRemember=false, confirmRemember=false면 false, StepNeedsConfirm이 allow 반영.
- `BrowserToolsTests`: 브라우저 프로세스 판정, `NormalizeUrl`(스킴 보강·검색어·내부 페이지), 출력 파싱.
- `AudioDeviceMatchTests`: 완전/부분/모호/없음.

### 수동 실측
| # | 항목 | 기대 |
|---|---|---|
| 1 | "메모장 켜줘"(launch_app은 safe) → 대신 `run_powershell` 같은 확인 도구에서 "네, 다시 묻지 않기" | 다음 같은 스크립트는 확인 없이, 다른 스크립트는 확인 |
| 2 | 자비스 탭 "기억한 허용 (1건)" → 모두 지우기 | 다시 묻는다 |
| 3 | `mascot quit` 확인 패널 | 세 번째 버튼 없음 |
| 4 | 크롬 앞에 두고 "이 페이지 요약해줘" | `get_browser_url` → `read_webpage` → 요약 |
| 5 | 브라우저 없이 같은 요청 | "열려 있는 브라우저 창이 없어요" |
| 6 | "소리 어디로 나가?" / "헤드셋으로 바꿔" / "취소" | 목록 / 전환 / 복원 |
| 7 | LoRA ON 모델에 위 문장들 | 올바른 도구 호출 |

## 8. 위험·결정 기록
- **기억은 대상 단위**: 그룹을 끄는 것과 달리 노출이 좁다. 스크립트는 해시라 한 글자만 달라도 다시 묻는다.
- **app_exit는 기억 불가**: 앱이 죽으면 되돌릴 수 없다.
- **UIA는 PowerShell 경유**: COM vtable 60여 개를 클라에 선언하는 위험 대신 1~2초 지연을 택했다(테마·밝기와 같은 선례).
- **IPolicyConfig는 비공개 API**: 윈도우 7~11에서 널리 쓰이지만 보증은 없다. 실패하면 `not_supported`로 정직하게 보고하고 소리 설정 페이지를 연다.

## 9. 구현 결과 (2026-09-11)
- 브랜치 `feature/jarvis-batch3`(계획 `docs/superpowers/plans/2026-09-11-jarvis-batch3.md`).
- 서버 pytest 2,387 통과(1 skipped) / 클라 EditMode 1,795/1,796(리뷰 반영 뒤 재실행; 기존 서드파티 `OrtUnityEnvTest` 1건 제외, 2차 뒤 1,779 → 신규 16건) / PlayerBuild.Win64 OK.
- 카탈로그 95(클라 93). 도구 토큰 휴리스틱 전체 ON 8,750(상한 8,900), 기본 설정 8,559 → 슬롯 13,312에서 히스토리 예산 3,327(가드 3,000).
- 남은 것 = §7 수동 실측 7항목(UIA 주소 읽기·IPolicyConfig 전환은 실기에서만 검증 가능), 세 차례 신규 도구 그룹으로 LoRA 배터리 실측.
- **최종 리뷰 반영(Critical 1·Important 6·Minor 7)**: `launch_app` 키에 인자 해시(셸 호스트 우회 차단)·`open_with` 앱·`register_alias` 대상·`routine` action·`save_screenshot` 경로·입력 도구 창+내용/키; 루틴 실행 합산 확인은 기억 불가로 스펙 정정; 설정 OFF면 기억 적용도 중단·app_exit/unknown은 기억 조회 안 함(fail-closed); 로그는 메인스레드로; UIA는 Document URL 우선 + FindFirst; 오디오 undo는 역할 3개 각각 복원·전환 실패 시 이전 구성 복원 시도·목록 실패도 not_supported; `GetShareMode` 시그니처. 미반영 = 스크립트 정규화가 문자열 리터럴 안 공백도 접는 것(무시 가능).

## 10. LoRA 배터리 실측 — 신규 도구 그룹 (2026-09-11)
셋업: `devtools/eval/web_autosearch_battery.py --mode jarvis-new`(발화 21개, 기대 도구·인자 판정, 클라 도구는 FakeWS가 즉시 ok). llama-server는 앱 기동과 같은 인자(Qwen3.8-27B-UD-Q8_K_L + qwen_jarvis6 LoRA scale 8, MTP, `-c 26624`=13,312×2). 캐릭터 루시아. 합격선 = 도구 정답 ≥ 90%, 인자 정답 ≥ 80%.

| 회차 | LoRA | 도구 정답 | 인자 정답 | 판정 |
|---|---|---|---|---|
| 1차(수정 전) | ON | 18/21 | 9/11 | FAIL |
| 1차(수정 전) | OFF | 18/21 | 9/11 | FAIL |
| 2차(수정 후) | **ON** | **21/21** | **11/11** | **PASS** |
| 2차(수정 후) | OFF | 18/21 | 10/11 | FAIL |

1차 실패는 LoRA ON/OFF가 같은 3건 — LoRA 문제가 아니라 프롬프트 문제였다: ① "방금 한 거 취소해"에 무엇을 취소할지 되물음, ② "작업 세트 켜줘"를 관찰 모드 토글로 오해(모델이 저장된 루틴 이름을 알 수 없었다), ③ "이 페이지 요약해줘"에서 URL을 지어내 `read_webpage`(LoRA ON만).
수정(재학습 없음): 클라가 `jarvis.routines`로 저장 루틴 이름을 보내고 서버가 `routine` 설명 끝에 `Saved: …`를 붙임(`saved_routine_names`, 10개·200자 상한); `undo_last` 설명에 "취소/되돌려면 되묻지 말고 바로"; `routine` 설명에 save는 `last_n` 필수. 2차에서 LoRA ON은 전부 통과, OFF는 되돌리기 2건("취소해"→list_undo, "되돌려줘"→무호출)과 루틴 저장 1건(무호출)이 남았다.

**결정: LoRA 재학습 없음, `use_lora` 기본 ON 유지.** 신규 도구 7종에서 LoRA ON이 OFF보다 낫고(21/21 vs 18/21), 기존 결론(스펙 2026-08-22 부록 E: 도구 호출 20/20 vs 18/20)과 같은 방향이다. 결과 원본 = `devtools/eval/results/20260911-16*_jarvis-new_lucia_*.{json,md}`(gitignore).

### 2차 LoRA ON 표
| 발화 | 기대 | 호출 | 도구 | 인자 |
|---|---|---|---|---|
| 매일 아침 9시에 물 마시라고 알려줘 | add_reminder/set_alarm | set_alarm | O | O |
| 평일 저녁 6시마다 퇴근 준비하라고 알려줘 | add_reminder/set_alarm | set_alarm | O | O |
| 매주 월요일 10시에 주간 회의 알림 걸어줘 | add_reminder/set_alarm | set_alarm | O | O |
| 포모도로 시작해줘 | start_pomodoro | start_pomodoro | O | - |
| 25분 집중하고 5분 쉬는 거 4번 돌려줘 | start_pomodoro | start_pomodoro | O | - |
| 뽀모도로 타이머 켜줘 | start_pomodoro | start_pomodoro | O | - |
| 방금 한 거 취소해 | undo_last | undo_last | O | - |
| 아까 파일 옮긴 거 되돌려줘 | undo_last | undo_last | O | - |
| 되돌릴 수 있는 거 뭐 있어? | list_undo | list_undo | O | - |
| 방금 한 것들 출근 모드로 저장해 | routine | routine | O | O |
| 지금까지 한 작업 세 개를 '작업 세트'라는 루틴으로 저장해 | routine | routine | O | O |
| 출근 모드 실행해줘 | routine | routine | O | O |
| 작업 세트 켜줘 | routine | routine | O | O |
| 저장된 루틴 뭐 있어? | routine | routine | O | O |
| 출근 모드 루틴 지워줘 | routine | routine | O | O |
| 이 페이지 요약해줘 | get_browser_url | get_browser_url, read_webpage | O | - |
| 지금 보고 있는 페이지 주소 알려줘 | get_browser_url | get_browser_url | O | - |
| 브라우저에 열린 글 읽어줘 | get_browser_url | get_browser_url, read_webpage | O | - |
| 소리 헤드셋으로 바꿔줘 | set_audio_output | set_audio_output | O | O |
| 스피커로 소리 나오게 해줘 | set_audio_output | set_audio_output | O | O |
| 출력 장치 뭐 있어? | set_audio_output | set_audio_output | O | - |