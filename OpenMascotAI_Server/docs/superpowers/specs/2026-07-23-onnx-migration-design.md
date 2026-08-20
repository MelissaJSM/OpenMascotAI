# ONNX 전환 정합화 설계 (감정/검색 ONNX + TTS 설정 정리)

날짜: 2026-07-23
브랜치: ui-layout-rebuild

## 1. 배경과 목표

모든 그래픽카드(NVIDIA/AMD/Intel) 호환을 위해 torch 기반 추론을 전부 다른 런타임으로
교체하는 대공사의 일환. 이미 완료된 것:

- **TTS**: `Core/GptSoVits`가 ONNX 추론 서버(gptsovits_vulkan)로 교체됨.
  모델(Lucia e20)이 ONNX 파일에 내장되어 런타임 모델 교체 개념이 사라짐.
  `server_control.py`는 이미 `api_v2.py -a -p`로만 기동하므로 ckpt/pth 경로는 죽은 설정.
- **감정/검색 모델**: KoElectra base 각각을 ONNX로 변환 완료.
  `Models/Emotion/Emotion`, `Models/Search/Search`에 `model.onnx` + `tokenizer.json` +
  `config.json` 형태로 배치됨.

이번 공사의 목표: **루시아 서버/GUI 코드를 위 ONNX 산출물에 맞게 정합화**한다.

- `Core/emotion_analyzer.py`, `Core/intent_router.py`를 torch/transformers 로딩에서
  onnxruntime + tokenizers 로딩으로 교체
- TTS ckpt/pth 선택 UI와, 새 ONNX TTS 서버가 무시하는 옵션들(UI/SQL/config/페이로드) 전면 제거
- requirements.txt에서 torch 제거
- LLM 서버의 llama.cpp Vulkan 전환은 **다음 공사** — 이번 범위 아님

## 2. 확정된 결정 사항

| 항목 | 결정 |
|---|---|
| 감정/검색 GPU 처리 | GptSoVits와 동일: GPU on이면 WebGPU EP 시도 → 실패 시 CPU 자동 폴백. GPU 인덱스 설정 제거, on/off만 유지 |
| TTS 옵션 | ckpt/pth UI + 무시되는 샘플링 옵션 전부 제거 (UI/SQL/config/tts_client 페이로드) |
| DB 마이그레이션 | 코드/EXPECTED_SCHEMA에서 컬럼 제거 + 수동 `ALTER TABLE ... DROP COLUMN` 스크립트를 docs/sql/에 문서화 (기존 DB에 컬럼이 남아도 동작 무해) |
| torch/transformers | torch만 제거. transformers는 llm_handler의 GGUF 토크나이저(토큰 카운팅) 용도로 유지 — torch 없이 동작하는지 구현 단계에서 검증, 실패 시 대체 경로 보고 |
| 감정/검색 모델 경로 | `Models/Emotion/Emotion`, `Models/Search/Search`로 고정. 필터 탭 경로 선택 UI와 SQL 경로 컬럼 제거 |
| 구현 구조 | A안: 공용 `Core/onnx_classifier.py` 신설, 두 모듈은 기존 공개 API를 유지하는 얇은 래퍼로 재작성 |
| model_registrys | TTS1 다운로드 항목 제거 (추후 통합 원클릭 다운로드로 이관 예정). Emotion/Router 항목은 유지 |

## 3. 아키텍처

### 3.1 Core/onnx_classifier.py (신설)

감정분석과 검색분류가 완전히 같은 구조(KoElectra ONNX 시퀀스 분류)이므로
로딩/추론 로직을 하나의 클래스로 공용화한다.

```python
class OnnxTextClassifier:
    """model.onnx + tokenizer.json + config.json 폴더 하나로 텍스트 분류를 수행."""

    def __init__(self, model_dir: str, use_gpu: bool = False, max_length: int = 128): ...
    def predict(self, text: str) -> list[dict]:
        """[{"label": str, "score": float}, ...] 확률 내림차순 전체 반환."""
```

