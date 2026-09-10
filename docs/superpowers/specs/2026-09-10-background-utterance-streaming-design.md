# 선톡(리얼톡 발화·알림 반응) 문장 단위 스트리밍 (2026-09-10)

> **구현 완료 2026-09-10** (브랜치 feature/bg-utterance-streaming, 서버 tests 2092, 클라 EditMode 1699/1700(실패 1건은 기존 `OrtUnityEnvTest.GetOrtLibPathExists`), 빌드 OK). 남은 것 = §6 수동 실측 7항목 + SPEAK_GRAMMAR 프로브는 **실서버 OK(2026-09-10, b10xxx Gemma 31B: 평문 1.4s·`<pass>` 0.5s·`"<pass>"`도 관용 판정)**.

## 1. 배경과 목표

채팅 문장 단위 스트리밍(스펙 `2026-08-31-chat-streaming-pipeline-design.md`)과 자비스 스트리밍 게이트
(`2026-08-31-jarvis-streaming-gate-design.md`)로 사용자가 말을 건 턴은 전부 문장 단위로 재생된다.
남은 비스트리밍 경로는 캐릭터가 먼저 말을 거는 **선톡** 둘이다.

| 경로 | 서버 핸들러 | 클라 진입 | 현재 |
|---|---|---|---|
| 리얼톡 관찰 발화 | `handlers/observe.py` (`OBSERVE_SPEAK`) | `observe_result` → `OnObserveResult` | 발화 LLM(JSON `{"utterance"}`) → 파싱 → 감정 → TTS 전체 합성 → 1프레임 |
| 알림 반응(윈도우 토스트·카톡 팝업) | `handlers/notification.py` (`NOTIFICATION`) | `notification_result` → `OnObserveResult` | 평문 LLM → 감정 → TTS 전체 합성 → 1프레임 |

채팅 스펙은 이 둘을 "응답이 짧아 이득 미미"로 제외했다(§7). 그러나 실제 지연은 발화 생성과 TTS 전체
합성이 직렬이라 생기며, 두 문장짜리 발화도 첫 문장이 먼저 나오면 첫 소리가 1~2초 앞당겨진다.
윈도우 토스트와 카톡 팝업은 같은 `notification` op로 들어오므로 스펙 하나가 세 경로를 덮는다.

목표: 관찰 발화·알림 반응을 **채팅과 같은 `chat_segment`/`chat_end` 파이프라인으로 재생**한다.
자비스 도구 실행 규칙(도구 호출은 완성본만 실행)은 손대지 않는다.

성공 기준(수동 실측): 리얼톡 활동 전환 시 첫 소리까지 시간이 현재보다 줄고(서버 `speak_ms`와 클라
첫 재생 시각), 선톡 재생 중 채팅을 치면 문장 중간에서 끊기며 방출된 문장만 기억에 남는다.

## 2. 확정 결정 사항 (사용자 결정 2026-09-10)

| 쟁점 | 결정 | 근거 |
|---|---|---|
| 양보 규칙 | **A. 즉시 끊고, 말한 만큼만 기억에 남긴다** | 채팅 취소와 같은 원칙. 소리 낸 말을 기억에서 지우면 다음 발화가 같은 말을 반복한다 |
| 와이어 | **A. 기존 `chat_segment`/`chat_end`에 `source` 필드 추가** | 재생 루프·prefetch·표정·마이크 억제 전부 공유. 새 op는 코드만 는다 |
| 관찰 "참기" 표현 | **A. 평문 + 침묵 토큰 `<pass>`** (홀드백 판정) | 자비스 `<tool_call` 홀드백과 같은 기법. JSON 안 스트리밍은 이스케이프에 취약, 2회 호출은 지연 2배 |
| 중단 버튼 | `chat_cancel`이 배경 턴(`bg_sessions`)도 끊는다 | 사용자 중단 = 재생 중인 것이 무엇이든 멈춤. 현재는 새 chat 도착만 배경 턴을 끊는다 |
| 폴백 | 기존 `STREAM_CHAT` 하나로 통제. False면 배경 턴도 단발 경로 | 자비스 게이트와 같은 원칙, 전용 플래그 없음 |
| 관찰 발화 프롬프트 | 모드와 무관하게 평문+센티널 하나. `SPEAK_JSON_SCHEMA` 삭제 | 프롬프트를 두 벌 유지하지 않는다. 단발 경로는 전문을 받아 센티널 검사만 |
| 범위 밖 | 관찰 LLM(화면 판독 JSON)·lookup 요약 JSON은 스트리밍하지 않음 | 구조화 출력은 파싱 대상이지 재생 대상이 아니다 |

