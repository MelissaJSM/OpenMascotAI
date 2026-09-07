# 자비스 턴 컨텍스트 초과 방지 설계 (2026-09-07)

## 1. 배경과 목표

과거 대화 기록이 히스토리 예산 상한 근처까지 차 있으면 자비스 모드가 간헐적으로 실패한다
(400 에러 또는 응답 절단으로 도구 호출이 끊김). 2026-09-07 재현(`unsloth/Qwen3.8-27B`
토크나이저로 실제 렌더 후 계산, `CONTEXT=12288`, 도구 87개, 히스토리 63쌍):

| 상황 | 프롬프트 실측 토큰 | 서버 자체 추정 | 판정 |
|---|---:|---:|---|
| 기억 사실 1개 | 12,604 | ≈10,795 (응답 한도 1,194) | 316 초과 |
| 기억 사실 30개 | 13,610 | ≈11,391 (응답 한도 717) | 1,322 초과 |

원인은 넷이 겹친다.

- **예산 공식의 전제 붕괴.** `handlers/chat.py _prepare_tool_context`는 히스토리 예산을
  `HISTORY_BUDGET_RATIO(0.7) × (CONTEXT − tools 추정)`으로 잡는다. 나머지 30%(≈1,360토큰)에
  system(페르소나 + 자비스 지시문 + 기억 블록 = 1,035~2,041토큰)과 응답이 다 들어가야 하는데
  들어가지 않는다. 특히 2026-09-03에 도입된 사실 기억 블록(`MEMORY_PROMPT_MAX_TOKENS` 1,500)은
  히스토리 예산에서 차감되지 않는다(`memory.fetch_chat_context`는 사용자 메모 블록만 차감).
- **휴리스틱 과소.** 운영 서버는 GGUF 토크나이저 로드에 실패해(`torch` 미설치) `GLOBAL_TOKENIZER=None`
  이고, 히스토리는 2.5자=1토큰, 프롬프트 전체는 3자=1토큰 근사를 쓴다. Qwen 한국어 실측은 히스토리
  기준 1.27배 많다. 반대로 tools 정의는 과대(7,756 vs 6,654) 추정되어 서로 일부 상쇄되지만 합계는
  1.17배 과소다.
- **최종 가드 부재.** 조립된 프롬프트를 슬롯 컨텍스트와 비교하는 단계가 없고, `_prepare_llm_payload`의
  응답 한도 계산도 같은 휴리스틱이라 초과를 보지 못한다.
- **llama-server는 `--context-shift` 없이 뜬다.** 프롬프트 ≥ n_ctx면 400
  `the request exceeds the available context size`로 거부하고(→ `Jarvis Chat(stream) Failed` +
  `ws_error`), 아슬아슬하게 들어가면 생성이 컨텍스트 끝에서 잘려 `<tool_call>`이 중간에 끊긴다.

"가끔"인 이유: 히스토리는 예산을 넘겨야만 절반으로 잘리므로(`trim_window`) 평소 예산의 50~100%
사이를 오간다. 상단 구간일 때만 터지고 빈 히스토리면 터지지 않는다. 자비스 스펙 부록 A~E의
실측이 빈 히스토리(또는 직전 1턴)였던 이유로 잡히지 않았다.

부수 문제: 자비스 턴은 자기(축소된) 예산으로 잘라낸 경계를 DB(`memoryState.window_start_log_id`)에
저장한다. 자비스를 한 번 켜면 일반 채팅의 기억 창이 자비스 예산의 절반(≈1,600토큰)으로 영구히 준다.

목표는 셋이다(사용자 결정 순서).

- **A. 기억 블록 차감**: 사실 기억 블록 토큰을 히스토리 예산에서 차감한다.
- **B. 실측 가드**: 조립 후 llama-server로 실제 프롬프트 길이를 재서, 초과분만큼 히스토리를 더
  잘라 보낸다. 도구 왕복으로 프롬프트가 자라는 루프 안에서도 매 LLM 호출 전에 같은 가드를 건다.
- **C. 자비스 트리밍은 뷰 전용**: 자비스 턴의 추가 축소는 프롬프트 뷰에서만 하고 DB 경계는
  일반 채팅과 같은 기준으로만 움직인다.

