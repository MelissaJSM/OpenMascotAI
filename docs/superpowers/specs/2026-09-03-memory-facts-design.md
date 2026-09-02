# 대화 기억 개편 — 항목별 사실 기억(memoryFacts) 설계 (2026-09-03)

## 1. 배경과 목표

현재 대화 기억은 `Core/ai/memory.py`의 두 층으로 이루어진다.

1. **토큰 예산 윈도우**: 매 턴 `logs`에서 `window_start_log_id` 이후의 (user, assistant) 쌍을
   전부 히스토리로 넣는다. 예산은 컨텍스트의 70%(`HISTORY_BUDGET_RATIO`, 12288 기준 약
   8,600토큰)이고, 넘치면 오래된 쌍부터 잘라 절반까지 줄인 뒤 경계를 DB에 저장한다.
2. **롤링 요약**: 밀려난 쌍을 턴 종료 2초 뒤 백그라운드(`Core/server/summary_worker.py`)에서
   "기존 요약 + 새 대화 → 새 불릿 요약(600토큰 이하)"으로 통째로 다시 쓴다. 이 요약 하나가
   system 프롬프트의 `[과거 대화 요약]`으로 들어간다.

2026-09-03 분석에서 확인한 문제는 다음과 같다.

- **관찰·알림 발화가 유저 발화로 둔갑한다.** 관찰(`observe.py`)·알림(`notification.py`)이 먼저
  건넨 말은 user 칸에 `System:BackgroundEvent`를 넣어 기록되는데, 서버 프롬프트는 이를 거르지
  않는다(클라 로그 창의 `ChatLogFilter`만 거른다). 실 DB(2026-09-03) 18쌍 중 다수가 이
  형태라, 모델은 "사용자가 System:BackgroundEvent라고 말했고 내가 답했다"는 가짜 대화를 매 턴
  보고 있고, 요약에도 그대로 흘러든다.
- **장기기억이 600토큰 요약 한 덩어리뿐이다.** 갱신마다 통째로 다시 쓰므로 오래된 사실이 조용히
  사라지고, 무엇을 잊었는지 알 수 없다. 사용자가 보거나 고칠 UI가 없다.
- **실제로 한 번도 작동한 적이 없다.** 실 DB의 요약은 비어 있고 경계는 0이다. 로그 초기화가
  요약까지 지우는데, 윈도우가 넘칠 만큼 대화가 쌓이기 전에 초기화되어 왔다.
- **시간 감각이 없다.** 로그에 시각이 있지만 프롬프트에는 들어가지 않는다.
- **요약 검증이 계속 탈락하면 영원히 진행이 막힌다.** 같은 20쌍 청크를 매 턴 다시 시도할 뿐
  건너뛰기·축소가 없다.

목표: 사용자에 관한 사실을 **항목 단위로 오래·정확히** 기억하고, **무엇을 기억하는지 사용자가
보고 고칠 수 있으며**, 클라이언트 로그 창의 삭제 동작과 **예측 가능하게 연결**되는 구조로
바꾼다. 롤링 요약은 제거한다.

성공 기준

- 대화 5턴 뒤 관리 UI 기억 탭에 사실이 항목으로 나타난다(윈도우 안이면 "숨김" 상태).
- 로그 행을 지우면 그 로그에서 나온 사실이 사라지고, 로그 전체 삭제 뒤에도 직접 작성한 사실은 남는다.
- 로그 초기화 뒤 새 대화에서 캐릭터가 이전 사실(예: 반려동물 이름)을 언급한다.
- 평상시 턴에서 system 프롬프트가 바뀌지 않아 KV 캐시 프리픽스 재사용이 지금과 같다.
- 서버 pytest 전량 통과, 클라이언트 변경 없음.

## 2. 확정 결정 사항