## 3. 서버

### 3-1. 공용 방출부 분리 — `Core/server/handlers/segment_stream.py` (신규)

`chat.py`(1075줄)의 `_SegmentEmitter`와 "프로듀서 스레드 → 큐 → 문장 방출 → `chat_end`" 골격을 옮긴다.
채팅·자비스 경로는 import만 바뀌고 동작 불변이다(기존 `test_ws_chat_stream`·`test_ws_chat_jarvis_stream`
그대로 통과가 리팩터 게이트).

```python
class SegmentEmitter:
    def __init__(self, websocket, turn_id, cancel_ev, req_id="", source="chat"): ...
    async def emit(self, sentence: str) -> bool     # 기존과 동일. 프레임에 "source" 추가
    # 속성: emo(첫 문장 감정), seq, emitted(list)

@dataclass
class StreamOutcome:
    emitted: list[str]      # 실제로 나간 문장
    full_text: str          # 방출 문장 이어붙임(정상 종료도 동일 — 클라가 받은 것과 일치, postprocess 탈락 문장 제외)
    final_emo: str          # 전문 재분석 감정(전문 없으면 첫 문장 감정, 그것도 없으면 "neutral")
    cancelled: bool
    declined: bool          # 센티널로 끝남(프레임 0건)
    timed_out: bool
    error: Exception | None
    first_ms: float | None  # 시작 → 첫 세그먼트 전송(ms). 방출 0건이면 None — 첫 소리 지연 지표
    total_ms: float         # 시작 → 종결까지 전체 소요(ms)

async def stream_plain_turn(websocket, conn_key, sessions, turn, gen, *, source,
                            holdback_sentinel: str | None = None,
                            first_deadline: float, wall_deadline: float,
                            postprocess=None) -> StreamOutcome
```

- `sessions`는 `stream_sessions`(채팅) 또는 `bg_sessions`(배경). `turn=(turn_id, cancel_ev)`는 호출자가
  `begin`한 것을 넘긴다(채팅 경로와 같은 계약). 종료 시 `sessions.end(conn_key, turn_id)`.
- `gen`은 평문 조각 제너레이터. 프로듀서 스레드가 `SentenceSplitter`로 문장을 잘라 큐에 넣고, 소비자가
  `SegmentEmitter.emit`한다. 취소·예외·close 규율은 현재 `_handle_chat_streaming`과 동일.
- `holdback_sentinel`이 있으면 누적 조각이 센티널 길이(`len("<pass>")`=6)에 이를 때까지 방출을 보류한다.
  누적 앞 6자가 센티널이면 `declined=True`로 **프레임을 하나도 보내지 않고** 끝낸다(뒤에 잡음이 붙어도
  앞 6자만 본다). 비교 전에 앞머리 공백·따옴표·백틱(`PASS_LSTRIP_CHARS`)을 벗긴다 — 단발 경로 `is_speak_pass`와
  같은 기준. 마감 판정은 큐 폴링마다(비어 있지 않아도) 수행한다. 아니면 보류분부터 문장 분리기로 흘린다.
  스트림이 6자 전에 끝나면(짧은 한마디) 그대로 방출.
- `postprocess(sentence) -> str`는 문장별 정리 훅(알림의 따옴표·`Lucia:` 제거). 빈 문자열이 되면 방출 생략.
- 소비자 쪽 예외(TTS 저장 등)도 `error`로 흡수해 방출 ≥1이면 `chat_end(error=…)`를 보낸다. `cut`(기록 표식)은
  취소·타임아웃·오류 모두 포함.
- `first_deadline`: 센티널 판정 또는 첫 문장 방출까지의 상한. 초과면 취소하고 `timed_out=True`
  (방출 0건). `wall_deadline`: 스트림 전체 상한. 초과면 취소하고 방출분까지로 `chat_end(error="timeout")`.
