# LLM 요청 종류별 KV 슬롯 고정(id_slot) — 설계

작성일: 2026-08-21 (구현 중 실측으로 3.2 개정 — "개정" 표기)
대상: OpenMascotAI_Server (Core/llm_handler · Core/LlamaCpp/server_args · Core/manager/supervisor_launch)

## 1. 배경 (실측)

2026-08-21 서버 응답 지연 조사(실제 `handle_chat`/`handle_observe` 계측, llama.cpp
win-vulkan-b10509, gemma-4 31B q4_0 + LoRA + MTP, RTX A6000)에서 다음을 확인했다.

- llama-server는 `-np` 미지정 → **자동 4슬롯 + kv_unified**(로그: `n_slots = 4,
  n_ctx_slot = 10240, kv_unified = 'true'`). 요청에 슬롯을 지정하지 않으면 서버가
  "직전 프롬프트와 앞부분이 가장 많이 겹치는 슬롯"(LCP 유사도 > 0.10)을 고른다.
- 관찰(observe) 프롬프트는 채팅과 **페르소나(약 1,275토큰)** 를 공유하므로 유사도
  0.67로 **채팅이 쓰던 슬롯을 재사용**하고, 페르소나 뒤의 채팅 히스토리 KV를 관찰
  내용으로 덮어쓴다(로그: `selected slot by LCP similarity, f_sim_best = 0.668,
  f_keep = 0.601`). 이어지는 채팅은 `cache_n = 1275`까지만 재사용되어 히스토리
  880~972토큰을 재처리한다 — **채팅 +2.3~3.0s, 관찰도 매번 +2.2~2.7s**.
- 본래 이를 구제하는 RAM 프롬프트 캐시(`--cache-ram`)는 멀티모달(mmproj) 구성에서
  동작하지 않는다(로그에 저장/복원 기록 없음).
- 실사용(RealTalk 켜짐: 화면이 바뀌면 5초마다 관찰)에서는 거의 모든 채팅 턴이 이
  비용을 낸다.

목표: 요청 종류별로 슬롯을 **고정**해 관찰·요약·알림이 채팅의 KV 캐시를 덮지 않게
한다. 기대 효과는 관찰이 켜진 상태에서 채팅 턴당 2~3초, 관찰 턴당 2~3초 단축.

## 2. 검토한 대안

- **A. 요청별 `id_slot` 고정 + `-np` 명시 + 슬롯별 독립 KV (채택, 3.2 개정 반영)** —
  결정적, 코드 변경 최소(페이로드 키 1개 + 기동 인자).
- B. `--slot-prompt-similarity` 임계값 상향 — 유사도가 히스토리 길이·RAG 주입에 따라
  0.52~0.95로 흔들려(실측) 엉뚱한 슬롯 선택이 재발. 기각.
- C. 관찰용 llama-server 인스턴스 분리 — 확실하나 VRAM 2배(+24GB). 기각.

### 2.1 (개정) unified KV에서는 슬롯 고정이 무효 — 실측

처음 설계는 "자동 4슬롯 + kv_unified 유지, `-c`에 예비분 4096"이었다. 구현 후 e2e
재실측에서 **관찰(슬롯 1) 뒤 채팅(슬롯 0)이 `cache_n = 0`** 으로 오히려 악화됐다.
분리 실험(`slot_probe*.py`, 같은 모델·LoRA·MTP):

| 구성 | 다른 슬롯 요청 뒤 채팅 슬롯 캐시 | VRAM(기동 직후) |
|---|---|---|
| `-np 4 --kv-unified -c 14336` (처음 설계) | **사라짐(0)** — 이미지 요청이든 텍스트 요청이든 동일 | 25.4GB |
| 위 + `--swa-full` | 사라짐(0). 단, 요청당 고정비 748→142ms, 콜드 pp 3.9→2.5s(부수 발견) | 33.0GB(+7.6) |
| `-np 4 --no-kv-unified -c 4×10240` | **보존(1711)**, 관찰 슬롯도 보존(1611) | 28.7GB |
| `-np 2 --no-kv-unified -c 2×10240` | **보존**, 관찰 슬롯도 보존 | **24.7GB** |

결론: unified KV는 한 시퀀스 처리가 끝나면 다른 시퀀스의 캐시를 지운다(원인은
llama.cpp 내부 — 본 스펙 범위 밖, 현상만 고정). **슬롯별 독립 KV(`--no-kv-unified`)**
가 필수이고, 그 경우 `-c`가 슬롯 수로 균등 분할되므로 `-c = 슬롯 수 × CONTEXT`.
`-np 2`는 VRAM이 현재(unified)보다 오히려 낮아 채택. `-np 4`는 +4GB라 기각 —
대신 관찰·요약·알림·피드백이 슬롯 1을 공유하며, 드문 요약/알림이 관찰 캐시를 덮는
비용(다음 관찰 +2.5s)만 감수한다. 채팅(슬롯 0)은 무엇에도 덮이지 않는다.

## 3. 설계

### 3.1 슬롯 배정 (`Core/llm_handler.py`)