| 결정 | 선택 | 근거 |
|---|---|---|
| 개선 방향 | 사실을 오래·정확히 기억 | 사용자 결정 2026-09-03. 임베딩 검색은 범위 밖 |
| 기억 관리 | 관리 UI에서 보기·수정·삭제·추가 | 불투명함 해소. 사용자 결정 |
| 롤링 요약 | 사실 기억으로 대체(삭제) | 백그라운드 LLM 호출 한 종류, 기억이 한 곳에만 |
| 추출 방식 | 기존 목록 + 새 대화 → `add/update/delete` 패치(JSON 스키마 강제) | 통째 재작성 유실을 구조적으로 차단 |
| 추출 시점 | 턴 종료 2초 뒤, chat 도착 시 양보(기존 워커 자리) | 검증된 양보 경로 재사용. 윈도우 오버플로를 기다리지 않음 |
| 프롬프트 노출 | 출처 로그가 전부 윈도우 밖인 사실만(직접 작성은 항상) | 매 턴 system 불변 → KV 캐시 유지. 원문이 윈도우에 있으면 중복 |
| 행 삭제 연결 | 그 로그를 출처로 가진 `extracted` 사실 삭제 | 덜 지우는 쪽보다 더 지우는 쪽이 안전 |
| 전체 삭제 연결 | `extracted` 사실만 삭제, `user` 사실 유지 | 사용자 결정. "로그에서 나온 기억은 로그와 함께 사라진다" |
| 직접 작성·편집 사실 | 로그 삭제에 면역, 모델이 삭제 불가 | 사용자가 쓴 것은 사용자만 지운다 |
| 관찰·알림 쌍 | 히스토리에서 user 칸을 고정 문구로 치환, 추출 대상에서 제외 | 흐름 유지 + 가짜 유저 발화 제거 |
| 설정 이름 | `memory_summary_enable` → `memory_enable`(값 복사) | 요약이 사라지므로 이름 정정 |
| 관찰·알림 프롬프트에 사실 주입 | 이번 범위 밖 | 후속 후보 |

## 3. 데이터 모델 (`Core/db/sql_schema.py`)

### 3-1. 새 테이블

```python
"memoryFacts": {
    "columns": {
        "id": "INTEGER PRIMARY KEY AUTOINCREMENT",
        "content": "TEXT NOT NULL",                 # 한 줄, MEMORY_FACT_MAX_CHARS(120) 이하
        "category": "TEXT NOT NULL DEFAULT 'other'",# profile|preference|relationship|plan|event|other
        "origin": "TEXT NOT NULL DEFAULT 'extracted'",  # extracted | user
        "created_at": "TEXT",
        "updated_at": "TEXT",
    },
},
"memoryFactSources": {
    "columns": {
        "fact_id": "INTEGER NOT NULL",
        "log_id": "INTEGER NOT NULL",
    },
},
```

`memoryFactSources`는 `(fact_id, log_id)` 조합이 유일해야 한다. 컬럼 딕셔너리만으로 복합 PK를
만들 수 없으므로 `ensure_schema`가 테이블 생성 뒤 `CREATE UNIQUE INDEX IF NOT EXISTS
idx_memoryFactSources ON memoryFactSources(fact_id, log_id)`를 실행한다(멱등). 외래키 제약은
쓰지 않는다(SQLite는 연결마다 PRAGMA가 필요) — 정리는 삭제 메서드가 명시적으로 한다.

분류 키와 UI 라벨: `profile`=인적사항, `preference`=취향, `relationship`=관계, `plan`=약속·일정,
`event`=사건, `other`=기타. 순서도 이 순서다(프롬프트·UI 공통).

### 3-2. `memoryState` 변경

| 컬럼 | 변경 |
|---|---|
| `window_start_log_id` | 유지 |
| `summary` | 이관 후 DROP |
| `last_summary_log_id` | DROP |
| `last_fact_log_id` | 추가 `INTEGER DEFAULT 0` — 추출 워터마크(이 id까지 추출 검토 완료) |
| `updated_at` | 유지 |

시드: `INSERT OR IGNORE INTO memoryState (id, window_start_log_id, last_fact_log_id) VALUES (1, 0, 0)`.

### 3-3. `serverSettings` 변경

`memory_enable INTEGER DEFAULT 1` 추가, `memory_summary_enable`은 `REMOVED_COLUMNS`에 넣는다.

### 3-4. 마이그레이션 (`ensure_schema` 특례, 순정 모드 제거 선례와 같은 방식)

기존 컬럼이 `PRAGMA table_info`에 보일 때만 1회 실행하고, DROP은 그 뒤에 한다.

1. `serverSettings.memory_summary_enable`이 있으면 `UPDATE serverSettings SET memory_enable =
   memory_summary_enable WHERE id = 1` (ADD COLUMN 직후, DROP 전).
2. `memoryState.summary`가 있고 비어 있지 않으면 `'- '`로 시작하는 줄마다 `memoryFacts`에
   `(content=불릿 본문, category='other', origin='extracted')`로 삽입한다(출처 없음). 불릿이 아닌
   줄은 버린다. 이관 건수를 report `migrated`에 남긴다.
3. 이후 `REMOVED_COLUMNS`가 두 컬럼을 떨어뜨린다.

