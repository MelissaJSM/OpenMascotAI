# Unity 클라이언트 WS 로그 RPC 전환 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Unity 클라이언트에서 MySQL 직접 접근을 제거하고 서버 WS RPC(log_query/log_delete/log_delete_all)로 전환. 스펙: `docs/superpowers/specs/2026-08-07-client-ws-log-migration-design.md`

**Architecture:** `ServerClient.cs`에 request_id 상관 RPC 계층 신설 → `MySQLManager.cs`(씬 GUID 보존, 클래스명 유지) 내부를 RPC 위임으로 전면 교체 → 호출부 4파일 콜백 전환 → MySqlConnector 패키지 제거. **자동 테스트 없음** — 단계별 커밋 후 사용자 Unity 에디터 컴파일/플레이 검증 게이트.

**Tech Stack:** Unity C# (JsonUtility, UnityWebRequest, 코루틴, ConcurrentQueue 메인스레드 펌프)

**공통 규칙:**

- 클라이언트 루트: `C:\Users\USERNAME\Documents\GitHub\ProjectLucia` (홈 리포 내부 — `git add`는 `Documents/GitHub/ProjectLucia/Assets/...` 상대 경로, commit timeout 300000ms)
- **씬(.unity)·프리팹(.prefab)·.meta 파일 수정 금지** (MySqlConnector 폴더 삭제 시의 .meta 동반 삭제만 예외)
- 클래스명·public MonoBehaviour 필드명 변경 금지 (씬 직렬화 참조 보존). 설정 화면 UI 오브젝트는 방치 (기능 배선만 제거).
- 서버 op 계약 (1단계 확정, 정확히 준수):
  - 송신: `{"op":"log_query","data":{"request_id":"...","limit":0,"offset":0}}` / `log_delete`는 data에 `log_id` / `log_delete_all`은 data에 request_id만
  - 수신: `{"op":"log_query_result","request_id":"...","logs":[9필드]}` / `{"op":"log_delete_result","request_id","ok"}` / `{"op":"log_delete_all_result","request_id","ok"}` — request_id는 **최상위**
  - logs 9필드: id,user,assistant,emotion,userTime,assistantTime,isFeedback,isLearning,feedbackData (기존 `LogData` DTO와 1:1 — feedbackHint 없음)
- 각 태스크 후 컴파일 검증 대체 수단: 수정 파일의 괄호·시그니처 정합을 자체 재검토 + 참조 심볼 전수 Grep (실컴파일은 Task C5 사용자 게이트)

---

### Task C0: 기준 확인

- [ ] **Step 1:** `git status --short -- Documents/GitHub/ProjectLucia/Assets/Scripts` 로 작업 전 클라이언트 스크립트 변경 유무 확인 (기존 미커밋 변경이 있으면 보고 후 대기).
- [ ] **Step 2:** `git log --oneline -1` 기록.

---

### Task C1: ServerClient.cs — RPC 계층 + 기록 코드 제거

**Files:** Modify: `Assets/Scripts/ProjectLucia/Server/ServerClient.cs`

- [ ] **Step 1: DTO·pending 인프라 추가** — 기존 `Packet<T>`/payload 클래스들 옆에 (파일 내 기존 [Serializable] 클래스 위치·스타일 확인 후 동일하게):

```csharp
[Serializable] public class LogQueryPayload { public string request_id; public int limit; public int offset; }
[Serializable] public class LogDeletePayload { public string request_id; public int log_id; }
[Serializable] public class LogDeleteAllPayload { public string request_id; }
[Serializable] public class LogQueryResult { public string op; public string request_id; public List<LogData> logs; }
[Serializable] public class LogOpResult { public string op; public string request_id; public bool ok; }
```

주의: `LogData`는 `LogID.cs`의 기존 DTO 재사용 (필드명이 JSON 키와 1:1). JsonUtility는 `List<T>` 직렬화 가능.

필드 추가 (기존 private 필드 구역):

```csharp
// 로그 RPC 요청-응답 상관: request_id → (성공 콜백, 타임아웃 코루틴)
private readonly Dictionary<string, Action<string>> _pendingLogOps = new();
private const float LogOpTimeoutSec = 10f;
```

콜백 저장은 "raw json을 받는 Action<string>"으로 통일 — HandleIncoming(수신 스레드)에서 request_id만 뽑아 매칭하고, 파싱·실행은 `_main` 큐에서. request_id 추출은 기존 `QuickOp` 패턴을 참고한 경량 파서 `QuickRequestId(json)` 추가 (JsonUtility 파싱 전에 문자열 검색 — QuickOp과 동일 기법).

