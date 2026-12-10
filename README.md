# OpenMascotAI

<p align="center"><img src="docs/brand/hero.png" alt="OpenMascotAI" width="960"></p>

<p align="center">
  바탕화면 위에 Live2D / VRM 캐릭터가 살아 움직이며 대화하는 <b>Windows 데스크톱 컴패니언</b>.<br>
  대화·목소리·감정 분석은 <b>내 컴퓨터</b>에서 처리하고, 원하면 대화는 외부 서비스로 처리할 수도 있습니다.
</p>

<p align="center">
  <a href="https://youtu.be/DG2qaYP3C8I"><b>소개 영상</b></a> ·
  <a href="https://melissa-industry.gitbook.io/openmascotai"><b>사용설명서</b></a> ·
  <a href="https://melissa-industry.gitbook.io/openmascotai/en">English</a> ·
  <a href="https://github.com/MelissaJSM/OpenMascotAI/releases">다운로드</a> ·
  <a href="https://melissa-industry.gitbook.io/openmascotai/faq">FAQ</a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/platform-Windows%2010%2F11-0078D6" alt="Windows">
  <img src="https://img.shields.io/badge/license-MIT-green" alt="MIT">
  <img src="https://img.shields.io/badge/Unity-6-black" alt="Unity 6">
  <img src="https://img.shields.io/badge/Python-3.12%2B-3776AB" alt="Python 3.12+">
  <img src="https://img.shields.io/badge/llama.cpp-Vulkan%20%2F%20CUDA-orange" alt="llama.cpp">
</p>

---

## 소개 영상

<p align="center">
  <a href="https://youtu.be/DG2qaYP3C8I"><img src="https://img.youtube.com/vi/DG2qaYP3C8I/maxresdefault.jpg" alt="OpenMascotAI 소개 영상" width="640"></a><br>
  <a href="https://youtu.be/DG2qaYP3C8I">소개 영상 (4분)</a> · <a href="https://youtu.be/R5Z3D-ttRHI">1분 요약</a>
</p>

## 무엇을 하나요

<img src="docs/manual/ko/images/client/desktop.png" alt="바탕화면 위의 캐릭터" width="420" align="right">

- **대화** — 캐릭터 옆 입력창에 쓰거나 마이크로 말을 겁니다. 감정에 맞는 표정·모션·목소리로 답합니다. 화면 일부를 잘라 보여 주며 물을 수도 있습니다.
- **자비스** — "메모장 켜줘", "10분 타이머", "이 폴더 zip으로 묶어" 같은 컴퓨터 일을 말로 시킵니다. 96가지 도구, 되돌리기, 루틴, 위험한 일은 확인 창.
- **리얼톡** — 화면을 보고 상황에 맞는 말을 먼저 겁니다. 말 거는 빈도를 고를 수 있습니다.
- **기억** — 대화에서 알게 된 것을 항목별로 기억하고, 직접 적어 둘 수도 있습니다.
- **캐릭터 교체** — Live2D 모델과 VRM 모델을 가져와 바꾸고, 표정·모션을 직접 배정합니다. 모션 파일이 없는 Live2D 모델은 [표정·모션 만들기]로 만들 수 있습니다.

**기본 설정에서는 대화 내용이 밖으로 나가지 않습니다.** LLM · 음성인식 · 음성합성 · 감정 분석이 모두 로컬에서 돌아갑니다. 웹 검색은 끌 수 있고(켜 두면 검색어만 나갑니다), 사용 통계를 보내는 기능은 없습니다.
그래픽카드 메모리가 부족하면 대화를 외부 AI 서비스(OpenAI · Anthropic · Gemini · xAI · OpenRouter)로 처리할 수도 있습니다. 이때는 대화 내용이 그 서비스로 전송되고 사용량만큼 과금됩니다.

<br clear="right">

## 어떻게 생겼나요

| 캐릭터와 대화 | 설정 창 | 자비스 |
|---|---|---|
| <img src="docs/manual/ko/images/client/chat.png" width="280"> | <img src="docs/manual/ko/images/client/settings-character.png" width="280"> | <img src="docs/manual/ko/images/client/settings-jarvis.png" width="280"> |