성공 기준: 히스토리·기억 사실이 가득 찬 DB에서 자비스 턴이 400 없이 도구를 부르고 마무리
답변까지 낸다. 자비스 턴 뒤에 일반 채팅으로 돌아와도 히스토리 창이 자비스 턴 전과 같다.
llama-server가 없는 단위 테스트에서는 가드가 조용히 비활성화되어 기존 테스트가 그대로 통과한다.

## 2. 확정 결정 사항

| # | 결정 | 근거 |
|---|---|---|
| 1 | 기억 블록(메모 + 사실)은 **현 경계 기준으로 먼저 조립해 그 토큰만큼 히스토리 예산에서 뺀다.** 하한은 기존 규칙 그대로 원 예산의 절반. 트리밍 후 경계가 전진하면 사실 블록을 새 경계로 **다시 조립**한다(노출 집합이 늘 수 있음). 재조립으로 늘어난 몫은 B의 가드가 흡수한다 | 순환 의존(예산→트리밍→경계→노출 집합→블록 크기)을 한 번의 선차감 + 가드로 끊는다 |
| 2 | 실측은 llama-server `POST /apply-template`(messages·tools·`chat_template_kwargs` 그대로) → `POST /tokenize`(`add_special:false`, 스페셜 토큰 파싱) 두 호출. 이미지는 부착 전 문자열 메시지로 재고 장당 2,048토큰을 여유에 더한다(`_prepare_llm_payload`와 같은 상수) | 템플릿(tools 렌더·think 프리필)까지 포함한 유일한 정확한 방법. 두 호출 모두 수 ms |
| 3 | 여유(`reserve`) = 응답 예약 **512토큰** + 이미지 장당 2,048. 조건: `prompt + reserve ≤ CONTEXT` | 도구 호출(say + XML 호출 1~2건) 또는 마무리 답변 한 턴 분량. 루프의 다음 호출 전에 다시 재므로 도구 결과(최대 2,000자) 성장분을 미리 예약하지 않는다 |
| 4 | 초과 시 **히스토리 쌍(user+assistant 2메시지)을 오래된 것부터** 떨군다. 1회 드롭 분량은 초과분×1.3을 휴리스틱으로 환산한 쌍 수(최소 1쌍), 재측정 후 남으면 반복, 최대 4회. 히스토리가 0쌍인데도 초과면 경고 로그만 남기고 그대로 보낸다(오늘과 같은 실패 경로) | 히스토리는 유일하게 안전하게 버릴 수 있는 부분. 도구 결과·system은 건드리지 않는다(템플릿 구조 보존) |
| 5 | 가드는 `_prepare_tool_context`가 아니라 **도구 루프의 매 LLM 호출 직전**(레거시 `_run_jarvis_chat`·스트리밍 `_run_jarvis_chat_streaming` 둘 다)에 건다. `ctx.history_pairs`(남은 히스토리 쌍 수)를 들고 다니며 `messages[1 : 1+2·history_pairs]`를 히스토리로 본다 | 첫 호출도 루프 안이므로 별도 준비 단계 가드가 필요 없고, 도구 결과로 자란 프롬프트도 같은 코드로 잡는다 |
| 6 | 측정값은 `_execute_llm_request`/`stream_jarvis_turn` → `_prepare_llm_payload`에 `measured_prompt_tokens`로 넘겨 **응답 한도 = 정렬 컨텍스트 − 측정값(×0.8 대신 그대로, 하한 256)** 으로 쓴다. 측정 실패(None)면 기존 휴리스틱 | 프롬프트+max_tokens가 n_ctx를 넘어 생성이 잘리는 두 번째 실패 형태를 없앤다 |
| 7 | llama-server 미응답·4xx·JSON 이상·타임아웃(3초)이면 측정은 `None` — 가드 생략, 경고 1줄, 기존 동작 | 단위 테스트·기동 직후·서버 재시작 중에도 채팅이 막히지 않아야 한다 |
| 8 | C: `fetch_chat_context`에 `view_reserve_tokens`(기본 0, 호출자는 tools 추정 토큰을 넘긴다) 추가. DB 트리밍 예산은 **모드 무관하게** `ratio × CONTEXT − 메모 − 사실 블록`(하한 절반)이고, 뷰 예산은 같은 식에서 `CONTEXT` 대신 `CONTEXT − reserve`를 쓴 값이다. 뷰 예산이 DB 예산보다 작으면 **뷰만** 추가 축소(오래된 쌍부터, 절반 규칙 없이 예산 이하가 될 때까지). DB 경계는 저장하지 않는다 | 자비스 턴이 일반 채팅의 기억 창을 영구히 줄이는 부수 효과 제거. 두 예산이 같은 차감식을 쓰므로 tools가 작은 일반 채팅(web_only)에서는 뷰 축소가 거의 일어나지 않는다 |
| 9 | 뷰 축소로 떨어진 쌍의 사실은 **그 턴의 유효 경계(마지막으로 떨군 쌍 id)** 기준으로 노출한다(`select_visible_facts(facts, effective_start)`). B의 가드가 추가로 떨군 쌍의 사실은 그 턴에 한해 보이지 않는다(허용) | 뷰에서 원문이 빠진 쌍의 사실을 같은 턴에 대신 보여준다. 가드 드롭은 잔여분이라 손실이 작다 |
| 10 | 일반 채팅(`chat_web_tools` ON, `web_only=True`)도 같은 `_prepare_tool_context`·루프를 타므로 A·B가 그대로 적용된다. `chat_web_tools` OFF 레거시 경로(`generate_chat_response_stream`)는 A만 적용 | 같은 코드 경로. 레거시 경로는 tools가 없어 초과 폭이 작고, 별도 루프가 없다 |
| 11 | 측정·가드 로직은 새 모듈 `Core/ai/context_guard.py`에 두고, HTTP 측정 함수를 인자로 주입한다 | 순수 함수로 테스트, `chat.py`(이미 1,000줄+) 비대화 방지 |