- **토크나이저**: `tokenizers.Tokenizer.from_file(tokenizer.json)`.
  truncation(max_length)을 활성화하고 `input_ids` / `attention_mask` / `token_type_ids`를
  int64 numpy `[1, seq]`로 구성한다. 실제 피드는 `session.get_inputs()` 이름 목록을
  기준으로 필요한 것만 넣는다 (모델 입력명 변화에 견고).
- **라벨**: `config.json`의 `id2label` 사용.
- **EP 선택**: `use_gpu=True`면 `["WebGpuExecutionProvider", "CPUExecutionProvider"]`로
  세션 생성 시도, 예외 시 CPU 단독으로 재시도 + 경고 로그 1회. `use_gpu=False`면 CPU 단독.
  (GptSoVits `onnx_infer/loader.py`와 같은 정책이되, 코드는 독립 — GptSoVits는
  자체 venv를 가진 서브프로젝트이므로 import 결합하지 않는다.)
- **후처리**: numpy로 softmax → 확률 내림차순 정렬.

### 3.2 Core/emotion_analyzer.py (재작성)

- 공개 API 유지: `load_emotion_model()`, `analyze_emotion(text, return_all_scores,
  top_k, max_length)`, `EMOTION_MAP_KO_EN`. 호출부(`Core/server/handlers.py` 등) 무수정.
- 내부는 `OnnxTextClassifier` 싱글턴 + 기존과 동일한 폴백 의미론:
  - 모델 폴더 없음/로드 실패 → `_load_failed` 래치 후 `"neutral"`(또는 `[]`) 폴백
  - 로드는 락으로 1회만
- `resolve_filter_device()`(torch 전용)는 삭제. GPU 여부는
  `server_config.FILTER.FILTER_USE_GPU`를 `use_gpu`로 전달하는 것으로 대체.
- 판정 로직 동일: 순수 argmax, 한국어 라벨 → `EMOTION_MAP_KO_EN`으로 영어 변환.

### 3.3 Core/intent_router.py (재작성)

- 공개 API 유지: `classify(text)`, `get_router()`, 노이즈 가드(`_CORE` 정규식) 유지.
- `IntentRouter`는 `OnnxTextClassifier`를 감싸고 max_length=64, 워밍업 1회 호출 유지.
- 로드 실패 시 chat 폴백 래치 — 기존과 동일.

### 3.4 모델 경로 고정 (Core/server_config.py)

```python
class EMOTION:
    LOCATION_EMOTION = os.path.join(DOWNLOAD_DIR, "Emotion", "Emotion")  # 고정

class FILTER:
    LOCATION_ROUTER = os.path.join(DOWNLOAD_DIR, "Search", "Search")     # 고정
    FILTER_USE_GPU: bool = False   # 유지 (config.json/SQL 라운드트립 대상)
```

- `EMOTION_NAME`, `ROUTER_NAME`, `GPU_FILTER`는 클래스에서 삭제, `_apply()`에서도 제거.
- config.json 키 제거: `LOCATION_EMOTION`, `EMOTION_NAME`, `LOCATION_ROUTER`,
  `ROUTER_NAME`, `GPU_FILTER` (읽기 자체를 중단 — 남아 있어도 무시됨).

### 3.5 TTS 설정 축소

**server_config.TTS에 남는 것** (3개):

| 필드 | 비고 |
|---|---|
| `TTS_ENABLE` | TTS 서버 기동 여부 |
| `TTS_LANGUAGE` | 기본값 `"auto"` → `"ko"`로 변경 (ONNX 서버 README 권장 — auto에서 한자 구간이 zh로 감지되면 zero-BERT 경로라 품질 저하) |
| `TEXT_SPLIT_METHOD` | 새 서버도 존중함 (cut5) |

