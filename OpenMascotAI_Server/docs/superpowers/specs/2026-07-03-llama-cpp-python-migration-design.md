# LLM 백엔드 교체: ExLlamaV3 → llama-cpp-python

## 배경 및 목적

Project Lucia Server의 LLM 추론 백엔드는 현재 `exllamav3`를 사용한다. exllamav3는 업스트림 라이브러리의 개발/버그수정 속도가 느려 최신 모델 아키텍처(Gemma4 등) 대응이 늦어지는 문제가 있다. 이를 `llama-cpp-python`(GGUF 포맷) 기반으로 완전히 교체한다.

- GGUF 모델 변환/HuggingFace 업로드는 사용자가 별도로 진행한다. 이 작업 범위는 **코드/UI/설정 계층 교체**로 한정한다.
- 기존 `Core/ExLlamaV3/` 백엔드는 완전히 제거하고, 전환 스위치나 폴백은 두지 않는다.
- Vision(이미지 대화) 기능은 필수 요구사항이다 — mmproj를 지원하는 모델에서는 반드시 동작해야 한다.

## 범위

**포함:**
- `Core/LlamaCpp/server.py` 신규 작성 (기존 `Core/ExLlamaV3/server.py` 대체)
- `Ui/server_control.py`의 LLM 서브프로세스 실행 인자 교체
- `.ui` 파일의 GPU/캐시양자화/스레드/mmproj 관련 위젯 재설계 및 `Ui/controllers.py`의 로드/저장 로직 변경
- `Core/server_config.py`, `config.json` 스키마, `Core/sql.py`(`serverSettings` 테이블) 필드 재해석 및 컬럼 추가
- `Ui/model_registrys.py` GGUF 네이밍 재구성 (URL은 placeholder)
- `Core/ExLlamaV3/` 폴더 및 관련 의존성(exllamav3, 관련 transformers vision 특화 코드) 완전 삭제

**제외 (범위 밖):**
- GGUF 모델 변환 스크립트/파이프라인 (사용자가 별도 진행)
- TTS(GPT-SoVITS), 감정 분석, RAG 검색 로직 변경
- `llm_handler.py`의 대화 조립/RAG/DB 로직 (요청-응답 계약이 동일하게 유지되므로 원칙적으로 무변경, 필요 시 파라미터명만 조정)

## 아키텍처

기존과 동일하게 **커스텀 FastAPI 래퍼 서버**를 유지한다 (llama_cpp.server의 OpenAI 호환 서버를 그대로 쓰지 않음). 이유: `llm_handler.py`가 이미 멀티파트(이미지 파일 + `request_json`) 계약과 동적 토큰 예산 계산, `thinking_budget`/`no_think`, 커스텀 stop 토큰 병합 로직을 갖추고 있어, 이 계약을 유지하면 `llm_handler.py`와 그 상위(RAG, DB, 감정분석 연동) 계층을 건드리지 않고 백엔드만 교체할 수 있다.

```
Ui/controllers.py (설정 UI) ──save/load──> config.json / serverSettings(DB)
Ui/server_control.py ──subprocess 실행──> Core/LlamaCpp/server.py (FastAPI, llama_cpp.Llama)
Core/llm_handler.py ──HTTP POST /v1/chat/completions (multipart)──> Core/LlamaCpp/server.py
```

## 1. `Core/LlamaCpp/server.py` (신규)

- `llama_cpp.Llama`를 직접 인스턴스화한다: `Llama(model_path=..., n_ctx=..., n_gpu_layers=..., tensor_split=[...], split_mode=..., main_gpu=..., n_threads=..., type_k=..., type_v=..., chat_handler=...)`
- **Vision**: 서버 시작 시 모델 파일과 같은 폴더에서 `mmproj*.gguf`를 자동 탐색한다.
  - 존재하면 해당 아키텍처에 맞는 chat handler(Llava 계열 또는 최신 mtmd 멀티모달 핸들러)를 연결해 이미지 임베딩을 지원한다.
  - 존재하지 않으면 vision 없이 텍스트 전용으로 기동하고, 로그로만 안내한다 (서버 기동 실패로 처리하지 않음 — 기존 ExLlamaV3 서버의 "vision 로드 실패 시 텍스트 전용 폴백" 동작과 동일).
- **프롬프트 템플릿**: HF `AutoTokenizer.apply_chat_template`을 더 이상 쓰지 않고, `Llama.create_chat_completion(messages=[...])`가 GGUF 내장 chat template을 사용하도록 한다. 커스텀 템플릿이 필요한 모델은 이후 개별 대응한다.
- **엔드포인트 계약 유지**: `/v1/chat/completions`는 지금처럼 `images: List[UploadFile]` + `request_json: str(Form)`을 받는다. 응답 포맷 `{"choices":[{"message":{"role","content"}}],"usage":{"prompt_tokens","completion_tokens","total_tokens","tps"}}`도 동일하게 유지한다.
- **샘플러 매핑**: `temperature`, `top_k`, `top_p`, `min_p`, `repetition_penalty`→`repeat_penalty`, `presence_penalty`, `frequency_penalty`, `stop` 인자를 `create_chat_completion` 파라미터로 매핑한다.
- **동시성**: 기존과 동일하게 `asyncio.Lock` + `run_in_threadpool`로 단일 GPU 자원에 대한 직렬 처리를 유지한다.

