# 프리빌드 llama.cpp(Vulkan) 전환 설계

날짜: 2026-07-29
브랜치: ui-layout-rebuild

## 배경과 목표

TTS(GPT-SoVITS ONNX)·감정분석·검색분류를 onnxruntime으로 전환해 인텔/AMD/엔비디아
전 벤더 호환을 확보했다. 마지막 남은 CUDA 의존이 LLM 백엔드(llama-cpp-python CUDA
빌드)다. 이를 llama.cpp 공식 프리빌드 Vulkan 바이너리(`llama-server`, build 10173)로
교체해 다음을 달성한다.

- 인텔/AMD/엔비디아 GPU 전부에서 LLM 추론 동작 (Vulkan 백엔드)
- Windows / Ubuntu(리눅스) 양쪽에서 OS별 프리빌드 아카이브로 구동
- llama-cpp-python(직접 빌드 필요) 의존성 완전 제거, 프로세스 1개 감소

아카이브 2종은 사용자가 준비했다.

- Windows: `llama-b10173-bin-win-vulkan-x64.zip` — 압축 루트에 `llama-server.exe` + DLL이 평평하게 존재
- Ubuntu: `llama-b10173-bin-ubuntu-vulkan-x64.tar.gz` — 최상위 `llama-b10173/` 폴더 안에 `llama-server` + `.so` 존재

## 확정된 결정

1. **프록시 제거 + 직접 통신**: `Core/LlamaCpp/server.py`(FastAPI + llama-cpp-python)를
   삭제하고, `Ui/server_control.py`가 `llama-server` 바이너리를 직접 기동한다.
   `Core/llm_handler.py`는 OpenAI 표준 계약으로 재작성한다.
2. **첫 기동 시 자동 압축 해제**: 서버 시작 시 현재 OS에 맞는 아카이브를 자동 해제한다.
   이미 해제돼 있으면 스킵(멱등).
3. **아카이브·해제 폴더 모두 gitignore**: 리포에 수백 MB 바이너리를 넣지 않는다.
   README에 다운로드·배치 안내를 추가한다.

## 1. 바이너리 부트스트랩 — 신규 `Core/LlamaCpp/binaries.py`

OS 판별과 아카이브 해제를 담당하는 모듈. 공개 함수 하나로 요약된다.

```
resolve_server_binary(base_dir) -> ServerBinary
  # ServerBinary: exe_path(실행 파일 절대경로), bin_dir(해제 폴더), env(추가 환경변수 dict)
```

- `platform.system() == "Windows"` → `Core/LlamaCpp/llama-b10173-bin-win-vulkan-x64.zip`을
  `Core/LlamaCpp/bin/win-vulkan-b10173/`에 해제. zip 루트가 평평하므로 그대로 푼다.
  실행 파일은 `llama-server.exe`.
- `Linux` → `Core/LlamaCpp/llama-b10173-bin-ubuntu-vulkan-x64.tar.gz`를
  `Core/LlamaCpp/bin/ubuntu-vulkan-b10173/`에 해제하되 최상위 `llama-b10173/` 폴더를
  벗겨낸다(strip components 1). 해제 후 `llama-server`와 `.so`에 실행 권한 부여.
  `env`에 `LD_LIBRARY_PATH=<bin_dir>`를 담아 반환한다.
- 그 외 OS는 명확한 에러 메시지와 함께 예외.
- 멱등성: 해제 폴더에 실행 파일이 이미 존재하면 해제를 건너뛴다. 폴더명에 빌드
  번호가 포함되므로 아카이브를 새 빌드로 교체하면 새 폴더에 다시 해제된다.
- 아카이브 파일이 없으면 "아카이브를 Core/LlamaCpp/에 두라"는 안내 메시지와 함께 예외.
- 표준 라이브러리(`zipfile`/`tarfile`)만 사용, 외부 의존성 없음.

아카이브 2종은 현재 `Core/` 루트에 있으므로 `Core/LlamaCpp/`로 이동한다.
`.gitignore`에 `Core/LlamaCpp/bin/`과 아카이브 패턴(`llama-*-bin-*`)을 추가한다.

## 2. 서버 기동 — `Ui/server_control.py` 수정

`proc_llm`이 파이썬 스크립트 대신 `resolve_server_binary()`가 준 실행 파일을 직접
기동한다. 인자 매핑:

| 기존 server.py 인자 | llama-server 인자 |
|---|---|
| `-m`, `--host`, `--port` | 동일 |
| `--n_ctx` | `-c` |
| `--n_gpu_layers` | `-ngl` |
| `--tensor_split` | `-ts` |
| `--split_mode layer\|row` | `--split-mode layer\|row` |
| `--n_threads` | `-t` |
| `--cache_type_k/v` | `--cache-type-k` / `--cache-type-v` (양자화 시 `-fa on` 동반) |
| `--mmproj_path` | `--mmproj` |
| `--lora_path` + `--lora_scale 8.0` | `--lora-scaled <파일명>:8.0` (cwd=LoRA 폴더) |
| 샘플러 기본값 7종 | `--temp --top-k --top-p --min-p --repeat-penalty --presence-penalty --frequency-penalty` |
| (신규) | `--jinja` (채팅 템플릿 + `chat_template_kwargs` 지원에 필수), `--no-ui` |

- **mmproj 자동 탐색의 이동**: 기존에는 server.py가 모델 폴더에서 자동 탐색했다.
  llama-server에는 자동 탐색이 없으므로, 기동 전에 `find_mmproj_file()`로 UI 쪽에서
  해석하고 미발견 시 기동을 중단한다(mmproj 필수 정책 유지). LoRA 실존 검증도 기동
  전에 수행한다(순정모드면 LoRA 인자 생략 — 기존 `collect_model_path_args` 정책 유지).
