# LLM API 모드 3차 설계 — 사용량 집계·추정 비용 표시·관찰 비용 가드

작성일: 2026-09-10
대상: `OpenMascotAI_Server` (Core/ai·Core/db·Core/server·Core/manager·Ui/web). 클라이언트 변경 없음.
선행: 1차 `2026-09-10-llm-api-mode-design.md`, 2차 `2026-09-10-llm-api-mode-phase2-design.md`(둘 다 main 병합).

## 1. 배경·목표
API 모드에서 토큰은 곧 비용인데, 지금 usage는 로그 한 줄(`📈 [usage] …`)로만 남고 어디에도 쌓이지 않는다.
관찰(리얼톡)은 사용자가 가만히 있어도 스크린샷을 계속 보내므로 API 모드 비용의 대부분을 차지하는데, 지금
상한은 "발화" 기준(시간당 8회)이지 LLM 호출 기준이 아니다.

목표: (1) API 모드 사용량을 날짜·프리셋·모델·용도별로 집계해 관리 UI에 보여주고, (2) 사용자가 단가를 넣으면
추정 금액도 보여주며, (3) 관찰 LLM 호출에 시간당 상한과 하루 토큰 예산을 두어 관찰만 멈춘다.

### 1-1. 결정 사항(사용자 확정, 2026-09-10)
- **A안: 토큰은 정확히, 금액은 사용자가 단가를 넣은 경우에만.** 단가표를 코드에 내장하지 않는다.
- **A안: 관찰 가드 = 시간당 호출 상한 + 하루 토큰 예산, 둘 다 설정 가능.** 예산 초과 시 관찰만 정지, 채팅·자비스·
  알림·기억 추출은 계속.
- 로컬 모드는 아무것도 기록·제한하지 않는다(회귀 0).

## 2. 사용량 집계

### 2-1. 원장(`Core/ai/usage_ledger.py`)
- 공개 함수: `record(preset, model, purpose, prompt_tokens, completion_tokens, cache_read_tokens)`,
  `today_total_tokens() -> int`(메모리 누적 + DB 오늘 합계, 프로세스 캐시), `flush()`, `start_background_flush()`,
  `reset_for_tests()`.
- 기록 지점: `llm_handler._log_usage`가 API 모드(`not capabilities.count_tokens`)일 때 usage dict를 넘긴다.
  프리셋·모델은 `server_config.API.PRESET`·`registry.active().model_name()`, purpose는 호출 문맥(`_call_llama_server`/
  `_stream_llm_sse_deltas`가 `_purpose`를 뺄 때 함께 전달 — 현재 `_log_usage(obj)` 시그니처에 `purpose` 인자 추가).
- 저장: 메모리 dict `(date, preset, model, purpose) → {prompt, completion, cache, calls}`에 누적, 5초 주기 스레드가
  DB에 upsert(`INSERT … ON CONFLICT DO UPDATE SET prompt=prompt+…`). 프로세스 종료 훅(app lifespan shutdown)에서 1회
  flush. 날짜는 로컬 날짜(`YYYY-MM-DD`).
- DB 테이블 `apiUsage`(`Core/db/sql_schema.py`): `date TEXT`, `preset TEXT`, `model TEXT`, `purpose TEXT`,
  `prompt_tokens INTEGER`, `completion_tokens INTEGER`, `cache_read_tokens INTEGER`, `calls INTEGER`,
  `updated_at TEXT`; 유니크 인덱스 `(date, preset, model, purpose)`. 백업 필수 테이블에는 넣지 않는다(재생성 가능).
  DB 브라우저에 보여도 무방(비밀 없음).
- 로컬 모드·usage 없는 응답은 기록하지 않는다. 실패한 요청(4xx/5xx)은 usage가 없으므로 자연히 빠진다.

### 2-2. 조회 라우트(관리 서버 `Core/manager/routes/usage.py`)
- `GET /api/usage?range=today|month` → `{"range", "rows": [{"preset","model","purpose","prompt_tokens",
  "completion_tokens","cache_read_tokens","calls","estimated_usd"|null}], "totals": {...}, "cost": {"input_per_m",
  "output_per_m","cache_per_m","estimated_usd"|null}, "observe_guard": {...§3-3}|null}`. 행별 `estimated_usd`도
  같은 규칙으로 계산한다. `observe_guard`는 메인 서버가 꺼져 있거나 로컬 모드면 null.
- `month`는 이번 달 1일부터. DB 직접 읽기(관리 서버는 이미 `db_service`로 lucia.db를 읽는다). 메인 서버가 아직
  flush하지 않은 최근 5초 분량은 오차로 허용.
- 추정 금액: `prompt×in + completion×out + cache×cache` (각 1M당 단가, 소수 6자리 반올림). 입력·출력 단가 중
  하나라도 0이면 `estimated_usd` null. 캐시 읽기 토큰이 있는데 캐시 단가가 0이면 null(캐시 토큰을 입력 단가로
  계산하지 않는다 — 과소 표시 방지), 캐시 토큰이 0이면 캐시 단가 없이도 계산한다.