`db_backup._REQUIRED_TABLES`는 그대로 둔다(구 백업 호환). 가져오기 뒤 `ensure_schema`가 새
테이블을 만들고 위 이관도 수행한다.

## 4. 기억 모듈 (`Core/ai/memory.py`)

DB·토크나이저·LLM 호출은 지금처럼 인자로 주입한다. 요약 관련 심볼(`SUMMARY_SYSTEM_PROMPT`,
`SUMMARY_MAX_PAIRS`, `build_summary_messages`, `validate_summary`, `run_pending_summary`,
`_summary_lock`)은 삭제한다.

### 4-1. 상수

```python
BACKGROUND_EVENT_USER = "System:BackgroundEvent"   # observe/notification의 record_log가 이 상수를 쓴다
BACKGROUND_EVENT_NOTE = "(사용자 발화 없음 — 캐릭터가 먼저 건넨 말)"
FACT_CATEGORIES = ("profile", "preference", "relationship", "plan", "event", "other")
FACT_CATEGORY_LABELS = {"profile": "인적사항", "preference": "취향", "relationship": "관계",
                        "plan": "약속·일정", "event": "사건", "other": "기타"}
```

`server_config.LLM`의 코드 상수(UI 미노출): `MEMORY_EXTRACT_MAX_PAIRS = 10`,
`MEMORY_FACT_MAX_CHARS = 120`, `MEMORY_FACTS_MAX_COUNT = 80`, `MEMORY_PROMPT_MAX_TOKENS = 1500`,
`MEMORY_EXTRACT_MAX_TOKENS = 1024`, `MEMORY_BATCH_MAX_FAILURES = 3`. `SUMMARY_MAX_TOKENS`는 삭제.
`HISTORY_BUDGET_RATIO`는 유지.

### 4-2. 히스토리 뷰

- `pairs_to_messages(pairs)`: user가 `BACKGROUND_EVENT_USER`와 정확히 같으면 user content를
  `BACKGROUND_EVENT_NOTE`로 바꾼다. assistant는 지금처럼 `strip_tool_summary`를 거친다.
- `_pair_tokens`도 치환된 문구로 센다(예산과 전송 내용 일치).
- `trim_window`, `strip_tool_summary`, `estimate_tokens`는 불변.

### 4-3. 프롬프트 노출 사실 선택과 블록 조립

```python
def select_visible_facts(facts, window_start_log_id) -> list
```

`facts`는 `db.fetch_facts()`(출처 id 목록 포함)의 전체 목록. 보이는 조건은 셋 중 하나:
`origin == "user"`, 출처가 없음, 모든 출처 `log_id <= window_start_log_id`. 정렬은 분류 순서 →
id 오름차순.

```python
def format_memory_block(facts, tokenizer, max_tokens) -> str
```

```
[기억하고 있는 사실]
이전 대화에서 알게 된 사실입니다. 자연스럽게 참고하되, 목록을 읽어주듯 나열하지 마십시오.
- (인적사항) 사용자는 서울에 산다
- (약속·일정) 2026-09-09 병원 예약이 있다
```

전체가 `max_tokens`를 넘으면 `updated_at`이 오래된 것부터 뺀 뒤 다시 정렬하고 경고 로그를
남긴다. 사실이 없으면 빈 문자열.

```python
def fetch_chat_context(db, tokenizer, context_tokens) -> (messages, memory_block)
```

지금과 같은 트리밍·경계 저장을 하고, `MEMORY_ENABLE`이 꺼져 있으면 `memory_block`은 빈
문자열이다. 트리밍으로 경계가 전진한 **그 턴의** `window_start_log_id`(새 값)로 가시성을 판단한다.
예외: 추출의 update/delete가 현재 노출 중인 extracted 사실을 바꾸면(update는 윈도우 안 출처가 붙어
숨김으로 전환) 다음 턴 system이 1회 바뀐다 — 트리밍과 같은 빈도의 의도된 변화.

### 4-4. 추출 프롬프트와 스키마

```python
EXTRACT_JSON_SCHEMA = {
  "type": "object",
  "properties": {
    "add":    {"type": "array", "items": {"type": "object",
               "properties": {"content": {"type": "string"},
                              "category": {"type": "string", "enum": list(FACT_CATEGORIES)}},
               "required": ["content", "category"], "additionalProperties": False}},
    "update": {"type": "array", "items": {"type": "object",
               "properties": {"id": {"type": "integer"}, "content": {"type": "string"}},
               "required": ["id", "content"], "additionalProperties": False}},
    "delete": {"type": "array", "items": {"type": "integer"}},
  },
  "required": ["add", "update", "delete"], "additionalProperties": False,
}
```

