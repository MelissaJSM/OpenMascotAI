# LLM API 모드 2차 설계 — Anthropic(Claude) 어댑터 + OpenAI Responses API 어댑터

작성일: 2026-09-10
대상: `OpenMascotAI_Server` (Core/ai/providers·llm_handler·Core/manager·Ui/web). 클라이언트 변경 없음.
선행: 1차 스펙 `2026-09-10-llm-api-mode-design.md`(main 병합 완료, §11 구현 결과 참조).

## 1. 배경·목표

1차의 OpenAI 호환 어댑터는 "OpenAI 모양 페이로드를 변환해 llm_handler가 보낸다"는 방식이라 와이어
형식이 같은 서비스만 덮는다. 실측(2026-09-10, 사용자 키)에서 두 가지가 그 밖에 있었다.
- **OpenAI gpt-6 계열**(gpt-6-astra)은 `/v1/chat/completions`에서 도구 호출을 받지 않는다 —
  `reasoning_effort:"none"`마저 거부하고 도구는 `/v1/responses` 전용이다. (gpt-5.6 계열은 none을 붙이면
  chat/completions로 동작 — 1차 후속 170087b로 자동 처리.)
- **Anthropic(Claude)**는 인증·시스템 프롬프트·이미지·tool_result·스트리밍 이벤트가 전부 다르고,
  OpenAI 호환 레이어는 Anthropic이 "평가용, 장기 운영용 아님"이라 못 박았고 `response_format`을
  조용히 무시한다(관찰·기억 JSON 파싱 실패).

목표: 프로바이더가 전송 자체를 맡는 두 번째 방식(`own_transport`)을 인터페이스에 더하고, 그 위에
Anthropic 네이티브 어댑터와 OpenAI Responses 어댑터를 얹는다. llm_handler 호출부 11곳과 하류
파이프라인(문장 분할·툴콜 조립·`<pass>` 홀드백·JSON 파서)은 OpenAI 모양만 보므로 손대지 않는다.

### 1-1. 결정 사항(사용자 확정, 2026-09-10)
- **Responses API는 별도 프리셋 + 자동 전환(B안)**: 프리셋 "OpenAI (Responses API)"로 처음부터 새 API를
  쓸 수 있고, 기존 "OpenAI" 프리셋도 "도구는 /v1/responses 전용" 오류를 만나면 인스턴스 안에서 Responses
  전송으로 자동 전환한다. 키는 두 프리셋이 공유한다(`openai`).
- **Claude 응답 깊이는 지연·비용 우선(A안)**: `output_config.effort`를 자비스 `medium`, 나머지(채팅·선톡·
  알림·관찰·lookup·기억) `low`로 코드 상수. UI 노출 없음. `thinking` 파라미터는 보내지 않는다.
- 로컬 모드·1차 OpenAI 어댑터의 동작은 바꾸지 않는다(회귀 0).

## 2. 인터페이스 확장(`Core/ai/providers/base.py`)

`Capabilities`에 `own_transport: bool` 추가(기존 두 프로바이더 False). `LlmProvider`에 두 메서드:

```python
def complete(self, payload: dict, purpose: str, cancel=None) -> dict:
    """OpenAI 모양 응답: {"choices":[{"message":{"role","content","tool_calls"?},"finish_reason"}],"usage"}"""
def stream(self, payload: dict, purpose: str, cancel=None):
    """OpenAI 모양 델타 반복자: {"content": str} | {"tool_calls":[{"index","id"?,"type"?,"function":{"name"?,"arguments"?}}]}
    마지막에 {"finish_reason": str, "usage"?: {...}} 한 건(델타 없음)."""
```

`payload`는 llm_handler가 만든 **내부(OpenAI 모양) 페이로드**(messages·tools·max_tokens·temperature·
json_schema·stream 등, `transform_payload` 이전 값). 어댑터가 자기 와이어로 바꾼다.

llm_handler 변경(최소):
- `_call_llama_server(payload)`: `p.capabilities.own_transport`면 `return p.complete(payload, purpose, None)`.
  own_transport 프로바이더의 `transform_payload`(또는 `_prepare_llm_payload`의 안전장치)가 `_purpose`를
  싣고 llm_handler가 전송 직전에 뺀다; chat 경로는 `_post_checked`가 뺀다.
