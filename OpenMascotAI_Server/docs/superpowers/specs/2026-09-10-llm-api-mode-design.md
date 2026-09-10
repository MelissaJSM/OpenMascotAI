# LLM API 모드(외부 LLM 서비스 사용) 1차 설계

작성일: 2026-09-10
대상: `OpenMascotAI_Server` (Core/ai·Core/manager·Core/db·Core/runtime·Ui/web). 클라이언트 변경 없음.

## 1. 배경·목표

그래픽카드 VRAM이 작아 로컬 LLM(llama-server)을 못 돌리는 사용자가 있다. 2026-09-10 실측
(RTX A6000)에서 LLM을 제외한 보조 모델의 VRAM은 TTS 1.9GB·감정분석 0.6GB·ASR 0.6b 1.9GB
(컨텍스트 2048 적용 후, 커밋 6d14036)·화자검증 0이라, **LLM만 외부 API로 돌리면 4GB급 GPU나
내장 그래픽으로도 전체 기능이 동작한다.** TTS·감정분석은 CPU 모드, ASR은 끄기가 이미 있어
VRAM 0까지도 가능하다.

이 문서는 "API 모드" 1차 범위를 정한다.

### 1-1. 결정 사항(사용자 확정, 2026-09-10)
- **기본은 로컬이다.** 새 설치·마이그레이션 후 기본값은 항상 `local`. API 모드는 사용자가
  모니터링 탭의 토글로 명시적으로 켜야 들어간다. API 모드는 "그래픽카드 메모리가 부족할 때
  쓰는 보조 모드"로 안내한다.
- **로컬 모드에 회귀가 없어야 한다(1원칙).** 로컬 경로(LoRA·GBNF 문법·KV 슬롯 고정·토큰
  실측·워밍업)는 동작을 바꾸지 않는다. API 모드는 옆에 붙는 분기다.
- **API 모드의 자비스는 네이티브 function calling 전용이다.** 파인튜닝 LoRA·`<tool_call>`
  텍스트 폴백 파서는 로컬 전용으로 남긴다. 외부 서비스에 LoRA를 "공유 연결"하는 방법은
  어디에도 없고(OpenAI·Gemini 튜닝 결과는 해당 계정 전용, Anthropic은 파인튜닝 없음),
  프런티어 API 모델은 로컬 27B가 LoRA로 배워야 했던 도구 선택을 이미 안정적으로 하므로
  필요도 없다. 사용자는 파인튜닝을 다시 고민하지 않는다.
- **프로바이더 설정은 단일(A안).** 프리셋·base_url·키·모델 한 벌. 다중 등록은 필요해지면
  이 위에 얹는다.
- **Anthropic 네이티브 어댑터는 2차.** 1차는 OpenAI 호환 어댑터 하나로 OpenAI·Gemini(OpenAI
  호환 엔드포인트)·OpenRouter·Groq·사용자 정의(Ollama·LM Studio 등)를 덮는다.

### 1-2. 단계 분해
1. **1차(이 문서)**: 프로바이더 추상화 + OpenAI 호환 어댑터 + 모드 토글 + LLM 탭 API 화면 +
   암호화 키 저장 + ASR 의존 절단 + 관찰 안내.
2. 2차: Anthropic 네이티브 어댑터(공식 SDK, `x-api-key`, 시스템 분리, 이미지 `source.base64`,
   `tool_result` 블록, 스트리밍 이벤트, thinking 왕복).
3. 3차: `usage` 집계·오늘 토큰/추정 비용 표시·API 모드 관찰 호출 상한.
4. 4차: 저사양 프리셋 버튼(TTS CPU·감정 CPU·ASR 끄기)·GPU 카드 예상 VRAM 합계·컨셉 자동 생성
   API화.

## 2. 현재 결합면 요약(조사 2026-09-10)

LLM으로 나가는 HTTP는 네 모듈뿐이다. `Core/ai/llm_handler.py`(채팅·자비스·관찰·선톡·알림·기억
추출 전 경로의 단일 관문, `/v1/chat/completions`·`/health`·`/lora-adapters`),
`Core/ai/context_guard.py`(`/apply-template`+`/tokenize` 토큰 실측), `Core/manager/concept_gen.py`
(임시 llama-server 직접 기동), `Core/ai/asr.py`(별개 인스턴스, 무관).