`build_extract_messages(facts, pairs) -> messages` (system + user 1개씩)

system(요지, 구현 시 문구 다듬기 가능):

```
[시스템: 대화 기억 추출 엔진]
당신은 캐릭터 자아를 버리고 대화에서 오래 기억할 사실만 골라내는 엔진입니다.
[규칙]
1. 사용자의 인적 사항, 취향, 관계(가족·친구·반려동물), 약속·일정, 중요한 사건만 기억합니다.
   인사·잡담·일회성 감상·캐릭터의 말은 기억하지 않습니다.
2. 각 사실은 3인칭 한 문장(120자 이하)으로 씁니다. "사용자는 …" 형태.
3. 시점이 중요한 사실(약속·일정·사건)은 그 대화의 날짜를 기준으로 절대 날짜(YYYY-MM-DD)를 내용에
   포함합니다. "내일"·"다음주" 같은 상대 표현은 절대 날짜로 바꿉니다.
4. [현재 기억 목록]과 겹치면 add하지 말고, 바뀐 내용이면 그 id로 update합니다. 더는 사실이 아니게 된
   항목은 delete합니다. 단, 표시가 [직접 작성]인 항목은 update·delete 모두 하지 마십시오.
   [사용자가 직접 남긴 기억]에 이미 있는 내용은 add하지 않습니다.
5. 기억 목록이 상한에 가까우면 비슷한 항목을 update로 합치고 사소한 항목을 delete하십시오.
6. 새로 기억할 것이 없으면 세 배열을 모두 비워 둡니다.
```

user:

```
[현재 기억 목록] (N/80건)
#12 (인적사항) 사용자는 서울에 산다
#15 (약속·일정) [직접 작성] 2026-09-09 병원 예약이 있다
(없으면 "(없음)")

[새 대화]
--- 2026-09-02 ---
user: …
assistant: …
--- 2026-09-03 ---
user: …
assistant: …
```

날짜 구분선은 `userTime`의 날짜 부분이 바뀔 때만 넣는다. assistant는 `strip_tool_summary`를
거친다. 관찰·알림 쌍은 애초에 배치에 들어오지 않는다(4-5).

### 4-5. 패치 검증·적용

```python
def sanitize_fact_content(text, max_chars) -> str | None
def validate_patch(raw: dict, facts: list, max_count: int, max_chars: int) -> Patch   # 정제된 add/update/delete
```

- content: 공백·개행을 한 칸으로 접고 strip, `max_chars` 초과는 자름. 빈 문자열,
  `_DIALOG_REMNANT_PATTERN` 일치, `TOOL_SUMMARY_PREFIX`/`CANCELLED_MARKER_PREFIX`로 시작하면 버린다.
- category: `FACT_CATEGORIES` 밖이면 `other`.
- add: 기존 사실 또는 같은 패치 안의 다른 add와 content가 정확히 같으면 건너뛴다. 적용 후 총 건수가
  `max_count`를 넘는 add는 버리고 경고 로그(모델에게는 프롬프트 규칙 5로 병합을 유도).
- update: 없는 id는 무시. `user` 사실은 update·delete 모두 무시한다(user-note 스펙).
- delete: 없는 id는 무시. `origin == "user"`는 무시하고 경고 로그.

```python
def run_pending_extraction(db, llm_call) -> bool
```

1. `MEMORY_ENABLE`이 꺼져 있으면 False. `_extract_lock`(non-blocking)을 못 잡으면 False.
2. `state = db.fetch_memory_state()`; `rows = db.fetch_logs_for_extraction(state["last_fact_log_id"],
   MEMORY_EXTRACT_MAX_PAIRS)` — `id > 워터마크`인 행을 **관찰·알림 행 포함** 오래된 순으로 최대
   N개(빈 assistant 행은 제외). 비면 False.
3. `pairs = [r for r in rows if r["user"] != BACKGROUND_EVENT_USER]`. 비면 워터마크만
   `rows[-1]["id"]`로 전진하고 False(LLM 호출 없음).
4. `facts = db.fetch_facts()`; `messages = build_extract_messages(facts, pairs)`;
   `raw = llm_call(messages)`.
   - `llm_call`은 취소(양보) 시 `None`을 돌려준다 → 상태 불변, 실패 카운트 없이 False.
   - 예외 또는 JSON 파싱 실패 → 배치 키(`rows[0]["id"]`)의 실패 카운터 +1. 카운터가
     `MEMORY_BATCH_MAX_FAILURES`에 도달하면 경고 로그 후 워터마크를 `rows[-1]["id"]`로 전진(건너뜀)하고
     카운터를 지운다. 그 전에는 False(다음 턴 재시도).
