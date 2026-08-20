# Unity 클라이언트 MySQL 제거 — WS 로그 RPC 전환 설계 (2026-08-07)

## 배경

SQLite 전환 1단계(서버, `2026-08-06-sqlite-migration-design.md`)로 서버가 DB를
독점 소유하고 로그를 직접 기록하며 WS op 3종을 제공한다. 2단계인 이 스펙은
Unity 클라이언트(`C:\Users\USERNAME\Documents\GitHub\ProjectLucia`)에서
MySQL 직접 접근을 제거하고 WS RPC로 전환한다.

클라이언트 현황 (전수 조사 완료):

- DB 접근은 파사드 1개(`Assets/Scripts/ProjectLucia/Server/MySQLManager.cs`,
  MonoBehaviour — 씬에 부착)와 호출부 4파일(ServerClient, LogController,
  IntroController, SettingController).
- INSERT(chat/선톡)·UPDATE(피드백)는 WS로 받은 데이터를 되돌려 쓰는 것 —
  서버 직접 기록으로 대체 완료, 클라이언트 쪽은 삭제만 하면 된다.
- `*Async` 8종은 미호출 데드코드. 1초 주기 MySQL 커넥션 폴링(`MySqlSyncLoop`)
  존재. DB 비밀번호가 PlayerPrefs 평문 + SslMode=None.

## 결정 사항

- **MySQLManager 파일·클래스명 유지, 내부 전면 교체** — 씬 참조(GUID) 보존.
  개명은 추후 에디터에서. (신규 클래스+삭제 방식은 missing script 유발로 기각)
- **설정 화면 MySQL 입력칸 5개: 기능 배선만 제거, UI 오브젝트는 방치**
  (씬 정리는 사용자가 추후 에디터에서).
- **인트로 STEP 2("SQL 서버 상태 확인") → 서버 `/health` 확인으로 대체.**

## 설계

### 1. ServerClient.cs — RPC 계층 + 기록 코드 제거

- 신규 RPC 3종 (서버 계약: 1단계 스펙 섹션 4):
  - `RequestLogQuery(int limit, int offset, Action<List<LogData>> onResult)`
  - `RequestLogDelete(int logId, Action<bool> onDone)`
  - `RequestLogDeleteAll(Action<bool> onDone)`
  - 내부: `request_id`=GUID 문자열 생성 → pending 딕셔너리에 콜백 등록 →
    `{"op":"log_query","data":{"request_id":..., "limit":..., "offset":...}}` 형식 송신.
  - `HandleIncoming`에 `log_query_result`/`log_delete_result`/`log_delete_all_result`
    분기 — request_id로 콜백 매칭, 기존 메인스레드 큐(`_main`) 경유 실행.
  - **타임아웃 10초**: 미응답 시 콜백을 빈 목록/false로 호출하고 pending에서 제거
    (UI 무한 대기 방지). 연결 끊김(Close/재연결) 시 pending 전부 실패 처리.
  - 응답 logs 항목은 기존 `LogData` DTO(9필드)와 1:1 — 서버 계약과 동일.
- 제거: `chat_result`/`observe_result`/`notification_result` 수신부의
  `InsertLogData` 호출, `feedback_result` 수신부의 `UpdateFeedbackData` 호출,
  `MySqlSyncLoop` 코루틴·`enableMysqlSync`·관련 상태 텍스트 갱신 (해당 UI
  텍스트는 WS 연결 상태 문구로 대체).
- 추가: chat 송신 payload에 `user_time`("YYYY-MM-DD HH:MM:SS") — 기존
  `userDateTime` 추적값 재활용. 서버 `insert_log`가 이미 읽는 필드.

### 2. MySQLManager.cs — 파사드 내부 교체

- `using MySqlConnector`·연결 문자열·DB 코드 전부 삭제. 헤더 주석에
  "클래스명은 씬 참조 보존용 잔재 — 실체는 서버 로그 RPC 프록시" 명시.
- 파사드 메서드 → ServerClient RPC 위임 (콜백 시그니처로 전환):
  - `InQuiryLogData(limit, offset, Action<List<LogData>>)` → RequestLogQuery
  - `DeleteLogData(id, Action<bool>)` → RequestLogDelete
  - `AllDeleteLogData(Action<bool>)` → RequestLogDeleteAll
  - `UpdateFeedbackData` → **삭제** (서버가 feedback_result 시점에 UPDATE —
    호출부는 UI 갱신만 수행)
  - `ConnectToDatabase` → 서버 `/health` GET (UnityWebRequest/HttpClient,
    기존 healthUrl 재사용). 결과는 기존 `SettingData.IsIntroSql`에 저장
    (후속 UI 로직 무변경).
- 삭제: `*Async` 8종 데드코드, `InQuiryServerSettingData`,
  `ReplaceServerSettingData`(no-op), `OnRestartSQLServerAsync`.

### 3. 호출부

- **LogController**: 패널 열기 → `InQuiryLogData` 콜백에서 기존
  `CreatePrefabsRoutine` 실행. 피드백 성공 콜백의 직접 UPDATE 제거(이중
  UPDATE 소멸), `FeedbackPrefabs` UI 갱신은 유지. 삭제/전체삭제 → RPC 콜백
  성공 시 기존 UI 갱신 로직.
- **IntroController**: STEP 2 로직을 `/health` 기반 `ConnectToDatabase`로 —
  표시 문구는 "서버 상태를 확인하고 있습니다"로 갱신.
- **SettingController / InputHandler / SaveController / SettingData**:
  MySQL 5필드(setter, PlayerPrefs 키 5종 저장/로드, 정적 필드, 적용 버튼
  배선, 비밀번호 표시 토글 배선) 제거. **PlayerPrefs에 남은 평문 비밀번호는
  최초 실행 시 `PlayerPrefs.DeleteKey` 5종으로 1회 정리.**

### 4. 패키지 제거

- `Assets/Packages/MySqlConnector.2.4.0/` 폴더(+.meta)와 `packages.config`의
  MySqlConnector 항목 삭제. 부수 의존성(Microsoft.Extensions.DependencyInjection.
  Abstractions, Microsoft.Extensions.Logging.Abstractions,
  System.Diagnostics.DiagnosticSource)은 다른 사용처를 확인해 미사용일 때만 제거.

## 검증 (자동 테스트 없음 — 에디터 왕복)

1. 코드 수정 커밋 후 사용자가 Unity 에디터에서 컴파일 확인 (에러 보고 → 수정 반복)
2. 플레이 스모크: 인트로 통과(/health) → 채팅(로그가 서버 DB에 기록) →
   로그 패널 열기(log_query) → 피드백 → 로그 1건 삭제 → 전체 삭제(서버
   memoryState 리셋 포함) → 재연결 시나리오(타임아웃 콜백)
3. MySqlConnector DLL 제거 후 에디터 재임포트 정상 확인

## 완료 기준

- 클라이언트 소스에서 `MySqlConnector` 참조 0건, DLL 제거.
- 플레이 스모크 전 항목 통과 (서버는 1단계 완성본).
- 1초 폴링 소멸, 피드백 이중 UPDATE 소멸, PlayerPrefs 평문 비밀번호 정리.

## 과도기 종료

이 단계 완료로 1단계에서 고지한 과도기 제약(구 클라이언트 로그 패널 불능)이
해소된다.
