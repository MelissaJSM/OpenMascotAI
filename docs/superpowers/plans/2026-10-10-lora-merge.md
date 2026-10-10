# LoRA 합치기 구현 계획

> 스펙: docs/superpowers/specs/2026-10-10-lora-merge-design.md. 같은 세션에서 작업 단위로 TDD(실패 테스트 → 구현 → 통과)로 진행하고,
> 끝에 전체 서버 스위트·i18n·설명서 검사를 돌린다.

**목표:** 텐서 병렬에서 LoRA를 쓰기 위해 LoRA를 가중치에 더한 GGUF를 관리 패널에서 만들고, 기동이 그 파일을 자동으로 쓰게 한다.

**구조:** 순수 병합 모듈(Core/LlamaCpp/lora_merge.py) ← 서비스(Core/manager/lora_merge_service.py) ← 라우트(routes/lora_merge.py) ← 웹(model_select.js·llm.js).
기동(supervisor_launch)은 병합 모듈의 merge_state만 본다. 진단(failure_diagnosis)은 독립 보강.

**기술:** Python 3.13, gguf-py 0.19.0 + numpy, FastAPI, 웹 JS(t()/tMsg i18n), pytest.

---

### Task 1: 진단 보강 (failure_diagnosis)
- Modify: `Core/runtime/failure_diagnosis.py`, Test: `tests/runtime/test_failure_diagnosis.py`
- [x] 실패 테스트: 메타 백엔드 단정 줄 → "텐서 병렬"/"레이어"; `GGML_ASSERT(x) failed` → "단정"; `CUDA error: an illegal memory access` → "CUDA 실행 오류";
      `CUDA error: out of memory` → 메모리 부족(기존 규칙 우선); 종료 코드 3221226505 → "강제 종료"; classify_line이 위 줄들을 ERROR로.
- [x] 구현(규칙 3개·_EXIT_CODES·_LINE_ERROR_PATTERNS) → 통과.

### Task 2: 병합 모듈 (Core/LlamaCpp/lora_merge.py)
- Create: `Core/LlamaCpp/lora_merge.py`, Test: `tests/llamacpp/test_lora_merge.py`(+ 공용 생성기 `tests/llamacpp/gguf_tiny.py`)
- [x] 테스트 픽스처: gguf-py GGUFWriter로 작은 베이스(arch llama: `token_embd.weight` F16 [8×16], `blk.0.attn_q.weight` Q8_0 [64×32],
      `blk.0.ffn_up.weight` Q6_K [256×16]→(16,256), `output_norm.weight` F32)와 LoRA(alpha 8, r 4, attn_q·ffn_up 대상, F16)를 tmp에 만든다.
- [x] 실패 테스트: `merged_path` 규칙; `plan_merge`(대상·rank·alpha·검증 오류 코드); `merge`가 .part→최종 파일, 대상 텐서 ≈ base + s·B·A
      (Q8_0 오차 이내), 비대상 텐서 바이트 동일, KV 복사·표식; `merge_state` missing→ok→stale(LoRA 크기 바꿈)→broken; 취소 시 파일 없음.
- [x] 구현 → 통과. (gguf는 함수 안에서 지연 import.)
- [x] 추가: 가벼운 머리글 파서 `_read_header`(큰 배열 건너뜀) — 27B 모델 0.21 s(GGUFReader 8.0 s), 텐서 정보 866개 일치. 계획·상태 판정은 이것, 병합만 GGUFReader.

### Task 3: 서비스 + 라우트
- Create: `Core/manager/lora_merge_service.py`, `Core/manager/routes/lora_merge.py`; Modify: `Core/manager/context.py`, `routes/__init__.py`, `app.py`
- Test: `tests/manager/test_lora_merge_service.py`, `tests/manager/test_routes_lora_merge.py`
- [x] 실패 테스트: 서비스가 FakeBus에 running→done 이벤트·pct·state를 싣고, 실패는 error_code; 두 번째 start는 거부.
      라우트: status 400(루트 밖)·200(missing); start 200→(merge 더블) done; 실행 중 start 409; delete.
- [x] 구현 → 통과.

### Task 4: 기동 연결 (supervisor_launch)
- Modify: `Core/manager/supervisor_launch.py`, `Core/LlamaCpp/server_args.py`(LORA_SCALE 상수); Test: `tests/manager/test_supervisor_launch_ctx.py`
- [x] 실패 테스트: tensor+LoRA+merged ok → `-m`이 합친 경로·`--lora-scaled` 없음·cwd bin_dir; missing → LlmLaunchRefused; layer+LoRA → 그대로.
- [x] 구현(+ `_start_llm`에서 예외 처리, `tests/manager/test_supervisor.py` 거부 경로) → 통과.

### Task 5: 웹 UI
- Modify: `Ui/web/js/tabs/llm/model_select.js`, `Ui/web/js/tabs/llm.js`, `Ui/web/i18n/en.json`; Test: `tests/manager/test_web_ui_static.py`
- [x] 정적 테스트 needle: `llm-lora-merge-status`, `/api/llm/lora-merge/`, `on("lora_merge"`, `oma:lora-merge-changed`.
- [x] 구현 → i18n sync/fill(web +48) → `python -m pytest scripts/i18n` 통과.

### Task 6: 설명서·의존성
- Modify: `docs/manual/{ko,en}/server/llm.md`, `docs/manual/{ko,en}/troubleshooting.md`, `OpenMascotAI_Server/requirements.txt`
- [x] 작성 → `python scripts/docs/check_manual.py docs/manual/ko docs/manual/en` 통과.

### Task 7: 실물 검증·마무리
- [ ] 개발 PC에서 Qwen3.8-27B + 루시아 LoRA 병합(시간·크기 기록) → 가상 2장 텐서 모드로 기동·채팅 OK.
- [ ] greedy(temperature 0) 같은 프롬프트: 레이어+런타임 LoRA vs 텐서+합친 모델의 첫 토큰들 비교.
- [ ] 전체 서버 스위트·i18n·설명서 검사 → 커밋 → 서버 PC용 zip.