- `chat_end` 전송은 **방출 1건 이상일 때만**. 방출 0건(declined·취소·타임아웃·오류·정리 뒤 빈 전문)은
  프레임을 하나도 보내지 않고 호출자가 기존 `observe_result`/`notification_result`(should_speak=False)로
  알린다 — 클라 busy 해제는 그 프레임이 맡는다.
- 감정 정책은 채팅과 동일(§5 계승): 첫 방출 문장으로 톤 고정, 종료 시 `full_text`로 재분석해 `chat_end.emotion`.

### 3-2. 와이어

| 프레임 | 추가 필드 | 배경 턴에서의 값 |
|---|---|---|
| `chat_segment` | `source: "chat" \| "observe" \| "notification"` | `observe`/`notification`, `req_id=""` |
| `chat_end` | `source` | 같음. `error`는 `""`/`"cancelled"`/`"timeout"`/오류문, `req_id=""` |

`observe_result`·`notification_result`는 **should_speak=False 프레임 전용**으로 남는다
(noop·declined·superseded·error). 말할 때는 세그먼트 + `chat_end`만 나가고, 클라는 `chat_end(source≠chat)`로
관찰 busy를 푼다. 구 클라: should_speak=False 프레임은 지금과 같이 처리되고, 세그먼트는 원장에서 stale로
버려져 깨지지 않는다(다만 말은 안 나온다 — 클라도 함께 배포한다). `send_chat_superseded`의 무방출 `chat_end`도
`source: "chat"`을 싣는다.

### 3-3. 세션·취소 — `Core/server/ws_loop.py`

- `chat_cancel` 처리에 `bg_sessions.cancel(conn.waiter_key)` 한 줄 추가. 로그 `[BG] chat_cancel — 진행 중
  선톡 턴 취소`.
- 새 chat 도착·WS 종료가 배경 턴을 끊는 기존 동작은 그대로.
- 배경 턴은 `bg_sessions.begin(conn_key)`으로 열고 `(turn_id, cancel_ev)`를 `stream_plain_turn`에 넘긴다.
  관찰 핸들러는 이미 틱 시작에서 `begin`하므로 그 `cancel_ev`가 관찰 LLM·lookup·발화 스트림을 한 토큰으로
  덮는다.

### 3-4. LLM — `Core/ai/llm_handler.py`

```python
def stream_plain_response(messages, *, id_slot, max_response_tokens, cancel=None,
                          image_paths=None, grammar=None, lora_off=False)
```

`generate_chat_response_stream`을 일반화하지 않고 배경 전용 제너레이터를 추가한다. `_prepare_llm_payload`
+ `stream: True`, think 끔, `model_lock` 소진/close까지 보유, cancel은 조각 경계에서
중단 — 기존 계약과 동일. `grammar`가 있으면 페이로드에 GBNF를 싣는다(§3-5). `json_schema`는 받지 않는다.

| 호출 | 슬롯 | 토큰 상한 | LoRA | 이미지 |
|---|---|---|---|---|
| 관찰 발화 | `SLOT_OBSERVE` | `OBSERVE_SPEAK_MAX_TOKENS`(256) | 유지(페르소나) | 없음 |
| 알림 | `SLOT_MISC` | `NOTIFY_MAX_TOKENS` | 유지 | 있으면 첨부 |

단발 경로(`STREAM_CHAT=False`)의 `generate_llm_response(OBSERVE_SPEAK)`는 `json_schema` 대신 같은
`grammar`를 쓰고 전문을 돌려준다. `SPEAK_JSON_SCHEMA`·`_parse_json_object` 의존은 관찰 발화에서 제거.

### 3-5. 관찰 발화 프롬프트 — `Core/ai/llm_prompts.py`

`_build_observe_speak_messages` 지침 1·4만 바뀐다. 참기 조건 (가)(나)(다)는 그대로.

- 1: "…건넬 한마디를 한국어 한 문장으로 **평문으로** 씁니다. 따옴표·JSON·이름 접두 없이 말 자체만
  출력합니다. [현재 시간]이 어울릴 때만 자연스럽게 반영합니다."
