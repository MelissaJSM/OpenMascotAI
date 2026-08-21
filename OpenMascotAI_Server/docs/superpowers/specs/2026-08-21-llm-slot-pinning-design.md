# LLM 요청 종류별 KV 슬롯 고정(id_slot) — 설계

작성일: 2026-08-21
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

- **A. 요청별 `id_slot` 고정 + `-np 4`/`--kv-unified` 명시 + `-c` 예비분 (채택)** —
  결정적, 코드 변경 최소(페이로드 키 1개 + 기동 인자). 비용은 VRAM +0.3~0.5GB
  (실측: `-c` 10240→16384에서 +0.5GB, Gemma 4는 대부분 레이어가 슬라이딩 윈도우라 KV가 쌈).
- B. `--slot-prompt-similarity` 임계값 상향 — 유사도가 히스토리 길이·RAG 주입에 따라
  0.52~0.95로 흔들려(실측) 엉뚱한 슬롯 선택이 재발. 기각.
- C. 관찰용 llama-server 인스턴스 분리 — 확실하나 VRAM 2배(+24GB). 기각.

## 3. 설계

### 3.1 슬롯 배정 (`Core/llm_handler.py`)

- 상수(모듈 공개):
  `SLOT_CHAT = 0`, `SLOT_OBSERVE = 1`, `SLOT_SUMMARY = 2`, `SLOT_MISC = 3`
  (알림·피드백 — 둘 다 드물고 짧아 공유). `LLM_N_SLOTS = 4`는 `Core/LlamaCpp/server_args.py`
  에 두고 llm_handler가 import해 상수 범위 테스트에 쓴다(순환 import 없음: server_args는
  llm_handler를 모른다).
- `_execute_llm_request(messages, image_paths=None, use_think=False, json_schema=None,
  temperature=None, id_slot=SLOT_CHAT)` — payload에 `"id_slot": id_slot`을 항상 넣는다.
- `generate_llm_response`: OBSERVE → `SLOT_OBSERVE`, CHAT → `SLOT_CHAT`,
  FEEDBACK/NOTIFICATION → `SLOT_MISC`.
- `run_summary_request`: payload에 `"id_slot": SLOT_SUMMARY`.
- 워밍업 ping(`Core/server/app.py`)은 건드리지 않는다(유휴 슬롯 어디로 가든 무해하고
  1토큰이라 캐시 가치가 없다).

### 3.2 기동 인자 (`Core/LlamaCpp/server_args.py`, `Core/manager/supervisor_launch.py`)

- `server_args.py`: `LLM_N_SLOTS = 4`, `SLOT_RESERVE_TOKENS = 4096` 상수.
  `build_server_args(...)`가 `-np <LLM_N_SLOTS>`와 `--kv-unified`를 **항상** 넣는다
  (자동 슬롯 수·자동 unified에 의존하지 않는다 — 향후 llama.cpp 기본값이 바뀌어도
  슬롯 번호 계약이 유지되도록).
- `supervisor_launch._build_llm_invocation`: llama-server에 넘기는 컨텍스트를
  `align_context(CONTEXT) + SLOT_RESERVE_TOKENS`로 계산한다. UI의 CONTEXT, 히스토리
  예산(`HISTORY_BUDGET_RATIO`), `_execute_llm_request`의 max_tokens 계산은 **그대로**
  (채팅 의미 불변). 예비분 4096은 관찰(≈1.9k) + 요약(≈1.5k) + 알림 여유를 덮는다.
- 계산을 검증 가능하게 `server_args.llm_context_with_reserve(context: int) -> int`
  순수 함수로 두고 `_build_llm_invocation`이 호출한다.
- ASR 인스턴스(`build_asr_args`)는 별도 프로세스라 변경 없음.

### 3.3 오류·경계

- `id_slot`가 `-np` 범위 밖이면 llama-server가 400을 돌려주므로, 테스트로
  "모든 SLOT_* < LLM_N_SLOTS"를 고정한다.
- 슬롯별 동시성: 같은 슬롯에 요청이 겹치면 llama-server가 큐잉한다. 지금도
  `model_lock`이 프로세스 내 요청을 직렬화하므로 동작 변화 없음.
- 공유 KV 총량 초과(채팅 최대 ≈ CONTEXT×0.7+페르소나, +관찰 +요약)는 예비분으로 덮는다.
  예비분을 넘는 경우는 현재와 동일하게 llama-server가 처리한다(스펙 범위 밖).

### 3.4 테스트

- `tests/test_llm_handler.py`: CHAT/OBSERVE/NOTIFICATION/FEEDBACK 각각 payload
  `id_slot`가 정해진 값인지(`_call_llama_server` fake로 payload 포착 — 기존 패턴),
  `run_summary_request`가 `SLOT_SUMMARY`를 보내는지, SLOT_* 전부 `< LLM_N_SLOTS`.
- `tests/test_server_args.py`: `-np 4`·`--kv-unified` 포함, `llm_context_with_reserve`.
- 실측 검증(수동, 구현 후): e2e 벤치 재실행 — 관찰 2회 뒤 채팅의 `cache_n`이 1,275가
  아닌 직전 채팅 길이(≈1,970)이고 prompt 처리 ≈1.0s(기존 3.0s).

## 4. 범위 밖 (사용자 결정)

MTP 끄기, RAG 라우터 가드, LLM→TTS 스트리밍 파이프라인은 이번 작업에서 제외한다.
