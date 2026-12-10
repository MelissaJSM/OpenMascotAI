# OpenMascotAI Server

<p align="center"><img src="../docs/brand/hero.png" alt="OpenMascotAI" width="960"></p>

Live2D / VRM 데스크톱 컴패니언 **OpenMascotAI** 의 로컬 백엔드입니다. 캐릭터의 성격·목소리·기억을 맡고, 캐릭터 앱(클라이언트)이 여기에 접속합니다.
LLM 대화 · 화면 관찰 · 음성인식(ASR) · 음성합성(TTS) · 감정 분석은 로컬 GPU에서 처리하고, 원하면 대화는 외부 서비스로 처리할 수도 있습니다(API 모드).
웹 검색(RAG)은 켜 두면 검색어만 밖으로 나갑니다. pywebview 네이티브 창으로 뜨는 웹 관리 패널에서 제어합니다.

> **설치하고 쓰는 방법은 [사용설명서](https://melissa-industry.gitbook.io/openmascotai)에 있습니다**
> ([English](https://melissa-industry.gitbook.io/openmascotai/en)).
> 이 문서는 **개발자용**입니다 — 개발 환경, 테스트, 프로젝트 구조만 다룹니다.

## 개발 환경

| 항목 | 값 |
|---|---|
| OS | Windows 10/11 (Linux 동작 가능, 관리 UI는 Windows 최적화) |
| Python | 3.12 이상 (3.13 권장) — `Core/observe/handler.py` 가 3.12부터 되는 f-string 문법을 씁니다 |
| GPU | Vulkan 지원 GPU. CUDA는 Windows + NVIDIA 선택 사항 |
| DB | SQLite 내장 (`data/lucia.db` 첫 실행 시 자동 생성) |
| 빌드 도구 | TTS 의존성(`requirements-voice.txt`) 일부(`eunjeon`·`jieba_fast`)가 설치할 때 컴파일됩니다. Windows는 Microsoft C++ Build Tools([설치 프로그램](https://aka.ms/vs/stable/vs_BuildTools.exe)에서 "C++를 사용한 데스크톱 개발") |

```bash
git clone https://github.com/MelissaJSM/OpenMascotAI.git
cd OpenMascotAI/OpenMascotAI_Server

conda create -n openmascotai python=3.13
conda activate openmascotai
python -m pip install -r requirements.txt

# TTS(목소리)를 쓸 때 — 같은 환경에. C++ Build Tools가 필요합니다
python -m pip install -r requirements-voice.txt
python -m nltk.downloader averaged_perceptron_tagger_eng averaged_perceptron_tagger cmudict

python openmascotai.py   # 관리 패널 → 다운로드 탭 → 필수 파일 → [전부 받기] (목소리 엔진 GptSoVits 포함)
```

`requirements-voice.txt` 는 목소리 엔진(`GptSoVits.zip`) 안의 `Lib/GptSoVits/requirements_onnx.txt` 와 같은 꾸러미 목록을 서버에 함께 실어 둔 것이라, 엔진을 받기 전에도 설치할 수 있습니다. `requirements.txt` 와 따로 두는 것은 일부러입니다 — 컴파일이 필요한 꾸러미 때문에 이 단계가 실패해도 서버는 목소리 없이 켜집니다(목소리를 끈 채 쓰거나 외부 서비스로만 쓰면 영향 없음). NLTK 자료는 영어가 섞인 문장을 TTS가 읽을 때 쓰입니다(`Lib/GptSoVits/README.md`).

`requirements.txt`의 버전은 검증된 조합으로 고정돼 있습니다(2026-09-11 기준).
우분투는 TTS 의존성 컴파일에 `build-essential`·`python3-dev`, 실행에 `ffmpeg`가 추가로 필요하고,
네이티브 창을 쓰려면 `python3-gi gir1.2-webkit2-4.1`이 필요합니다(없으면 기본 브라우저로 폴백).
Windows에서 WebView2 런타임이 없어 pywebview가 옛 렌더러로 떨어지면 관리 패널은 창 대신 기본 브라우저로 열립니다.

**venv·setup 스크립트는 쓰지 않습니다.** conda 환경 하나로 통일했습니다.

## 실행

```bash
python openmascotai.py
```

관리 패널이 뜹니다. LLM 백엔드 아카이브와 모델 파일은 패널의 **다운로드** 탭에서 받습니다
(리포에 포함되지 않습니다).

## 테스트

```bash
python -m pytest tests                    # 서버 테스트 스위트
python -m pytest ../scripts/i18n          # UI 문구 번역 게이트 (저장소 루트에서)
```

UI 문구는 번역을 전제로 씁니다 — 자세한 규칙은 [`CLAUDE.md`](CLAUDE.md)를 보세요.
`scripts/i18n/i18n_scan.py`의 `violations`·`missing`·`fill`로 확인·보충합니다.

## 프로세스와 포트

관리 패널(`openmascotai.py`)이 감독자(supervisor)로서 자식 프로세스를 띄우고 감시합니다.

```
openmascotai.py  (관리 패널, 127.0.0.1:3990~4009 중 빈 포트)
 └─ 메인 서버      FastAPI WebSocket/REST     127.0.0.1:3545  클라이언트 접속 (접속 허용 시 0.0.0.0)
     ├─ 오디오 서버  TTS wav 배포               127.0.0.1:3546  (접속 허용 시 0.0.0.0)
     ├─ llama-server LLM (Vulkan/CUDA)          127.0.0.1:3982  매 기동 랜덤 --api-key
     ├─ llama-server ASR (Qwen3-ASR, -c 2048)   127.0.0.1:3983  매 기동 랜덤 --api-key
     └─ GPT-SoVITS   TTS (ONNX, tts_launcher)   127.0.0.1:4595  매 기동 랜덤 TTS_API_KEY
```

| 포트 | 용도 | 바인딩 |
|---|---|---|
| 3545 | 메인 서버 (클라이언트 WebSocket · 이미지 업로드 · ASR REST · `/notify`) | 새 DB 127.0.0.1, "다른 기기에서 접속 허용"을 켜면 0.0.0.0. 이전 버전 DB의 0.0.0.0은 그대로 |
| 3546 | 오디오 파일 서버 (`uuid.wav`만) | 3545와 같음 |
| 3982 | LLM (llama-server) | 127.0.0.1 |
| 3983 | ASR (llama-server, 상시) | 127.0.0.1 |
| 4595 | TTS (GPT-SoVITS, 제어 경로 제거) | 127.0.0.1 |
| 3990~4009 | 관리 패널 (3990부터 빈 포트) | 127.0.0.1 + Host·Origin 검사 |

- **접속 코드(선택, 기본 끔 — 예전 화면 이름 '접속 토큰'. 코드·API 이름은 그대로 access token)**: 켜면 루프백이 아닌 요청은 `Authorization: Bearer <접속 코드>`(WS·음성 URL은 `token=`)이 맞아야 합니다. 루프백은 면제, 주소별 60초 안에 10번 틀리면 잠시 429. 코드는 `data/secrets.json`(DPAPI)에 있고 관리 패널 **기기 연결** 탭에서 만들고 끕니다(`Core/runtime/access_guard.py`).
- **교차 출처 차단**: 메인 서버는 Origin이 붙은 쓰기 요청·WS 핸드셰이크를 관리 패널 출처만 받습니다. Origin이 없는 요청(Unity 클라이언트·글래스 앱)은 그대로 받습니다(`Core/runtime/origin_guard.py`).
- **포트 변경**: 화면 칸은 없고 DB의 `serverSettings` 의 `main_server_port`·`audio_server_port`·`llama_port`·`asr_port`·`tts_port` 입니다. 클라이언트는 오디오 포트를 메인 포트 + 1로 가정합니다(`Server/Protocol/ServerUrls.cs`). 메인 포트는 관리 패널이 뜰 때 감독자가 한 번 읽고(`Core/manager/supervisor.py`), 오디오 포트는 메인 서버가 뜰 때마다 읽습니다(`Core/speech/audio_store.py`). 그래서 바꾼 뒤에는 관리 패널을 **프로그램 종료** 로 끄고 다시 켜야 두 값이 함께 바뀝니다.

API 모드(관리 패널 **대화 모델** 탭의 '외부 서비스')에서는 LLM용 llama-server를 띄우지 않고 `Core/llm/providers/`의 어댑터가 외부 서비스를 부릅니다.
서버가 인터넷으로 무엇을 보내는지는 사용설명서의 [개인정보와 네트워크](../docs/manual/ko/privacy.md)에 정리돼 있습니다.

## 프로젝트 구조

```
OpenMascotAI_Server/
├── openmascotai.py       # 진입점 (관리 UI 실행)
├── Core/                  # 핵심 로직 — 층 패키지(db·hardware·runtime·manager·LlamaCpp·server) + 주제 패키지(llm·speech·emotion·jarvis·observe·memory)
│   ├── db/                  # SQLite — sql·sql_schema·sql_settings·sql_memory·sql_speaker
│   ├── hardware/            # gpu_info(Vulkan 열거)·gpu_roles(용도 태그)·vram_usage(PDH/NVML/sysfs)·nvidia_driver
│   ├── runtime/             # server_config·process_utils·runtime_control·essential_check·ui_prefs·ui_text·secrets
│   ├── manager/              # 관리 서버 (FastAPI) — 프로세스 감독·다운로드·자체 업데이트·이벤트/로그 버스
│   │   ├── app.py / routes/     # 앱 조립·WS·정적 서빙 / 도메인별 REST 라우터
│   │   ├── supervisor.py        # 자식 프로세스 생명주기 (supervisor_health.py, supervisor_launch.py)
│   │   ├── downloads.py         # 다운로드 관리자 (download_jobs.py, download_http.py)
│   │   └── db_service.py        # 관리 앱 DB 작업 (백업·복원: db_backup.py)
│   ├── LlamaCpp/            # llama.cpp 바이너리 스캔/자동 해제/서버 인자 (backends·releases·mmproj·gpu_config)
│   ├── server/              # 메인 서버 (WebSocket) — app·handlers/·connection·stream_session·gpu_report·ws_loop
│   ├── llm/                 # LLM 호출·프롬프트·웹 검색·컨텍스트 예산 — client·payload·handler·prompts·rag_search·web_tools·context_guard·usage_ledger
│   │   └── providers/           # 외부 LLM 서비스 어댑터 (API 모드)
│   ├── speech/               # TTS·ASR·화자 검증 — tts_client·asr·speaker·speaker_store·audio_store
│   ├── emotion/              # 감정 분석 ONNX — analyzer·onnx_classifier·onnx_device
│   ├── jarvis/                # 자비스 도구 카탈로그·턴 처리 — catalog·turn·parse·risk·say·schema·tool_waiter
│   ├── observe/               # 리얼톡 관찰 파이프라인 — handler·gate·guard·lookup·timeline·notification
│   ├── memory/                # 대화 기억 추출·관리 — extract·facts·service·worker
│   └── __version__.py       # 서버 버전 원천 (클라 bundleVersion과 일치해야 함)
├── Lib/                   # 런타임 코어파일 (대용량 — git·서버 zip 밖, 다운로드 탭이 받는다)
│   ├── LlamaCpp/            # 프리빌드 llama.cpp 아카이브 + 해제된 바이너리
│   ├── GptSoVits/           # TTS 백엔드 (ONNX, requirements_onnx.txt 포함 — 서버의 requirements-voice.txt와 같은 목록)
│   ├── Emotion/             # 감정 분석 ONNX 모델
│   ├── Speaker/             # 화자 인식 ONNX 모델
│   └── ffmpeg/              # 윈도우용 FFmpeg (PATH 주입용)
├── Models/                # 다운로드된 모델 — LLM/(폴더 하나 = 모델 하나)·Asr/
├── data/                  # SQLite DB·비밀키·자동 백업·진단 로그 (커밋 금지)
├── Ui/web/                # 관리 UI 정적 자원 (제어 로직은 Core/manager/)
├── devtools/              # 데이터셋·노트북 도구
├── scripts/               # 보조 도구 (repackage_gptsovits.py, apply_update.py)
└── tests/                 # pytest 스위트
```

## 알아 둘 것

- **설정은 전부 SQLite에 저장됩니다.** 구버전 `config.json`이 있으면 첫 기동에 흡수되고 `config.json.migrated`로 이름이 바뀝니다. 스키마 기본값의 원천은 `Core/db/sql_schema.py`, 런타임 스냅샷은 `Core/runtime/server_config.py`입니다.
- **API 키는 `data/secrets.json`에 Windows DPAPI로 암호화**되어 저장되며 DB·설정 백업에 들어가지 않습니다.
- **llama.cpp 빌드는 고정 핀이 아닙니다.** `Lib/LlamaCpp/` 를 스캔해 가장 높은 빌드를 씁니다. CUDA는 드라이버 버전으로 12 / 13 줄을 고르고(`Core/hardware/nvidia_driver.py`), 그 줄의 소수 버전은 릴리스 자산에서 가장 높은 것을 받습니다(`Core/LlamaCpp/releases.py`). 설치본은 소수 버전과 무관하게 줄 단위로 찾습니다.
- **다중 GPU**: Vulkan의 열거 순서는 CUDA(PCI_BUS_ID) 순서와 다를 수 있습니다. CUDA 경로는 UUID로 지정합니다.
- **로그 파일은 기본으로 쓰지 않습니다.** 로그는 이벤트 버스를 거쳐 관리 패널 **기록·진단** 탭('고급 설정 보기')의 '서버 기록'·'대화 모델 기록' 창(각 2000줄)에 남습니다. 그 탭의 '진단 로그 파일'(기본 꺼짐, `data/ui_prefs.json` 의 `diag_log_enabled`)을 켜면 서버 기록(system 채널)을 `data/logs/server.log`(1MB, 이전 파일 3개)에도 씁니다. 대화 모델 기록(llm 채널 — 대화)은 빼지만 TTS가 찍는 문장 같은 대화 조각은 섞일 수 있습니다(`Core/manager/diag_log.py`). 업데이트 적용 로그는 다음 기동 때 서버 폴더의 `update-last.log` 로 옮겨집니다. 관리 패널 기동 실패(포트를 못 잡음·관리 서버가 안 뜸·새어 나온 예외)는 `data/logs/panel-launch.log`(256KB를 넘으면 새로 시작)에 남습니다 — 콘솔 없이 뜨는 로그인 시 실행의 실패 흔적입니다(`openmascotai.py`).
- **DB 자동 백업**: 관리 패널 기동 때 하루 1회, 그리고 대화 전체 삭제(관리 패널·클라이언트 로그 창 모두)·서버 설정 초기화 직전에 `data/backups/lucia-auto-YYYYMMDD-HHMMSS[-이유].db`. 하루 1회 백업은 최근 7개(1~60, `data/ui_prefs.json`), 지우기 직전 백업(이유가 붙은 이름)은 따로 세어 최근 30일 안의 것을 30개까지 남깁니다(같은 초에 연달아 지우면 이름 끝에 `-2`, `-3`). DB 복원 직전 사본은 `data/lucia-pre-restore-*.db` 로 늘 만들고 회전하지 않습니다(복원에 실패하면 그 사본은 지웁니다)(`Core/db/auto_backup.py`, `Core/manager/db_backup.py`).
- **`audio_files/`는 30분 뒤 자동 삭제**, `temp_images/`는 턴이 끝나면 정리되고 기동 때 남은 것도 지웁니다.
- **자비스 도구 카탈로그**(`Core/jarvis/catalog.py`)는 98개이고 그중 94개가 모델에게 보입니다(`offered=False` 4개는 다른 도구와 겹쳐 프롬프트에서 뺐고, 저장된 루틴을 위해 정의만 남깁니다). `web_search`·`read_webpage`·`remember_fact`·`forget_fact`·`calculate` 는 서버가 실행하고, `view_file` 의 PDF·DOCX 읽기도 서버가 가로채 처리합니다(같은 PC에서 접속한 클라이언트일 때만). 나머지는 클라이언트 디스패처가 맡습니다.

## 외부 라이브러리 / 라이선스

**MIT 라이선스**를 따릅니다. 함께 쓰이는 구성요소는 각자의 라이선스를 따릅니다.

| 구성요소 | 용도 | 라이선스 |
| :--- | :--- | :--- |
| [llama.cpp](https://github.com/ggml-org/llama.cpp) | LLM · ASR 추론 (다운로드 탭이 GitHub 릴리스에서 받음) | MIT |
| [GPT-SoVITS](https://github.com/RVC-Boss/GPT-SoVITS) | 감정별 음성합성 (ONNX 포팅본 `GptSoVits.zip`) | 원본 코드 MIT. zip에 함께 든 모델·참조 음성은 구성별로 다르고 일부는 확인 필요 — `THIRD_PARTY_NOTICES.md` 2절 |
| [ONNX Runtime](https://github.com/microsoft/onnxruntime) (`onnxruntime-webgpu`) | KoELECTRA · GPT-SoVITS 추론 | MIT |
| [FFmpeg](https://ffmpeg.org) | TTS 오디오 처리 — 말 속도 후처리 등 (Windows, `ffmpeg.zip`) | GPL v3 이상 (`--enable-gpl --enable-version3` 빌드) |
| [FastAPI](https://fastapi.tiangolo.com) · Starlette · Uvicorn | REST / WebSocket 서버 | MIT · BSD-3-Clause · BSD-3-Clause |
| [pywebview](https://pywebview.flowrl.com) | 관리 UI 네이티브 창 | BSD-3-Clause |
| [pypdf](https://github.com/py-pdf/pypdf) | 자비스 파일 보기의 PDF 글 추출 | BSD-3-Clause |
| KoELECTRA 감정 분석 ONNX · Qwen3-ASR · 화자 인식 · Qwen3.8 27B | 모델 | 모두 Apache-2.0 — 감정 모델은 받는 모델 카드, Qwen3-ASR·화자 인식·Qwen3.8 27B는 원본 모델의 표기 기준 |

패키지별 버전·라이선스와 확인이 더 필요한 항목은 `THIRD_PARTY_NOTICES.md` 에 모았습니다. 저장소에서는 이 폴더의 상위 폴더(저장소 루트)에, 서버 릴리스 zip 안에서는 이 README와 같은 폴더에 있습니다(`scripts/package-release.ps1`). 관리 패널 **정보** 탭의 '▸ 사용한 라이브러리와 모델'에도 주요 구성요소 목록이 있습니다.

---
*Developed by 멜리사J (MelissaJSM) — jsm930602@gmail.com*