- 4: "**참으려면 다른 말 없이 정확히 `<pass>`만 출력합니다.** 다음 중 하나라도 해당하면 `<pass>`를 냅니다 —
  (가)… (나)… (다)… [마지막 발화]가 \"없음\"이면 … 이 조건에 걸리지 않습니다."

문법(GBNF) `SPEAK_GRAMMAR`: `root ::= "<pass>" | [^<\n] [^\n]*` — 출력이 `<`로 시작하면 센티널뿐이고, 평문은
한 줄이다. llama-server가 `grammar` 필드를 받는지 구현 시 프로브로 확인하고, 안 되면 문법 없이 홀드백만으로
간다(홀드백은 문법과 무관하게 항상 동작한다). 런타임 폴백: `grammar`를 실은 요청이 HTTP 400으로 거부되면
(단발 `_execute_llm_request`·스트리밍 `stream_plain_response` 모두) 문법을 뺀 페이로드로 1회 재시도하고 모듈
플래그 `_grammar_unsupported`를 세운다 — 이후 요청은 `grammar`를 싣지 않고 `<pass>` 홀드백만으로 간다(재기동·
테스트용 `reset_grammar_support()`). 문법은 앞머리 `<`만 막으므로 뒤쪽에 붙은 센티널("음… <pass>")은 관찰
핸들러의 `postprocess=_scrub_pass`가 걸러낸다 — 문장이 센티널로 끝나면 그 문장을 버리고(빈 문자열 → 미방출,
전부 그러면 declined), 중간에 낀 센티널은 지우고 나머지를 말한다.

### 3-6. 관찰 핸들러 — `Core/server/handlers/observe.py`

발화 호출 이후("[발화 호출]" 블록부터 "[뒤처리]"까지)를 스트리밍 여부로 분기한다. 그 앞(게이트·관찰·검증·
타임라인·lookup·틱 예산)은 변화 없음.

스트리밍(`STREAM_CHAT=True`):

1. `gen = stream_plain_response(_build_observe_speak_messages(...), id_slot=SLOT_OBSERVE, ...)`.
2. `outcome = await stream_plain_turn(ws, conn_key, bg_sessions, (bg_turn, cancel_ev), gen,
   source="observe", holdback_sentinel="<pass>", first_deadline=15, wall_deadline=30, postprocess=_scrub_pass)`.
3. 결과 처리:

| outcome | 프레임 | 기록 | 통계·로그 |
|---|---|---|---|
| `declined` | `observe_result(declined)` | 없음 | `declined`, `speak=declined` |
| 방출 0 + cancelled | `observe_result(superseded)` | 없음 | `speak=asked` |
| 방출 0 + timed_out/error | `observe_result(error:speak)` | 없음 | `error:speak` |
| 방출 0 + 정상 종료(빈 전문) | `observe_result(declined)` | 없음 | `declined` |
| 방출 ≥1 (정상·취소·타임아웃·오류 모두) | 이미 `chat_end` 나감 | 마지막 발화 시각·텍스트 = `full_text`, 최근 발화 추가, BackgroundEvent(`full_text` + 취소면 `_CANCELLED_LOG_MARKER` 줄, 감정 `final_emo`) | `spoken`, `speak=spoken(n)` / `spoken(n,cut)` |

- 마지막 발화·최근 발화·BackgroundEvent 갱신을 **방출 ≥1일 때만** 하는 것이 결정 A다. 게이트의 발화
  카운트(쿨다운·시간당 상한)도 이 조건으로 오른다.
- `speak_ms`는 첫 세그먼트 전송 시각까지로 잰다(첫 소리 지연의 서버 측 지표). 전체 시간은 `stream_ms`로
  따로 찍는다. 로그에 `stream=`(전체 ms)을 `speak_llm=`(첫 세그먼트 ms) 옆에 찍는다.
- `_SPEAK_TIMEOUT_SEC`(15)는 `first_deadline`으로 이어받고, `_SPEAK_WALL_SEC = 30.0`을 추가한다.