| 관리 패널 — 홈 | 대화 모델 | 목소리·듣기 |
|---|---|---|
| <img src="docs/manual/ko/images/server/monitoring.png" width="280"> | <img src="docs/manual/ko/images/server/llm.png" width="280"> | <img src="docs/manual/ko/images/server/ttsfilter.png" width="280"> |

## 어떻게 돌아가나요

캐릭터 앱과 서버, 두 프로그램으로 되어 있습니다. 같은 컴퓨터에 두어도 되고, 그래픽카드가 좋은 다른 컴퓨터에 서버를 두어도 됩니다.

```mermaid
flowchart LR
  subgraph Client["캐릭터 앱 (Unity)"]
    C1[Live2D / VRM 캐릭터]
    C2[마이크 · 화면 캡처 · 알림 감지]
    C3[자비스 도구 실행<br/>앱 · 창 · 파일 · 타이머 …]
  end
  subgraph Server["서버 (Python)"]
    S0[관리 패널]
    S1[llama.cpp<br/>대화 · 관찰 · 도구 호출]
    S2[GPT-SoVITS<br/>음성 합성]
    S3[Qwen3-ASR<br/>음성인식]
    S4[KoELECTRA<br/>감정 분석]
    S5[(SQLite<br/>대화 · 기억 · 설정)]
  end
  C2 -- "WebSocket :3545" --> S1
  S1 --> S2 --> C1
  S1 --> S4 --> C1
  C2 --> S3 --> S1
  S1 -. "도구 호출" .-> C3
  S1 --- S5
  S0 --- S1
  S1 -. "외부 서비스(선택)" .-> X[(외부 AI 서비스)]
```

| 부분 | 하는 일 | 기술 |
|---|---|---|
| [캐릭터 앱](OpenMascotAI_Client/) | 캐릭터 표현, 입력·소리·화면, 자비스 도구 실행 | Unity 6 (IL2CPP, Win64) · Live2D Cubism · UniVRM |
| [서버](OpenMascotAI_Server/) | 대화·음성·감정·검색 추론, 대화 기록과 기억, 관리 패널 | Python · FastAPI · llama.cpp (Vulkan / CUDA) · ONNX Runtime |

## 시작하기

캐릭터 앱과 서버를 **둘 다** 설치해야 합니다. 서버를 먼저 준비하는 순서입니다.