- `_stream_llm_sse_deltas(payload, meta, cancel)`: `own_transport`면 `p.stream(...)`을 돌며 델타를 그대로
  yield하고 마지막 finish 건은 `meta["finish_reason"]`/`meta["finished_normally"]=True`/usage 로그로 소비한다.
- `_call_llama_server_cancellable`(관찰·기억 등 취소 가능 비스트리밍)은 이미 `_stream_llm_sse_deltas`를
  쓰므로 자동으로 따라온다.
- `_post_checked`·재시도 사다리·`requires_key` 차단은 어댑터 내부로 옮겨진다(own_transport 경로는
  `_post_checked`를 거치지 않는다). 401은 어댑터가 `LLMUnauthorized`로, 고칠 수 없는 모델 제약은
  `LLMUnsupportedModel`로 던진다.

### 2-1. assistant 왕복 표(두 어댑터 공통, `Core/ai/providers/replay_store.py`)
자비스 루프는 이전 assistant 턴을 content·tool_calls만으로 재구성한다(`chat.py _assistant_tool_calls_message`).
Claude는 thinking 블록을, Responses는 reasoning 항목을 다음 요청에 되돌려야 한다(빠지면 400).
`ReplayStore(max=64)`: `remember(tool_call_ids: list[str], blocks: Any)` / `lookup(tool_call_ids) -> Any | None`.
어댑터는 응답에 tool_calls가 있으면 그 id들로 원본 출력(블록/항목 목록)을 기억하고, 메시지를 변환할 때
assistant 메시지의 tool_calls id가 표에 있으면 재구성 대신 원본을 그대로 넣는다. 프로세스 수명, 인스턴스
귀속(프리셋·모델 변경 시 registry가 새 인스턴스를 만들며 비워진다). chat.py는 손대지 않는다.

### 2-2. 프리셋·설정
`presets.py` 표에 추가(순서: openai, openai_responses, anthropic, gemini, openrouter, groq, custom):

| key | label | base_url | 키 프리셋 | 종류 |
|---|---|---|---|---|
| `openai_responses` | OpenAI (Responses API) | `https://api.openai.com/v1` | `openai`(공유) | responses |
| `anthropic` | Anthropic (Claude) | `https://api.anthropic.com` | `anthropic` | anthropic |

표에 `kind`(`chat`/`responses`/`anthropic`)와 `key_preset` 컬럼을 둔다. `server_config.API_PRESETS`는
`presets._ORDER`에서 파생(단일 출처 통일 — 1차 리뷰 지적). `secrets`는 `key_preset`으로 저장·조회한다
(`openai_responses`는 `openai` 키를 읽는다). registry는 `kind`로 `OpenAICompatProvider` /
`OpenAIResponsesProvider` / `AnthropicProvider`를 만든다. DB 컬럼·검증 훅·UI 드롭다운은 표를 그대로 읽는다.

## 3. OpenAI Responses 어댑터(`Core/ai/providers/openai_responses.py`)

`OpenAICompatProvider`를 상속 — 인증(Bearer)·`requires_key`·`health`(`GET /models`)·`list_models`·
429/5xx 재시도·타임아웃(10,60)을 공유하고 `own_transport=True`로 전송을 맡는다.

**요청** `POST {base_url}/responses`:
- `instructions`: system 메시지들을 `\n\n`으로 합친 문자열.
- `input`: 항목 배열. user → `{"role":"user","content":[{"type":"input_text","text"} | {"type":"input_image","image_url":"data:image/jpeg;base64,…"}]}`,
  assistant(content) → `{"role":"assistant","content":[{"type":"output_text","text"}]}`, assistant.tool_calls →
  표에 원본이 있으면 원본 항목들(reasoning 포함) 그대로, 없으면 `{"type":"function_call","call_id","name","arguments"}`,
  role:tool → `{"type":"function_call_output","call_id","output"}`.