단발(`STREAM_CHAT=False`): 현재 흐름 그대로, JSON 파싱 자리에 "전문 strip 뒤 앞 6자가 `<pass>`면 declined"
검사. 나머지(감정·TTS·`observe_result(should_speak=True)`)는 불변.

### 3-7. 알림 핸들러 — `Core/server/handlers/notification.py`

프롬프트 불변(이미 평문·"짧게"). 스트리밍이면 `stream_plain_response(_build_notification_messages(...),
id_slot=SLOT_MISC, max_response_tokens=NOTIFY_MAX_TOKENS, image_paths=valid_paths)` →
`stream_plain_turn(..., source="notification", holdback_sentinel=None, postprocess=_clean_notification,
first_deadline=15, wall_deadline=30)`. `_clean_notification`은 현재의 따옴표·`Lucia:` 제거를 문장 단위로 적용.

| outcome | 프레임 | 기록 |
|---|---|---|
| 방출 0 + cancelled | `notification_result(superseded)` | 없음 |
| 방출 0 + timed_out/error/전문 없음 | `notification_result(should_speak=False, reason="empty")` | 없음 |
| 방출 ≥1 | 이미 `chat_end` 나감 | BackgroundEvent(`full_text` + 취소 표식, `final_emo`) |

로그 `🔔 Notification[...] App: … -> Msg: …`에 `(n seg)`/`(n seg, cut)` 표기. 임시 이미지 정리·`bg_sessions.end`는
finally에서 기존과 같이.

## 4. 클라이언트

### 4-1. 프로토콜 — `Server/ServerStatus.cs`

`ChatSegment`·`ChatEnd`에 `public string source;` 추가. 구 서버는 안 보내므로 빈 값이며, 빈 값은 `chat`으로 본다.

### 4-2. 원장 — `Server/Protocol/ChatTurnLedger.cs`

```csharp
public SegmentVerdict Judge(string turnId, int seq, string reqId, float now,
                            string source = null, bool busy = false)
```

- `source`가 비었거나 `"chat"`이면 기존 규칙 그대로.
- 배경(source≠chat) seq 0: `PendingCount == 0 && !busy`면 Promote(`CurrentTurnId = turnId`), 아니면 Stale.
  **pending은 소모하지 않는다.** 배경 seq≠0은 기존 규칙(내 턴이면 Accept, 아니면 Stale).
- 이것이 현재 `OnObserveResult`의 무시 조건("채팅 대기 중이거나 대화 중이면 무시")을 그대로 옮긴 것이다.
- `busy`는 `_hasActiveAnswer || _isWaitingForChatResult`(캡처 업로드 대기 포함)를 넘긴다.

### 4-3. 배선 — `Server/ServerClient.Streaming.cs`·`ServerClient.Protocol.cs`

- `OnChatSegment`: `_ledger.Judge(seg.turn_id, seg.seq, seg.req_id, now, seg.source, busy: _hasActiveAnswer || _isWaitingForChatResult)`.
  Promote면 기존 `BeginStreamTurn` — 게이트 덕에 인수할 이전 재생이 없다. 인트로 씬 무시는 기존과 같다.
  Stale 로그에 source를 함께 찍는다.
- `OnChatEnd`: `source`가 chat이 아니면 **턴 여부와 무관하게 먼저** 관찰 busy 해제(`_observeTimeoutCo` 정지 +
  `_isObservingBusy=false`)를 한다. pending은 건드리지 않는다(`Resolve` 호출 없음). 그 뒤 내 턴이면 기존대로
  `_streamEndReceived`·표정 갱신, 아니면 끝.
- `OnObserveResult`(should_speak=False 프레임)는 불변.
- 클라 관찰 타임아웃 90초는 그대로(서버 전체 상한 30초보다 넉넉).
- 중단 버튼: `ForceStopResponse`의 `chat_cancel`이 서버에서 배경 턴도 끊게 되므로(§3-3) 클라 변경 없음.

## 5. 테스트

### 5-1. 서버 (pytest, 가짜 llama-server SSE)

리팩터 게이트: 기존 `test_ws_chat_stream`·`test_ws_chat_jarvis_stream` 전부 그대로 통과.