- **GPU 선택**: Vulkan 백엔드는 `CUDA_VISIBLE_DEVICES`를 무시하므로, 같은 값을
  `GGML_VK_VISIBLE_DEVICES`에도 넣는다. 5슬롯 GPU UI와 `gpu_config.py`의
  `select_active_tensor_split`/`align_context`/`derive_split_mode`/`normalize_cache_type`은
  변경 없이 재사용한다.
- **인자 조립의 분리**: 매핑 로직은 `Core/LlamaCpp/gpu_config.py` 옆의 순수 함수
  (`build_server_args(...)` — `Core/LlamaCpp/server_args.py` 신설)로 두어 유닛 테스트
  가능하게 한다. server_control은 이를 호출만 한다.
- **상태 체크**: 기존 소켓 연결 체크는 llama-server가 모델 로딩 중에도 포트를 열기
  때문에 로딩 중을 running으로 오판한다. LLM에 한해 `/health` HTTP 체크로 교체해
  503(로딩 중)=booting, 200=running으로 구분한다. TTS는 기존 소켓 체크 유지.
- **종료**: 기존 `terminate_tree`(Windows: taskkill /F /T) + `force_free_port` 경로를
  그대로 사용한다.

## 3. 클라이언트 — `Core/llm_handler.py` OpenAI 계약 전환

- `_call_llama_server`: multipart 폼(`request_json` + 파일 첨부) → 표준
  `application/json` POST `/v1/chat/completions`.
- **이미지**: 파일 첨부 대신 마지막 user 메시지 content를 parts 배열로 바꿔
  `{"type": "image_url", "image_url": {"url": "data:image/jpeg;base64,..."}}`를
  인라인한다(기존 server.py가 하던 변환을 클라이언트로 이동). 파일 미존재 시 기존처럼
  경고 후 건너뛴다.
- **필드 매핑**: `max_response_tokens` → `max_tokens`,
  `no_think=True` → `chat_template_kwargs: {"enable_thinking": false}`,
  `repetition_penalty` → `repeat_penalty`(llama-server 명칭). `stop`은 동일.
  기존 no-op 필드(`thinking_budget`/`tools`)는 전송하지 않는다.
- **관찰 모드 JSON 강제**: 기존 `response_format: {type: json_object, schema}` →
  llama-server의 `json_schema` 요청 파라미터로 동일한 문법 수준 강제를 유지한다.
  `OBSERVE_RESPONSE_FORMAT` 상수는 스키마 본체만 남기고 이름을 `OBSERVE_JSON_SCHEMA`로
  바꾼다.
- **응답 파싱**: 표준 OpenAI 응답. `--jinja` 환경에서 reasoning이
  `message.reasoning_content`로 분리되는 경우 `content`만 취하고, 기존
  `_strip_reasoning_tags` 안전망은 유지한다(이전 대화 모델의 인라인 사고 토큰 방어).
  `content`가 비고 `finish_reason=length`인 경우는 파싱 오류가 아니라 응답 소진으로
  로그를 남긴다.
- `check_llm_backend_status`: 1토큰 생성 핑 → GET `/health` (200=ok, 503=loading,
  연결 실패=down)로 단순화. 반환 형태(`status`/`latency_ms`/`detail`)는 유지.
- `run_summary_request`·각 메시지 빌더의 시그니처와 동작은 유지한다(전송 계층만 교체).

## 4. 삭제·정리

- `Core/LlamaCpp/server.py` 삭제.
- `requirements.txt`: `llama-cpp-python` 제거. `fastapi`/`uvicorn`(메인 서버),
  `transformers`(토크나이저)는 유지. 주석의 llama-cpp-python CUDA 빌드 안내 제거.
- `README.md`: 프리빌드 아카이브 다운로드(ggml-org/llama.cpp releases, b10173
  win-vulkan-x64 / ubuntu-vulkan-x64)와 `Core/LlamaCpp/` 배치 안내 추가.
- `mmproj.py`, `autoselect.py`, `gpu_config.py`는 변경 없음.

## 5. 테스트 전략 (TDD)

- `tests/test_llamacpp_binaries.py`(신설): 가짜 zip/tar.gz로 — OS별 아카이브/실행 파일
  경로 결정, tar 최상위 폴더 벗기기, 멱등성(재호출 시 해제 스킵), 리눅스 실행 권한,
  아카이브 미존재 에러 메시지.
- `tests/test_server_args.py`(신설): `build_server_args` 인자 조립 — 캐시 양자화 시
  `-fa on` 동반, 순정모드 LoRA 생략, tensor split 유무, mmproj 필수 검증.
- `tests/test_llm_handler.py`(갱신): OpenAI 페이로드 빌드 — 이미지 base64 인라인,
  think 제어(`chat_template_kwargs`), `json_schema` 전달, reasoning_content 분리 응답
  파싱, `/health` 기반 상태 체크. 목 HTTP로 검증.
- `tests/test_llamacpp_server.py`(구 서버 대상)는 삭제하고 위 신설 테스트로 대체.
- 실모델 스모크(Windows 실장비, 이미지 포함 채팅/관찰 모드/LoRA/순정모드)는 구현 완료
  후 수동 진행.

## 범위 밖

- Ubuntu 실장비 검증(현재 개발 장비는 Windows — 코드 경로는 유닛 테스트로 커버)
- 스트리밍 응답, 모델 교체 핫스왑 등 신규 기능
- GPU 슬롯 UI 변경(5슬롯 유지 — 의도된 설계)