- `tools`: `[{"type":"function","name","description","parameters"}]` 평면 형식(`function` 래핑 없음), `tool_choice:"auto"`.
- `max_output_tokens`: 용도별 상한(`API_MAX_TOKENS`) 그대로. 샘플링·`reasoning.effort`는 보내지 않는다(모델 기본).
- `store: false`, `include: ["reasoning.encrypted_content"]` — 서버 저장 없이 reasoning 항목을 되돌리기 위함.
- 구조화 출력(관찰·lookup·기억): `text: {"format": {"type":"json_schema","name","schema","strict":true}}`. 400이면
  `format` 없이 + 시스템 지시(1차 `_schema_instruction`) 단계로 내리고 인스턴스에 기억.
- `stream: true`(스트리밍).

**응답 변환**: `output` 배열 — `message` 항목의 `output_text` 조각을 이어 content, `function_call` 항목을
tool_calls(`id=call_id`, `function.name/arguments`), `reasoning` 항목은 표에 저장(툴콜 id들 → `output` 전체).
`status`/`incomplete_details`로 finish_reason(`completed`→`stop`, `max_output_tokens`→`length`), `usage`
(`input_tokens`/`output_tokens`)를 OpenAI 모양(`prompt_tokens`/`completion_tokens`)으로.

**스트리밍**(SSE, `event:`/`data:` 줄): `response.output_text.delta` → `{"content": delta}`;
`response.output_item.added`(item.type=function_call) → `{"tool_calls":[{"index": n,"id": call_id,"type":"function","function":{"name"}}]}`;
`response.function_call_arguments.delta` → `{"tool_calls":[{"index": n,"function":{"arguments": delta}}]}`;
`response.completed` → 표 저장 + `{"finish_reason", "usage"}`; `response.failed`/`error` → RuntimeError.
이벤트 이름은 구현 시 실서버로 1회 확인해 테스트 픽스처에 박는다.

**자동 전환**: `OpenAICompatProvider.retry_payload`가 "도구는 /v1/responses 전용"(none마저 거부)을 판정하면
`LLMUnsupportedModel` 대신 `self._use_responses = True`를 세우고 `LLMSwitchTransport`(내부 신호)를 던진다.
llm_handler는 이 신호를 받으면 같은 페이로드로 `p.complete/stream`(이제 own_transport로 동작)을 1회 다시
부른다. 인스턴스 플래그라 이후 요청은 처음부터 Responses로 간다. 로그 한 줄: "이 모델은 Responses API로
전환합니다(도구 호출)". 사용자에게 보이는 실패는 없다.

## 4. Anthropic 어댑터(`Core/ai/providers/anthropic_native.py`)

- **의존성**: `anthropic` SDK(`requirements.txt`에 `anthropic>=1.0`). `complete/stream` 안에서만 지연 import.
  헬스·모델 목록은 `requests`로 `GET https://api.anthropic.com/v1/models`(헤더 `x-api-key`, `anthropic-version: 2023-06-01`)
  — 관리 서버가 SDK를 로드하지 않게. `requires_key=True`.
- **클라이언트**: `anthropic.Anthropic(api_key=키, base_url=설정 base_url, timeout=60, max_retries=2)`를 인스턴스에
  1회 만들고 재사용. 테스트는 `_client()` 팩토리를 대체한다.
- **메시지 변환**:
  - system 메시지들 → `system=[{"type":"text","text": 합친 문자열, "cache_control":{"type":"ephemeral"}}]`.
  - user 문자열 → 그대로; user 파트 배열 → `image_url` data URI를 `{"type":"image","source":{"type":"base64","media_type":"image/jpeg","data"}}`로, `text` → `{"type":"text","text"}`.
  - assistant: content가 있으면 `text` 블록, tool_calls는 `{"type":"tool_use","id","name","input": json.loads(arguments)}`.
    표에 원본 content 블록(thinking 포함)이 있으면 그것을 그대로 쓴다.
  - role:tool 연속 메시지 → 바로 다음 user 메시지 앞에 `{"type":"tool_result","tool_use_id","content": 문자열}` 블록들을
    한 user 메시지로 묶는다(연속 tool 메시지 N개 → user 1개). 병렬 호출 결과가 갈라지면 Claude가 병렬 호출을
    안 하게 되므로 반드시 한 메시지에 담는다.
  - 빈 assistant content(tool_calls만)는 text 블록을 넣지 않는다.
