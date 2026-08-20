# 필수 파일 탭 설계 — 라이브러리 모델 다운로드 재구성

- 날짜: 2026-07-30
- 상태: 사용자 설계 승인 완료

## 배경

llama.cpp Vulkan 전환·감정분석/검색분류 ONNX 전환·GptSoVits 다이어트로 CUDA 의존성이
제거되면서, 이 파일들은 프로그램 구동에 사실상 필수인 다운로드 대상이 되었다.
현재 라이브러리 탭의 모델 다운로드에는 TTS/Etc 탭이 남아 있는데, TTS는 더 이상
별도 다운로드 대상이 아니고(Lib/GptSoVits ONNX에 내장) Etc(감정분석/검색분류)는
리포 ID가 비어 있어 비활성 상태다.

## 목표

1. 모델 다운로드의 **TTS 탭과 Etc 탭을 제거**하고 **"필수 파일" 탭을 신설**한다.
2. 필수 파일 탭에서 다음 4종을 다운로드할 수 있다. 저장 위치는 전부 `Lib/` 기준
   런타임 로드 경로와 정합한다.

   | 항목 | 소스 | 저장 위치 | 후처리 |
   |---|---|---|---|
   | llama.cpp (Vulkan) | `https://github.com/ggml-org/llama.cpp/releases/download/{BUILD}/{아카이브명}` (OS 자동감지) | `Lib/LlamaCpp/<아카이브명>` | 없음 (기동 시 `binaries.py`가 해제) |
   | GptSoVits 구동/모델 | `https://github.com/MelissaJSM/ProjectLucia_Finetuning_Server/releases/download/gptsovits/GptSoVits.zip` | `Lib/GptSoVits.zip` → 해제 | `Lib/GptSoVits/`로 원자적 해제 후 zip 삭제 |
   | 감정분석 모델 | HF `MelissaJ/koelectra-emotion-7-emotion-base-onnx` | `server_config.EMOTION.LOCATION_EMOTION` (= `Lib/Emotion`) | 없음 |
   | 검색분류 모델 | HF `MelissaJ/koelectra-search-7-base-onnx` | `server_config.FILTER.LOCATION_ROUTER` (= `Lib/Search`) | 없음 |

3. **일괄 다운로드 버튼**: 필수 파일 4종을 한 번에 순차 다운로드한다.
4. `Core/LlamaCpp/binaries.py`의 `BUILD`를 `b10173` → `b10186`으로 갱신한다.

## 확정된 결정 사항

- llama.cpp UI는 **OS 자동감지 단일 행**: 현재 플랫폼(Windows/Linux)에 맞는 아카이브
  하나만 항목화한다. 행 라벨은 바인딩 시점에 실제 아카이브 파일명으로 채운다.
- GptSoVits는 다운로드 후 **자동 해제하고 zip을 삭제**한다 (약 1.5GB 절약).
- 일괄 다운로드는 **현재 OS용 llama.cpp만** 포함한다.
- llama.cpp 다운로드 URL은 하드코딩하지 않고 `binaries.py`의
  `BUILD`/`WIN_ARCHIVE`/`LINUX_ARCHIVE` 상수에서 조립한다 — 다운로드 파일명과
  기동 코드가 찾는 파일명이 항상 일치함을 보장한다(단일 진실 원천).

## 아키텍처 (A안: 전용 레지스트리 + 아카이브 태스크 분리)

기존 패턴(레지스트리 → 컨트롤러 → 태스크)을 유지하고, 새 다운로드 유형만
새 클래스로 격리한다.

### 1. 레지스트리 — `Ui/model_registrys.py`