| 구분 | 항목 |
|---|---|
| 그대로 쓴다 | OpenAI 표준 `tools`/`tool_calls` 계약과 카탈로그 89개(`jarvis_tools.py`), `role:tool` 되먹임, 문장 단위 스트리밍(`segment_stream.py`), `<pass>` 홀드백·세척, 프롬프트 빌더, 기억 시스템, `fit_messages_to_context`(측정 함수 주입형), 설정 저장 배관(`snapshot`↔`_apply`↔`DB_TO_APPLY`↔`SAVE_COLUMNS`), Supervisor 상태 6키·이벤트 버스·램프 |
| API에서 빠진다 | `id_slot`, 요청 단위 `lora` 스케일·`/lora-adapters`, `grammar`(GBNF, 폴백 이미 존재), `chat_template_kwargs.enable_thinking`, 모델 스페셜 `stop` 토큰, `warmup_llm`, `GLOBAL_TOKENIZER`, `/apply-template`·`/tokenize`, `/health` 200/503 판정, `model_lock` 전역 직렬화, llama.cpp 기동·백엔드·GPU 결정 전체 |
| 추상화한다 | HTTP 호출·SSE 리더·인증 헤더·페이로드 조립·`json_schema` 위치·`max_tokens` 산정·토큰 카운트·취소·도달성 판정·Supervisor `llm` 램프·샘플링 UI |

함정 4가지: ① ASR 기동이 LLM 백엔드 결정(`llm_backend_decision`)에 의존해 LLM을 안 띄우면 ASR이
teardown된다(`supervisor_launch.py` `_start_asr`). ② `json_schema` 3곳(관찰·lookup·기억 추출)은
grammar와 달리 폴백이 없다. ③ "학습 데이터셋과 바이트 일치" 프롬프트 제약은 로컬 전용이다.
④ `/api/config` 스냅샷·DB 브라우저·DB 백업 3경로가 serverSettings를 평문으로 노출한다.

## 3. 설정과 키 저장

### 3-1. DB 컬럼 신설(`Core/db/sql_schema.py` serverSettings)
| 컬럼 | 형 | 기본 | 뜻 |
|---|---|---|---|
| `llm_provider_mode` | TEXT | `'local'` | `local` \| `api` |
| `api_preset` | TEXT | `'openai'` | `openai` \| `gemini` \| `openrouter` \| `groq` \| `custom` |
| `api_base_url` | TEXT | `''` | 빈 값이면 프리셋 기본 URL. `custom`은 필수 |
| `api_model` | TEXT | `''` | 모델 ID |
| `api_context_tokens` | INTEGER | `32000` | 히스토리 예산 계산용 컨텍스트 크기(70%가 히스토리 예산 — 128000이면 요청당 ~90k 토큰이 과금돼 32000으로 낮춤, 최종 리뷰 2026-09-10) |

`DB_TO_APPLY`·`SAVE_COLUMNS`·`snapshot`·`_apply` 4곳을 함께 갱신한다(기존 테스트 가드가
불일치를 잡는다). `server_config`에 `LLM.PROVIDER_MODE`·`API.PRESET/BASE_URL/MODEL/CONTEXT_TOKENS`를
둔다. 마이그레이션은 기존 행에 기본값을 채운다. 로컬 컬럼(`llm_location`·GPU·LoRA·MTP·
`llm_backend` 등)은 API 모드에서도 보존하고 읽지 않을 뿐이다.

프리셋 기본 URL: `openai` `https://api.openai.com/v1`, `gemini`
`https://generativelanguage.googleapis.com/v1beta/openai`, `openrouter` `https://openrouter.ai/api/v1`,
`groq` `https://api.groq.com/openai/v1`, `custom` 빈칸. 표는 `Core/ai/providers/presets.py` 한 곳에
둔다(UI는 `/api/llm/presets`로 받는다).

### 3-2. API 키(`Core/runtime/secrets.py`)
- 저장 위치 `data/secrets.json`: `{"api_keys": {"<preset>": "<암호문 base64>"}}`. 프리셋별로
  따로 기억하므로 프리셋을 오가도 재입력이 없다.
