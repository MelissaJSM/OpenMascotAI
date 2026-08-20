# 필터 탭 + KoElectra 모델 통합 설계 (2026-07-16)

## 개요

CLAUDE.md의 3대 작업을 구현한다:

1. **감정분석 모델 교체(보수)** — 6클래스 → 7클래스(중립 포함) KoElectra 모델로 교체하고, UI에서 선택한 경로로 로드하도록 수정
2. **검색분류 라우터 도입(신규)** — KoElectra 기반 IntentRouter로 기존 키워드 하드코딩 검색 분류를 대체
3. **필터 탭 UI + SQL 저장/불러오기(신규)** — 두 모델의 경로/GPU 설정을 관리하는 탭 신설과 영속화

## 확정된 결정

- **라우팅은 모델 단독 판정**: 키워드 1차 필터 없음. 텍스트 입력은 항상 라우터로 분류. 노이즈 가드(완성형 한글/영숫자 없으면 chat)와 이미지 입력 시 라우터 생략은 유지.
- **감정 판정은 순수 argmax**: 기존 `neutral_threshold`(0.6 미만 → '보통') 로직 삭제. 모델이 중립 클래스를 자체 학습했으므로 최고 확률 라벨을 그대로 사용.
- **라우터 라벨 7개**: `text` / `images` / `videos` / `news` / `books` / `extract` / `chat`
- **extract 처리**: 메시지에서 URL을 정규식으로 추출해 `DDGS().extract()`로 본문을 가져온다. URL이 없으면 `text` 검색으로 폴백.
- **모듈 구조는 접근 A**: 기존 모듈 확장 + `Core/intent_router.py` 신규. 디바이스 공유는 `server_config.FILTER` 설정 클래스를 두 모듈이 함께 읽는 방식.

## 1. 감정분석 모델 교체 — `Core/emotion_analyzer.py`

- 하드코딩된 `MODEL_ID`(`MelissaJ/koelectra-emotion-6-emotion-base`) 제거.
  `server_config.EMOTION.LOCATION_EMOTION` 폴더에서 `AutoTokenizer`/`AutoModelForSequenceClassification.from_pretrained` 로드.
- 디바이스: 전역 `cuda if available` 제거 → `server_config.FILTER.FILTER_USE_GPU`와 `GPU_FILTER` 인덱스에 따라 `cuda:{idx}` 또는 `cpu`.
- 판정: 순수 argmax. `id2label` 기반이므로 7클래스 자동 대응.
- `EMOTION_MAP_KO_EN`에 `"중립": "neutral"` 추가(기존 `"보통"` 항목도 호환용 유지).
- 경로 미설정/로드 실패 시: 경고 로그 후 `"neutral"` 반환 — 채팅 파이프라인은 계속 동작.
- `return_all_scores` / `top_k` 옵션은 유지.

## 2. 검색분류 라우터 — `Core/intent_router.py` (신규) + `Core/rag_search.py` + `Core/llm_handler.py`

### `Core/intent_router.py` (신규)
- CLAUDE.md 예제의 `IntentRouter` 클래스: 노이즈 가드(`[가-힣a-zA-Z0-9]` 미포함 → `{"label": "chat", "rule": "noise_guard"}`), 로드 시 워밍업 1회.
- 모델 경로: `server_config.FILTER.LOCATION_ROUTER`. 디바이스: 감정분석과 동일한 FILTER 설정 공유.
- 모듈 수준 싱글턴 접근자(예: `get_router()`)로 프로세스당 1회 로드. 스레드 락으로 이중 로드 방지.
- 미설정/로드 실패 시: `None`을 돌려주고 호출부가 `chat` 취급(검색 생략) + 경고 로그.

### `Core/rag_search.py`
- 키워드 리스트, `is_search_needed`, `detect_search_intent` 삭제.
- `preprocess_webrag(question, category, ...)` 형태의 순수 ddgs 실행기로 축소 (과거 커밋 `1c3cb372` 형태 복원).
- 카테고리 매핑: `text`→`ddgs.text`, `images`→`ddgs.images`, `videos`→`ddgs.videos`, `news`→`ddgs.news`, `books`→`ddgs.books`.
- `extract`: URL 정규식 추출 → `fetch_full_content(url)` 본문을 단일 문서로 반환. URL 없으면 `text` 검색.
- 반환 구조(`docs`, `best_text`, `debug_info`)는 기존과 동일하게 유지.

### `Core/llm_handler.py` — `_build_chat_messages`
- 이미지 없을 때만(현행 유지) 라우터 호출:
  - `chat` → 검색 생략(rag_context 없음)
  - 그 외 라벨 → 해당 카테고리로 `preprocess_webrag` 호출
- 라우터 사용 불가 시 검색 생략.

### `Ui/ws_server.py`
- `do_warmup`에서 감정분석 워밍업에 더해 라우터도 1회 로드/워밍업.