## 3. 구성 요소

### 3-1. `Core/ai/context_guard.py` (신규)

```python
RESPONSE_RESERVE_TOKENS = 512
IMAGE_MARGIN_TOKENS = 2048          # _prepare_llm_payload와 동일
MAX_FIT_ROUNDS = 4
MEASURE_TIMEOUT_SEC = 3.0

def measure_prompt_tokens(messages, tools, use_think) -> Optional[int]:
    """llama-server /apply-template → /tokenize. 실패 시 None(경고 1줄, 같은 사유는 1회만)."""

def fit_messages_to_context(messages, history_pairs, *, tools, use_think, context_tokens,
                            n_images=0, tokenizer=None, measure=measure_prompt_tokens
                            ) -> tuple[list, int, Optional[int]]:
    """(맞춘 messages, 남은 history_pairs, 측정 토큰 또는 None).
    messages는 새 리스트(원본 불변). 초과분×1.3을 estimate_tokens로 환산해 오래된 쌍부터 떨구고
    재측정, 최대 MAX_FIT_ROUNDS. 히스토리 0인데 초과면 경고 후 그대로 반환."""
```

`measure_prompt_tokens`는 `llm_handler.LLAMA_SERVER_URL`·`_llm_auth_headers()`를 쓴다(순환 import
없음 — `context_guard`가 `llm_handler`를 import). `/apply-template` 요청 본문은
`{"messages", "tools"(있을 때), "chat_template_kwargs": {"enable_thinking": use_think}}`.
`/tokenize` 요청 본문은 `{"content": prompt, "add_special": false}`. 응답 `tokens` 길이가 측정값.

### 3-2. `Core/ai/memory.py`

- `fetch_chat_context(db, tokenizer, context_tokens, *, view_reserve_tokens=0)`
  1. `base = int(context_tokens × ratio)`; 차감분 `d` = 메모 블록 토큰(기존) **+ (A)** 사실 블록 토큰
     (`facts_pre = format_memory_block(select_visible_facts(facts, state.window_start), …)`).
     `budget = max(base // 2, base − d)`.
  2. `trim_window(pairs, budget)` + DB 저장(기존).
  3. **(C)** `view_reserve_tokens > 0`이면 `vbase = int((context_tokens − reserve) × ratio)`,
     `view_budget = max(vbase // 2, vbase − d)`. `view_budget < budget`이면
     `trim_view(kept, view_budget, tokenizer)` → `(kept, effective_start)`. DB 저장 없음.
  4. 사실 블록을 `effective_start`(뷰 축소 없으면 `window_start`) 기준으로 조립.
  5. 반환 `(messages, memory_block)` — 시그니처 유지(기존 호출자는 인자 추가 없이 동작).
- `trim_view(pairs, budget_tokens, tokenizer)` (신규): 예산 이하가 될 때까지 오래된 쌍부터 제거,
  `(kept, last_dropped_id 또는 None)`. 최소 1쌍은 남긴다(`trim_window`와 같은 규칙).