- Windows: DPAPI `CryptProtectData`(현재 사용자 범위, ctypes)로 암호화. 리눅스: 평문 저장,
  파일 권한 600(`os.chmod`), 생성 시 `os.umask` 적용.
- 공개 함수: `get_api_key(preset) -> str | None`, `set_api_key(preset, key)`, `delete_api_key(preset)`,
  `mask(key) -> "••••" + 뒤 4자`. 복호화 실패(다른 사용자 계정·손상)는 None + 경고 1회.
- **키는 DB·설정 스냅샷·로그 어디에도 넣지 않는다.** 스냅샷에는 `api_key_set: bool`과
  `api_key_hint: "••••abcd"`만 나간다. 로그는 기존 llama 키 마스킹 규칙(`****`)과 같이 처리한다.
- 라우트: `PUT /api/llm/api-key {preset, key}` · `DELETE /api/llm/api-key?preset=`. 설정 적용
  버튼과 별개로 즉시 저장되며, 메인 서버 재시작 없이 다음 호출부터 새 키를 쓴다(메인 서버는
  요청마다 `get_api_key`를 읽는다, 파일 mtime 캐시).
- 메인 프로세스에는 env로 넘기지 않고 파일을 직접 읽는다(env는 자식 사본 문제가 이미 있음).

## 4. 프로바이더 인터페이스(`Core/ai/providers/`)

```
Core/ai/providers/
  __init__.py
  base.py          # LlmRequest / LlmResult / Delta / Capabilities / LlmProvider
  llama_local.py   # llm_handler의 HTTP·SSE·헤더·/tokenize·/health·/lora-adapters 이동(동작 불변)
  openai_compat.py # OpenAI 호환 어댑터
  presets.py       # 프리셋 표
  registry.py      # 설정값 → 활성 프로바이더 1개(프로세스 캐시, 모드·프리셋 변경 시 재생성)
```

### 4-1. 인터페이스
```python
class LlmProvider:
    capabilities: Capabilities   # grammar, id_slot, lora_toggle, special_stop, json_schema_mode, count_tokens
    def complete(self, req: LlmRequest, cancel_ev=None) -> LlmResult: ...
    def stream(self, req: LlmRequest, cancel_ev=None) -> Iterator[Delta]: ...
    def count_tokens(self, messages, tools) -> int | None: ...
    def health(self) -> Literal["ok", "booting", "down", "unauthorized"]: ...
    def describe(self) -> dict: ...   # 램프 라벨용 {kind, preset, model}
```
- `LlmRequest`: `purpose`(chat/jarvis/observe/observe_speak/observe_lookup/notification/memory),
  `messages`(이미지는 JPEG 바이트+경로로 보관, 와이어 변환은 어댑터가), `tools`, `temperature`,
  `max_tokens_hint`(로컬의 동적 산정값), `json_schema`, `stream`, 로컬 힌트 `id_slot`·`lora_off`·
  `grammar`·`enable_thinking`·`stop`. 어댑터는 자기 capabilities에 없는 힌트를 조용히 버린다.
- `LlmResult`: `content`, `tool_calls`(OpenAI 형식 dict 리스트), `finish_reason`, `usage`(prompt/
  completion 토큰, 없으면 None), `raw_message`(자비스 루프의 assistant 재구성용 최소 필드).
- `Delta`: `("content", str)` \| `("tool_calls", [..조립 완료..])` \| `("finish", reason)`.
- `llm_handler.py`의 공개 함수(`generate_llm_response`·`generate_chat_response_stream`·
  `stream_plain_response`·`run_jarvis_turn`·`stream_jarvis_turn`·`check_llm_backend_status`·
  `warmup_llm`·`measure_prompt_tokens` 경유 `context_guard`)는 **시그니처를 유지**하고 내부에서
  `registry.active()`를 부른다. 호출부 11곳은 수정하지 않는다.
- `llama_local.py`는 코드 이동만이며, 로컬 모드 페이로드가 이전과 바이트 단위로 같아야
  한다(골든 테스트).

