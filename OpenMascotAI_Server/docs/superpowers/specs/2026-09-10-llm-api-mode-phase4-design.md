# LLM API 모드 4차 설계 — 저사양 프리셋 버튼·GPU 카드 예상 VRAM·컨셉 자동 생성 API화

작성일: 2026-09-10
대상: `OpenMascotAI_Server` (Core/hardware·Core/ai/providers·Core/manager·Ui/web). 클라이언트 변경 없음.
선행: 1차 `2026-09-10-llm-api-mode-design.md` §1-2(단계 분해), 2차·3차(모두 main 병합).

## 1. 배경·목표
API 모드는 그래픽카드 메모리가 부족한 사용자를 위한 것인데, 지금은 (1) 보조 모델(TTS·감정·ASR)을 CPU로 빼려면
세 탭을 돌아다녀야 하고, (2) 이 설정으로 실제로 뜰지 미리 알 방법이 없으며(실측 메모: TTS 1.9GB·감정 0.6GB·
ASR 1.9GB), (3) 컨셉 자동 생성은 로컬 llama-server를 임시로 띄우는 구조라 API 모드에서 409로 막혀 있다.

목표: 저사양 프리셋 버튼 하나로 보조 모델을 CPU/끄기로 바꾸고, LLM 탭 GPU 카드에 슬롯별 예상 VRAM을 보여주며,
API 모드에서도 컨셉 자동 생성이 되게 한다.

### 1-1. 결정 사항(사용자 확정, 2026-09-10)
- **A안: 저사양 버튼은 모니터링 탭 토글 옆, 보조 모델만 바꾼다.** LLM 모드는 건드리지 않아 로컬·API 어느 모드에서도
  쓴다. 되돌리기 버튼은 두지 않는다(각 탭에서 라디오를 되돌리면 된다).
- **A안: 예상 VRAM의 LLM 몫 = GGUF 파일 크기 + KV 캐시(GGUF 헤더 기반 계산) + mmproj 등.** 파일 크기만 보는
  근사(B)나 고정 계수(C)는 채택하지 않는다.
- **A안: 컨셉 생성 API화는 관리 서버가 프로바이더를 직접 호출한다.** 메인 서버 위임(B)은 채택하지 않는다.
  관리 서버는 여전히 `Core.ai.llm_handler`를 import하지 않는다.
- 로컬 모드 동작은 바뀌지 않는다(회귀 0). 기본은 로컬이다.

## 2. 저사양 프리셋 버튼

### 2-1. 위치·모양
모니터링 탭 상단 카드, 로컬/API 세그먼트 토글 오른쪽에 `<button id="mon-low-vram">저사양</button>`.
툴팁: "TTS를 CPU로(꺼져 있으면 그대로), 감정분석을 CPU로, 음성인식을 끕니다. 설정 적용을 눌러야 반영됩니다."

### 2-2. 동작
1. 클릭 → (5의 dryRun 검사 뒤) `confirm("TTS→CPU, 감정분석→CPU, 음성인식 끄기로 바꿉니다(TTS가 꺼져 있으면 그대로).
   설정 적용을 누르면 반영됩니다. 계속할까요?")`.
2. 확인 → `window.dispatchEvent(new CustomEvent("oma:apply-low-vram-preset", { detail: { dryRun: false, changed: 0 } }))`.
   탭끼리는 import하지 않는 기존 관례대로 window 이벤트로 넘긴다.
3. 구독:
   - `tabs/ttsfilter.js`: TTS가 GPU(1)면 `setTtsMode(2)`(CPU로); 꺼짐(0)은 유지 — 꺼짐은 이미 CPU보다 낮은
     상태라 되살리지 않는다(리뷰 결정 2026-09-10). + `setRadio("tf-filter-use", false)`.
   - `tabs/asr.js`: `setRadio("asr-enable", false)`.
   폼만 바꾼다. 서버 호출·저장은 하지 않는다. 라디오를 프로그램적으로 바꾸면 change 이벤트가 오지 않으므로 각 탭이
   종속 그룹 동기화(`updateTtsUiState`·`syncFilterGpuSlots`·`updateAsrUiState`)를 명시로 부른다.
4. 기존 dirty 폴링(1초)이 `collectConfig()` 변화를 감지해 "설정 적용" 버튼을 강조한다. 사용자가 적용을 누르면
   평소처럼 저장·재시작으로 반영된다.
5. "이미 저사양" 판정: 이벤트 `detail`은 `{ dryRun: bool, changed: 0 }`이고 디스패치는 동기라 핸들러가 `detail.changed`를
   채울 수 있다. 각 탭은 자기 값이 목표와 다를 때만(TTS는 GPU일 때만 — 꺼짐은 목표 충족으로 본다) `changed += 1`하고,
   `dryRun`이 아니면 실제로 바꾼다. monitoring.js는 먼저 `dryRun: true`로 쏴서 `changed === 0`이면 확인창 없이 System
   로그에 "이미 저사양 설정입니다 (TTS CPU 또는 끄기 · 감정분석 CPU · 음성인식 끄기)" 한 줄을 남기고 끝낸다.
   0이 아니면 1의 확인창 → 2의 실제 디스패치 순서다.
6. 로컬·API 모드 무관하게 같은 동작. 서버 실행 중에도 누를 수 있다(폼만 바뀐다).

