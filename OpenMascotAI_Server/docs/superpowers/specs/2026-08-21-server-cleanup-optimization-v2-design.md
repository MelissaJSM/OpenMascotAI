# 서버 2차 정리·최적화 설계 (2026-08-21)

## 배경

2026-08-05 1차 정리(`2026-08-05-code-cleanup-optimization`) 이후 135개 커밋(SQLite 이관, 자체 업데이트, KV 슬롯 고정, DB 브라우저 등)이 쌓였다. 프로젝트가 거의 완성 단계라 (1) 죽은 코드·잔여물 제거, (2) `Core/` 평면 모듈의 역할별 패키지화, (3) 대형 파일 분할, (4) 실측 근거가 있는 성능 3항목을 한 번에 정리한다.

성능 실측 출발점은 2026-08-21 조사(메모리 `server-perf-baseline-2026-08-21`): 캐시 히트 턴 5.5~6.9s(LLM 2.6~3.5 + TTS 2.8~4.9). 남은 원인 중 이번에 다루는 것은 RAG 오탐·비용, 멀티모달 첫 요청 19s, SWA 체크포인트 고정비. **MTP 자동 해제·파이프라인 스트리밍은 사용자 결정으로 영구 제외**한다.

## 목표·불변조건

- 단계 구조: **Phase 1(동작 불변 정리) → Phase 2(성능)**. Phase 1 커밋은 전부 동작 불변, Phase 2는 항목별 독립 커밋.
- 기준선: `python -m pytest -q` **960 passed**. Phase 1 전 태스크는 960 유지(테스트 파일 이동은 수 불변). Phase 2는 항목별 테스트 추가로 증가만 허용.
- 건드리지 않는 것: 포트, WS 프로토콜, DB 스키마·파일명(`data/lucia.db`), `Lib/`, `Models/`, gitignore 대상 로컬 파일(`config_hiyori.json`, `mysqldata.sql`, `data/*-pre-*.db`, `venv`). 이들은 목록만 보고하고 삭제는 사용자 판단. "Lucia/루시아"는 캐릭터 페르소나명이므로 유지.
- 기준선 커밋: 미커밋 `Ui/web/index.html`(About 탭 개편)은 정리 시작 전에 그대로 먼저 커밋.

## Phase 1-A: 삭제

- **Python 죽은 코드**: `vulture`(로컬 설치, requirements 미추가) 후보 → Grep으로 참조 0건 확인 후에만 삭제. 오탐 주의: FastAPI 라우트 핸들러, WS op 디스패치 키(문자열), 테스트 전용 헬퍼(테스트가 현역이면 유지), `__init__` 재export, JS가 문자열로 부르는 엔드포인트.
- **JS 죽은 export**: `Ui/web/js/**` export별 import처 Grep.
- **스크립트·문서**:
  - `scripts/migrate_mysql_to_sqlite.py` + `tests/test_migrate_mysql.py` 삭제(MySQL→SQLite 이관 2026-08-06 완료). README 이관 안내는 "과거 MySQL 이관은 이전 버전으로" 한 줄로 축약.
  - `docs/sql/*.sql`(수동 마이그레이션 SQL 5개) 삭제 — `ensure_schema`가 자동 등록.
  - `docs/lora-runtime-loading-change.md`는 내용 확인 후 specs에 반영됐으면 삭제.
- **Ui/web/img**: `sample.png`(로고·파비콘·About)·`lucia.ico`(창 아이콘)·`gpu.png` 전부 참조 중 → 유지.
- `__pycache__`는 gitignore 대상 → 손대지 않음.

## Phase 1-B: 재배치 (재export 쉼 없음)

```
Core/
  __version__.py              (유지, 루트)
  db/        sql.py · sql_schema.py · sql_settings.py
  ai/        llm_handler.py · memory.py · rag_search.py · intent_router.py
             emotion_analyzer.py · onnx_classifier.py · onnx_device.py
             tts_client.py · asr.py
  hardware/  gpu_info.py · vram_usage.py
  runtime/   server_config.py · process_utils.py · runtime_control.py
             essential_check.py · failure_diagnosis.py
  server/    (유지) + frame_gate.py  ← Core/frame_gate.py (서버 전용)
  manager/   (유지)
  LlamaCpp/  (유지)
```

- 이동은 `git mv`; import는 전부 새 경로로 직접 수정(쉼 없음, 외부 소비자 없음·테스트 960개가 안전망).
- `tests/`도 같은 구조로 하위 폴더 정리(`tests/db/`, `tests/ai/`, `tests/hardware/`, `tests/runtime/`, 기존 `tests/manager/` 유지). autouse DB 격리는 루트 `tests/conftest.py`에 그대로.
- 진입점(`uvicorn "Core.server.app:app"`, `openmascotai.py`, `scripts/package-release.ps1`)은 이동 대상이 아니므로 불변. README "프로젝트 구조" 절 갱신.
- 의존 방향: `db` ← `runtime` ← `ai`/`hardware` ← `server`/`manager`. 순환이 드러나면 이동 단위에서 해소.