**제거되는 것**: `LOCATION_GPT`, `GPT_NAME`, `LOCATION_CKPT`, `CKPT_NAME`,
`BATCH_SIZE`, `PARALLEL_INFER`, `SPLIT_BUCKET`, `SEED`, `TOP_K`, `TOP_P`,
`TEMPERATURE`, `REPETITION_PENALTY`, `SPEED_FACTOR`, `GPU_TTS`.

**Core/tts_client.py 페이로드 축소**:

```python
payload = {
    "text": ..., "text_lang": TTS.TTS_LANGUAGE,
    "ref_audio_path": ..., "prompt_text": ..., "prompt_lang": ...,
    "text_split_method": TTS.TEXT_SPLIT_METHOD,
    "streaming_mode": False, "media_type": "wav",
}
```

(`is_half`, 샘플링 파라미터 등 무시 항목 삭제. REF_AUDIO_MAP은 그대로 —
동일 wav 5종이 `Core/GptSoVits/Emotions/`에 존재.)

**Ui/server_control.py**: TTS 프로세스에 `CUDA_VISIBLE_DEVICES`(GPU_TTS) 주입 제거.
ONNX 서버는 WebGPU/DirectML/CPU 자동 선택이라 의미 없음. 기동 인자/포트 정리는 기존 그대로.

## 4. UI 변경 (Ui/untitled.ui + 컨트롤러)

### 4.1 TTS 탭

- `.ckpt`/`.pth` 찾기 그룹박스 전체 제거
  (`LLMFindGroupBox_5` 하위: `TTSGPTFindButton`, `TTSGPT*TextBrowser`,
  `TTSCKPTFindButton`, `TTSCKPT*TextBrowser`).
- 제거된 옵션(배치/시드/샘플링/속도/GPU 인덱스)에 해당하는 위젯 제거.
  남는 컨트롤: TTS 활성화 on/off, 언어 선택, 문장 분할 방식.
  (정확한 위젯 인벤토리는 config_binding의 바인딩 목록 기준으로 구현 계획에서 확정)
- `Ui/system_controller.py`: `MODEL_TTS_GPT`/`MODEL_TTS_CKPT` 상수·파일 찾기 핸들러 제거.
- `Ui/config_binding.py`: TTSGPT*/TTSCKPT* 및 제거 옵션 바인딩(양방향) 제거.

### 4.2 필터 탭

- Emotion/Router 모델 경로 찾기 그룹박스 제거
  (`EmotionFindButton`, `Emotion*TextBrowser`, `RouterFindButton`, `Router*TextBrowser`).
- GPU 인덱스 라디오(`FilterradioButton0..4`, `FilterGPUGroupBox`) 제거.
  `FilterGpuEnableYes/No`(GPU 사용 on/off)만 유지.
- `system_controller.py`: `MODEL_EMOTION`/`MODEL_ROUTER` 찾기 핸들러,
  GPU 인덱스 그룹 enable 토글 로직 제거.

### 4.3 다운로드 레지스트리

- `Ui/model_registrys.py`: `TTS1` 항목 제거 (통합 원클릭 다운로드로 이관 예정).
  `Emotion`/`Router` 항목은 유지 (고정 경로 `Models/Emotion/Emotion` 등과 다운로드
  대상 폴더가 일치).

## 5. SQL 변경

### 5.1 EXPECTED_SCHEMA / Core/sql.py

`serverSettings`에서 다음 15개 컬럼을 제거하고 fetch/upsert/INSERT 기본값 쿼리를 맞춘다:

- TTS 샘플링 9개: `tts_batch_size`, `tts_parallel_infer`, `tts_split_bucket`,
  `tts_seed`, `tts_top_k`, `tts_top_p`, `tts_temperature`,
  `tts_repetition_penalty`, `tts_speed_factor`
