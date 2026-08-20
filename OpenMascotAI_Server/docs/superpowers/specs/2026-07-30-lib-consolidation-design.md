# 런타임 코어파일 ./Lib 통합 설계

날짜: 2026-07-30
브랜치: ui-layout-rebuild

## 배경과 목표

실행에 필요한 무거운 런타임 산출물(llama.cpp 프리빌드, GptSoVits 엔진, 감정/검색 ONNX)이
`Core/`와 `Models/`에 흩어져 있다. 이를 프로젝트 루트의 `Lib/` 폴더 한곳으로 모아
관리한다. **LLM용 GGUF는 제외** — `Models/`는 LLM 모델 전용으로 남는다.

## 확정된 결정

1. **GptSoVits는 폴더 통째 이동** (서버 코드 + 모델 + 참조 음성). 포크된 외부 엔진이라
   내부 상대 경로가 많으므로, 내부는 건드리지 않고 외부 참조(기동 경로·참조 음성)만 고친다.
2. **Emotion/Search는 평탄화**: `Models/Emotion/Emotion` 이중 폴더(다운로더 키 매핑의
   부산물)를 버리고 `Lib/Emotion`에 모델 파일이 바로 오게 한다.
3. **`Core/LlamaCpp`의 파이썬 모듈은 Core 유지**: 우리 코드(binaries.py 등)는 남기고
   아카이브 2종과 해제된 `bin/`만 이동한다.
4. **`Lib/` 전체를 gitignore하지 않는다**: 무거운 경로만 지정해, Lib 안 코드 수정이
   조용히 무시되는 사고를 방지한다.

## 목표 구조

```
Lib/
├── LlamaCpp/          # 아카이브 2종 + bin/<os>-vulkan-b10173/ (자동 해제 대상 폴더)
├── GptSoVits/         # api_v2.py, GPT_SoVITS/, Emotions/, tools/ 등 폴더 전체
├── Emotion/           # model.onnx, config.json, tokenizer.json (평탄화)
└── Search/            # model.onnx, config.json, tokenizer.json (평탄화)
```

`Models/`에는 `LLM/`만 남는다. 사실상 빈 legacy `Models/TTS/`는 삭제한다.

## 이동 목록 (파일 시스템)

| 원본 | 대상 |
|---|---|
| `Core/LlamaCpp/llama-b10173-bin-win-vulkan-x64.zip` | `Lib/LlamaCpp/` |
| `Core/LlamaCpp/llama-b10173-bin-ubuntu-vulkan-x64.tar.gz` | `Lib/LlamaCpp/` |
| `Core/LlamaCpp/bin/` | `Lib/LlamaCpp/bin/` (재해제 없이 그대로 인식되어야 함) |
| `Core/GptSoVits/` 전체 | `Lib/GptSoVits/` |
| `Models/Emotion/Emotion/*` | `Lib/Emotion/` |
| `Models/Search/Search/*` | `Lib/Search/` |
| `Models/Emotion`, `Models/Search`, `Models/TTS` | 삭제 (빈 껍데기) |

git 추적 파일은 `Core/GptSoVits/api_v2.py`, `Core/GptSoVits/README.md` 2개뿐 —
git 이동(rename 감지)으로 처리하고 나머지는 파일 시스템 이동만 한다. 모델 파일은
전부 미추적이라 히스토리 오염이 없다.

## 코드 수정 목록

| 파일 | 수정 |
|---|---|
| `Core/server_config.py` | `LIB_DIR` 상수 신설(프로젝트 루트/Lib), `EMOTION.LOCATION_EMOTION = LIB_DIR/Emotion`, `FILTER.LOCATION_ROUTER = LIB_DIR/Search`. TTS 클래스 docstring의 `Core/GptSoVits` 언급 갱신 |
| `Ui/server_control.py` | `resolve_server_binary`의 base_dir → `Lib/LlamaCpp`, TTS `tts_script`/`tts_cwd` → `Lib/GptSoVits` |
| `Core/LlamaCpp/binaries.py` | 아카이브 미존재 에러 메시지의 안내 경로 `Core/LlamaCpp/` → `Lib/LlamaCpp/` (모듈 docstring 포함) |
| `Core/tts_client.py` | 참조 음성 경로 5개 → `Lib/GptSoVits/Emotions/...`. 경로 해석 주체(메인 서버 cwd 기준인지 api_v2 cwd 기준인지)를 구현 시 추적해 검증 |
| `Ui/download_task.py` | Emotion 키 → `LIB_DIR/Emotion`, Router 키 → `LIB_DIR/Search`에 직접 저장(평탄화). LLM 키는 기존 `save_dir(Models)/LLM/<이름>` 유지 |
| `.gitignore` | `Core/LlamaCpp/llama-*-bin-*`·`Core/LlamaCpp/bin/` 규칙을 `Lib/LlamaCpp/`로 교체, `Lib/Emotion/`·`Lib/Search/`·`Lib/GptSoVits/GPT_SoVITS/pretrained_models/` 추가 |
| `README.md` | 아카이브 배치 안내 `Core/LlamaCpp/` → `Lib/LlamaCpp/`, 프로젝트 구조 설명 갱신 |
| 주석 정리 | `Core/emotion_analyzer.py`, `Core/intent_router.py`, `Core/onnx_classifier.py`(docstring 예시), `Ui/config_binding.py`, `Ui/model_registrys.py`의 `Models/...`·`Core/GptSoVits` 언급 갱신 |

## 테스트 전략

- 갱신: `tests/test_server_config.py`(LOCATION 상수 → Lib 기준), `tests/test_download_task.py`
  (Emotion/Router 저장 경로 평탄화), `tests/test_llamacpp_binaries.py`(에러 메시지 문구),
  `tests/test_model_registrys.py`(주석/문구 참조 시)
- 전체 스위트 통과 + 잔여 참조 grep:
  `Core/GptSoVits|Models/Emotion|Models/Search|Core/LlamaCpp/llama-|Core/LlamaCpp/bin`
  → Core/Ui/tests의 .py에서 0건 (docs 제외)
- 완료 후 수동 스모크: 서버 기동(재해제 없이 기존 bin 인식), TTS 발화(참조 음성 경로),
  감정/검색 필터 동작, Emotion/Router 다운로드 버튼 경로

## 리스크

- **TTS 참조 음성 경로**가 유일한 함정 후보: `tts_client`의 경로 문자열이 어느 프로세스의
  cwd 기준으로 해석되는지 확인하고 이동 후에도 성립하게 맞춘다.
- llama-server `bin/` 이동 후 재해제가 일어나지 않아야 한다(멱등 확인).

## 범위 밖

- `Models/LLM` 구조 변경, LLM gguf 이동
- GptSoVits 엔진 내부 경로 리팩터링
- Lib 하위 신규 다운로드 UI 추가