## Phase 1-C: 대형 파일 분할 (책임 단위로만)

기준: 400줄 이상이면서 책임이 2개 이상 섞인 파일만. 단순히 긴 파일(`gpu_info.py` 등)은 분할하지 않음.

| 파일 | 줄 | 분할안 |
|---|---|---|
| `Core/manager/app.py` | 543 | 라우트를 도메인별 APIRouter로 `manager/routes/{config,db,downloads,update,system}.py`; `app.py`는 앱 조립·정적 서빙·WS만 |
| `Core/manager/download_jobs.py` | 577 | 잡 클래스군(`download_jobs.py`) / HTTP 헬퍼(`download_http.py`) |
| `Core/manager/db_service.py` | 493 | 설정 저장·상태 / 백업·복원·내보내기(`db_backup.py`) |
| `Core/server/handlers.py` | 479 | op별 `handlers/{observe,notification,chat,logs}.py` + `handlers/__init__.py` 디스패치 테이블 |
| `Core/ai/llm_handler.py` | 434 | 프롬프트 빌더(`llm_prompts.py`) / 전송·슬롯·토큰 예산(`llm_handler.py`) |
| `Ui/web/js/tabs/ttsfilter.js` | 541 | `tabs/tts.js` + `tabs/filter.js` (탭 UI 불변, 모듈만 분리) |

분할마다 독립 커밋, 전후 테스트 960 동일. 새 파일은 `# Core/xxx.py` + 한 줄 역할 헤더 관례 유지.

## Phase 2: 성능 (항목별 독립 커밋 + 테스트)

### 5-1. RAG 오탐·비용 절감 (`Core/ai/intent_router.py`, `Core/ai/rag_search.py`)

- 신뢰도 임계값 `RAG_MIN_CONFIDENCE`: `confidence < 임계값`이면 `chat` 폴백(`rule: "low_confidence"`). 기본값은 플랜에서 실제 ONNX 모델로 샘플 발화 20여 개를 돌려 정한다(실측 오탐 0.50·0.68은 걸러지고 명백한 검색 요청은 통과; 잠정 0.75). 상수 + 환경변수 오버라이드, UI 노출 없음.
- `fetch_full_content` 제거: text/news 상위 2건의 `DDGS().extract` 추가 왕복 삭제 → 스니펫만 사용. `extract` 카테고리(사용자가 URL을 준 경우)는 유지.
- 주입 길이 상한 `RAG_MAX_CONTEXT_CHARS`(잠정 1,200자): 문서 단위로 채우다 초과하면 중단.
- 타임아웃: `DDGS(timeout=5)` + 검색 전체 상한(잠정 6s, 스레드 기반) → 초과·실패 시 "검색 결과 없음" 경로로 폴백, 채팅은 항상 진행.
- 테스트: 임계값 폴백, 길이 절단, extract 미호출(모킹), 타임아웃 폴백.

### 5-2. 멀티모달 첫 요청 워밍업 (`Core/server/app.py` lifespan + `Core/ai/llm_handler.py`)

- 메인 서버 기동 시 백그라운드 태스크: llama-server `/health` 200 대기 → 1회 더미 이미지(내장 8×8 JPEG 바이트) 포함 최소 요청을 `id_slot=SLOT_OBSERVE`, `max_tokens=1`로 전송. 채팅 슬롯(0) KV 불변. 실패는 warning 로그만, 재시도 없음.
- LLM 재기동 시 메인 서버도 재시작되는 현 구조라 lifespan 1회로 충분. 그렇지 않은 경로가 있으면 플랜에서 재워밍업 트리거를 정한다.
- 테스트: 워밍업 페이로드(슬롯·이미지 파트·max_tokens), health 미도달 시 미전송, 예외 삼킴.

### 5-3. `--swa-full` 토글

- 설정 컬럼 `llm_swa_full INTEGER DEFAULT 0`(ensure_schema 자동 추가), `server_config.LLM.SWA_FULL` 미러, `build_llama_server_args(..., swa_full=False)` True면 `--swa-full` 추가.
- LLM 탭 체크박스 "SWA 전체 캐시(--swa-full)" + 툴팁: "요청당 고정 지연 약 -0.6s, 콜드 프롬프트 처리 약 35% 단축. 단 VRAM을 컨텍스트 크기에 비례해 크게 더 씀(14k 컨텍스트 기준 약 +7.6GB). 기본 꺼짐." 저장 시 기존 규칙대로 LLM 재시작.
- 테스트: 인자 조립 on/off, 설정 라운드트립, 스키마 컬럼.

## 검증·커밋 전략

