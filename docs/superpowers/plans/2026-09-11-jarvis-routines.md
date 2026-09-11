# 자비스 루틴(`routine`) + 슬롯 컨텍스트 13,312 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 스펙 `docs/superpowers/specs/2026-09-11-jarvis-routines-design.md` 구현 — 단일 도구 `routine(save|run|list|delete)`, 최근 실행 기록에서 저장, 확인 1회 실행, 슬롯 컨텍스트 13,312.

**Architecture:** 서버는 카탈로그 1개 + 클라 도구 대기 시간 특례 + 컨텍스트 기본값/마이그레이션. 클라는 `RoutineStore`(영속)·`JarvisRecentCalls`(세션)·`RoutineTools`(러너)를 `OpenMascotAI.Jarvis` 순수 어셈블리에 두고, 디스패처를 "검사/확인"과 "실행(`ExecuteAsync`)"으로 나눠 러너가 실행 경로를 재사용한다.

**Tech Stack:** 1차 계획과 동일(pytest conda `projectLucia`, Unity 6000.3.5f2 EditMode). 공통 명령·커밋 꼬리·`git add` 규칙(명시 파일만)도 1차 계획 그대로.

---

### Task 1: 슬롯 컨텍스트 13,312 (서버)
**Files:** `Core/db/sql_schema.py`, `Core/manager/app.py`, `Core/runtime/server_config.py`, `Core/LlamaCpp/server_args.py`(주석), tests: `tests/db/test_sql_register.py`, `tests/runtime/test_server_config.py`, `tests/manager/test_supervisor_launch_ctx.py`, `tests/ai/test_server_args.py`
- [ ] 테스트 먼저: `DEFAULT_SLOT_CONTEXT == 13312`, DDL DEFAULT 13312, 새 DB 13312, 12288 사용자 → 13312(마이그레이션 2, `report["migrated"]` 1건), 10240 사용자 → 13312(한 번의 `ensure_schema`에서 1·2 연쇄, `migrated` 2건), 마이그레이션은 한 번만(13312에서 사용자가 12288로 되돌리면 유지), 히스토리 예산 가드 `after >= 3000` 복귀, `-c == "26624"`, `llm_total_context(13312) == 26624`.
- [ ] 구현: `PREV_SLOT_CONTEXT = 12288`, `DEFAULT_SLOT_CONTEXT = 13312`, `VALUE_MIGRATIONS += (2, "12288 → 13312", UPDATE … WHERE context_length = 12288)`; `app.py`는 `CONTEXT in (LEGACY, PREV)` → DEFAULT; `server_config` 두 곳 13312; `server_args.py` 주석 추정치(-np 2 ≈ 25.9GB).
- [ ] `pytest tests/db tests/runtime tests/manager tests/ai -q` 통과 → 커밋 `feat(server): 슬롯 컨텍스트 기본 13,312 — 값 마이그레이션 2단계·히스토리 예산 가드 3,000 복귀`.

### Task 2: 서버 카탈로그 `routine` + 클라 도구 대기 특례
**Files:** `Core/ai/jarvis_tools.py`, `Core/server/handlers/chat.py`, tests: `tests/ai/test_web_tools.py`(개수 93/91 + 계약), `tests/ai/test_jarvis_tools.py`(토큰 상한 재측정), `tests/server/test_ws_chat_jarvis.py`(대기 시간)
- [ ] 테스트: `routine` category self·server_side False·`action` enum·`last_n` 1~10·`steps` type array·`dynamic_risk({"action":"save"}) == "alias_register"`, delete도, run/list는 None; `ROUTINE_MAX_STEPS == 10`; `chat._client_tool_wait("routine", "safe", 30, 30)`이 `30*10 + 30 + slack`(함수로 추출해 테스트).
- [ ] 구현:
  ```python
  ROUTINE_MAX_STEPS = 10
  def _routine_risk(args): return "alias_register" if str(args.get("action") or "").strip().lower() in ("save", "delete") else None
  ToolSpec("routine", "self",
           "Saved command sets: save(name + steps or last_n recent actions), run(name), list, delete(name)",
           {"action": _s(enum=["save", "run", "list", "delete"]), "name": _s("routine name the user will say"),
            "steps": {"type": "array", "items": {"type": "object"}, "description": "[{tool, args}] to save (or use last_n)"},
            "last_n": _i("save the last N actions just executed", 1, ROUTINE_MAX_STEPS)},
           ("action",), dynamic_risk=_routine_risk),
  ```
  `chat.py`: `def _client_tool_wait(name, risk, tool_timeout, confirm_wait)` = 기존 식 + `name == "routine"`이면 `tool_timeout * jarvis_tools.ROUTINE_MAX_STEPS + confirm_wait + slack`; `_request_tool_result`가 이걸 쓴다.
- [ ] 커밋 `feat(jarvis): 카탈로그 routine(save/run/list/delete) + 서버가 루틴 호출은 단계 수만큼 기다림`.