- [ ] **Step 2: RPC 공개 메서드 3종 + 타임아웃**

```csharp
public void RequestLogQuery(int limit, int offset, Action<List<LogData>> onResult)
{
    var rid = Guid.NewGuid().ToString("N");
    RegisterPending(rid, json => {
        var res = JsonUtility.FromJson<LogQueryResult>(json);
        onResult?.Invoke(res?.logs ?? new List<LogData>());
    }, onTimeout: () => onResult?.Invoke(new List<LogData>()));
    SendJson(new Packet<LogQueryPayload> { op = "log_query",
        data = new LogQueryPayload { request_id = rid, limit = limit, offset = offset } });
}
// RequestLogDelete(logId, Action<bool>) / RequestLogDeleteAll(Action<bool>) 동일 패턴 —
// LogOpResult.ok 전달, 타임아웃 시 false
```

`RegisterPending(rid, onJson, onTimeout)`: `_pendingLogOps[rid]` 등록 + 타임아웃 코루틴 시작 (LogOpTimeoutSec 후 아직 pending이면 제거하고 `_main` 큐로 onTimeout 실행). 응답 도착 시 코루틴 정지 처리(코루틴 핸들 보관 or pending 제거 후 코루틴이 자가 확인). 연결 종료(`Close`)·재연결 시 pending 전부 타임아웃 콜백으로 flush.

- [ ] **Step 3: HandleIncoming 분기 추가** — 기존 switch에:

```csharp
case "log_query_result":
case "log_delete_result":
case "log_delete_all_result":
    ResolvePending(json);   // QuickRequestId로 rid 추출 → pending 콜백을 _main 큐로
    break;
```

- [ ] **Step 4: 클라이언트 기록 코드 제거**
  - `OnObserveResult`의 try/catch째 `InsertLogData("System:BackgroundEvent", ...)` 블록 제거 (923행 부근 — `HandleResponseCompletion` 호출은 유지)
  - `OnChatResult`의 try/catch째 `InsertLogData(_lastUserMessage, ...)` 블록 제거 (953행 부근)
  - `OnFeedbackResult`의 `_mySQLManager.UpdateFeedbackData(...)` 제거 — `_onFeedbackCompleted` 콜백 호출만 유지
  - `_lastFeedbackMessage`/`_lastFeedbackId`가 다른 곳에서 안 쓰이면 필드·대입도 제거 (Grep 확인)

- [ ] **Step 5: chat payload에 user_time 추가** — `ChatPayload` 클래스에 `public string user_time;` 추가, `SendChatPacket`에서 `user_time = userDateTime` (442행에서 `userDateTime = NowString()` 세팅됨 — 전송 후 `userDateTime = null` 리셋을 기존 InsertLogData가 하던 것 대신 SendChatPacket에서 수행). 서버는 이 필드가 없으면 수신 시각 폴백이므로 형식은 기존 NowString() 그대로.

- [ ] **Step 6: MySQL 폴링 제거** — `MySqlSyncLoop`·`SyncMySqlStatusToUiAsync` 코루틴 삭제, `Start()`의 `StartCoroutine(MySqlSyncLoop())` 삭제, `enableMysqlSync`/`mysqlSyncCooldown` **[SerializeField] 필드는 유지하되 [Obsolete] 주석 처리 금지 — 삭제하면 씬 직렬화 경고만 뜨고 무해하므로 삭제한다** (SerializeField 제거는 씬을 깨뜨리지 않음, 값만 버려짐). `MySqlStatusText` UI 갱신은 삭제된 폴링 대신: WS 연결 성립/종료 시점에 "서버 연결됨(내장 DB)"/"서버 연결 안 됨" 문구로 갱신 (기존 SetServerStatusText 패턴 참고, 같은 Text 슬롯 재사용).

- [ ] **Step 7: 자체 검증** — 수정 파일에서 `InsertLogData|UpdateFeedbackData|InQuiryServerSettingData|MySqlSync` 참조 0건 Grep, 신규 심볼 정의-사용 대응 확인, 커밋:

```bash
git add Documents/GitHub/ProjectLucia/Assets/Scripts/ProjectLucia/Server/ServerClient.cs
git commit -m "feat(client): 로그 WS RPC 계층 — request_id 상관·타임아웃, 직접 기록 제거"
```

---

### Task C2: MySQLManager.cs — 파사드 내부 전면 교체

**Files:** Modify: `Assets/Scripts/ProjectLucia/Server/MySQLManager.cs`