신규 `tests/server/test_segment_stream.py` (`stream_plain_turn` 단위):
- 평문 2문장 → 세그먼트 2건(source·req_id="") + `chat_end`, `full_text`=전문, `final_emo`=재분석.
- 센티널 `<pass>` → 프레임 0건, `declined`. `<pass>.` 잡음 → declined. `<par...`(비센티널 `<` 시작) → 평문 방출.
- 6자 전에 끝나는 짧은 한마디 → 방출 1건.
- 첫 문장 뒤 취소 → `chat_end(error="cancelled", segments=1)`, `emitted` 1건, `full_text`=그 문장.
- 방출 전 취소 → 프레임 0건, `cancelled`.
- `first_deadline` 초과(첫 조각 지연) → 프레임 0건, `timed_out`. `wall_deadline` 초과(방출 후) →
  `chat_end(error="timeout")`, 방출분 유지.
- `postprocess`가 빈 문자열을 돌려주면 그 문장은 방출 생략.

신규 `tests/server/test_ws_observe_stream.py`:
- 발화 2문장 → 세그먼트 2건 + `chat_end`, 마지막 발화·최근 발화·BackgroundEvent 갱신, 통계 spoken.
- `<pass>` → `observe_result(declined)`, 기록 없음, 통계 declined.
- 첫 문장 뒤 새 chat 도착 → `chat_end(cancelled, segments=1)`, 방출 1문장만 기록·마지막 발화 갱신·취소 표식.
- 방출 전 새 chat 도착 → `observe_result(superseded)`, 기록 없음.
- `chat_cancel`이 `bg_sessions`를 끊는다(ws_loop).
- `STREAM_CHAT=False` → `observe_result(should_speak=True)` 단발, `<pass>`면 declined.

신규 `tests/server/test_ws_notification_stream.py`:
- 평문 스트림 → source=notification 세그먼트 + `chat_end`, BackgroundEvent 기록, 이미지 경로 첨부·정리.
- 따옴표·`Lucia:` 문장별 제거. 취소 → 방출분만 기록. `STREAM_CHAT=False` → 단발 회귀.

### 5-2. 클라 (EditMode, `ChatTurnLedgerTests`)

- 배경 seq 0: pending 0·busy false → Promote / pending 있음 → Stale / busy → Stale / source 빈 값 → chat 규칙.
- 배경 Promote는 pending을 소모하지 않는다.
- 배경 턴 진행 중 같은 turn_id seq 1 → Accept, 다른 turn_id seq 1 → Stale.

## 6. 수동 실측 체크리스트

1. 리얼톡 켜고 활동 전환 → 첫 소리까지 시간이 현재 대비 줄어드는지(서버 `speak_ms`/`stream_ms`, 클라 첫 재생 시각).
2. 선톡 재생 중 채팅 입력 → 문장 중간에서 끊기고 답변이 이어지는지, 기억 탭 BackgroundEvent에 방출분만 남는지.
3. 선톡 재생 중 중단 버튼 → 즉시 멈추고 서버 로그에 `[BG] chat_cancel`이 찍히는지.
4. 카톡 팝업·윈도우 토스트 각각 → 스트리밍 반응·기록.
5. 채팅 대기 중 관찰 결과 도착 → 무시되고 busy가 풀리는지(`chat_end(source=observe)` 후 다음 틱이 나가는지).
6. `<pass>` 판정 → 서버 로그 `speak=declined`, 클라에 아무 재생 없음.
7. `STREAM_CHAT=False` → 기존 단발 동작 회귀 없음.

## 7. 고려했으나 제외

- **새 op `bg_segment`/`bg_end`**: 동작은 같고 클라 파싱·분기만 는다.
- **`observe_result` 다회 전송(partial)**: 클라 단발 경로를 큐 재생으로 다시 만드는 셈 — 파이프라인 두 벌.
- **JSON 문자열 값 안 스트리밍**: 조각 경계의 이스케이프 처리에 취약.
- **말할지 여부 선판단 + 평문 2회 호출**: 지연 2배.
- **현재 문장까지 마저 말하고 양보(C)**: 사용자 응답이 한 문장만큼 늦어진다.
- **관찰 LLM·lookup 요약 스트리밍**: 구조화 출력이라 대상 아님.