### Task 3: `RoutineStore` + `JarvisRecentCalls`
**Files:** `Jarvis/Tools/RoutineStore.cs`(신규), `Jarvis/JarvisRecentCalls.cs`(신규), tests `RoutineStoreTests.cs`, `JarvisRecentCallsTests.cs`
- [ ] `RoutineStep { string Tool; Dictionary<string,object> Args; }`, `Routine { string Name; DateTime Created; List<RoutineStep> Steps; }`. `RoutineStore(file)`: `Save(name, steps)`(검증: 이름 공백·`=`·줄바꿈 → ArgumentException; 단계 1~10; 30개 상한; 같은 이름 교체), `Find(query)`(완전 → 부분 유일), `FindCandidates(query)`(부분 일치 이름들), `Delete(name)`, `All`, JSON 저장/로드(JarvisJson, 깨진 파일은 빈 목록).
- [ ] `JarvisRecentCalls(cap)`: `Record(string tool, Dictionary<string,object> args)`, `Last(int n)`(오래된 것 먼저), `Count`, `Clear`. 락.
- [ ] 테스트 통과 → 커밋.

### Task 4: 디스패처 리팩터 — `ExecuteAsync`·`RunStepAsync`·`StepNeedsConfirm`·`TimeoutSteps`·`ConfirmDetail`·최근 기록
**Files:** `Jarvis/JarvisDispatcher.cs`, `Jarvis/Tools/ToolBase.cs`, tests `JarvisDispatcherTests.cs`
- [ ] `ToolBase`: `public virtual int TimeoutSteps(ToolArgs args) => 1; public virtual string ConfirmDetail(ToolArgs args) => null;` `LambdaTool` 생성자에 `Func<ToolArgs,int> timeoutSteps = null, Func<ToolArgs,string> confirmDetail = null`.
- [ ] 디스패처: 생성자 `(registry, host, log, undo = null, recent = null)`; `HandleCore`의 실행 부분을 `ExecuteAsync(IJarvisTool tool, ToolArgs args, CancellationToken ct, bool record)`로 분리(타임아웃 × `TimeoutSteps`, 성공 시 undo push + `record && 카테고리 ∉ {self, screen}`이면 `_recent.Record(tool.Name, args.ToDictionary())`). `ToolArgs`에 `Dictionary<string,object> ToDictionary()`(사본) 추가. 공개 `RunStepAsync(string toolName, ToolArgs args, CancellationToken ct)`: 도구 없음 → `not_implemented`, 카테고리 → `category_disabled`, 아니면 `ExecuteAsync(record:false)`; 반환 `ToolOutcome`. 공개 `bool StepNeedsConfirm(IJarvisTool tool, ToolArgs args)`. 확인 패널 Detail: shell이면 스크립트, 아니면 `tool.ConfirmDetail(args)`.
- [ ] 테스트: 성공 호출이 recent에 기록·self/screen 제외·실패 미기록; `RunStepAsync`는 위험 그룹이 있어도 확인 없이 실행; `TimeoutSteps=3`이면 `TimeoutOverrideMs` 3배까지 기다림; `ConfirmDetail`이 패널 Detail로 감.
- [ ] 커밋.

### Task 5: `RoutineTools`(러너) + 배선 + 예문 + 개수
**Files:** `Jarvis/Tools/RoutineTools.cs`(신규), `Jarvis/Tools/JarvisToolSet.cs`, `JarvisHost/JarvisHost.cs`, `Jarvis/JarvisDispatcher.cs`(BuildConfirmMessage), `GUI/SettingsUi/JarvisTabController.cs`, tests `RoutineToolsTests.cs`, `JarvisToolSetTests.cs`(91·routine self·정적 risk 미러 12종)
- [ ] 러너는 스펙 §4.2 순서 그대로. 금지 집합 `IsForbidden(tool) = tool.Category is self|screen`. `steps` 파싱 `ParseSteps(ToolArgs)`. 확인 Detail 줄: `$"{(needs ? "⚠ " : "")}{i}. {tool}({JarvisDispatcher.Summarize(args)})"`.
- [ ] `CreateAll(paths, timers, notes, undo, routines, recent, dispatcher, registry)`; `JarvisHost`: `_routines = new RoutineStore(Path.Combine(_dataDir, "routines.json"))`, `RecentCalls = new JarvisRecentCalls(20)`, 디스패처에 전달.
- [ ] `BuildConfirmMessage`: `case "routine"` save/delete 문구.
- [ ] 예문 리터럴 끝에 “방금 한 것들을 출근 모드로 저장해”.
- [ ] 자비스 테스트 전체 통과 → 커밋.

### Task 6: 전체 검증·스펙 §9·병합
- [ ] 서버 pytest 전체, 클라 EditMode 전체, PlayerBuild.Win64. 토큰 예산 실측값·히스토리 예산을 스펙 §9에 기록. 최종 리뷰 에이전트 1회 → Important 이상 반영 → main ff 병합.
