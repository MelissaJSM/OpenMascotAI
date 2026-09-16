# 서버 주제 패키지 재배치·큰 파일 분할 — 설계 (3차 정리 1단계)

- 작성: 2026-09-17
- 상태: 구현 완료(2026-09-17) — pytest 2,484 passed·2 skipped·pyflakes 0·i18n·실서버 기동 스모크 OK.
- 배경: 8월 정리 이후 `Core/`는 역할별 패키지(db·ai·hardware·runtime·server·manager·LlamaCpp)를 유지했지만, 이후 붙은 기능(리얼톡·자비스·기억·API 모드·스트리밍)이 `ai/`와 `server/`에 걸쳐 흩어지고 파일이 커졌다(llm_handler 1,164줄·handlers/chat 1,026·jarvis_tools 729·memory 642·handlers/observe 641). 코드 자체는 깨끗한 편이다(pyflakes 17건, 그중 8건은 의도된 재수출). 기준선: `pytest` 2,479 passed·2 skipped(52초).

## 1. 원칙

1. **동작 변경 0.** 이동·분할·함수 쪼개기만 한다. 로직·문자열·로그 문구·설정 키는 손대지 않는다.
2. **층(layer) 패키지는 그대로, 주제(topic)만 꺼낸다.** `db`·`runtime`·`hardware`·`LlamaCpp`·`manager`는 층이라 유지. `ai/`와 `server/`에 섞인 주제를 `llm`·`speech`·`emotion`·`jarvis`·`observe`·`memory`로 분리하고 `ai/`는 없앤다.
3. **호환 shim 없음.** 내부 코드이므로 import 경로를 한꺼번에 바꾼다(Core·tests·Ui·scripts·devtools·docs). 이동은 `git mv`로 이력을 남긴다.
4. **매 태스크 게이트 = pytest 전체(2,479 passed 유지).** 새 테스트는 순수 분할로 생기는 모듈 경계에만 최소로 붙인다(기존 테스트가 이미 동작을 잠근다).
5. 파일 머리 주석(`# Core/ai/xxx.py` 형식)은 새 경로로 갱신하고, 모듈 docstring의 "스펙 참조"는 유지한다.

## 2. 새 패키지 배치

| 새 패키지 | 옮겨 오는 모듈(현재 → 새 이름) | 비고 |
|---|---|---|
| `Core/llm/` | ai/llm_handler → **분할(§3)**, ai/llm_prompts → prompts.py, ai/providers/ → providers/(그대로), ai/usage_ledger → usage_ledger.py, ai/context_guard → context_guard.py, ai/rag_search → rag_search.py, ai/web_tools → web_tools.py, ai/sentence_splitter → sentence_splitter.py | LLM 호출·프롬프트·프로바이더·웹 도구 |
| `Core/speech/` | ai/asr → asr.py, ai/tts_client → tts_client.py, ai/speaker → speaker.py, server/speaker_store → speaker_store.py, server/audio_store → audio_store.py | 음성 입출력·화자 |
| `Core/emotion/` | ai/emotion_analyzer → analyzer.py, ai/onnx_classifier → onnx_classifier.py, ai/onnx_device → onnx_device.py | 감정 분류 |
| `Core/jarvis/` | ai/jarvis_tools → **분할(§3)**, server/tool_waiter → tool_waiter.py, handlers/chat.py의 자비스 턴 부분 → turn.py(§3) | 도구 카탈로그·위험·왕복·턴 |
| `Core/observe/` | server/observe_gate → gate.py, server/observe_guard → guard.py, server/observe_lookup → lookup.py, server/observe_timeline → timeline.py, server/frame_gate → frame_gate.py, handlers/observe → **분할(§3)**, handlers/notification → notification.py | 리얼톡(관찰·발화·알림 반응) |
| `Core/memory/` | ai/memory → **분할(§3)**, server/memory_worker → worker.py, manager/memory_service → service.py | 사실 기억 |
| `Core/server/` (남김) | app.py, connection.py, ws_loop.py, stream_session.py, gpu_report.py, handlers/{__init__, chat(채팅 본체), segment_stream, common, logs} | WS·REST 입구와 채팅 파이프라인 |

