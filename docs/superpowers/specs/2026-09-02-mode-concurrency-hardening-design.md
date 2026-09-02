# 대화 모드 동시 실행 충돌 점검·대응 설계 (2026-09-02)

## 1. 배경과 목표

채팅 문장 단위 스트리밍(2026-08-31), 자비스 스트리밍 게이트(2026-08-31), LLM 자율 웹 검색
(2026-09-02), 화자 검증(2026-09-02)까지 대화 경로가 여럿 쌓였다. 각 모드는 단독으로는
검증됐지만 **동시에 들어올 때**의 규율은 흩어진 bool 플래그와 "연결당 턴 1개"라는 서버
불변식에만 의존한다. 이번 작업은 서버·클라이언트 양쪽 코드를 조사해 실제로 깨지는
지점을 확정하고, **핀포인트 수정 묶음(A안)**으로 닫는다.

원칙은 하나다 — **사용자 입력이 항상 최우선이며, 그 외 모든 발화(선톡·알림·시스템 안내·
자비스 상태 표시)는 사용자 턴을 끊거나 덮어쓰지 못한다.** 사용자 턴끼리는 "나중 것이
앞 것을 완전히 선점"하고, 선점된 턴은 종결 프레임 정확히 1건으로 끝난다.

### 1-1. 조사 결과 — 충돌이 없는 것 (확인)

| 항목 | 근거 |
|---|---|
| 유휴 모션·터치 반응 | 모션·표정만 바꾸고 말풍선·TTS를 쓰지 않는다 (`ActionManager.IdleCharacterAction`, `EmotialController.PlayTouch`) |
| 컨셉 자동 생성 | 관리 프로세스에서 서버 정지 상태에서만 돈다 (`concept_gen.py` ConceptGenBusy) |
| 서버의 자발적 발화 채널 | `observe_result`·`notification_result` 둘뿐. 클라가 진입·업로드 후·응답 시 3중 게이트로 막는다 |
| 자비스 confirm 대기 vs 클라 30초 세그먼트 타임아웃 | 서버가 10초마다 `status:tool_running`을 재송신해 `_streamWaitEpoch`를 미룬다 (`chat.py _TOOL_RUNNING_HEARTBEAT_SEC`) — 정상 |
| 서버 WS 수신 | 리더 태스크 + 직렬 디스패처 분리 — 핸들러 처리 중 데드락 없음 |
| 관찰이 채팅 턴 **도중** 로그를 끼워 넣는 순서 역전 | 단일 연결에서는 디스패처가 직렬이라 관찰 핸들러는 채팅 핸들러가 `record_log`까지 끝낸 뒤에만 돈다 — 다중 연결에서만 발생(§8 범위 제외) |

### 1-2. 조사 결과 — 실제로 깨지는 것 (코드로 확인)

**서버**

| # | 시나리오 | 증상 | 근거 |
|---|---|---|---|
| S1 | 컨텍스트 준비 중(DB + RAG 최대 6초)에 새 메시지·중단 | `stream_sessions.begin`이 준비 **뒤**에 있어 취소·선점이 no-op → **옛 답변과 새 답변이 둘 다 끝까지 발화** | `chat.py` `_run_jarvis_chat_streaming`(prepare → begin), `_handle_chat_streaming`(fetch_context → begin), `ws_loop.py` chat 분기 |
| S1' | 관찰 처리 중 큐에 쌓인 chat A 뒤에 chat B 도착 | A는 아직 begin 전이라 선점되지 않고 완주 → A·B 둘 다 발화 | 디스패처 직렬 큐, 선점은 "진행 중 턴"만 대상 |
| S2 | 관찰·알림 턴 진행 중 사용자가 채팅 | 관찰 LLM(최대 30초, `model_lock` 보유) + TTS가 끝난 뒤에야 채팅 시작. 결과는 클라가 버리므로 순수 낭비 | `observe.py` 30초 `wait_for`, `ws_loop.py` chat 분기는 관찰을 선점하지 않음 |
| S3 | 같은 `client_id`로 재접속(순단·재시작) | `connect`가 덮어쓰고 옛 연결의 `disconnect(client_id)`가 **새 연결 등록과 관찰 메모를 삭제** → 하트비트 중단·좀비 연결 | `connection.py` `connect`/`disconnect` |
| S4 | 턴 종료 직후 연속 전송 | 롤링 요약 스레드가 `model_lock`을 잡아 다음 턴 첫 소리 지연. 취소 불가 | `chat.py _start_summary_worker`, `llm_handler.run_summary_request` |
| S5 | 웹 검색 실행 중 새 chat | `_dispatch_tool_batch`는 호출 **시작 전**에만 cancel을 보고 `_run_server_tool`은 cancel을 모른다 → 최대 `tool_timeout`(30초) 대기, 디스패처 정지 | `chat.py _run_server_tool` |