- GPU: `gpu_tts`, `gpu_filter`
- 모델 경로 4개: `emotion_location`, `emotion_model_file`,
  `router_location`, `router_model_file`

유지: `tts_enable`, `tts_text_split_method`, `tts_language`(기본값 `'ko'`로 변경),
`filter_use_gpu`.

### 5.2 마이그레이션 문서 (수동 실행)

- `docs/sql/2026-07-23-onnx-migration-drop-columns.sql` 신규:
  위 15개 컬럼의 `ALTER TABLE serverSettings DROP COLUMN ...` +
  `tts_language` 기본값 변경 및 기존 `'auto'` 행을 `'ko'`로 갱신하는 UPDATE(선택 실행 주석).
- `docs/sql/server_settings_schema.sql`을 새 스키마에 맞게 갱신.
- 실행은 관리자가 수동으로 — 기존 DB에 컬럼이 남아 있어도 서버 동작에는 무해.

## 6. requirements.txt

- `torch==2.11.0` 제거.
- `onnxruntime-webgpu` 추가 (버전은 GptSoVits `requirements_onnx.txt`와 동일 핀).
  설치 불가 환경은 `onnxruntime`(CPU)으로 대체 가능하다는 주석 병기 —
  코드가 가용 EP를 자동 선택.
- `tokenizers` 명시 추가 (transformers의 기존 전이 의존성이지만 직접 import하게 되므로 핀 고정).
- `transformers` 유지 + 상단 주석의 "torch CUDA 빌드 필요" 문구 삭제.
- **검증 게이트**: torch 미설치 상태에서 `AutoTokenizer.from_pretrained(gguf_file=...)`
  (llm_handler 토큰 카운팅)이 동작하는지 확인. 실패 시 구현을 멈추고 대체 경로
  (gguf 패키지로 토크나이저 직접 추출 등)를 보고 후 결정.

## 7. 에러 처리

- 기존 폴백 의미론 유지가 원칙:
  - 감정 로드 실패/폴더 없음 → 경고 로그 + `"neutral"` 폴백, `_load_failed` 래치
  - 검색분류 로드 실패 → 모든 입력 `chat` 폴백, 래치
  - 채팅 파이프라인은 어떤 경우에도 계속 동작해야 한다
- WebGPU EP 세션 생성 실패 → 경고 1회 로그 후 CPU 재시도 (앱 중단 없음)
- ONNX 모델 폴더에 `model.onnx`/`tokenizer.json`/`config.json` 중 하나라도 없으면
  로드 실패로 처리 (부분 로드 없음)

## 8. 테스트 전략

torch 미설치 환경에서 전체 테스트 통과가 목표.

- **신규** `tests/test_onnx_classifier.py`: 가짜 세션/토크나이저 주입으로
  softmax·라벨 매핑·입력명 기반 피드·EP 폴백 로직 단위 검증
- **갱신** `test_emotion_analyzer.py` / `test_intent_router.py`:
  torch/transformers 목 제거, OnnxTextClassifier 목으로 교체. 폴백 래치 시나리오 유지
- **갱신** `test_server_config.py`(필드 삭제/기본값 ko), `test_sql_filter.py` /
  `test_sql_register.py`(스키마 축소), `test_ui_controllers.py` /
  `test_ui_layout.py`(위젯 제거), `test_server_control.py`(TTS env 주입 제거)
- **수동 검증(구현 후 미결로 기록)**: 실제 ONNX 모델 2종 로드 스모크 +
  TTS 서버 연동 발화 1회

## 9. 범위 밖 (다음 공사)

- LLM 서버의 llama.cpp Vulkan(llama-server) 전환 — 이번 공사에서 llama-cpp-python은 유지
- 통합 원클릭 다운로드 (llama.cpp/tts/emotion/search 일괄) — TTS1 항목 제거만 선행
- GptSoVits 서브프로젝트 내부 코드 — 이미 완결된 별도 산출물, 수정하지 않음