`Core/ai/` 패키지는 삭제한다. `handle_observe`·`handle_notification`은 `Core/server/handlers/__init__.py`가 재수출하지 않고 `ws_loop.py`가 `Core.observe.handler`·`Core.observe.notification`에서 직접 import한다 — `Core.observe`가 `server/handlers/common.py`(`cleanup_temp_images`·`record_log`·`send_bg_superseded` 등)를 쓰므로, `handlers/__init__.py`가 이 둘을 재수출하면 `Core.observe.handler` → `handlers/__init__` → `Core.observe.handler`로 순환 import가 된다(리뷰 후속 2026-09-17, 커밋 16bc6411).

tests/도 같은 이름으로 나눈다: `tests/ai/` → `tests/llm`·`tests/speech`·`tests/emotion`·`tests/jarvis`·`tests/memory`로, `tests/server/`의 observe·tool_waiter·memory_worker·speaker_store·audio_store 테스트는 각 주제 폴더로. 루트에 흩어진 `tests/test_*.py` 16개는 주제가 맞는 폴더로 옮긴다(`test_llamacpp_*` → `tests/llamacpp/`, `test_dataset_*`·`test_web_autosearch_battery`·`test_observe_probe` → `tests/devtools/`, `test_web_ui_static` → `tests/manager/`, `test_requirements_*`·`test_openmascotai`·`test_model_registrys`·`test_repackage_gptsovits` → `tests/runtime/`).

## 3. 큰 파일 분할

동작·공개 이름은 그대로 두고 파일만 나눈다. "공개 이름"은 다른 모듈이나 테스트가 import하는 함수·상수를 뜻하며, 분할 뒤에도 같은 이름으로 (필요하면 패키지 `__init__` 재수출로) 접근 가능해야 한다.

### 3.1 `ai/llm_handler.py`(1,164줄) → `Core/llm/`

| 새 파일 | 옮겨 갈 정의(현재 줄) |
|---|---|
| `client.py` — llama-server/API HTTP 호출·SSE·재시도·취소 | `_llm_auth_headers`·`_provider`·`_chat_url`·`_request_headers`·`_execution_lock`·`_log_usage`(117-166), `_close_response`·`_backoff`·`_post_checked`·`_call_llama_server`·`LLMCancelled`·`_call_llama_server_cancellable`·`_abort_response_socket`·`_stream_llm_sse_deltas`·`_stream_llm_sse`(167-451), `_local_health_status`·`check_llm_backend_status`(452-472), `reset_grammar_support`·`_grammar_rejected`·`_payload_without_grammar`·`_stream_llm_sse_deltas_with_retry`(484-549), `_ToolCallAssembler`(1053, `_stream_llm_sse`가 쓰므로 client) |
| `payload.py` — 페이로드 조립·이미지·LoRA·워밍업 | `InputTypeValue`(70), `_auto_tokenizer_cls`·`init_tokenizer`(81-116), `reset_lora_override_cache`·`_configured_lora_ids`·`_lora_off_adapters`(473-584), `_strip_reasoning_tags`·`_ThinkFilter`(585-621), `_jpeg_image_part`·`_encode_image_part`·`_message_text`·`_attach_images`·`_warmup_jpeg_bytes`·`build_warmup_payload`·`warmup_llm`(622-726), `_prepare_llm_payload`(727-840, **단계 분할 §4**) |
| `handler.py` — 공개 API(호출부가 쓰는 이름) | `_execute_llm_request`(841), `generate_llm_response`(910), `generate_chat_response_stream`(967), `stream_plain_response`(1003), `run_memory_request`(1030), `run_jarvis_turn`(1039), `stream_jarvis_turn`(1090) |

`Core/llm/__init__.py`는 비워 두고, 호출부는 `from Core.llm import handler as llm_handler`처럼 모듈을 직접 가리킨다. 테스트가 `Core.ai.llm_handler._stream_llm_sse_deltas` 같은 사설 이름을 monkeypatch하는 곳(32건)은 새 모듈 경로로 바꾼다 — patch 대상이 **호출 시점에 조회되는 모듈 속성**이어야 하므로, `handler.py`가 `client`의 함수를 `from ... import`로 가져오지 말고 `client.xxx()`로 모듈 참조 호출하게 한다(monkeypatch가 계속 먹게).

### 3.2 `server/handlers/chat.py`(1,026줄) → `server/handlers/chat.py` + `Core/jarvis/turn.py`