- **도구**: `tools=[{"name","description","input_schema"}]`, 마지막 도구에 `cache_control`. `tool_choice={"type":"auto"}`
  (Fable 5.1은 `any`/`tool` 400). `strict`는 쓰지 않는다(인자는 `jarvis_tools.validate_args`가 검증).
- **깊이**: `output_config={"effort": 자비스 medium / 그 외 low}`. effort를 거부하는 모델(400 message에 effort 또는
  부모 필드 `output_config`)이면 빼고 재시도·인스턴스 기억. 거부가 알려진 Haiku 4.5·Sonnet 4.5는 처음부터 뺀다.
  `thinking`은 보내지 않는다.
- **구조화 출력**: 관찰·lookup·기억은 `output_config["format"]={"type":"json_schema","schema": 스키마}`. 400이면
  format 없이 + 시스템 지시 단계로.
- **max_tokens**: 필수 — `API_MAX_TOKENS[purpose]`. **temperature·top_p·penalty는 보내지 않는다**(이유 위와 같음 —
  Opus 4.7+·Sonnet 5는 temperature가 실리면 400, SDK 1.x도 키워드에서 뺐다; 관찰 환각 억제는 effort low + json_schema +
  프롬프트).
- **응답 변환**: `text` 블록 → content, `tool_use` → tool_calls(`arguments=json.dumps(input, ensure_ascii=False)`),
  `stop_reason` `end_turn`→`stop`(tool_use 블록이 있으면 `tool_calls`), `tool_use`→`tool_calls`, `max_tokens`→`length`, `refusal`→content
  "(안전 정책으로 이 요청에는 답할 수 없어요)" + finish `refusal` + 경고 로그. tool_calls가 있으면 `response.content`
  전체(thinking 블록 포함)를 표에 저장. usage → `prompt_tokens=input_tokens`, `completion_tokens=output_tokens`,
  `cache_read_input_tokens`도 실어 로그에 "cache=…"로 찍는다.
- **스트리밍**: `client.messages.stream(**kwargs)` 이벤트 → `content_block_delta.text_delta` → content;
  `content_block_start(tool_use)` → tool_calls 조각(index·id·name); `content_block_delta.input_json_delta.partial_json`
  → arguments 조각; `message_delta` → finish_reason·usage; 끝나면 `stream.get_final_message()`로 표 저장.
  `cancel.is_set()`이면 루프를 빠져나가 스트림을 닫는다(with 블록 종료).
- **오류**: `anthropic.AuthenticationError`/`PermissionDeniedError` → `LLMUnauthorized`; `RateLimitError`/
  `InternalServerError`/`APIConnectionError`는 SDK `max_retries=2`에 맡기고 넘어오면 RuntimeError 메시지로;
  `BadRequestError`는 오류 message 텍스트로(Anthropic 본문엔 param이 없다) effort/format 사다리를 밟고 그 외는
  메시지 그대로(맨몸 "format"은 이미지 400과 겹쳐 안 본다). 그 외 `APIStatusError`/`APIConnectionError`도
  RuntimeError로 감싼다.
- **캐싱 확인**: 자비스 턴 두 번째 요청부터 `cache_read_input_tokens > 0`이어야 한다(실측 항목).

## 5. UI·검증

- 프리셋 드롭다운에 두 항목 추가(표에서 자동). 프리셋별 안내 한 줄(`api_view.js`): Responses = "gpt-6 계열용.
  키는 OpenAI와 공유", Anthropic = "추천: Claude Haiku 4.5(빠름)·Sonnet 5(균형). 키는 platform.claude.com에서".
  기존 OpenAI 안내는 "gpt-6 계열은 자동으로 Responses API를 씁니다"로.
- 키 힌트·저장·삭제·연결 테스트는 `key_preset`을 따르므로 `openai_responses`를 고르면 OpenAI 키 힌트가 보인다.
- 연결 테스트 모델 목록: Anthropic은 `GET /v1/models`의 `data[].id`(같은 모양) — `chatLikeModels` 휴리스틱에
  `claude` 접두는 대화용으로.