### 2-4. 원래대로 버튼·API 모드 한정(사용자 결정 2026-09-11, A안)
병합 뒤 사용자 피드백: "저사양해놓고 다시 돌아가는 게 번거롭다", "API 모드일 때만 보이게". §1-1의 "되돌리기 버튼은
두지 않는다"를 뒤집는다.
- **표시 조건**: `저사양`·`원래대로` 두 버튼 모두 LLM 탭 화면이 API일 때만 보인다(`oma:provider-mode-view`의 폼 모드 —
  모니터링 토글 강조와 같은 기준). 로컬 화면이면 `hidden`. 첫 프레임은 `status.provider_mode`로 시드한다.
- **기억**: 저사양을 실제 적용할 때(dryRun 아닌 디스패치) 각 탭 핸들러가 바꾸기 **직전 값**을 `detail.prev`에 넣는다
  (`prev.TTS_MODE`, `prev.FILTER_USE_GPU`, `prev.ASR_ENABLED` — 바꾼 항목만). monitoring.js가 이를
  `localStorage["oma.lowVramPrev"]`에 JSON으로 합쳐 저장한다(이미 저장된 키는 덮지 않는다 — 저사양을 두 번 눌러도 최초
  원값이 남게). 저장은 try/catch(pywebview·프라이빗 모드 대비).
- **원래대로 동작**: 클릭 → 저장된 prev를 읽는다(없으면 고사양 기본값 `{TTS_MODE: 1, FILTER_USE_GPU: true,
  ASR_ENABLED: true}`) → dryRun 프로브 `oma:apply-vram-restore {dryRun: true, values, changed: 0}` → `changed === 0`이면
  로그 "이미 원래 설정입니다" → 아니면 확인창 "TTS·감정분석·음성인식을 저사양 이전 설정으로 되돌립니다(기억된 값이
  없으면 GPU 기본값). 설정 적용을 누르면 반영됩니다. 계속할까요?" → 실제 디스패치 → 성공 로그 → `localStorage` 키 삭제.
  각 탭 핸들러는 `values`에 자기 키가 있고 현재 값과 다를 때만 `changed += 1`하고(dryRun 아니면) 적용 + 종속 그룹 동기화.
- llm.js는 `oma:apply-vram-restore`도 구독해(dryRun 아닐 때) 예상 VRAM을 재조회한다.
- 테스트: 정적 계약(두 버튼 id `mon-low-vram`·`mon-vram-restore`, 이벤트 이름, `localStorage` 키, 표시 조건이
  `provider-mode-view`를 따름), 헤드리스(로컬 화면에서 두 버튼 hidden → API 전환 시 표시 → 저사양(직전 값 TTS GPU·감정
  GPU·ASR 켜기 기억) → 원래대로 → 세 값 복원·키 삭제 → 기억 없을 때 원래대로 → GPU 기본값 → 이미 원래면 로그).

### 2-3. 테스트
- 정적 계약(`tests/test_web_ui_static.py`): `mon-low-vram`·`oma:apply-low-vram-preset`가 monitoring.js·ttsfilter.js·
  asr.js에 모두 있음, 확인창 문구.
- 헤드리스(스크래치 하네스): 클릭 → 세 탭 값 변경 → 1.5초 내 apply 버튼 dirty → 적용 → `/api/config`에 세 값 반영 →
  다시 클릭 시 "이미 저사양 설정입니다" 로그.

## 3. GPU 카드 예상 VRAM