| 새 파일 | 정의 |
|---|---|
| `server/handlers/chat.py`(남김) — 채팅 핸들러 본체 | `_activity_block`·`handle_chat`·`_handle_chat_body`·`_log_llm_reply`·`_context_tokens`·`_existing_image_paths`·`_start_memory_worker`·`_finalize_chat`·`_handle_chat_streaming`(41-401, `producer` **단계 분할 §4**), `_capture_followup`·`_clamp_int`·`_as_float`(402-426) |
| `jarvis/turn.py` — 자비스 턴(도구 배치·클라 왕복·스트리밍) | `_tool_message`·`_assistant_tool_calls_message`·`_is_scheduled`·`_tool_result_payload`·`_captured_image_path`·`_execute_server_tool`·`_run_server_tool`·`_client_tool_wait`·`_request_tool_result`·`_dispatch_tool_batch`·`_prepare_tool_context`·`_guard_context`·`_run_jarvis_chat`·`_consume_jarvis_stream`·`_run_jarvis_chat_streaming`(427-1026) |

`chat.py`는 `from Core.jarvis import turn as jarvis_turn`로 자비스 턴을 부른다. 확인 결과 자비스 부분이 채팅 부분의 헬퍼 8개(`_log_llm_reply`·`_context_tokens`·`_existing_image_paths`·`_start_memory_worker`·`_finalize_chat`·`_capture_followup`·`_clamp_int`·`_as_float`)를 역참조하므로, 이 8개는 새 파일 **`server/handlers/chat_support.py`**로 내리고 chat.py·turn.py 둘 다 거기서 가져온다.

모듈 사이(chat → turn → chat_support, chat → chat_support)는 순환이 없지만, **패키지 경계에서 순환이 생긴다**: `turn.py`가 `Core.server.handlers.chat_support`(패키지 `Core.server.handlers`의 서브모듈)를 import하는 시점에 파이썬은 먼저 `Core/server/handlers/__init__.py`를 실행한다. 그 `__init__.py`가 (observe 재수출 금지 규칙과 마찬가지로) `handle_chat`을 재수출하면 `chat.py`를 import하게 되고, `chat.py`는 다시 `Core.jarvis.turn`을 import한다 — `turn` 모듈이 아직 부분초기화 상태라 `ImportError`가 난다. 그래서 규칙은: **`Core/server/handlers/__init__.py`는 아무것도 재수출하지 않는다**(`__all__ = []`). 호출부(`ws_loop.py`, 테스트)는 `Core.server.handlers.chat.handle_chat`·`Core.server.handlers.logs.handle_log_query` 등 정의 모듈에서 직접 import한다. `tests/jarvis/test_import_standalone.py`가 `Core.jarvis.turn`을 단독 import해도 `Core.server.handlers.chat`이 `sys.modules`에 안 걸리는지까지 확인해 이 규칙을 가드한다(2026-09-17 코드 리뷰 후속).

### 3.3 `ai/jarvis_tools.py`(729줄) → `Core/jarvis/`

| 새 파일 | 정의 |
|---|---|
| `catalog.py` — 도구 정의 표 | `CATEGORIES`·`DEFAULT_ALLOW`·`RISK_GROUPS`·`MAX_OUTPUT_CHARS`·`ROUTINE_MAX_STEPS`·`ToolSpec`·스키마 헬퍼 `_s/_i/_b/_arr_s`·공용 스키마 `LEVEL/REPEAT/PATH/TITLE`·`CATALOG`·`SERVER_TOOLS`·`get_tool` |
| `risk.py` — 인자 기반 동적 위험 판정 | `_SHELL_HOSTS`·`_SCRIPT_EXTS`·`_EXEC_EXTS`·`_EXPLORER_NAMES`·`_APP_EXIT_ACTIONS`·`_MASCOT_MODE_ACTIONS`, `_close_app_risk`·`_launch_risk`·`_is_explorer`·`_args_executable`·`_is_shell_host`·`_open_risk`·`_open_with_risk`·`_mascot_risk`·`_routine_risk`·`_write_risk`(실제 3줄 — §4 참고, 분리 대상 아님) |
| `schema.py` — 설정 반영·OpenAI 스키마·인자 검증·최종 위험 | `_allowed_categories`·`category_allowed`·`_to_openai`·`ROUTINE_NAMES_MAX*`·`saved_routine_names`·`_DESCRIPTION_INJECTIONS`·`_names_from`·`build_tools`·`build_web_tools`·`risk_for`·`_type_ok`·`validate_args` |
| `parse.py` — 모델 출력 파싱 | `ToolCall`·`new_call_id`·`_TOOL_CALL_TAG`·`_coerce_args`·`_from_obj`·`parse_tool_calls` |
| `say.py` — 도구 호출 안내 문구·토큰 추정·결과 요약 | `SAY_MAX_CHARS`·`DEFAULT_SAY`·`TOOL_SAY`·`default_say`·`estimate_tools_tokens`·`format_args`·`TOOL_SUMMARY_PREFIX`·`summarize_calls` |

