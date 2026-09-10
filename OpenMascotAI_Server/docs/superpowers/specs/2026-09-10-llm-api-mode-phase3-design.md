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
- SSE 스트림은 usage가 실린 청크마다가 아니라 스트림당 1회, 마지막 값만 기록한다 — Gemini OpenAI 호환·vLLM
  (`continuous_usage_stats`)처럼 매 청크에 누적 usage를 싣는 서비스에서 호출 수·토큰이 부풀지 않도록(누적형이든
  최종형이든 마지막 값이 총합).
- Windows에서 메인 서버가 강제 종료(TerminateProcess)되면 lifespan 종료 flush가 돌지 않아 마지막 ≤5초분이 유실될 수
  있다(허용).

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
- UI: LLM 탭 API 화면 모델 카드 아래 별도 "단가(선택)" 카드 — 숫자 입력 3개(`api-price-input`·`api-price-output`·
  `api-price-cache`) + 안내 "현재 모델의 1M 토큰당 USD. 모델을 바꾸면 다시 입력하세요. 비어 있으면 사용량 카드에
  토큰만 표시됩니다."

### 2-4. 표시(모니터링 탭 "API 사용량" 카드)
- API 모드(`status.provider_mode === "api"`)일 때만 카드를 그린다. 30초 폴링 + 탭 표시 시 즉시 1회.
- 오늘/이달 토글. 표: 모델(프리셋) → 입력 · 출력 · 캐시 읽기 · 호출 수 · 추정 금액(단가 있을 때). 마지막 줄 총합.
  용도별 분해는 행 클릭으로 펼침(채팅·자비스·관찰·관찰 발화·알림·lookup·기억).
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
- 시간당 카운터는 프로세스 메모리라 메인 서버 재시작(설정 적용)마다 0부터 시작한다; 하루 예산은 DB 기반이라 유지된다.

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

## 6. 구현 결과(2026-09-10)

브랜치 `feature/llm-api-mode-phase3`, 커밋(`git log --oneline main..HEAD`, 오래된 순):

```
b314660 docs(plan): LLM API 모드 3차 구현 계획(4 태스크 — 원장/설정, 관찰 가드/라우트, UI, 문서)
848f268 feat(usage): 사용량 원장(apiUsage·5초 flush·오늘 합계) + 단가/예산/관찰 상한 설정 컬럼 + _log_usage 기록 훅
7fea92d feat(api-mode): 관찰 비용 가드(시간당 상한·하루 예산, 게이트 직후 집행) + /hb/state 상태 + GET /api/usage 집계·추정 금액
afb36b0 fix(api-mode): 관찰 상한 비정상 입력은 기본값 20으로, 원장 커밋 후 예외 이중 기록·실패 캐시·inf 처리 보강(Task 1 리뷰 반영)
2e362ce fix(api-mode): /api/usage 날짜 고정·읽기 전용 DB·구 DB 빈 결과, 로컬 모드 observe_guard null, 스펙 금액 규칙 문구 정합(Task 2 리뷰 반영)
e6de7a4 fix(api-mode): /api/usage 읽기 전용 URI를 Path.as_uri()로(경로의 #·% 안전)
8c2a3c0 feat(ui): API 단가·관찰 가드 설정 카드 + 모니터링 API 사용량 카드(오늘/이달·모델별·용도 펼침·추정 금액·가드 상태)
bd6e7cc fix(ui): 사용량 카드 응답 순번 가드·탭 표시 시 즉시 조회·용도 한글 라벨·가드 null 문구·단가 step 0.001·표 가로 스크롤(Task 3 리뷰 반영)
```
(+ Task 4 문서 커밋이 이 다음에 이어진다 — `_non_negative_int`의 `OverflowError` 보강 포함: JSON Infinity가
`OBSERVE_API_CALLS_PER_HOUR`·`API_DAILY_TOKEN_BUDGET`에 들어와도 `_apply`가 죽지 않고 기본값으로.)

전체 스위트: `venv\Scripts\python.exe -m pytest -q -p no:cacheprovider` → **2323 passed, 1 skipped**(1 warning = 기존 `pkg_resources` 사용 중단 경고, 이 브랜치와 무관).

### 계획 대비 리뷰에서 바뀐 결정
- **관찰 상한 비정상 입력은 0(무제한)이 아니라 기본 20으로.** `_non_negative_int`가 None·비정수·음수를 받으면
  기본값을 돌려주므로 잘못된 값이 "무제한"으로 새지 않는다. 0은 사용자가 명시한 경우에만 무제한이다(§3-1).
- **`/api/usage`는 읽기 전용 URI(`Path.as_uri() + "?mode=ro"`)로 DB를 열고, DB 파일이나 `apiUsage` 테이블이 없으면
  빈 결과(rows [] · totals 0)를 돌려준다.** 관리 서버가 lucia.db에 쓰기 잠금을 잡지 않고, 메인 서버가 한 번도 뜨지
  않은 구 DB에서도 카드가 오류 대신 "기록 없음"을 보인다. 날짜는 요청 시점에 한 번 고정한다.
- **로컬 모드에서 `/hb/state`의 `observe_guard`는 null.** 가드 객체가 있어도 `is_api_mode()`가 아니면 상태를 싣지
  않아 UI가 "가드 없음" 문구를 그린다(§3-3 "서버가 꺼져 있으면 null"에 "로컬 모드면 null"이 더해진 것).
- **최종 리뷰 반영:** SSE usage는 스트림당 1회(마지막 값)만 기록(청크마다 누적 usage를 싣는 서비스 대비), `snapshot()`은
  마지막 `allow()` 결과가 아니라 현재 상태(창·예산)를 재계산해 `paused/reason`을 낸다, 원장 DB 읽기 실패 경고는 60초 1회;
  실측 확인 항목 = Groq 스트리밍 usage(`x_groq.usage` — 최상위 `usage`가 아니면 포착되지 않는다) 포착 여부.

### 헤드리스 점검(Edge CDP, 세션 스크래치 하네스 — 미커밋)
40/40 통과 — 카드 표시·모델/총합 행·용도 펼침·이달 전환·가드 줄·설정 왕복(단가·상한·예산)·로컬 전환 시 숨김·
빠른 토글 왕복·탭 전환 즉시 조회.

### 남은 것
사용자 실측은 §5 체크리스트 5항목(실키·리얼톡 필요) — 이 세션에서는 수행하지 않았다.
