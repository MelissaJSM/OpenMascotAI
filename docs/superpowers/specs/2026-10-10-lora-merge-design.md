# LoRA 합치기(텐서 병렬용 합친 모델) 설계

작성 2026-10-10. 사용자 결정: "서버에 LoRA 합치기 기능 추가".

## 1. 배경

- llama.cpp b10903 CUDA 빌드의 `--split-mode tensor`(메타 백엔드)는 런타임 LoRA(`--lora-scaled`)와 함께 쓰면
  `ggml-backend-meta.cpp:537: GGML_ASSERT(ret.axis != GGML_BACKEND_SPLIT_AXIS_UNKNOWN) failed`로 즉사한다
  (종료 코드 0xC0000409 = Windows `abort()`). 서버 PC(RTX 3090×2)와 개발 PC(`GGML_CUDA_DEVICES=2`로 가상 2장)에서 재현.
  메타 백엔드가 본 가중치는 카드별로 쪼개고 LoRA 텐서는 "미러"로 두는데, 둘을 더하는 `ggml_add`에서 분할 상태가 달라 단정에 걸린다.
- 같은 조건에서 MTP 드래프트·mmproj·슬롯 2개(`--no-kv-unified`)·q8_0 KV·불균등 분배·3장(버터플라이 경로)은 모두 정상.
- 업스트림에 LoRA + 텐서 병렬 수정은 없다(2026-10-10 기준). 번들 바이너리에 `llama-export-lora`는 없고, 있어도 F16 중간 파일(27B면 54 GB)을
  거쳐 다시 양자화해야 한다.
- 결론: **LoRA를 가중치에 미리 더한 GGUF(합친 모델)** 를 서버가 직접 만들고, 텐서 병렬일 때는 그 파일을 LoRA 인자 없이 쓴다.

## 2. 사용자 경험

- LLM 탭 → 모델 지정 카드, LoRA 드롭다운 아래 한 줄: `텐서 병렬용 합친 모델: 없음 [만들기]` / `있음 (29.3 GB) [삭제]` /
  `합치는 중 42% — 상태 [취소]` / `지금 모델·LoRA와 다릅니다 [다시 만들기] [삭제]`. LoRA가 `(없음)`이면 줄을 숨긴다.
- 고급 설정의 분할 방식이 텐서 병렬이고 LoRA가 선택됐는데 합친 모델이 없으면(또는 다르면) 분할 드롭다운 옆에 경고 한 줄.
- 서버 기동: 분할 방식이 실제로 tensor이고 LoRA가 있으면 합친 모델을 찾아 `-m`으로 쓰고 `--lora-scaled`는 붙이지 않는다.
  없거나 다르면 **기동 전에 오류로 멈춘다**(자동 폴백 없음 — 사용자 결정): `[진단] 원인/해결`에 만들기·LoRA 없음·레이어 분할 세 길을 적는다.
  Vulkan이거나 카드 1장이면 분할이 layer로 강등되므로 런타임 LoRA를 그대로 쓴다(합친 모델 불필요).
- 합친 파일 위치: `<모델 폴더>/merged/<모델 stem>+<LoRA stem>.merged.gguf`. 하위 폴더라 모델 드롭다운(autoselect, 비재귀)에 섞이지 않는다.
  mmproj·MTP는 모델 폴더의 절대경로로 그대로 넘긴다.

## 3. 병합 규칙 (Core/LlamaCpp/lora_merge.py — 순수 모듈, gguf-py + numpy)

- 입력 검증: LoRA GGUF는 `general.type=adapter`, `adapter.type=lora`, `general.architecture`가 베이스와 같아야 한다. LoRA 텐서는
  `<이름>.lora_a`/`.lora_b` 쌍이어야 하고 F16/F32/BF16만 받는다(양자화 LoRA 거부 — export-lora와 같다). 대상 `<이름>`은 베이스에 있어야 한다.
- 델타: `delta = s · B · A` (numpy: B (n_out, r) @ A (r, n_in)). 베이스 모양과 맞는 방향을 고른다(전치 방향이 맞으면 그쪽 — 임베딩류).
  `s = scale · alpha / rank`(alpha가 0이면 scale) — llama.cpp 런타임(`llama_adapter_lora_weight::get_scale`)·export-lora와 같은 식.
  scale은 서버가 `--lora-scaled`에 넘기는 값과 같다(`server_args.LORA_SCALE` = 8.0, rslora 재현값).
- 되묶기: 대상 텐서는 역양자화 → 델타 더함 → **원래 타입으로 다시 양자화**(F16/BF16/F32·Q8_0·Q4_0/Q4_1/Q5_0/Q5_1 — gguf-py 0.19.0이
  양자화를 구현한 타입). K-양자(Q2_K~Q6_K)·IQ·MXFP4·NVFP4·TQ는 gguf-py에 역양자화만 있어 **Q8_0으로 올린다**(실측: Q8_0 오차 rms는 가중치 rms의
  약 0.5%). 대상이 아닌 텐서는 바이트 그대로 복사한다. → Q8 계열 모델은 크기가 거의 같고, Q4_K_M처럼 K-양자 모델은 대상 텐서가 Q8_0이 되어
  커진다(만들기 전에 예상 크기를 보여 준다). K-양자 인코더를 직접 구현해 원래 타입을 지키는 것은 후속 과제.