### 4-2. 등록부
`registry.active()`는 `server_config.LLM.PROVIDER_MODE`를 보고 `LlamaLocalProvider` 또는
`OpenAICompatProvider(preset, base_url, model, key_getter)`를 돌려준다. 메인 서버는 기동 시 1회
만들고, 키는 매 요청 `secrets.get_api_key`로 읽는다.

## 5. OpenAI 호환 어댑터 매핑 규칙

| 항목 | 규칙 |
|---|---|
| 인증 | `Authorization: Bearer <키>`. 키 없음 → 호출 전에 `unauthorized` 오류(HTTP 안 침) |
| 빠지는 필드 | `id_slot`, `lora`, `grammar`, `chat_template_kwargs`, 모델 스페셜 `stop` 8개, 자비스 stop 토큰. `stop`은 아예 보내지 않는다 |
| `<pass>` | 문법 없이 홀드백(`segment_stream`)·`_scrub_pass`·`is_speak_pass` 3중으로 동작. 변경 없음 |
| 구조화 출력(관찰·lookup·기억) | `response_format: {type:"json_schema", json_schema:{name, schema, strict:true}}` → 400이면 프로세스 수명 플래그 후 `{type:"json_object"}` 재시도 → 그것도 400이면 플래그 후 시스템 프롬프트 끝에 "JSON 객체만 출력, 키: …" 지시를 붙여 재시도. 파서는 기존 그대로(JSON 본문만 본다) |
| 샘플링 | `temperature`·`top_p`·`presence_penalty`·`frequency_penalty`만. `top_k`·`min_p`·`repeat_penalty`는 보내지 않는다. `temperature=None`이면 용도별 기존 상수(채팅 `LLM.TEMPERATURE`, 관찰 `OBSERVE_TEMPERATURE`, 기억 0.2)를 항상 명시 |
| `max_tokens` | 용도별 상한 상수 `API_MAX_TOKENS = {chat:1024, jarvis:1024, observe:512, observe_speak:256, observe_lookup:128, notification:512, memory:1024}`. 로컬 동적 산정값과 상한 중 작은 값. 로컬 모드 값은 불변 |
| 토큰 예산 | `count_tokens`는 None → 기존 휴리스틱(`memory.estimate_tokens`, 2.5자/토큰) 폴백. 컨텍스트 크기 = `api_context_tokens`. `HISTORY_BUDGET_RATIO` 그대로. `LLM_N_SLOTS` 곱은 로컬 전용 |
| 이미지 | `image_url` data URI 그대로(OpenAI·Gemini·OpenRouter 공통) |
| 스트리밍 | 기존 SSE 리더 재사용. `[DONE]` 없이 연결이 닫혀도 `finish_reason`을 받았으면 정상 종료. `usage`(`stream_options.include_usage` 요청 시)를 읽어 LLM 로그에 한 줄 남긴다 |
| 취소 | 로컬의 소켓 fd 강제 절단은 API에도 그대로 쓴다(requests 응답이면 동일하게 동작) — 별도 분기 없음 |
| 직렬화 | `model_lock`은 로컬 전용. API는 락을 잡지 않는다(채팅·기억 추출 동시 진행 가능) |
| 타임아웃 | 연결 10s, 읽기 60s(스트리밍은 델타 간 60s). 관찰·lookup·발화의 기존 예산(30/14/15·30s)은 그대로 |
| 오류 | 401/403 → `unauthorized`, 램프 error + 클라 안내 "API 키를 확인하세요". 429 → 지수 백오프(1s·3s) 2회 재시도. 5xx·타임아웃 → 1회 재시도. 404(모델) → 연결 테스트에서 미리 잡고, 런타임엔 안내 후 실패 |
| 프롬프트 | API 모드에서는 "데이터셋과 바이트 일치" 제약이 없다. 1차에서는 프롬프트 상수를 그대로 쓰되, `DEFAULT_SAY`/`TOOL_SAY` 보충(빈 content 대응)은 유지해도 무해하므로 그대로 둔다 |

## 6. Supervisor·기동·상태

- `llm_provider_mode=api`: `_start_llm` 건너뜀, `procs["llm"]` 미생성, LLM 포트 확보·llama.cpp
  필수 파일 점검(`essential_check`의 llama.cpp 항목)·`warmup_llm` 건너뜀. `LLAMA_SERVER_URL`·
  `LLAMA_SERVER_MODEL`·`LLAMA_API_KEY` env는 주입하지 않는다.