의존 방향(확인됨): `ToolSpec.dynamic_risk` 필드가 위험 함수를 참조하므로 **`catalog` → `risk`**, `risk_for`는 `get_tool`이 필요하므로 **`schema` → `catalog`**. `risk.py`는 아무것도 import하지 않는다(순환 없음). 공개 이름은 `Core/jarvis/__init__.py`가 재수출한다(`build_tools`·`build_web_tools`·`risk_for`·`validate_args`·`parse_tool_calls`·`ToolCall`·`get_tool`·`SERVER_TOOLS`·`CATALOG`·`category_allowed`·`MAX_OUTPUT_CHARS`·`ROUTINE_MAX_STEPS`·`saved_routine_names`·`new_call_id`), 호출부는 `from Core import jarvis` 또는 `from Core.jarvis import build_tools`처럼 쓴다.

### 3.4 `ai/memory.py`(642줄) → `Core/memory/`

| 새 파일 | 정의 |
|---|---|
| `facts.py` — 사실 블록·창·토큰 예산(읽기) | 상수(`CHARS_PER_TOKEN`…`LEAD_IN_LABEL`, `FACT_CATEGORIES`·`FACT_CATEGORY_LABELS`·블록 헤더·`USER_WRITTEN_MARK`), `_category_rank`·`_category_label`·`_is_fact_id`·`_date_label`·`select_visible_facts`·`_fact_line`·`format_memory_block`·`format_user_note_block`, `estimate_tokens`·`strip_tool_summary`·`_user_view`·`_pair_tokens`·`trim_window`·`trim_view`·`pairs_to_messages`·`fetch_chat_context`·`fetch_background_memory_block` |
| `extract.py` — 추출(쓰기) | `EXTRACT_JSON_SCHEMA`·`EXTRACT_SYSTEM_PROMPT`·`build_extract_messages`·`sanitize_fact_content`·`validate_patch`·`_note_batch_failure`·`_parse_log_time`·`_attach_lead_ins`·`run_pending_extraction` |

`manager/memory_service.py`(→ `memory/service.py`)는 `Core.ai.memory`를 모듈로 import해 상수·함수를 쓰므로 두 새 모듈을 가리키게 고친다.

### 3.5 `server/handlers/observe.py`(641줄) → `Core/observe/`

| 새 파일 | 정의 |
|---|---|
| `handler.py` — WS op 진입·상태·게이트 로그·**틱 단계 함수** | `_speak_level`·`_new_last_spoken`·`_new_last_ask`·`_new_speak_stats`·`_get_state`·`_frame_meta`·`_log_gate`·`_log_speak_stats`·`_log_segment`·`_continued_block_reason`·`_send_gated`·`_parse_json_object`·`handle_observe`(현재 **약 390줄**, 252-641행 — 게이트/관찰 LLM/발화 판단/발화 LLM/TTS·전송 단계가 한 함수 안에 있다. **§4 단계 분할 대상**) |
| `support.py` — 순수 보조 | `_lookup_cached`·`_scrub_pass`·`_fetch_speak_memory_block`·`_since_text` |