- `validate_api_settings`: 변경 없음(표 기반). `API_PRESETS` 파생으로 3중 목록 가드가 표까지 잡는다.

## 6. 테스트
- `replay_store`: 기억·조회·상한 64·모르는 id None.
- Responses 어댑터: 메시지→input 변환(system 합치기·이미지·tool_calls·tool 결과·표 원본 우선), tools 평면 형식,
  구조화 출력 배치, 응답→OpenAI 모양(usage 포함), 스트리밍 이벤트 픽스처→델타, 자동 전환 신호, 401.
- Anthropic 어댑터(가짜 클라이언트): 변환 전부(특히 tool_result 묶기·thinking 왕복·이미지 블록·cache_control
  위치), effort 값, format 사다리, refusal, usage, 스트리밍 이벤트→델타, 취소.
- llm_handler: own_transport 분기(스파이 프로바이더로 complete/stream 호출·purpose 전달·finish 처리), 로컬 골든
  불변, `LLMSwitchTransport` 1회 재호출.
- registry: kind 분기·키 프리셋 공유; presets↔`API_PRESETS` 가드; 관리 프로세스가 `anthropic` SDK를 import하지
  않는 가드(`sys.modules`).

## 7. 실측 체크리스트(사용자 키)
1. OpenAI 키, 프리셋 "OpenAI (Responses API)", gpt-6-astra: 채팅 스트리밍·자비스 도구 3종·관찰 JSON·기억 추출.
2. OpenAI 키, 프리셋 "OpenAI", gpt-6-astra: 첫 자비스 턴에서 자동 전환 로그 뒤 정상 도구 호출, 이후 턴 즉시.
3. Anthropic 키, Haiku 4.5: 채팅 스트리밍(첫 소리 지연)·선톡·알림·자비스 도구 3종·관찰 JSON·기억 추출.
4. Anthropic 키, Sonnet 5: 자비스 2턴 — 두 번째 요청 usage에 cache_read 표시.
5. 잘못된 키 → 램프 error + 클라 안내(두 서비스 모두).
6. 로컬 복귀 회귀 확인.

## 8. 구현 결과(2026-09-10)

브랜치 `feature/llm-api-mode-phase2`, 커밋(`git log --oneline main..HEAD`, 오래된 순):

```
61b4409 feat(providers): assistant 왕복 표 ReplayStore(툴콜 id → 원본 블록, 최근 64건)
ccf4444 feat(providers): own_transport 인터페이스·프리셋 표 kind/key_preset(Responses·Anthropic 항목)·API_PRESETS 표 파생·키 공유 매핑
4679760 feat(llm): own_transport 위임(complete/stream·_purpose)·전환 신호 재호출 + OpenAI 어댑터의 Responses 자동 전환
240a6fd feat(providers): OpenAI Responses API 어댑터 — input/function_call 변환·reasoning 왕복·SSE 이벤트→델타·text.format 사다리 + chat 어댑터 자동 전환 연결
c4e35a4 fix(providers): Responses 어댑터 — 왕복 원본 사용 시 assistant 텍스트 중복 제거·text.format 400 판정 축소·error 이벤트 문구·content_filter·취소 인지 백오프 + 실 API 도구 왕복 확인
d2f82d5 feat(providers): Anthropic(Claude) 네이티브 어댑터 — SDK 지연 import·메시지/도구/이미지/tool_result 변환·thinking 왕복·effort low/medium·구조화 출력·캐싱·스트리밍·requests 헬스
f526dd0 fix(providers): Anthropic 어댑터 — temperature 미전송·effort/format 사다리 문구 매칭 보강(Haiku 4.5 시드)·키 변경 시 클라이언트 재생성·비-400 오류 매핑·usage cache 로그
```
(+ Task 6 문서 커밋이 이 다음에 이어진다.)

전체 스위트: `venv\Scripts\python.exe -m pytest -q` → **2287 passed, 1 skipped**.
`tests/test_web_ui_static.py` 단독도 PASS.