- [ ] **Step 1: 재작성** — `using MySqlConnector` 제거, 전체 내용을 다음 구성으로:
  - 헤더 주석: "클래스명은 씬 참조(GUID) 보존용 잔재 — 실체는 서버 로그 RPC 프록시 (2026-08-07 SQLite 전환 2단계)"
  - 유지: MonoBehaviour 상속, `Awake`의 `_serverClient` 획득 (`_actionManager`도 피드백 액션에 계속 필요하면 유지)
  - 교체 메서드 (콜백 시그니처):

```csharp
public void InQuiryLogData(int limit, int offset, Action<List<LogData>> onResult)
    => _serverClient.RequestLogQuery(limit, offset, onResult);
public void DeleteLogData(int logId, Action<bool> onDone)
    => _serverClient.RequestLogDelete(logId, onDone);
public void AllDeleteLogData(Action<bool> onDone)
    => _serverClient.RequestLogDeleteAll(onDone);
public void ConnectToDatabase(bool open)   // 인트로 STEP 2 — 서버 /health 확인
    => StartCoroutine(CheckServerHealth());
```

  - `CheckServerHealth` 코루틴: `UnityWebRequest.Get(서버 health URL)` timeout 5s → 성공 시 `SettingData.IsIntroSql = true` + 로그, 실패 시 false + 기존 `_actionManager?.ErrorCharacterAction(1000, false)` 유지. health URL은 ServerClient의 URL 조립 로직 재사용 (public 접근자 없으면 `BuildUrlsFromSettingData` 패턴과 동일하게 `SettingData` IP/포트에서 조립).
  - 삭제: `BuildConnectionString`/`CreateConnection`, `InsertLogData`(+Async), `UpdateFeedbackData`(+Async), `InQuiryServerSettingData`(+Async), `ReplaceServerSettingData`(+Async), `OnRestartSQLServerAsync`, `*Async` 전부, `SuppressUnitySideEffects`(폴링 전용이었음 — 잔존 참조 Grep 후).

- [ ] **Step 2: 잔존 참조 전수 확인** — `grep -rn "InsertLogData\|UpdateFeedbackData\|SuppressUnitySideEffects\|ReplaceServerSettingData\|OnRestartSQLServerAsync\|InQuiryServerSettingData" Assets/Scripts` → 0건이어야 함 (호출부는 Task C3에서 이미/곧 정리 — 순서상 C3와 같은 커밋로 묶어도 됨).

- [ ] **Step 3: 커밋** (C3와 분리 컴파일이 안 되므로 **C2+C3를 한 커밋으로**해도 됨 — 아래 C3 Step 5 참조)

---

### Task C3: 호출부 4파일 전환

**Files:** Modify: `Assets/Scripts/ProjectLucia/GUI/LogController.cs`, `Assets/Scripts/Intro/IntroController.cs`, `Assets/Scripts/ProjectLucia/Server/SettingController.cs`, `Assets/Scripts/ProjectLucia/GUI/InputHandler.cs`, `Assets/Scripts/ProjectLucia/Server/SaveController.cs`, `Assets/Scripts/ProjectLucia/Status/SettingData.cs`

- [ ] **Step 1: LogController** —
  - 로그 패널 열기(182행 부근): `var list = InQuiryLogData(0,0)` 동기 호출 → `_mysqlManager.InQuiryLogData(0, 0, list => StartCoroutine(CreatePrefabsRoutine(list)))` 콜백 전환 (기존 코루틴 시그니처 확인 후 맞춤)
  - 피드백 콜백(376행 부근): `UpdateFeedbackData(...)` 호출 삭제 — 서버가 이미 UPDATE. `FeedbackPrefabs` UI 갱신 로직은 유지
  - 삭제(421행 부근): `DeleteLogData(logID)` → `DeleteLogData(logID, ok => { if (ok) 기존 UI 제거 로직; })`
  - 전체 삭제(441행 부근): `AllDeleteLogData()` → `AllDeleteLogData(ok => { if (ok) 기존 UI 초기화 로직; })` (memoryState 리셋은 서버가 원자 처리 — 클라 측 후처리 없음)