```python
@dataclass(frozen=True)
class EssentialItem:
    key: str            # 위젯 접두어 (LlamaCpp / GptSoVits / Emotion / Router)
    kind: str           # "hf_repo" | "direct_archive"
    source: str         # HF 리포 ID 또는 직접 다운로드 URL
    save_dir: str       # 저장 대상 폴더 (direct_archive는 아카이브가 놓일 폴더)
    extract_dir: str = ""  # 비어있지 않으면 다운로드 후 이 폴더로 해제 + 아카이브 삭제

def build_essential_registry(system: str | None = None) -> list[EssentialItem]:
    ...  # system은 테스트용 OS 오버라이드 (binaries.resolve_server_binary와 동일 관례)
```

- `direct_archive`의 아카이브 파일명은 URL 마지막 경로 요소(basename)에서 얻는다.
  - LlamaCpp: `save_dir=Lib/LlamaCpp`, `extract_dir=""` → `Lib/LlamaCpp/<아카이브명>`에 두기만 함.
  - GptSoVits: `save_dir=Lib`, `extract_dir=Lib/GptSoVits` → `Lib/GptSoVits.zip`으로 받고 해제 후 삭제.

- `LlamaCpp` 항목의 URL·파일명은 `Core.LlamaCpp.binaries`의 상수에서 파생한다.
- 기존 `ModelRegistry.items`에서 `Emotion`/`Router`를 **제거**한다
  (필수 레지스트리로 이관, 이중 바인딩 방지). `ModelRegistry`는 LLM(GGUF) 전용이 된다.

### 2. 아카이브 태스크 — `Ui/archive_download_task.py` (신규)

`ArchiveDownloadTask`: 기존 `DownloadTask`와 동일한 위젯 계약
(`<key>DownloadButton/CancelButton/ProgressBar/PercentLabel/SpeedLabel/EtaLabel/StatusLabel`).

- requests 스트리밍(32KB 청크) + `Content-Length`로 진행률/속도/ETA 표시.
  기존과 같은 QTimer(0.5초)·`QCoreApplication.processEvents()` 방식.
  GitHub 릴리스의 리다이렉트는 requests 기본 동작으로 따라간다.
- **스킵**: 대상 파일이 존재하고 크기가 서버 `Content-Length`와 일치하면
  "이미 다운로드됨"으로 완료 처리. GptSoVits처럼 zip을 지우는 항목은
  해제 결과 폴더의 존재(예: `Lib/GptSoVits/api_v2.py`)로 설치 완료를 판정한다.
- **해제(extract_dir 지정 시)**: `binaries.py`의 원자적 해제 패턴을 따른다 —
  `<대상>.tmp`에 전부 푼 뒤 대상 폴더로 rename. 해제 중 상태 라벨 갱신 및
  주기적 `processEvents()`로 UI 프리징을 방지한다. GptSoVits.zip 루트는 평평한
  구조(api_v2.py, GPT_SoVITS/, Emotions/, tools/)이므로 그대로 대상 폴더에 푼다.
  해제 성공 후 zip을 삭제한다.
- **취소**: 받다 만 파일을 삭제한다 (기존 `DownloadTask` 취소 규약과 동일).
- **에러**: 상태 라벨에 에러 표시, 버튼 상태 복원 (기존 규약과 동일).

### 3. UI — `Ui/untitled.ui` + `Ui/download_controller.py`

- `ModelTabList`에서 **TTS 탭·Etc 탭 제거** (TTS1 위젯 세트 삭제 — 레지스트리에
  TTS1 키가 없어 코드 영향 없음).
- **"필수 파일" 탭을 첫 번째 탭으로 신설**: 4개 행 + 일괄 다운로드 버튼.
  - `Emotion*`/`Router*` 위젯 세트는 **이름 그대로** 새 탭으로 이동 (바인딩 규약 유지).
  - `LlamaCpp*`/`GptSoVits*` 위젯 세트는 같은 패턴으로 신규 작성. 각 행은 기존처럼
    QGroupBox로 감싸고(`LlamaCppDownloadGroupBox` 등), llama.cpp 행은 바인딩 시점에
    이 그룹박스 title을 실제 아카이브 파일명으로 채운다.
  - 일괄 다운로드 버튼: `EssentialAllDownloadButton`.