- **ASR 의존 절단**: `_start_asr`이 `self.llm_backend_decision`을 물려받지 않고, 없으면 ASR
  설정(`ASR_GPU_INDEX`, `LLM.BACKEND` 설정값)으로 `backend_select.decide`를 직접 호출해 자기
  결정을 만든다. 로컬 모드에서는 기존대로 LLM 결정을 재사용한다(동작 불변).
- **LLM 램프**: API 모드의 `supervisor_health`는 프로세스 대신 `GET {base_url}/models`를
  기동 시 1회 + 60초마다 확인한다. 200 → `running`, 401/403 → `error`(hint "API 키 확인"),
  그 외 → `error`(hint 상태 코드). 키 미설정이면 HTTP 없이 `error`(hint "API 키 미설정").
  메인 서버는 401을 `LLMUnauthorized`로 던져 로그·클라 오류 문구로 알리고, 램프는 관리 서버의
  60초 프로브가 반영한다.
- `llm_backend` 스냅샷 필드는 `{active:"api", label:"API · openai · gpt-4.1", reason:null}`로
  재해석한다. UI의 `#st-llm-backend`가 그대로 표시한다.
- 메인 서버 `wait_for_services`·WS 접속 게이트는 `check_llm_backend_status` → 프로바이더
  `health()`를 본다. API 모드는 즉시 ready.
- 재시작 정책은 유지(설정 적용 = 메인 서버 재시작). 확인창 문구만 API 모드에서 "API 모드는
  모델 로딩이 없어 재시작이 빠릅니다"로 바꾼다. 키 저장·삭제는 재시작 없음.
- 컨셉 자동 생성(`concept_gen.py`)은 API 모드에서 비활성화하고 "로컬 모드에서만 지원(4차에서
  API화)" 안내를 띄운다. 라우트는 409 + 메시지.
- `gpu_roles.role_requests`에 `provider_mode` 인자를 추가해 API 모드에서는 LLM 태그를 내지
  않는다.

## 7. 관리 UI(`Ui/web`)

### 7-1. 모니터링 상단(`js/tabs/monitoring.js`)
버튼 줄 오른쪽 끝에 세그먼트 토글 `[로컬] [API]`(`#mon-mode-local`/`#mon-mode-api`). **강조는 LLM 탭
화면이 보여주는 모드(폼 모드)를 따른다** — 전환 저장이 400(모델 ID 없음)으로 거부돼도 LLM 탭은 API
화면이므로 토글도 API로 보이고, 저장 모드와 다르면 버튼에 "(미적용)"이 붙는다(설정 적용 뒤 사라짐).
TTS/필터 탭의 안내 문구도 같은 폼 모드를 따르며 저장 전이면 "(아직 적용 전)"을 앞에 붙인다(2026-09-10
사용자 피드백: 저장 모드를 따르면 탭마다 다른 모드가 보여 혼란). 다른 쪽 클릭 → 확인창:
> API 모드는 그래픽카드 메모리가 부족할 때 외부 LLM 서비스(OpenAI·Gemini 등)를 쓰는 모드입니다.
> TTS·감정분석·음성인식은 계속 이 PC에서 돌아갑니다. 전환하면 서버가 재시작됩니다.
> (관찰 발화가 켜져 있으면 추가) API 모드에서는 화면 관찰이 이미지 비용을 계속 발생시킵니다.
> 클라이언트의 리얼톡 설정과 서버의 시간당 발화 상한을 확인하세요.

확인 → `PUT /api/config {llm_provider_mode}`(dirty 상태면 확인창에 "미적용 변경이 함께
저장됩니다." 문구 추가) → 재시작. API 키가 없어도 전환은 허용하고 램프가 error·hint로 LLM
탭을 가리킨다. 단 **모델 ID는 필수**다 — 서버가 모델 없는 API 전환을 400으로 거부하므로 순서는
"LLM 탭에서 서비스·키·모델을 먼저 설정한 뒤 모니터링 탭에서 API로 전환합니다(모델이 없으면 전환이
거부됩니다)". 확인창에도 이 문구를 한 줄 넣는다.