### 3-1. 계산 모듈 `Core/hardware/vram_estimate.py`(순수 함수)
- `read_gguf_meta(path) -> Optional[GgufMeta]`: GGUF v2/v3 헤더의 KV 메타데이터만 읽는다(텐서 데이터 미접근).
  필요한 키: `general.architecture`, `{arch}.block_count`, `{arch}.attention.head_count`, `{arch}.attention.head_count_kv`
  (없으면 head_count), `{arch}.attention.key_length`·`value_length`(없으면 `embedding_length / head_count`),
  `{arch}.attention.sliding_window`(있으면 SWA 모델). 배열 값은 첫 원소만 쓰거나 건너뛴다(레이어별 배열은 평균).
  레이어 구조 키(있을 때만): `{arch}.attention.sliding_window_pattern`(bool 배열 True=SWA → SWA 레이어 수와
  SWA/전역 그룹별 `head_count_kv` 평균; 정수 N이면 SWA = layers − layers//N), `{arch}.attention.key_length_swa`·
  `value_length_swa`, `{arch}.full_attention_interval`(하이브리드: layers//N 층만 토큰별 KV, SSM 상태는 미포함).
  원치 않는 키의 값은 seek로 건너뛴다(조기 종료 없음).
  파일이 없거나 매직이 다르거나 파싱 예외면 None. 결과는 (경로, size, mtime) 키로 프로세스 캐시.
- `kv_bytes_per_token(meta, cache_type) -> int`: `layers × head_count_kv × (key_length + value_length) × bytes`
  (전역·SWA 그룹을 각자의 헤드·차원으로 합산). bytes = f16 2.0 / q8_0 1.0625 / q4_0 0.5625(블록 스케일 포함).
  SWA 모델은 `--swa-full`이 아니면 SWA 레이어의 셀 수를 llama.cpp iswa 규칙으로 제한한다(`swa_cache_tokens`):
  `--no-kv-unified` 고정이라 스트림 = 슬롯이고 총 셀 = `LLM_N_SLOTS × min(n_ctx_total // LLM_N_SLOTS,
  sliding_window + n_ubatch 512)` — 실측 기울기(-np 2/c 20480 → -np 4/c 40960 +4.0GB)와 일치.
  레이어 패턴을 모르면 절반을 SWA로 가정하고 근사임을 표기한다.
- `estimate_llm_mb(*, model_path, mmproj_path, mtp_path, lora_path, n_ctx_total, cache_type, n_gpu_layers, backend)`
  → `{"weights", "kv", "overhead", "total"}`(MB). weights = 파일 크기 합. kv = `kv_total_bytes(...)`
  (n_ctx_total = `server_args.llm_total_context(CONTEXT)` = 슬롯 수 × 컨텍스트). overhead = 컴퓨트 버퍼 고정비
  512MB(≈ n_ubatch × (n_embd + n_vocab) × 4B = 512 × (5376 + 262144) × 4 ≈ 522MiB) + mmproj가 있으면
  `MMPROJ_COMPUTE_MB=1024`(clip 컴퓨트 버퍼, SigLIP 896px mmproj 로그 ≈ 1132MB) + (backend가 cuda면 250MB).
  `n_gpu_layers`가 0 이상이고 `block_count`보다 작으면 **모델 파일** weights·kv에 `n_gpu_layers / block_count`를
  곱한다(-1 = 전체; mmproj·LoRA·MTP는 -ngl과 무관하게 전량). meta가 None이면 kv는 None(UI "KV 미상")이고
  total은 weights+overhead.
- 보조 상수(실측 2026-09-10, `Core/hardware/vram_estimate.py` 상단 표): `TTS_GPU_MB=1950`, `EMOTION_GPU_MB=600`,
  `ASR_MB={"0.6b": 1900, "1.7b": 3200}`, `SPEAKER_MB=0`, `CUDA_CONTEXT_MB=250`(ASR이 CUDA로 뜨면 가산).
- `estimate_per_gpu(cfg: dict, gpus: list) -> dict`: `cfg`는 `/api/config` 스냅샷과 같은 키의 dict(폼 값).
  `gpu_roles.role_requests(...)`+`assign_roles`로 GPU별 역할을 정하고, LLM 몫은 선택 GPU가 여럿이면 `GPU_SPLIT`
  (tensor-split 비율 문자열, 비면 균등)로 나눈다. 반환:
  `{"gpus": [{"gpu_id", "gpu_name", "capacity_mb", "items": {"llm": mb|None, "tts", "emotion", "asr"}, "total_mb",
  "ratio", "level": "ok"|"warn"|"over"}], "llm": {...estimate_llm_mb 결과 또는 None}, "notes": [str]}`.
  level: ratio ≥ 1.0 → over, ≥ 0.9 → warn. API 모드(`LLM_PROVIDER_MODE == "api"`)면 llm 항목이 None이고 배정에서도
  빠진다(gpu_roles가 이미 그렇게 한다). 모델 경로가 비거나 파일이 없으면 llm None + note "LLM 모델 미지정".
  `MMPROJ_PATH`가 비면 기동과 같이 모델 폴더에서 `*mmproj*.gguf`를 찾아 쓴다(`find_mmproj_file`). LLM 추정이 있는데
  배정된 GPU가 없으면(`GPU_INDEX` 빈 값·목록에 없는 id) 기동의 가시성 규칙(제한 없음)과 같이 모든 GPU 균등 분할 +
  note. 라우트가 임의 JSON을 받으므로 bool 항목(`SWA_FULL`·`MTP_ENABLED`·`FILTER_USE_GPU`·`ASR_ENABLED`)은
  bool/숫자/"true"/"1"/"yes"를 모두 참으로 본다.

### 3-2. 검증 앵커
실측(`server_args.py` 상단 주석): gemma-4 31B, f16 KV, `-np 2 -c 20480` → 24.7GB; `-np 4 -c 40960` → 28.7GB
(둘 다 mmproj 포함 구성; 24.7GB는 24700MiB로 비교 — GB/GiB 차 ±3.5%는 허용 범위 안).
테스트는 실제 GGUF 없이 합성 메타(실제 헤더 덤프: 60층, SWA 50층 16헤드×(256+256), 전역 10층 4헤드×(512+512),
sliding_window 1024)와 파일 크기 상수(모델 16833·mmproj 1145MiB)로 `-c 20480` 총 추정이 ±15% 안인지, 그리고
두 점(-np 2/c 20480 → -np 4/c 40960; -np도 다르므로 `n_slots` 인자로 재현)의 KV 증가가 실측 기울기 +4000MiB의
±25% 안인지 본다. 개발 PC에 `Models/LLM/**/gemma-4*.gguf`가 있으면 실파일로도 같은 앵커를 돈다(없으면 skip).
실기 검증은 §6 체크리스트.

### 3-3. 라우트 `POST /api/llm/vram-estimate`(관리 서버, 새 `Core/manager/routes/vram.py`(기존 `routes/llm_api.py`는 API 프리셋·키 전용이라 분리))
- 본문: 폼 config dict(`collectConfig()` 결과 그대로). 응답: `estimate_per_gpu(body, gpu_info.get_all_vram_info())`.
- 계산은 `asyncio.to_thread`(파일 stat·헤더 읽기). 예외는 500 대신 `{"gpus": [], "llm": None, "notes": ["추정 실패: …"]}`.
- 헤더 파싱 캐시 덕에 반복 호출은 수 ms.

### 3-4. UI(LLM 탭 GPU 카드, `Ui/web/js/tabs/llm/gpu.js` + `llm.js`)
- 각 슬롯 줄 아래 `<div id="llm-gpu-est-{slot}" class="muted gpu-est"></div>`:
  "예상 10.2 / 12.0GB (LLM 6.3 · TTS 1.9 · ASR 1.9)". level warn → 클래스 `gpu-est-warn`(주황) + "⚠ 부족 예상",
  over → `gpu-est-over`(붉음) + "⚠ 기동 실패 가능성 높음". LLM kv가 None이면 "LLM 6.3(KV 미상)".
- 갱신: llm.js가 `collectConfig()` 결과를 0.5초 디바운스로 `POST /api/llm/vram-estimate`에 보낸다. 트리거 =
  LLM 탭의 폼 `input/change` 이벤트 + `oma:apply-low-vram-preset` + 탭 표시(`oma:tab-shown` llm) + GPU 목록 변경.
  다른 탭(TTS·ASR)의 값도 계산에 들어가므로, 탭 전환 시 1회 재계산으로 충분하다(폴링 없음).
- 응답 순번 가드(3차 사용량 카드와 같은 `seq` 패턴).
- 카드 하단 안내: "가중치+KV 캐시 기준 근사치입니다. 드라이버·다른 프로그램 사용분은 포함되지 않습니다."
- API 모드: LLM 항목 없이 보조 모델 합계만("예상 2.5 / 12.0GB (TTS 1.9 · 감정 0.6)").

### 3-5. 테스트
- `tests/hardware/test_vram_estimate.py`: 합성 GGUF 파일(헤더만, 임시 파일) 파싱, 키 없음/깨진 매직 → None,
  kv 공식(앵커 ±15%), cache_type 계수, n_gpu_layers 비율, SWA 제한, `estimate_per_gpu` GPU 배정·분할·API 모드
  LLM 제외·모델 미지정 note·level 판정.
- 라우트: 정상 응답 형태, 예외 시 notes.
- UI 정적 계약: `llm-gpu-est-`·`/api/llm/vram-estimate`·`gpu-est-warn`·`gpu-est-over`·디바운스·seq.

## 4. 컨셉 자동 생성 API화

### 4-1. 1회성 호출 헬퍼 `Core/ai/providers/oneshot.py`
- `complete_once(messages: list, *, max_tokens: int, purpose: str = PURPOSE_CONCEPT, timeout: float = 60,
  temperature: float | None = None) -> str`. `temperature`가 주어지면 초기 payload에 넣는다(openai_compat의 setdefault가
  존중, Anthropic은 temperature를 보내지 않으므로 무해). `timeout`은 HTTP 경로의 requests 타임아웃이자 own_transport의
  `p.complete(..., timeout=timeout)`로도 전달된다 — 어댑터는 그 값으로 **자동 재전송 없이 1회만** 보낸다(`LlmProvider.complete`
  시그니처에 선택 인자 `timeout=None` 추가, None이면 어댑터 기본: Anthropic SDK 60s·max_retries=2, Responses (10,60)·
  429/5xx/연결 오류 2회 재시도). Anthropic은 `client.with_options(timeout=, max_retries=0)`, Responses는 requests timeout으로
  쓰고 읽기 시간 초과는 재시도하지 않는다 — 긴 비스트리밍 생성이 60s를 넘기면 SDK가 최대 3회 재전송해 서버측에서 이미
  생성·과금된 요청이 중복(최대 3배)되던 문제 방지(Task 6 리뷰).
- API 모드 전용: `server_config.is_api_mode()`가 아니면 `registry.active()`보다 먼저 `RuntimeError` — 로컬 프로바이더의
  `chat_url()/headers()`는 `llm_handler`를 지연 import하므로 관리 프로세스에서 부르면 안 된다. (`capabilities.http_retry`는
  Anthropic도 False(own_transport)라 판정 기준으로 쓰지 않는다.)
- `registry.active()`로 프로바이더를 얻는다. `p.headers()`는 한 번만 받아 키 검사와 전송에 같이 쓴다(secrets 조회 1회).
  `requires_key`인데 헤더가 비면 `LLMUnauthorized`.
- own_transport(`capabilities.own_transport`)면 `p.complete(payload, purpose, cancel=None, timeout=timeout)`의 message content.
- 아니면 payload = `{"model": p.model_name(), "messages", "max_tokens", "stream": False}` → `p.transform_payload(payload,
  purpose)` → `requests.post(p.chat_url(), json=payload, headers, timeout)`. 응답 400이면 `p.retry_payload(err, payload)`
  (실제 계약: `requests.HTTPError`와 직전 payload)가 새 payload를 주는 동안 최대 3회 재시도(기존 사다리 그대로:
  추론 모델의 max_tokens 거부·response_format 등); `LLMSwitchTransport`를 던지면 원 payload로 own_transport(`complete`)로
  넘어간다. 401/403 → `LLMUnauthorized`, 그 외 비200 → `RuntimeError("HTTP nnn — 본문 앞 200자")`, 200인데 JSON이 아니면
  `RuntimeError("응답이 JSON이 아닙니다 …")`.
- 응답 본문의 `<think>…</think>`는 제거(닫히지 않은 블록도), `finish_reason == "length"`면 경고 로그 한 줄(반환은 그대로).
- 스트리밍·취소·원장 기록 없음(사용자가 버튼을 눌러 기다리는 1회 호출이라 3차 usage 집계에서 제외). 모니터링 탭 **API 사용량** 카드에 컨셉 자동 생성 호출은 집계에 포함되지 않는다(README에도 같은 문구). `llm_handler`를
  import하지 않는다(`tests/ai/test_anthropic_native.py::test_manager_import_does_not_load_sdk` 확장으로 고정).
- `base.py`에 `PURPOSE_CONCEPT = "concept"` 추가, `openai_compat.API_MAX_TOKENS[PURPOSE_CONCEPT] = 2048`(gpt-5.x
  chat/completions·Responses는 reasoning 토큰이 max_completion_tokens/max_output_tokens 안에서 차감돼 1024면 본문이
  비거나 잘릴 수 있음; Anthropic은 thinking 미사용이라 무관). `openai_compat.transform_payload`는 미지 purpose를 기본
  처리한다(도구 없음·JSON 강제 없음).

### 4-2. `Core/manager/concept_gen.py` 분기
- `generate()` 첫머리에서 `server_config.is_api_mode()`면: 서버 실행 중 검사·`_lock` 외 모델 경로 검사·임시 llama-server를
  모두 건너뛰고 `_run_generation_api(messages, bus)`를 부른다. `_lock`은 그대로(중복 생성 방지). 검사 순서는
  `_lock.locked()` → alive(로컬만) → 락 안에서 모델 ID(API)/모델 경로(로컬). 타임아웃(`wait_for`, COMPLETE_TIMEOUT_S+5)
  시 락은 해제되고 워커 스레드는 어댑터/requests 타임아웃(COMPLETE_TIMEOUT_S)까지 진행한다.
- `_run_generation_api`: `_publish(bus, "api", f"{API.PRESET} · {API.MODEL}")`(UI "외부 API 호출 중… — anthropic · claude-…")
  → `asyncio.to_thread(oneshot.complete_once, messages, max_tokens=API_GEN_MAX_TOKENS(2048, openai_compat 상한과 동일 —
  로컬 GEN_MAX_TOKENS=1024와 별도), timeout=COMPLETE_TIMEOUT_S, temperature=GEN_TEMPERATURE)` → 빈 문자열이면
  `ConceptGenError("모델 응답이 비었습니다 — …")`. error 스테이지 detail은 사용자 문구 전체(`str(err)`, 로컬 경로와 동일).
- 오류 매핑: `LLMUnauthorized` → `ConceptGenError(f"API 키를 먼저 저장하세요 (LLM 탭) — {e}")`(키 없음/401/403 구분);
  `API_MODEL` 비면 `ConceptGenError("LLM 탭에서 모델 ID를 고르세요")`; `asyncio.TimeoutError`·`requests.Timeout` →
  `ConceptGenError(f"컨셉 생성이 {COMPLETE_TIMEOUT_S}초 안에 끝나지 않았습니다")`; 그 외 예외 →
  `ConceptGenError("API 호출 실패 — …")`; 취소(BaseException)는 error 스테이지만 남기고 그대로 올린다.
- 로컬 모드 경로는 한 줄도 바꾸지 않는다.

### 4-3. 라우트·UI
- `Core/manager/routes/character.py`: API 모드 409 분기 제거.
- `Ui/web/js/tabs/character.js`: API 모드 버튼 비활성·툴팁 제거. 별도 span 없이 기존 `#ch-generate-status`를 재사용해
  API 모드면 "API 모드: 외부 서비스로 생성합니다(토큰 과금)", 로컬 모드·서버 구동 중이면 기존 "서버 구동 중에는 생성할 수
  없습니다 — 서버 정지 후 사용", 로컬 유휴면 빈 문자열. 버튼 게이트는 `(!apiMode && serverRunning) || busy`.
  `status.provider_mode` 구독은 그대로 쓴다. `STAGE_TEXT`에 `api: "외부 API 호출 중…"`. 요청 직후 `refreshGate`가
  완료/실패 문구를 덮지 않도록 `refreshGate(keepText=true)`(기존 결함 수정).

### 4-4. 테스트
- `tests/ai/test_oneshot.py`: HTTP 경로(가짜 requests — 200, 400→retry_payload 사다리 2회 후 200, 3회 초과 실패,
  401), own_transport 경로(가짜 프로바이더 `complete`), 키 없음 → LLMUnauthorized, `llm_handler` 미import.
- `tests/manager/test_concept_gen.py`(기존 파일 확장): API 모드에서 서버 alive여도 생성되고 `_spawn_llama`가 호출되지
  않음, 오류 매핑 3종, 로컬 모드 기존 테스트 통과.
- 라우트: API 모드 200(oneshot 스텁). UI 정적 계약: `ch-concept-note`·문구 2종·비활성 코드 제거.

## 5. 범위 밖
- 예상 VRAM의 드라이버·데스크톱 사용분, 다른 프로세스 점유 반영(GPU 카드의 실측 used가 그 역할).
- 컨셉 생성의 스트리밍 진행 표시, 취소 버튼.
- 저사양 프리셋의 "되돌리기" 버튼, LLM 모드 자동 전환.
- 로컬 LLM 모델 자동 추천(모델 크기 vs VRAM) — 예상 VRAM이 붙은 뒤 후속 후보.

## 6. 실측 체크리스트(사용자)
1. 모니터링 탭 `저사양` 클릭 → 확인창 → TTS·필터 탭이 CPU, ASR 탭이 끄기로 바뀌고 "설정 적용"이 강조됨. 적용 후
   재시작하면 GPU 카드 실측 사용량이 줄어듦. 다시 클릭하면 "이미 저사양 설정입니다".
2. LLM 탭 GPU 카드에 "예상 N / M GB (LLM · TTS · ASR)" 표시. 서버를 띄운 뒤 모니터링 GPU 카드의 실측 사용량과
   ±15% 안.
3. 컨텍스트를 크게(예: 20480→40960) 바꾸면 0.5초 안에 예상치가 오르고 90%를 넘으면 주황·100% 넘으면 붉게.
4. API 모드로 바꾸면 예상 줄에서 LLM 항목이 빠짐.
5. API 모드(Claude 또는 OpenAI 키)에서 서버 실행 중에 캐릭터 탭 "컨셉 자동 생성" → 성공, 로그에 임시 llama-server
   기동 없음.
6. 로컬 모드 컨셉 생성(서버 정지 상태) 회귀 없음.

## 7. 구현 결과(2026-09-10)

브랜치 `feature/llm-api-mode-phase4`, 커밋(`git log --oneline main..HEAD`, 오래된 순):

```
d4cfb40 feat(providers): 1회성 completion 헬퍼 oneshot.complete_once(활성 프로바이더·retry_payload 사다리·own_transport 전환·llm_handler 미의존) + PURPOSE_CONCEPT
b1d167e feat(hardware): 예상 VRAM 계산 모듈(GGUF 헤더 KV 공식·가중치·고정비·보조 모델 실측 상수·gpu_roles 배정별 합산)
5bea21c fix(providers): oneshot 로컬 모드 가드·concept max_tokens 2048·headers 1회·length 경고·미닫힘 think 제거·비JSON 처리·temperature 인자(Task 5 리뷰 반영)
58bacee fix(hardware): 예상 VRAM KV 공식에 헤더의 레이어 구조 반영(gemma4 SWA 패턴·레이어별 KV 헤드·key_length_swa, qwen35 full_attention_interval, iswa 캐시 토큰 수)
339e0fa fix(providers): oneshot 로컬 가드를 is_api_mode() 기준으로(Anthropic http_retry=False 오차단 수정) + Anthropic 실인스턴스 경로 테스트
e880447 feat(concept): API 모드 컨셉 자동 생성(활성 프로바이더 1회 호출, 서버 실행 중에도 가능) + 라우트 409 제거 + 캐릭터 탭 안내
dd60146 fix(hardware): 예상 VRAM non-unified SWA 셀 규칙·mmproj 컴퓨트 고정비·LLM GPU 미배정 폴백·합성/실파일 앵커(Task 1 리뷰 반영)
c29c97d feat(manager): POST /api/llm/vram-estimate(폼 config → GPU별 예상 VRAM, 실패 시 notes)
97d8d68 fix(concept): own_transport 타임아웃 전달(Anthropic 재시도 과금 방지)·오류 문구 원인 포함·시간 초과 매핑·스테이지 detail(Task 6 리뷰 반영)
13593b1 fix(manager): /api/llm/vram-estimate가 관리 서버 GPU 스냅샷 재사용(열거 단일 스레드 계약) + GPU_LAYERS 관용·mmproj 없음 note(Task 2 리뷰 반영)
5521d7d fix(manager): vram-estimate GPU 열거 폴백 제거·조회 실패 틱에 스냅샷 유지(Task 2 재검토 반영)
cc40a1e feat(ui): LLM 탭 GPU 카드 예상 VRAM 줄(슬롯별 합계·항목·90%/100% 경고, 0.5초 디바운스 조회·순번 가드)
9c8f338 feat(ui): 모니터링 탭 저사양 프리셋 버튼(TTS CPU·감정 CPU·ASR 끄기, dryRun 선검사·확인창·폼만 변경)
f31a2e8 fix(ui): 예상 VRAM 정적 계약 강화 + 모델 목록 도착 뒤 재조회(Task 3 리뷰 반영)
6f73a58 fix(ui): 저사양 프리셋 — TTS 꺼짐 유지(GPU일 때만 CPU)·정적 테스트 핸들러 슬라이스 교정·종속 갱신 계약(Task 4 리뷰 반영)
```
(+ Task 7 문서 커밋이 이 다음에 이어진다.)

전체 스위트: `venv\Scripts\python.exe -m pytest -q -p no:cacheprovider` → **2401 passed, 1 skipped, 1 warning in 49.91s**
(warning = 기존 `pkg_resources` 사용 중단 경고, 이 브랜치와 무관. skipped 1건은 기존 항목. 실파일 앵커 `tests/hardware/test_vram_estimate.py`는 개발 PC에 gemma-4 GGUF가 있어 실제로
실행됐다 — 파일이 없는 환경에서는 그 항목이 skip으로 바뀐다.)

### 헤드리스 점검(Edge CDP, 세션 스크래치 하네스 — 저장소 미포함)
실행 방법: 격리된 관리 앱(임시 data 디렉터리·별도 포트, `pywebview` 대신 headless Edge를 CDP로 붙임)을 띄우고
하네스가 `/api/config` 시드 → 페이지 조작 → DOM·fetch 기록·시스템 로그를 단언한다. 하네스 파일(`e2e_vram.py`·
`e2e_lowvram.py`)은 세션 스크래치에만 있고 저장소에 넣지 않았다.
- `e2e_vram.py` **32/32** — 기동 시 예상 줄(`예상 N / M GB`, LLM·TTS·감정 항목, 빈 슬롯은 빈 줄, notes 없음)·
  기동 직후 apply 버튼 clean(모델 목록 합성 change는 dirty.js가 무시)·컨텍스트 60000 → 1초 안에 갱신 + `gpu-est-over`
  "기동 실패 가능성 높음"·입력 1회당 fetch 1회·연타 5회 → fetch 1회(디바운스)·2048 복귀 시 경고 해제·90% 경계
  `gpu-est-warn` "부족 예상" 도달·API 모드면 LLM 항목 제거(총 2.5GB = TTS+감정)·로컬 복귀 시 LLM 복귀·탭 표시 시 1회
  조회·TTS 끄기 → TTS 항목 제거/켜기 → 복귀·저사양 dryRun은 조회 없음/적용은 1회·GPU 틱에 목록 동일(usage만 변동)이면
  조회 없음, 새 GPU면 1회·늦게 도착한 60000 응답이 2048 결과를 덮지 않음(순번 가드)·조회 실패 → 줄 비움 + notes
  "예상 VRAM 조회 실패" → 복구·모델 미지정 → notes "LLM 모델 미지정" + LLM 항목 없음·window 오류 0.
- `e2e_lowvram.py` **39/39** — 버튼 위치(`#mon-mode` 세그먼트 바로 뒤)·시드(TTS GPU·필터 GPU·ASR 켜짐, 종속 그룹
  활성, apply clean)·클릭 → 프리셋 문구 확인창·버튼 자체는 PUT 없음·폼만 변경(tf-mode 2·필터 no·ASR no, TTS GPU 그룹
  비활성/언어 그룹 유지·필터 GPU 그룹 비활성·ASR 모델/GPU 그룹 비활성)·시스템 로그 "저사양 프리셋을 적용했습니다"·
  1.5초 안에 apply dirty·LLM 탭 예상 줄에서 TTS·감정·ASR 항목 제거 + 재조회·설정 적용 후 `/api/config`
  TTS_MODE=2/FILTER_USE_GPU=false/ASR_ENABLED=false·다른 값 불변·재클릭은 확인창 없이 "이미 저사양 설정입니다"·새로고침
  뒤 값 유지 + 재클릭 동일·부분 상태(TTS만 GPU)도 확인창 → CPU·확인 거부 시 폼 불변·TTS 꺼짐(0)이면 확인창에 "TTS가
  꺼져 있으면 그대로" + tf-mode 0 유지(CPU로 되살리지 않음) + 필터/ASR만 변경·TTS 꺼짐+필터 CPU+ASR 꺼짐이면 확인창
  없이 "이미 …" 로그·window 오류 0.

### 실키 실측
Anthropic(Claude Fable 5.1) API 모드 + 메인 서버 실행 중 → 캐릭터 탭 "컨셉 자동 생성" 2회 성공(22.9s / 31.6s),
임시 llama-server 기동 없음(§6-5 해당). OpenAI·Groq 등 다른 프리셋은 이 세션에서 실측하지 않았다.

### 계획 대비 리뷰에서 바뀐 결정
- **(a) oneshot 로컬 가드는 `is_api_mode()` 기준.** 계획의 `http_retry` 플래그 기준은 Anthropic(`http_retry=False`)까지
  로컬로 오인해 차단했다. `concept` 용도 max_tokens는 2048(`API_GEN_MAX_TOKENS`, 로컬 `GEN_MAX_TOKENS=1024`와 별개).
  own_transport 경로(Anthropic SDK)에도 timeout을 전달해 `client.with_options(timeout=…, max_retries=0)`로 1회만
  보낸다 — SDK 기본 60s·max_retries=2면 긴 생성이 60s를 넘길 때 최대 3회 재전송돼 중복 과금될 수 있어서.
- **(b) KV 공식은 GGUF 헤더의 레이어 구조를 반영한다.** gemma4의 SWA 레이어 패턴·레이어별 KV 헤드 수·`key_length_swa`,
  qwen35의 `full_attention_interval`을 읽고, non-unified iswa 캐시의 SWA 셀 수 규칙(슬롯별 창 크기)을 적용한다. mmproj가
  있으면 clip 컴퓨트 버퍼 `MMPROJ_COMPUTE_MB = 1024`를 고정비에 더한다. 실파일 앵커(gemma-4 + mmproj, -np 2 -c 20480)
  = 예상 23514 / 실측 24700MiB → 비율 0.952(허용 ±15% 안).
- **(c) `/api/llm/vram-estimate`는 관리 서버의 GPU 스냅샷만 쓴다.** 라우트에서 GPU를 직접 열거하지 않는다(열거는
  모니터링 스레드 단일 계약 — NVML/PDH 동시 호출 회피). 스냅샷 조회에 실패한 틱에는 이전 값을 유지해 예상 줄이
  깜빡이지 않는다.
- **(d) 저사양 버튼은 TTS가 꺼져 있으면 그대로 둔다.** TTS는 GPU(1)일 때만 CPU(2)로 바꾸고, 끄기(0)를 CPU로 되살리지
  않는다. 확인창·"이미 저사양" 판정 문구도 이에 맞췄다.
- **(e) 컨셉 생성 API 모드의 검사 순서는 `_lock` → alive(로컬만).** 잠금을 먼저 잡아 동시 요청을 막고, alive 검사는
  로컬 모드에서만 한다. 캐릭터 탭은 별도 span 없이 `#ch-generate-status`를 재사용하고, 요청 직후 `refreshGate(keepText)`
  가 완료/실패 문구를 덮지 않도록 고쳤다(기존 결함).
- **(f) 모델 목록이 늦게 도착하면 합성 change로 예상 VRAM을 재조회한다.** `model_select.refresh()` 끝에서
  `llm-model-select`에 untrusted change 이벤트를 디스패치하고, dirty.js는 untrusted 이벤트를 무시해 apply 버튼이
  더러워지지 않는다.

### 남은 것
§6 실측 체크리스트 6항목(사용자) + Groq 등 기타 프리셋에서 컨셉 자동 생성 확인.

### 후속(2026-09-11): §2-4 원래대로·API 모드 한정 구현
스펙 커밋 9213dc5 다음의 `feat(ui): 저사양/원래대로 버튼 — API 모드에서만 표시, 저사양 직전 값 localStorage 기억·복원
(기억 없으면 GPU 기본값)` 1커밋(브랜치 `feature/low-vram-restore`). 두 버튼을 `<span id="mon-vram-presets">`로 묶어
`renderModeToggle()`이 폼 모드(`oma:provider-mode-view`)가 API일 때만 보이게 하고, 첫 프레임은 `applyStatus`의
`status.provider_mode`로 시드한다(이벤트가 오면 그쪽이 이긴다). 저사양 실제 디스패치의 `detail.prev`에 ttsfilter/asr가
직전 값을 넣고 monitoring.js가 `localStorage["oma.lowVramPrev"]`에 합친다(기존 키 보존·try/catch). 원래대로는
`oma:apply-vram-restore {dryRun, values, changed}`(TTS_MODE는 0/1/2만 인정, 깨진 JSON은 기본값). CSS는
`#mon-vram-presets:not([hidden])`로 묶음 안 간격만 준다(`hidden`을 display 규칙이 깨지 않게). 정적 테스트
`test_web_ui_static.py` 34 passed(기존 `test_phase4_low_vram_preset_contracts` 갱신 + 새 `test_low_vram_restore_contracts`).
헤드리스 `e2e_restore.py`(세션 스크래치, 저장소 미포함) **59/59** — 로컬 화면 hidden(속성 + computed display none) →
API 토글(확인창·`api_model` 시드라 저장 성공) → 표시 → 저사양 → prev 3키 저장·PUT 없음·dirty → 재클릭 "이미 저사양" →
원래대로(스펙 문구 확인창) → 세 값 복원·종속 그룹 활성·키 삭제·성공 로그·예상 VRAM 재조회 1회 → 다시 원래대로 → 다이얼로그
없이 "이미 원래 설정입니다"·조회 없음 → 부분 기억(TTS 꺼짐+감정 CPU에서 저사양 → prev `{ASR_ENABLED}`만 → ASR만 복원) →
두 번 저사양에도 최초 원값 유지 → 깨진 JSON → 기본값 → 기억 없음(키 삭제 뒤) → GPU 기본값·TTS만 CPU였을 때 TTS만 복원 →
확인 거부 시 폼·키 불변 → 설정 적용으로 `/api/config` 왕복(저사양 값 → 복원 값, 모드·모델 불변) → 새로고침(저장 API)에서도
표시·prev 유지·`{TTS_MODE:2}`만 복원·`TTS_MODE:5`는 무시 → 로컬 복귀 hidden → 전환 거부(모델 없음)로 폼만 API여도 표시,
로컬 버튼으로 화면 복귀 시 hidden·window 오류 0. 기존 `e2e_lowvram.py`는 38/39 — 실패 1건은 "버튼이 `#mon-mode` 바로
뒤"라는 옛 위치 단언(이제 묶음 span이 그 자리)이라 의도된 변화.
- 리뷰 Minor 반영(구현 커밋 3311988 다음 `fix(ui): 원래대로 저장값 정화(알려진 키·형 검사)·localStorage 실패 시 세션 메모리
  폴백`): `sanitizeLowVramPrev`가 알려진 3키만 형 검사(TTS_MODE ∈ {0,1,2}, 나머지 boolean)해 유효 키가 없으면 null(→ 기본값),
  읽기·합치기·저장 모두 정화된 값만 다룬다. 모듈 변수 `memPrev` 미러 — 저장 시 localStorage가 throw해도 합쳐 두고 읽기는
  localStorage 값 || memPrev, 삭제는 둘 다. 헤드리스 `e2e_restore.py` **68/68**(추가: 깨진 키만 `{TTS_MODE:5, foo:1}` →
  기본값 적용·키 정리, 섞인 값은 boolean 키만 반영, 저장값 쓰레기 키는 저사양 합칠 때 정화, localStorage 3메서드 throw 상태에서
  저사양→원래대로가 memPrev로 복원·재클릭은 기본값·오류 0).