- [ ] **Step 2: IntroController** — 136행 `ConnectToDatabase(true)` 호출은 시그니처 유지라 무변경으로 동작하지만, STEP 2 진행 로직이 `SettingData.IsIntroSql`을 **동기적으로 바로 읽는지** 확인 — 코루틴 health 체크는 비동기이므로, 인트로 시퀀스가 결과를 기다리는 방식(폴링/대기)을 기존 코드 흐름에 맞게 조정 (예: IsIntroSql이 세팅될 때까지 N초 한도 대기하는 기존 패턴이 있으면 재사용). 표시 문구 "SQL 서버 상태를 확인하고 있습니다" → "서버 상태를 확인하고 있습니다".
- [ ] **Step 3: 설정 배선 제거** —
  - `InputHandler.cs` 357~414행 부근: `SetMysqlIP/SetdatabaseName/SetsqlUserName/SetsqlPassword/SetsqlPort` 5종 setter와 등록 배선 제거 (UI 오브젝트는 방치 — 리스너만 소멸)
  - `SaveController.cs` 236~241행: PlayerPrefs 로드 5종 제거, **같은 자리에서 1회 정리 `PlayerPrefs.DeleteKey` 5종** (`SetMySqlIP`,`SetdatabaseName`,`SetsqlUserName`,`SetsqlPassword`,`SetsqlPort` — 평문 비밀번호 잔재 제거)
  - `SettingData.cs`: `MySqlIp/DatabaseName/SqlUserName/SqlPassword/SqlPort` 정적 필드 제거. `IsIntroSql`은 유지 (의미: "서버 확인 통과").
  - `SettingController.cs`: `MySqlApplySettings` 내용 비우기(또는 제거 — 버튼 리스너 배선 확인), `ServerLlmSettingApply`의 `ReplaceServerSettingData()` 호출 제거(뒤의 `SendRestartingToServer()`는 유지), `OnClickViewPassword`의 SQL 비밀번호 토글 배선 제거, `_mysqlManager` 필드는 잔존 사용처 확인 후 정리
  - `UISettingEnums.cs`의 InputEnum 값들(DatabaseName=4 등)은 **enum 순번 변경 금지** (다른 항목 인덱스가 밀리면 UI 배열 매핑이 깨짐) — 항목은 남기고 사용처만 제거
- [ ] **Step 4: 전수 Grep** — `MySql|Sql(?!ite)` 계열 심볼 잔존 확인 (`grep -rniE "mysql" Assets/Scripts` → 주석·클래스명 MySQLManager 외 0건)
- [ ] **Step 5: 커밋 (C2+C3 일괄)**

```bash
git add Documents/GitHub/ProjectLucia/Assets/Scripts
git commit -m "feat(client): MySQL 직접 접근 제거 — 파사드 RPC 위임·설정 배선 정리·/health 인트로"
```

---

### Task C4: MySqlConnector 패키지 제거

- [ ] **Step 1:** `Assets/packages.config`에서 MySqlConnector 항목 제거. 부수 의존성 3종(Microsoft.Extensions.DependencyInjection.Abstractions, Microsoft.Extensions.Logging.Abstractions, System.Diagnostics.DiagnosticSource)은 `grep -rn "Microsoft.Extensions\|DiagnosticSource" Assets --include="*.csproj" --include="*.config" --include="*.cs"` + `Assets/Packages/` 내 다른 패키지의 .nuspec 의존성 확인 후 **미사용일 때만** 제거 (불확실하면 유지하고 보고).
- [ ] **Step 2:** `Assets/Packages/MySqlConnector.2.4.0/` 폴더와 그 `.meta` 삭제 (제거 확정된 부수 의존성 폴더도 동일).
- [ ] **Step 3:** 커밋 `chore(client): MySqlConnector 패키지 제거`

---

### Task C5: 사용자 검증 게이트 (에디터)

- [ ] **Step 1:** 사용자에게 요청 — Unity 에디터 열기 → 재임포트/컴파일 → Console 에러 전문 보고 (에러 있으면 수정 후 재확인 반복)
- [ ] **Step 2:** 컴파일 통과 후 플레이 스모크 목록 안내:
  1. 인트로 통과 (서버 /health — 서버 꺼진 상태의 실패 표시도 1회)
  2. 채팅 1회 → 서버 `data/lucia.db`에 로그 (user_time이 클라 입력 시각인지)
  3. 로그 패널 열기 (log_query — 이관된 4,500건 목록)
  4. 피드백 1회 → 로그에 feedbackData 반영 (패널 재열기로 확인)
  5. 로그 1건 삭제 / 전체 삭제 (전체 삭제 후 서버 요약 상태 리셋)
  6. 서버 끈 상태에서 로그 패널 열기 → 10초 후 빈 목록 (타임아웃 콜백)
- [ ] **Step 3:** 스모크 통과 보고 받으면 완료 보고서 작성 (과도기 종료 고지 포함)