### 3-3. `Core/server/handlers/chat.py`

- `_prepare_tool_context`: `fetch_chat_context(db, tok, _context_tokens(), view_reserve_tokens=tools_tokens)`
  (기존의 `max(512, CONTEXT − tools_tokens)`를 `context_tokens`로 넘기던 방식은 폐기 — 그것이 DB 경계를
  자비스 기준으로 옮기던 원인). 반환 `ctx`에 `history_pairs = len(recent_logs) // 2` 추가.
- 루프(레거시·스트리밍) 매 호출 직전:
  ```python
  ctx.messages, ctx.history_pairs, measured = await asyncio.to_thread(
      context_guard.fit_messages_to_context, ctx.messages, ctx.history_pairs,
      tools=use_tools, use_think=use_think, context_tokens=_context_tokens(),
      n_images=len(image_paths or []), tokenizer=llm_handler.GLOBAL_TOKENIZER)
  ```
  `measured`를 `run_jarvis_turn`/`stream_jarvis_turn`에 `measured_prompt_tokens=`로 전달.
- 드롭이 일어나면 `logger.info("[컨텍스트 가드] 히스토리 N쌍 제외 (측정 X → Y / n_ctx Z)")`.

### 3-4. `Core/ai/llm_handler.py`

- `_prepare_llm_payload(..., measured_prompt_tokens=None)`: 값이 있으면 토크나이저 유무와 무관하게
  `available = aligned_context − measured`; 이미지가 있으면 기존 이미지 여유 규칙 그대로;
  `max_tokens = max(available, 256)`(0.8 배율 없음 — 측정값이므로). 없으면 기존 분기.
- `_execute_llm_request`, `run_jarvis_turn`, `stream_jarvis_turn`, `generate_chat_response_stream`
  (payload 조립부)에 `measured_prompt_tokens` 인자를 통과시킨다.

## 4. 데이터 흐름 (자비스 턴)

```
_prepare_tool_context
  tools_tokens(휴리스틱) → fetch_chat_context(CONTEXT, view_reserve=tools_tokens)
     ├ DB 예산 = CONTEXT×0.7 − 메모 − 사실(현 경계)      ← A
     ├ trim_window → DB 경계 저장(일반 채팅과 동일 기준)
     ├ 뷰 예산 = (CONTEXT−tools)×0.7 − 메모 − 사실
     ├ trim_view(뷰 예산) → effective_start                ← C (DB 미저장)
     └ 사실 블록(effective_start) → memory_block
  build_jarvis_chat_messages → ctx.messages, ctx.history_pairs
루프: 매 LLM 호출 직전
  fit_messages_to_context                                     ← B
     ├ /apply-template + /tokenize → measured
     ├ measured + 512 + 2048·이미지 > CONTEXT ? 오래된 쌍 드롭 → 재측정 (≤4회)
     └ (messages, history_pairs, measured)
  run/stream_jarvis_turn(measured_prompt_tokens) → max_tokens = CONTEXT − measured
```

## 5. 오류 처리

| 상황 | 동작 |
|---|---|
| llama-server 미기동·타임아웃·4xx | 측정 None → 가드 생략, `⚠️ [컨텍스트 가드] 측정 실패 — 휴리스틱으로 진행: <사유>` 1회(사유별) |
| 히스토리 0쌍인데 초과 | `⚠️ [컨텍스트 가드] 히스토리를 모두 제외해도 초과 (X / n_ctx Y) — CONTEXT를 늘리거나 도구 카테고리를 줄이세요` 후 그대로 전송 |
| 4회 반복 후에도 초과 | 위와 같은 경고, 그대로 전송 |
| `/apply-template`가 tools를 무시하는 구형 빌드 | 측정값이 tools만큼 작게 나옴 → 초과 잔존. 릴리즈 추종 정책상 현행 빌드(b10800+)만 지원, 회귀 확인 포인트로 기록 |

## 6. 테스트

- `tests/db/test_memory.py`
  - A: 사실 블록이 있을 때 예산이 그만큼 줄어 트리밍이 더 일찍 일어난다 / 하한(절반) 유지.
  - A: 트리밍으로 경계가 전진하면 사실 블록이 새 경계로 재조립된다.
  - C: `view_reserve_tokens`로 뷰 예산이 DB 예산보다 작아지면 반환 메시지는 줄지만
    `update_memory_window_start`는 호출되지 않는다(호출 여부 스파이). reserve 0이면 뷰 축소 없음.
  - C: 뷰 축소로 떨어진 쌍의 사실이 그 턴 블록에 노출된다.
  - `trim_view`: 예산 이하까지 오래된 쌍 제거, 최소 1쌍, 변경 없으면 `None`.