### 7-2. LLM 탭(`js/tabs/llm.js` + 신규 `js/tabs/llm/api_view.js`)
모드에 따라 카드 집합을 통째로 교체한다. 로컬 화면은 현행 그대로. API 화면:
- **연결** 카드: 프리셋 드롭다운, base_url 입력(프리셋 선택 시 자동 채움·`custom`만 필수),
  API 키 password 입력(저장된 키는 `••••abcd` 힌트 + 저장·삭제 버튼, `PUT/DELETE /api/llm/api-key`
  즉시 반영, 설정 적용과 무관), **연결 테스트** 버튼(`POST /api/llm/test {preset, base_url}` →
  관리 서버가 `GET /models` 호출 → 성공 시 모델 드롭다운 채움 + "연결됨 · 모델 N개", 실패 시
  상태 코드·원인 표시).
- **모델** 카드: 모델 드롭다운(목록 결과 + 직접 입력 허용), 컨텍스트 크기 숫자(기본 32000),
  안내 두 줄 "컨텍스트 크기의 70%가 대화 히스토리 예산입니다. 클수록 요청당 토큰(비용)이
  늘어납니다." / "도구 호출 안정성을 위해 소형 모델보다 Claude Haiku 4.5·GPT-4.1 mini급 이상을
  권장합니다".
- **생성 파라미터** 카드: temperature·top_p·presence·frequency만(같은 DB 컬럼 재사용).
- GPU 카드·백엔드·분할·LoRA·MTP·SWA·캐시 양자화·CPU 스레드는 렌더링하지 않는다.
- `collectConfig`는 순수 함수 유지. 두 화면의 값은 다른 컬럼이라 왔다 갔다 해도 보존된다.
- 모드 전환은 서버 재시작 후 `status`의 `llm_backend.active`로 UI가 감지해 화면을 바꾼다.

### 7-3. 기타
- 그래픽카드 카드: API 모드에서 LLM 태그 제외(서버 `gpu_roles`).
- TTS/필터/RAG 탭 상단 안내(API 모드일 때만): "LLM은 외부 API를 쓰지만 TTS·감정분석·음성인식은
  이 PC에서 돌아갑니다. 그래픽카드 메모리가 부족하면 CPU 모드나 끄기를 선택하세요."
- 컨셉 생성 버튼: API 모드에서 비활성 + 툴팁.

## 8. 오류·경계 사례
- 키 파일 손상·복호화 실패: None으로 취급, 램프 error(hint "API 키 재입력 필요"), 경고 1회.
- 프리셋 변경 후 키 미저장: 램프 error, LLM 탭 힌트 "이 프리셋의 키가 없습니다".
- `custom`에 base_url 없음: 설정 적용 시 `config_service` 검증 훅이 거부(기존 TTS 참조음성
  검증과 같은 자리).
- 모델 ID 빈 값: 검증 훅 거부.
- 네트워크 단절 중 채팅: 재시도 후 실패 → 클라에 기존 오류 메시지 경로("응답 생성 실패")로
  전달, 램프 down. 60초 폴링이 복구를 감지한다.
- 로컬 → API 전환 후 LoRA 드롭다운 값 등 로컬 설정은 그대로 남는다. API → 로컬 복귀 시 모델
  파일이 없으면 기존 로컬 기동 실패 진단이 그대로 뜬다.

## 9. 테스트
- **회귀 0**: 이동 후 기존 2099개 통과. `llama_local` 페이로드 골든 테스트(채팅·자비스·관찰·
  선톡·기억 5종의 요청 dict가 이전과 동일).
- **어댑터**: 빠지는 필드, `response_format` 변환·폴백 사다리(400 → json_object → 프롬프트),
  `max_tokens` 클램프, `stop` 미전송, temperature 명시, SSE `[DONE]` 유무, `usage` 파싱,
  401/429/5xx 처리·재시도 횟수, 키 없음 시 HTTP 미호출.
- **secrets**: DPAPI 왕복(Windows), 리눅스 권한 600, 손상 파일 None, 스냅샷 마스킹·`api_key_set`,
  로그 마스킹.