- 상수(모듈 공개): `SLOT_CHAT = 0`, `SLOT_OBSERVE = 1`, `SLOT_SUMMARY = 1`,
  `SLOT_MISC = 1`(알림·피드백). 상한 `LLM_N_SLOTS = 2`는 `Core/LlamaCpp/server_args.py`
  에 두고 테스트가 "채팅은 슬롯 0 단독, 나머지는 0이 아니고 범위 안"을 고정한다
  (server_args는 llm_handler를 모르므로 순환 import 없음).
- `_execute_llm_request(messages, image_paths=None, use_think=False, json_schema=None,
  temperature=None, id_slot=SLOT_CHAT)` — payload에 `"id_slot": id_slot`을 항상 넣는다.
- `generate_llm_response`: OBSERVE → `SLOT_OBSERVE`, CHAT → `SLOT_CHAT`,
  FEEDBACK/NOTIFICATION → `SLOT_MISC`. `run_summary_request` → `SLOT_SUMMARY`.
- 워밍업 ping(`Core/server/app.py`)은 건드리지 않는다(1토큰, 캐시 가치 없음).

### 3.2 기동 인자 (개정) (`Core/LlamaCpp/server_args.py`, `Core/manager/supervisor_launch.py`)

- `server_args.py`: `LLM_N_SLOTS = 2`, `llm_total_context(context) = LLM_N_SLOTS × context`.
  `build_server_args(...)`가 `-np <LLM_N_SLOTS>`와 `--no-kv-unified`를 **항상** 넣는다.
- `supervisor_launch._build_llm_invocation`: `-c = llm_total_context(align_context(CONTEXT))`.
  UI의 CONTEXT, 히스토리 예산(`HISTORY_BUDGET_RATIO`), `_execute_llm_request`의
  max_tokens 계산은 **그대로**(채팅 슬롯이 CONTEXT를 온전히 가지므로 채팅 의미 불변).
- ASR 인스턴스(`build_asr_args`)는 별도 프로세스라 변경 없음.

### 3.3 오류·경계

- `id_slot`가 `-np` 범위 밖이면 llama-server가 400을 돌려주므로, 테스트로
  "모든 SLOT_* < LLM_N_SLOTS"를 고정한다.
- 같은 슬롯에 요청이 겹치면 llama-server가 큐잉한다. 지금도 `model_lock`이 프로세스
  내 요청을 직렬화하므로 동작 변화 없음.
- 슬롯 1은 관찰(≈1.9k)·요약(≈1.5k)·알림이 번갈아 쓰며 서로 덮는다 — 의도된 절충
  (2.1). 슬롯당 컨텍스트는 CONTEXT라 용량 문제는 없다.

### 3.4 테스트

- `tests/test_llm_handler.py`: CHAT/OBSERVE/NOTIFICATION/FEEDBACK 각각 payload
  `id_slot`(`_call_llama_server` fake로 payload 포착), `run_summary_request`의
  `SLOT_SUMMARY`, 채팅 단독·범위 가드.
- `tests/test_server_args.py`: `-np 2`·`--no-kv-unified`(그리고 `--kv-unified` 부재),
  `llm_total_context`.
- `tests/manager/test_supervisor_launch_ctx.py`: `_build_llm_invocation`의
  `-c = 2 × align(CONTEXT)`.
- 실측 검증: e2e 벤치 재실행 — 관찰 뒤 채팅의 `cache_n`이 직전 채팅 길이(≈1,970~2,180)로
  유지되고 prompt 처리 ≈1.0~1.5s(기존 3.0s).

## 4. 범위 밖 (사용자 결정)

MTP 끄기, RAG 라우터 가드, LLM→TTS 스트리밍 파이프라인은 이번 작업에서 제외한다.
`--swa-full`(요청당 고정비 -0.6s, 콜드 pp -35%; VRAM +7.6GB)은 별도 검토 과제로 기록만 한다.

## 5. 구현 결과 (2026-08-21)

- 커밋: 88251e9(-np/kv 플래그·컨텍스트 함수) → 79aa867(-c 계산) → 08178b7(id_slot 배정) →
  **5e900cb(실측 반영: -np 2 --no-kv-unified, -c = 2×CONTEXT, 슬롯 1 공유)**.
- 테스트: 전체 960 통과(슬롯 고정 관련 신규 9개 포함).
- 실측(e2e 벤치, 같은 DB 설정, 관찰 2회 뒤 채팅):

| 구성 | 관찰 뒤 채팅 `cache_n` | 재처리 토큰 | prompt 처리 |
|---|---|---|---|
| 변경 전(자동 4슬롯 unified, 슬롯 미지정) | 1,275 | 972 | 3.04s |
| 처음 설계(unified + id_slot) | 0 | 2,244 | 4.87s |
| **최종(-np 2 non-unified + id_slot)** | **2,036** | **253** | **1.63s** |

  관찰 슬롯도 자기 캐시를 유지(observe#1 `cache_n = 1564`). VRAM 24.7GB(변경 전 25.4GB).
- 남은 비용은 범위 밖 항목(Vulkan 요청당 고정비 ~0.3s+소량 배치, RAG 검색, MTP+LoRA, 직렬 파이프라인).