## 3. 필터 탭 UI — `Ui/untitled.ui` + `Ui/controllers.py`

### 탭
- TTS 탭 바로 옆(TTS와 라이브러리 사이)에 **"필터"** 탭 신설.

### 위젯
- **감정분석 모델 선택**: 라이브러리 탭의 `EmotionFindButton`, `EmotionLocationTextBrowser`, `EmotionModelTextBrowser`를 필터 탭으로 이동. **위젯 이름 유지** → `controllers.py` 기존 로직 재사용.
- **검색분류 모델 선택** (감정분석 바로 아래 신설): `RouterFindButton`, `RouterLocationTextBrowser`, `RouterModelTextBrowser`. `.safetensors` 파일 선택 → 폴더+파일명 분리 저장 (감정 모델과 동일 UX).
- **GPU 사용 라디오**: `FilterGpuEnableYes` / `FilterGpuEnableNo` (기본 No=CPU 모드).
- **GPU 선택**: TTS 탭과 같은 5슬롯 라디오 패턴 — `FilterradioButton0~4`, `FilterGpuLabel0~4`, `FilterGpuImage0~4`. GPU off 시 선택 그룹 전체 비활성화.
- **DB 불러오기 버튼**: `LoadCommandButtonFilter`.

### `Ui/controllers.py`
- `MODEL_ROUTER` 상수 추가, `on_model_find_button`에 라우터 분기 추가.
- 필터 탭 GPU 위젯 셋업: 기존 `_setup_tts_gpu_widget` 패턴을 일반화하거나 유사 메서드 추가 (`_update_gpu_info`에서 함께 호출).
- GPU on/off 토글 핸들러: `_update_tts_ui_state` 패턴으로 off 시 GPU 선택 위젯 비활성화. 로드 후 명시적 상태 동기화(라디오 기본값 이슈 방어).
- `save_config` / `_apply_basic_config` / `_apply_llm_tts_ui`(또는 필터 전용 apply)에 신규 키 반영.
- `on_command_fetch_filter` 추가(DB → UI).

## 4. 설정 영속화 — `Core/server_config.py` + `Core/sql.py`

### `server_config.py`
- `FILTER` 클래스 신설:
  - `LOCATION_ROUTER: str = ""` / `ROUTER_NAME: str = ""`
  - `FILTER_USE_GPU: bool = False`
  - `GPU_FILTER: int = 0`
- 기존 `EMOTION` 클래스(`LOCATION_EMOTION`, `EMOTION_NAME`)는 유지.
- `_apply()`에 config.json 키 매핑 추가: `LOCATION_ROUTER`, `ROUTER_NAME`, `FILTER_USE_GPU`, `GPU_FILTER`.

### `Core/sql.py` — `serverSettings` 컬럼 추가
- `emotion_location VARCHAR(500) DEFAULT ''`
- `emotion_model_file VARCHAR(255) DEFAULT ''`
- `router_location VARCHAR(500) DEFAULT ''`
- `router_model_file VARCHAR(255) DEFAULT ''`
- `filter_use_gpu TINYINT(1) DEFAULT 0`
- `gpu_filter INT DEFAULT 0`
- `save_command` / `insert_default_server_settings`에 컬럼 반영, `fetch_filter_settings()` 신설.
- (2026-07-17 변경) 자동 스키마 보정(`_fix_schema`)은 보안상 **완전히 제거** — 컬럼 추가는 `docs/sql/server_settings_schema.sql`을 관리자가 직접 실행한다.

## 5. 테스트

- `tests/test_rag_search.py` 재작성: 카테고리별 ddgs 실행기 분기, extract URL 추출/폴백 (네트워크는 mock).
- `tests/test_llm_handler.py`: 라우터 판정별 분기 — chat 생략 / 카테고리 검색 / 라우터 불가 시 생략.
- 감정분석 테스트: argmax 판정, `중립` 매핑, 미설정 시 `"neutral"` 폴백.
- `tests/test_server_config.py`: FILTER 설정 로드/기본값.

## 에러 처리 원칙

- 모델(감정/라우터) 어느 쪽이든 로드 실패해도 채팅 자체는 죽지 않는다: 감정은 `"neutral"`, 라우팅은 `chat`(검색 생략)으로 폴백하고 경고 로그를 남긴다.
- DB 컬럼 누락 시 앱은 DDL을 실행하지 않고 실패를 보고하며, `docs/sql/server_settings_schema.sql` 수동 실행을 안내한다 (2026-07-17 보안 결정).

## 비범위 (하지 않는 것)

- 멀티모달(이미지 포함) 입력에 대한 라우터 적용 — 현행대로 검색 생략.
- 감정/라우터 모델을 서로 다른 GPU에 배치하는 기능 — 같은 디바이스 공유가 요구사항.
- 키워드 폴백 라우팅 — 모델 단독 판정으로 확정됨.