## 2. 프로세스 실행 계약 (`Ui/server_control.py`)

`llama_args` 구성을 exllama 전용 인자에서 llama.cpp 개념으로 교체한다:

- `--model_path` (gguf 파일 경로), `--host`, `--port`
- `--n_ctx` (기존 `--cache_size` 대체, 256 배수 보정 로직은 유지)
- `--n_gpu_layers` (신규)
- `--tensor_split` (기존 `--gpu_split`을 GB 절대값 대신 비율 문자열로 대체)
- `--split_mode` (`row`/`layer`, 기존 `--tensor_parallel` 체크박스 값에서 파생)
- `--main_gpu`, `--n_threads` (신규 — 기존에는 LLM 서브프로세스에 스레드 수가 전달되지 않았음)
- `--cache_type_k` / `--cache_type_v` (기존 `--cache_quant` 대체)
- 샘플링 기본값 인자(`--temperature` 등)는 이름 그대로 유지

## 3. GPU/설정 UI 재설계

| 위젯 | 기존 의미 (exllama) | 신규 의미 (llama.cpp) |
|---|---|---|
| `GpuCheckBox{i}` | 해당 GPU 사용 여부 | 동일 (변경 없음) |
| `GpuSpinBox{i}` | VRAM 할당량(GB) | 레이어 분배 비율(%) → `tensor_split` |
| `ParallelCheckBox` | Tensor Parallelism on/off | `split_mode=row`(on) / `layer`(off) |
| `LLMCacheQuantComboBox` | exllama 캐시 양자화 값 | `f16`/`q8_0`/`q4_0` 등 ggml 캐시 타입 |
| `ThreadComboBox` | (LLM에는 미사용 dead 값, Windows에서 비활성) | `n_threads`로 실제 사용, Windows에서도 활성화 |
| (신규) `LLMGpuLayersSpinBox` | 없음 | `n_gpu_layers` (전체 오프로드 시 -1) |
| (신규) mmproj 경로 표시 + 수동 지정 버튼 | 없음 | vision projector 파일 경로 (자동탐색 실패 시 수동 지정) |

`Ui/controllers.py`의 `_apply_llm_tts_ui` / `save_config`에서 위 위젯들의 로드/저장 키를 그에 맞게 갱신한다.

## 4. 설정 저장 계층

`config.json`과 `serverSettings`(MySQL) 테이블의 기존 컬럼을 값 도메인만 바꿔 재사용한다 (컬럼명 유지, 의미 재해석):
- `CACHE_QUANT`, `TENSOR_PARALLEL`, `GPU_SPLIT` — 값의 의미만 변경
- 신규 컬럼 `llm_gpu_layers` 추가 — 기존 `ALTER TABLE ... MODIFY COLUMN` 패턴(`Core/sql.py:392`)과 동일하게 `ALTER TABLE serverSettings ADD COLUMN`으로 처리

## 5. 모델 레지스트리 (`Ui/model_registrys.py`)

`items` 목록의 명명 규칙을 exl3 bpw(`2_0`,`4_0`,`6_0`,`8_0`) 대신 GGUF 양자화 레벨(`Q4_K_M`,`Q5_K_M`,`Q6_K`,`Q8_0` 등)로 재구성한다. `url_map`은 사용자가 GGUF를 업로드하는 대로 채울 것이므로 빈 문자열로 placeholder 처리한다. 다운로드 버튼은 `url_map` 값이 빈 경우 비활성화하거나 클릭 시 안내 메시지를 띄운다 (다운로드 시도 자체는 막는다).

## 6. 삭제 대상

- `Core/ExLlamaV3/` 폴더 전체 (서브모듈 등록 포함)
- `Core/llm_handler.py`, `Ui/server_control.py` 등에서 exllamav3 관련 import/주석/특화 로직
- exllamav3 관련 vision 임베딩 코드 (`vision_model.get_image_embeddings` 등 ExLlamaV3 전용 API 호출)

## 에러 처리

- 모델 파일(.gguf)이 없거나 아키텍처를 llama.cpp가 지원하지 않으면, 기존과 동일하게 서버 기동 실패 로그를 남기고 `sys.exit(1)` — `Ui/server_control.py`의 비정상 종료 처리(`_handle_unexpected_exit`)가 그대로 이를 감지한다.
- mmproj 자동탐색 실패는 fatal이 아니라 텍스트 전용 폴백으로 처리한다 (기존 vision 로드 실패 처리와 동일한 정책).

## 테스트/검증 계획

- 텍스트 전용 GGUF 모델로 `/v1/chat/completions` 정상 응답 확인 (스트리밍 미사용, 기존과 동일)
- mmproj가 있는 모델로 이미지 첨부 요청 시 vision 응답 확인
- 멀티 GPU(`tensor_split` 2개 이상) 조합으로 기동 확인
- `ParallelCheckBox`(split_mode row) on/off 각각 기동 확인
- 설정 UI에서 값 변경 → `config.json` 저장 → 서버 재시작 → 반영 확인
- 기존 GPU 대비 신규 설정 UI 왕복(로드→저장→재로드) 시 값 손실 없는지 확인