- **설정 배관**: `DB_TO_APPLY`↔`SAVE_COLUMNS`↔`snapshot`↔`_apply` 라운드트립 가드에 새 컬럼 포함,
  마이그레이션 기본값 `local`.
- **Supervisor**: API 모드에서 `procs["llm"]` 미생성·포트 미확보·워밍업 미호출, ASR 독자
  결정으로 기동, 램프 전이(ok/unauthorized/down), `gpu_roles` LLM 태그 제외.
- **라우트**: `/api/llm/test`(성공·401·연결 실패), `/api/llm/api-key` PUT/DELETE, `/api/llm/presets`.
- **UI**: JS 자동 테스트는 없다. `collectConfig` 순수성은 서버 라운드트립 가드로 대신한다.

## 10. 수동 실측 체크리스트(사용자, 실제 키 필요)
1. 로컬 모드 그대로 기동 → 채팅·자비스 1회 정상(회귀 확인).
2. LLM 탭에서 서비스·키·모델을 먼저 설정한 뒤 모니터링 탭에서 API로 전환합니다(모델이 없으면
   전환이 거부됩니다) — 모델 없이 토글하면 400 안내를 확인하고, 프리셋 선택·키 저장·연결 테스트
   → 모델 목록 → 모델 선택·설정 적용까지 마친다.
3. 모니터링에서 API 전환 → 확인창 문구(모델 ID 선행 안내 포함) → 재시작 → 램프 running, 라벨
   "API · <preset> · <model>"(키를 지운 채 전환하면 램프 error(키 없음) + 힌트).
4. 채팅 스트리밍(문장 단위 TTS 재생), 자비스 도구 3종(볼륨·타이머·웹 검색) 호출·확인 팝업.
5. 선톡(관찰 1틱)·알림 반응·기억 추출 로그 확인(`usage` 한 줄).
6. 잘못된 키로 교체 → 램프 error + 클라 안내. 원복 → 복구.
7. 그래픽카드 카드에 LLM 태그 없음, TTS/필터 탭 안내 문구 표시.
8. 로컬로 복귀 → 이전 모델·GPU·LoRA 설정 그대로 기동.

## 11. 구현 결과(2026-09-10)

- **브랜치**: `feature/llm-api-mode`
- **커밋 범위**(`git log --oneline main..HEAD`, 오래된 순):
  1. `c5ed035` feat(config): LLM 프로바이더 모드(local/api)·API 설정 키 5종 + 컨텍스트 헬퍼(스펙 2026-09-10 §3-1)
  2. `3e0bbf1` feat(db): serverSettings에 llm_provider_mode·api_* 컬럼 5종(기본 local) + save_command
  3. `5ff15cb` feat(runtime): API 키 암호화 저장소 secrets.py(DPAPI/600, 프리셋별, mtime 캐시)
  4. `114b657` feat(providers): LlmProvider 인터페이스·프리셋 표·registry + 로컬/OpenAI 호환 골격
  5. `171fbd3` fix(runtime): secrets.py 저장 실패 시 캐시 오염 방지·DPAPI 오류 코드 idiom·경고 메시지별 1회
  6. `c7a1d5c` refactor(llm): 프로바이더 시임 — URL·헤더·모델명·변환·재시도·헬스를 registry 경유(로컬 동작 불변, purpose 전달)
  7. `4cb211a` fix(llm): _post_checked 오류 응답 즉시 종료·취소 인지 백오프·usage 로그 API 모드 한정 + 게이트웨이 직접 테스트
  8. `9e24511` feat(server): API 모드에서 WS 게이트·워밍업·토크나이저 로드 생략
  9. `251e12a` feat(gpu): API 모드에서는 그래픽카드 카드에 LLM 용도 태그를 내지 않는다
  10. `e9b8411` feat(providers): OpenAI 호환 어댑터 — 로컬 필드 제거·response_format 사다리·max_tokens 상한·샘플링 명시·GET /models 헬스
  11. `74ef42a` feat(supervisor): API 모드 기동(llama-server 미기동·포트/env 생략·키 유무 램프) + ASR 독자 백엔드 결정
  12. `6db1c73` feat(supervisor): API 모드 llm 램프 — 60초마다 GET /models 도달성(ok/unauthorized/down)
  13. `bd2a1c0` fix(providers): OpenAI 어댑터 재시도를 오류 본문(param/code)으로 분기 — 스키마 사다리 오발동 방지·추론 모델 프로필(max_completion_tokens·샘플링 생략)·인스턴스 상태
  14. `c02faf6` feat(manager): /api/llm/{presets,api-key,test} + API 설정 검증 + 스냅샷 키 마스킹 + 컨셉 생성 API 모드 409
  15. `818de26` feat(ui): LLM 탭 API 화면(연결·모델·생성 파라미터) + 로컬/API 뷰 전환
  16. `3a6b92e` feat(ui): 모니터링 로컬/API 토글·전환 확인창·API 모드 안내 문구·재시작 문구 분기
  17. `b4a6982` fix(api-mode): 검토 후속 정리 — 키 제어문자 거부·API 모드 정지 시 LLM 포트 보존·오류 본문 파서 보강·컨텍스트 헬퍼 가드·저장 후 status 발행 등
  18. `e1c588b` fix(ui): 모드 전환 실패 뒤 로컬 화면 복귀 가능(저장 모드로 되돌리기는 확인 없이)·재시작 중 토글 무시·API 안내 초기 표시·문구
  19. `4ef17b0` docs: API 모드 README 절 + 스펙 문구 보정·구현 결과 기록 + 클라이언트 status 재조회 우회 제거
  20. `f9aee7c` fix(api-mode): 최종 리뷰 반영 — 스트리밍 경로 재시도 훅·401 시 기억 추출 배치 보존·API 컨텍스트 기본 32000·키 없으면 호출 전 차단·API 타임아웃(10,60)·컨셉 버튼 비활성·문서