1. [Releases](https://github.com/MelissaJSM/OpenMascotAI/releases)에서 서버와 캐릭터 앱을 내려받습니다
2. 서버 폴더에서 `python -m pip install -r requirements.txt` 로 꾸러미를 설치하고, 목소리를 쓰려면 이어서 `python -m pip install -r requirements-voice.txt` 와 `python -m nltk.downloader averaged_perceptron_tagger_eng averaged_perceptron_tagger cmudict` 를 실행합니다. 목소리 꾸러미는 [Microsoft C++ Build Tools](https://aka.ms/vs/stable/vs_BuildTools.exe)('C++를 사용한 데스크톱 개발')가 있어야 설치되며, 이 단계가 실패해도 서버는 목소리 없이 켜집니다. 그다음 `python openmascotai.py` 로 관리 패널을 엽니다
3. 관리 패널 **다운로드** 탭의 '필수 파일'에서 [전부 받기]로 받습니다
4. **대화 모델** 탭에서 대화 모델을 고르고(또는 외부 서비스) [설정 적용]을 누른 뒤, **홈**에서 [시작]을 누릅니다
5. 캐릭터 앱(`OpenMascotAI.exe`)을 실행하면 바탕화면에 캐릭터가 나타납니다. 서버에 붙지 못하면 시작 화면이 원인과 할 일을 알려 줍니다

자세한 절차와 첫 대화까지는 **[사용설명서 › 시작하기](https://melissa-industry.gitbook.io/openmascotai/getting-started/install-server)** 를 보세요. 처음에는 목소리와 음성인식이 꺼져 있으니 [첫 실행](https://melissa-industry.gitbook.io/openmascotai/getting-started/first-run) 안내대로 켜면 됩니다.

| 필요한 것 | |
|---|---|
| 운영체제 | Windows 10 / 11 (64비트) |
| 그래픽카드 | Vulkan 지원(제조사 무관), 메모리 8GB 이상 권장. 없으면 외부 서비스 |
| 서버 실행 | Python 3.12 이상(3.13 권장). 목소리 엔진 꾸러미 일부는 설치할 때 컴파일하므로 Microsoft C++ Build Tools |
| 그 밖에 | 설치할 때 인터넷 |

## 설명서 한눈에

| 알고 싶은 것 | 볼 곳 |
|---|---|
| 캐릭터 앱 기능 전부 | [캐릭터 앱 사용설명서](https://melissa-industry.gitbook.io/openmascotai/client/guide) |
| 자비스에게 시킬 수 있는 일 | [자비스 명령 사전](https://melissa-industry.gitbook.io/openmascotai/client/jarvis) |
| 관리 패널의 각 탭 | [관리 패널 — 홈](https://melissa-industry.gitbook.io/openmascotai/server/monitoring)부터 |
| 메모리가 모자란다 | [VRAM 맞추기](https://melissa-industry.gitbook.io/openmascotai/tuning/vram) · [저사양 구성](https://melissa-industry.gitbook.io/openmascotai/tuning/low-spec) |
| 무엇이 밖으로 나가나 | [개인정보와 네트워크](https://melissa-industry.gitbook.io/openmascotai/privacy) |
| 안 된다 | [문제 해결](https://melissa-industry.gitbook.io/openmascotai/troubleshooting) · [FAQ](https://melissa-industry.gitbook.io/openmascotai/faq) |

## 저장소 구성

| 구성 | 경로 | 내용 |
|---|---|---|
| 캐릭터 앱 | [`OpenMascotAI_Client/`](OpenMascotAI_Client/) | Unity 프로젝트, 네이티브 플러그인 |
| 서버 | [`OpenMascotAI_Server/`](OpenMascotAI_Server/) | 관리 패널 · 메인 서버 · 추론 어댑터 · 테스트 |
| 사용설명서 원본 | [`docs/manual/`](docs/manual/) | 마크다운 (깃북 Git Sync, 한국어·영어) |
| 릴리스 점검표 | [`docs/release-checklist.md`](docs/release-checklist.md) | 실제 서버·빌드에서만 확인할 수 있는 항목 |
| 브랜드 자산 | [`docs/brand/`](docs/brand/) | 아이콘·히어로 이미지와 생성 스크립트 |
| 도구 | [`scripts/`](scripts/) | 릴리스 패키징, 설명서 검사·촬영, 번역 게이트, 기본 화면 용어 검사(`scripts/ui`) |

**저장소에 들어 있지 않은 것**이 있습니다. git에서 뺀 것들이라 저장소를 복제해 빌드하면 아래가 빠집니다.

| 빠지는 것 | 경로 | 릴리스에서는 |
|---|---|---|
| 기본 캐릭터 팩(hiyori·기본 VRM 모션) | `OpenMascotAI_Client/CharacterPacks/` | 빌드할 때 이 폴더의 `hiyori`·`DefaultVrma` 만 exe 옆에 복사됩니다 |
| 화면 글꼴 | `OpenMascotAI_Client/Assets/Fonts/` | 빌드에 들어갑니다. 글꼴 파일과 그 라이선스는 [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md) 1절 |
| Live2D Cubism Core | `OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/` | 빌드에 들어갑니다. 저장소에 넣어 배포할 수 없어 편집기의 설치 창이 Live2D에서 받아 채웁니다([캐릭터 앱 개발 문서](OpenMascotAI_Client/README.md)) |
| 말 시작·끝 감지 파일(음성 구간 감지 모델) | `OpenMascotAI_Client/Assets/StreamingAssets/` | 빌드에 없으면 캐릭터 앱이 실행할 때 받습니다 |
| 서버 엔진·모델 | `OpenMascotAI_Server/Lib/` · `Models/` | 관리 패널 **다운로드** 탭이 받습니다 |

## 개발

빌드·테스트·프로젝트 구조는 각 하위 README에 있습니다.

- [캐릭터 앱 개발 문서](OpenMascotAI_Client/README.md) — Unity 버전, 빌드 명령, 어셈블리 경계, 런타임 데이터 위치
- [서버 개발 문서](OpenMascotAI_Server/README.md) — 개발 환경, 테스트, 프로세스와 포트, 프로젝트 구조
- 설명서 원본을 고치는 방법과 검사 도구: [`docs/manual/README.md`](docs/manual/README.md)

### 코드 읽는 법

주석은 한국어가 원문이고, 파일 헤더에만 영어 요약(`EN:`)을 함께 둡니다.

- **파일 헤더** — 모든 소스 파일 맨 위에 "이 파일이 무엇을 하고, 누가 부르고, 어떤 파일과 짝인지"를 적은 배너가 있습니다. 파일을 열면 헤더부터 읽으세요.
  ```python
  # ──────────────────────────────────────────────
  # Core/jarvis/turn.py
  # 자비스 모드 — 도구 왕복 루프. handlers/chat.py 에서 들어온다.
  # EN: Jarvis-mode tool loop, entered from handlers/chat.py.
  # ──────────────────────────────────────────────
  ```
- **함수·클래스 설명** — 파이썬은 docstring, C#은 `/// <summary>`, 웹 JS는 JSDoc으로 "무엇을·왜·어떤 계약(스레드·취소·수명)으로"를 적습니다. 코드를 되풀이하는 주석은 두지 않습니다.
- **스펙 참조** — 주석의 `스펙 2026-09-02 §2-1` 같은 표기는 설계 문서를 가리킵니다. 루트·서버·클라이언트의 `docs/superpowers/specs/` 아래 `YYYY-MM-DD-<주제>-design.md` 를 찾으면 그 결정의 배경을 읽을 수 있습니다. 구현 계획은 같은 위치의 `plans/` 에 있습니다.
- 주석만 고치는 작업이 코드를 바꾸지 않았는지는 `python scripts/comments/verify_comment_only.py` 로 확인합니다.

캐릭터 앱과 서버는 **같은 버전 문자열**을 씁니다(`bundleVersion` = `Core/__version__.py`).
릴리스 패키징 스크립트가 빌드할 때 일치 여부를 검사하고, 앱의 자동 업데이트도 같은 릴리스 태그를 봅니다.

문제를 발견했거나 제안이 있으면 [Issues](https://github.com/MelissaJSM/OpenMascotAI/issues)에 남겨 주세요. 관리 패널의 [진단 정보 복사]로 복사한 글(홈 '문제가 생겼습니다' 카드, 없으면 '고급 설정 보기'를 켠 **기록·진단** 탭)과 캐릭터 앱 버전(설정 창 '업데이트' 탭)을 함께 적어 주시면 빨리 볼 수 있습니다.

## 라이선스

**MIT 라이선스**([`LICENSE`](LICENSE)). 함께 쓰이는 외부 구성요소(llama.cpp, GPT-SoVITS, FFmpeg, Live2D Cubism SDK, UniVRM, ONNX Runtime, 글꼴, 모델 등)는 각자의 라이선스를 따릅니다.
구성요소별 버전·라이선스와 확인이 더 필요한 항목은 [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md)에 모았습니다. 서버가 받는 FFmpeg는 GPL v3 빌드이고, Live2D Cubism SDK는 Live2D의 배포 조건을 따릅니다(사용자가 모델을 가져오는 이 앱이 Live2D의 확장형 앱에 해당하는지는 Live2D에 확인이 필요합니다).

---
<p align="center"><i>Developed by 멜리사J (MelissaJSM) — jsm930602@gmail.com</i></p>
