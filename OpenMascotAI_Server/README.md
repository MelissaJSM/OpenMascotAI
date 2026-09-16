# OpenMascotAI Server

<p align="center"><img src="../docs/brand/hero.png" alt="OpenMascotAI" width="960"></p>

Live2D / VRM 데스크톱 컴패니언 **OpenMascotAI** 의 로컬 백엔드입니다.
LLM 대화 · 음성인식(ASR) · 음성합성(TTS) · 감정 분석 · 화면 관찰 · 웹 검색(RAG)을 모두 로컬 GPU에서 처리하고,
pywebview 네이티브 창으로 뜨는 웹 관리 패널에서 제어합니다.

> **설치하고 쓰는 방법은 [사용설명서](https://melissa-industry.gitbook.io/openmascotai)에 있습니다**
> ([English](https://melissa-industry.gitbook.io/openmascotai/en)).
> 이 문서는 **개발자용**입니다 — 개발 환경, 테스트, 프로젝트 구조만 다룹니다.

## 개발 환경

| 항목 | 값 |
|---|---|
| OS | Windows 10/11 (Linux 동작 가능, 관리 UI는 Windows 최적화) |
| Python | 3.11 ~ 3.13 (3.13 권장) |
| GPU | Vulkan 지원 GPU. CUDA는 Windows + NVIDIA 선택 사항 |
| DB | SQLite 내장 (`data/lucia.db` 첫 실행 시 자동 생성) |

```bash
git clone https://github.com/MelissaJSM/OpenMascotAI.git
cd OpenMascotAI/OpenMascotAI_Server

conda create -n openmascotai python=3.13
conda activate openmascotai
python -m pip install -r requirements.txt -r Lib/GptSoVits/requirements_onnx.txt
```

`requirements.txt`의 버전은 검증된 조합으로 고정돼 있습니다(2026-09-11 기준).
우분투는 TTS 의존성 컴파일에 `build-essential`·`python3-dev`, 실행에 `ffmpeg`가 추가로 필요하고,
네이티브 창을 쓰려면 `python3-gi gir1.2-webkit2-4.1`이 필요합니다(없으면 기본 브라우저로 폴백).

**venv·setup 스크립트는 쓰지 않습니다.** conda 환경 하나로 통일했습니다.

## 실행

```bash
python openmascotai.py
```

관리 패널이 뜹니다. LLM 백엔드 아카이브와 모델 파일은 패널의 **라이브러리** 탭에서 받습니다
(리포에 포함되지 않습니다).

## 테스트

```bash
python -m pytest tests                    # 서버 테스트 스위트
python -m pytest ../scripts/i18n          # UI 문구 번역 게이트 (저장소 루트에서)
```

UI 문구는 번역을 전제로 씁니다 — 자세한 규칙은 [`CLAUDE.md`](CLAUDE.md)를 보세요.
`scripts/i18n/i18n_scan.py`의 `violations`·`missing`·`fill`로 확인·보충합니다.

## 포트

| 포트 | 용도 |
|---|---|
| 3545 | 메인 서버 (클라이언트 WebSocket) |
| 3546 | 오디오 |
| 3982 | LLM (llama-server) |
| 4595 | TTS |
| 3990 | 관리 패널 |

## 프로젝트 구조

```
OpenMascotAI_Server/
├── openmascotai.py       # 진입점 (관리 UI 실행)
├── Core/                  # 핵심 로직
│   ├── manager/             # 관리 서버 (FastAPI) — 프로세스 감독·다운로드·자체 업데이트·이벤트/로그 버스
│   │   ├── app.py / routes/     # 앱 조립·WS·정적 서빙 / 도메인별 REST 라우터
│   │   ├── supervisor.py        # 자식 프로세스 생명주기 (supervisor_health.py, supervisor_launch.py)
│   │   ├── downloads.py         # 다운로드 관리자 (download_jobs.py, download_http.py)
│   │   └── db_service.py        # 관리 앱 DB 작업 (백업·복원: db_backup.py)
│   ├── server/              # 메인 서버 (WebSocket) — app·handlers/·audio_store·connection·frame_gate·ws_loop
│   ├── ai/                  # 추론 어댑터 — llm_handler·memory·rag_search·emotion_analyzer·tts_client·asr·jarvis_tools
│   │   └── providers/           # 외부 LLM 서비스 어댑터 (API 모드)
│   ├── db/                  # SQLite — sql·sql_schema·sql_settings
│   ├── hardware/            # gpu_info(Vulkan 열거)·vram_usage(PDH/NVML/sysfs)
│   ├── runtime/             # server_config·process_utils·runtime_control·essential_check·ui_prefs
│   ├── LlamaCpp/            # llama.cpp 바이너리 스캔/자동 해제/서버 인자
│   └── __version__.py       # 서버 버전 원천 (클라 bundleVersion과 일치해야 함)
├── Lib/                   # 런타임 코어파일 (대용량 — 커밋 금지)
│   ├── LlamaCpp/            # 프리빌드 llama.cpp 아카이브 + 해제된 바이너리
│   ├── GptSoVits/           # TTS 백엔드 (ONNX, 리포 미포함)
│   ├── Emotion/             # 감정 분석 ONNX 모델
│   └── ffmpeg/              # 윈도우용 FFmpeg (PATH 주입용)
├── Models/LLM/            # 다운로드된 GGUF 모델 (폴더 하나 = 모델 하나)
├── data/                  # SQLite DB·비밀키 (커밋 금지)
├── Ui/web/                # 관리 UI 정적 자원 (제어 로직은 Core/manager/)
├── devtools/              # 데이터셋·노트북 도구
├── scripts/               # 보조 도구 (repackage_gptsovits.py, apply_update.py)
└── tests/                 # pytest 스위트
```

## 알아 둘 것

- **설정은 전부 SQLite에 저장됩니다.** 구버전 `config.json`이 있으면 첫 기동에 흡수되고 `config.json.migrated`로 이름이 바뀝니다.
- **API 키는 `data/secrets.json`에 Windows DPAPI로 암호화**되어 저장되며 DB·설정 백업에 들어가지 않습니다.
- **llama.cpp 빌드는 고정 핀이 아닙니다.** `Lib/LlamaCpp/` 를 스캔해 가장 높은 빌드를 씁니다.
- **다중 GPU**: Vulkan의 열거 순서는 CUDA(PCI_BUS_ID) 순서와 다를 수 있습니다. 인덱스가 다른 물리 GPU를 가리키면 조정하세요.

## 외부 라이브러리 / 라이선스

**MIT 라이선스**를 따릅니다. 함께 쓰이는 구성요소는 각자의 라이선스를 따릅니다.

| 구성요소 | 용도 | 라이선스 |
| :--- | :--- | :--- |
| [llama.cpp](https://github.com/ggml-org/llama.cpp) | LLM · ASR 추론 | MIT |
| [GPT-SoVITS](https://github.com/RVC-Boss/GPT-SoVITS) | 감정별 음성합성 (ONNX 포팅본) | MIT |
| [ONNX Runtime](https://github.com/microsoft/onnxruntime) | KoELECTRA · GPT-SoVITS 추론 | MIT |
| [FFmpeg](https://ffmpeg.org) | TTS 오디오 변환 (Windows 동봉) | LGPL/GPL |
| [FastAPI](https://fastapi.tiangolo.com) · Starlette · Uvicorn | REST / WebSocket 서버 | MIT · BSD-3 |
| [pywebview](https://pywebview.flowrl.com) | 관리 UI 네이티브 창 | BSD-3 |
| Google Gemma 4 · Qwen3-ASR · KoELECTRA | 모델 | 각 이용약관 / Apache-2.0 |

전체 목록은 관리 패널의 **About Me** 탭에 있습니다.

---
*Developed by 멜리사J (MelissaJSM) — jsm930602@gmail.com*
