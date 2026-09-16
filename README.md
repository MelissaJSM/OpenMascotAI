# OpenMascotAI

<p align="center"><img src="docs/brand/hero.png" alt="OpenMascotAI" width="960"></p>

바탕화면 위에 Live2D / VRM 캐릭터가 상주하며 사용자와 실시간으로 대화하는 **Windows 데스크톱 컴패니언**(클라이언트)과,
모든 AI 추론(LLM · STT · TTS · 감정 분석 · 화면 관찰 · 웹 검색 RAG)을 로컬 GPU에서 처리하는 **백엔드 서버**의 모노레포입니다.

## 사용설명서

설치부터 운영까지는 **[OpenMascotAI 사용설명서](https://melissa-industry.gitbook.io/openmascotai)** 를 보세요
([English](https://melissa-industry.gitbook.io/openmascotai/en)).

| 무엇을 하려면 | 어디를 |
|---|---|
| 설치하고 처음 켜기 | 시작하기 |
| 캐릭터 조작·대화·자비스·리얼톡 | 클라이언트 사용설명서 |
| 모델 고르기·API 모드·기억 관리 | 서버 관리 패널 |
| 그래픽카드 메모리가 부족할 때 | 튜닝 |

이 README와 아래 두 README는 **개발자용**입니다. 빌드·테스트·프로젝트 구조만 다룹니다.

## 저장소 구성

| 구성 | 경로 | 기술 | 개발 문서 |
|---|---|---|---|
| 클라이언트 | [`OpenMascotAI_Client/`](OpenMascotAI_Client/) | Unity 6 (IL2CPP, Win64), Live2D Cubism, UniVRM | [README](OpenMascotAI_Client/README.md) · [작업 규칙](OpenMascotAI_Client/CLAUDE.md) |
| 서버 | [`OpenMascotAI_Server/`](OpenMascotAI_Server/) | Python / FastAPI, llama.cpp(Vulkan·CUDA), pywebview 관리 UI | [README](OpenMascotAI_Server/README.md) · [작업 규칙](OpenMascotAI_Server/CLAUDE.md) |
| 사용설명서 원본 | [`docs/manual/`](docs/manual/) | 마크다운 (깃북 Git Sync) | [SHOTLIST](docs/manual/SHOTLIST.md) |
| 릴리스 패키징 | [`scripts/package-release.ps1`](scripts/package-release.ps1) | PowerShell | 스크립트 머리 주석 |

클라이언트와 서버는 **같은 버전 문자열**(`ProjectSettings.asset`의 `bundleVersion` = `Core/__version__.py`)을 쓰며,
`package-release.ps1`이 빌드 zip·sha256을 만들 때 일치 여부를 검사합니다.

## 문서 고치기

사용설명서 원본은 `docs/manual/ko`(한국어)와 `docs/manual/en`(영어)에 있고, 깃북이 Git Sync로 가져갑니다.
고친 뒤에는 검사기를 돌리세요.

```bash
python scripts/docs/check_manual.py docs/manual/ko docs/manual/en
python -m pytest scripts/docs
```

목차에 없는 페이지, 깨진 이미지·링크, 이모지, 4열 이상 표를 잡습니다.
이모지와 표 열 수는 앱 가이드 창의 파서 제약이라 반드시 지켜야 합니다.

서버 관리 UI 스크린샷은 자동으로 다시 찍을 수 있습니다.

```bash
python scripts/docs/run_manager.py --port 3990          # 창 없이 관리 서버만
uv run --with playwright python scripts/docs/shoot_server.py --lang ko --out docs/manual/ko/images/server
```

촬영 직전에 윈도우 계정명·생년월일을 화면에서 치환하며, 하나라도 남아 있으면 촬영을 중단합니다.
클라이언트 스크린샷은 자동화가 불가능해 직접 찍습니다 — 목록은 [`docs/manual/SHOTLIST.md`](docs/manual/SHOTLIST.md).

## 설계·작업 기록

- 브랜드 에셋(아이콘·히어로 SVG 원본과 생성기): `docs/brand/`
- 저장소 전체 설계·계획: `docs/superpowers/{specs,plans}/`
- 클라이언트: `OpenMascotAI_Client/docs/superpowers/`
- 서버: `OpenMascotAI_Server/docs/superpowers/`

## 라이선스

**MIT 라이선스**를 따릅니다. 함께 쓰이는 외부 구성요소는 각자의 라이선스를 따르며,
목록은 각 하위 README와 서버 관리 UI의 **About Me** 탭에 있습니다.

---
*Developed by 멜리사J (MelissaJSM) — jsm930602@gmail.com*