5. `patch = validate_patch(json.loads(raw), facts, MEMORY_FACTS_MAX_COUNT, MEMORY_FACT_MAX_CHARS)`;
   `db.apply_fact_patch(patch, source_log_ids=[p["id"] for p in pairs], watermark=rows[-1]["id"])`
   — 한 트랜잭션. 성공 시 True, 로그 `🧠 [기억 갱신] +a ~u -d (log id X까지)`.

실패 카운터는 프로세스 메모리(dict)에 둔다. 서버 재시작이면 0부터 다시 센다(무해).

## 5. 워커 (`Core/server/memory_worker.py`, `summary_worker.py` 대체)

동작은 `summary_worker`와 같다(2초 유예 타이머, `yield_to_chat`, 진행 중 취소 유지, 발화한 옛
타이머 동일성 가드). 바뀌는 것:

- 모듈·심볼 이름: `MEMORY_GRACE_SEC`, `schedule()`, `yield_to_chat()`.
- `_run`이 `memory.run_pending_extraction(db, llm_call)`을 부른다(토크나이저는 받지 않는다 — 추출 배치는
  건수 상한 `MEMORY_EXTRACT_MAX_PAIRS`로만 자른다).
  `llm_call = lambda messages: _call(messages)`로, `llm_handler.run_memory_request(messages,
  cancel=_yield)`를 감싸 `LLMCancelled`를 `None`으로 바꾼다.
- 게이트는 `MEMORY_ENABLE`.

호출부: `handlers/chat.py`의 `_start_summary_worker()` 세 곳(일반·스트리밍·자비스 종료)은
`memory_worker.schedule()`로, `ws_loop.py`의 `summary_worker.yield_to_chat()`은
`memory_worker.yield_to_chat()`으로 바뀐다.

## 6. LLM 호출과 프롬프트

### 6-1. `Core/ai/llm_handler.py`

- `SLOT_SUMMARY` → `SLOT_MEMORY = 1`(관찰과 공유, 값 불변).
- `run_summary_request` 삭제. 대신:

```python
def run_memory_request(messages, cancel=None) -> str:
    """기억 추출 전용 호출 — think 끔, temperature 0.2, JSON 스키마 강제, 응답 상한 MEMORY_EXTRACT_MAX_TOKENS."""
    return _execute_llm_request(messages, use_think=False, json_schema=memory.EXTRACT_JSON_SCHEMA,
                                temperature=0.2, id_slot=SLOT_MEMORY,
                                max_response_tokens=server_config.LLM.MEMORY_EXTRACT_MAX_TOKENS,
                                cancel=cancel)
```

`llm_handler`가 `memory`를 임포트해도 순환이 없다(`memory`는 `server_config`·`jarvis_tools`만
임포트한다). 임포트 방향은 그대로 `llm_handler → memory`.

- `generate_llm_response(..., summary="")`·`generate_chat_response_stream(..., summary="")`의
  인자를 `memory_block=""`로 바꾼다(호출부 `chat.py` 동시 수정; `memory`가 아닌 `memory_block`인 것은
  `memory` 모듈 이름을 가리지 않기 위해서다).

### 6-2. `Core/ai/llm_prompts.py`

`_build_chat_messages(user_input, history_log, emotion, has_image=False, memory_block="")`:
`[과거 대화 요약]` 주입을 `memory_block`(이미 4-3 형식으로 조립됨) 그대로 system 끝에 붙이는 것으로
바꾼다. `build_web_chat_messages`·`build_jarvis_chat_messages`도 같은 인자명. 그 외 불변.

### 6-3. `Core/server/handlers/chat.py`

`recent_logs, past_summary = memory.fetch_chat_context(...)` 두 곳의 변수명을 `memory_block`으로,
전달 인자를 `memory_block=`으로 바꾼다. 나머지 흐름 불변.

## 7. DB 메서드 (`Core/db/sql.py`)

기존 `fetch_memory_state`는 `window_start_log_id, last_fact_log_id`를 돌려준다(`_MEMORY_STATE_DEFAULT`
갱신). `update_memory_summary`·`fetch_logs_between`은 삭제. 추가:

