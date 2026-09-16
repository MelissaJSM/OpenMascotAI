# OpenMascotAI

<p align="center"><img src="docs/brand/hero.png" alt="OpenMascotAI" width="960"></p>

<p align="center">
  바탕화면 위에 Live2D / VRM 캐릭터가 살아 움직이며 대화하는 <b>Windows 데스크톱 컴패니언</b>.<br>
  대화·음성·감정·화면 관찰까지 <b>모두 내 컴퓨터의 그래픽카드</b>에서 처리합니다.
</p>

<p align="center">
  <a href="https://melissa-industry.gitbook.io/openmascotai"><b>사용설명서</b></a> ·
  <a href="https://melissa-industry.gitbook.io/openmascotai/en">English</a> ·
  <a href="https://github.com/MelissaJSM/OpenMascotAI/releases">다운로드</a>
</p>

---

## 무엇을 하나요

<img src="docs/manual/ko/images/client/desktop.png" alt="바탕화면 위의 캐릭터" width="420" align="right">

- **대화** — 캐릭터 옆 입력창에 쓰거나 마이크로 말을 겁니다. 감정에 맞는 표정·모션·목소리로 답합니다.
- **자비스** — "메모장 켜줘", "10분 타이머", "이 폴더 zip으로 묶어" 같은 컴퓨터 일을 말로 시킵니다.
- **리얼톡** — 화면을 보고 상황에 맞는 말을 먼저 겁니다. 말 거는 빈도를 고를 수 있습니다.
- **기억** — 대화에서 알게 된 것을 항목별로 기억하고, 직접 적어 둘 수도 있습니다.
- **캐릭터 교체** — Live2D 모델과 VRM 모델을 가져와 바꾸고, 표정·모션을 직접 배정합니다.

**대화 내용이 밖으로 나가지 않습니다.** LLM · 음성인식 · 음성합성 · 감정 분석 · 웹 검색이 모두 로컬에서 돌아갑니다.
그래픽카드 메모리가 부족하면 외부 AI 서비스(OpenAI · Anthropic · Gemini 등)를 대신 쓸 수도 있습니다.

<br clear="right">

## 시작하기

캐릭터(클라이언트)와 서버를 **둘 다** 설치해야 합니다. 서버를 먼저 준비하는 순서입니다.

1. [Releases](https://github.com/MelissaJSM/OpenMascotAI/releases)에서 서버와 클라이언트를 내려받습니다
2. 서버를 설치하고 관리 패널에서 필수 파일과 대화 모델을 받습니다
3. 클라이언트를 실행하면 바탕화면에 캐릭터가 나타납니다

자세한 절차는 **[사용설명서 › 시작하기](https://melissa-industry.gitbook.io/openmascotai)** 를 보세요.

| 필요한 것 | |
|---|---|
| 운영체제 | Windows 10 / 11 (64비트) |
| 그래픽카드 | Vulkan 지원, 메모리 8GB 이상 권장 |
| 그 밖에 | 서버 실행에 Python 3.11~3.13 |

## 저장소 구성

| 구성 | 경로 | 기술 |
|---|---|---|
| 클라이언트 | [`OpenMascotAI_Client/`](OpenMascotAI_Client/) | Unity 6 (IL2CPP, Win64) · Live2D Cubism · UniVRM |
| 서버 | [`OpenMascotAI_Server/`](OpenMascotAI_Server/) | Python · FastAPI · llama.cpp (Vulkan / CUDA) |
| 사용설명서 원본 | [`docs/manual/`](docs/manual/) | 마크다운 (깃북 Git Sync) |

## 개발

빌드·테스트·프로젝트 구조는 각 하위 README에 있습니다.

- [클라이언트 개발 문서](OpenMascotAI_Client/README.md) — Unity 버전, 빌드 명령, 어셈블리 경계
- [서버 개발 문서](OpenMascotAI_Server/README.md) — 개발 환경, 테스트, 포트, 프로젝트 구조
- 설명서 원본을 고치는 방법과 검사 도구: [`docs/manual/`](docs/manual/) · `scripts/docs/`

클라이언트와 서버는 **같은 버전 문자열**을 씁니다(`bundleVersion` = `Core/__version__.py`).
릴리스 패키징 스크립트가 빌드할 때 일치 여부를 검사합니다.

## 라이선스

**MIT 라이선스.** 함께 쓰이는 외부 구성요소는 각자의 라이선스를 따르며,
목록은 각 하위 README와 서버 관리 패널의 **About Me** 탭에 있습니다.

---
<p align="center"><i>Developed by 멜리사J (MelissaJSM) — jsm930602@gmail.com</i></p>