- `DownloadController`가 필수 레지스트리를 추가로 받아 kind별로
  `DownloadTask`(hf_repo) / `ArchiveDownloadTask`(direct_archive)를 바인딩한다.
- **일괄 다운로드**: 4개 태스크를 레지스트리 순서대로 실행. 각 태스크는 동기
  완료형이므로 자연히 순차 진행된다. 이미 완료된 항목은 스킵되고, 한 항목이
  실패해도 다음 항목을 계속 진행하며 행별 상태 라벨로 결과를 남긴다.
  실행 중에는 일괄 버튼을 비활성화한다.
- 모델 다운로드 그룹박스 툴팁의 TTS/Etc 설명을 새 구성에 맞게 갱신한다.

### 4. `Core/LlamaCpp/binaries.py`

- `BUILD = "b10186"`으로 갱신. 아카이브 파일명/해제 폴더명은 상수에서 파생되므로
  그 외 코드 변경 없음. 기존 b10173 아카이브·해제 폴더는 무시된다(정리는 사용자 몫).

## 에러 처리

- 위젯 누락 시 로그 남기고 해당 항목 스킵 (기존 패턴).
- 다운로드/해제 실패 시 상태 라벨에 에러 유형 표시, 시작 버튼 재활성화.
- 해제 실패 시 tmp 폴더만 남고 대상 폴더는 손대지 않는다 (원자성 보장).

## 테스트

- 레지스트리: 필수 항목 4종 구성, LlamaCpp URL이 `binaries.py` 상수에서 파생됨
  (b10186), OS 오버라이드 동작, `ModelRegistry`에서 Emotion/Router 제거 확인,
  저장 경로가 `server_config` 상수와 일치.
- `ArchiveDownloadTask`: requests 모킹으로 성공/크기 일치 스킵/취소 시 부분 파일
  삭제/해제·zip 삭제/원자적 해제(tmp→rename)/에러 시 UI 복원.
- `binaries.py`: BUILD 갱신에 따른 기존 테스트 보정.
- 기존 전체 테스트(258개+) 통과 유지.

## 범위 밖 (수동 검증 미결)

- 실제 대용량 다운로드(수백 MB~1.5GB) 및 실모델 구동 스모크 테스트.
- 기존 b10173 아카이브/해제 폴더 정리.

## 증보 (2026-07-31): ffmpeg 필수 파일 추가

윈도우 환경은 `Lib/ffmpeg`(exe+DLL 평평한 구조, `ui_main.py`가 기동 시 PATH 주입)이
필요하다. 리눅스는 시스템 ffmpeg를 쓰므로 다운로드 대상이 아니다.

- **항목**: key=`Ffmpeg`, kind=`direct_archive`,
  source=`https://github.com/MelissaJSM/ProjectLucia_Finetuning_Server/releases/download/ffmpeg/ffmpeg.zip`
  (릴리스 실존 및 zip 루트 평평 구조 확인됨 — 첫 엔트리 `avcodec-62.dll`),
  `Lib/ffmpeg.zip`으로 받아 `Lib/ffmpeg`로 원자적 해제 후 zip 삭제 (GptSoVits와 동일 메커니즘).
- **OS 정책**: `EssentialItem`에 `enabled: bool = True`, `disabled_reason: str = ""`
  필드를 추가한다. Windows에서는 enabled, 그 외 OS에서는
  `enabled=False, disabled_reason="윈도우 전용 (리눅스는 시스템 ffmpeg 사용)"`.
  비활성 항목은 행이 보이되 다운로드/취소 버튼이 비활성화되고 상태 라벨에 사유가
  표시되며, 태스크가 생성되지 않으므로 **일괄 다운로드에서 자동 제외**된다.
- **배치**: 레지스트리·UI 모두 GptSoVits 다음, 감정분석 앞 (일괄 다운로드 순서 동일).
- 그룹박스 툴팁·README의 필수 파일 목록에 ffmpeg(윈도우 전용)를 반영한다.