| 메서드 | 동작 |
|---|---|
| `fetch_logs_for_extraction(after_id, limit)` | `id > ? AND assistant != ''` 오래된 순 `LIMIT ?`; 컬럼 `id, user, assistant, userTime` |
| `fetch_facts()` | 전체 사실 + 각 사실의 `sources`(log_id 오름차순 목록). id 오름차순 |
| `apply_fact_patch(patch, source_log_ids, watermark, expected_watermark=None)` | 한 트랜잭션: add(origin=extracted, 출처=source_log_ids 전부), update(content·updated_at; extracted면 출처에 source_log_ids 추가 — update 구문은 `origin='extracted'`로 제한되어 `user` 사실은 애초에 대상이 되지 않는다), delete(사실+출처), `last_fact_log_id = watermark`. 실패 시 롤백·False. `expected_watermark`가 주어지면 워터마크 갱신을 CAS(`WHERE last_fact_log_id = ?`)로 하고, LLM 호출 중 워터마크가 움직였으면(로그 전체 삭제의 0 리셋 등) 롤백·False — 호출부는 워터마크를 다시 읽어 바뀌었으면 실패로 세지 않고 패치만 폐기한다 |
| `advance_fact_watermark(log_id)` | 워터마크만 전진 |
| `insert_fact(content, category)` | origin=user, 출처 없음. 새 id 반환 |
| `update_fact(fact_id, content=None, category=None)` | 값 갱신 + `origin='user'` + 출처 전부 삭제. 없는 id면 False |
| `delete_fact(fact_id)` | 사실+출처 삭제 |
| `clear_facts(scope: str)` | `'extracted'` 또는 `'user'` origin만 삭제(범위 밖 -1, 전체 삭제 없음). 출처도 정리 |
| `delete_log(log_id)` (변경) | 한 트랜잭션: `DELETE FROM memoryFacts WHERE origin='extracted' AND id IN (SELECT fact_id FROM memoryFactSources WHERE log_id=?)` → `DELETE FROM memoryFactSources WHERE log_id=?` → 고아 출처 정리 → `DELETE FROM logs WHERE id=?` |
| `delete_all_logs()` (변경) | 한 트랜잭션: logs 전부 → `memoryFacts WHERE origin='extracted'` 전부 → `memoryFactSources` 전부 → `memoryState`를 `(window 0, last_fact 0)` |

`insert_fact`·`update_fact`는 관리 서버(웹 UI)가, 나머지는 메인 서버가 주로 쓴다. 두 프로세스가
같은 SQLite 파일을 짧은 트랜잭션으로 쓰는 것은 DB 브라우저 편집과 같은 기존 패턴이다.

## 8. 삭제 연결 규칙 (요약)

| 동작 | 진입점 | 로그 | `extracted` 사실 | `user` 사실 |
|---|---|---|---|---|
| 행 삭제 | 클라 우클릭 `log_delete`, 웹 DB 브라우저 행 삭제 | 그 행 | 그 행을 출처로 가진 것 삭제 | 유지(출처 항목만 제거) |
| 로그 전체 삭제 | 클라 `log_delete_all`, 웹 DB 탭 [대화 로그 초기화] | 전부 | 전부 삭제 | 유지 |
| 추출된 기억 초기화 / 직접 작성 항목 초기화 | 웹 기억 탭 버튼 2개(각 범위만; 메모·다른 범위 무관) | 불변 | 앞 버튼만 전부 삭제 | 뒤 버튼만 전부 삭제 |
| 사실 수정(웹) | 기억 탭 | 불변 | `user`로 전환, 출처 제거 | 갱신 |
| 모델 패치 | 추출 워커 | 불변 | add/update/delete | update·delete 모두 무시(사용자 메모 스펙 2026-09-03 user-note에서 잠금) |

클라이언트 코드는 변경하지 않는다. WS op 3종(`log_query`/`log_delete`/`log_delete_all`)의 응답
계약도 불변이다.

## 9. 관리 서버 API (`Core/manager/memory_service.py`, `Core/manager/routes/memory.py`)

라우트는 배선만, 규칙은 서비스가 담당한다(기존 `db_service`/`routes/db.py` 패턴). 실패는 500이
아니라 `ok=False` 리포트.

| 메서드·경로 | 본문 | 응답 |
|---|---|---|
| `GET /api/memory/facts` | — | `{ok, enabled, count, max, window_start_log_id, last_fact_log_id, facts:[{id, content, category, origin, sources:[...], visible, created_at, updated_at}]}` |
| `POST /api/memory/facts` | `{content, category}` | `{ok, id, error}` — 검증은 4-5의 `sanitize_fact_content`·분류 폴백을 재사용, 상한 초과면 거부 |
| `PUT /api/memory/facts/{id}` | `{content?, category?}` | `{ok, error}` |
| `DELETE /api/memory/facts/{id}` | — | `{ok, error}` |
| `POST /api/memory/clear` | `{scope}` — `"extracted"` 또는 `"user"` | `{ok, deleted, error, scope}` — 그 origin만 삭제. 범위 밖 값은 `ok=False`(아무것도 지우지 않음) |

