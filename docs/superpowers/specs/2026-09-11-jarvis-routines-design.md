# 자비스 2차 보강 설계 — 사용자 정의 루틴(`routine`) + 슬롯 컨텍스트 13,312

작성 2026-09-11. 자비스 기능 재검토 6개 후보 중 2차분(1차 = `2026-09-11-jarvis-recurring-undo-design.md`). 3차 = 브라우저 URL·출력 장치·확인 기억하기.
사용자 결정: 히스토리 예산은 가드를 내리는 대신 **슬롯 컨텍스트를 12,288 → 13,312로 올린다**("컨텍스트 여유는 있어"). 가드는 원래 뜻대로 3,000을 지킨다.

## 1. 목표와 비목표

### 목표
- "출근 모드 켜줘" 한 마디로 저장해 둔 도구 호출 묶음(크롬·슬랙 열고 나란히 배치…)을 실행한다. 한 턴 도구 호출 상한(4)에 걸리지 않는다.
- "방금 한 것들을 출근 모드로 저장해" — 모델이 단계 JSON을 지어내지 않고 **최근 실행 기록**에서 그대로 저장한다(LoRA가 중첩 JSON에 약할 것이라는 예상을 피하는 주 경로).
- 위험 단계가 섞여 있으면 **확인 패널 한 번**에 전체 단계를 보여 준다. 루틴이 바꾼 것도 `undo_last`로 되돌아간다.

### 비목표
- 자비스 탭의 루틴 편집 UI(목록·삭제 버튼). 도구(`routine list/delete`)로 충분하고, 요구가 생기면 별칭 편집 버튼과 같은 패턴으로 붙인다.
- 조건 트리거(시간·이벤트로 자동 실행). 루틴은 사용자가 부를 때만 돈다.
- 루틴 안의 루틴, 화면 캡처, 마스코트 종료·재시작.

## 2. 도구 — 하나로 묶는다

도구 4개를 따로 두면 프롬프트 토큰이 약 260 늘어난다. 기존 `mascot(action=…)`처럼 **한 도구에 action enum**(약 100토큰). 카테고리 `self`(undo와 같은 이유 — 마스코트 자신의 기록).

```
routine(action: save|run|list|delete, name?, steps?, last_n?)
```
| action | 인자 | 동작 | 확인 |
|---|---|---|---|
| `save` | `name` + (`steps`: `[{tool, args}]` **또는** `last_n` 1~10) | 저장. 같은 이름이면 덮어씀 | `alias_register` 그룹(서버 dynamic_risk + 클라 RiskGroup). 패널 Detail에 단계 목록 |
| `run` | `name`(대소문자 무시, 부분 일치 하나) | 단계를 순서대로 실행 | 서버 risk safe. **클라 러너가 판정**: 단계 중 하나라도 확인 대상이면 패널 한 번(§4) |
| `list` | 없음 | `- 출근 모드 (3단계): launch_app, launch_app, snap_layout` | 없음 |
| `delete` | `name` | 삭제 | `alias_register` 그룹 |

서버 설명(120자 상한): `"Saved command sets: save(name + steps or last_n recent actions), run(name), list, delete(name)"`.
서버 상수 `ROUTINE_MAX_STEPS = 10`. 서버는 `routine` 호출의 클라 대기 시간을 `tool_timeout × ROUTINE_MAX_STEPS + confirm_wait + 여유`로 잡는다(`handlers/chat.py` 클라 도구 대기 한 곳). 다른 action도 같은 상한을 받지만 즉시 끝나므로 무해.

## 3. 저장·최근 기록

### 3.1 `RoutineStore`(`Jarvis/Tools/RoutineStore.cs`, 순수)
- 파일 `<DataDir>/routines.json`: `[{name, created, steps:[{tool, args:{…}}]}]`. 변경 즉시 저장, 락.
- `Save(name, steps)`: 이름 공백·`=`·줄바꿈 금지, 단계 1~10, 루틴 30개 상한(초과면 `ArgumentException` → `bad_arg`). 같은 이름(대소문자 무시)은 교체.
- `Find(query)`: id 없음. 이름 완전 일치 → 부분 일치가 **하나**일 때만. 둘 이상이면 null(도구가 후보 이름을 나열해 되묻게).
- `Delete(name)`, `All`.
- 금지 도구 검사는 저장소가 아니라 도구가 한다(레지스트리의 카테고리를 알아야 하므로): 카테고리 `self`·`screen`, 그리고 `routine`·`undo_last`·`list_undo`·`mascot`.