**클라이언트**

| # | 시나리오 | 증상 | 근거 |
|---|---|---|---|
| C1 | 재생 중 시스템 안내(마이크 오류·설정창·로그창 문구) | `ErrorTalking/SuccessTalking/AnnounceTalking`이 게이트 없이 말풍선을 **덮어쓰고 3~5초 뒤 `ResponseTextEnd`로 닫음**. 오디오는 계속 나오는데 자막 소실, `isTalk=true`면 마이크까지 해제. 역방향: 오류 문구가 남은 채 첫 세그먼트가 그 뒤에 이어 붙음(`BeginStreamTurn`이 `_hasActiveAnswer=false`면 말풍선을 지우지 않음) | `ActionManager.cs` 코루틴 3종, `Streaming.cs BeginStreamTurn` |
| C2 | 자비스 턴의 "…작업 중"·confirm 질문 | 세그먼트는 **누적**(`ResponseTextAppend`)인데 이들은 **덮어쓰기**(`ResponseTextProcess`) → 자막 앞부분 소실, "…작업 중"이 다음 문장에 눌어붙음 | `Jarvis.cs OnToolRunning`, `JarvisHost.cs ConfirmAsync` |
| C3 | confirm 대기 중 마이크 부활 | `ResumeMicForConfirm`이 즉시 `Resume` — 도구 호출 전 한마디 오디오가 아직 재생 중이면 **자기 목소리를 인식** → "응/아니"가 아니면 일반 채팅으로 전송 → **자기 도구 턴을 자기가 취소** | `JarvisHost.cs`, `VoicePipeline._suppressed`(bool) |
| C4 | 생성 중(첫 세그먼트 전) 재전송 | `SendMessageToServer`가 `_hasActiveAnswer \|\| _isObservingBusy`만 검사 → `ForceStopResponse` 미호출 → `chat_cancel` 미송신. `ResetStreamingState`도 `_streamTurnId != null`일 때만 cancel을 보낸다 | `ServerClient.cs`, `Streaming.cs ResetStreamingState` |
| C5 | 캡처 첨부 업로드 중 중단·설정창 열기 | `UploadImagesAndSendChat` 코루틴은 누구도 멈추지 않음 → 그대로 chat 송신 → 답변은 대기 자격 0으로 stale 폐기. 서버 GPU 낭비. 갤러리 `ClearAll`이 업로드 **뒤**라 연타 시 같은 이미지 중복 첨부 | `ServerClient.cs` |
| C6 | 연타 중 첫 요청이 무방출 오류로 종료 | `error` op가 **어느 chat인지 모르는 채** `_pendingChats`를 깎아 둘째 답변 seq0가 드랍될 수 있음 | `Protocol.cs error 분기` |
| C7 | 재생 중 설정창 열기/닫기 | 닫을 때 `ResponseTextEnd(true)`가 마이크를 되살림 → C3과 같은 에코 경로 | `SettingController.cs` 3곳 |
| C8 | `chat_cancel` 직후 `chat` 연속 송신 | `SendJson`이 `SendAsync`를 await 없이 연달아 호출 — `ClientWebSocket` 구현에 따라 "outstanding SendAsync" 예외 → `Close(hard)`. 실측에서는 미발생, 하드닝 대상 | `Transport.cs SendJson` |

동시성 테스트 현황: 서버 취소 계약(tool_waiter·stream_session·ws_loop_cancel)은 촘촘하지만
**begin 이전 취소·관찰 선점·재접속 레이스는 0건**. 클라 채팅 대기 회계는 0건(스트리밍 스펙
§10이 인정한 POCO 추출 미착수).

## 2. 확정 결정 사항