`visible`은 `select_visible_facts(facts, window_start_log_id)`로 계산한다(메인 서버와 같은 함수).
메인 서버는 매 턴 DB를 다시 읽으므로 편집은 다음 턴부터 반영되며 재시작이 없다. 장기기억 토글만
`PUT /api/config`(재시작) 경로다.

DB 브라우저: `memoryFacts`·`memoryFactSources`는 조회만 된다. `_BROWSE_DELETE_GUIDE`에 두 테이블을
"[기억] 탭을 사용하세요"로 추가한다(`memoryState` 안내문은 main에서 이미 "요약" 언급이 없어 정정이 필요 없었다).

## 10. 웹 UI 기억 탭 (`Ui/web/js/tabs/memory.js`)

- `index.html`: nav 버튼 `data-tab="memory"` 라벨 "기억"을 캐릭터와 DB 사이에, `section#tab-memory`
  같은 위치에 추가. `main.js`의 `tabs`에 등록.
- 카드 1 "장기기억": 사용 여부 라디오(`mem-enable`, `collectConfig()`가 `MEMORY_ENABLE`로 반환 —
  `ttsfilter.js`의 `tf-memory` 필드셋·`MEMORY_SUMMARY_ENABLE` 수집·적용은 삭제), 사실 수 `N/80`,
  워터마크·윈도우 경계, [새로고침], [추출된 기억 초기화](confirm 1중)·[직접 작성 항목 초기화](confirm 2중,
  대상 0건이면 안내만) — 각 범위만 지우며 메모는 무관.
- 카드 2 "기억 목록": 표(분류, 내용, 상태, 출처, 갱신일). 상태는 `직접 작성` / `노출 중` /
  `윈도우 안(숨김)` 세 가지. 행별 [수정](인라인 편집: 내용 input + 분류 select → 저장/취소)·[삭제].
  추가 폼(분류 select + 내용 input + [추가]).
- 모든 서버 문자열은 `textContent`로 넣는다(XSS 차단, 기존 규칙). 결과는 탭 내 로그 영역과
  모니터링 로그 양쪽에 남긴다.
- `tests/test_web_ui_static.py`에 계약 문자열을 고정한다: nav 등록, `MEMORY_ENABLE`, API 경로 5종,
  `ttsfilter.js`에 `MEMORY_SUMMARY_ENABLE`이 없을 것.

## 11. 설정 (`Core/runtime/server_config.py`, `Core/server/app.py`)

- `LLM.MEMORY_SUMMARY_ENABLE` → `LLM.MEMORY_ENABLE`(기본 True). 컬럼 매핑 `"memory_enable":
  "MEMORY_ENABLE"`, `_apply`·`snapshot` 키 `MEMORY_ENABLE`, `app.py` 기동 읽기 동일 변경.
- 4-1의 코드 상수 6종 추가, `SUMMARY_MAX_TOKENS` 삭제.

## 12. 정리 대상

- 삭제: `Core/server/summary_worker.py`, `tests/server/test_summary_worker.py`,
  `tests/manual_summary_check.py`, `llm_handler.run_summary_request`, `memory`의 요약 심볼,
  `sql.update_memory_summary`·`fetch_logs_between`.
- 이름 변경: `summary_worker` → `memory_worker`, `SLOT_SUMMARY` → `SLOT_MEMORY`, 프롬프트·핸들러의
  `summary` 인자 → `memory_block`.
- 주석 정정: `chat.py`·`ws_loop.py`·`sql_schema.py`·`db_service.py`의 "롤링 요약" 언급.
- `observe.py`·`notification.py`의 `"System:BackgroundEvent"` 리터럴 → `memory.BACKGROUND_EVENT_USER`.

## 13. 테스트

서버 pytest(격리 DB 픽스처는 `conftest`의 autouse 유지).