- 태스크마다 `python -m pytest -q` → Phase 1은 960 고정, Phase 2는 증가만.
- Phase 1 마지막 실기동 스모크: `openmascotai.py` 기동 → 관리 UI 로드 → 메인/LLM/TTS 기동 → WS 채팅 1회 → 종료(import 누락·정적 경로 깨짐 확인).
- Phase 2 마지막 실측: 기존 벤치 패턴으로 (a) 오탐 발화에서 RAG 미호출, (b) 이미지 첫 요청 19s → 워밍업 후 ~1.2s, (c) swa-full on/off 고정비·VRAM 차이 기록 → 메모리 기준치 갱신.
- 커밋 관례: `refactor(server):`, `perf(server):`, `chore(server):`. `main` 직접 커밋.

## 후속(이번 범위 밖)

클라이언트 코드 정리 → 클라이언트 에셋 정리 → 저장소 전반 잔여물. 각각 별도 spec.

## 구현 결과 (2026-08-21, 커밋 4fd044e..HEAD)

**테스트**: 960(기준선) → 947(Task 1: test_migrate_mysql 13 삭제) → 945(Task 2: 별칭·fetch 테스트 2 삭제) → Phase 1 고정 → 946(JS import 해석 가드 +1) → **966**(Phase 2: RAG 임계값 +5, RAG 비용 +3, llm_prompts 가드 +3, 워밍업 +3, swa-full +6). 실기동 스모크(Task 18) PASS — 채팅 6.6s, 로그 op 계약·정적 파일·종료 정상.

**스펙 대비 편차(의도)**
- Task 17 `ttsfilter.js` 분할: `tts.js+filter.js` 대신 탭 구조(섹션 하나, TTS/필터 카드가 보조 GPU 슬롯 공유)에 맞춰 `ttsfilter/{aux_gpu,ref_audio,util}.js`(LLM 탭 `llm/gpu.js` 선례). util.js는 잡동사니 헬퍼 7종 공용화.
- Task 21 워밍업: 별도 태스크 대신 기존 `do_warmup` 3번 블록에 병합 — 텍스트(채팅 슬롯 0)+이미지(관찰 슬롯 1), `model_lock` 직렬, 소요시간 로그.
- Task 19 임계값: 플랜 규칙(중간값)으로 0.83 → 경계 정탐 추가 실측("근처 맛집" 0.8367, "내일 비 와?" 0.8543)을 반영해 **0.78**(오탐 최고 0.6781과 0.10 마진). env 값 방어(기본값 폴백·[0,1] 클램프)·폴백 로그 추가.
- Task 22 UI: 체크박스 대신 기존 순정모드/MTP와 같은 라디오(예/아니오).
- 계획 밖 버그 수정(46cb11f): `llm_prompts`의 "검색 결과 없음" 가드 문자열이 `rag_search` 폴백 문구와 달라 한 번도 발동하지 않던 선행 버그 → `rag_search.NO_RESULT_TEXT` 상수로 통일(타임아웃/0건 폴백 시 무의미한 RAG 블록 주입 방지).

**Phase 2 실측 (gemma-4 31B q4_0 + LoRA + MTP, Vulkan b10509, RTX A6000 48GB, -c 20480 -np 2 --no-kv-unified)**
- (a) RAG: "서버 테스트"→`images 0.68 < 0.78 → chat 폴백`, "사람 중."→`books 0.50 → 폴백`(검색 로그 없음, 8.7~12.1s), "오늘 서울 날씨 어때?"→DDGS 3건·주입 646자(≤1200)·12.2s. 기대 충족.
- (b) 워밍업: 셰이더 캐시가 살아 있으면 이미지 워밍업 0.6s; 캐시가 리셋된 기동(3차)에서는 워밍업이 **15.6s**(slot1 prompt eval 15,524ms/66tok)를 흡수하고 직후 첫 관찰은 프리필 427 t/s로 정상(T1 14.1s = 1728tok 프리필 4.05s + 생성 + TTS ≈4s; T2 10.0s). 19s급 스파이크 없음.
- (c) --swa-full: off VRAM 36.8GB / on **47.9~48.1GB(+11.1GB, 48.5GB 중 99% 포화)**. on에서 프리필 고정비 1.3~1.4s→0.54s(−0.8s), RAG↔일반 턴 전환 시 SWA 되감기 재계산 7.5s 제거 — 그러나 VRAM 포화로 **생성 22~24 t/s → 5.5~6.5 t/s(1/4)** 붕괴, 채팅 7.3s→16.4s. 현 구성에서는 순손해 → **기본 꺼짐 유지**, 켜려면 CONTEXT를 줄이거나 VRAM 여유 필요(메모의 +7.6GB는 -c 10240 시절 수치). 측정 후 SWA_FULL=false·DB 0으로 복원 확인.
- 후속 조사 후보: off 상태에서 RAG 턴 다음 일반 턴의 프리필 7.5s(139tok) — SWA(non-full) 체크포인트 되감기 비용으로 추정. 실사용에서 RAG↔일반이 번갈아 오면 재현 가능.