- `tests/ai/test_context_guard.py` (신규)
  - 측정 스텁(호출마다 정해진 값)으로: 이내면 무변경·0회 드롭; 초과면 쌍 드롭 후 재측정; 4회 상한;
    히스토리 0 초과 시 경고·원본 유지; 측정 None이면 무변경·None 반환; 원본 리스트 불변.
  - `measure_prompt_tokens`: `requests.post` 몽키패치로 두 엔드포인트 본문·헤더·`add_special:false`
    확인, 예외·비정상 JSON은 None.
- `tests/ai/test_llm_handler_jarvis.py`
  - `measured_prompt_tokens` 지정 시 `max_tokens = aligned − measured`(하한 256), 미지정 시 기존값.
- `tests/server/test_ws_chat_jarvis.py`·`test_ws_chat_jarvis_stream.py`
  - 루프의 매 호출 직전에 가드가 불리고(도구 왕복 2회면 3회), 드롭된 히스토리가 두 번째 호출의
    messages에서 빠져 있다(측정 스텁으로 두 번째 호출만 초과 유도).
  - 기존 테스트는 측정 None(서버 없음)으로 그대로 통과.
- 재현 스크립트(`scratchpad/jarvis_budget_repro.py`)를 `tests/manual_context_budget_check.py`로
  옮겨 실 토크나이저로 A·C 적용 후 합계가 `CONTEXT − 512` 이하임을 수동 확인(HF 캐시 필요, 기본 skip).

## 7. 범위 밖

- 관찰·알림·기억 추출 슬롯(SLOT 1)의 프롬프트 예산 — 별도 짧은 프롬프트라 초과 사례 없음.
- `--context-shift` 활성화 — 프롬프트 중간 절단은 도구 정의·system을 잘라 더 나쁘다.
- 히스토리 휴리스틱 상수(2.5자/3자) 자체의 재보정 — 가드가 실측으로 대체한다.
- GGUF 토크나이저 로드 복구(`torch` 의존) — 별건.

## 부록 A. 구현 결과·실측 (2026-09-07)

구현 브랜치 `feature/context-guard`, 서버 테스트 **1,870 passed**(신규 25: memory 10·context_guard 14·
llm_handler 3·chat 배선 3 — 기존 스텁 시그니처 갱신 포함). 운영 코드 변경: `Core/ai/memory.py`(A·C),
`Core/ai/context_guard.py`(신규, B), `Core/ai/llm_handler.py`(측정값 응답 한도), `Core/server/handlers/chat.py`(배선).

`tests/manual_context_budget_check.py`(실 DB 복사본 + 히스토리 120쌍·사실 30개, `unsloth/Qwen3.8-27B`
토크나이저로 템플릿 렌더 후 계산, `CONTEXT=12288`, 도구 87개):

| 단계 | 값 |
|---|---:|
| DB 트리밍 경계(자비스 턴 뒤) | **0** — 일반 채팅 예산 기준으로만 움직임(C 확인; 종전엔 자비스 예산 절반으로 전진) |
| 뷰 히스토리(A·C 적용, 휴리스틱) | 57쌍 |
| 실측(가드 전) | 12,970 (n_ctx 12,288 초과) |
| 가드 후 | **21쌍 · 10,270** (한도 11,776 이내, 재측정 2회) |

관찰: 짧은 쌍이 많을수록 메시지당 템플릿 오버헤드(`<|im_start|>…<|im_end|>` ≈ 14토큰/쌍)와 한국어
토큰 비율 때문에 휴리스틱 과소가 1.6배까지 벌어진다. A·C만으로는 부족하고 **B(실측 가드)가 최종 방어선**이다
— 설계 의도대로. 휴리스틱 자체의 재보정은 §7대로 범위 밖(가드가 대체).

남은 것(사용자 실측): 실서버에서 히스토리가 찬 상태로 자비스 턴 → 로그에 `[컨텍스트 가드] 히스토리 N쌍 제외`
와 `📊 [실측 토큰]`이 찍히고 400 없이 도구 호출·마무리까지 진행되는지, 그 뒤 일반 채팅의 기억 창이 줄지 않는지.
