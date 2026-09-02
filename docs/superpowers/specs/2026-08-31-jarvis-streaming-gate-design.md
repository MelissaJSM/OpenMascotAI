# 자비스 스트리밍 게이트 설계 (2026-08-31)

## 1. 배경과 목표

채팅 문장 단위 스트리밍 파이프라인(스펙 `2026-08-31-chat-streaming-pipeline-design.md`)은
자비스(툴 콜) 턴을 1차 범위에서 제외했다 — 자비스 활성 시 모든 채팅이 기존
"전량 생성 → chat_result 1프레임" 경로로 간다. 자비스를 상시 켜두는 사용 패턴에서는
스트리밍 혜택(첫 소리 ~2초)이 전무하다 (실측: 첫 소리 2초 vs 10초+).

이번 작업은 **자비스 턴도 스트리밍**한다: LLM 응답을 stream+tools로 받아, content는
문장 단위로 즉시 방출하고, 도구 호출이 나타나면 수집해 기존 도구 루프를 돈다.

### 1-1. 사전 프로브 실측 (2026-08-31, llama-server b10665 + Qwen3.8-27B Q8, LoRA scale 0)

`stream:true` + `tools` + `tool_choice:auto` 요청의 델타 동작:

| 관찰 | 결과 |
|---|---|
| 도구 호출 전달 형태 | **구조화된 `delta.tool_calls`** (id·name 먼저, arguments 조각 이어짐, index 기반). content의 `<tool_call>` 텍스트 아님 |
| 한마디(content)와 도구 호출 순서 | **content가 항상 먼저** — "알겠습니다! 메모장을 실행할게요.\n\n" → tool_calls 델타 |
| 일반 답변 (도구 카탈로그 부착 상태) | tool_calls 델타 0건, content만, finish_reason=stop |
| 종료 규율 | finish_reason=tool_calls/stop 명확, `data: [DONE]` 유지 |

**결론: "버퍼링 게이트"가 필요 없다.** content는 오는 대로 문장 방출(일반 채팅과 동일)하고,
`tool_calls` 델타 등장 시점부터 수집하면 된다. 이미 방출된 한마디는 기존
`tool_request.say`("메모장 켤게요" 말풍선) UX의 실시간 음성판이 된다.

## 2. 확정 결정 사항

| 쟁점 | 결정 |
|---|---|
| 게이트 방식 | 버퍼링 없는 즉시 방출 + `delta.tool_calls` 감지 시 수집 (프로브 §1-1 근거) |
| say 중복 | 스트리밍으로 한마디가 이미 방출된 배치는 `tool_request.say`를 비운다(중복 발화 방지). 방출 0이면 기존 `default_say` 규칙 유지. 와이어 계약: `say=""`(빈 문자열)=명시 억제, `say=None`=default_say 폴백 트리거 — 레거시 호출부는 `... or None`이라 ""를 만들 수 없어 무영향 (구현 시 정제, fb0828e) |
| 감정 | 일반 채팅과 동일 — 턴의 **첫 방출 문장**으로 감정 확정(톤 고정), chat_end에서 전문 재분석 |
| turn_id | 자비스 턴 전체(도구 루프 포함)가 **하나의 turn_id** — 도구 실행 전후의 문장들이 같은 턴에 이어 붙는다 |
| chat_cancel | **자비스 도구 대기도 선점한다** — 스트림 취소 + `tool_waiter.preempt`. 이미 실행 중인 클라 도구는 완료되고 결과만 버려진다 |
| 클라 타임아웃 | 도구 실행 중(`status:tool_running`·`tool_request` 수신 시) 세그먼트 대기 타이머 리셋 — 30초 상한과 confirm 대기(최대 300초) 충돌 해소 |
| 폴백 방어 | 서버 파싱 실패로 content에 `<tool_call` 텍스트가 새는 경우: 그 지점부터 방출 중단·수집해 기존 폴백 파서(`jarvis_tools.parse_tool_calls`)로 |
| 폴백 플래그 | 기존 `STREAM_CHAT` 하나로 통제 — False면 자비스 포함 전체가 레거시 경로 (자비스 전용 플래그는 두지 않는다) |

## 3. 서버 설계

### 3-1. `llm_handler` — 스트리밍 자비스 턴

`stream_jarvis_turn(messages, tools, ...)` 제너레이터 신설 — `_prepare_llm_payload`
(tools·extra_prompt_tokens·jarvis_turn·use_lora 포함) + `stream:true`로 SSE를 소비하며
**이벤트 튜플**을 yield한다:

```
("content", piece)        # content 델타 조각 — 호출자가 문장 분리·방출
("message", msg_dict)     # 스트림 종료 — 조립된 최종 message
                          #   {"content": 누적 content(태그 정리),
                          #    "tool_calls": [OpenAI 형식] or 없음}
```

- **tool_calls 조립기**: `delta.tool_calls[*].index` 기준으로 id/type/name은 최초 델타에서,
  `function.arguments`는 문자열 이어붙임. 완성본은 기존 `parse_tool_calls`가 읽는
  message.tool_calls 형식과 동일해야 한다 (arguments는 JSON 문자열).
- content에 `<tool_call`이 나타나면 그 이후 content 조각은 yield하지 않고 내부 누적만
  한다(폴백 방어). 부분 태그 걸침 방지를 위해 `len("<tool_call")-1`자 홀드백을 둔다.
- `model_lock`은 제너레이터 소진/close까지 보유 (기존 `generate_chat_response_stream`과
  동일 계약 — 호출자는 finally에서 close 보장).
- cancel 이벤트(threading.Event)를 받아 조각 경계에서 중단.
- `[DONE]` 없는 종료는 기존과 동일하게 RuntimeError.
- think 모드: 기존 스트리밍과 동일한 보류 규칙 재사용.

### 3-2. 세그먼트 방출부 공용화 (`chat.py` 리팩터)

`_handle_chat_streaming`의 "문장 → (첫 문장 감정) → 이모지 제거 → TTS → store_wav →
chat_segment 전송 → emitted 기록" 부분을 **`_SegmentEmitter`** 클래스로 추출한다:

```python
class _SegmentEmitter:
    """한 턴(turn_id)의 문장 방출기 — 일반 채팅과 자비스 스트리밍이 공유한다."""
    def __init__(self, websocket, turn_id, cancel_ev): ...
    async def emit(self, sentence: str) -> bool   # 방출 성공 여부 (취소·전송실패 시 False)
    # 속성: emo(첫 문장 감정), seq, emitted(list)
```

일반 채팅 경로는 동작 불변(리팩터 후 기존 테스트 8건 그대로 통과해야 한다).

### 3-3. `_run_jarvis_chat` 스트리밍화

`STREAM_CHAT=True`일 때 자비스 루프를 스트리밍판 `_run_jarvis_chat_streaming`으로 분기
(False면 기존 함수 그대로 — 코드 삭제 금지):

```
turn_id, cancel_ev = stream_sessions.begin(conn_key)
emitter = _SegmentEmitter(...)
while True:
    producer 스레드: stream_jarvis_turn 소비
        ("content", piece) → SentenceSplitter → 문장 큐
        ("message", msg)   → 메시지 홀더 + done
    소비 루프: 문장 → emitter.emit()      # 도구 루프 전후 문장이 같은 턴에 누적
    msg = 홀더에서 수신
    calls = jarvis_tools.parse_tool_calls(msg)   # 기존 파서 재사용 (폴백 포함)
    if not calls: break
    messages.append(_assistant_tool_calls_message(msg, calls))
    # say 비움 판정: 이번 LLM 호출에서 문장이 1개 이상 방출됐으면(호출 전 emitter.seq
    # 스냅샷과 비교) say=None — 한마디가 이미 음성으로 나갔으므로 중복 방지.
    messages.extend(_dispatch_tool_batch(..., say=None if (emitter.seq > seq_before_call) else 기존규칙))
    (수집·예산·capture 첨부 등 기존 로직 그대로)
스트림 종료 → 전문 재분석 감정 → chat_end → record_log(+summarize_calls 요약 줄) → 요약 워커
```

- **문장 분리기 주의**: 각 LLM 호출마다 새 SentenceSplitter를 쓰되(호출 간 잔여 flush),
  emitter(turn 상태)는 루프 전체에서 하나.
- `_EMPTY_FINAL_FALLBACK`: 도구는 돌았는데 방출 문장이 0이면 기존 폴백 문장을 emit.
- 취소/선점: cancel_ev가 서면 LLM 스트림·문장 방출 중단 + 도구 배치 진입 전 중단.
  기존 `ToolTurnPreempted`(도구 대기 중 선점)와 수렴 — 어느 쪽이든 **종결 프레임은
  정확히 1건**: 방출이 있었으면 `chat_end{error:"cancelled"}` + 방출분 로그,
  없었으면 `chat_end{segments:0, error:"superseded"}`(기존 계약 유지).
- 오류: 방출 후 예외는 `chat_end.error`, 무방출 예외는 기존 `ws_error` (일반 채팅과 동일 §7 규칙).

### 3-4. `ws_loop` — chat_cancel의 자비스 선점