### 2-3. 단가 설정
- DB 컬럼(`serverSettings`): `api_price_input REAL DEFAULT 0`, `api_price_output REAL DEFAULT 0`,
  `api_price_cache REAL DEFAULT 0`(1M 토큰당 USD). `server_config.API.PRICE_INPUT/OUTPUT/CACHE`, `DB_TO_APPLY`·
  `SAVE_COLUMNS`·`snapshot`·`_apply` 4곳.
- UI: LLM 탭 API 화면 모델 카드에 입력칸 3개 + 안내 "현재 모델의 단가(1M 토큰당 USD). 모델을 바꾸면 다시
  입력하세요. 단가가 없으면 사용량 카드에 토큰만 표시됩니다."

### 2-4. 표시(모니터링 탭 "API 사용량" 카드)
- API 모드(`status.provider_mode === "api"`)일 때만 카드를 그린다. 30초 폴링 + 탭 표시 시 즉시 1회.
- 오늘/이달 토글. 표: 모델(프리셋) → 입력 · 출력 · 캐시 읽기 · 호출 수 · 추정 금액(단가 있을 때). 마지막 줄 총합.
  용도별 분해는 행 클릭으로 펼침(채팅·자비스·관찰·선톡·알림·lookup·기억).
- 카드 하단: 관찰 가드 상태 한 줄("관찰: 정상 · 최근 1시간 7/20회 · 오늘 12,340 / 200,000 토큰" 또는 "관찰 정지 —
  오늘 토큰 예산 소진").

## 3. 관찰 비용 가드(API 모드 전용)

### 3-1. 설정
- DB 컬럼: `observe_api_calls_per_hour INTEGER DEFAULT 20`(0 = 무제한), `api_daily_token_budget INTEGER DEFAULT 0`
  (0 = 무제한). `server_config.LLM.OBSERVE_API_CALLS_PER_HOUR`·`API.DAILY_TOKEN_BUDGET`, 4곳 갱신.
- UI: LLM 탭 API 화면에 "관찰 비용 가드" 카드(칸 2개 + 설명). 다른 설정과 같이 설정 적용(재시작)으로 반영된다.

### 3-2. 집행(`Core/server/observe_guard.py` + `handlers/observe.py`)
- `ObserveApiGuard`: `allow(now) -> (ok: bool, reason: str)`, `note_call(now)`, `snapshot()`. 시간당 카운터는
  최근 60분 타임스탬프 덱(슬라이딩). 하루 예산은 `usage_ledger.today_total_tokens()`(입력+출력+캐시)와 비교.
- 위치: `handle_observe`에서 프레임 게이트를 통과한 직후(`decision.passed` 뒤, LLM 호출 전). `server_config.is_api_mode()`가
  아니면 검사하지 않는다. 막히면 `reply_noop(f"gated:api_guard:{reason}")`로 그 틱을 버린다 — 발화·타임라인 기록 없음.
  lookup 요약 호출은 관찰 호출에 딸려 나가므로 별도로 세지 않는다(관찰 1틱 = 호출 1로 계산; lookup은 같은 틱).
- 로그: 사유가 바뀔 때 1회 + 같은 사유는 시간당 1회 `⏸️ 관찰 정지: …` / 해제 시 `▶️ 관찰 재개`. 하루 예산은 로컬
  자정에 자연히 풀린다(ledger 날짜가 바뀜).

### 3-3. 상태 노출
- 메인 서버 `GET /hb/state`(관리 서버가 이미 폴링)에 `observe_guard: {paused, reason, calls_last_hour, limit_per_hour,
  budget, used_today}`를 추가하고, 관리 서버 `/api/usage`가 이를 그대로 실어 UI 카드에 보여준다. 서버가 꺼져 있으면
  `null`.

## 4. 테스트
- 원장: 누적·flush upsert·날짜 경계·오늘 합계(메모리+DB)·로컬 모드 미기록·백그라운드 스레드 정지.
- 스키마·설정: 새 컬럼 5개(단가 3·가드 2) 3중 목록 가드, 라운드트립.
- 라우트: `/api/usage` today/month 집계·금액 계산(단가 미설정 null)·observe_guard 전달.
- 가드: 시간당 상한(슬라이딩)·예산 초과·0=무제한·로컬 모드 무검사·로그 1회 규칙; `handle_observe`에서 막힌 틱이
  LLM을 부르지 않고 `gated:api_guard:*`로 끝나는 통합 테스트(기존 관찰 테스트 픽스처 재사용).
- llm_handler: `_log_usage` → ledger 호출(API 모드만, purpose 전달).
- UI 정적 테스트: 카드·입력칸 id 계약.

## 5. 실측 체크리스트(사용자)
1. API 모드(Claude Sonnet 5)로 채팅 3회·자비스 1회 → 모니터링 사용량 카드에 모델 행과 총합, 30초 내 갱신.
2. 단가 입력(예: 입력 3·출력 15·캐시 0.3) → 추정 금액 표시; 하나 지우면 "단가 미설정".
3. 관찰 상한 2회로 낮추고 리얼톡 켜기 → 세 번째 틱부터 로그 `⏸️ 관찰 정지` 1회, 카드에 "정지(시간당 상한)".
4. 하루 예산을 현재 사용량보다 작게 → 관찰 정지, 채팅은 정상.
5. 로컬 모드 복귀 → 카드 사라짐, 기록 없음.