| 쟁점 | 결정 |
|---|---|
| 접근 | **A안 — 핀포인트 수정 묶음.** 클라 발화 중재자 전면 도입(B안)·서버 중심 턴 큐(C안)는 기각 |
| 사용자 턴 식별 | 클라가 `chat`마다 `req_id`(GUID)를 실어 보내고 서버가 **모든 종결·세그먼트·오류 프레임에 에코**한다. 클라 대기 회계는 카운터(`_pendingChats`)에서 **req_id 집합**으로 바뀐다 (C4·C6·stale 승격 레이스를 한 번에 닫음) |
| 취소 창 | 서버는 `handle_chat` 진입 즉시 `stream_sessions.begin` — 준비 단계(RAG·DB)도 취소 대상. 큐에 대기 중인 chat도 **세대 번호**로 선점된다 |
| 관찰·알림 선점 | `chat` 도착 시 서버가 진행 중 관찰·알림 턴을 취소한다(LLM 스트림 중단 + TTS 생략). 취소된 관찰은 `should_speak:false, reason:"superseded"`로 종결해 클라 락을 푼다 |
| 요약 워커 | 턴 종료 후 **2초 유예** 뒤 시작하고, 어떤 연결에서든 chat이 도착하면 **양보(중단)**한다. 요약은 다음 턴 종료에 자연 재시도된다 |
| 시스템 안내 | 발화 중·응답 대기 중이면 **말풍선·표정을 건드리지 않고 로그만** 남긴다(지연 큐 없음 — 3~5초 뒤 뜨는 오류 안내는 맥락을 잃는다). 안내가 끝날 때는 **자기 텍스트가 남아 있을 때만** 말풍선을 닫는다 |
| 자비스 상태 표시 | "…작업 중"·confirm 질문은 **일시 상태 텍스트**로 표시 — 다음 세그먼트 도착 시 교체(누적 아님). `say`는 발화 내용이므로 그대로 두고 뒤에 세그먼트가 이어진다 |
| confirm 마이크 | 확인 패널이 떠 있어도 **오디오 재생이 끝난 뒤에만** 마이크를 되살린다 |
| 마이크 억제 ref-count | 도입하지 않는다 — 기존 "Suppress 여러 번·Resume 한 번" 관용에 맞춰 특정 구멍(C3·C7)만 막는다 |
| `ForceStopResponse`의 회계 | 진행 중 chat의 req_id를 **지우지 않는다** — 서버가 종결 프레임을 반드시 보내므로 그때 지운다. 연결 끊김·종료·설정 변경 재접속만 전체 초기화(hard reset) |
| 클라 테스트 | 대기 회계·stale/승격 판정을 `OpenMascotAI.Server.Protocol` asmdef의 POCO(`ChatTurnLedger`)로 추출해 EditMode 테스트를 붙인다. MonoBehaviour 배선은 PlayMode 체크리스트 |

## 3. 프로토콜 변경

```json
// 클라→서버 (기존 chat data에 필드 추가)
{"op":"chat","data":{"text":"…","req_id":"<guid>", …}}

// 서버→클라 — 아래 프레임에 req_id 에코 (없던 필드 추가, 기존 필드 불변)
{"op":"chat_segment","turn_id":"…","seq":0,"req_id":"<guid>", …}
{"op":"chat_end","turn_id":"…","segments":N,"error":"","req_id":"<guid>", …}
{"op":"chat_end","turn_id":"","segments":0,"error":"superseded","req_id":"<guid>"}   // 무방출 종결
{"op":"error","code":500,"message":"…","req_id":"<guid>"}                              // 무방출 오류

// 서버→클라 — 관찰·알림이 chat 도착으로 취소됐을 때 (should_speak:false 프레임의 reason 값)
{"op":"observe_result","should_speak":false,"reason":"superseded", …}
{"op":"notification_result","should_speak":false,"reason":"superseded", …}
```

- `req_id`가 비어 있으면(구 클라·구 서버) 양쪽 모두 **기존 카운터 규칙으로 폴백**한다.
  서버는 req_id를 검증하지 않고 에코만 한다.
- `chat_cancel`은 변경 없음(turn_id 미검증 그대로). 클라는 이제 **첫 세그먼트 전에도**
  보낼 수 있다(`turn_id:""`).

## 4. 서버 설계

### 4-1. `ws_loop.py` — 세대 번호·관찰 취소

- `ConnInfo`를 namedtuple에서 **가변 클래스**로 바꾼다(위치 인자 `(client_id, waiter_key)`
  호환 유지). 필드 추가: `chat_gen: int = 0`.