- **테스트**: 전체 스위트(`venv\Scripts\python.exe -m pytest -q`) — 2209 passed, 1 skipped.
- **검토 반영으로 계획보다 추가된 것**(1차 계획에 없던 항목):
  - 오류 본문(param/code) 기반 재시도 사다리 — `response_format` 스키마 사다리가 무관한 400에
    오발동하지 않도록 분기.
  - 추론 모델 프로필 — `max_completion_tokens` 사용, 샘플링 파라미터 생략.
  - 인스턴스 단위 사다리 상태(프로세스 전역 플래그가 아니라 프로바이더 인스턴스에 귀속).
  - API 키 제어문자 거부(저장 시 입력 검증).
  - API 모드에서 정지해도 LLM 포트는 보존(재시작 시 포트 재확보 경합 방지).
  - `put_config`가 재시작을 부르지 않는 저장에서도 status를 직접 발행(`ctx.supervisor._publish()`) —
    이 덕분에 클라이언트의 `/api/state` 재조회 우회(`refreshStatusSnapshot`)가 불필요해져 제거.
  - conftest의 secrets 격리(테스트 간 DPAPI/키 파일 오염 방지).
  - `_post_checked`가 오류 응답을 즉시 닫고, 백오프가 취소를 인지하도록 보강.
  - `LlmProvider.requires_key()` — API 프로바이더는 키가 없으면 HTTP를 치지 않고 `LLMUnauthorized`.
  - 채팅·자비스 스트리밍도 `_stream_llm_sse_deltas_with_retry`를 거치면서 `cancel`이 SSE 리더까지
    전달된다 — 로컬 모드에서도 취소가 다음 델타 경계가 아니라 즉시 소켓을 끊는다(관찰·알림 경로가
    이미 하던 방식; 소비자는 취소 뒤의 부분 메시지를 버리므로 안전). 로컬 "바이트 동일" 원칙의
    유일한 의도적 예외.
  - 기억 추출 워커는 `LLMUnauthorized`를 환경 실패로 보고 배치 실패 카운터를 올리지 않는다.
- **남은 것**: §10 수동 실측 체크리스트는 실제 키가 있는 사용자 몫으로 남는다. 헤드리스 브라우저
  UI 점검 42/42는 구현자가 마쳤으나, 실제 API 키를 쓰는 서버 사이드 E2E(§10의 1~8항목)는
  아직 수행되지 않았다.