- `tests/db/test_memory.py`(재작성): `estimate_tokens`·`trim_window`·`strip_tool_summary` 기존
  케이스 유지. 추가 — `pairs_to_messages`의 BackgroundEvent 치환(정확 일치만), `select_visible_facts`
  세 조건·정렬, `format_memory_block` 형식·토큰 상한 탈락 순서·빈 목록, `sanitize_fact_content`,
  `validate_patch`(중복·상한·없는 id·`user` delete 무시·분류 폴백), `run_pending_extraction`(비활성·
  락·빈 배치·관찰 행만인 배치의 워터마크 전진·취소 None·실패 카운터 3회 후 건너뜀·정상 적용·출처 부여),
  `fetch_chat_context`의 `memory_block`(트리밍 직후 새 경계 기준 가시성).
- `tests/db/test_sql_memory.py`(신규): 스키마 생성·유니크 인덱스·`last_fact_log_id` 시드,
  마이그레이션(불릿 이관·`memory_enable` 값 복사·컬럼 DROP), `apply_fact_patch` 트랜잭션,
  `delete_log` cascade(extracted 삭제·user 유지·출처 정리), `delete_all_logs`(extracted만),
  `clear_facts` 두 모드, `update_fact`의 origin 전환.
- `tests/server/test_memory_worker.py`: 기존 워커 6케이스를 이름만 바꿔 유지 + `LLMCancelled` →
  `None` 변환.
- `tests/manager/test_memory_service.py`(신규): API 5종·`visible` 계산·상한 거부·잘못된 id.
- `tests/server/test_ws_chat_jarvis.py` 등 `summary`/`past_summary`를 참조하는 기존 테스트 정정.
- `tests/test_web_ui_static.py`: 10절의 계약.
- `tests/manual_memory_check.py`: 실제 llama 서버로 추출 품질을 눈으로 확인하는 수동 스크립트
  (샘플 대화 3쌍 + 기존 목록 2건 → 패치 출력·검증 결과).
- 클라이언트: 변경 없음. `ChatLogFilterTests`의 `System:BackgroundEvent` 문자열 계약은 서버 상수와
  글자 단위로 같아야 한다(서버 테스트에서 리터럴로 고정).

## 14. 실측 체크리스트 (구현 후 사용자 협조)

1. 서버 기동 → 관리 UI 기억 탭이 뜨고 사실 0/80, 토글 "네".
2. 대화 5턴(이름·반려동물·다음주 약속 포함) → 턴마다 2초 뒤 서버 로그 `🧠 [기억 갱신]` → 기억 탭에
   항목 등장, 상태 "윈도우 안(숨김)", 약속에 절대 날짜.
3. 관찰 모드로 캐릭터가 먼저 말을 건 뒤 대화 → 기억 탭에 관찰 내용이 사실로 들어오지 않음.
4. 클라 로그 창에서 반려동물 대화 행 삭제 → 기억 탭 새로고침 시 그 사실 소멸.
5. 기억 탭에서 사실 하나 수정 → 상태 "직접 작성". 클라 로그 전체 삭제 → 그 사실만 남음.
6. 로그 초기화 뒤 "내 고양이 이름 기억해?" → 캐릭터가 이름을 말함(직접 작성 사실이 프롬프트에 노출).
7. 연속 대화 중 서버 로그의 llama 프롬프트 처리 토큰 수가 평상시 턴에서 작게 유지(캐시 프리픽스 유지).

## 15. 범위 밖·후속 후보

- 직접 남기는 기억(user_note) 도입됨 — 별도 스펙 `2026-09-03-memory-user-note-design.md`.
- 임베딩 기반 과거 로그 회상(접근 C).
- 관찰·알림 프롬프트에 사실 블록 주입.
- 클라이언트 설정창에서 기억 보기.
- 히스토리에 날짜 구분(세션 경계) 표식.
- 사실 추출 품질 배터리(자동 평가).
- 워터마크 CAS는 도입됨(`apply_fact_patch(expected_watermark=)` — 추출 중 로그 전체 삭제로 워터마크가
  되돌아가면 패치 폐기). dangling 출처 항목은 그대로 후속: 출처 삽입 시 존재하는 log id만 기록(워터마크가
  움직이지 않는 개별 로그 삭제 경합에서는 CAS가 잡지 못한다). 워터마크 0인 배치(신규 DB·초기화 직후)에서
  추출 중 로그 초기화가 또 오면 CAS(`= 0`)가 통과하는 극단 경우도 같은 항목으로: CAS 조건에
  `AND EXISTS(SELECT 1 FROM logs WHERE id = <배치 마지막 log id>)`를 더하면 둘 다 닫힌다.
- 추출 파이프라인을 `Core/ai/memory_extract.py`로 분리(memory.py 책임 둘로 갈림).
- `format_memory_block`에서 단일 사실이 상한을 넘는 경우의 명시적 처리.