`handle_observe` 안의 내부 함수(`run_observe`·`run_speak`·`synth_tts`·`log`·`reply_*`)는 클로저 변수(`cancel_ev`·`frame_sent`·`stats` 등)를 쓴다. 단계 분할은 **같은 모듈 안에서** 단계별 `async def _stage_xxx(t: _Tick, ...)` 형태로 꺼내고, 공유 상태는 `_Tick` 데이터클래스로 넘긴다. 실제 결과: 단계 함수 9개(`_stage_gate`·`_stage_observe`·`_stage_lookup`·`_stage_judge`·`_stage_speak_prepare`·`_stage_speak_stream`·`_stage_speak_single`·`_stage_speak_tts`·`_stage_record`)로 나뉘었고, `_Tick`은 원본 함수가 단계 경계를 넘겨 쓰던 값(게이트 판정·검증된 관찰·발화 입력·TTS 결과 등)을 모두 담다 보니 35필드로 "작은" 데이터클래스가 아니다 — 대신 단계 함수 사이에 직접 넘기는 인자는 각각 3개 이하로 유지된다(`t`·`websocket`·많아야 1개 더). 테스트가 `handlers.observe.generate_llm_response`·`analyze_emotion`·`TEMP_IMAGE_PATH`를 monkeypatch하므로, LLM·감정·TTS 호출은 **`handler.py` 모듈 속성으로만** 조회한다(다른 모듈로 옮기지 않는다).

## 4. 코드 정리

- **긴 함수 단계 분할**(동작 동일): `handle_observe`(≈390줄, 실제로는 단계 함수 9개 + `_Tick` 35필드 — §3.5 참고)·`_handle_chat_streaming`(145, 안의 `producer` 131 포함)·`_run_jarvis_chat_streaming`(126, 안의 `producer`)·`_prepare_llm_payload`(114)·`_dispatch_tool_batch`(99)·`server_config._apply`(113)·`parse_ref_audio_overrides`(110). 나누는 기준은 "단계 사이에 넘어가는 값이 3개 이하"인 지점이고, 클로저(`nonlocal`) 변수는 컨텍스트 객체(`_Tick` 등)로 넘긴다.
  `_write_risk`는 애초에 분할 대상이 아니었다 — "212줄"은 측정 스크립트가 다음 `def`가 나올 때까지를 함수 몸통으로 셌을 뿐(뒤에 이어지는 `_SHELL_HOSTS` 등 모듈 상수·다른 함수까지 포함), 실제 `_write_risk` 자체는 조건 분기 하나짜리 3줄이다.
- pyflakes 17건: 미사용 import 5건(db_service 2·supervisor 1·update/service 2) 삭제, `web_tools`의 `server_config` 3중 import 정리, `llm_prompts`의 미사용 `now`, chat.py의 자리표시자 없는 f-string. `handlers/__init__.py`의 재수출 8건은 `__all__`로 명시해 pyflakes 지적을 없앤다.
- BOM 있는 `.py` 2개(`Core/ai/tts_client.py` 등)를 UTF-8(BOM 없음)로 저장.
- `scripts/__pycache__`에 남은 삭제된 스크립트의 pyc(`migrate_mysql_to_sqlite`)는 무시 대상이라 손대지 않는다.

## 5. 문서·규칙

- `OpenMascotAI_Server/CLAUDE.md` 3번: 패키지 목록을 "층: db·hardware·runtime·manager·LlamaCpp·server / 주제: llm·speech·emotion·jarvis·observe·memory"로.
- `OpenMascotAI_Server/README.md`의 구조 절과 `Core/ai/jarvis_tools.py` 참조(121행)를 새 경로로.
- devtools/dataset(`common.py`·`step_c_webchat.py`·`step_e_boost.py`·README)·devtools/eval/observe_probe.py의 import 갱신.
- `docs/superpowers/specs|plans`의 과거 문서는 역사 기록이라 손대지 않는다.

## 6. 검증

1. 매 태스크: `pytest -q` 2,479 passed·2 skipped 유지(테스트 이동 태스크에서는 수집 수가 같은지 `--co -q | tail -1`로 확인).
2. `python -m pyflakes Core openmascotai.py` → 0건(재수출은 `__all__`).
3. 저장소 루트 `python -m pytest scripts/i18n` 통과(UI 문구 규칙).
4. `grep -rn "Core\.ai\b\|Core/ai/" Core tests Ui scripts devtools README.md` → 0건.
5. 실서버 기동 스모크: `openmascotai.py`로 관리 서버를 띄워 `/api/health`(또는 기존 헬스 경로) 200과 메인 WS 서버 기동 로그를 확인하고 종료.

## 7. 범위 밖

- 성능 최적화(3단계), 클라이언트(2단계).
- `server_config.py`(616줄, 데이터클래스 8개)·`download_jobs.py`·`supervisor_launch.py` 분할 — 단일 주제이고 함수 크기가 적당하다.
- `manager/` 내부 재배치.