- 리더의 `chat` 분기(기존 스트림 취소·도구 선점 유지)에 추가:
  1. `conn.chat_gen += 1`; 큐에는 `(op, data, conn.chat_gen)`을 넣는다.
  2. `bg_sessions.cancel(conn.waiter_key)` — 진행 중 관찰·알림 턴 취소(§4-3).
  3. `summary_worker.yield_to_chat()` — 요약 양보(§4-4).
- 디스패처: op가 `chat`이고 `gen != conn.chat_gen`이면 핸들러를 부르지 않고
  `chat_end{turn_id:"", segments:0, error:"superseded", req_id}`를 보낸다(S1').
  그 외 op는 세대를 보지 않는다.
- `run_connection` 정리(리더 사망·finally)에 `bg_sessions.cancel` 추가.

### 4-2. `chat.py` — begin 선행·req_id 에코·서버 도구 취소

- `handle_chat`: 인자 검증 직후(`STREAM_CHAT=True`일 때) `turn_id, cancel_ev =
  stream_sessions.begin(conn_key)`를 호출하고 두 스트리밍 함수에 `turn=(turn_id, cancel_ev)`로
  넘긴다. 두 함수는 `turn=None`이면 기존처럼 스스로 begin한다(기존 테스트 호환).
  `handle_chat`은 `finally`에서 `stream_sessions.end(conn_key, turn_id)`를 보장한다.
- 준비 단계(`_prepare_tool_context` / `fetch_context`) 직후 **`cancel_ev.is_set()`이면**
  LLM을 태우지 않고 무방출 종결(`chat_end{segments:0, error:"superseded"}`)로 끝낸다.
  임시 이미지 정리는 기존 경로 그대로.
- `req_id = str(data.get("req_id") or "")`를 `_SegmentEmitter`(세그먼트 프레임)와 모든
  `chat_end`·`ws_error` 호출에 실어 보낸다. `ws_error(ws, message, code=500, req_id="")`
  시그니처 확장(빈 값이면 필드 생략 — 구 클라 무영향).
- `_run_server_tool(..., cancel_ev)`: `to_thread` 태스크를 0.25초 간격 `asyncio.wait`로
  기다리며 매 회 `cancel_ev`를 본다. 세트되면 `{"ok":False,"error":"cancelled"}`를 즉시
  돌려준다(워커 스레드의 HTTP는 자체 타임아웃으로 소멸). `_dispatch_tool_batch`가 `cancel_ev`를
  넘긴다(레거시 경로는 None → 기존 동작).
- `_start_summary_worker` → §4-4의 `summary_worker.schedule()`로 대체.

### 4-3. 관찰·알림 취소 (`stream_session.py`, `observe.py`, `notification.py`, `llm_handler.py`)

- `stream_session.py`에 두 번째 레지스트리 인스턴스 `bg_sessions = _StreamSessions()`를 둔다
  (연결당 관찰/알림 턴 최대 1개 — 클라 `_isObservingBusy`가 이미 보장하는 불변식).
- `handle_observe`/`handle_notification`에 `conn_key` 인자를 추가(ws_loop 람다에서 전달)하고
  진입 시 `bg_sessions.begin(conn_key)`, finally에 `end`.
- `llm_handler._execute_llm_request(..., cancel=None)`: `cancel`이 주어지면 `stream:true`로
  요청해 `_stream_llm_sse_deltas`로 델타를 소비·조립한다(content 이어붙임, `tool_calls`는
  기존 `_ToolCallAssembler`). 조각 경계에서 `cancel.is_set()`이면 응답 스트림을 닫고
  `LLMCancelled`(신설 예외)를 던진다 — llama-server는 연결 종료를 감지해 슬롯을 회수한다.
  반환값 형식은 비스트리밍과 동일(`raw_message` 포함). `generate_llm_response(..., cancel=None)`이
  OBSERVE·NOTIFICATION 분기에서 이를 전달한다. `cancel=None`이면 기존 비스트리밍 그대로.
- 관찰·알림 핸들러: LLM 호출에 `cancel=cancel_ev`를 넘기고, `LLMCancelled`이거나 LLM 직후
  `cancel_ev.is_set()`이면 TTS·`recent_utterances` 갱신·`record_log`를 건너뛰고
  `should_speak:false, reason:"superseded"` 프레임만 보낸다. 관찰의 `last_hash`·`memo`는
  갱신하지 않는다(그 프레임은 처리된 것으로 치지 않는다).

### 4-4. 요약 워커 양보 (`chat.py` → 신설 `Core/server/summary_worker.py`)

```python
schedule()        # 턴 종료 시 호출 — 2초(SUMMARY_GRACE_SEC) 뒤 시작하는 데몬 스레드
yield_to_chat()   # 리더의 chat 분기에서 호출 — 유예 중이면 시작 취소, 진행 중이면 cancel 세트
```

- 스레드는 유예 후 `_yield.is_set()`이면 그대로 종료(다음 턴 종료에 재예약된다).
- `memory.run_pending_summary(db, tokenizer, llm_call)`의 `llm_call`을
  `functools.partial(llm_handler.run_summary_request, cancel=_yield)`로 넘긴다.
  `run_summary_request(..., cancel=None)`은 §4-3의 스트리밍 취소를 재사용하고,
  `LLMCancelled`은 `run_pending_summary`의 기존 예외 처리(요약 실패 → 상태 불변·재시도)로 흡수된다.
- `_summary_lock`(중복 방지)은 그대로.

### 4-5. 재접속 레이스 (`connection.py`)

- `connect(websocket, client_id)`: 같은 `client_id`의 기존 소켓이 있으면 **먼저 close**(예외 무시)
  한 뒤 등록한다. `client_states`는 유지(같은 클라의 재접속이므로 관찰 메모를 잇는다).
- `disconnect(client_id, websocket=None)`: `websocket`이 주어지면 `active[client_id] is websocket`
  일 때만 제거·`client_states.pop`을 수행한다. `run_connection`의 finally는 자기 소켓을 넘긴다.
  `heartbeat_tick`의 호출(소켓 미지정)은 기존대로 현재 등록분을 제거한다.

## 5. 클라이언트 설계

### 5-1. `ChatTurnLedger` (신설, `Server/Protocol/` — 순수 C#, `OpenMascotAI.Server.Protocol` asmdef)

```csharp
public sealed class ChatTurnLedger
{
    public const float PendingTtlSec = 300f;   // 도구 활동 신호(tool_request·tool_running)마다 Touch(now)로 갱신 — 침묵 상한
    public string CurrentTurnId { get; }             // 재생 중 턴 (null = 없음)
    public int PendingCount { get; }
    public bool IsWaiting => PendingCount > 0;

    public string Register(float now);               // 새 req_id 발급·등록 → 반환
    public void Resolve(string reqId);               // 종결·오류 프레임 — 해당 req만 제거 (빈 값이면 레거시: 가장 오래된 1건)
    public SegmentVerdict Judge(string turnId, int seq, string reqId, float now);
    //   Accept   : turnId == CurrentTurnId
    //   Promote  : seq==0 && reqId가 pending에 있음(레거시: reqId 비어 있고 PendingCount>0) → CurrentTurnId=turnId, 해당 req 제거
    //   Stale    : 그 외
    public void EndTurn(string turnId);              // 재생 종료 — 자기 턴일 때만 CurrentTurnId=null
    public void CancelCurrentTurn();                 // 사용자 중단 — CurrentTurnId=null, pending은 유지
    public void HardReset();                         // 끊김·종료 — 전부 초기화
    public void Expire(float now);                   // TTL 지난 pending 제거 (Register/Judge 진입 시 + ServerClient.Update 매 프레임)
    public void Touch(float now);                    // 서버 활동 신호 — 모든 pending의 만료 시각 갱신
}
```

- `ServerClient.Streaming.cs`의 `_pendingChats`·`_streamTurnId`·`ConsumePendingChat`을
  이 클래스로 대체한다. `_isWaitingForChatResult`는 필드에서 **계산 속성**
  `_ledger.IsWaiting || _uploadChatCo != null`로 바뀐다(9개 참조 지점은 읽기 전용이라 그대로).
- `SendChatPacket`이 `Register`로 req_id를 받아 `chat.data.req_id`에 싣는다(업로드가 끝나
  실제로 송신하는 시점 — 업로드 중 취소되면 pending이 생기지 않는다).
- `OnChatSegment` → `Judge`; `OnChatEnd`/`error` → 자기 턴이면 기존 처리, 아니면 `Resolve(req_id)`.
  `StreamPlaybackLoop` 종료 → `EndTurn`. `ForceStopResponse` → `CancelCurrentTurn`(pending 유지).
  `Transport`의 끊김·재접속·`OnDestroy` → `HardReset`.
- `ChatSegment`·`ChatEnd`·`ErrorMsg`(신설 `[Serializable]`) 클래스에 `req_id` 필드 추가.

### 5-2. 전송 게이트·취소 (`ServerClient.cs`, `Streaming.cs`, `Transport.cs`)

- `SendMessageToServer`: 인터럽트 조건을 `_hasActiveAnswer || _isObservingBusy || _isWaitingForChatResult`로
  확장(C4). `ForceStopResponse`는 `_pendingChats = 0` 대신 `_ledger.CancelCurrentTurn()`만 한다.
- `ResetStreamingState(sendCancel:true)`: `CurrentTurnId != null || _ledger.IsWaiting`이면
  `chat_cancel{turn_id: CurrentTurnId ?? ""}`를 보낸다(첫 세그먼트 전 취소 — S1과 짝).
- 캡처 업로드(C5): `GetAllTextures()` 스냅샷 직후 `ClearAll()`(갤러리 UI 즉시 비움 → 연타 중복 첨부
  차단). 코루틴 핸들 `_uploadChatCo`를 보관하고 `ForceStopResponse`·`HardReset`에서 `StopCoroutine`.
  업로드 완료·취소 양쪽에서 스냅샷 텍스처를 `Destroy`한다(`ClearAll`은 GameObject만 지우므로
  텍스처 수명은 여기서 끝낸다).
- `SendJson`(C8): 송신을 `Queue<byte[]>` + 단일 펌프 태스크로 직렬화한다(순서 보장 — cancel이
  chat보다 먼저 나간다). 펌프 실패 시에만 `Close(hard)`.

### 5-3. 시스템 안내 게이트 (`ActionManager.cs`, `PanelManager.cs`, `Streaming.cs`)

- `ErrorCharacterAction`/`SuccessCharacterAction`/`AnnounceCharacterAction`: 진입 시
  `_serverClient.IsSpeakingOrWaiting`(신설 공개 속성 = `_hasActiveAnswer || _isWaitingForChatResult`)
  이면 `DebugLog`만 남기고 반환한다. 표정도 바꾸지 않는다(턴의 감정 표정과 충돌).
  단, `IsOpen == false`(미연결)로 인한 오류 안내는 대기 상태가 아니므로 그대로 뜬다.
- `PanelManager`에 **텍스트 소유 토큰**을 둔다: `ResponseTextProcess`/`ResponseTextAppend`/
  `ShowTransientStatus`가 내부 `_textGen`을 증가시키고 반환한다. `ResponseTextEnd(bool isTalk,
  int? expectGen = null)` — `expectGen`이 주어지고 현재 `_textGen`과 다르면 **아무것도 하지 않는다**
  (다른 주체가 이미 말풍선을 인수함). 안내 코루틴 3종은 자기 토큰으로 닫는다.
- `BeginStreamTurn`: `_hasActiveAnswer`와 무관하게 `ResponseTextClear()`(신설 — 텍스트만 비우고
  패널·마이크는 건드리지 않음)로 잔여 안내 문구를 지운 뒤 시작한다(역방향 C1).

### 5-4. 자비스 상태 표시 (`PanelManager.cs`, `Jarvis.cs`, `JarvisHost.cs`)

- `PanelManager.ShowTransientStatus(string text)`: 말풍선에 텍스트를 표시하고 `_transient=true`.
  `ResponseTextAppend`는 `_transient`면 **기존 텍스트를 버리고** 새 문장으로 시작한다(`_transient=false`).
  `ResponseTextProcess`도 `_transient=false`로 되돌린다.
- `OnToolRunning`: `ShowTransientStatus("…작업 중")`. 단, 이미 세그먼트 자막이 표시된 상태
  (`_ledger.CurrentTurnId != null`)면 자막을 유지하고 **표시하지 않는다**(스펙 게이트 §5 "말풍선 유지").
- `JarvisHost.ConfirmAsync`의 질문 표시 → `ShowTransientStatus(req.Message)`.
- `OnToolRequest`의 `say` 표시는 `ResponseTextProcess` 그대로(발화 내용, 뒤에 세그먼트가 이어 붙는다).

### 5-5. confirm 마이크·설정창 (`JarvisHost.cs`, `SettingController.cs`)

- `ResumeMicForConfirm` → 즉시 Resume 대신 `_confirmMicPending=true`. `Update`에서
  `_confirmMicPending && HasPendingConfirm && !GameManager.AudioSource.isPlaying`이면 1회 `ResumeListening`
  후 플래그 해제. 패널이 닫히면(`SuppressMicAfterConfirm`·`CancelPending`) 플래그도 해제.
- `SettingController` 3곳(`ResponseTextEnd(true)`): `_serverClient.HasActiveAnswer`면 말풍선을 건드리지
  않고, 아니면 `ResponseTextEnd(false)`(마이크는 `ResumeVoiceIfNoWindowLeft`가 소유).

## 6. 오류·에지 처리

| 상황 | 동작 |
|---|---|
| 서버가 종결 프레임을 못 보낸 chat(핸들러 예외 등) | 클라 pending은 300초 TTL로 만료(도구 활동 신호마다 갱신) → 관찰 게이트가 영구히 막히지 않는다 |
| `req_id` 없는 구 서버/구 클라 조합 | 양쪽 레거시 카운터 규칙 폴백(§3) |
| 취소된 턴의 seg0가 취소 직전에 이미 송신됨 | req_id가 pending에 있으면 Promote되고 곧 `chat_end{cancelled}`로 정리된다(한 문장 재생 후 종료). 새 chat의 seg0는 자기 req_id로 별도 Promote — 소켓 순서상 뒤에 오므로 충돌 없음 |
| 관찰 LLM이 취소 감지 전 완료 | LLM 직후 `cancel_ev` 재확인 → TTS 생략·superseded 프레임 |
| 요약 유예 중 chat 도착 | 시작 취소, 다음 턴 종료에 재예약 |
| 서버 도구 취소 후 워커 스레드 잔존 | 결과 폐기, HTTP 자체 타임아웃으로 소멸(스레드풀 워커 1개 일시 점유) |
| 안내 게이트로 오류 안내가 표시되지 않음 | `DebugLog`에 남긴다 — 로그창에서 확인 가능 |
| `ShowTransientStatus` 뒤 세그먼트가 오지 않고 턴이 끝남 | 기존 `ResponseTextEnd(true)`가 텍스트·플래그를 함께 정리 |

## 6-1. 구현 메모 (2026-09-02, 브랜치 feature/mode-concurrency)

- 스펙 §5-3의 `ResponseTextEnd(bool, int? expectGen)`는 시그니처 변경 없이 `PanelManager.TextGen` 비교로 구현했다(안내 코루틴이 자기 토큰이 바뀌었으면 닫기·표정 복원을 건너뛴다).
- `LLMCancelled`은 `Exception` 파생 — `memory.run_pending_summary`의 기존 예외 처리(요약 실패 → 상태 불변·재시도)에 흡수된다.
- 큐 대기 chat 세대 번호(S1')는 `ConnInfo.chat_gen`(리더 증가) ↔ 큐 항목 `(op, data, gen)`(디스패처 비교)로 구현. 리뷰에서 발견된 확장: **큐에 대기 중이던 관찰·알림도** 뒤에 chat이 오면 시작 전에 `should_speak:false, reason:"superseded"`로 걸러낸다(begin 전이라 `bg_sessions.cancel`이 닿지 않는 구간).
- 취소 가능 LLM 호출(§4-3)의 첫 토큰 대기 구간: Windows에서 `resp.close()`·`sock.shutdown()`은 진행 중 `recv`를 깨우지 못한다(실측 — 서버가 다음 청크를 쓸 때까지 그대로 막힘). 워처 스레드가 소켓 fd를 `detach()`해 닫는 방식으로 0.5초 안에 깨운다(`_abort_response_socket`, 실소켓 통합 테스트 포함). cancel은 `is_set()`만 있는 덕타입 허용.
- 요약 워커: 발화한 옛 타이머가 그 사이 새로 예약된 타이머를 지우지 않도록 `threading.current_thread()` 동일성 가드.
- 컨텍스트 조회(`fetch_chat_context`) 실패도 `error{req_id}` 종결 프레임으로 끝낸다(클라 대기 회계가 TTL까지 막히지 않게).
- 검증: 서버 pytest 1504 passed(신규 약 40건), 클라 배치 컴파일 `error CS` 0, EditMode 1532건 중 1531 passed(실패 1건 = 기존 서드파티 `OrtUnityEnvTest.GetOrtLibPathExists`), `ChatTurnLedgerTests` 12·`WsOpParserTests` 8 통과.

## 7. 테스트·검증

**서버 (pytest, `tests/server/`)**

- `test_ws_loop_cancel.py`: (신규) chat 도착 시 `bg_sessions.cancel`·`summary_worker.yield_to_chat` 호출;
  큐에 대기 중 chat이 세대 불일치로 `superseded` 종결 프레임(req_id 포함)만 받고 핸들러 미호출.
- `test_ws_chat_stream.py`/`test_ws_chat_jarvis_stream.py`: (신규) `handle_chat` 진입 즉시 begin —
  준비 단계(`fetch_chat_context` mock) 중 `stream_sessions.cancel` → LLM mock 미호출·superseded 프레임;
  세그먼트·chat_end·error 프레임에 `req_id` 에코; `req_id` 미제공 시 필드 생략/빈 값.
- `test_ws_chat_jarvis_stream.py`: (신규) 서버 도구 실행 중 cancel → 0.5초 내 `cancelled` 결과.
- `test_ws_observe.py`: (신규) 관찰 LLM mock이 cancel을 관측하면 `LLMCancelled` → TTS mock 미호출,
  `should_speak:false, reason:"superseded"`, `last_hash`·`memo` 불변, `record_log` 미호출.
- `test_llm_handler_cancel.py`(신규): `_execute_llm_request(cancel=Event)` — SSE mock으로 조립 결과가
  비스트리밍과 동일, 중간 cancel 시 `LLMCancelled`와 응답 close.
- `test_summary_worker.py`(신규): 유예 중 yield → 미실행; 진행 중 yield → `run_summary_request` cancel 전달.
- `test_connection.py`(신규): 같은 client_id 재접속 — 옛 소켓 close 호출, 옛 `disconnect(cid, old_ws)`가
  새 등록·`client_states`를 지우지 않음; 소켓 미지정 `disconnect`는 기존 동작.
- 기존 전체 스위트 무변경 통과(현 기준 1232 tests).

**클라이언트 (EditMode, `Assets/Tests/EditMode/Server/`)**

- `ChatTurnLedgerTests`: Register/Resolve 회계, Judge 3분기(Accept·Promote·Stale), 연타 중 첫 요청
  오류(`Resolve(reqA)` 뒤 reqB seg0 Promote — C6 회귀), 취소 후 pending 유지·종결로 제거,
  레거시 빈 req_id 폴백, TTL 만료, HardReset.
- 배치 컴파일 + EditMode 기준선 유지.

**PlayMode 체크리스트 (사용자 협조)**

1. 긴 답변 생성 중(첫 소리 전) 새 메시지 → 옛 답변 한 문장도 안 나오고 새 답변만.
2. 관찰 선톡 대기 중 채팅 → 채팅 첫 소리 지연이 평소(~2초)와 같음, 선톡 미발화.
3. 재생 중 마이크 버튼 오류 유발 → 자막 유지·오디오 지속·마이크 해제 없음(로그에만 오류).
4. 자비스 도구 호출: 한마디 → "…작업 중" → 후속 문장이 "…작업 중" 없이 새로 시작.
5. confirm 패널 + 한마디 재생 중 → 재생 끝난 뒤에만 마이크 활성(자기 목소리 인식 없음).
6. 캡처 3장 첨부 전송 직후 설정창 열기 → 서버 로그에 chat 미도착, 갤러리 비움, 재전송 시 중복 없음.
7. 연타 5회 → 마지막 답변만 재생, 종결 후 관찰 정상 재개(pending 잔존 없음).
8. 재접속(서버 재시작) 후 관찰·하트비트 정상.

## 8. 범위 제외

- **다중 클라이언트 동시 접속**(히스토리 세션 분리·스레드풀 고갈·`-np 2` 병렬성) — 단일 연결 전제 유지, 별도 스펙.
- **`STREAM_CHAT=False` 레거시 경로**의 선점 불가·`chat_result` turn_id 부재 — 기본값에서 미사용.
- **마이크 억제 ref-count**·**클라 발화 중재자(B안)** — `ChatTurnLedger`로 회계만 POCO 추출.
- **자비스 클라 도구의 선점 후 부작용 잔존**(power·파일 쓰기) — 게이트 스펙 §2 결정 유지.
- **관찰이 채팅 로그 앞에 삽입되는 순서 문제** — 단일 연결에서 미발생(§1-1).