### 계획 대비 리뷰 반영분(설계에 없던 것)
- **Responses 어댑터**
  - 자동 전환 뒤 페이로드 호환성: `LLMSwitchTransport` 재호출 시 재시도 수정 전 페이로드(`_purpose` 포함)로
    되돌려서 다시 열어야 own_transport가 자기 와이어로 다시 변환할 수 있다(`llm_handler.py` 494·843줄).
  - 왕복 표 원본을 쓸 때 assistant 텍스트 중복 제거 — 원본 출력 항목에 이미 text가 있으면 변환 쪽에서
    다시 만들지 않는다.
  - `text.format` 400 판정을 좁혔다 — 이미지 관련 400과 문구가 겹쳐 오판하지 않도록 판정 조건 축소.
  - 취소 인지 백오프: 스트리밍 재시도 대기 중 `cancel`을 본다.
- **Anthropic 어댑터**
  - temperature를 보내지 않는다(설계 §4에 명시돼 있었지만 초기 구현에서 흘려보내던 것을 리뷰로 제거).
  - effort/format 사다리 문구 매칭을 Haiku 4.5 실측 400 메시지로 시드해 보강.
  - API 키가 바뀌면 클라이언트를 재생성(캐시된 `anthropic.Anthropic` 인스턴스가 옛 키를 들고 있던 결함).
  - 400이 아닌 오류(`APIStatusError`/`APIConnectionError` 등)도 RuntimeError로 감싸는 매핑을 보강.
  - 스트림 취소 가드: `cancel.is_set()`이면 스트림 컨텍스트를 즉시 닫는다.
- **llm_handler**: `_prepare_llm_payload`의 `_purpose` 안전장치(own_transport인데 `transform_payload`가
  기본 무변환이라 `_purpose`를 못 실었을 때 대비) + 전환 로그를 인스턴스당 1회만 찍도록.
- **ReplayStore**: `threading.Lock`으로 왕복 표 접근을 보호(멀티 요청 경합 대비, 설계 문서엔 명시 없었음).

### 실측(2026-09-10 gpt-6-astra, 이 컴퓨터의 OpenAI 키)
- Responses 어댑터로 도구 호출 왕복 확인(OK) — 스트리밍 이벤트 이름 실측:
  `response.created → response.in_progress → response.output_item.added → response.function_call_arguments.delta… → …done → response.output_item.done → response.completed`,
  `max_output_tokens`가 작을 때는 `response.incomplete`(완성된 `function_call`이 실려 올 수 있어 별도 처리).
- Anthropic은 이 컴퓨터에 키가 없어 실측하지 않음 — 가짜 클라이언트 단위 테스트로만 검증.

### 남은 것
§7 실측 체크리스트 6항목은 사용자(Anthropic 키 보유) 확인이 필요 — 이 세션에서는 수행하지 않았다.

### 8-1. Anthropic 실키 실측(2026-09-10, 사용자 키, 어댑터 경유 `llm_handler` 실제 파이프라인)
| 모델 | 채팅 | 스트리밍 첫 조각 | 자비스 왕복(set_volume→결과→마무리) | 관찰 JSON(이미지·스키마) | 기억 추출 JSON | 캐시 히트(자비스 2회째) |
|---|---|---|---|---|---|---|
| claude-haiku-4-5-20251001 | OK | 0.73s | OK | OK(7키 전부) | OK | cache=6,583 |
| claude-sonnet-5 | OK | 0.89s | OK | OK | OK | cache=8,736 |
| claude-opus-5 | OK | 1.32s | OK | OK | OK | cache=8,668 |
| claude-fable-5-1 | OK | 3.48s | OK | OK | OK | cache=8,668 |
- effort·format 사다리 경고 0건(Haiku는 시드로 effort 미전송, 나머지는 `effort` 수락). temperature 미전송으로 낭비 요청 없음.
- 프롬프트 캐싱: 자비스 카탈로그(89개)가 두 번째 요청부터 8.6k 토큰 캐시 읽기 — 입력 과금의 대부분이 캐시 단가로 내려간다.
- Fable 5.1은 사고가 항상 켜져 있어 첫 소리까지 3~4초, 응답 지연 9~10초 — 실시간 마스코트에는 Haiku 4.5·Sonnet 5 권장(§5 안내와 일치).
- 실측 스크립트: 세션 스크래치 `anthropic_probe.py`(모델 인자로 재실행 가능).