`chat_cancel` 분기에 `tool_waiter.preempt(conn.waiter_key)` 추가 — 스트림 취소와 함께
도구 대기도 끊는다 (결정 §2). 새 chat의 선점 경로는 기존 그대로(이미 둘 다 한다).

## 4. 클라이언트 설계

- **세그먼트 대기 타이머 리셋**: `OnToolRunning`(기존 "…작업 중" 처리)과 `OnToolRequest`
  수신 시, 진행 중 스트리밍 턴이 있으면 `StreamPlaybackLoop`의 대기 기준 시각을 갱신한다
  (필드 `_streamWaitEpoch` 도입 — 루프는 `max(waitStart, _streamWaitEpoch)` 기준으로 판정).
- 그 외 클라 변경 없음 — 자비스 턴의 세그먼트는 일반 턴과 구별되지 않는다(같은 프레임).
- `tool_request.say` 말풍선(Jarvis.cs): 서버가 say를 비워 보내므로 중복 표시가 자연 소멸.
  "…작업 중" 표시는 유지.

## 5. 오류·에지 처리

| 상황 | 동작 |
|---|---|
| 도구 실행 중 오디오 재생이 먼저 끝남 | 클라는 다음 세그먼트 대기(타이머는 tool_running마다 리셋) — 말풍선 유지 |
| 도구 타임아웃/실패 | 기존 규칙 그대로(모델에 오류 되먹임) — 이후 턴의 문장이 계속 방출됨 |
| content 없이 즉시 tool_calls만 | 방출 0으로 도구 루프 — say는 기존 default_say 규칙 |
| `<tool_call` content 폴백 | §3-1 방어 — 자막·TTS로 새지 않음 |
| capture_screen 이미지 첨부 | 기존 로직 그대로 (다음 턴 입력) |
| 예산 소진 마무리 턴(tools 없음) | 동일하게 스트리밍 |

## 6. 테스트·검증

- **서버 (pytest)**: tool_calls 델타 조립기 단위 테스트(분할 arguments·다중 index),
  stream_jarvis_turn 이벤트 순서(mock SSE — content 선행/즉시 tool_calls/폴백 `<tool_call`),
  자비스 스트리밍 루프 mock 테스트(한마디+도구→세그먼트 방출+도구 왕복+후속 문장 같은
  turn_id, say 비움, 예산 소진, 취소, 무방출 superseded), `_SegmentEmitter` 리팩터 후
  기존 일반 채팅 테스트 8건 무변경 통과, chat_cancel의 tool_waiter 선점.
- **클라**: 배치 컴파일 + EditMode 기준선.
- **E2E 스모크**: 자비스 활성 WS 클라이언트로 — 도구 없는 대화(문장 스트리밍),
  도구 호출 대화(한마디 세그먼트 → tool_request → 후속 세그먼트, 같은 turn_id),
  도구 대기 중 chat_cancel.
- **PlayMode 실측**: 자비스 켠 채 일상 대화 첫 소리 ~2초, 도구 호출 시 한마디가 음성으로
  먼저 나오고 실행 후 이어지는지, "…작업 중" 말풍선과 세그먼트 공존, 취소.

## 7. E2E 스모크 실측 (2026-09-01, 실서버 WS 클라이언트 — 도구는 가짜 회신)

| 검증 | 결과 |
|---|---|
| A. 자비스 활성 + 도구 없는 대화 | ✅ 세그먼트 5건 순차 스트리밍, tool_request 0건, chat_end 정합 (첫 세그먼트 10.9s — 서버 기동 직후 콜드 턴) |
| B. 도구 호출 대화("메모장 열어줘") | ✅ tool_request 1.3s(웜 — 도구 카탈로그 포함에도 KV 재사용) → 회신 → 후속 세그먼트 3건 같은 turn_id → chat_end. 이 턴은 모델이 한마디 없이 즉시 tool_call → default_say("지금 열게요") 규칙 정상 (§5 케이스; 한마디 선행 방출·say 억제 경로는 mock 테스트로 검증) |
| C. 도구 대기 중 chat_cancel | ✅ preempt가 대기를 즉시 끊어 1.8s에 superseded 종결 (도구 타임아웃 30s 대비) |
| D. 취소 후 다음 턴 | ✅ 정상 (1.8s 완결 — 상태 오염 없음) |

## 8. 범위 제외

- 자비스 LoRA(use_lora=true) 조합의 품질 재평가 — 기존 결정(기본 off) 유지.
- 관찰·알림 스트리밍 — 계속 제외.
- 클라 상태 머신 POCO 추출 — 상위 스펙 §10의 별도 후속 그대로.