### 3.2 `JarvisRecentCalls`(`Jarvis/JarvisRecentCalls.cs`, 순수)
- 디스패처가 **성공한** 도구 호출을 `(tool, args 원본 딕셔너리)`로 기록. 최신이 앞, 상한 20, 락, 재시작 시 비움.
- 제외: 카테고리 `self`·`screen`(루틴에 넣을 수 없는 것과 같은 집합). 루틴 실행 중 단계는 기록하지 않는다(루틴을 루틴으로 다시 저장하는 순환 방지 — 러너가 `record:false`로 실행).
- `Last(n)`: 실행 순서대로(오래된 것 먼저) n개.

## 4. 실행(`RoutineTools` + 디스패처 확장)

### 4.1 디스패처 리팩터(`JarvisDispatcher`)
- `HandleCore` = 검사(카테고리·위험·확인) + `ExecuteAsync(tool, args, ct, record)`. `ExecuteAsync`가 타임아웃·메인스레드·undo 저널 push·최근 기록을 맡는다.
- 공개 `RunStepAsync(string toolName, ToolArgs args, CancellationToken ct)`: 카테고리 허용 검사 + `ExecuteAsync(record:false)`. 확인은 하지 않는다(러너가 이미 받았다).
- 공개 `StepNeedsConfirm(IJarvisTool tool, ToolArgs args, out string group)`: `tool.RiskGroup(args)`(실패 시 `"unknown"`) → `JarvisRiskPolicy.ShouldConfirm("safe", group, settings)`.
- 타임아웃: `ToolBase`에 `virtual int TimeoutSteps(ToolArgs) => 1`. 디스패처는 `timeoutMs × TimeoutSteps`. `LambdaTool`은 생성자 선택 인자 `timeoutSteps`로 받는다. `routine run`은 찾은 루틴의 단계 수(못 찾으면 1). 추가로 `ToolBase.ConfirmsInside(args)`가 true인 도구(`routine run`)는 실행 도중 스스로 패널을 띄우므로 디스패처가 `confirmWaitSec + 5초`를 예산에 더한다(서버 대기와 같은 식; 리뷰 #1).
- 확인 패널 Detail: `ToolBase.virtual string ConfirmDetail(ToolArgs) => null`(LambdaTool 선택 인자). 디스패처는 shell 카테고리면 스크립트, 아니면 `tool.ConfirmDetail(args)`. `routine save`는 단계 목록을 Detail로 준다.
- 생성자에 `JarvisRecentCalls recent = null` 추가.

### 4.2 러너(`Jarvis/Tools/RoutineTools.cs`)
`RoutineTools.Create(Func<RoutineStore>, Func<JarvisRecentCalls>, Func<JarvisDispatcher>, Func<JarvisToolRegistry>)` → `LambdaTool("routine", Self, …, risk: save/delete → AliasRegister, run/list → null, timeoutSteps, confirmDetail)`.

`run` 순서:
1. `Find(name)` — 없으면 `Failure("not_found", "'{q}' 루틴이 없어요")`, 둘 이상이면 `Failure("ambiguous", "…중 어느 것인가요?")`.
2. 단계마다 레지스트리 조회. 없는 도구·허용 안 된 카테고리는 실행 단계에서 실패로 보고(미리 막지 않는다 — 나머지는 돌아야 한다).
3. 위험 사전 판정(꺼진 카테고리·금지 도구 단계는 확인 대상에서 빼고 "(꺼짐)" 표시): `StepNeedsConfirm` 하나라도 true면 `host.ConfirmAsync` **한 번**: `Message = "'출근 모드' 루틴 5단계 중 2단계가 확인이 필요해요. 전부 실행할까요?"`, `Detail = "1. launch_app(name_or_path=chrome)\n⚠ 2. run_powershell(script=…)\n…"`(⚠ = 확인 대상, `JarvisDispatcher.Summarize`로 인자 요약; **셸 단계는 요약 아래에 스크립트 전문을 붙인다** — 직접 호출과 같은 정보량, 리뷰 #3), `WaitSec = 설정`. 거부 → `denied_by_user` / 시간 초과 → `confirm_timeout`, **아무 단계도 실행하지 않는다**.
4. 단계 실행: 금지 도구(self·screen·없는 도구)는 실행하지 않고 실패로 보고(손으로 고친 파일의 루틴 재귀 방지), 나머지는 `RunStepAsync` 순서대로, 실패해도 계속. 단계 로그 줄은 `showInLog` 설정을 따른다. 각 단계 뒤 `host.Log($"[JARVIS]   ├ {i}. {tool}({summary}) → ok|err:…")`. `ct` 취소는 즉시 중단(예외 전파 → superseded).
5. 결과: `"'출근 모드' 5단계 중 4 성공\n1. launch_app(chrome) → ok\n2. …"`. 하나라도 성공이면 `Success`, 전부 실패면 `Failure("routine_failed", 같은 보고)`.

`save`:
- `steps`가 있으면 그것을, 없고 `last_n`이 있으면 `recent.Last(n)`을, 둘 다 없으면 `Failure("missing steps", "단계 목록이나 last_n이 필요해요")`.
- 각 단계: `tool` 이름이 레지스트리에 있어야 하고 금지 집합(§3.1)이 아니어야 한다. 아니면 `bad_arg`로 어떤 단계가 문제인지 말한다.
- 성공 문구 `"'출근 모드' 저장 — 3단계: launch_app(chrome), launch_app(slack), snap_layout(two_side_by_side)"`.
- `steps` 파싱: `ToolArgs.Raw("steps")`가 `List<object>`이고 각 원소가 `Dictionary<string,object>`(`tool` 문자열, `args` 딕셔너리 선택).

## 5. 배선·표시
- `JarvisHost`: `RoutineStore`(DataDir/routines.json)·`JarvisRecentCalls`(20) 보유. 디스패처 생성자에 recent 전달, `JarvisToolSet.CreateAll(paths, timers, notes, undo, routines, recent, dispatcher, registry)`.
- `BuildConfirmMessage`: `routine` save → `"'{name}' 루틴을 저장할까요?"`, delete → `"'{name}' 루틴을 지울까요?"`.
- 자비스 탭 예문 리터럴 끝에 “방금 한 것들을 출근 모드로 저장해” 추가.
- 로그: `[JARVIS] routine(action=run, name=출근 모드) → ok` + 단계 줄.

## 6. 슬롯 컨텍스트 13,312
- `sql_schema.py`: DDL `context_length INTEGER DEFAULT 13312`, `DEFAULT_SLOT_CONTEXT = 13312`, `PREV_SLOT_CONTEXT = 12288`, `VALUE_MIGRATIONS`에 (2, "12288 → 13312", 같은 UPDATE) 추가. 10,240 사용자는 마이그레이션 1이 12,288로 올린 뒤 2가 13,312로 올린다(같은 `ensure_schema` 호출에서 연속 적용되는지 테스트).
- `manager/app.py` 구 config.json 이관: `CONTEXT ∈ {10240, 12288}` → 13312.
- `server_config.LLM.CONTEXT` 기본 13312(두 곳).
- `server_args.py` 주석: -np 2 → 약 25.9GB 추정(1024토큰당 0.2GB).
- 테스트: `test_sql_register`(기본값·마이그레이션 12288→13312·10240→13312 연쇄), `test_server_config`(CONTEXT 13312, 히스토리 예산 가드 **3,000 복귀**), `test_supervisor_launch_ctx`(-c 26624), `test_server_args`(`llm_total_context(13312) == 26624`), `test_server_config_api_mode`는 값만 바꿔도 되나 12288 리터럴이 의미상 "슬롯 값"이면 유지 가능 — 실패하는 것만 고친다.
- 웹 UI `Ui/web/js/tabs/llm.js`의 CONTEXT `def`도 13312(원래대로 버튼이 옛 값을 되살리지 않게).

## 7. 테스트

### 서버
- 카탈로그 93(클라 91), `routine` 계약(enum·`last_n` 범위·`steps` array·risk: save/delete = alias_register, run/list = None, `ROUTINE_MAX_STEPS == 10`).
- `chat.py` 클라 도구 대기 시간: `routine`이면 `tool_timeout × 10 + confirm_wait + slack`(기존 대기 시간 테스트 옆에).
- 토큰 예산 휴리스틱 상한 재측정(8,600 안이면 유지), 히스토리 예산 가드 3,000.
- 컨텍스트 §6 테스트.

### 클라(EditMode)
- `RoutineStoreTests`: 저장/찾기(완전·부분·모호)/삭제/교체/상한 30·10/영속/이름 검증.
- `JarvisRecentCallsTests`: 순서·상한·`Last(n)` 오래된 것 먼저.
- `JarvisDispatcherTests` 추가: 성공 호출이 recent에 기록(self·screen 제외), `RunStepAsync`는 확인 없이 실행, `TimeoutSteps`가 타임아웃을 곱함.
- `RoutineToolsTests`(FakeHost·FakeTool): run — 위험 단계 있으면 확인 1회·Detail에 ⚠, 거부 시 0단계 실행, 실패 뒤 계속 진행·보고 형식, 전부 실패면 `routine_failed`, 단계 undo가 저널에 쌓임, 루틴 실행 중 recent 미기록; save — `last_n`·`steps`·금지 도구·없는 도구·둘 다 없음; list/delete; 모호한 이름.
- `JarvisToolSetTests`: 도구 91개, `routine`이 self; **서버 정적 risk_group 도구(power·kill_process·empty_recycle_bin·run_powershell·run_command·type_text·send_hotkey·press_key·move_to_recycle_bin·delete_note·register_alias·toggle_wifi)는 전부 클라 `RiskGroup`이 non-null** — 루틴 단계 사전 판정은 클라 판정만 쓰기 때문.

### 수동 실측
| # | 항목 | 기대 |
|---|---|---|
| 1 | 메모장·계산기 켜고 "방금 한 두 개를 작업 세트로 저장해" | 확인 패널(Detail에 2단계) → 저장 |
| 2 | 둘 다 닫고 "작업 세트 실행" | 확인 없이 둘 다 켜짐, 로그에 단계 줄 |
| 3 | `run_powershell`이 든 루틴 실행 | 패널 1회, ⚠ 표시, 거부 시 아무것도 안 함 |
| 4 | 단계 하나가 실패하는 루틴 | 나머지 실행, 보고에 실패 줄 |
| 5 | 루틴 실행 뒤 "방금 거 취소" | 되돌릴 수 있는 단계가 되돌아감 |
| 6 | "루틴 뭐 있어" / "작업 세트 지워" | 목록 / 확인 뒤 삭제 |
| 7 | 서버 재시작 뒤 웹 UI 컨텍스트 | 13312 표시, llama-server `-c 26624` |
| 8 | LoRA ON 모델에 "출근 모드 켜줘"(저장된 루틴) | `routine(run)` 호출 |

## 8. 위험·결정 기록
- **단일 도구**: 토큰 절약 + LoRA가 본 패턴. 대신 인자 조합 검증은 도구 안에서 한다.
- **부분 실패 시 계속**: 루틴은 "여러 개를 한꺼번에"가 본질. 멈추면 사용자가 나머지를 손으로 해야 한다.
- **확인 1회**: 단계별로 물으면 루틴의 의미가 없다. 대신 Detail에 전부 보여 준다.
- **클라 판정만으로 확인 결정**: 서버 정적 위험 등급을 클라가 전부 미러링한다는 전제를 테스트로 고정한다.
- **컨텍스트 상향**: KV 캐시 슬롯당 +1,024토큰(-np 2 기준 총 +2,048 ≈ +0.4GB). 사용자 확인 완료.

## 9. 구현 결과 (2026-09-11)
- 브랜치 `feature/jarvis-routines`(계획 `docs/superpowers/plans/2026-09-11-jarvis-routines.md`).
- 서버 pytest 2,386 통과(1 skipped) / 클라 EditMode 1,779/1,780(리뷰 반영 뒤 재실행; 기존 서드파티 `OrtUnityEnvTest` 1건 제외, 1차 뒤 1,753 → 신규 26건) / PlayerBuild.Win64 OK.
- 카탈로그 93(클라 91). 도구 토큰 휴리스틱 전체 ON 8,573(상한 8,600 안), 기본 설정 8,382 → 슬롯 13,312에서 히스토리 예산 3,451(가드 3,000 복귀).
- 슬롯 컨텍스트 13,312: DDL 기본·마이그레이션 2(12288→13312, 10240 사용자는 1·2 연쇄)·config.json 이관 경로·`-c 26624`.
- 남은 것 = §7 수동 실측 8항목, 3차(브라우저 URL·출력 장치·확인 기억하기), LoRA 배터리 신규 그룹.
- **최종 리뷰 반영(Important 3건 전부 + Minor 5건)**: 루틴 확인 대기를 타임아웃 예산에 포함(`ConfirmsInside`), 웹 UI CONTEXT 기본값 13312, 셸 단계 스크립트 전문 표시, 실행 시 금지 도구 재검사, 꺼진 카테고리 "(꺼짐)"·확인 제외, 단계 로그 `showInLog` 준수, 저장 경계 깊은 복사(JSON 왕복), 서버 대기 특례를 `run`에만, 주석 갱신. 미반영 Minor = undo한 작업이 최근 기록에 남는 것(후속 결정), 10단계 루틴은 `undo_last(5)` 두 번.