- 실측(개발 PC, Qwen3.8-27B Q8_K_L 텐서 한 개): 역양자화 0.2~0.6 s·델타 0.3 s·Q8_0 되묶기 0.4~1.3 s → 대상 496개면 10~15분 + 복사.
- 메타데이터: 베이스 KV 전부 복사(`general.architecture`·`GGUF.*` 제외 — Writer가 쓴다) + 표식 KV
  `openmascotai.merge.base_name/base_size/lora_name/lora_size/scale/alpha/rank/targets/created/server_version`.
- 쓰기: `<out>.part`에 텐서 단위로 스트리밍(`add_tensor_info` → 헤더/KV/TI → `write_tensor_data`), 끝나면 `os.replace`. 메모리는 텐서 하나분.
  시작 전 드라이브 여유(베이스 크기 + 여유분) 확인. 취소는 텐서 경계에서(`InterruptedError`), `.part`는 지운다.
- 상태 판정 `merge_state(base, lora, scale)`: 합친 파일의 표식 KV와 지금 베이스·LoRA의 **파일명·크기**·scale을 비교 →
  `missing` / `ok` / `stale`(다름) / `broken`(표식 없음·못 읽음). mtime은 보지 않는다(복사·이동으로 바뀐다).

## 4. 관리 패널

- `Core/manager/lora_merge_service.py` `LoraMergeService(bus)`: 한 번에 하나만. `start(base, lora)`는 워커 스레드에서 `lora_merge.merge`를 돌리고
  진행을 버스 이벤트 `lora_merge`로 발행한다(payload: running, done, error, error_code, pct, status_text(+_i18n), base_path, lora_path,
  path, size_bytes, state). `cancel()`, `snapshot()`.
- 라우트 `Core/manager/routes/lora_merge.py`
  - `GET /api/llm/lora-merge/status?folder&model_file&lora_path` → `{state, path, size_bytes, created, scale, job}`
  - `POST /api/llm/lora-merge/start` `{folder, model_file, lora_path}` → `{ok, path}`; 실행 중 409; 검증 실패 400(사람 말 detail)
  - `POST /api/llm/lora-merge/cancel` → `{ok}`
  - `POST /api/llm/lora-merge/delete` `{folder, model_file, lora_path}` → `{ok, deleted}`; 같은 파일을 만드는 중이면 409
  - 경로 허용 범위는 `/api/models/open-folder`와 같다(Models/LLM 루트 하위 또는 현재 LOCATION). LoRA는 그 폴더 안의 파일만.
- `ManagerContext.lora_merge` 필드(기본 None) — app.create_app이 채운다.

## 5. 기동(supervisor_launch)

- `_build_llm_invocation`: `split_mode == "tensor"`이고 `lora_path`가 있으면 `lora_merge.merge_state(...)`:
  `ok` → 모델 경로를 합친 파일로, `lora_filename=""`, cwd = bin_dir, INFO 로그 "텐서 병렬: LoRA를 합친 모델 사용 — <파일명>".
  그 외 → `LlmLaunchRefused(cause, advice)`; `_start_llm`이 받아 `❌ LLM 서버 시작 실패` + `[진단]` 두 줄을 남기고 오류 상태로 끝낸다.

## 6. 진단(failure_diagnosis) — 병합과 무관하게 보강

- 실시간 분류: `GGML_ASSERT(`·`CUDA error`·`ggml_abort`/`GGML_ABORT` 줄을 ERROR로(시스템 로그·근거에 오르게).
- 규칙: 메타 백엔드 단정(`ggml-backend-meta.cpp` + `GGML_ASSERT`, `GGML_BACKEND_SPLIT_AXIS`) → "텐서 병렬이 이 조합을 처리하지 못함";
  일반 `GGML_ASSERT(...) failed` → "llama.cpp 내부 단정 실패"; `CUDA error:` → "CUDA 실행 오류"(메모리 부족 규칙 뒤).
- 종료 코드 0xC0000409 → "프로그램 내부 오류로 강제 종료(abort — 단정 실패·CUDA 오류)".

## 7. 설명서

- `server/llm.md` ko/en: LoRA 절에 "텐서 병렬용 합친 모델" 소절(무엇·왜·어디에·크기·시간·삭제), GPU 절 텐서 병렬 문단에 한 줄.
- `troubleshooting.md` ko/en: "텐서 병렬로 바꾸자 서버가 죽는다" 절(종료 코드·LoRA·합치기·레이어로 되돌리기).

## 8. 의존성

- `requirements.txt`에 `gguf==0.19.0`(순수 파이썬 + numpy; 관리 패널의 병합·표식 읽기에만 쓴다. 지연 import — 없으면 병합 기능만 "사용 불가").

## 9. 범위 밖

- 여러 LoRA 동시 병합, 양자화 LoRA, 임베딩/출력층만 바꾸는 특수 어댑터의 정밀 검증, llama-export-lora 호출.
- 업스트림이 LoRA + 텐서 병렬을 지원하게 되면 합친 모델 없이 런타임 LoRA를 쓰는 분기는 그때 다시 본다.
